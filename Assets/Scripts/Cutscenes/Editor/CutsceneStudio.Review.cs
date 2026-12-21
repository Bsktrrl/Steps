using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        void DrawReview()
        {
            Heading("Review cutscene");
            ProductionSummary();
            using(new HorizontalScope())
            {
                if(Button("Assign missing segment IDs")) AssignIds();
                using(new EditorGUI.DisabledScope(!cachedSheet || sheetError!=null))
                    if(Button("Remember untracked dialogue rows")) PinText(true);
            }
            Label("IDs link notes across reorders. Remembering rows enables future CSV change warnings.",EditorStyles.wordWrappedMiniLabel);
            int issues = 0;
            void Issue(string message, Page destination, int index = -1, Track tab = Track.Overview)
            {
                issues++;
                using (new HorizontalScope(card))
                {
                    Label(message,EditorStyles.wordWrappedLabel);
                    if (Button(index >= 0 ? $"{index:00}   {tab}" : destination.ToString(), Width(110),Height(25)))
                    {
                        if (index >= 0) segmentIndex = index;
                        Navigate(destination,tab);
                        GUIUtility.ExitGUI();
                    }
                }
            }

            var scene = SceneData;
            var key = scene.TriggerPoint_ToStartCutscene;
            if (!manager.isActiveAndEnabled) Warn("The cutscene manager is disabled in this scene.");
            if (!manager.cutsceneCamera) Issue("Assign the Cinemachine cutscene camera in Level settings.",Page.Setup);
            if (key == CutscenesTriggerPoints.None) Issue("Choose a trigger key.",Page.Setup);
            else if (manager.cutScenesList.Count(s => s.TriggerPoint_ToStartCutscene == key) > 1)
                Issue("This trigger key is used by another cutscene in this level.",Page.Setup);
            if (sheetError != null) Issue(sheetError,Page.Setup);
            foreach(string problem in DialogueChecks()) Issue(problem,Page.Conversations);
            if (scene.cutsceneSegmentList.Count == 0) Issue("Add at least one segment.",Page.Setup);
            var cast = scene.moveableEntitiesInCutScene;
            bool Missing(int slot) => slot < 0 || slot > cast.Count || (slot > 0 && !cast[slot-1]);
            var spawned = new HashSet<int>();
            foreach (var spawn in scene.entitySpawnList)
            {
                if (Missing(spawn.moveableEntity)) Issue($"Missing spawn actor {spawn.moveableEntity}.",Page.Cast);
                if (!spawned.Add(spawn.moveableEntity)) Issue($"Actor {spawn.moveableEntity} has multiple opening poses.",Page.Cast);
            }
            for (int i = 0; i < scene.cutsceneSegmentList.Count; i++)
            {
                var s = scene.cutsceneSegmentList[i];
                void Check(string message, Track tab) => Issue(message,Page.Segment,i,tab);
                var d = s.cutsceneDialogue;
                if(ChangedText(i)) Check("The saved opening words or row changed. Check "+DialogueTitle(d,d.dialogueSegmentNo),Track.Dialogue);
                string error = DialogueIssue(d);
                if (error != null && error != sheetError) Check(error,Track.Dialogue);
                if (d.speakerName != NPCs.None && d.actor && (!d.actor.anim || !d.actor.gameObject.scene.IsValid()))
                    Check("Choose a scene NPC with an Animator to perform this line.",Track.Dialogue);
                if (d.actor && d.speakerName == NPCs.None)
                    Check("Actor is assigned but Speaker Name is None. Dialogue is off.",Track.Dialogue);
                foreach (var path in s.characterMovementList)
                {
                    if (Missing(path.moveableEntity)) Check($"Missing movement actor {path.moveableEntity}.",Track.Movement);
                    if (path.characterMovement.Count == 0) Check("A movement path has no actions.",Track.Movement);
                }
                var cam = s.cutSceneCameraMovement;
                if(d.waitForMovement && Active(s,Track.Dialogue) && !Active(s,Track.Movement))
                    Check("Dialogue waits for movement but this segment has no path.",Track.Dialogue);
                if(cam.useCustomEase && (cam.ease==null || cam.ease.length<2 ||
                    Mathf.Abs(cam.ease.Evaluate(0))>.001f || Mathf.Abs(1-cam.ease.Evaluate(1))>.001f))
                    Check("Use a motion curve from (0, 0) to (1, 1) to prevent a jump at either end.",Track.Camera);
                if(s.sound.clip && s.sound.startOffset>=s.sound.clip.length)
                    Check("The audio offset is beyond the clip. Reset the trim.",Track.Sound);
                if(s.sound.clip && s.sound.waitForStop>s.sound.clip.length-s.sound.Offset+.001f)
                    Check("The audio will end before its scheduled stop.",Track.Sound);
                var shot=StudioShot.Find(s);
                if(shot)
                {
                    if(shot.NeedsTarget && (shot.target==StudioShot.Focus.None ||
                        (shot.target is StudioShot.Focus.Object or StudioShot.Focus.Entity) && !shot.subject))
                        Check("Select Player, a cutscene entity or a scene object for this shot.",Track.Camera);
                    if(!shot.enabled || shot.gameObject!=manager.gameObject)
                        Check("Studio Shot must be enabled on this manager.",Track.Camera);
                    if(i<beats.Count && shot.Length+.01f<beats[i].travel)
                        Check("Extend the effect to cover the full camera move.",Track.Camera);
                    if(shot.path==StudioShot.Motion.Bezier && cam.dialogueEndOverrides.Count>0)
                        Check("Bezier uses the default end position, including after a choice.",Track.Camera);
                    foreach(var cue in shot.cues)
                    {
                        if(!cue.player && !cue.owner) Check($"Assign a target for {cue.action}.",Track.Camera);
                        if(cue.condition!=StudioShot.Cue.Gate.Always && !cue.conditionObject)
                            Check("A conditional stage cue has no object to check.",Track.Camera);
                        if(cue.action==StudioShot.Cue.Action.Animation && string.IsNullOrWhiteSpace(cue.animatorTrigger))
                            Check("Choose an Animator trigger for the animation cue.",Track.Camera);
                        if(cue.action==StudioShot.Cue.Action.FacialExpression && string.IsNullOrWhiteSpace(cue.blendShape))
                            Check("Choose a blend shape for the expression cue.",Track.Camera);
                    }
                }
                if(i<beats.Count && beats[i].length<=.034f && !s.functionCall_List.Any())
                    Check("This segment has no measurable duration.",Track.Overview);
                if(i<beats.Count && beats[i].lines.Count>0 && !EndRow(beats[i].lines.Last().row))
                    Check("The preview route loops or ends without F.",Track.Dialogue);
                if (!cam.Travels && (!shot || !shot.IsOrbit && shot.path!=StudioShot.Motion.Bezier) && (cam.cutsceneCameraEnd.cameraPos != Vector3.zero ||
                        cam.cutsceneCameraEnd.cameraRot != Vector3.zero || cam.dialogueEndOverrides.Count > 0))
                    Check("Speed is zero. Camera destinations will be ignored.",Track.Camera);
                var ends = new HashSet<int>();
                foreach (var branch in cam.dialogueEndOverrides)
                {
                    int id = branch.dialogueRow;
                    if (!ends.Add(id)) Check($"Duplicate override for row {id}.",Track.Camera);
                    if (i == 0 || !Active(scene.cutsceneSegmentList[i-1],Track.Dialogue) ||
                        id < 1 || id > rows.Count || string.IsNullOrWhiteSpace(rows[id-1][5]))
                        Check($"Check override {id}. It needs a previous dialogue that ends on that row.",Track.Camera);
                }
                foreach (var call in s.functionCall_List)
                {
                    if(call.waitForMovement && !Active(s,Track.Movement))
                        Check("An action waits for movement but there is no path.",Track.Functions);
                    if(call.waitForDialogue && (!Active(s,Track.Dialogue) || error!=null))
                        Check("An action waits for dialogue that cannot start.",Track.Functions);
                    var evt = call.functionToActivate;
                    if(evt.GetPersistentEventCount()>0 && Enumerable.Range(0,evt.GetPersistentEventCount())
                        .All(j=>evt.GetPersistentListenerState(j)==UnityEngine.Events.UnityEventCallState.Off))
                        Check("All listeners on an action are disabled.",Track.Functions);
                    if (evt.GetPersistentEventCount() == 0) Check("Function call has no listener.",Track.Functions);
                    for (int j = 0; j < evt.GetPersistentEventCount(); j++)
                        if (!evt.GetPersistentTarget(j) || string.IsNullOrEmpty(evt.GetPersistentMethodName(j)))
                            Check("A function listener needs a target and method.",Track.Functions);
                }
            }
            if (issues == 0) EditorGUILayout.HelpBox("No setup issues found for this cutscene.",MessageType.Info);
            Space(10);
            Section("Sequence");
            for (int i = 0; i < scene.cutsceneSegmentList.Count; i++)
            {
                var s = scene.cutsceneSegmentList[i];
                using (new HorizontalScope(card))
                {
                    using (new VerticalScope())
                    {
                        Label($"{i:00}    {SegmentName(s)}",strong);
                        Label(Summary(s), EditorStyles.wordWrappedLabel);
                        if(i<beats.Count) Label(FinishSummary(beats[i]),muted);
                    }
                    if (Button("Open",Width(60))) { segmentIndex = i; Navigate(Page.Segment); GUIUtility.ExitGUI(); }
                }
            }
        }
    }
}
