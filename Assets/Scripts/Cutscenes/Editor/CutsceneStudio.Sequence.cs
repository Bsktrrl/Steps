using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        sealed class Beat
        {
            public int index;
            public CutSceneSegment segment;
            public StudioShot shot;
            public Pose from, to;
            public float start, length, travel, fov, speechEnd;
            public float End => start + length;
            public List<(int row,float until)> lines = new();
            public List<(Track track,float at,float duration,string path)> bars = new();
            public void Add(Track track,float at,float duration,string path = null)
            {
                bars.Add((track,at,duration,path));
                length = Mathf.Max(length,at+duration);
            }
        }

        sealed class ActorPlan
        {
            public GameObject source;
            public Pose opening;
            public Vector3 offset;
            public List<(float at,float end,Pose a,Pose b)> steps = new();
            public Pose At(float time,out float stride)
            {
                stride = -1;
                foreach (var step in steps)
                {
                    if (time < step.at) break;
                    if (time < step.end)
                    {
                        stride = Mathf.InverseLerp(step.at,step.end,time);
                        return new Pose(Vector3.Lerp(step.a.position,step.b.position,stride),step.b.rotation);
                    }
                }
                for (int i=steps.Count-1;i>=0;--i) if (time>=steps[i].end) return steps[i].b;
                return opening;
            }
        }
        readonly List<Beat> beats = new();
        readonly List<ActorPlan> actors = new();
        readonly List<(AudioClip clip,float start,float end)> sounds = new();
        float Total => beats.Count==0 ? 0 : beats[beats.Count-1].End;
        float cursor, readingSpeed = 17, walkSpeed = 5;
        int skin;
        GameObject playerAsset;
        Vector3 playerStart;
        bool overrideStart;
        Vector3 standIn;
        Beat CurrentBeat => beats.Find(b=>cursor<b.End) ?? beats.LastOrDefault();
        int plannedRevision;
        void Plan()
        {
            rehearsalCalls.Clear();
            plannedRevision=EditorUtility.GetDirtyCount(manager);
            actors.Clear();
            beats.Clear();
            sounds.Clear();
            if (!playerAsset && !checkedPlayer)
            {
                checkedPlayer=true;
                var map = FindObjectsByType<MapManager>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                    .FirstOrDefault(m=>m.gameObject.scene==manager.gameObject.scene);
                if (map)
                {
                    using var so = new SerializedObject(map);
                    playerAsset = so.FindProperty("playerObject")?.objectReferenceValue as GameObject;
                    playerStart = map.playerStartPos;
                }
                if (!playerAsset) playerAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player v3.prefab");
            }
            var body = playerAsset ? playerAsset.GetComponent<PlayerManager>()?.playerBody : null;
            var skins = body ? body.transform.Find("Skins") : null;
            var avatar = skins && skins.childCount>0 ? skins.GetChild(Mathf.Clamp(skin,0,skins.childCount-1)).gameObject : body;
            actors.Add(new ActorPlan{source=avatar,opening=new Pose(overrideStart?standIn:playerStart,Quaternion.identity),
                offset=body ? body.transform.position-playerAsset.transform.position : Vector3.zero});
            foreach (var go in SceneData.moveableEntitiesInCutScene)
                actors.Add(new ActorPlan{source=go,opening=go ? new Pose(go.transform.position,go.transform.rotation) : Pose.identity});
            int slots=actors.Count;
            // Speakers may be assigned directly on a line without a movement slot.
            foreach(var part in SceneData.cutsceneSegmentList)
            {
                var npc=part.cutsceneDialogue.actor;
                if(!npc || actors.Any(a=>a.source && npc.transform.IsChildOf(a.source.transform))) continue;
                actors.Add(new ActorPlan{source=npc.gameObject,opening=new Pose(npc.transform.position,npc.transform.rotation)});
            }
            foreach (var entry in SceneData.entitySpawnList)
            {
                if (entry.moveableEntity<0 || entry.moveableEntity>=slots) continue;
                var a=actors[entry.moveableEntity];
                if (entry.spawnLocation!=Vector3.zero) a.opening.position=entry.spawnLocation;
                var facing=entry.spawnRotation switch
                {
                    MovementDirection.Forward=>Vector3.forward, MovementDirection.Backward=>Vector3.back,
                    MovementDirection.Left=>Vector3.left, MovementDirection.Right=>Vector3.right, _=>Vector3.zero
                };
                if (facing!=Vector3.zero) a.opening.rotation=Quaternion.LookRotation(facing);
            }
            var prior = manager.cutsceneCamera ? new Pose(manager.cutsceneCamera.transform.position,manager.cutsceneCamera.transform.rotation) : Pose.identity;
            float fov = manager.cutsceneCamera ? manager.cutsceneCamera.Lens.FieldOfView : 60;
            int lastRow = 0;
            foreach (var s in SceneData.cutsceneSegmentList)
            {
                var c = s.cutSceneCameraMovement;
                var branch = c.dialogueEndOverrides.Find(a=>a.dialogueRow==lastRow && lastRow>0);
                var b = new Beat { index=beats.Count,segment=s,start=Total,fov=fov,shot=StudioShot.Find(s),
                    from=c.startCameraPosRotFromLast || (c.cameraSpeed<=0 && c.cutsceneCameraStart.cameraPos==Vector3.zero &&
                        c.cutsceneCameraStart.cameraRot==Vector3.zero) ? prior : CameraPose(c.cutsceneCameraStart),
                    to=CameraPose(branch?.destination ?? c.cutsceneCameraEnd) };
                if (b.shot && b.shot.IsOrbit) b.from = prior;
                b.travel=b.shot && b.shot.IsOrbit ? 0 : Duration(b.from,b.to,c.cameraSpeed);
                if (Active(s,Track.Camera) || b.shot)
                    b.Add(Track.Camera,c.waitTime_Camera,CameraTrackDuration(b),"cutSceneCameraMovement.waitTime_Camera");
                if(b.shot)
                    foreach(var cue in b.shot.cues) b.Add(Track.Functions,cue.delay,cue.End-cue.delay);
                lastRow=0;
                var d=s.cutsceneDialogue;
                if (Active(s,Track.Dialogue) && DialogueIssue(d)==null)
                {
                    b.speechEnd=d.waitTime_Dialogue;
                    foreach (int id in Route(d.dialogueSegmentNo))
                    {
                        b.speechEnd+=Mathf.Max(.8f,Line(id).Length/readingSpeed)+.45f;
                        b.lines.Add((id,b.speechEnd));
                        lastRow=id+1;
                    }
                    b.Add(Track.Dialogue,d.waitTime_Dialogue,b.speechEnd-d.waitTime_Dialogue,"cutsceneDialogue.waitTime_Dialogue");
                }
                var ready = new float[actors.Count];
                for(int j=0;j<s.characterMovementList.Count;j++)
                {
                    var path=s.characterMovementList[j];
                    int slot=path.moveableEntity;
                    if(slot<0 || slot>=slots) continue;
                    var a=actors[slot];
                    float at=Mathf.Max(ready[slot],path.waitTime_Movement), t=at;
                    var pose=a.At(b.start+t,out _);
                    foreach(var command in path.characterMovement)
                    {
                        if(command==CharacterMovementDirections.None) continue;
                        var turn=command switch
                        {
                            CharacterMovementDirections.Left or CharacterMovementDirections.TurnLeft=>-90,
                            CharacterMovementDirections.Right or CharacterMovementDirections.TurnRight=>90,
                            CharacterMovementDirections.Backward or CharacterMovementDirections.TurnAround=>180,_=>0
                        };
                        var forward=Vector3.ProjectOnPlane(pose.forward,Vector3.up).normalized;
                        if (forward==Vector3.zero) continue;
                        pose.rotation=Quaternion.Euler(0,turn,0)*Quaternion.LookRotation(forward);
                        var next=pose;
                        bool step=(int)command<5;
                        if(step) next.position+=pose.forward;
                        float finish=t+(step ? 1/walkSpeed : 0);
                        a.steps.Add((b.start+t,b.start+finish,pose,next));
                        pose=next;
                        t=finish+(step?path.stepWait:0);
                    }
                    ready[slot]=t;
                    b.Add(Track.Movement,at,t-at,$"characterMovementList.Array.data[{j}].waitTime_Movement");
                }
                var audio=s.sound;
                if (Active(s,Track.Sound))
                {
                    float at=audio.clip ? audio.waitTime : 0;
                    void Trim(float end)
                    {
                        if (sounds.Count==0) return;
                        var last=sounds.Last();
                        sounds[sounds.Count-1]=(last.clip,last.start,Mathf.Min(last.end,end));
                    }
                    if(audio.clip)
                    {
                        Trim(b.start+at);
                        sounds.Add((audio.clip,b.start+at,b.start+at+audio.clip.length));
                    }
                    if(audio.waitForStop>0) Trim(b.start+at+audio.waitForStop);
                    float wait=(audio.waitForCompletion || audio.waitForStop>0) && sounds.Count>0 ?
                        Mathf.Max(0,sounds.Last().end-b.start-at):0;
                    b.Add(Track.Sound,at,wait,audio.clip?"sound.waitTime":null);
                }
                for(int j=0;j<s.functionCall_List.Count;j++)
                {
                    var call=s.functionCall_List[j];
                    var evt = call.functionToActivate;
                    if (evt.GetPersistentEventCount()==1 && evt.GetPersistentTarget(0) is StudioShot &&
                        evt.GetPersistentMethodName(0)==nameof(StudioShot.Play)) continue;
                    float at = Mathf.Max(0f,call.waitTime_Script)+(call.waitForDialogue?b.speechEnd:0);
                    float duration = PlanFunctionEffect(b,j,at);
                    for (int k = 0; k < evt.GetPersistentEventCount(); k++)
                        if (evt.GetPersistentTarget(k) is AbilityStand &&
                            evt.GetPersistentMethodName(k) == nameof(AbilityStand.RevealAbility) &&
                            evt.GetPersistentListenerState(k) != UnityEngine.Events.UnityEventCallState.Off)
                            duration = Mathf.Max(duration, AbilityStand.RevealDuration);
                    b.Add(Track.Functions,at,duration,
                        $"functionCall_List.Array.data[{j}].waitTime_Script");
                }
                float otherEnd = b.bars.Where(bar => bar.track != Track.Camera)
                    .Select(bar => bar.at + bar.duration).DefaultIfEmpty(0f).Max();
                if (c.advanceWhenCameraLast && b.length > otherEnd)
                {
                    b.length = otherEnd + CutSceneCameraMovement.CutDelay;
                    int index = b.bars.FindIndex(bar => bar.track == Track.Camera);
                    var bar = b.bars[index];
                    b.bars[index] = (bar.track, Mathf.Min(bar.at, b.length),
                        Mathf.Clamp(b.length - bar.at, 0, bar.duration), bar.path);
                }
                else b.length=Mathf.Max(.033f,b.length+s.waitTimeAfter);
                beats.Add(b);
                prior=SampleBeat(b,b.length,out fov,out _);
            }
            var orderedCalls = rehearsalCalls.OrderBy(call=>call.time).ToArray();
            rehearsalCalls.Clear();
            rehearsalCalls.AddRange(orderedCalls);
            cursor=Mathf.Clamp(cursor,0,Total);
        }

        Pose SampleBeat(Beat b,float t,out float fov,out Color tint)
        {
            var c=b.segment.cutSceneCameraMovement;
            fov=b.fov;
            tint=Color.clear;
            bool holdingStart = t < c.waitTime_Camera;
            float focusTime = holdingStart ? 0f : t;
            t = Mathf.Max(0f, t - c.waitTime_Camera);
            var shot=b.shot;
            var pose=!holdingStart && c.cameraSpeed>0 && !(shot && shot.IsOrbit)
                ? Sample(b.from,b.to,b.travel<=0?1:Mathf.Clamp01(t/b.travel),c) : b.from;
            if (!shot) return pose;
            t=Mathf.Min(t,shot.Length);
            if (!holdingStart)
            {
                tint=shot.fadeColor;
                tint.a*=shot.Opacity(t);
                focusTime = t + c.waitTime_Camera;
            }
            int slot=shot.target==StudioShot.Focus.Player?0:(shot.target is StudioShot.Focus.Object or StudioShot.Focus.Entity) && shot.subject?
                SceneData.moveableEntitiesInCutScene.IndexOf(shot.subject)+1:-1;
            Pose? focus=null;
            if(slot==0 && shot.target==StudioShot.Focus.Object)
                focus=new Pose(shot.subject.transform.position,shot.subject.transform.rotation);
            else if(slot>=0 && slot<actors.Count)
            {
                var actor=actors[slot];
                var body=actor.At(b.start+focusTime,out _);
                body.position+=actor.offset;
                focus=body;
            }
            var result=shot.Evaluate(pose,b.from,focus,t,c.cutsceneCameraEnd.cameraPos);
            if (!holdingStart) fov=shot.LensAt(fov,t,result,focus);
            return result;
        }
    }
}
