using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio : EditorWindow
    {
        enum Page { Setup, Cast, Segment, Review, Timeline, Storyboard, Conversations, History, Library, Order }
        enum Track { Overview, Camera, Movement, Dialogue, Sound, Functions }

        [SerializeField] CutSceneManager manager;
        [SerializeField] int sceneIndex, segmentIndex;
        [SerializeField] Page page;
        [SerializeField] Track track;
        SerializedObject data;
        Vector2 sidebar, details;
        CutScenes SceneData => manager.cutScenesList[sceneIndex];
        CutSceneSegment Segment => SceneData.cutsceneSegmentList[segmentIndex];
        SerializedProperty Scenes => data.FindProperty("cutScenesList");
        SerializedProperty SceneField => Scenes.GetArrayElementAtIndex(sceneIndex);
        SerializedProperty Segments => SceneField.FindPropertyRelative("cutsceneSegmentList");
        SerializedProperty SegmentField => Segments.GetArrayElementAtIndex(segmentIndex);
        static readonly string[] Tracks = Enum.GetNames(typeof(Track));
        static readonly Color[] Hues =
        {
            new Color32(86, 212, 185, 255), new Color32(105, 180, 255, 255),
            new Color32(252, 179, 102, 255), new Color32(198, 151, 255, 255),
            new Color32(117, 214, 149, 255), new Color32(246, 135, 154, 255)
        };

        static Color Hue(Track t) => EditorGUIUtility.isProSkin ? Hues[(int)t] : Hues[(int)t] * new Color(.44f,.44f,.44f,1);
        GUIStyle headingStyle, caption, card, strong, muted;
        bool dark;

        [MenuItem("Tools/Steps/Cutscene Studio")]
        static void Open()
        {
            var window = GetWindow<CutsceneStudio>();
            var selected = SelectedManager();
            if (selected) window.Bind(selected);
            window.Show();
        }

        [MenuItem("CONTEXT/CutSceneManager/Open Cutscene Studio")]
        static void OpenContext(MenuCommand command)
        {
            var target = (CutSceneManager)command.context;
            if (Editable(target)) GetWindow<CutsceneStudio>().Bind(target);
            else EditorUtility.DisplayDialog("Cutscene Studio", "Open a level and select its CutSceneManager instance.", "OK");
        }

        static bool Editable(Component component) => component && !EditorUtility.IsPersistent(component) &&
            component.gameObject.scene.isLoaded && !EditorSceneManager.IsPreviewScene(component.gameObject.scene) &&
            PrefabStageUtility.GetPrefabStage(component.gameObject) == null;

        static CutSceneManager SelectedManager()
        {
            var selected = Selection.activeGameObject;
            if (!selected || !Editable(selected.transform)) return null;
            return selected.GetComponentInParent<CutSceneManager>(true) ?? selected.GetComponentInChildren<CutSceneManager>(true);
        }

        void OnEnable()
        {
            minSize = new Vector2(870, 610);
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorSceneManager.sceneSaving += BeforeSave;
            EditorApplication.update += UpdateLive;
            titleContent = new GUIContent("Cutscene Studio", EditorGUIUtility.IconContent("AnimationClip Icon").image);
            Undo.undoRedoPerformed += AfterUndo;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            EditorApplication.projectChanged += ProjectChanged;
            SceneView.duringSceneGui += DrawScenePath;
            EditorApplication.update += UpdatePreview;
            if (Editable(manager)) data = new SerializedObject(manager);
            else FindManager();
        }

        void OnDisable()
        {
            if(dock) dock.Close();
            DisposeStage();
            EditorApplication.update -= UpdateLive;
            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorSceneManager.sceneSaving -= BeforeSave;
            EditorApplication.update -= ScanNext;
            if (previewView) RestoreView();
            ClearBoard();
            Undo.undoRedoPerformed -= AfterUndo;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            EditorApplication.projectChanged -= ProjectChanged;
            SceneView.duringSceneGui -= DrawScenePath;
            EditorApplication.update -= UpdatePreview;
            data?.Dispose();
            data = null;
            SceneView.RepaintAll();
        }

        void ProjectChanged()
        {
            cachedSheet = null;
            rows.Clear();
            startRows.Clear();
            sheetError = null;
            Refresh();
        }

        void OnHierarchyChanged()
        {
            triggers = null;
            actionOptions=null;
            // Creating hidden preview transforms also posts a hierarchy event.
            // Rebuilding them here would stop playback and post another event.
            if (stage && manager && (page==Page.Timeline || DockPreview) &&
                !doubles.Values.Any(d=>!d.original || !d.root)) return;
            if (!manager && page!=Page.Library) FindManager();
            else Refresh();
        }

        void OnInspectorUpdate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) {Repaint();return;}
            if (manager && data != null && !data.hasModifiedProperties && data.UpdateIfRequiredOrScript())
            {
                if(page==Page.Timeline && !running && movingBar==0 && EditorUtility.GetDirtyCount(manager)!=plannedRevision)
                    Refresh();
                else Repaint();
            }
        }

        void Refresh()
        {
            DisposeStage();
            beats.Clear();
            StopPreview();
            Repaint();
            SceneView.RepaintAll();
        }
        void AfterUndo()
        {
            Book.Persist();
            ClearBoard();
            Refresh();
        }

        void FindManager()
        {
            var selected = SelectedManager();
            if (!selected)
            {
                var active = SceneManager.GetActiveScene();
                selected = Object.FindObjectsByType<CutSceneManager>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(Editable).OrderByDescending(m => m.gameObject.scene == active).FirstOrDefault();
            }
            Bind(selected);
        }

        void Bind(CutSceneManager target)
        {
            if (target && !Editable(target))
            {
                ShowNotification(new GUIContent("Choose a manager in an open level."));
                return;
            }
            data?.Dispose();
            seenLines.Clear();
            ResetProjectView();
            triggers = null;
            trigger = null;
            manager = target;
            data = target ? new SerializedObject(target) : null;
            sceneIndex = segmentIndex = 0;
            sidebar = Vector2.zero;
            Navigate(Page.Setup);
        }

        void Navigate(Page next, Track tab = Track.Overview)
        {
            if(next==Page.Timeline && page!=Page.Timeline && page!=Page.Storyboard && page!=Page.Segment)
                cursor=0;
            paintPath=-1;
            inspectorScroll=Vector2.zero;
            page = next;
            track = tab;
            shotCursor=0;
            details = Vector2.zero;
            scrub = 0;
            if (Event.current != null) GUI.FocusControl(null);
            Refresh();
        }

        void InitStyles()
        {
            if (headingStyle != null && dark == EditorGUIUtility.isProSkin) return;
            dark = EditorGUIUtility.isProSkin;
            headingStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 17, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            caption = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleLeft };
            strong = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            muted = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            muted.normal.textColor = dark ? new Color(.72f,.75f,.78f) : new Color(.3f,.32f,.36f);
            card = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(12, 12, 10, 11), margin = new RectOffset(4, 4, 4, 4)
            };
        }

        void OnGUI()
        {
            InitStyles();
            WorkspaceBar();
            if (page == Page.Library && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                DrawLibrary();
                return;
            }
            if (!manager)
            {
                using (new VerticalScope(card))
                {
                    Heading("Open a level with MapInfo");
                    Label("Select a scene instance in the manager field or use Find in level.", EditorStyles.wordWrappedLabel);
                }
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                DrawLiveStatus();
                return;
            }

            data ??= new SerializedObject(manager);
            data.UpdateIfRequiredOrScript();
            sceneIndex = Mathf.Clamp(sceneIndex, 0, Mathf.Max(0, Scenes.arraySize - 1));
            if (Scenes.arraySize == 0)
            {
                if(page!=Page.History) page=Page.Setup;
                beats.Clear();
            }
            else
            {
                segmentIndex = Mathf.Clamp(segmentIndex, 0, Mathf.Max(0, Segments.arraySize - 1));
                if (Segments.arraySize == 0 && page == Page.Segment) page = Page.Setup;
                ReadDocument(SceneData.cutsceneDocument_ToUseInCutscene);
                if (beats.Count!=Segments.arraySize || plannedRevision!=EditorUtility.GetDirtyCount(manager) ||
                    (page!=Page.Timeline && Event.current.type==EventType.Layout)) Plan();
            }
            if(dock && Event.current.type==EventType.Repaint) dock.Repaint();
            PrimeHistory();
            WorkspaceKeys();

            float previousWidth = EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth = Mathf.Clamp((position.width-(InlineMonitor?350:0)) * .18f, 126, 175);
                using (new HorizontalScope())
                {
                    DrawSidebar();
                    using (new VerticalScope(ExpandWidth(true)))
                    {
                        if(page==Page.Segment) SegmentHeader();
                        bool overOrder = page==Page.Order && ScrollDuringDrag(orderViewport,ref details,true);
                        details = EditorGUILayout.BeginScrollView(details);
                        using (new VerticalScope(EditorStyles.inspectorDefaultMargins))
                        {
                            Space(9);
                            switch (page)
                            {
                                case Page.Setup: DrawSetup(); break;
                                case Page.Order: DrawCutsceneOrder(overOrder); break;
                                case Page.Cast: DrawCast(); break;
                                case Page.Segment: DrawSegment(); break;
                                case Page.Review: DrawReview(); break;
                                case Page.Timeline: DrawTimeline(); break;
                                case Page.Storyboard: DrawBoard(); break;
                                case Page.Conversations: DrawConversations(); break;
                                case Page.History: DrawHistory(); break;
                            }
                            Space(25);
                        }
                        EditorGUILayout.EndScrollView();
                        if(page==Page.Order && Event.current.type==EventType.Repaint)
                            orderViewport=GUILayoutUtility.GetLastRect();
                        if(page==Page.Segment && segmentIndex<beats.Count) PinnedTimeline();
                    }
                    if(InlineMonitor && segmentIndex<beats.Count) DrawInspector();
                }
                if (data.hasModifiedProperties) BeforeChange();
                if (data.ApplyModifiedProperties()) Refresh();
            }
            finally { EditorGUIUtility.labelWidth = previousWidth; }
        }

        void DrawSidebar()
        {
            using (new VerticalScope(EditorStyles.helpBox, Width(Mathf.Clamp(position.width * .25f, 208, 286)), ExpandHeight(true)))
            {
                Space(7);
                using (new HorizontalScope())
                {
                    Label("  CUTSCENE", caption);
                    FlexibleSpace();
                    if (Scenes.arraySize > 1 && Button("Reorder", EditorStyles.miniButton, Width(64)))
                    {
                        Navigate(Page.Order);
                        GUIUtility.ExitGUI();
                    }
                    if (Button("+ New", EditorStyles.miniButton, Width(60)))
                    {
                        sceneIndex = manager.cutScenesList.Count;
                        segmentIndex = 0;
                        Navigate(Page.Setup);
                        Change("New cutscene", () => manager.cutScenesList.Add(new CutScenes()));
                    }
                }
                if (Scenes.arraySize == 0)
                {
                    Nav("Setup",Page.Setup);
                    Nav("History",Page.History);
                    FlexibleSpace();
                    return;
                }
                string[] names = manager.cutScenesList.Select((s,i) =>
                    $"{i:00}   {ObjectNames.NicifyVariableName(s.TriggerPoint_ToStartCutscene.ToString())}").ToArray();
                int chosen = EditorGUILayout.Popup(sceneIndex, names);
                if (chosen != sceneIndex)
                {
                    ResetProjectView();
                    sceneIndex = chosen;
                    segmentIndex = 0;
                    sidebar = Vector2.zero;
                    Navigate(Page.Setup);
                    GUIUtility.ExitGUI();
                }
                Space(7);
                TestButton();
                Nav("Setup & triggers", Page.Setup);
                Nav("Cast & spawn", Page.Cast);
                Space(5);
                Label($"  DIRECT    /    ~{Total:0.0} s",caption);
                var original=GUI.backgroundColor;
                GUI.backgroundColor=Color.Lerp(original,Hues[0],.52f);
                Nav("Timeline & live preview",Page.Timeline);
                GUI.backgroundColor=original;
                using(new HorizontalScope())
                {
                    Nav("Storyboard",Page.Storyboard);
                    Nav("Dialogue tree",Page.Conversations);
                }
                using(new HorizontalScope())
                {
                    Nav("Review", Page.Review);
                    Nav("History",Page.History);
                }
                Space(12);
                using (new HorizontalScope())
                {
                    Label($"  SEGMENTS    {Segments.arraySize}", caption);
                    FlexibleSpace();
                    if (Button("+ Add", EditorStyles.miniButton, Width(60))) AddSegment();
                }
                DrawFilters();
                int moveFrom = -1, moveTo = -1;
                var input = Event.current;
                bool overList = ScrollDuringDrag(segmentListViewport,ref sidebar,false);
                sidebar = EditorGUILayout.BeginScrollView(sidebar, false, false);
                var list = SceneData.cutsceneSegmentList;
                int shown=0;
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    if(!Matches(i,s)) continue;
                    shown++;
                    bool active = page == Page.Timeline ? CurrentBeat?.index==i : page == Page.Segment && i == segmentIndex;
                    Rect r = EditorGUILayout.GetControlRect(false, RowHeight-2);
                    Color accent = Hue(Track.Overview);
                    EditorGUI.DrawRect(r, active ? Alpha(accent,.17f) : new Color(0,0,0,.09f));
                    if (active) EditorGUI.DrawRect(new Rect(r.x,r.y,3,r.height), accent);
                    string label = SegmentName(s);
                    GUI.Label(new Rect(r.x+10,r.y+3,r.width-47,20), new GUIContent($"{i:00}    {label}", label), strong);
                    string text = Description(s);
                    if(ChangedText(i)) text="CSV changed   ·   "+text;
                    if(!compact) GUI.Label(new Rect(r.x+10,r.y+22,r.width-38,18), new GUIContent(text,text), muted);
                    SegmentBadge(r,i);
                    for (int j = 1; j < Tracks.Length; j++)
                    {
                        var t = (Track)j;
                        EditorGUI.DrawRect(new Rect(r.x+11+(j-1)*22,r.yMax-7,18,3),
                            Active(s,t) ? Hue(t) : new Color(.5f,.5f,.5f,.2f));
                    }
                    var grip = new Rect(r.xMax-25,r.y+2,24,r.height-4);
                    var click = new Rect(r.x,r.y,r.width-grip.width,r.height);
                    GUI.Label(grip, new GUIContent("☰","Drag to reorder segment"), EditorStyles.centeredGreyMiniLabel);
                    if(!Filtering) HandleOrderDrag(i, r, grip, false, overList, ref moveFrom, ref moveTo);
                    EditorGUIUtility.AddCursorRect(click, MouseCursor.Link);
                    if (GUI.Button(click, GUIContent.none, GUIStyle.none))
                    {
                        segmentIndex = i;
                        Navigate(Page.Segment, page == Page.Segment ? track : Track.Overview);
                        GUIUtility.ExitGUI();
                    }
                }
                if(shown==0 && Filtering) Note("No matching segments. Clear filters with ×.");
                else if(Filtering) Label("Clear filters to drag segments",muted);
                EditorGUILayout.EndScrollView();
                if (input.type == EventType.Repaint) segmentListViewport = GUILayoutUtility.GetLastRect();
                if (moveFrom >= 0 && moveFrom != moveTo) MoveSegment(moveFrom, moveTo);
            }
        }

        sealed class OrderDrag
        {
            public CutsceneStudio studio;
            public CutSceneManager manager;
            public int scene, index;
        }

        const string OrderDragKey = "Steps.CutsceneStudio.Order";
        Rect segmentListViewport, orderViewport;

        // A negative scene index identifies the manager's cutscene list, never a segment list.
        OrderDrag CurrentDrag(bool whole) =>
            DragAndDrop.GetGenericData(OrderDragKey) is OrderDrag drag &&
            drag.studio == this && drag.manager == manager && drag.scene == (whole ? -1 : sceneIndex) ? drag : null;

        bool ScrollDuringDrag(Rect viewport, ref Vector2 scroll, bool whole)
        {
            var input=Event.current;
            if(!viewport.Contains(input.mousePosition)) return false;
            if(input.type==EventType.DragUpdated && CurrentDrag(whole)!=null)
            {
                if(input.mousePosition.y<viewport.yMin+22) scroll.y=Mathf.Max(0,scroll.y-12);
                else if(input.mousePosition.y>viewport.yMax-22) scroll.y+=12;
            }
            return true;
        }

        void HandleOrderDrag(int index, Rect row, Rect grip, bool whole, bool overList, ref int moveFrom, ref int moveTo)
        {
            int control = GUIUtility.GetControlID(FocusType.Passive);
            var input = Event.current;
            EditorGUIUtility.AddCursorRect(grip, MouseCursor.Pan);
            switch (input.GetTypeForControl(control))
            {
                case EventType.MouseDown when overList && input.button == 0 && grip.Contains(input.mousePosition):
                    GUIUtility.hotControl = control;
                    input.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == control:
                    GUIUtility.hotControl = 0;
                    DragAndDrop.PrepareStartDrag();
                    DragAndDrop.SetGenericData(OrderDragKey, new OrderDrag
                        { studio = this, manager = manager, scene = whole ? -1 : sceneIndex, index = index });
                    DragAndDrop.StartDrag(whole ? "Move cutscene" : "Move cutscene segment");
                    input.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == control:
                    GUIUtility.hotControl = 0;
                    input.Use();
                    break;
            }

            var drag = CurrentDrag(whole);
            if (!overList || drag == null || drag.index >= (whole ? Scenes : Segments).arraySize || !row.Contains(input.mousePosition))
                return;

            bool after = input.mousePosition.y >= row.center.y;
            if (input.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(row.x, after ? row.yMax-2 : row.y, row.width, 2), Hue(Track.Overview));
            if (input.type == EventType.DragUpdated)
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Move;
                Repaint();
                input.Use();
            }
            else if (input.type == EventType.DragPerform)
            {
                int insertion = index + (after ? 1 : 0);
                moveFrom = drag.index;
                moveTo = insertion > moveFrom ? insertion - 1 : insertion;
                DragAndDrop.AcceptDrag();
                DragAndDrop.SetGenericData(OrderDragKey, null);
                input.Use();
            }
        }

        void MoveSegment(int from, int to)
        {
            ShiftNotes(false, from, to);
            Segments.MoveArrayElement(from, to);
            segmentIndex = to;
            FinishEdit();
        }

        void Nav(string label, Page target)
        {
            var rect=GUILayoutUtility.GetRect(50,1000,26,26,ExpandWidth(true));
            bool active=target==page;
            EditorGUI.DrawRect(rect,active?Alpha(Hue(Track.Overview),.19f):Panel);
            if(active) EditorGUI.DrawRect(new Rect(rect.x,rect.y,3,rect.height),Hue(Track.Overview));
            GUI.Label(rect,label,Centered(true));
            EditorGUIUtility.AddCursorRect(rect,MouseCursor.Link);
            if (GUI.Button(rect,GUIContent.none,GUIStyle.none) && !active)
            {
                Navigate(target);
                GUIUtility.ExitGUI();
            }
        }

        void DrawSegment()
        {
            using(new HorizontalScope())
            {
                Label("Sequence",caption,Width(75));
                FlexibleSpace();
                ListTools(Segments, segmentIndex, true);
            }
            using(new HorizontalScope())
            {
                Field(SegmentField,"minimumDuration","Minimum length (s)");
                Field(SegmentField,"waitTimeAfter","Wait after all (s)");
            }
            if(track==Track.Overview) DrawNotes();
            else TrackShelf();
            Space(6);
            switch (track)
            {
                case Track.Overview: DrawOverview(); break;
                case Track.Camera: DrawCamera(); break;
                case Track.Movement: DrawMovement(); break;
                case Track.Dialogue: DrawDialogue(); break;
                case Track.Sound: DrawSound(); break;
                case Track.Functions: DrawFunctions(); break;
            }
        }

        void AddSegment()
        {
            ResetFilters();
            segmentIndex = Segments.arraySize;
            sidebar.y = segmentIndex * RowHeight;
            Navigate(Page.Segment);
            Change("Add cutscene segment", () => SceneData.cutsceneSegmentList.Add(NewSegment()));
        }

        // Create fresh list entries with the runtime defaults. Unity's resize copies the last entry.
        void Change(string label, Action operation)
        {
            BeforeChange();
            data.ApplyModifiedProperties();
            Undo.RegisterCompleteObjectUndo(manager, label);
            operation();
            if (PrefabUtility.IsPartOfPrefabInstance(manager))
                PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            data.Update();
            FinishEdit();
        }

        void FinishEdit()
        {
            BeforeChange();
            data.ApplyModifiedProperties();
            GUI.FocusControl(null);
            Refresh();
            GUIUtility.ExitGUI();
        }

        void ListTools(SerializedProperty list, int index, bool isSegment = false)
        {
            int to = index;
            using (new EditorGUI.DisabledScope(index == 0))
            {
                if (isSegment && Button("Top", EditorStyles.miniButtonLeft, Width(40))) to = 0;
                if (Button("Up", isSegment ? EditorStyles.miniButtonMid : EditorStyles.miniButtonLeft, Width(35))) to = index - 1;
            }
            using (new EditorGUI.DisabledScope(index >= list.arraySize-1))
            {
                if (Button("Down", isSegment ? EditorStyles.miniButtonMid : EditorStyles.miniButtonRight, Width(48))) to = index + 1;
                if (isSegment && Button("Bottom", EditorStyles.miniButtonRight, Width(57))) to = list.arraySize - 1;
            }
            if (to != index)
            {
                if (isSegment) { MoveSegment(index, to); return; }
                list.MoveArrayElement(index, to);
                FinishEdit();
            }
            if (Button("Duplicate", EditorStyles.miniButton, Width(72)))
            {
                if(isSegment) ShiftNotes(false,index,index+1,true);
                list.GetArrayElementAtIndex(index).DuplicateCommand();
                if (isSegment) {segmentIndex = index+1; SplitShots(segmentIndex,1);}
                FinishEdit();
            }
            if (Button("Remove", EditorStyles.miniButton, Width(61)) &&
                (!isSegment || EditorUtility.DisplayDialog("Remove segment", $"Remove segment {index:00} and all its tracks?", "Remove", "Cancel")))
            {
                if(isSegment) ShiftNotes(false,index,-1);
                list.DeleteArrayElementAtIndex(index);
                FinishEdit();
            }
        }

        static Color Alpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
        void Heading(string label) => Label(label, headingStyle, Height(27));
        static void Note(string message) => EditorGUILayout.HelpBox(message, MessageType.None);
        static void Warn(string message) => EditorGUILayout.HelpBox(message, MessageType.Warning);
        static void Field(SerializedProperty parent, string property, string label)
        {
            var p = parent.FindPropertyRelative(property);
            EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip), true);
        }
        void Section(string label, Track t = Track.Overview)
        {
            Rect r = EditorGUILayout.GetControlRect(false, 23);
            EditorGUI.DrawRect(new Rect(r.x,r.y+4,3,14), Hue(t));
            r.xMin += 9;
            GUI.Label(r, label, strong);
        }
    }
}
