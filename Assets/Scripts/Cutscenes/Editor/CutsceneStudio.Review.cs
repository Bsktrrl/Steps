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
                if (cam.cameraSpeed <= 0 && (cam.cutsceneCameraEnd.cameraPos != Vector3.zero ||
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
                    var evt = call.functionToActivate;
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
                    }
                    if (Button("Open",Width(60))) { segmentIndex = i; Navigate(Page.Segment); GUIUtility.ExitGUI(); }
                }
            }
        }
    }
}
