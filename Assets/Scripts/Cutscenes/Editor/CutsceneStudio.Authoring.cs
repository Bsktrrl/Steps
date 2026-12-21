using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        // Session only. JSON retains Unity instance IDs while this cutscene is open.
        string trackPayload;
        Track copiedTrack;
        CutScenes sourceScene;
        int copiedIndex;
        static bool IsShotAction(FunctionCall call)
        {
            var evt=call.functionToActivate;
            return Enumerable.Range(0,evt.GetPersistentEventCount()).Any(i=>evt.GetPersistentTarget(i) is StudioShot);
        }

        void TrackShelf()
        {
            if(track==Track.Overview) return;
            using(new HorizontalScope())
            {
                var b=beats[segmentIndex];
                float end=b.bars.Where(x=>x.track==track).Select(x=>x.at+x.duration).DefaultIfEmpty().Max();
                Label(end>0?$"Estimated finish   +{end:0.00} s":"No timed activity",muted);
                FlexibleSpace();
                string scope=track==Track.Camera?"Base camera only. Shot effects stay in place.":
                    track==Track.Functions?"Timed calls only. Studio shot bindings stay in place.":"Copy this track within the current cutscene.";
                if(Button(new GUIContent("Copy track",scope),EditorStyles.miniButton,Width(82)))
                {
                    copiedTrack=track;
                    sourceScene=SceneData;
                    trackPayload=JsonUtility.ToJson(Segment);
                    copiedIndex=segmentIndex;
                }
                using(new EditorGUI.DisabledScope(trackPayload==null || copiedTrack!=track || sourceScene!=SceneData))
                {
                    if(Button(new GUIContent("Paste",scope),EditorStyles.miniButton,Width(58)) &&
                        EditorUtility.DisplayDialog($"Replace {track}?", $"Replace this track with the copy from segment {copiedIndex:00}?\n{scope}", "Replace","Cancel"))
                        PasteTrack(false);
                    if((track==Track.Movement || track==Track.Functions) && Button("Append",EditorStyles.miniButton,Width(63)))
                        PasteTrack(true);
                }
            }
        }

        void PasteTrack(bool append)
        {
            var source=JsonUtility.FromJson<CutSceneSegment>(trackPayload);
            Change("Paste "+track,()=>
            {
                switch(track)
                {
                    case Track.Camera: Segment.cutSceneCameraMovement=source.cutSceneCameraMovement;break;
                    case Track.Movement:
                        if(!append) Segment.characterMovementList.Clear();
                        Segment.characterMovementList.AddRange(source.characterMovementList);
                        break;
                    case Track.Dialogue: Segment.cutsceneDialogue=source.cutsceneDialogue;break;
                    case Track.Sound: Segment.sound=source.sound;break;
                    case Track.Functions:
                        if(!append) Segment.functionCall_List.RemoveAll(call=>!IsShotAction(call));
                        Segment.functionCall_List.AddRange(source.functionCall_List.Where(call=>!IsShotAction(call)));
                        break;
                }
            });
        }

        int inspectCommand=-1;
        string TileWarning(Vector3 pos,GameObject actor)
        {
            var physics=manager.gameObject.scene.GetPhysicsScene();
            if(!physics.IsValid()) return "";
            var hits=new Collider[24];
            bool Solid(Vector3 center,Vector3 size)
            {
                int n=physics.OverlapBox(center,size,hits,Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)
                    if(!actor || !hits[i].transform.IsChildOf(actor.transform))return true;
                return false;
            }
            if(Solid(pos+Vector3.up*.38f,new Vector3(.24f,.25f,.24f)))return "Blocked?";
            return Solid(pos-Vector3.up*.5f,new Vector3(.23f,.49f,.23f))?"":"No support?";
        }

        static void FootArrow(Pose pose, Color color,float length)
        {
            using(new Handles.DrawingScope(color))
            {
                var p=pose.position+Vector3.up*.1f;
                Handles.ArrowHandleCap(0,p,pose.rotation,length,EventType.Repaint);
            }
        }

        int pathRepeat=1, paintPath=-1, paintSegment=-1;
        void PathTools(int index,SerializedProperty steps)
        {
            using(new HorizontalScope())
            {
                Label("Repeat",muted,Width(46));
                pathRepeat=EditorGUILayout.IntSlider(pathRepeat,1,16,MaxWidth(182));
                FlexibleSpace();
                using(new EditorGUI.DisabledScope(steps.arraySize==0))
                {
                    if(Button("Mirror left / right",Width(114)))
                    {
                        for(int i=0;i<steps.arraySize;i++)
                        {
                            var item=steps.GetArrayElementAtIndex(i);
                            item.intValue=(int)Mirror((CharacterMovementDirections)item.intValue);
                        }
                        FinishEdit();
                    }
                    if(Button("Undo last step",Width(103))) {steps.arraySize--; FinishEdit();}
                }
            }
            if(!beats[segmentIndex].pathEnds.TryGetValue(index,out var end)) return;
            using(new HorizontalScope())
            {
                Label($"Finish   {end.position:F1}    •    heading {end.rotation.eulerAngles.y:0}°",muted);
                bool active=paintSegment==segmentIndex && paintPath==index;
                if(Toggle(active,"Extend in Scene view",EditorStyles.miniButton,Width(150))!=active)
                {
                    inspectCommand=-1;
                    paintPath=active?-1:index;
                    paintSegment=segmentIndex;
                    SceneView.RepaintAll();
                }
            }
            if(paintPath==index && paintSegment==segmentIndex)
                Note("Click an adjacent disc in Scene view to append a local walk command. Choose a command number to see its starting direction. Red warnings use nearby colliders. Verify traversal in Play Mode.");
        }
        static CharacterMovementDirections Mirror(CharacterMovementDirections d) => d switch
        {
            CharacterMovementDirections.Left=>CharacterMovementDirections.Right,
            CharacterMovementDirections.Right=>CharacterMovementDirections.Left,
            CharacterMovementDirections.TurnLeft=>CharacterMovementDirections.TurnRight,
            CharacterMovementDirections.TurnRight=>CharacterMovementDirections.TurnLeft,
            _=>d
        };

        void PaintMovement()
        {
            if(page!=Page.Segment || track!=Track.Movement || EditorApplication.isPlayingOrWillChangePlaymode ||
                !manager || paintSegment!=segmentIndex || segmentIndex>=beats.Count || paintPath<0 ||
                !beats[segmentIndex].pathEnds.TryGetValue(paintPath,out var end)) return;
            using(new Handles.DrawingScope(Hues[(int)Track.Movement]))
            {
                var b=beats[segmentIndex];
                var actor=actors[b.segment.characterMovementList[paintPath].moveableEntity];
                if(Event.current.type==EventType.Repaint)
                {
                    foreach(var pair in b.feet)
                    {
                        if(pair.Key.path!=paintPath)continue;
                        var (a,z)=pair.Value;
                        bool turn=a.position==z.position;
                        var warning=turn?"":TileWarning(z.position,actor.source);
                        var color=warning.Length==0?Hues[(int)Track.Movement]:Color.red;
                        if(turn) Handles.DrawWireArc(a.position,Vector3.up,a.forward,Vector3.SignedAngle(a.forward,z.forward,Vector3.up),.32f);
                        else Handles.DrawAAPolyLine(3,a.position,z.position);
                        FootArrow(new Pose(a.position,z.rotation),color,.54f);
                        if(warning.Length>0) Handles.Label(z.position+Vector3.up*.4f,warning,new GUIStyle(EditorStyles.boldLabel){normal={textColor=Color.red}});
                        if(pair.Key.command==inspectCommand)
                        {
                            FootArrow(a,Color.cyan,1.15f);
                            Handles.Label(a.position+Vector3.up*.63f,$"Before {inspectCommand:00}   •   forward {a.forward:F1}");
                        }
                    }
                    FootArrow(end,Color.green,.86f);
                    Handles.Label(end.position+Vector3.up*.36f,"Final facing");
                }
                var origin=end.position;
                Handles.DrawWireDisc(origin,Vector3.up,.23f);
                var forward=Vector3.ProjectOnPlane(end.forward,Vector3.up).normalized;
                var right=Vector3.Cross(Vector3.up,forward);
                for(int i=1;i<=4;i++)
                {
                    var next=origin+(i==1?forward:i==2?-forward:i==3?-right:right);
                    var dir=(CharacterMovementDirections)i;
                    Handles.Label(next+Vector3.up*.22f,dir.ToString());
                    if(Handles.Button(next,Quaternion.LookRotation(Vector3.up),.15f,.22f,Handles.CircleHandleCap))
                        Change("Extend movement path",()=>Segment.characterMovementList[paintPath].characterMovement.Add(dir));
                }
            }
        }

        string lineQuery="";
        bool parallelText;
        int comparison=1;
        void DialogueTools(int index)
        {
            using(new VerticalScope(card))
            {
                Section("Read-through",Track.Dialogue);
                using(new HorizontalScope())
                {
                    parallelText=Toggle(parallelText,"Compare translation",Width(156));
                    using(new EditorGUI.DisabledScope(!parallelText))
                        comparison=EditorGUILayout.Popup(comparison,languages);
                    if(Button("Open CSV",Width(88))) AssetDatabase.OpenAsset(cachedSheet);
                }
                if(index<0 || index>=rows.Count || !startRows.Contains(index)) return;
                if(Segment.cutsceneDialogue.speakerName==NPCs.None) return;
                var route=Route(index).ToArray();
                int Count(int lang)=>route.Sum(i=>rows[i][TextColumns[lang]].Trim().Length);
                Label($"{route.Length} lines on selected route    •    {Count(language)} characters    •    ~{beats[segmentIndex].speechEnd-beats[segmentIndex].speechStart:0.0} s in rehearsal",muted);
                if(!parallelText) return;
                foreach(int row in route)
                {
                    using(new HorizontalScope())
                    {
                        Label(row.ToString("00"),caption,Width(26));
                        foreach(int lang in new[]{language,comparison})
                        {
                            using(new VerticalScope(EditorStyles.helpBox,ExpandWidth(true)))
                            {
                                Label(languages[lang],muted);
                                var cells=rows[row];
                                string value=cells[TextColumns[lang]].Trim().Trim('"');
                                if(value.Length==0) Warn("Missing translation");
                                else Label(value,EditorStyles.wordWrappedLabel);
                                for(int option=0;option<4;option++)
                                {
                                    string optionText=cells[lang==1?17+4*option:TextColumns[lang]+1+option];
                                    if(!string.IsNullOrWhiteSpace(optionText)) Label("• "+optionText,EditorStyles.wordWrappedMiniLabel);
                                }
                            }
                        }
                    }
                }
            }
        }

        GameObject actionTarget;
        bool quickAction;
        enum StepsAction { IgniteTorch,RevealAbilities,TeleportStepellier,SpawnPlayer }
        StepsAction stepsAction;
        Component[] actionOptions;

        void StepsActions()
        {
            using(new HorizontalScope())
            {
                var select=(StepsAction)EditorGUILayout.EnumPopup(stepsAction);
                if(select!=stepsAction){stepsAction=select;actionOptions=null;}
                if(Button("Find targets",Width(103)))actionOptions=null;
            }
            if(actionOptions==null)
            {
                var type=stepsAction switch
                {
                    StepsAction.IgniteTorch=>typeof(TourchLighting),
                    StepsAction.RevealAbilities=>typeof(AbilityStand),
                    StepsAction.TeleportStepellier=>typeof(StepellierCutsceneShell),
                    _=>typeof(PlayerSpawnIntroCutscene)
                };
                actionOptions=FindObjectsByType(type,FindObjectsInactive.Include,FindObjectsSortMode.None)
                    .OfType<Component>().Where(c=>c.gameObject.scene==manager.gameObject.scene)
                    .OrderBy(c=>c.name).ToArray();
            }
            if(!actionOptions.Any(c=>c)) {Label("No matching target in this scene.",muted);return;}
            var targets=actionOptions.Where(c=>c).ToArray();
            var names=targets.Select(c=>c.name+"   "+c.transform.position.ToString("F1")).ToArray();
            int current=Array.FindIndex(targets,c=>c.gameObject==actionTarget);
            int index=EditorGUILayout.Popup("Matching targets",current+1,new[]{"Choose a target…"}.Concat(names).ToArray())-1;
            if(index!=current)actionTarget=index<0?null:targets[index].gameObject;
        }
        void ActionTools()
        {
            quickAction=EditorGUILayout.Foldout(quickAction,"Quick actions   /   bind a scene object",true);
            if(!quickAction)return;
            using(new VerticalScope(card))
            {
                Section("Steps actions",Track.Functions);
                StepsActions();
                using(new HorizontalScope())
                {
                    actionTarget=(GameObject)EditorGUILayout.ObjectField("Target",actionTarget,typeof(GameObject),true);
                    if(Button("Use selection",Width(104))) actionTarget=Selection.activeGameObject;
                }
                if(!actionTarget || actionTarget.scene!=manager.gameObject.scene)
                {
                    Note("Pick a target from this level. Each shortcut creates a new timed action.");
                    return;
                }
                using(new HorizontalScope())
                {
                    if(Button("+ Show object")) BindAction(e=>UnityEventTools.AddBoolPersistentListener(e,actionTarget.SetActive,true));
                    using(new EditorGUI.DisabledScope(manager.transform.IsChildOf(actionTarget.transform)))
                        if(Button("+ Hide object")) BindAction(e=>UnityEventTools.AddBoolPersistentListener(e,actionTarget.SetActive,false));
                }
                if(actionTarget.TryGetComponent(out TourchLighting torch) && Button("+ Ignite flame"))
                    BindAction(e=>UnityEventTools.AddPersistentListener(e,torch.ActivateFlame));
                if(actionTarget.TryGetComponent(out StepellierCutsceneShell shell) && Button("+ Teleport Stepellier"))
                    BindAction(e=>UnityEventTools.AddPersistentListener(e,shell.TeleportAway));
                if(actionTarget.TryGetComponent(out AbilityStand stand) && Button("+ Reveal abilities"))
                    BindAction(e=>UnityEventTools.AddPersistentListener(e,stand.RevealAbility));
                if(actionTarget.TryGetComponent(out PlayerSpawnIntroCutscene spawn) && Button("+ Play player entrance"))
                    BindAction(e=>UnityEventTools.AddPersistentListener(e,spawn.StartPlayerSpawnCutscene));
            }
        }
        void BindAction(Action<UnityEvent> bind)
        {
            Change("Create timed action",()=>
            {
                var call=new FunctionCall();
                bind(call.functionToActivate);
                Segment.functionCall_List.Add(call);
            });
        }

        double auditionEnd;
        void AudioTools(AudioClip clip, SerializedProperty sound)
        {
            float offset=sound.FindPropertyRelative("startOffset").floatValue;
            float stop=sound.FindPropertyRelative("waitForStop").floatValue;
            float duration=Mathf.Max(0,clip.length-offset);
            if(stop>0) duration=Mathf.Min(duration,stop);
            var trackRect=EditorGUILayout.GetControlRect(false,54);
            EditorGUI.DrawRect(trackRect,Panel);
            var wave=AssetPreview.GetAssetPreview(clip);
            if(wave) GUI.DrawTexture(trackRect,wave,ScaleMode.StretchToFill);
            float scale=trackRect.width/Mathf.Max(.001f,clip.length);
            var range=new Rect(trackRect.x+offset*scale,trackRect.y,duration*scale,trackRect.height);
            EditorGUI.DrawRect(range,Alpha(Hue(Track.Sound),.23f));
            EditorGUI.DrawRect(new Rect(range.x,range.y,2,range.height),Hue(Track.Sound));
            EditorGUI.DrawRect(new Rect(range.xMax-2,range.y,2,range.height),Hue(Track.Sound));
            EditorGUIUtility.AddCursorRect(trackRect,MouseCursor.SlideArrow);
            if(GUI.Button(trackRect,new GUIContent("","Click to set clip start"),GUIStyle.none))
                sound.FindPropertyRelative("startOffset").floatValue=Mathf.Clamp((Event.current.mousePosition.x-trackRect.x)/scale,0,Mathf.Max(0,clip.length-.01f));
            using(new HorizontalScope())
            {
                Label($"{offset:0.00} – {offset+duration:0.00} s    •    {duration:0.00} s audible",muted);
                if(Button("Audition source",Width(115)))
                {
                    Sound(clip,Mathf.Clamp(Mathf.FloorToInt(offset*clip.frequency),0,clip.samples-1));
                    auditionEnd=EditorApplication.timeSinceStartup+duration;
                }
                if(Button("Stop",Width(52))) Sound();
                if(Button("Reset trim",Width(84)))
                {
                    sound.FindPropertyRelative("startOffset").floatValue=0;
                    sound.FindPropertyRelative("waitForStop").floatValue=0;
                }
            }
            Label("Click the strip to set the start. Gain applies in the game. Editor playback uses source volume.",muted);
        }
    }
}
