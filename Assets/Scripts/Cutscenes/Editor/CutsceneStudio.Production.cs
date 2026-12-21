using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        void TestButton()
        {
            string reason=EditorApplication.isCompiling?"Wait for compilation.":
                string.IsNullOrEmpty(manager.gameObject.scene.path)?"Save the level first.":
                UnityEngine.SceneManagement.SceneManager.sceneCount!=1 || EditorSceneManagerHasStartScene()?
                    "Open just this level and clear any different Play Mode start scene.":
                !manager.isActiveAndEnabled || !manager.cutsceneCamera?"Enable the manager and assign its camera.":
                beats.Count==0 || SceneData.TriggerPoint_ToStartCutscene==CutscenesTriggerPoints.None?"Add a segment and choose a trigger key.":"";
            using(new EditorGUI.DisabledScope(reason.Length>0))
            {
                if(Button(new GUIContent("Test this cutscene in Play Mode",reason.Length>0?reason:
                    "Starts on entry with temporary progress. Gameplay events really run. Stop Play Mode to return."),Height(25)))
                {
                    if(data.hasModifiedProperties){BeforeChange();data.ApplyModifiedProperties();}
                    DisposeStage();
                    RestoreView();
                    manager.TestInStudio(sceneIndex);
                    GUIUtility.ExitGUI();
                }
            }
            if(reason.Length>0) Label(reason,EditorStyles.wordWrappedMiniLabel);
        }

        bool EditorSceneManagerHasStartScene()
        {
            var scene=UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene;
            return scene && AssetDatabase.GetAssetPath(scene)!=manager.gameObject.scene.path;
        }

        static CutSceneSegment NewSegment()=>new CutSceneSegment{studioId=Guid.NewGuid().ToString("N")};
        void AssignIds()
        {
            BeforeChange();
            Undo.RegisterCompleteObjectUndo(Book,"Link segment notes");
            var used=new HashSet<string>();
            for(int i=0;i<Scenes.arraySize;i++)
            {
                var parts=Scenes.GetArrayElementAtIndex(i).FindPropertyRelative("cutsceneSegmentList");
                for(int j=0;j<parts.arraySize;j++)
                {
                    var id=parts.GetArrayElementAtIndex(j).FindPropertyRelative("studioId");
                    string old=id.stringValue;
                    if(!string.IsNullOrEmpty(old) && used.Add(old)) continue;
                    id.stringValue=Guid.NewGuid().ToString("N");
                    foreach(var note in Book.notes.Where(n=>n.key==Key && n.scene==i && n.segment==j))
                        if(string.IsNullOrEmpty(note.id) || note.id==old) note.id=id.stringValue;
                }
            }
            Book.Persist();
            FinishEdit();
        }

        string DialogueStamp(int row)=>row>=0 && row<rows.Count?
            string.Join("\n",TextColumns.Select(col=>rows[row][col].Trim())):"";
        readonly Dictionary<CutSceneSegment,(int row,string text)> seenLines=new();
        void RememberOpenDocument()
        {
            if(sheetError!=null || !cachedSheet)return;
            foreach(var segment in SceneData.cutsceneSegmentList)
            {
                var d=segment.cutsceneDialogue;
                if(d.speakerName==NPCs.None || d.dialogueSegmentNo<0 || d.dialogueSegmentNo>=rows.Count)continue;
                if(!seenLines.ContainsKey(segment))seenLines.Add(segment,(d.dialogueSegmentNo,DialogueStamp(d.dialogueSegmentNo)));
            }
        }
        bool ChangedText(int i)
        {
            var d=SceneData.cutsceneSegmentList[i].cutsceneDialogue;
            var memo=Memo(i);
            if(d.speakerName==NPCs.None)return false;
            string stamp=DialogueStamp(d.dialogueSegmentNo);
            if(!string.IsNullOrEmpty(memo?.dialogueStamp))
                return memo.row!=d.dialogueSegmentNo || memo.dialogueStamp!=stamp;
            return seenLines.TryGetValue(SceneData.cutsceneSegmentList[i],out var seen) &&
                (seen.row!=d.dialogueSegmentNo || seen.text!=stamp);
        }
        void PinLine(int index,int row)
        {
            if(row<0 || row>=rows.Count || string.IsNullOrEmpty(manager.gameObject.scene.path)) return;
            var memo=Memo(index);
            if(memo==null)
            {
                memo=new StudioNotebook.Entry{key=Key,scene=sceneIndex,segment=index,id=SceneData.cutsceneSegmentList[index].studioId};
                Book.notes.Add(memo);
            }
            memo.row=row;
            memo.dialogueStamp=DialogueStamp(row);
            seenLines[SceneData.cutsceneSegmentList[index]]=(row,memo.dialogueStamp);
        }
        void PinText(bool all)
        {
            BeforeChange();
            Undo.RegisterCompleteObjectUndo(Book,"Remember dialogue");
            for(int i=0;i<beats.Count;i++)
            {
                var d=beats[i].segment.cutsceneDialogue;
                if(!all && i!=segmentIndex || all && !string.IsNullOrEmpty(Memo(i)?.dialogueStamp)) continue;
                if(d.speakerName!=NPCs.None) PinLine(i,d.dialogueSegmentNo);
            }
            Book.Persist();
        }
        static string ShortLine(string s)=>s.Length>60?s.Substring(0,57)+"…":s;
        string DialogueTitle(CutsceneDialogue d,int row)=>
            $"{d.speakerName}   ·   {ShortLine(Line(row))}   ·   Studio {row}   /   sheet {row+2}";

        string Description(CutSceneSegment s)
        {
            var parts=new List<string>();
            var d=s.cutsceneDialogue;
            if(Active(s,Track.Dialogue)) parts.Add(d.speakerName+" speaks");
            var shot=StudioShot.Find(s);
            if(shot) parts.Add(shot.IsOrbit?"camera orbits":shot.path+" shot");
            else if(Active(s,Track.Camera)) parts.Add(s.cutSceneCameraMovement.Travels?"camera moves":"camera holds");
            foreach(int slot in s.characterMovementList.Select(p=>p.moveableEntity).Distinct())
                parts.Add(ActorName(slot).Trim()+" moves");
            var events=s.functionCall_List.SelectMany(c=>Enumerable.Range(0,c.functionToActivate.GetPersistentEventCount())
                .Where(i=>c.functionToActivate.GetPersistentListenerState(i)!=UnityEngine.Events.UnityEventCallState.Off &&
                    !(c.functionToActivate.GetPersistentTarget(i) is StudioShot))
                .Select(i=>c.functionToActivate.GetPersistentMethodName(i)));
            foreach(var group in events.GroupBy(x=>x))
            {
                int n=group.Count();
                string title=group.Key switch
                {
                    nameof(TourchLighting.ActivateFlame)=>n==1?"torch ignites":n+" torches ignite",
                    nameof(StepellierCutsceneShell.TeleportAway)=>"Stepellier teleports",
                    nameof(PlayerSpawnIntroCutscene.StartPlayerSpawnCutscene)=>"player spawns",
                    nameof(AbilityStand.RevealAbility)=>"ability reveal",
                    _=>ObjectNames.NicifyVariableName(group.Key??"")
                };
                parts.Add(title);
            }
            if(s.sound.clip) parts.Add(s.sound.clip.name);
            return parts.Count>0?string.Join(" · ",parts):Summary(s);
        }

        static string Seconds(float n)=>n.ToString("0.##")+(Mathf.Approximately(n,1)?" second":" seconds");
        string ActionTiming(FunctionCall call)
        {
            var conditions=new List<string>();
            if(call.waitForDialogue && Active(Segment,Track.Dialogue) && DialogueIssue(Segment.cutsceneDialogue)==null)
                conditions.Add(Segment.cutsceneDialogue.speakerName+"'s dialogue closes");
            if(call.waitForMovement && Active(Segment,Track.Movement))conditions.Add("all paths finish");
            string when=conditions.Count==0?"the segment begins":string.Join(" and ",conditions);
            string text=call.waitTime_Script>0?"Starts "+Seconds(call.waitTime_Script)+" after ":"Starts when ";
            return text+when+"."+(call.holdAfterCall>0?" Holds for "+Seconds(call.holdAfterCall)+" after completion.":"");
        }
        string CameraTiming(Beat beat)
        {
            var c=beat.segment.cutSceneCameraMovement;
            var words=new List<string>{beat.shot && beat.shot.IsOrbit?"Frame orbit":
                c.startCameraPosRotFromLast?"Continue last pose":"Cut to opening pose"};
            if(c.waitTime_Camera>0)words.Add("hold "+Seconds(c.waitTime_Camera));
            if(CameraMotionDuration(beat)>0) words.Add("move "+Seconds(CameraMotionDuration(beat)));
            if(c.endDelay>0) words.Add("hold "+Seconds(c.endDelay));
            if(c.advanceWhenCameraLast) words.Add("cut early if alone for 0.5 s");
            return string.Join(" → ",words);
        }
        void ActionCoverage(FunctionCall call)
        {
            var evt=call.functionToActivate;
            for(int i=0;i<evt.GetPersistentEventCount();i++)
            {
                var target=evt.GetPersistentTarget(i);
                string coverage=evt.GetPersistentListenerState(i)==UnityEngine.Events.UnityEventCallState.Off?"Disabled":
                    call.rehearsalEffect!=FunctionCall.RehearsalEffect.Automatic && call.rehearsalTarget?"Previewed visual substitute":
                    CanRehearseListener(evt,i)?"Previewed":
                    target is AbilityStand && evt.GetPersistentMethodName(i)==nameof(AbilityStand.RevealAbility)?"Estimated duration":"Play Mode only";
                Label($"{coverage}    ·    {(target?target.name:"Missing")} / {evt.GetPersistentMethodName(i)}",EditorStyles.wordWrappedMiniLabel);
            }
        }
    }
}
