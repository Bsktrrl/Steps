using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        bool compose, secondSubject, openingOptions;
        int subjectA, subjectB;
        float aimHeight=1, shotDistance=4, azimuth=30, elevation=12;
        bool aimAtEnd;

        void ComposeShot(SerializedProperty camera)
        {
            compose=EditorGUILayout.Foldout(compose,"Frame the cast   /   build a camera pose",true);
            if(!compose) return;
            using(new VerticalScope(card))
            {
                string[] names=Enumerable.Range(0,SceneData.moveableEntitiesInCutScene.Count+1).Select(ActorName).ToArray();
                subjectA=EditorGUILayout.Popup("Subject",Mathf.Clamp(subjectA,0,names.Length-1),names);
                secondSubject=Toggle(secondSubject,"Frame two actors together");
                if(secondSubject) subjectB=EditorGUILayout.Popup("Second subject",Mathf.Clamp(subjectB,0,names.Length-1),names);
                bool Missing(int i)=>i>0 && !SceneData.moveableEntitiesInCutScene[i-1];
                if(Missing(subjectA) || secondSubject && Missing(subjectB)) {Warn("Assign the selected actor in Cast & spawn.");return;}
                var beat=beats[segmentIndex];
                aimAtEnd=EditorGUILayout.Toggle("Use final actor positions",aimAtEnd);
                float time=aimAtEnd?Mathf.Max(beat.start,beat.End-.0001f):beat.start;
                var a=actors[subjectA].At(time,out _);
                Vector3 focus=a.position;
                if(secondSubject) focus=(focus+actors[subjectB].At(time,out _).position)*.5f;
                using(new HorizontalScope())
                {
                    if(Button("Close-up")) {shotDistance=1.5f;azimuth=15;elevation=4;}
                    if(Button("Medium")) {shotDistance=3f;azimuth=25;elevation=8;}
                    if(Button("Wide")) {shotDistance=7;azimuth=35;elevation=18;}
                    if(Button("Overhead")) {shotDistance=6;azimuth=0;elevation=80;}
                    if(Button("Reverse")) azimuth=Mathf.DeltaAngle(0,azimuth+180);
                }
                aimHeight=EditorGUILayout.Slider("Aim height",aimHeight,-1,5);
                shotDistance=EditorGUILayout.Slider("Distance",shotDistance,.25f,30);
                azimuth=EditorGUILayout.Slider("Around subject",azimuth,-180,180);
                elevation=EditorGUILayout.Slider("Elevation",elevation,-80,89);
                focus+=Vector3.up*aimHeight;
                var rotation=Quaternion.Euler(elevation,a.rotation.eulerAngles.y+180+azimuth,0);
                var pose=new Pose(focus-rotation*Vector3.forward*shotDistance,rotation);
                void Write(string name)
                {
                    var dest=camera.FindPropertyRelative(name);
                    dest.FindPropertyRelative("cameraPos").vector3Value=pose.position;
                    dest.FindPropertyRelative("cameraRot").vector3Value=pose.rotation.eulerAngles;
                }
                using(new HorizontalScope())
                {
                    var view=SceneView.lastActiveSceneView;
                    using(new EditorGUI.DisabledScope(!view || view.in2DMode || view.orthographic))
                        if(Button("Try in Scene view")) {StopPreview(); FramePose(pose);}
                    if(Button("Use as start"))
                    {
                        camera.FindPropertyRelative("startCameraPosRotFromLast").boolValue=false;
                        Write("cutsceneCameraStart");
                    }
                    if(Button("Use as end")) Write("cutsceneCameraEnd");
                }
                Note("Uses a snapshot of the rehearsal positions. For continuous tracking use Follow or Look at subject under motion & effects.");
            }
        }

        void CastOverview()
        {
            openingOptions=EditorGUILayout.Foldout(openingOptions,"Staging   /   actor visibility and references",true);
            if(!openingOptions)return;
            using(new VerticalScope(card))
            {
                for(int index=0;index<=SceneData.moveableEntitiesInCutScene.Count;index++)
                {
                    var go=index==0?null:SceneData.moveableEntitiesInCutScene[index-1];
                    var pose=SceneData.entitySpawnList.Find(p=>p.moveableEntity==index);
                    using(new HorizontalScope())
                    {
                        Label(ActorName(index),strong);
                        string state=index==0?"Runtime player":!go?"Missing":pose!=null?
                            (pose.keepActiveAfterCutscene?"Visible → stays":"Visible → hidden"):
                            (go.activeInHierarchy?"Active":"Inactive");
                        Label(state,muted,Width(127));
                        using(new EditorGUI.DisabledScope(!go))
                            if(Button("Locate",Width(59))) EditorGUIUtility.PingObject(go);
                        using(new EditorGUI.DisabledScope(pose!=null))
                            if(Button("+ Opening pose",Width(113)))
                                Change("Stage actor",()=>SceneData.entitySpawnList.Add(new CutsceneEntitySpawn{moveableEntity=index}));
                    }
                    var used=beats.Where(b=>b.segment.characterMovementList.Any(p=>p.moveableEntity==index) ||
                        go && b.segment.cutsceneDialogue.actor && b.segment.cutsceneDialogue.actor.transform.IsChildOf(go.transform));
                    Label("Movement or speech in    "+string.Join("   ",used.Select(b=>b.index.ToString("00"))),muted);
                }
            }
        }

        void ProductionSummary()
        {
            if(beats.Count==0) return;
            using(new VerticalScope(card))
            {
                int approved=beats.Count(b=>Memo(b.index)?.status==StudioNotebook.Status.Approved);
                using(new HorizontalScope())
                {
                    Label($"{beats.Count} segments",strong);
                    Label($"{beats.Sum(b=>b.lines.Count)} dialogue lines",strong);
                    Label($"~{Total:0.00} s",strong);
                    Label($"{approved} approved",strong);
                }
                var strip=EditorGUILayout.GetControlRect(false,29);
                foreach(var b in beats)
                {
                    var r=new Rect(strip.x+strip.width*b.start/Total,strip.y,Mathf.Max(1,strip.width*b.length/Total-1),strip.height);
                    var color=Memo(b.index)?.status switch
                    {
                        StudioNotebook.Status.Approved=>Hue(Track.Sound),
                        StudioNotebook.Status.Revisit=>Hue(Track.Functions),
                        StudioNotebook.Status.InReview=>Hue(Track.Movement),
                        _=>Hue(Track.Camera)
                    };
                    EditorGUI.DrawRect(r,Alpha(color,.24f));
                    EditorGUI.DrawRect(new Rect(r.x,r.yMax-2,r.width,2),color);
                    GUI.Label(r,r.width>24?b.index.ToString("00"):"",Centered(true));
                    EditorGUIUtility.AddCursorRect(r,MouseCursor.Link);
                    if(GUI.Button(r,new GUIContent("",$"{SegmentName(b.segment)}  •  {b.length:0.00} s"),GUIStyle.none))
                        EditBeat(b.index);
                }
                Label("Select a segment above to edit it. Width shows estimated time on screen.",muted);
            }
        }

        string FinishSummary(Beat beat)
        {
            var s=beat.segment;
            float end=beat.bars.Select(x=>x.at+x.duration).DefaultIfEmpty().Max();
            if(s.minimumDuration>end+.001f) return $"Minimum length   {s.minimumDuration:0.00} s";
            if(end==0) return $"Hold   {s.waitTimeAfter:0.00} s";
            var last=beat.bars.Where(x=>Mathf.Abs(x.at+x.duration-end)<.001f)
                .Select(x=>BarTitle(beat,x.track,x.path)).Distinct();
            return $"Last   {string.Join(" + ",last)}   at +{end:0.00} s";
        }

        void ExportBoard()
        {
            string path=EditorUtility.SaveFilePanel("Export printable shot list","",SceneData.TriggerPoint_ToStartCutscene.ToString(),"html");
            if(string.IsNullOrEmpty(path)) return;
            try
            {
                File.WriteAllText(path,BoardHtml(),new UTF8Encoding(false));
                ShowNotification(new GUIContent("Shot list exported"));
            }
            catch(Exception error) {EditorUtility.DisplayDialog("Export failed",error.Message,"Close");}
        }

        string BoardHtml()
        {
            string Encode(string s)=>System.Net.WebUtility.HtmlEncode(s??"");
            var html=new StringBuilder("<!doctype html><html lang='en'><meta charset='utf-8'><title>Steps • Shot list</title>"+
                "<style>body{margin:4% auto;width:90%;max-width:970px;font:15px/1.55 system-ui;color:#142431}"+
                "article{display:flex;gap:22px;padding:20px 0;border-top:1px solid #9eb6be;break-inside:avoid}"+
                "img{width:34%;height:auto;align-self:flex-start}h2,p{margin:0 0 7px}h2{font-size:18px}"+
                "small{color:#22665c}aside{white-space:pre-wrap;color:#435769}div{overflow-wrap:anywhere}</style><body>");
            html.Append($"<small>STEPS &nbsp; / &nbsp; {Encode(manager.gameObject.scene.name)}</small><h1>{Encode(SceneData.TriggerPoint_ToStartCutscene.ToString())}</h1>");
            html.Append($"<p>{beats.Count} segments • ~{Total:0.00} seconds • Estimated rehearsal timing for the selected route</p>");
            foreach(var b in beats)
            {
                html.Append("<article>");
                if(frames.TryGetValue(b.index,out var image) && image)
                    html.Append("<img alt='Storyboard frame' src='data:image/png;base64,"+Convert.ToBase64String(image.EncodeToPNG())+"'>");
                var memo=Memo(b.index);
                html.Append($"<div><small>{b.start:0.00} – {b.End:0.00} s &nbsp; / &nbsp; {memo?.status??StudioNotebook.Status.Draft}</small>");
                html.Append($"<h2>{b.index:00} &nbsp; {Encode(SegmentName(b.segment))}</h2>");
                foreach(var bar in b.bars.OrderBy(x=>x.at))
                    html.Append($"<p>+{bar.at:0.00} &nbsp; {bar.track} &nbsp; {Encode(BarTitle(b,bar.track,bar.path))}</p>");
                foreach(var line in b.lines)
                    html.Append($"<p><b>{Encode(b.segment.cutsceneDialogue.speakerName.ToString())}</b> &nbsp; {Encode(Line(line.row))}</p>");
                html.Append($"<aside>{Encode(memo?.notes)}</aside></div></article>");
            }
            return html.Append("</body></html>").ToString();
        }
    }
}
