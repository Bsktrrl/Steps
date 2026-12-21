using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        const string TriggerPrefab = "181ce8d415d915849a26ac79ca3c63d9";
        const string TriggerField = "cutscenesTriggerPoints";
        CutScenesTrigger trigger;
        CutScenesTrigger[] triggers;
        bool managerFold;

        void DrawSetup()
        {
            using(new HorizontalScope())
            {
                Heading("Cutscene setup");
                FlexibleSpace();
                if(Button("Studio guide",Width(106)))
                    EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath("Cutscene Studio.md"));
            }
            if (Scenes.arraySize == 0)
            {
                Note("Use + New to create the first cutscene in this level.");
            }
            else
            {
                using (new VerticalScope(card))
                {
                    Section("Entry point");
                    Field(SceneField, "TriggerPoint_ToStartCutscene", "Trigger key");
                    Field(SceneField, "cutsceneDocument_ToUseInCutscene", "Dialogue CSV");
                    var key = SceneData.TriggerPoint_ToStartCutscene;
                    if (key == CutscenesTriggerPoints.None)
                        Warn("Choose a trigger key to enable playback.");
                    else if (manager.cutScenesList.Count(s => s.TriggerPoint_ToStartCutscene == key) > 1)
                        Warn("This key is already used in this level. The first matching cutscene plays.");
                    if (SceneData.cutsceneDocument_ToUseInCutscene)
                        Label($"{rows.Count} dialogue rows    /    {startRows.Count} starting points", muted);
                    using (new HorizontalScope())
                    {
                        if (Button("Edit cast & spawn", Height(23))) { Navigate(Page.Cast); GUIUtility.ExitGUI(); }
                        if (Button(Segments.arraySize == 0 ? "Add first segment" : "Open sequence", Height(23)))
                        {
                            if (Segments.arraySize == 0) AddSegment();
                            Navigate(Page.Segment);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
                ProductionSummary();
                using (new VerticalScope(card)) DrawTriggerLinks();
            }
            using (new VerticalScope(card))
            {
                managerFold = EditorGUILayout.Foldout(managerFold || Scenes.arraySize == 0, "Level settings   /   all cutscenes", true, EditorStyles.foldoutHeader);
                if (managerFold)
                {
                    EditorGUILayout.PropertyField(data.FindProperty("cutsceneCamera"), new GUIContent("Cinemachine camera"));
                    EditorGUILayout.PropertyField(data.FindProperty("fadeSeconds"), new GUIContent("Fade duration (s)"));
                    EditorGUILayout.PropertyField(data.FindProperty("letterboxHeight"), new GUIContent("Letterbox height"));
                    EditorGUILayout.PropertyField(data.FindProperty("soundOutput"), new GUIContent("Sound output"));
                    EditorGUILayout.PropertyField(data.FindProperty("bypassCompletedCutscenes"), new GUIContent("Allow replays"));
                    EditorGUILayout.PropertyField(data.FindProperty("triggerToQueue"), new GUIContent("Key to queue"));
                    Note("QueueSelectedCutscene uses the level's key to queue. A saved request can also start a cutscene without a collider.");
                }
            }
            if (Scenes.arraySize == 0) return;
            using (new HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(sceneIndex == 0))
                    if (Button("Up", Width(40))) MoveCutscene(sceneIndex,sceneIndex-1);
                using (new EditorGUI.DisabledScope(sceneIndex+1 >= Scenes.arraySize))
                    if (Button("Down", Width(52))) MoveCutscene(sceneIndex,sceneIndex+1);
                FlexibleSpace();
                if (Button("Duplicate cutscene", Width(140)))
                {
                    ShiftNotes(true,sceneIndex,sceneIndex+1,true);
                    SceneField.DuplicateCommand();
                    sceneIndex++;
                    SplitShots(0,Segments.arraySize);
                    SceneField.FindPropertyRelative("TriggerPoint_ToStartCutscene").intValue = 0;
                    segmentIndex = 0;
                    FinishEdit();
                }
                if (Button("Remove cutscene", Width(132)) &&
                    EditorUtility.DisplayDialog("Remove cutscene", $"Remove {SceneData.TriggerPoint_ToStartCutscene} and all {Segments.arraySize} segments from {manager.gameObject.scene.name}?", "Remove", "Cancel"))
                {
                    ShiftNotes(true,sceneIndex,-1);
                    Scenes.DeleteArrayElementAtIndex(sceneIndex);
                    segmentIndex = 0;
                    FinishEdit();
                }
            }
        }

        void DrawCutsceneOrder(bool overList)
        {
            using (new HorizontalScope())
            {
                Heading("Cutscene order");
                FlexibleSpace();
                if (Button("Done", Width(74))) { Navigate(Page.Setup); GUIUtility.ExitGUI(); }
            }
            Label("Drag a handle to reorder. Click a cutscene name to open its setup.", EditorStyles.wordWrappedMiniLabel);
            int from = -1, to = -1;
            int last = Scenes.arraySize - 1;
            for (int i = 0; i <= last; i++)
            {
                var item = manager.cutScenesList[i];
                var row = EditorGUILayout.GetControlRect(false, 50);
                EditorGUI.DrawRect(row, i == sceneIndex ? Alpha(Hue(Track.Overview), .17f) : Panel);
                var grip = new Rect(row.x, row.y, 32, row.height);
                GUI.Label(grip, new GUIContent("☰", "Drag to reorder cutscene"), Centered(true));
                HandleOrderDrag(i, row, grip, true, overList, ref from, ref to);

                var title = ObjectNames.NicifyVariableName(item.TriggerPoint_ToStartCutscene.ToString());
                var sheet = item.cutsceneDocument_ToUseInCutscene;
                var info = $"{item.cutsceneSegmentList.Count} segments    ·    {(sheet ? sheet.name : "No dialogue CSV")}";
                var open = new Rect(grip.xMax, row.y, row.width-247, row.height);
                GUI.Label(new Rect(open.x, row.y+5, open.width, 20), new GUIContent($"{i:00}    {title}", title), strong);
                GUI.Label(new Rect(open.x, row.y+25, open.width, 19), new GUIContent(info, info), muted);
                EditorGUIUtility.AddCursorRect(open, MouseCursor.Link);
                if (GUI.Button(open, GUIContent.none, GUIStyle.none))
                {
                    if (sceneIndex != i)
                    {
                        ResetProjectView();
                        sceneIndex = i;
                        segmentIndex = 0;
                        sidebar = Vector2.zero;
                    }
                    Navigate(Page.Setup);
                    GUIUtility.ExitGUI();
                }

                float y = row.y + 14;
                using (new EditorGUI.DisabledScope(i == 0))
                {
                    if (GUI.Button(new Rect(row.xMax-208,y,45,22),"Top",EditorStyles.miniButtonLeft)) MoveCutscene(i,0);
                    if (GUI.Button(new Rect(row.xMax-163,y,39,22),"Up",EditorStyles.miniButtonMid)) MoveCutscene(i,i-1);
                }
                using (new EditorGUI.DisabledScope(i == last))
                {
                    if (GUI.Button(new Rect(row.xMax-124,y,53,22),"Down",EditorStyles.miniButtonMid)) MoveCutscene(i,i+1);
                    if (GUI.Button(new Rect(row.xMax-71,y,63,22),"Bottom",EditorStyles.miniButtonRight)) MoveCutscene(i,last);
                }
            }
            if (from >= 0) MoveCutscene(from,to);
        }

        void MoveCutscene(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= Scenes.arraySize || to >= Scenes.arraySize) return;
            if (!Scenes.MoveArrayElement(from, to)) return;
            ShiftNotes(true,from,to);
            // Keep editing the same cutscene, even when a different row moves past it.
            if (sceneIndex == from) sceneIndex = to;
            else if (from < sceneIndex && sceneIndex <= to) sceneIndex--;
            else if (to <= sceneIndex && sceneIndex < from) sceneIndex++;
            Undo.SetCurrentGroupName("Reorder cutscenes");
            FinishEdit();
        }

        void DrawTriggerLinks()
        {
            var key = SceneData.TriggerPoint_ToStartCutscene;
            if (key == CutscenesTriggerPoints.FirstSceneEntry)
            {
                Section("Scene entry");
                Note("Plays automatically during the opening fade. Completion is saved separately for each level.");
                return;
            }

            Section("Scene triggers");
            triggers ??= FindObjectsByType<CutScenesTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.gameObject.scene == manager.gameObject.scene).ToArray();
            bool validKey = key != CutscenesTriggerPoints.None;
            int linked = 0;
            foreach (var item in triggers)
            {
                if (!item || !validKey) continue;
                using var obj = new SerializedObject(item);
                if (obj.FindProperty(TriggerField).intValue != (int)key) continue;
                linked++;
                using (new HorizontalScope())
                {
                    Label(item.name, strong);
                    if (Button("Select", Width(63))) Selection.activeGameObject = item.gameObject;
                    if (Button("Frame", Width(63))) SceneView.lastActiveSceneView?.Frame(new Bounds(item.transform.position,Vector3.one * 4), false);
                }
                if (!item.isActiveAndEnabled || !item.TryGetComponent(out Collider box) || !box.enabled || !box.isTrigger)
                    Warn("This trigger needs an active component and an enabled trigger collider.");
            }
            if (linked == 0) Label("No matching collider in this level.", muted);
            using (new EditorGUI.DisabledScope(!validKey))
            {
                using (new HorizontalScope())
                {
                    trigger = (CutScenesTrigger)EditorGUILayout.ObjectField(trigger, typeof(CutScenesTrigger), true);
                    using (new EditorGUI.DisabledScope(!trigger || trigger.gameObject.scene != manager.gameObject.scene))
                        if (Button("Link to key", Width(92))) Link(trigger, key);
                }
                using (new EditorGUI.DisabledScope(!SceneView.lastActiveSceneView))
                {
                    if (Button("Create trigger at Scene view pivot", Height(23)))
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(TriggerPrefab));
                        if (!prefab || !prefab.GetComponent<CutScenesTrigger>())
                        {
                            ShowNotification(new GUIContent("CutsceneTrigger prefab is missing."));
                            return;
                        }
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, manager.gameObject.scene);
                        Undo.RegisterCreatedObjectUndo(go, "Create cutscene trigger");
                        Undo.RecordObject(go.transform, "Position trigger");
                        go.transform.position = SceneView.lastActiveSceneView.pivot;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                        Selection.activeGameObject = go;
                        triggers = null;
                        Link(go.GetComponent<CutScenesTrigger>(), key);
                    }
                }
            }
        }

        void Link(CutScenesTrigger item, CutscenesTriggerPoints key)
        {
            using var obj = new SerializedObject(item);
            var property = obj.FindProperty(TriggerField);
            property.intValue = (int)key;
            obj.ApplyModifiedProperties();
            trigger = null;
            FinishEdit();
        }

        string ActorName(int slot)
        {
            if (slot == 0) return "0    Player";
            var cast = SceneData.moveableEntitiesInCutScene;
            if (slot < 1 || slot > cast.Count || !cast[slot-1]) return $"{slot}    Missing actor";
            return $"{slot}    {cast[slot-1].name}";
        }

        void ActorPicker(SerializedProperty entry)
        {
            var slot = entry.FindPropertyRelative("moveableEntity");
            var names = Enumerable.Range(0, SceneData.moveableEntitiesInCutScene.Count+1).Select(ActorName).ToArray();
            EditorGUI.BeginChangeCheck();
            int chosen = EditorGUILayout.Popup("Actor", slot.intValue, names);
            if (EditorGUI.EndChangeCheck()) slot.intValue = chosen;
            if (slot.intValue < 0 || slot.intValue >= names.Length) Warn(ActorName(slot.intValue));
        }

        void DrawCast()
        {
            Heading("Cast & spawn");
            CastOverview();
            var cast = SceneField.FindPropertyRelative("moveableEntitiesInCutScene");
            using (new VerticalScope(card))
            {
                Section("Cast", Track.Movement);
                Label("0     Player    /    assigned at runtime", muted);
                for (int i = 0; i < cast.arraySize; i++)
                {
                    int slot = i+1;
                    using (new HorizontalScope())
                    {
                        Label(slot.ToString(), strong, Width(20));
                        EditorGUILayout.PropertyField(cast.GetArrayElementAtIndex(i), GUIContent.none);
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (Button("Up", Width(38))) ChangeCastSlot(slot,slot-1);
                        using (new EditorGUI.DisabledScope(i+1 >= cast.arraySize))
                            if (Button("Down", Width(46))) ChangeCastSlot(slot,slot+1);
                        bool used = SceneData.entitySpawnList.Any(s => s.moveableEntity == slot) ||
                            SceneData.cutsceneSegmentList.Any(s => s.characterMovementList.Any(m => m.moveableEntity == slot));
                        using (new EditorGUI.DisabledScope(used))
                            if (Button(new GUIContent("Remove",used ? "Reassign spawn and movement entries first." : ""), Width(62)))
                                ChangeCastSlot(slot, -1);
                    }
                }
                using (new HorizontalScope())
                {
                    if (Button("+ Actor")) Change("Add cutscene actor", () => SceneData.moveableEntitiesInCutScene.Add(null));
                    var selected = Selection.gameObjects.Where(go => go.scene == manager.gameObject.scene &&
                        !SceneData.moveableEntitiesInCutScene.Contains(go)).ToArray();
                    using (new EditorGUI.DisabledScope(selected.Length == 0))
                        if (Button($"Add selection ({selected.Length})"))
                            Change("Add selected actors", () => SceneData.moveableEntitiesInCutScene.AddRange(selected));
                }
            }
            Space(8);
            Section("Opening poses   /   applied under black", Track.Movement);
            var spawns = SceneField.FindPropertyRelative("entitySpawnList");
            for (int i = 0; i < spawns.arraySize; i++)
            {
                var spawn = spawns.GetArrayElementAtIndex(i);
                using (new VerticalScope(card))
                {
                    using (new HorizontalScope())
                    {
                        Label($"Spawn {i:00}",strong);
                        FlexibleSpace();
                        ListTools(spawns,i);
                    }
                    ActorPicker(spawn);
                    Field(spawn,"spawnLocation","World position");
                    if (spawn.FindPropertyRelative("spawnLocation").vector3Value == Vector3.zero)
                        Field(spawn,"placeAtOrigin","Place at world origin");
                    Field(spawn,"spawnRotation","World facing");
                    var point = spawn.FindPropertyRelative("spawnLocation");
                    int slot = spawn.FindPropertyRelative("moveableEntity").intValue;
                    if (slot > 0) Field(spawn, "keepActiveAfterCutscene", "Keep active after cutscene");
                    var actor = slot > 0 && slot <= cast.arraySize ? cast.GetArrayElementAtIndex(slot-1).objectReferenceValue as GameObject : null;
                    using (new HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(!actor))
                            if (Button("Use actor position")) point.vector3Value = actor.transform.position;
                        using (new EditorGUI.DisabledScope(!Selection.activeTransform))
                            if (Button("Use selection")) point.vector3Value = Selection.activeTransform.position;
                        if (Button("Keep position"))
                        {
                            point.vector3Value=Vector3.zero;
                            spawn.FindPropertyRelative("placeAtOrigin").boolValue=false;
                        }
                    }
                }
            }
            if (Button("+ Opening pose", Height(25))) Change("Add spawn", () => SceneData.entitySpawnList.Add(new CutsceneEntitySpawn()));
            Note("Position (0, 0, 0) keeps the current location unless Place at world origin is checked. Facing None preserves rotation.");
        }

        void ChangeCastSlot(int slot, int to)
        {
            // Slot zero belongs to the runtime player. Keep paths attached to their actors.
            int Remap(int old)
            {
                if (to < 0) return old > slot ? old-1 : old;
                if (old == slot) return to;
                return old == to ? slot : old;
            }
            Change("Edit cutscene cast", () =>
            {
                var cast = SceneData.moveableEntitiesInCutScene;
                if (to < 0) cast.RemoveAt(slot-1);
                else (cast[slot-1], cast[to-1]) = (cast[to-1],cast[slot-1]);
                foreach (var spawn in SceneData.entitySpawnList) spawn.moveableEntity = Remap(spawn.moveableEntity);
                foreach (var s in SceneData.cutsceneSegmentList)
                    foreach (var move in s.characterMovementList) move.moveableEntity = Remap(move.moveableEntity);
            });
        }
    }
}
