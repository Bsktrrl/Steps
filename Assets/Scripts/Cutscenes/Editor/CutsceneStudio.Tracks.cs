using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        TextAsset cachedSheet;
        readonly List<string[]> rows = new();
        readonly List<int> startRows = new();
        static readonly int[] TextColumns = { 34, 15, 40, 46, 52, 58 };
        string[] languages;
        int language;
        string sheetError;

        void ReadDocument(TextAsset sheet)
        {
            if (ReferenceEquals(sheet, cachedSheet) && (sheet || rows.Count == 0)) return;
            cachedSheet = sheet;
            choices.Clear();
            omitted.Clear();
            rows.Clear();
            startRows.Clear();
            languages = null;
            sheetError = null;
            if (!sheet) return;
            var lines = sheet.text.TrimEnd('\n','\r').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var cells = lines[i].Split(';');
                if (cells.Length != 63)
                {
                    sheetError = $"CSV line {i+1} has {cells.Length} columns. Playback requires 63, including M and N.";
                    rows.Clear();
                    startRows.Clear();
                    return;
                }
                if (i == 0)
                {
                    languages = TextColumns.Select(c => string.IsNullOrWhiteSpace(cells[c]) ?
                        $"Column {c+1}" : cells[c].Trim()).ToArray();
                    continue;
                }
                rows.Add(cells);
                if (!string.IsNullOrWhiteSpace(cells[4])) startRows.Add(i-1);
            }
        }

        string Line(int index)
        {
            if (index < 0 || index >= rows.Count) return "";
            return rows[index][TextColumns[language]].Trim().Trim('"').Replace("\"\"", "\"");
        }

        string DialogueIssue(CutsceneDialogue d)
        {
            if (d.speakerName == NPCs.None) return null;
            if (!cachedSheet) return "Assign a dialogue CSV in Setup or choose None as speaker.";
            if (sheetError != null) return sheetError;
            int first = d.dialogueSegmentNo;
            if (first < 0 || first >= rows.Count) return $"Dialogue {first} is outside the document.";
            if (!startRows.Contains(first)) return $"Dialogue {first} needs a start marker in column E.";
            if (!TextColumns.Any(c => !string.IsNullOrWhiteSpace(rows[first][c].Trim().Trim('"'))))
                return $"Dialogue {first} has no text.";
            if (rows.FindIndex(first, row => !string.IsNullOrWhiteSpace(row[5])) < 0)
                return $"Dialogue {first} has no end marker in column F.";
            return null;
        }

        static bool Active(CutSceneSegment s, Track t)
        {
            var cam = s.cutSceneCameraMovement;
            switch (t)
            {
                case Track.Camera: return cam.Travels || StudioShot.Find(s) || cam.waitTime_Camera > 0 || cam.endDelay > 0 || cam.startCameraPosRotFromLast ||
                    cam.cutsceneCameraStart.cameraPos != Vector3.zero || cam.cutsceneCameraStart.cameraRot != Vector3.zero;
                case Track.Movement: return s.characterMovementList.Count > 0;
                case Track.Dialogue: return s.cutsceneDialogue.speakerName != NPCs.None;
                case Track.Sound: return s.sound.clip || s.sound.waitForStop > 0 || s.sound.waitForCompletion;
                case Track.Functions: return s.functionCall_List.Count > 0;
                default: return true;
            }
        }

        string SegmentName(CutSceneSegment s)
        {
            var note=Memo(SceneData.cutsceneSegmentList.IndexOf(s));
            if(!string.IsNullOrWhiteSpace(note?.title)) return note.title;
            if (Active(s,Track.Dialogue)) return $"{s.cutsceneDialogue.speakerName}   /   {s.cutsceneDialogue.dialogueSegmentNo}";
            if (Active(s,Track.Movement)) return "Movement";
            if (Active(s,Track.Functions)) return "Function call";
            if (Active(s,Track.Camera)) return "Camera";
            if (Active(s,Track.Sound)) return "Sound";
            return s.waitTimeAfter > 0 || s.minimumDuration > 0 ? "Hold" : "Empty";
        }

        string Summary(CutSceneSegment s)
        {
            if (Active(s,Track.Dialogue))
            {
                var line = Line(s.cutsceneDialogue.dialogueSegmentNo);
                if (line.Length > 0) return line;
            }
            if (Active(s,Track.Movement)) return ActorName(s.characterMovementList[0].moveableEntity);
            if (s.sound.clip) return s.sound.clip.name;
            if (s.functionCall_List.Count > 0)
            {
                var evt = s.functionCall_List[0].functionToActivate;
                if (evt.GetPersistentEventCount() > 0) return evt.GetPersistentMethodName(0);
            }
            return $"Wait after   {s.waitTimeAfter:0.##} s";
        }

        void DrawOverview()
        {
            using (new VerticalScope(card))
            {
                Section("Timing   /   delays in seconds");
                Label(FinishSummary(beats[segmentIndex]),strong);
                var s = Segment;
                var d = s.cutsceneDialogue;
                var cam = s.cutSceneCameraMovement;
                float step = 1;
                float latest = Mathf.Max(cam.waitTime_Camera, d.waitTime_Dialogue, s.sound.clip ? s.sound.waitTime : 0);
                foreach (var path in s.characterMovementList) latest = Mathf.Max(latest,path.waitTime_Movement);
                foreach (var call in s.functionCall_List) latest = Mathf.Max(latest,call.waitTime_Script);
                if (latest > 5) step = Mathf.Ceil(latest/5);
                Rect ruler = EditorGUILayout.GetControlRect(false, 20);
                for (int i = 0; i <= 5; i++)
                    GUI.Label(new Rect(ruler.x+108+(ruler.width-195)*i/5f,ruler.y,58,19), $"{step*i:0.#}", muted);

                void Lane(Track t, string name, SerializedProperty delay, bool after = false)
                {
                    Rect r = EditorGUILayout.GetControlRect(false, 30);
                    bool active = Active(s,t);
                    float at = delay?.floatValue ?? 0;
                    var color = Hue(t);
                    EditorGUI.DrawRect(r, Alpha(color, active ? .09f : .025f));
                    GUI.Label(new Rect(r.x+6,r.y,99,r.height), name, strong);
                    float left = r.x+111, width = r.width-195;
                    for (int j = 0; j <= 5; j++)
                        EditorGUI.DrawRect(new Rect(left+width*j/5f,r.y,1,r.height), new Color(.5f,.5f,.5f,.25f));
                    if (active && !after)
                    {
                        float x = left + width*Mathf.Clamp01(at/(step*5));
                        EditorGUI.DrawRect(new Rect(left,r.center.y-1,x-left,2),Alpha(color,.55f));
                        EditorGUI.DrawRect(new Rect(x-3,r.center.y-7,7,14),color);
                    }
                    if (after) GUI.Label(new Rect(left+7,r.y,width,r.height),"After dependency",muted);
                    if (active && delay != null)
                    {
                        var input = new Rect(r.xMax-62,r.y+6,55,EditorGUIUtility.singleLineHeight);
                        EditorGUI.BeginChangeCheck();
                        float nextDelay = EditorGUI.FloatField(input, at);
                        if (EditorGUI.EndChangeCheck()) delay.floatValue = Mathf.Max(0, nextDelay);
                        r.xMax -= 70;
                    }
                    else GUI.Label(new Rect(r.xMax-70,r.y,69,r.height),active ? "At start" : "+ Set up", muted);
                    EditorGUIUtility.AddCursorRect(r,MouseCursor.Link);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { Navigate(Page.Segment,t); GUIUtility.ExitGUI(); }
                }

                var segment = SegmentField;
                Lane(Track.Camera,"Camera",segment.FindPropertyRelative("cutSceneCameraMovement.waitTime_Camera"));
                var moves = segment.FindPropertyRelative("characterMovementList");
                if (moves.arraySize == 0) Lane(Track.Movement,"Movement",null);
                for (int i = 0; i < moves.arraySize; i++)
                    Lane(Track.Movement,ActorName(s.characterMovementList[i].moveableEntity),
                        moves.GetArrayElementAtIndex(i).FindPropertyRelative("waitTime_Movement"));
                Lane(Track.Dialogue,"Dialogue",segment.FindPropertyRelative("cutsceneDialogue.waitTime_Dialogue"),d.waitForMovement);
                Lane(Track.Sound,"Sound",s.sound.clip ? segment.FindPropertyRelative("sound.waitTime") : null);
                var calls = segment.FindPropertyRelative("functionCall_List");
                if (calls.arraySize == 0) Lane(Track.Functions,"Functions",null);
                for (int i = 0; i < s.functionCall_List.Count; i++)
                {
                    var call = s.functionCall_List[i];
                    Lane(Track.Functions,$"Call {i:00}",calls.GetArrayElementAtIndex(i).FindPropertyRelative("waitTime_Script"),
                        call.waitForMovement || call.waitForDialogue && Active(s,Track.Dialogue) && DialogueIssue(d) == null);
                }
                Space(6);
                Label("Edit delays here or select a track for details. Moves for one actor run in order. The final hold begins when every track is done.", EditorStyles.wordWrappedMiniLabel);
            }
            if (Active(Segment,Track.Dialogue))
            {
                using (new VerticalScope(card))
                {
                    Section(SegmentName(Segment),Track.Dialogue);
                    string issue = DialogueIssue(Segment.cutsceneDialogue);
                    if (issue != null) Warn(issue);
                    else Label(Line(Segment.cutsceneDialogue.dialogueSegmentNo), EditorStyles.wordWrappedLabel);
                }
            }
        }

        void DrawDialogue()
        {
            var d = SegmentField.FindPropertyRelative("cutsceneDialogue");
            using (new VerticalScope(card))
            {
                Section("Speech", Track.Dialogue);
                Field(d,"waitForMovement","Wait for movement");
                Field(d,"waitTime_Dialogue","Start delay (s)");
                var line=Segment.cutsceneDialogue;
                Label("Starts "+Seconds(line.waitTime_Dialogue)+(line.waitForMovement && Active(Segment,Track.Movement)?" after movement finishes.":" after segment start."),muted);
                Field(d,"speakerName","Speaker name");
                Field(d,"actor","Performing NPC");
                var npc = d.FindPropertyRelative("actor").objectReferenceValue as Interactable_NPC;
                if (npc && npc.characterName != NPCs.None && (int)npc.characterName != d.FindPropertyRelative("speakerName").intValue)
                {
                    if (Button($"Use {npc.characterName} as speaker")) d.FindPropertyRelative("speakerName").intValue = (int)npc.characterName;
                }
                if (d.FindPropertyRelative("speakerName").intValue == 0)
                    Note("Dialogue is off. Choose a speaker to enable it.");
                Field(SceneField,"cutsceneDocument_ToUseInCutscene","Shared CSV");
                Field(d,"dialogueSegmentNo","Dialogue number");
                if (cachedSheet && languages != null)
                    language = EditorGUILayout.Popup("Preview language",language,languages);
            }
            if (!cachedSheet) return;
            if (sheetError != null) { Warn(sheetError); return; }
            int index = d.FindPropertyRelative("dialogueSegmentNo").intValue;
            if(languages!=null)
            {
                Label(DialogueTitle(Segment.cutsceneDialogue,index),EditorStyles.wordWrappedLabel);
                if(ChangedText(segmentIndex)) Warn("The referenced dialogue has changed since it was remembered. Check the row before accepting.");
                if(Button("Remember this row and its translations")) PinText(false);
                DialogueTools(index);
            }
            using (new VerticalScope(card))
            {
                Section("Starting lines   /   column E",Track.Dialogue);
                if (startRows.Count == 0) Warn("Mark a start in column E of the CSV.");
                lineQuery=EditorGUILayout.TextField(lineQuery,EditorStyles.toolbarSearchField);
                foreach (int start in startRows)
                {
                    string text = Line(start);
                    if(!string.IsNullOrWhiteSpace(lineQuery) && ($"{start:00} "+text).IndexOf(lineQuery,StringComparison.OrdinalIgnoreCase)<0) continue;
                    var r = EditorGUILayout.GetControlRect(false,26);
                    if (start == index) EditorGUI.DrawRect(r,Alpha(Hue(Track.Dialogue),.2f));
                    GUI.Label(new Rect(r.x+6,r.y,55,26),$"{start:00}",strong);
                    GUI.Label(new Rect(r.x+51,r.y,r.width-54,26),new GUIContent(text.Length > 0 ? text : "(empty translation)",text),strong);
                    EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
                    if (GUI.Button(r,GUIContent.none,GUIStyle.none))
                    {
                        BeforeChange();
                        Undo.RegisterCompleteObjectUndo(Book,"Track dialogue row");
                        PinLine(segmentIndex,start);
                        Book.Persist();
                        d.FindPropertyRelative("dialogueSegmentNo").intValue = start;
                        FinishEdit();
                    }
                }
            }
            string issue = DialogueIssue(Segment.cutsceneDialogue);
            if (issue != null) Warn(issue);
            if (index < 0 || index >= rows.Count) return;
            using (new VerticalScope(card))
            {
                Section("Document order   /   through the next F marker",Track.Dialogue);
                for (int i = index; i < rows.Count; i++)
                {
                    var cells = rows[i];
                    bool end = !string.IsNullOrWhiteSpace(cells[5]);
                    Label($"Row {i}    /    Column A   {cells[0]}    /    Face   {cells[8]}    Body   {cells[9]}    {(end ? "END" : "")}", muted);
                    Label(Line(i), EditorStyles.wordWrappedLabel);
                    if (!string.IsNullOrWhiteSpace(cells[16])) Label("Main link   " + cells[16], muted);
                    for (int j = 0; j < 4; j++)
                    {
                        string option = cells[language == 1 ? 17+4*j : TextColumns[language]+1+j];
                        if (!string.IsNullOrWhiteSpace(option)) Label($"  {option}    →    {cells[18+4*j]}", EditorStyles.wordWrappedLabel);
                    }
                    if (end) break;
                    Space(8);
                }
            }
        }

        void DrawMovement()
        {
            var paths = SegmentField.FindPropertyRelative("characterMovementList");
            var actions = Enum.GetNames(typeof(CharacterMovementDirections)).Select(ObjectNames.NicifyVariableName).ToArray();
            for (int i = 0; i < paths.arraySize; i++)
            {
                var path = paths.GetArrayElementAtIndex(i);
                using (new VerticalScope(card))
                {
                    using (new HorizontalScope())
                    {
                        Label((Selected($"characterMovementList.Array.data[{i}].waitTime_Movement")?"►  ":"")+$"Path {i:00}",strong);
                        FlexibleSpace();
                        ListTools(paths,i);
                    }
                    ActorPicker(path);
                    Field(path,"waitTime_Movement","Start delay (s)");
                    Field(path,"stepWait","After each step (s)");
                    Field(path,"turnWait","After each turn (s)");
                    Field(path,"speedMultiplier","Walk speed multiplier");
                    Label("0 uses the actor's regular speed. Custom pace ranges from 0.1× to 5×.",muted);
                    var steps = path.FindPropertyRelative("characterMovement");
                    PathTools(i,steps);
                    Section($"Local actions   /   {steps.arraySize}",Track.Movement);
                    if (steps.arraySize > 0) DrawPathMap(Segment.characterMovementList[i].characterMovement);
                    for (int j = 0; j < steps.arraySize; j++)
                    {
                        using (new HorizontalScope())
                        {
                            bool selected=paintSegment==segmentIndex && paintPath==i && inspectCommand==j;
                            if(Toggle(selected,new GUIContent($"{j:00}","Show facing before this command in Scene view"),EditorStyles.miniButton,Width(34))!=selected)
                            {paintSegment=segmentIndex;paintPath=i;inspectCommand=selected?-1:j;SceneView.RepaintAll();}
                            EditorGUI.BeginChangeCheck();
                            EditorGUILayout.PropertyField(steps.GetArrayElementAtIndex(j), GUIContent.none);
                            if(EditorGUI.EndChangeCheck()) {paintSegment=segmentIndex;paintPath=i;inspectCommand=j;SceneView.RepaintAll();}
                            ListTools(steps,j);
                        }
                    }
                    Space(5);
                    for (int row = 0; row < 2; row++)
                    {
                        using (new HorizontalScope())
                        {
                            for (int k = row*4+1; k <= Mathf.Min(4*row+4,actions.Length-1); k++)
                            {
                                if (!Button("+ " + actions[k],Height(24))) continue;
                                int next=steps.arraySize;
                                steps.arraySize+=pathRepeat;
                                for(int n=0;n<pathRepeat;n++) steps.GetArrayElementAtIndex(next+n).intValue=k;
                                FinishEdit();
                            }
                        }
                    }
                }
            }
            if (Button("+ Movement path",Height(26)))
                Change("Add movement path", () => Segment.characterMovementList.Add(new CharacterMovement()));
            Note("Directions follow the actor's facing. Left turns and steps. Turn Left rotates in place. Step Wait also applies after the final step.");
        }

        // A local sketch always starts facing up, including when the scene actor is a runtime spawn.
        void DrawPathMap(List<CharacterMovementDirections> actions)
        {
            var r = EditorGUILayout.GetControlRect(false, 136);
            if (Event.current.type != EventType.Repaint) return;
            var points = new List<Vector2Int> { Vector2Int.zero };
            var facing = Vector2Int.up;
            var low = Vector2Int.zero;
            var high = Vector2Int.zero;
            foreach (var action in actions)
            {
                switch (action)
                {
                    case CharacterMovementDirections.None: continue;
                    case CharacterMovementDirections.Left:
                    case CharacterMovementDirections.TurnLeft:
                        facing = new Vector2Int(-facing.y, facing.x);
                        break;
                    case CharacterMovementDirections.Right:
                    case CharacterMovementDirections.TurnRight:
                        facing = new Vector2Int(facing.y, -facing.x);
                        break;
                    case CharacterMovementDirections.Backward:
                    case CharacterMovementDirections.TurnAround:
                        facing = -facing;
                        break;
                }
                if (action is CharacterMovementDirections.TurnLeft or CharacterMovementDirections.TurnRight
                    or CharacterMovementDirections.TurnAround) continue;
                var point = points[points.Count-1] + facing;
                points.Add(point);
                low = Vector2Int.Min(low,point);
                high = Vector2Int.Max(high,point);
            }

            EditorGUI.DrawRect(r, new Color(0,0,0,.14f));
            var board = new Rect(r.x+12,r.y+12,r.width-185,r.height-24);
            float cell = Mathf.Min(24,board.width/(high.x-low.x+1),board.height/(high.y-low.y+1));
            var middle = (Vector2)(low+high)*.5f;
            Vector2 Local(Vector2 p) => board.center + Vector2.Scale(p-middle, new Vector2(cell,-cell));
            var origin = Local(Vector2.zero);
            var ink = Hue(Track.Movement);
            var grid = new Color(.5f,.5f,.5f,.18f);
            if (cell > 6)
            {
                for (float x = board.x + (origin.x-board.x)%cell; x < board.xMax; x += cell)
                    EditorGUI.DrawRect(new Rect(x,board.y,1,board.height),grid);
                for (float y = board.y + (origin.y-board.y)%cell; y < board.yMax; y += cell)
                    EditorGUI.DrawRect(new Rect(board.x,y,board.width,1),grid);
            }
            for (int j = 1; j < points.Count; j++)
            {
                Vector2 a = Local(points[j-1]), b = Local(points[j]);
                var min = Vector2.Min(a,b);
                var max = Vector2.Max(a,b);
                EditorGUI.DrawRect(Rect.MinMaxRect(min.x-1,min.y-1,max.x+2,max.y+2), ink);
            }
            var last = points[points.Count-1];
            var end = Local(last);
            EditorGUI.DrawRect(new Rect(origin.x-4,origin.y-4,9,9),Hue(Track.Overview));
            EditorGUI.DrawRect(new Rect(end.x-4,end.y-4,9,9),ink);
            Vector2 dir = new Vector2(facing.x,-facing.y);
            var tip = end + dir*11;
            var side = new Vector2(-dir.y,dir.x)*6;
            using (new Handles.DrawingScope(ink))
                Handles.DrawAAConvexPolygon(tip,end+side,end-side);

            float left = r.xMax-148;
            GUI.Label(new Rect(left,r.y+17,145,19),"LOCAL PATH",caption);
            GUI.Label(new Rect(left,r.y+39,145,20),$"{points.Count-1} steps",strong);
            GUI.Label(new Rect(left,r.y+63,145,20),$"Right {last.x}    Forward {last.y}",muted);
            GUI.Label(new Rect(left,r.y+87,145,20),"Initial facing is up",muted);
        }

        void DrawSound()
        {
            using (new VerticalScope(card))
            {
                Section("Cutscene audio", Track.Sound);
                var sound = SegmentField.FindPropertyRelative("sound");
                EditorGUI.BeginChangeCheck();
                Field(sound,"clip","Clip");
                if(EditorGUI.EndChangeCheck()) sound.FindPropertyRelative("startOffset").floatValue=0;
                var clip = sound.FindPropertyRelative("clip").objectReferenceValue as AudioClip;
                if (clip) Label($"Length   {clip.length:0.##} s    /    {clip.channels} channels", muted);
                using (new EditorGUI.DisabledScope(!clip)) Field(sound,"waitTime","Start delay (s)");
                if(clip)
                {
                    EditorGUILayout.Slider(sound.FindPropertyRelative("startOffset"),0,Mathf.Max(0,clip.length-.01f),new GUIContent("Start in clip (s)"));
                    Field(sound,"gainDb","Gain (dB)");
                }
                Field(sound,"waitForStop","Stop after (s)");
                Field(sound,"waitForCompletion","Wait for completion");
                if(clip) AudioTools(clip,sound);
                Note(clip ? "The previous clip continues until this one starts. Stop after counts from playback start." :
                    "Leave Clip empty to keep the previous sound. Stop after counts from this segment's start.");
            }
        }

        void DrawFunctions()
        {
            var calls = SegmentField.FindPropertyRelative("functionCall_List");
            Note("Add a timed action for each function that needs its own delay. If both waits are on, the delay starts when both tracks finish.");
            ActionTools();
            for (int i = 0; i < calls.arraySize; i++)
            {
                var evt=Segment.functionCall_List[i].functionToActivate;
                if(evt.GetPersistentEventCount()==1 && evt.GetPersistentTarget(0) is StudioShot &&
                    evt.GetPersistentMethodName(0)==nameof(StudioShot.Play))
                {
                    if(Button("Studio shot & stage cues   /   Edit in Camera",Height(26))) EditBeat(segmentIndex,Track.Camera);
                    continue;
                }
                using (new VerticalScope(card))
                {
                    using (new HorizontalScope())
                    {
                        Label((Selected($"functionCall_List.Array.data[{i}].waitTime_Script")?"►  ":"")+$"Action {i + 1}", strong);
                        FlexibleSpace();
                        ListTools(calls,i);
                    }
                    var entry = calls.GetArrayElementAtIndex(i);
                    Field(entry,"waitForDialogue","Wait for dialogue");
                    Field(entry,"waitForMovement","Wait for movement");
                    Field(entry,"waitTime_Script","Delay (s)");
                    Field(entry,"holdAfterCall","Hold after completion (s)");
                    Note(ActionTiming(Segment.functionCall_List[i]));
                    Field(entry,"functionToActivate","Function");
                    ActionCoverage(Segment.functionCall_List[i]);
                    if (evt.GetPersistentEventCount() > 1)
                        Note("These functions run together. Add a separate timed action to give a function its own delay.");
                    Field(entry,"rehearsalEffect","Rehearsal effect");
                    var call = Segment.functionCall_List[i];
                    if (call.rehearsalEffect != FunctionCall.RehearsalEffect.Automatic)
                    {
                        Field(entry,"rehearsalTarget","Preview target");
                        if (call.rehearsalEffect == FunctionCall.RehearsalEffect.PlayAnimation)
                            Field(entry,"rehearsalClip","Preview clip");
                    }
                    else if (evt.GetPersistentEventCount() > Enumerable.Range(0,evt.GetPersistentEventCount()).Count(j=>CanRehearseListener(evt,j)))
                        Note("For custom gameplay methods, choose a visual rehearsal effect above.");
                }
            }
            if (Button("+ Timed action", Height(26)))
                Change("Add timed action", () => Segment.functionCall_List.Add(new FunctionCall()));
        }
    }
}
