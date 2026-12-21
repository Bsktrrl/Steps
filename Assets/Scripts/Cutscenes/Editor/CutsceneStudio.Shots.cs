using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        static StudioNotebook Book=>StudioNotebook.instance;
        string managerKey;
        string Key=>managerKey??=GlobalObjectId.GetGlobalObjectIdSlow(manager).ToString();
        StudioNotebook.Entry Memo(int i)
        {
            var list=SceneData.cutsceneSegmentList;
            string id=i>=0 && i<list.Count?list[i].studioId:null;
            if(!string.IsNullOrEmpty(id))
            {
                var bound=Book.notes.Find(n=>n.key==Key && n.id==id);
                if(bound!=null)return bound;
            }
            return Book.notes.Find(n=>n.key==Key && string.IsNullOrEmpty(n.id) && n.scene==sceneIndex && n.segment==i);
        }
        void DrawNotes()
        {
            if(string.IsNullOrEmpty(manager.gameObject.scene.path))
            {
                Note("Save the scene to attach names and notes to its permanent ID.");
                return;
            }
            var entry=Memo(segmentIndex);
            if(!string.IsNullOrEmpty(Segment.studioId)) EditorGUILayout.SelectableLabel("Segment ID   "+Segment.studioId,muted,Height(18));
            EditorGUI.BeginChangeCheck();
            var name=EditorGUILayout.TextField("Segment name",entry?.title??"");
            var status=(StudioNotebook.Status)EditorGUILayout.EnumPopup("Production stage",entry?.status??StudioNotebook.Status.Draft);
            bool custom=EditorGUILayout.Toggle("Choose storyboard frame",entry?.customPoster??false);
            float poster=entry?.poster??0;
            if(custom) poster=EditorGUILayout.Slider("Position in segment",poster,0,1);
            Label("Production notes",muted);
            var description=EditorGUILayout.TextArea(entry?.notes??"",EditorStyles.textArea,MinHeight(42));
            if(!EditorGUI.EndChangeCheck()) return;
            BeforeChange();
            Undo.RegisterCompleteObjectUndo(Book,"Edit segment notes");
            if(entry==null)
            {
                entry=new StudioNotebook.Entry{key=Key,scene=sceneIndex,segment=segmentIndex,id=Segment.studioId};
                Book.notes.Add(entry);
            }
            entry.title=name;
            entry.notes=description;
            entry.status=status;
            entry.customPoster=custom;
            entry.poster=poster;
            Book.Persist();
        }

        void ShiftNotes(bool whole,int index,int to,bool copy=false)
        {
            BeforeChange();
            Undo.RegisterCompleteObjectUndo(Book,"Arrange notes");
            foreach(var n in Book.notes.Where(n=>n.key==Key && (whole || n.scene==sceneIndex)).ToArray())
            {
                int x=whole?n.scene:n.segment;
                if(copy && x==index)
                {
                    var duplicate=JsonUtility.FromJson<StudioNotebook.Entry>(JsonUtility.ToJson(n));
                    if(whole) duplicate.scene=to; else duplicate.segment=to;
                    Book.notes.Add(duplicate);
                    continue;
                }
                if(to<0 && x==index) {Book.notes.Remove(n);continue;}
                if(copy || to<0) { if(x>index) x+=copy?1:-1; }
                else if(x==index) x=to;
                else if(index<to && x>index && x<=to) x--;
                else if(index>to && x>=to && x<index) x++;
                if(whole) n.scene=x; else n.segment=x;
            }
            Book.Persist();
        }

        void SplitShots(int start,int count)
        {
            // Unity duplicates event targets by reference. Give the new segment
            // its own component before committing the pending serialized array.
            for(int i=start;i<start+count;i++)
            {
                var id=System.Guid.NewGuid().ToString("N");
                Segments.GetArrayElementAtIndex(i).FindPropertyRelative("studioId").stringValue=id;
                var duplicate=Book.notes.Find(n=>n.key==Key && n.scene==sceneIndex && n.segment==i);
                if(duplicate!=null) {duplicate.id=id; Book.Persist();}
                var calls=Segments.GetArrayElementAtIndex(i).FindPropertyRelative("functionCall_List");
                for(int k=0;k<calls.arraySize;k++)
                {
                    var listeners=calls.GetArrayElementAtIndex(k).FindPropertyRelative("functionToActivate.m_PersistentCalls.m_Calls");
                    for(int j=0;j<listeners.arraySize;j++)
                    {
                        var target=listeners.GetArrayElementAtIndex(j).FindPropertyRelative("m_Target");
                        if(!(target.objectReferenceValue is StudioShot source)) continue;
                        var clone=Undo.AddComponent<StudioShot>(manager.gameObject);
                        EditorUtility.CopySerialized(source,clone);
                        target.objectReferenceValue=clone;
                    }
                }
            }
        }

        string presetName="New shot";
        bool presets;
        void DrawPresets()
        {
            presets=EditorGUILayout.Foldout(presets,"Shot presets   /   relative to opening pose",true);
            if(!presets) return;
            using(new VerticalScope(card))
            {
                var c=Segment.cutSceneCameraMovement;
                bool known=CameraStart(out var pose);
                if(!known) Note("Set the opening pose first.");
                var end=CameraPose(c.cutsceneCameraEnd);
                foreach(var shot in Book.shots.ToArray())
                {
                    using(new HorizontalScope())
                    {
                        Label(shot.title,strong);
                        FlexibleSpace();
                        using(new EditorGUI.DisabledScope(!known))
                            if(Button("Apply",Width(62))) Change("Apply shot",()=>{
                                c.cutsceneCameraEnd.cameraPos=pose.position+pose.rotation*shot.offset;
                                c.cutsceneCameraEnd.cameraRot=(pose.rotation*Quaternion.Euler(shot.rotation)).eulerAngles;
                                c.cameraSpeed=shot.speed;
                                c.travelSeconds=shot.travelSeconds;
                                c.useCustomEase=shot.custom;
                                if(shot.custom && shot.ease!=null) c.ease=new AnimationCurve(shot.ease.keys);
                                c.smoothStart=shot.easeIn; c.smoothEnd=shot.easeOut;
                            });
                        if(Button("Delete",Width(60)))
                        {
                            Undo.RegisterCompleteObjectUndo(Book,"Delete shot preset");
                            Book.shots.Remove(shot);
                            Book.Persist();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
                using(new HorizontalScope())
                {
                    presetName=EditorGUILayout.TextField(presetName);
                    using(new EditorGUI.DisabledScope(!known || string.IsNullOrWhiteSpace(presetName)))
                        if(Button("Save current move",Width(144)))
                        {
                            Undo.RegisterCompleteObjectUndo(Book,"Save shot preset");
                            var inverse=Quaternion.Inverse(pose.rotation);
                            Book.shots.Add(new StudioNotebook.Preset(presetName.Trim(),inverse*(end.position-pose.position),
                                (inverse*end.rotation).eulerAngles,c.cameraSpeed){easeIn=c.smoothStart,easeOut=c.smoothEnd,
                                travelSeconds=c.travelSeconds,custom=c.useCustomEase,ease=c.ease==null?null:new AnimationCurve(c.ease.keys)});
                            Book.Persist();
                        }
                }
                Note("Saves local motion, duration, speed and easing. Targets and effects stay with each segment.");
            }
        }

        void DrawEffects()
        {
            using(new VerticalScope(card))
            {
                Section("Studio shot   /   optional runtime effects",Track.Camera);
                var shot=StudioShot.Find(Segment);
                if(!shot)
                {
                    Note("Adds a separate listener to this scene instance. The base camera and all other tracks stay editable.");
                    if(Button("+ Add motion & effects",Height(25))) Change("Add Studio shot",()=>{
                        var listener=Undo.AddComponent<StudioShot>(manager.gameObject);
                        listener.seconds=segmentIndex<beats.Count && beats[segmentIndex].travel>.01f ? beats[segmentIndex].travel:2;
                        var call=new FunctionCall();
                        UnityEventTools.AddPersistentListener(call.functionToActivate,listener.Play);
                        Segment.functionCall_List.Add(call);
                    });
                    return;
                }
                using var settings=new SerializedObject(shot);
                void Option(string key,string label)=>EditorGUILayout.PropertyField(settings.FindProperty(key),new GUIContent(label));
                Option("path","Movement");
                Option("seconds","Effect duration (s)");
                if(segmentIndex<beats.Count && beats[segmentIndex].travel>0)
                {
                    if(Button($"Match camera travel   /   {beats[segmentIndex].travel:0.00} s"))
                        settings.FindProperty("seconds").floatValue=beats[segmentIndex].travel;
                    if(shot.Length+.01f<beats[segmentIndex].travel) Warn("The base camera keeps moving after these effects finish.");
                }
                Option("easing","Effect easing");
                if(shot.path==StudioShot.Motion.Curve) Option("curveOffset","Midpoint offset");
                if(shot.path==StudioShot.Motion.Bezier)
                {
                    Option("outgoing","Outgoing handle");
                    Option("incoming","Incoming handle");
                    Note("Uses the default end position and two world-space handle offsets. Edit the handles in Scene view.");
                }
                if(shot.IsOrbit)
                {
                    Option("orbitRadius","Radius (world units)");
                    Option("orbitStartAngle","Start angle (degrees)");
                    Option("orbitDegrees","Arc (degrees)");
                    Option("orbitAxis","World axis");
                    Note("Orbit faces its target and uses its own radius, angle and duration.");
                }
                if(shot.path==StudioShot.Motion.Circle)
                {
                    Option("circleAxis","World axis");
                    Option("circleDiameter","Diameter (world units)");
                    Note("Adds one full loop while the camera moves toward its end pose. The loop starts and ends on the base path.");
                }
                if(shot.path==StudioShot.Motion.Follow)
                {
                    Option("followOffset","Follow offset");
                    Option("localOffset","Rotate with actor");
                }
                if(!shot.IsOrbit) Option("lookAt","Look at subject");
                if(shot.NeedsTarget)
                {
                    Option("target","Subject");
                    if(shot.target==StudioShot.Focus.Object) Option("subject","Scene object");
                    if(shot.target==StudioShot.Focus.Entity)
                    {
                        var entities = SceneData.moveableEntitiesInCutScene;
                        var reference = settings.FindProperty("subject");
                        int selected = entities.IndexOf(reference.objectReferenceValue as GameObject) + 1;
                        var names = new[] { "None" }.Concat(entities.Select((entity, i) =>
                            entity ? $"{i + 1}. {entity.name}" : $"{i + 1}. Unassigned")).ToArray();
                        int chosen = EditorGUILayout.Popup("Cutscene entity", selected, names);
                        if(chosen != selected) reference.objectReferenceValue = chosen == 0 ? null : entities[chosen - 1];
                    }
                    if(shot.target==StudioShot.Focus.None) Warn("Choose Player, Entity or Object for this move.");
                    Option("aimOffset","Aim / pivot offset");
                }
                Option("zoom","Animate lens");
                if(shot.zoom)
                {
                    Option("dollyZoom","Dolly zoom");
                    if(shot.dollyZoom) Option("framingHeight","Frame height");
                    else Option("fieldOfView","End FOV");
                }
                Option("shakeDegrees","Shake (degrees)");
                if(shot.shakeDegrees>0) Option("shakeFrequency","Frequency (Hz)");
                Option("fade","Intermediate fade");
                if(shot.fade)
                {
                    Option("fadeColor","Screen color");
                    Option("fadeDelay","Begin at (s)");
                    Option("fadeOut","Cover (s)");
                    Option("hold","Hold (s)");
                    Option("fadeIn","Reveal (s)");
                }
                DrawCues(settings,shot);
                if(settings.hasModifiedProperties) {BeforeChange();settings.ApplyModifiedProperties(); Refresh();}
                if(Button("Remove effects from this segment"))
                    Change("Detach Studio shot",()=>{
                        foreach(var call in Segment.functionCall_List.ToArray())
                        {
                            var evt=call.functionToActivate;
                            for(int i=evt.GetPersistentEventCount()-1;i>=0;i--)
                                if(evt.GetPersistentTarget(i)==shot && evt.GetPersistentMethodName(i)==nameof(StudioShot.Play))
                                {
                                    UnityEventTools.RemovePersistentListener(evt,i);
                                    if(evt.GetPersistentEventCount()==0) Segment.functionCall_List.Remove(call);
                                }
                        }
                        if(!manager.cutScenesList.Any(sc=>sc.cutsceneSegmentList.Any(s=>StudioShot.Find(s)==shot)))
                            Undo.DestroyObjectImmediate(shot);
                    });
            }
        }

        void DrawCues(SerializedObject settings,StudioShot shot)
        {
            Section("Stage cues   /   timed from segment start",Track.Functions);
            var cues=settings.FindProperty("cues");
            for(int j=0;j<shot.cues.Count;j++)
            {
                using(new VerticalScope(card))
                {
                    var entry=cues.GetArrayElementAtIndex(j);
                    var cue=shot.cues[j];
                    using(new HorizontalScope())
                    {
                        Field(entry,"action",$"Action {j:00}");
                        if(Button("Remove",Width(69)))
                        {
                            BeforeChange();
                            cues.DeleteArrayElementAtIndex(j);
                            settings.ApplyModifiedProperties();
                            Refresh();
                            GUIUtility.ExitGUI();
                        }
                    }
                    Label("Estimated timing   ·   Stage effect runs in Play Mode",muted);
                    Field(entry,"delay","Start (s)");
                    if(cue.Tween) Field(entry,"duration","Transition (s)");
                    Field(entry,"condition","Condition");
                    if(cue.condition!=StudioShot.Cue.Gate.Always) Field(entry,"conditionObject","Check this object");
                    bool character=cue.action==StudioShot.Cue.Action.Animation || cue.action==StudioShot.Cue.Action.FacialExpression;
                    if(character || cue.player) Field(entry,"player","Target player body");
                    if(!cue.player) Field(entry,"owner","Target object");
                    switch(cue.action)
                    {
                        case StudioShot.Cue.Action.Animation: Field(entry,"animatorTrigger","Animator trigger");break;
                        case StudioShot.Cue.Action.FacialExpression:
                            Field(entry,"blendShape","Blend shape");
                            Field(entry,"weight","End weight");
                            break;
                        case StudioShot.Cue.Action.Light:
                            Field(entry,"color","End color");
                            Field(entry,"intensity","End intensity");
                            break;
                        case StudioShot.Cue.Action.Music: Field(entry,"volume","End volume");break;
                        case StudioShot.Cue.Action.Particles: Field(entry,"on","Play particles");break;
                        default: Field(entry,"on","Visible");break;
                    }
                }
            }
            if(Button("+ Stage cue"))
            {
                BeforeChange();
                settings.ApplyModifiedProperties();
                Undo.RecordObject(shot,"Add stage cue");
                shot.cues.Add(new StudioShot.Cue());
                PrefabUtility.RecordPrefabInstancePropertyModifications(shot);
                EditorUtility.SetDirty(shot);
                Refresh();
                GUIUtility.ExitGUI();
            }
            if(shot.cues.Count>0) Note("Runtime only. Uses the first matching component on the target or its children. Changes remain in the scene until another cue or gameplay changes them.");
        }

        bool editHandles,rotateHandles;
        void InteractivePath(Pose start,CutSceneCameraMovement c)
        {
            if(!editHandles || segmentIndex>=beats.Count) return;
            var b=beats[segmentIndex];
            void Handle(CutSceneCamera key)
            {
                EditorGUI.BeginChangeCheck();
                var pos=key.cameraPos;
                var rotation=Quaternion.Euler(key.cameraRot);
                if(rotateHandles) rotation=Handles.RotationHandle(rotation,pos);
                else pos=Handles.PositionHandle(pos,Quaternion.identity);
                if(!EditorGUI.EndChangeCheck()) return;
                BeforeChange();
                Undo.RecordObject(manager,"Edit camera path");
                key.cameraPos=pos;
                key.cameraRot=rotation.eulerAngles;
                PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
                EditorUtility.SetDirty(manager);
                data.Update();
                Repaint();
            }
            if(!c.startCameraPosRotFromLast) Handle(c.cutsceneCameraStart);
            if(c.Travels || (b.shot && b.shot.path==StudioShot.Motion.Bezier)) Handle(c.cutsceneCameraEnd);
            foreach(var branch in c.dialogueEndOverrides) Handle(branch.destination);
            if(b.shot && b.shot.path==StudioShot.Motion.Bezier)
            {
                var end=c.cutsceneCameraEnd.cameraPos;
                EditorGUI.BeginChangeCheck();
                var p=Handles.PositionHandle(start.position+b.shot.outgoing,Quaternion.identity);
                var q=Handles.PositionHandle(end+b.shot.incoming,Quaternion.identity);
                Handles.DrawDottedLine(start.position,p,5);
                Handles.DrawDottedLine(end,q,5);
                Handles.Label(p,"Out");
                Handles.Label(q,"In");
                if(EditorGUI.EndChangeCheck())
                {
                    BeforeChange();
                    Undo.RecordObject(b.shot,"Shape camera curve");
                    b.shot.outgoing=p-start.position;
                    b.shot.incoming=q-end;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(b.shot);
                    EditorUtility.SetDirty(b.shot);
                    Repaint();
                }
            }
            if(!b.shot || b.shot.path!=StudioShot.Motion.Curve) return;
            var center=Sample(start,b.to,b.travel>0?Mathf.Clamp01(.5f*b.shot.seconds/b.travel):0,c).position;
            EditorGUI.BeginChangeCheck();
            var point=Handles.PositionHandle(center+b.shot.curveOffset,Quaternion.identity);
            Handles.Label(point,"Bend");
            if(EditorGUI.EndChangeCheck())
            {
                BeforeChange();
                Undo.RecordObject(b.shot,"Bend camera path");
                b.shot.curveOffset=point-center;
                PrefabUtility.RecordPrefabInstancePropertyModifications(b.shot);
                EditorUtility.SetDirty(b.shot);
                Repaint();
            }
        }

        void DrawBoard()
        {
            Heading($"Storyboard   /   {beats.Count} shots    ~{Total:0.0} s");
            if(beats.Count==0) {Note("Add your first segment to start the board.");return;}
            using(new HorizontalScope())
            {
                if(Button("Capture storyboard",Height(25))) CaptureBoard();
                if(Button("Clear frames",Height(25))) ClearBoard();
                if(Button("Export shot list…",Height(25))) ExportBoard();
            }
            Label("Export includes captured images, cues, dialogue and notes in a printable HTML file.",muted);
            int columns=Mathf.Clamp((int)((position.width-260)/260),1,4);
            for(int i=0;i<beats.Count;i+=columns)
            {
                using(new HorizontalScope())
                for(int k=i;k<i+columns;k++)
                {
                    if(k>=beats.Count) {FlexibleSpace();continue;}
                    var b=beats[k];
                    using(new VerticalScope(card,Width((position.width-Mathf.Clamp(position.width*.25f,208,286)-63)/columns)))
                    {
                        Label($"{k:00}   {SegmentName(b.segment)}",strong);
                        var r=GUILayoutUtility.GetAspectRect(16f/9);
                        EditorGUI.DrawRect(r,new Color(.09f,.11f,.15f));
                        if(frames.TryGetValue(k,out var image) && image) GUI.DrawTexture(r,image);
                        else GUI.Label(r,$"   {b.start:0.00} — {b.End:0.00} s",EditorStyles.centeredGreyMiniLabel);
                        Label($"~{b.length:0.00} s   •   {b.segment.cutsceneDialogue.speakerName}   •   {Memo(k)?.status??StudioNotebook.Status.Draft}",muted);
                        Label(Summary(b.segment),EditorStyles.wordWrappedLabel);
                        string notes=Memo(k)?.notes;
                        if(!string.IsNullOrEmpty(notes)) Label(notes,EditorStyles.wordWrappedMiniLabel);
                        using(new HorizontalScope())
                        {
                            if(Button("Rehearse")) {cursor=b.start;Navigate(Page.Timeline);GUIUtility.ExitGUI();}
                            if(Button("Edit")) EditBeat(k);
                        }
                    }
                }
            }
        }

        readonly System.Collections.Generic.Dictionary<int,Texture2D> frames=new();
        void ClearBoard()
        {
            foreach(var texture in frames.Values) if(texture) DestroyImmediate(texture);
            frames.Clear();
        }
        void CaptureBoard()
        {
            ClearBoard();
            bool previous=screen;
            float saved=cursor;
            var active=RenderTexture.active;
            try
            {
                screen=true;
                foreach(var b in beats)
                {
                    if(EditorUtility.DisplayCancelableProgressBar("Storyboard","Rendering shot "+b.index,(float)b.index/beats.Count)) break;
                    var entry=Memo(b.index);
                    cursor=b.start+(entry?.customPoster==true ? b.length*entry.poster :
                        Mathf.Min(b.length,b.segment.cutSceneCameraMovement.waitTime_Camera));
                    RenderBeat(b,Rect.zero,true);
                    var small=RenderTexture.GetTemporary(320,180,0);
                    try
                    {
                        Graphics.Blit(frame,small);
                        RenderTexture.active=small;
                        var image=new Texture2D(320,180,TextureFormat.RGB24,false){hideFlags=HideFlags.HideAndDontSave};
                        image.ReadPixels(new Rect(0,0,320,180),0,0);
                        image.Apply(false,false);
                        frames.Add(b.index,image);
                    }
                    finally { RenderTexture.active=active; RenderTexture.ReleaseTemporary(small); }
                }
            }
            finally
            {
                cursor=saved;
                screen=previous;
                DisposeStage();
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
