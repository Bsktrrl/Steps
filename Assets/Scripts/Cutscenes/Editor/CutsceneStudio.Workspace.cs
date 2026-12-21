using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        [SerializeField] string segmentQuery = "";
        [SerializeField] int filterTrack, filterStatus;
        [SerializeField] bool shortcuts, compact;
        static readonly string[] FilterTracks = { "All tracks", "Camera", "Movement", "Dialogue", "Sound", "Functions" };
        static readonly string[] StatusFilters = { "All stages", "Draft", "In review", "Approved", "Revisit" };
        Color Panel => dark ? new Color32(39,43,50,255) : new Color32(215,220,225,255);
        Color Ink => dark ? new Color32(228,234,241,255) : new Color32(35,45,58,255);
        GUIStyle Centered(bool bold = false) => new GUIStyle(bold ? caption : muted)
            { alignment=TextAnchor.MiddleCenter, normal={textColor=Ink} };

        void WorkspaceBar()
        {
            var bar = EditorGUILayout.GetControlRect(false, 39);
            EditorGUI.DrawRect(bar, Panel);
            EditorGUI.DrawRect(new Rect(bar.x,bar.yMax-1,bar.width,1),Alpha(Hue(Track.Overview),.48f));
            float x=bar.x+9;
            Rect Take(float width)
            {
                var rect=new Rect(x,bar.y+9,width,21);
                x+=width+5;
                return rect;
            }
            var logo=Take(22);
            for(int i=0;i<3;i++)
                EditorGUI.DrawRect(new Rect(logo.x+i*7,logo.y+12-i*5,5,8+i*5),Hues[i]);
            GUI.Label(Take(145),"CUTSCENE   STUDIO",strong);
            var target = (CutSceneManager)EditorGUI.ObjectField(Take(Mathf.Clamp(bar.width-695,126,330)),manager,typeof(CutSceneManager),true);
            if (target != manager) {Bind(target); GUIUtility.ExitGUI();}
            if (GUI.Button(Take(86),"Find in level",EditorStyles.miniButton)) { FindManager(); GUIUtility.ExitGUI(); }
            using(new EditorGUI.DisabledScope(!manager))
                if(GUI.Button(Take(56),"Locate",EditorStyles.miniButton)) EditorGUIUtility.PingObject(manager);
            if(manager && bar.xMax-x>390)
                GUI.Label(Take(bar.xMax-x-314),manager.gameObject.scene.name+(manager.gameObject.scene.isDirty?"  •  unsaved":""),muted);
            x=bar.xMax-306;
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUI.Button(Take(76),"Library",EditorStyles.miniButton)) { Navigate(Page.Library); GUIUtility.ExitGUI(); }
                if(GUI.Button(Take(121),dock?"Close monitor":"Pop out monitor",EditorStyles.miniButton)) ToggleDock();
                shortcuts=GUI.Toggle(Take(89),shortcuts,"Shortcuts",EditorStyles.miniButton);
            }
            if(shortcuts) Note("Ctrl / Cmd + F   Search segments     •     Alt + arrows   Previous / next segment     •     1–6   Track tabs\nTimeline     Space   Play / pause     •     , / .   One frame     •     I / O   Loop boundaries     •     L   Loop     •     F   Fit     •     Shift + drag   Free timing");
        }

        void WorkspaceKeys()
        {
            var e=Event.current;
            if(e.type!=EventType.KeyDown || GUIUtility.hotControl!=0 || beats.Count==0) return;
            if((e.control || e.command) && e.keyCode==KeyCode.F)
            {
                EditorGUI.FocusTextInControl("StudioSearch");
                e.Use();
                return;
            }
            if(EditorGUIUtility.editingTextField || e.control || e.command) return;
            if(e.alt && (e.keyCode==KeyCode.LeftArrow || e.keyCode==KeyCode.RightArrow))
            {
                int index=page==Page.Timeline?CurrentBeat.index:segmentIndex;
                index=Mathf.Clamp(index+(e.keyCode==KeyCode.LeftArrow?-1:1),0,beats.Count-1);
                e.Use();
                if(page==Page.Timeline) Seek(beats[index].start);
                else {sidebar.y=index*RowHeight;EditBeat(index,track);}
                return;
            }
            if(e.alt) return;
            int tab=(int)e.keyCode-(int)KeyCode.Alpha1;
            if(page==Page.Segment && tab>=0 && tab<Tracks.Length) {e.Use();EditBeat(segmentIndex,(Track)tab);}
            if(page!=Page.Timeline) return;
            switch(e.keyCode)
            {
                case KeyCode.Space: TogglePlayback(); break;
                case KeyCode.Comma: StepFrame(-1); break;
                case KeyCode.Period: StepFrame(1); break;
                case KeyCode.I: MarkIn(); break;
                case KeyCode.O: MarkOut(); break;
                case KeyCode.L: loop=!loop; break;
                case KeyCode.F: zoomTimeline=1;timelineScroll=Vector2.zero;break;
                default: return;
            }
            e.Use();
            Repaint();
        }

        float RowHeight => compact ? 35 : 62;
        bool Filtering => filterTrack!=0 || filterStatus!=0 || !string.IsNullOrWhiteSpace(segmentQuery);
        void ResetFilters() {segmentQuery="";filterTrack=filterStatus=0;}
        void DrawFilters()
        {
            using(new HorizontalScope())
            {
                GUI.SetNextControlName("StudioSearch");
                segmentQuery=EditorGUILayout.TextField(segmentQuery,EditorStyles.toolbarSearchField);
                if(Button(new GUIContent("×","Clear all filters"),EditorStyles.miniButton,Width(23))) ResetFilters();
                compact=Toggle(compact,new GUIContent("≡","Compact segment rows"),EditorStyles.miniButton,Width(23));
            }
            using(new HorizontalScope())
            {
                filterTrack=EditorGUILayout.Popup(filterTrack,FilterTracks);
                filterStatus=EditorGUILayout.Popup(filterStatus,StatusFilters);
            }
        }
        bool Matches(int i, CutSceneSegment s)
        {
            if(!Filtering) return true;
            if(filterTrack!=0 && !Active(s,(Track)filterTrack)) return false;
            var entry=Memo(i);
            if(filterStatus!=0 && filterStatus!=(int)(entry?.status??StudioNotebook.Status.Draft)+1) return false;
            string query=segmentQuery.Trim();
            bool Has(string value)=>value!=null && value.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
            if(Has($"{i:00} {SegmentName(s)} {Summary(s)} {Description(s)} {s.cutsceneDialogue.speakerName} {entry?.notes} {(s.sound.clip?s.sound.clip.name:"")}")) return true;
            if(s.characterMovementList.Any(p=>Has(ActorName(p.moveableEntity)))) return true;
            if(i<beats.Count && beats[i].lines.Any(l=>Has(Line(l.row)))) return true;
            foreach(var call in s.functionCall_List)
            {
                var evt=call.functionToActivate;
                for(int j=0;j<evt.GetPersistentEventCount();j++)
                    if(Has(evt.GetPersistentMethodName(j)) || (evt.GetPersistentTarget(j) && Has(evt.GetPersistentTarget(j).name))) return true;
            }
            return false;
        }

        void SegmentBadge(Rect r,int i)
        {
            if(i>=beats.Count) return;
            var status=Memo(i)?.status??StudioNotebook.Status.Draft;
            var color=status switch
            {
                StudioNotebook.Status.Approved=>Hue(Track.Sound),
                StudioNotebook.Status.InReview=>Hue(Track.Movement),
                StudioNotebook.Status.Revisit=>Hue(Track.Functions),
                _=>Color.gray
            };
            EditorGUI.DrawRect(new Rect(r.xMax-34,r.y+10,6,6),color);
            GUI.Label(new Rect(r.xMax-39,r.y+4,17,18),new GUIContent("",status.ToString()));
            if(!compact) GUI.Label(new Rect(r.xMax-80,r.yMax-22,55,19),$"~{beats[i].length:0.##} s",muted);
        }

        void SegmentHeader()
        {
            var b=beats[segmentIndex];
            using(new VerticalScope(EditorStyles.helpBox))
            {
                using(new HorizontalScope())
                {
                    Label(new GUIContent($"  {segmentIndex:00}   {SegmentName(Segment)}", SegmentName(Segment)),headingStyle,Height(27),MinWidth(75));
                    FlexibleSpace();
                    Label($"~{b.start:0.00} – {b.End:0.00} s",muted,Width(115));
                    if(position.width>=1280 && !dock)
                    {
                        bool enabled=Toggle(inlineMonitor,"Inspector",EditorStyles.miniButton,Width(76));
                        if(enabled!=inlineMonitor) {inlineMonitor=enabled;DisposeStage();GUIUtility.ExitGUI();}
                    }
                    if(Button("Rehearse",Width(84))) {cursor=b.start;Navigate(Page.Timeline);GUIUtility.ExitGUI();}
                }
                using(new HorizontalScope())
                {
                    for(int i=0;i<Tracks.Length;i++)
                    {
                        var t=(Track)i;
                        var r=GUILayoutUtility.GetRect(45,1000,31,31,ExpandWidth(true));
                        bool current=t==track;
                        EditorGUI.DrawRect(r,current?Alpha(Hue(t),.21f):Panel);
                        EditorGUI.DrawRect(new Rect(r.x,r.yMax-3,r.width,3),Alpha(Hue(t),current?1:Active(Segment,t)?.62f:.09f));
                        GUI.Label(r,Tracks[i],Centered(current));
                        EditorGUIUtility.AddCursorRect(r,MouseCursor.Link);
                        if(GUI.Button(r,new GUIContent("",$"{Tracks[i]}  •  {i+1}"),GUIStyle.none) && !current)
                            EditBeat(segmentIndex,t);
                    }
                }
            }
        }

        void SegmentFooter()
        {
            var b=beats[segmentIndex];
            var strip=EditorGUILayout.GetControlRect(false,42);
            EditorGUI.DrawRect(strip,Panel);
            float x=strip.x+100, span=strip.width-190;
            GUI.Label(new Rect(strip.x+8,strip.y,92,42),"SEGMENT",caption);
            for(int i=1;i<=5;i++) EditorGUI.DrawRect(new Rect(x,strip.y+i*6,span,4),Alpha(Hue((Track)i),.08f));
            foreach(var bar in b.bars)
                EditorGUI.DrawRect(new Rect(x+span*bar.at/b.length,strip.y+(int)bar.track*6,Mathf.Max(2,span*bar.duration/b.length),4),Hue(bar.track));
            GUI.Label(new Rect(strip.xMax-83,strip.y,82,42),$"~{b.length:0.00} s",Centered(true));
            var hit=new Rect(x,strip.y,span,42);
            EditorGUIUtility.AddCursorRect(hit,MouseCursor.Link);
            if(GUI.Button(hit,new GUIContent("","Jump to this time in the timeline"),GUIStyle.none))
            {
                cursor=b.start+Mathf.Clamp01((Event.current.mousePosition.x-x)/span)*b.length;
                Navigate(Page.Timeline); GUIUtility.ExitGUI();
            }
        }

        void DrawLiveStatus()
        {
            var scene=manager.StudioScene;
            using(new VerticalScope(card))
            {
                Section("PLAY MODE    /    Live monitor");
                if(CutSceneManager.StudioTesting)
                {
                    Note("Studio test uses temporary progress. Stop Play Mode to discard it.");
                    if(Button("End test")) EditorApplication.ExitPlaymode();
                }
                if(scene==null) {Note("Waiting for a cutscene on the selected manager. Editing resumes after Play Mode.");return;}
                Heading(ObjectNames.NicifyVariableName(scene.TriggerPoint_ToStartCutscene.ToString()));
                int index=manager.StudioSegment;
                if(index<0 || index>=scene.cutsceneSegmentList.Count) {Label("Camera handoff and scene transition",strong);return;}
                Label($"Segment {index:00}   •   {index+1} of {scene.cutsceneSegmentList.Count}   •   {Time.time-manager.StudioStart:0.00} s elapsed",strong);
                Section("Still running or waiting");
                bool any=false;
                foreach(string title in manager.StudioPending)
                {
                    any=true;
                    var row=EditorGUILayout.GetControlRect(false,26);
                    EditorGUI.DrawRect(row,Alpha(Hue(Track.Camera),.15f));
                    GUI.Label(row,"   "+title,strong);
                }
                if(!any) Label(manager.StudioHold??"Finishing segment",muted);
                Space(10);
                using(new HorizontalScope())
                {
                    if(Button(EditorApplication.isPaused?"Resume game":"Pause game")) EditorApplication.isPaused=!EditorApplication.isPaused;
                    using(new EditorGUI.DisabledScope(!EditorApplication.isPaused))
                        if(Button("Advance one frame")) EditorApplication.Step();
                }
            }
        }
    }
}
