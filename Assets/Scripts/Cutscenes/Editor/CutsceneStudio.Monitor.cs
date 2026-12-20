using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        // Build only a visual skeleton so rehearsal can sample effects without
        // invoking gameplay scripts or animation events on the scene objects.
        sealed class Double
        {
            public Transform root, rig;
            public AnimationClip walk,idle,talk;
            public GameObject original;
            public Renderer[] renderers;
            public bool previewVisibilityApplied;
            public readonly Dictionary<Transform,Transform> nodes=new();
            public Double(GameObject source, Transform parent,bool ghost)
            {
                original=source;
                Transform Copy(Transform src,Transform owner)
                {
                    var dst=Transient(src.name,owner);
                    nodes[src]=dst;
                    dst.localPosition=src.localPosition;
                    dst.localRotation=src.localRotation;
                    dst.localScale=src.localScale;
                    if(src!=source.transform) dst.gameObject.SetActive(src.gameObject.activeSelf);
                    foreach(Transform child in src) Copy(child,dst);
                    return dst;
                }
                root=Copy(source.transform,parent);
                root.localScale=source.transform.lossyScale;
                Transform Match(Transform src) => src && nodes.TryGetValue(src,out var dst)?dst:null;
                foreach(var r in source.GetComponentsInChildren<Renderer>(true))
                {
                    var go=nodes[r.transform].gameObject;
                    Renderer copy;
                    if(r is SkinnedMeshRenderer skinRenderer)
                    {
                        var mesh=go.AddComponent<SkinnedMeshRenderer>();
                        mesh.sharedMesh=skinRenderer.sharedMesh;
                        mesh.bones=skinRenderer.bones.Select(Match).ToArray();
                        mesh.rootBone=Match(skinRenderer.rootBone);
                        mesh.updateWhenOffscreen=true;
                        copy=mesh;
                    }
                    else if(r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter))
                    {
                        go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                        copy=go.AddComponent<MeshRenderer>();
                    }
                    else continue;
                    copy.sharedMaterials=r.sharedMaterials;
                    copy.enabled=r.enabled;
                    if(ghost)
                    {
                        var properties=new MaterialPropertyBlock();
                        properties.SetColor("_BaseColor",Color.cyan);
                        properties.SetColor("_Color",Color.cyan);
                        properties.SetColor("_EmissionColor",Color.cyan*.4f);
                        copy.SetPropertyBlock(properties);
                        copy.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                renderers=root.GetComponentsInChildren<Renderer>(true);
                var anim=source.GetComponentInChildren<Animator>(true);
                rig=anim?Match(anim.transform):root;
                if(anim)
                {
                    var clone=rig.gameObject.AddComponent<Animator>();
                    clone.avatar=anim.avatar;
                    clone.fireEvents=false;
                    clone.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                }
                var clips=anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips :
                    AssetDatabase.LoadAllAssetsAtPath("Assets/- Asset Store/Custom/Characters/Source/Animations.fbx").OfType<AnimationClip>().ToArray();
                AnimationClip Clip(string key)=>clips.FirstOrDefault(c=>c && c.name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0);
                walk=Clip("walking")??Clip("walk");
                idle=Clip("none_loop")??Clip("idle");
                talk=Clip("talk");
            }
            public void Place(ActorPlan actor,float time,bool speaking)
            {
                var pose=actor.At(time,out float stride);
                var clip=stride>=0 && walk?walk:speaking && talk?talk:idle;
                if (clip && clip.length>0) clip.SampleAnimation(rig.gameObject,stride>=0 ? stride*clip.length:time%clip.length);
                root.SetPositionAndRotation(pose.position+actor.offset,pose.rotation);
            }
        }

        static Transform Transient(string name,Transform parent)
        {
            var obj=new GameObject(name){hideFlags=HideFlags.HideAndDontSave};
            if(parent) obj.transform.SetParent(parent,false);
            return obj.transform;
        }

        Transform stage;
        Camera monitor;
        RenderTexture frame;
        readonly Dictionary<int,Double> doubles=new(), ghosts=new();
        bool running, screen=true, trail=true, audible, previewSettings;
        double lastTick;
        AudioClip footfall;
        float stopAudioAt;
        bool playingAudio;
        static readonly Type AudioUtilType=typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        void Sound(AudioClip clip=null,int offset=0)
        {
            if(!playingAudio && !clip) return;
            try
            {
                const BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
                if(playingAudio) AudioUtilType?.GetMethod("StopAllPreviewClips",flags)?.Invoke(null,null);
                playingAudio=false;
                if(!clip) return;
                var play=AudioUtilType?.GetMethod("PlayPreviewClip",flags,null,new[]{typeof(AudioClip),typeof(int),typeof(bool)},null);
                if(play==null) throw new MissingMethodException();
                play.Invoke(null,new object[]{clip,offset,false});
                playingAudio=true;
            }
            catch(Exception)
            {
                audible=false;
                ShowNotification(new GUIContent("Audio preview unavailable in this editor"));
            }
        }

        void DisposeStage()
        {
            running=false;
            Sound();
            if(monitor) monitor.targetTexture=null;
            if(frame) {frame.Release();DestroyImmediate(frame);}
            if(stage) DestroyImmediate(stage.gameObject);
            stage=null;
            doubles.Clear();
            ghosts.Clear();
            rehearsalModels.Clear();
            rehearsalLights.Clear();
        }
        void OnPlayState(PlayModeStateChange state) { DisposeStage(); StopPreview(); }
        void BeforeSave(UnityEngine.SceneManagement.Scene scene,string path)
        {
            DisposeStage();
            if(manager && scene==manager.gameObject.scene) managerKey=null;
        }

        void UpdateLive()
        {
            if(!manager || EditorApplication.isPlayingOrWillChangePlaymode || (page!=Page.Timeline && !DockPreview))
            {
                if(stage || running) DisposeStage();
                return;
            }
            if(!running) return;
            var now=EditorApplication.timeSinceStartup;
            if(now-lastTick<1.0/30) return;
            var dockBeat = DockPreview ? beats[segmentIndex] : null;
            float limit = dockBeat?.End ?? Total;
            cursor=Mathf.Min(limit,cursor+(float)(now-lastTick));
            if (dockBeat != null) shotCursor = Mathf.InverseLerp(dockBeat.start,dockBeat.End,cursor);
            lastTick=now;
            if(audible)
            {
                if(playingAudio && cursor>=stopAudioAt) Sound();
                var active=sounds.Find(x=>cursor>=x.start && cursor<x.end);
                if(active.clip && !playingAudio)
                {
                    Sound(active.clip,(int)((cursor-active.start)*active.clip.frequency));
                    stopAudioAt=active.end;
                }
                if(!active.clip && actors.Count>0 && actors[0].steps.Any(x=>x.end>x.at && x.end>previousTick && x.end<=cursor))
                {
                    if(!footfall) footfall=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Player/StepSounds/Wood/fs_wood_01.wav");
                    Sound(footfall);
                    stopAudioAt=cursor+(footfall?footfall.length:0);
                }
            }
            previousTick=cursor;
            if(cursor>=limit) PauseLive();
            if (dock) dock.Repaint();
            Repaint();
            SceneView.RepaintAll();
        }
        float previousTick;
        void PauseLive(){running=false;Sound();}
        void StartRehearsal(float time)
        {
            previousTick=cursor=time;
            lastTick=EditorApplication.timeSinceStartup;
            running=true;
        }
        void Seek(float time)
        {
            PauseLive();
            cursor=Mathf.Clamp(time,0,Total);
            Repaint();
            SceneView.RepaintAll();
        }

        void RenderBeat(Beat beat,Rect rect,bool capture=false)
        {
            if(!capture && Event.current.type!=EventType.Repaint) return;
            if(!stage) stage=Transient("Studio • rehearsal",null);
            float t=cursor-beat.start;
            var pose=SampleBeat(beat,t,out var fov,out var tint);
            var line=beat.lines.FindIndex(x=>x.until>t);
            var d=beat.segment.cutsceneDialogue;
            bool speaking=t>=d.waitTime_Dialogue && line>=0;
            var hidden=new List<Renderer>();
            var changedLights=new List<(Light light,bool enabled)>();
            var preview=SampleFunctionEffects(cursor);
            try
            {
                for(int i=0;i<actors.Count;i++)
                {
                    var actor=actors[i];
                    if(!actor.source) continue;
                    if(!doubles.TryGetValue(i,out var model))
                        doubles[i]=model=new Double(actor.source,stage,false);
                    bool talks=speaking && d.actor && d.actor.transform.IsChildOf(actor.source.transform);
                    model.Place(actor,cursor,talks);
                    ApplyFunctionEffects(model,preview,true);
                    if(trail && actor.steps.Count>0)
                    {
                        if(!ghosts.TryGetValue(i,out var ghost)) ghosts[i]=ghost=new Double(actor.source,stage,true);
                        ghost.Place(actor,beat.End-.0001f,false);
                        ghost.root.gameObject.SetActive(page==Page.Timeline && !running && Vector3.Distance(ghost.root.position,model.root.position)>.02f);
                        foreach(var r in ghost.renderers) Hide(r);
                    }
                    if(screen && i!=0) foreach(var r in actor.source.GetComponentsInChildren<Renderer>()) Hide(r);
                }
                if(!screen) return;
                RenderFunctionEffects(preview,Hide,changedLights);
                if(!monitor)
                {
                    monitor=Transient("Studio • camera",stage).gameObject.AddComponent<Camera>();
                    monitor.enabled=false;
                    monitor.nearClipPlane=.05f;
                    monitor.farClipPlane=500;
                    frame=new RenderTexture(768,432,24){hideFlags=HideFlags.HideAndDontSave};
                    monitor.targetTexture=frame;
                    monitor.aspect=16f/9;
                }
                monitor.transform.SetPositionAndRotation(pose.position,pose.rotation);
                monitor.fieldOfView=Mathf.Clamp(fov,1,179);
                monitor.Render();
                if(capture) return;
                GUI.DrawTexture(rect,frame,ScaleMode.StretchToFill,false);
                if(speaking)
                {
                    var label=new Rect(rect.x+12,rect.yMax-rect.height*.34f,rect.width-24,rect.height*.23f);
                    EditorGUI.DrawRect(label,new Color(0,0,0,.78f));
                    var style=new GUIStyle(EditorStyles.wordWrappedLabel){alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white}};
                    GUI.Label(label,$"{d.speakerName}   •   {Line(beat.lines[line].row)}",style);
                }
                if(tint.a>0) EditorGUI.DrawRect(rect,tint);
                float h=rect.height*manager.letterboxHeight;
                EditorGUI.DrawRect(new Rect(rect.x,rect.y,rect.width,h),Color.black);
                EditorGUI.DrawRect(new Rect(rect.x,rect.yMax-h,rect.width,h),Color.black);
            }
            finally
            {
                foreach(var r in hidden) if(r) r.forceRenderingOff=false;
                foreach(var (light,enabled) in changedLights) if(light) light.enabled=enabled;
            }
            void Hide(Renderer r)
            {
                if(!r || r.forceRenderingOff) return;
                hidden.Add(r);
                r.forceRenderingOff=true;
            }
        }

        float zoomTimeline=1;
        Vector2 timelineScroll;
        int movingBar;
        float initialMouse,initialDelay,units;
        void DrawTimeline()
        {
            if(beats.Count==0) {Note("Add a segment to rehearse the sequence.");return;}
            var beat=CurrentBeat;
            using(new HorizontalScope())
            {
                Heading("Rehearsal");
                FlexibleSpace();
                EditorGUI.BeginChangeCheck();
                screen=Toggle(screen,"Monitor",EditorStyles.miniButtonLeft,Width(80));
                trail=Toggle(trail,"Ghosts",EditorStyles.miniButtonMid,Width(70));
                audible=Toggle(audible,"Audio",EditorStyles.miniButtonRight,Width(64));
                if(EditorGUI.EndChangeCheck()) DisposeStage();
            }
            using(new HorizontalScope(card))
            {
                if(Button("|<",Width(35))) Seek(0);
                if(Button(running?"Pause":"Play",Width(60)))
                {
                    if(running) PauseLive();
                    else StartRehearsal(cursor>=Total ? 0f : cursor);
                }
                EditorGUI.BeginChangeCheck();
                float time=HorizontalSlider(cursor,0,Total);
                if(EditorGUI.EndChangeCheck()) Seek(time);
                Label($"{cursor:0.00}  /  ~{Total:0.00} s",strong,Width(134));
            }
            var area=EditorGUILayout.GetControlRect(false,screen ? Mathf.Clamp(position.height*.32f,135,395):1);
            float full=area.width;
            area.width=Mathf.Min(area.width,area.height*16/9);
            area.height=area.width*9/16;
            area.x+=(full-area.width)*.5f;
            RenderBeat(beat,area);
            using(new HorizontalScope())
            {
                Label($"{beat.index:00}   {SegmentName(beat.segment)}",strong);
                FlexibleSpace();
                Label("Zoom",muted,Width(36));
                zoomTimeline=HorizontalSlider(zoomTimeline,1,12,Width(78));
                if(Button("Edit segment",Width(107))) EditBeat(beat.index);
            }
            const float row=23;
            float width=Mathf.Max(390,position.width-Mathf.Clamp(position.width*.25f,208,286)-63);
            var viewport=EditorGUILayout.GetControlRect(false,row*6+43,Width(width));
            float span=(width-94)*zoomTimeline;
            float scale=span/Total;
            if(running && cursor*scale+94-timelineScroll.x>width) timelineScroll.x=cursor*scale;
            if(cursor==0 && running) timelineScroll.x=0;
            timelineScroll=GUI.BeginScrollView(viewport,timelineScroll,new Rect(0,0,span+90,row*6+22));
            float spacing=Mathf.Max(.25f,Mathf.Ceil(55/scale*4)/4);
            for(float tick=0;tick<Total;tick+=spacing)
            {
                float x=90+tick*scale;
                EditorGUI.DrawRect(new Rect(x,row,1,5*row+4),new Color(.5f,.5f,.5f,.25f));
                GUI.Label(new Rect(x+2,6*row,52,20),$"{tick:0.##}s",muted);
            }
            for(int j=1;j<=5;j++)
            {
                var r=new Rect(0,j*row,span+90,row-1);
                EditorGUI.DrawRect(r,Alpha(Hue((Track)j),.08f));
                GUI.Label(new Rect(4,r.y,84,row),Tracks[j],muted);
            }
            foreach(var b in beats)
            {
                float x=90+b.start*scale;
                var head=new Rect(x,0,Mathf.Max(1,b.length*scale-1),row-1);
                EditorGUI.DrawRect(head,Alpha(Hue(Track.Overview),b==beat?.35f:.12f));
                GUI.Label(head,new GUIContent($" {b.index:00}  {SegmentName(b.segment)}",$"{b.length:0.00} seconds"),strong);
                EditorGUI.DrawRect(new Rect(x,0,1,6*row),Color.gray);
                foreach(var bar in b.bars)
                {
                    var r=new Rect(x+bar.at*scale,(int)bar.track*row+4,Mathf.Max(7,bar.duration*scale),row-8);
                    EditorGUI.DrawRect(r,Alpha(Hue(bar.track),.72f));
                    if(bar.path==null) continue;
                    var delay=Segments.GetArrayElementAtIndex(b.index).FindPropertyRelative(bar.path);
                    int id=GUIUtility.GetControlID(FocusType.Passive);
                    EditorGUIUtility.AddCursorRect(r,MouseCursor.SlideArrow);
                    var e=Event.current;
                    if(e.type==EventType.MouseDown && r.Contains(e.mousePosition))
                    {
                        if(e.clickCount==2) EditBeat(b.index,bar.track);
                        GUIUtility.hotControl=movingBar=id;
                        initialMouse=e.mousePosition.x;
                        initialDelay=delay.floatValue;
                        units=scale;
                        Seek(b.start+bar.at);
                        Undo.IncrementCurrentGroup();
                        dragGroup=Undo.GetCurrentGroup();
                        e.Use();
                    }
                    if(movingBar==id && GUIUtility.hotControl==id)
                    {
                        if(e.type==EventType.MouseDrag)
                        {
                            delay.floatValue=Mathf.Max(0,Mathf.Round((initialDelay+(e.mousePosition.x-initialMouse)/units)*20)/20);
                            e.Use();
                        }
                        if(e.type==EventType.MouseUp)
                        {
                            GUIUtility.hotControl=movingBar=0;
                            Undo.CollapseUndoOperations(dragGroup);
                            e.Use();
                        }
                    }
                }
            }
            EditorGUI.DrawRect(new Rect(90+cursor*scale,0,2,row*6),Color.white);
            var evt=Event.current;
            if(evt.type==EventType.MouseDown && evt.mousePosition.x>=90 && evt.mousePosition.y>=0 && evt.mousePosition.y<6*row+21)
            {
                Seek((evt.mousePosition.x-90)/scale);
                evt.Use();
            }
            GUI.EndScrollView();
            Label("Click to seek   •   Drag a bar to retime   •   Double-click to edit",muted);
            previewSettings=EditorGUILayout.Foldout(previewSettings,"Stand-in & timing assumptions",true);
            if(previewSettings)
            {
                EditorGUI.BeginChangeCheck();
                var skins=playerAsset?playerAsset.GetComponent<PlayerManager>()?.playerBody?.transform.Find("Skins"):null;
                if(skins && skins.childCount>0) skin=EditorGUILayout.Popup("Player skin",skin,skins.Cast<Transform>().Select(x=>x.name).ToArray());
                overrideStart=EditorGUILayout.Toggle("Set player start",overrideStart);
                if(overrideStart) standIn=EditorGUILayout.Vector3Field("Before spawn",standIn);
                footfall=(AudioClip)EditorGUILayout.ObjectField("Step sample",footfall,typeof(AudioClip),false);
                readingSpeed=EditorGUILayout.Slider("Characters / s",readingSpeed,5,50);
                walkSpeed=EditorGUILayout.Slider("Blocks / s",walkSpeed,1,12);
                if(EditorGUI.EndChangeCheck()) {DisposeStage();beats.Clear();Repaint();}
                Note("Estimated sequence excludes opening and closing fades. Dialogue follows selected choices. Terrain, player input and custom functions may change timing. Functions are never invoked here. Segment audio takes priority over sample footsteps.");
            }
        }
        int dragGroup;
        void EditBeat(int index,Track tab=Track.Overview)
        {
            segmentIndex=index;
            Navigate(Page.Segment,tab);
            GUIUtility.ExitGUI();
        }
    }
}
