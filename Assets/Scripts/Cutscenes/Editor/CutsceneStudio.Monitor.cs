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
            auditionEnd=0;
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
            choiceRow=-1;
            Sound();
            StopTransitions();
            DisposeLayouts();
            if(outgoing) {outgoing.Release();DestroyImmediate(outgoing);}
            if(incoming) {incoming.Release();DestroyImmediate(incoming);}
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
            if(auditionEnd>0 && EditorApplication.timeSinceStartup>=auditionEnd) Sound();
            if(!manager || EditorApplication.isPlayingOrWillChangePlaymode || (page!=Page.Timeline && !DockPreview))
            {
                if(stage || running) DisposeStage();
                return;
            }
            if(!running || beats.Count==0) return;
            var now=EditorApplication.timeSinceStartup;
            if(now-lastTick<1.0/30) return;
            var dockBeat = DockPreview ? beats[segmentIndex] : null;
            float elapsed=(float)(now-lastTick)*Rate;
            if(TransitionTick(elapsed))return;
            ExtendReading(cursor+elapsed);
            float limit = dockBeat?.End ?? (loop ? OutTime : Total);
            float next=Mathf.Min(limit,cursor+(float)(now-lastTick)*Rate);
            if(!manual && PauseAtBranch(cursor,next)) { Repaint(); return; }
            cursor=next;
            if (dockBeat != null) shotCursor = Mathf.InverseLerp(dockBeat.start,dockBeat.End,cursor);
            lastTick=now;
            if(audible && Rate==1f)
            {
                if(playingAudio && cursor>=stopAudioAt) Sound();
                var active=sounds.Find(x=>cursor>=x.start && cursor<x.end);
                if(active.clip && !playingAudio)
                {
                    Sound(active.clip,(int)((cursor-active.start+active.offset)*active.clip.frequency));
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
            if(cursor>=limit)
            {
                PauseLive();
                if(fullRun) {phase=Phase.Close;phaseTime=0;running=true;}
                else if(loop && dockBeat==null) StartRehearsal(InTime);
            }
            if (dock) dock.Repaint();
            Repaint();
            SceneView.RepaintAll();
        }
        float previousTick;
        void PauseLive(){running=false;Sound();}
        void StartRehearsal(float time)
        {
            if(choiceRow>=0) {time=choiceTime+.001f;choiceRow=-1;}
            previousTick=cursor=time;
            lastTick=EditorApplication.timeSinceStartup;
            running=true;
        }
        void Seek(float time)
        {
            PauseLive();
            choiceRow=-1;
            StopTransitions();
            cursor=Mathf.Clamp(time,0,Total);
            Repaint();
            SceneView.RepaintAll();
        }

        void RenderBeat(Beat beat,Rect rect,bool capture=false,bool returning=false)
        {
            if(!capture && Event.current.type!=EventType.Repaint) return;
            if(!stage) stage=Transient("Studio • rehearsal",null);
            float t=cursor-beat.start;
            var pose=SampleBeat(beat,t,out var fov,out var tint);
            bool before=!capture && phase==Phase.Before;
            returning|=!capture && phase==Phase.Return;
            bool gameplay=before || returning;
            if(gameplay){pose=GameplayPose(returning,out fov);tint=Color.clear;}
            var line=beat.lines.FindIndex(x=>x.until>t);
            var d=beat.segment.cutsceneDialogue;
            bool speaking=!gameplay && (capture || phase==Phase.Sequence) && t>=beat.speechStart && line>=0;
            var hidden=new List<Renderer>();
            var changedLights=new List<(Light light,bool enabled)>();
            var preview=SampleFunctionEffects(before || phase==Phase.Reveal?-1:cursor);
            for(int slot=1;slot<=SceneData.moveableEntitiesInCutScene.Count;slot++)
            {
                var go=actors[slot].source;
                if(!go)continue;
                var spawn=SceneData.entitySpawnList.Find(s=>s.moveableEntity==slot);
                if(before) preview.visibility[go]=go.activeInHierarchy;
                else if(returning && spawn!=null) preview.visibility[go]=spawn.keepActiveAfterCutscene;
                else if(spawn==null && go.transform.parent && !go.transform.parent.gameObject.activeInHierarchy &&
                    !preview.visibility.ContainsKey(go)) preview.visibility[go]=false;
            }
            try
            {
                for(int i=0;i<actors.Count;i++)
                {
                    var actor=actors[i];
                    if(!actor.source) continue;
                    if(!doubles.TryGetValue(i,out var model))
                        doubles[i]=model=new Double(actor.source,stage,false);
                    bool talks=speaking && d.actor && d.actor.transform.IsChildOf(actor.source.transform);
                    model.Place(actor,before?-1:cursor,talks);
                    if(before)
                    {
                        if(i==0)model.root.SetPositionAndRotation((overrideStart?standIn:playerStart)+actor.offset,HeadingRotation(startHeading));
                        else model.root.SetPositionAndRotation(actor.source.transform.position,actor.source.transform.rotation);
                    }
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
                }
                monitor.aspect=capture && rect.width==0?16f/9:Aspect;
                monitor.transform.SetPositionAndRotation(pose.position,pose.rotation);
                monitor.fieldOfView=Mathf.Clamp(fov,1,179);
                monitor.Render();
                if(capture) return;
                GUI.DrawTexture(rect,frame,ScaleMode.StretchToFill,false);
                bool hasLayout=!gameplay && (speaking || dialogueGuides) &&
                    DialogueOverlay(rect,beat,speaking?beat.lines[line].row:-1,language,0,speaking);
                if(speaking && !hasLayout)
                {
                    var label=new Rect(rect.x+12,rect.yMax-rect.height*.34f,rect.width-24,rect.height*.23f);
                    EditorGUI.DrawRect(label,new Color(0,0,0,.78f));
                    var style=new GUIStyle(EditorStyles.wordWrappedLabel){alignment=TextAnchor.MiddleCenter,normal={textColor=Color.white}};
                    GUI.Label(label,$"{d.speakerName}   •   {Line(beat.lines[line].row)}",style);
                }
                if(tint.a>0) EditorGUI.DrawRect(rect,tint);
                float h=gameplay?0:rect.height*manager.letterboxHeight;
                EditorGUI.DrawRect(new Rect(rect.x,rect.y,rect.width,h),Color.black);
                EditorGUI.DrawRect(new Rect(rect.x,rect.yMax-h,rect.width,h),Color.black);
                Guides(new Rect(rect.x,rect.y+h,rect.width,rect.height-2*h));
                if(letterboxGuides && !gameplay)
                {
                    EditorGUI.DrawRect(new Rect(rect.x,rect.y+h,rect.width,1),Color.yellow);
                    EditorGUI.DrawRect(new Rect(rect.x,rect.yMax-h,rect.width,1),Color.yellow);
                }
                if(phase!=Phase.Sequence)
                {
                    float u=Mathf.SmoothStep(0,1,phaseTime/Mathf.Max(.001f,manager.fadeSeconds));
                    EditorGUI.DrawRect(rect,Alpha(Color.black,phase==Phase.Before || phase==Phase.Close?u:1-u));
                }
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
                if(rows.Count>0 && !manual) pauseChoices=Toggle(pauseChoices,"Pause at choices",EditorStyles.miniButton,Width(120));
                screen=Toggle(screen,"Monitor",EditorStyles.miniButtonLeft,Width(80));
                trail=Toggle(trail,"Ghosts",EditorStyles.miniButtonMid,Width(70));
                audible=Toggle(audible,"Audio",EditorStyles.miniButtonRight,Width(64));
                if(EditorGUI.EndChangeCheck()) DisposeStage();
            }
            using(new HorizontalScope(card))
            {
                if(Button("|<",Width(35))) Seek(0);
                if(Button(running?"Pause":"Play",Width(60))) TogglePlayback();
                EditorGUI.BeginChangeCheck();
                float time=HorizontalSlider(cursor,0,Total);
                if(EditorGUI.EndChangeCheck()) Seek(time);
                Label($"{cursor:0.00}  /  ~{Total:0.00} s",strong,Width(134));
            }
            if(rows.Count>0)
            using(new HorizontalScope())
            {
                bool nextManual=Toggle(manual,"Manual advance",EditorStyles.miniButton,Width(125));
                int selected=EditorGUILayout.Popup(language,languages);
                if(nextManual!=manual || language!=selected)
                {
                    manual=nextManual;
                    language=selected;
                    readings.Clear();
                    Seek(cursor);
                    Plan();
                    GUIUtility.ExitGUI();
                }
            }
            Transport(beat);
            FramingTools();
            var area=EditorGUILayout.GetControlRect(false,screen ? Mathf.Clamp(position.height*.32f,135,395):1);
            float full=area.width;
            area.width=Mathf.Min(area.width,area.height*Aspect);
            area.height=area.width/Aspect;
            area.x+=(full-area.width)*.5f;
            if(screen || trail) RenderBeat(beat,area);
            if(phase==Phase.Sequence)
            {
                if(manual) ManualPrompt(beat);
                else BranchPrompt();
            }
            TranslationFrames(beat);
            RehearsalOptions();
            using(new HorizontalScope())
            {
                Label($"{beat.index:00}   {SegmentName(beat.segment)}",strong);
                FlexibleSpace();
                Label("Zoom",muted,Width(36));
                zoomTimeline=HorizontalSlider(zoomTimeline,1,36,Width(78));
                if(Button("Edit segment",Width(107))) EditBeat(beat.index);
            }
            SequenceCanvas(beat);
            Label("Drag to seek    •    Drag clips to retime    •    Double-click to edit    •    Click a track name to open it",muted);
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
            float time=page==Page.Segment && index==segmentIndex?shotCursor:0;
            if(page==Page.Timeline && index<beats.Count && CurrentBeat.index==index)
                time=Mathf.InverseLerp(beats[index].start,beats[index].End,cursor);
            segmentIndex=index;
            Navigate(Page.Segment,tab);
            shotCursor=time;
            GUIUtility.ExitGUI();
        }
    }
}
