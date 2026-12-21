using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        float scrub;
        bool showPath = true;
        bool previewing;
        double started;
        SceneView previewView;
        Vector3 savedPivot;
        Quaternion savedRotation;
        float savedSize;

        static Pose CameraPose(CutSceneCamera pose) => new Pose(pose.cameraPos,Quaternion.Euler(pose.cameraRot));

        // A carried pose can depend on player camera state or a preceding dialogue choice.
        // Use the default route and stop when there is no authored starting point.
        bool CameraStart(out Pose pose)
        {
            pose = default;
            for (int i = segmentIndex; i >= 0; i--)
            {
                var s = SceneData.cutsceneSegmentList[i];
                var cam = s.cutSceneCameraMovement;
                if (i < segmentIndex && cam.Travels)
                {
                    pose = CameraPose(cam.cutsceneCameraEnd);
                    return true;
                }
                var start = cam.cutsceneCameraStart;
                if (!cam.startCameraPosRotFromLast &&
                    (cam.Travels || start.cameraPos != Vector3.zero || start.cameraRot != Vector3.zero))
                {
                    pose = CameraPose(start);
                    return true;
                }
            }
            return false;
        }

        static float Duration(Pose from, Pose to, float speed)
        {
            if (speed <= 0) return 0;
            float distance = Vector3.Distance(from.position,to.position);
            return (distance > 0 ? distance : Quaternion.Angle(from.rotation,to.rotation)) / speed;
        }

        static Pose Sample(Pose from, Pose to, float t, CutSceneCameraMovement camera)
        {
            float u = camera.Progress(t);
            return new Pose(Vector3.Lerp(from.position,to.position,u), Quaternion.Slerp(from.rotation,to.rotation,u));
        }

        void DrawCamera()
        {
            DrawPresets();
            using(new HorizontalScope())
            {
                editHandles=Toggle(editHandles,"Edit Scene handles",EditorStyles.miniButton);
                rotateHandles=Toggle(rotateHandles,rotateHandles?"Rotate":"Move",EditorStyles.miniButton,Width(74));
                if(Button("Rehearse shot",Width(115)) && segmentIndex<beats.Count)
                { cursor=beats[segmentIndex].start;Navigate(Page.Timeline);GUIUtility.ExitGUI(); }
                if(GUI.changed) SceneView.RepaintAll();
            }
            var cam = SegmentField.FindPropertyRelative("cutSceneCameraMovement");
            var shot = StudioShot.Find(Segment);
            bool orbit = shot && shot.IsOrbit;
            using (new VerticalScope(card))
            {
                Section("Camera motion", Track.Camera);
                var plan=beats[segmentIndex];
                Note(CameraTiming(plan));
                using (new HorizontalScope())
                {
                    float labelWidth = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 92f;
                    Field(cam,"waitTime_Camera","Start delay (s)");
                    Field(cam,"endDelay","End delay (s)");
                    EditorGUIUtility.labelWidth = labelWidth;
                }
                Field(cam,"advanceWhenCameraLast","Cut when camera is last");
                if (cam.FindPropertyRelative("advanceWhenCameraLast").boolValue)
                    Note("Advance 0.5 s after all other tracks finish. Skip remaining camera and segment waits.");
                if (orbit) Note("Orbit uses the target and motion settings below.");
                else
                {
                    Field(cam,"travelSeconds","Travel duration (s)");
                    using (new EditorGUI.DisabledScope(cam.FindPropertyRelative("travelSeconds").floatValue > 0))
                        Field(cam,"cameraSpeed","Speed if duration is 0");
                    if(plan.travel>0)
                    {
                        float distance=Vector3.Distance(plan.from.position,plan.to.position);
                        float rate=(distance>0?distance:Quaternion.Angle(plan.from.rotation,plan.to.rotation))/plan.travel;
                        using(new HorizontalScope())
                        {
                            Label($"Equivalent speed   {rate:0.###} {(distance>0?"blocks/s":"degrees/s")}",muted);
                            if(Button("Use speed instead",Width(135)))
                            {
                                cam.FindPropertyRelative("cameraSpeed").floatValue=rate;
                                cam.FindPropertyRelative("travelSeconds").floatValue=0;
                            }
                        }
                    }
                    Field(cam,"useCustomEase","Custom motion curve");
                    bool custom = cam.FindPropertyRelative("useCustomEase").boolValue;
                    if (custom)
                    {
                        var curve=cam.FindPropertyRelative("ease");
                        Field(cam,"ease","Progress over time");
                        using(new HorizontalScope())
                        {
                            if(Button("Linear")) curve.animationCurveValue=AnimationCurve.Linear(0,0,1,1);
                            if(Button("Ease both")) curve.animationCurveValue=AnimationCurve.EaseInOut(0,0,1,1);
                            if(Button("Slow start")) curve.animationCurveValue=new AnimationCurve(new Keyframe(0,0,0,0),new Keyframe(1,1,2,2));
                            if(Button("Slow end")) curve.animationCurveValue=new AnimationCurve(new Keyframe(0,0,2,2),new Keyframe(1,1,0,0));
                        }
                        Note("Draw progress from (0, 0) to (1, 1). The curve replaces smooth start and end.");
                    }
                    using (new EditorGUI.DisabledScope(custom))
                    using (new HorizontalScope())
                    {
                        Field(cam,"smoothStart","Smooth start");
                        Field(cam,"smoothEnd","Smooth end");
                    }
                    Field(cam,"startCameraPosRotFromLast","Continue last pose");
                    if (!Segment.cutSceneCameraMovement.Travels)
                        Note("Speed 0 holds the opening pose. Use blocks per second for travel or degrees per second for a pure rotation.");
                }
            }
            if (segmentIndex == Segments.arraySize - 1)
            using (new VerticalScope(card))
            {
                Section("Return to gameplay");
                Field(cam, "gameplayCameraHeading", "Camera heading");
            }
            if (!orbit) ComposeShot(cam);
            if (!orbit)
            using (new VerticalScope(card))
            {
                bool carry = cam.FindPropertyRelative("startCameraPosRotFromLast").boolValue;
                using (new EditorGUI.DisabledScope(carry))
                    PoseFields(cam.FindPropertyRelative("cutsceneCameraStart"),"Start");
                if (carry) Label("Playback inherits the previous pose. Preview follows the default route.", muted);
                Space(7);
                PoseFields(cam.FindPropertyRelative("cutsceneCameraEnd"),"End");
            }
            using (new VerticalScope(card))
            {
                Section("Base camera rehearsal", Track.Camera);
                var beat = segmentIndex < beats.Count ? beats[segmentIndex] : null;
                float duration = beat == null ? 0 : CameraRehearsalDuration(beat);
                if (!orbit && !CameraStart(out _) && beat != null)
                    Note("Preview uses the Studio's starting pose. The live camera supplies the pose during gameplay.");
                var view = SceneView.lastActiveSceneView;
                if (!view || view.in2DMode || view.orthographic) Note("Open a perspective Scene view to rehearse and capture poses.");
                using (new HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(duration <= 0 || !view || view.in2DMode || view.orthographic))
                    {
                        if (Button(previewing ? "Pause" : "Play",Width(61)))
                        {
                            if (previewing) StopPreview();
                            else
                            {
                                if (scrub >= 1) scrub = 0;
                                started = EditorApplication.timeSinceStartup - scrub*duration;
                                previewing = true;
                                FrameRehearsal(beat, scrub * duration);
                            }
                        }
                        EditorGUI.BeginChangeCheck();
                        scrub = HorizontalSlider(scrub,0,1);
                        if (EditorGUI.EndChangeCheck())
                        {
                            StopPreview();
                            FrameRehearsal(beat, scrub * duration);
                        }
                    }
                    Label($"{duration*scrub:0.00} / {duration:0.00} s",muted,Width(98));
                }
                using (new HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    showPath = Toggle(showPath,"Draw path in Scene view");
                    if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
                    FlexibleSpace();
                    using (new EditorGUI.DisabledScope(!previewView))
                        if (Button("Restore view",Width(110))) RestoreView();
                }
            }

            DrawEffects();
            if (orbit) return;
            var branches = cam.FindPropertyRelative("dialogueEndOverrides");
            Section($"Dialogue end overrides   /   {branches.arraySize}",Track.Camera);
            for (int i = 0; i < branches.arraySize; i++)
            {
                var entry = branches.GetArrayElementAtIndex(i);
                using (new VerticalScope(card))
                {
                    using (new HorizontalScope())
                    {
                        Label($"Override {i:00}",strong);
                        FlexibleSpace();
                        ListTools(branches,i);
                    }
                    Field(entry,"dialogueRow","Previous end row");
                    PoseFields(entry.FindPropertyRelative("destination"),"Alternate destination");
                }
            }
            if (Button("+ Camera override",Height(24)))
                Change("Add camera override", () => Segment.cutSceneCameraMovement.dialogueEndOverrides.Add(new CutSceneCameraBranch()));
            Note("Use the previous dialogue's final row number, counting from 1. A match replaces this segment's end pose.");
        }

        void PoseFields(SerializedProperty pose, string name)
        {
            var pos = pose.FindPropertyRelative("cameraPos");
            var rot = pose.FindPropertyRelative("cameraRot");
            var view = SceneView.lastActiveSceneView;
            using (new HorizontalScope())
            {
                Label(name,strong);
                FlexibleSpace();
                using (new EditorGUI.DisabledScope(!view || !view.camera || view.in2DMode || view.orthographic))
                {
                    if (Button("Capture Scene view",Width(140)))
                    {
                        StopPreview();
                        var camera = view.camera.transform;
                        pos.vector3Value = camera.position;
                        rot.vector3Value = camera.eulerAngles;
                    }
                    if (Button("View pose",Width(90)))
                    {
                        StopPreview();
                        FramePose(new Pose(pos.vector3Value,Quaternion.Euler(rot.vector3Value)));
                    }
                }
            }
            Field(pose,"cameraPos","Position");
            Field(pose,"cameraRot","Rotation");
        }

        void FramePose(Pose pose)
        {
            var view = previewing && previewView ? previewView : SceneView.lastActiveSceneView;
            if (!view || view.orthographic || view.in2DMode) return;
            if (previewView != view)
            {
                if (previewView) previewView.LookAtDirect(savedPivot,savedRotation,savedSize);
                previewView = view;
                savedPivot = view.pivot;
                savedRotation = view.rotation;
                savedSize = view.size;
            }
            view.LookAtDirect(pose.position + pose.rotation*Vector3.forward*view.cameraDistance, pose.rotation);
            view.Repaint();
        }

        void RestoreView()
        {
            StopPreview();
            if (previewView) previewView.LookAtDirect(savedPivot,savedRotation,savedSize);
            previewView = null;
        }

        void StopPreview() => previewing = false;

        bool CanPreview => manager && !EditorApplication.isPlayingOrWillChangePlaymode && page == Page.Segment &&
            track == Track.Camera && sceneIndex >= 0 && sceneIndex < manager.cutScenesList.Count &&
            segmentIndex >= 0 && segmentIndex < SceneData.cutsceneSegmentList.Count;

        static float CameraMotionDuration(Beat beat) =>
            Mathf.Max(beat.travel, beat.shot ? beat.shot.Length : 0);

        static float CameraTrackDuration(Beat beat) =>
            CameraMotionDuration(beat) + Mathf.Max(0f, beat.segment.cutSceneCameraMovement.endDelay);

        static float CameraRehearsalDuration(Beat beat) =>
            Mathf.Max(0f, beat.segment.cutSceneCameraMovement.waitTime_Camera) + CameraTrackDuration(beat);

        void FrameRehearsal(Beat beat, float time) =>
            FramePose(SampleBeat(beat, time, out _, out _));

        void UpdatePreview()
        {
            if (!previewing) return;
            if (!CanPreview || !previewView || previewView.orthographic || previewView.in2DMode || segmentIndex >= beats.Count)
            {
                StopPreview();
                return;
            }
            var beat = beats[segmentIndex];
            float duration = CameraRehearsalDuration(beat);
            scrub = duration > 0 ? Mathf.Clamp01((float)(EditorApplication.timeSinceStartup-started)/duration) : 1;
            FrameRehearsal(beat, scrub * duration);
            if (scrub >= 1) StopPreview();
            Repaint();
        }

        void DrawScenePath(SceneView view)
        {
            PaintMovement();
            if(page==Page.Timeline && stage && trail && CurrentBeat!=null)
            {
                var b=CurrentBeat;
                using(new Handles.DrawingScope(Hues[(int)Track.Movement]))
                    foreach(var actor in actors)
                        foreach(var step in actor.steps)
                            if(step.at>=b.start && step.at<b.End)
                            {
                                Handles.DrawDottedLine(step.a.position,step.b.position,4);
                                Handles.DrawWireDisc(step.b.position,Vector3.up,.16f);
                            }
            }
            if (!showPath || !CanPreview || previewing || segmentIndex>=beats.Count) return;
            var beat=beats[segmentIndex];
            var start=beat.from;
            var cam = Segment.cutSceneCameraMovement;
            using (new Handles.DrawingScope(Hues[(int)Track.Camera]))
            {
                bool orbit = beat.shot && beat.shot.IsOrbit;
                if (!orbit)
                {
                    Mark(start,"Start");
                    InteractivePath(start,cam);
                }
                if (!cam.Travels && !beat.shot) return;
                var end = CameraPose(cam.cutsceneCameraEnd);
                var points=new Vector3[49];
                for(int i=0;i<points.Length;i++)
                    points[i]=SampleBeat(beat,cam.waitTime_Camera+CameraMotionDuration(beat)*i/48f,out _,out _).position;
                Handles.DrawAAPolyLine(3,points);
                if (orbit) return;
                if(cam.Travels) Mark(end,"End");
                foreach (var branch in cam.dialogueEndOverrides)
                {
                    var to = CameraPose(branch.destination);
                    Handles.DrawDottedLine(start.position,to.position,6);
                    Mark(to,$"Row {branch.dialogueRow}");
                }
            }

            void Mark(Pose pose, string label)
            {
                float size = HandleUtility.GetHandleSize(pose.position);
                Handles.ArrowHandleCap(0,pose.position,pose.rotation,size*.8f,EventType.Repaint);
                Handles.Label(pose.position + Vector3.up*size*.14f,label);
            }
        }
    }
}
