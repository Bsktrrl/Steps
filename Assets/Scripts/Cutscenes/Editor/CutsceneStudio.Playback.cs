using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        enum Phase { Sequence, Before, Reveal, Close, Return }
        Phase phase;
        float phaseTime;
        bool fullRun, compareCut, visibilityInfo, entryPreview, manual;
        RenderTexture outgoing,incoming;
        MovementDirection startHeading;
        readonly Dictionary<(CutSceneSegment,int),float> readings=new();

        static Quaternion HeadingRotation(MovementDirection dir)=>Quaternion.Euler(0,dir switch
        {
            MovementDirection.Right=>90, MovementDirection.Left=>-90, MovementDirection.Backward=>180,_=>0
        },0);

        Pose GameplayPose(bool returning,out float lens)
        {
            var controller=playerAsset?playerAsset.GetComponentInChildren<CameraController>(true):null;
            var cam=controller?controller.CM_Player:null;
            lens=cam?cam.Lens.FieldOfView:58f;
            var actor=actors[0].At(Total,out _);
            var heading=HeadingRotation(startHeading);
            if(returning)
            {
                var final=beats.Last().segment.cutSceneCameraMovement.gameplayCameraHeading;
                heading=final==MovementDirection.None?Quaternion.Euler(0,90*Mathf.Round(actor.rotation.eulerAngles.y/90)+180,0):HeadingRotation(final);
            }
            var offset=cam?playerAsset.transform.InverseTransformPoint(cam.transform.position):new Vector3(0,2.37f,-4);
            var rot=cam?Quaternion.Inverse(playerAsset.transform.rotation)*cam.transform.rotation:Quaternion.Euler(27,0,0);
            var origin=returning?actor.position:overrideStart?standIn:playerStart;
            return new Pose(origin+heading*offset,heading*rot);
        }

        void StopTransitions()
        {
            phase=Phase.Sequence;
            phaseTime=0;
            fullRun=false;
        }
        void StartComplete()
        {
            Seek(0);
            readings.Clear();
            Plan();
            screen=true;
            compareCut=false;
            loop=false;
            fullRun=true;
            phase=entryPreview || SceneData.TriggerPoint_ToStartCutscene==CutscenesTriggerPoints.FirstSceneEntry?Phase.Reveal:Phase.Before;
            StartRehearsal(0);
        }
        bool TransitionTick(float delta)
        {
            if(phase==Phase.Sequence) return false;
            phaseTime+=delta;
            if(phaseTime>=manager.fadeSeconds)
            {
                phaseTime=0;
                if(phase==Phase.Return) {phaseTime=Mathf.Max(.001f,manager.fadeSeconds);PauseLive();fullRun=false;}
                else phase=phase==Phase.Before?Phase.Reveal:phase==Phase.Close?Phase.Return:Phase.Sequence;
            }
            lastTick=EditorApplication.timeSinceStartup;
            Repaint();
            if(dock)dock.Repaint();
            return true;
        }

        void RehearsalOptions()
        {
            using(new HorizontalScope())
            {
                if(Button("Preview opening → ending",Width(186))) {StartComplete();GUIUtility.ExitGUI();}
                entryPreview=Toggle(entryPreview,new GUIContent("Scene entry","Start under black without a gameplay fade."),Width(103));
                compareCut=Toggle(compareCut,"Compare cut",EditorStyles.miniButton,Width(102));
                visibilityInfo=Toggle(visibilityInfo,"Visibility",EditorStyles.miniButton,Width(82));
            }
            if(phase!=Phase.Sequence)
                Label(phase==Phase.Return?"Returning gameplay camera   ·   estimated from player prefab":phase.ToString()+"   ·   camera handoff",muted);
            if(compareCut && phase==Phase.Sequence && !running) CompareBoundary(CurrentBeat);
            if(visibilityInfo) VisibilityAt(cursor);
        }

        void CompareBoundary(Beat b)
        {
            bool last=b.index==beats.Count-1;
            var next=last?b:beats[b.index+1];
            var end=SampleBeat(b,b.length,out _,out _);
            var start=last?GameplayPose(true,out _):SampleBeat(next,0,out _,out _);
            using(new HorizontalScope())
            {
                Label($"Out   {b.index:00}     {end.rotation.eulerAngles.y:0}°",strong);
                Label(last?"In   Gameplay estimate":$"In   {next.index:00}     {start.rotation.eulerAngles.y:0}°",strong);
            }
            var strip=EditorGUILayout.GetControlRect(false,Mathf.Clamp(position.width*.14f,114,260));
            if(Event.current.type!=EventType.Repaint)return;
            float w=Mathf.Min((strip.width-8)/2,strip.height*Aspect);
            Rect target=new Rect(strip.center.x-w-4,strip.y,w,w/Aspect);
            float saved=cursor;
            bool previous=screen;
            try
            {
                screen=true;
                cursor=Mathf.Max(b.start,b.End-.0001f);
                RenderBeat(b,target,true);
                if(!outgoing) outgoing=new RenderTexture(768,432,0){hideFlags=HideFlags.HideAndDontSave};
                Graphics.Blit(frame,outgoing);
                GUI.DrawTexture(target,outgoing,ScaleMode.StretchToFill,false);
                Facing(target,end);
                target.x+=w+8;
                cursor=last?Total:next.start;
                RenderBeat(next,target,true,last);
                if(!incoming) incoming=new RenderTexture(768,432,0){hideFlags=HideFlags.HideAndDontSave};
                Graphics.Blit(frame,incoming);
                GUI.DrawTexture(target,incoming,ScaleMode.StretchToFill,false);
                Facing(target,start);
                cursor=saved;
                // Restore the playhead, including the original preview actor poses.
                RenderBeat(b,target,true);
            }
            finally {cursor=saved;screen=previous;}
        }
        static void Facing(Rect rect,Pose pose)
        {
            float angle=pose.rotation.eulerAngles.y*Mathf.Deg2Rad;
            var dir=new Vector3(Mathf.Sin(angle),-Mathf.Cos(angle));
            var center=new Vector3(rect.x+23,rect.y+23);
            var side=new Vector3(-dir.y,dir.x);
            EditorGUI.DrawRect(new Rect(rect.x+3,rect.y+3,40,40),new Color(0,0,0,.7f));
            using(new Handles.DrawingScope(Color.cyan))
            {
                Handles.DrawAAPolyLine(3,center-dir*14,center+dir*14);
                Handles.DrawAAConvexPolygon(center+dir*16,center+dir*4+side*6,center+dir*4-side*6);
            }
        }

        void VisibilityAt(float time)
        {
            var effects=SampleFunctionEffects(time);
            Section("Cast at playhead   /   rehearsal",Track.Movement);
            for(int i=0;i<=SceneData.moveableEntitiesInCutScene.Count;i++)
            {
                var go=actors[i].source;
                if(!go) { Label(ActorName(i)+"   •   missing preview model",muted);continue;}
                var pose=SceneData.entitySpawnList.Find(x=>x.moveableEntity==i);
                string why=i==0?"Runtime stand-in":pose!=null?"Opening pose activates actor and parents":"Cast activated at start";
                bool visible=true;
                for(var node=go.transform;node;node=node.parent)
                {
                    if(effects.visibility.TryGetValue(node.gameObject,out bool value))
                    {
                        why="Action on "+node.name;
                        if(!value) {visible=false;break;}
                    }
                    else if(pose==null && i>0 && node!=go.transform && !node.gameObject.activeSelf)
                    {visible=false;why="Inactive parent "+node.name;break;}
                }
                if(i>0 && pose!=null && phase==Phase.Return)
                {visible=pose.keepActiveAfterCutscene;why="Keep active after cutscene "+(visible?"on":"off");}
                if(i>0 && phase==Phase.Before) {visible=go.activeInHierarchy;why="Original hierarchy";}
                Label($"{ActorName(i)}   ·   {(visible?"Visible":"Hidden")}   ·   {why}",EditorStyles.wordWrappedMiniLabel);
            }
            Label("Visibility excludes occlusion and gameplay-only calls.",muted);
        }

        // Let cameras and movement continue while a reader holds a line.
        void ExtendReading(float next)
        {
            if(!manual || page!=Page.Timeline || beats.Count==0)return;
            var b=CurrentBeat;
            float begin=b.speechStart;
            foreach(var line in b.lines)
            {
                if(cursor<b.start+line.until)
                {
                    if(next>=b.start+line.until-.03f)
                    {
                        readings[(b.segment,line.row)]=Mathf.Max(line.until+.5f,next-b.start+.25f)-begin;
                        Plan();
                    }
                    return;
                }
                begin=line.until;
            }
        }
        void ManualPrompt(Beat beat)
        {
            if(!manual || cursor<beat.start+beat.speechStart)return;
            float begin=beat.speechStart;
            foreach(var line in beat.lines)
            {
                if(cursor>=beat.start+line.until) {begin=line.until;continue;}
                using(new VerticalScope(card))
                {
                    Label(DialogueTitle(beat.segment.cutsceneDialogue,line.row),EditorStyles.wordWrappedLabel);
                    var links=Links(line.row).ToList();
                    for(int i=0;i<Mathf.Max(1,links.Count);i++)
                    {
                        bool valid=links.Count==0 || links[i].row>=0 && links[i].row<rows.Count;
                        using(new EditorGUI.DisabledScope(!valid))
                        if(Button(links.Count==0?"Continue":links[i].text,Height(26)))
                        {
                            if(links.Count>0) choices[line.row]=i;
                            float duration=Mathf.Max(.01f,cursor-beat.start-begin);
                            readings[(beat.segment,line.row)]=duration;
                            float resume=beat.start+begin+duration+.001f;
                            ClearBoard();
                            Plan();
                            StartRehearsal(Mathf.Min(Total,resume));
                            GUIUtility.ExitGUI();
                        }
                    }
                }
                break;
            }
        }
    }
}
