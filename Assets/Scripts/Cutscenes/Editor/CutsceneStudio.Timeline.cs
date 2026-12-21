using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        static readonly string[] Shapes = {"16 : 9","16 : 10","21 : 9","4 : 3"};
        static readonly float[] Aspects = {16f/9,1.6f,21f/9,4f/3};
        static readonly string[] Snaps = {"Free","0.05 s","0.1 s","0.5 s","Frame","Cues"};
        static readonly float[] Grids = {0,.05f,.1f,.5f};
        static readonly float[] Rates = {.25f,.5f,1,1.5f,2};
        static readonly string[] Speeds = {"0.25×","0.5×","1×","1.5×","2×"};
        static readonly int[] FramesPerSecond = {24,25,30,60};
        static readonly string[] FrameLabels = {"24 fps","25 fps","30 fps","60 fps"};
        [SerializeField] int aspectChoice, snapChoice=1, rateIndex=2, fpsIndex=2;
        [SerializeField] bool thirds, safeFrame, centreMark;
        bool loop;
        float inTime, outTime=-1;
        float Aspect => Aspects[aspectChoice];
        float Rate => Rates[rateIndex];
        int Fps => FramesPerSecond[fpsIndex];
        float OutTime => outTime>0?Mathf.Min(outTime,Total):Total;
        float InTime => Mathf.Clamp(inTime,0,Mathf.Max(0,OutTime-.001f));
        void ResetRange() {loop=false;inTime=0;outTime=-1;}
        void MarkIn() {inTime=Mathf.Min(cursor,Mathf.Max(0,Total-.001f)); if(outTime<=inTime)outTime=-1;loop=true;}
        void MarkOut() {outTime=Mathf.Max(.001f,cursor);if(inTime>=outTime)inTime=0;loop=true;}
        void StepFrame(int sign) => Seek((Mathf.Round(cursor*Fps)+sign)/Fps);
        void TogglePlayback()
        {
            if(running) {PauseLive();return;}
            if(phase==Phase.Return && !fullRun) {StartComplete();return;}
            if(phase!=Phase.Sequence) {StartRehearsal(cursor);return;}
            if(loop && (cursor<InTime || cursor>=OutTime)) cursor=InTime;
            StartRehearsal(cursor>=Total?0:cursor);
        }

        void FramingTools()
        {
            using(new HorizontalScope())
            {
                Label("Framing",caption,Width(62));
                aspectChoice=EditorGUILayout.Popup(aspectChoice,Shapes,Width(78));
                thirds=Toggle(thirds,"Thirds",EditorStyles.miniButtonLeft,Width(57));
                safeFrame=Toggle(safeFrame,"Safe area",EditorStyles.miniButtonMid,Width(70));
                centreMark=Toggle(centreMark,"Centre",EditorStyles.miniButtonRight,Width(58));
                FlexibleSpace();
                Label("Snap",muted,Width(35));
                snapChoice=EditorGUILayout.Popup(snapChoice,Snaps,Width(72));
            }
            using(new HorizontalScope())
            {
                letterboxGuides=Toggle(letterboxGuides,"Letterbox bounds",EditorStyles.miniButton);
                dialogueGuides=Toggle(dialogueGuides,"Dialogue bounds",EditorStyles.miniButton);
                bilingual=Toggle(bilingual,"Norwegian + English",EditorStyles.miniButton);
            }
        }
        void Guides(Rect r)
        {
            var guide=new Color(1,1,1,.5f);
            if(thirds) for(int i=1;i<=2;i++)
            {
                EditorGUI.DrawRect(new Rect(r.x+r.width*i/3,r.y,1,r.height),guide);
                EditorGUI.DrawRect(new Rect(r.x,r.y+r.height*i/3,r.width,1),guide);
            }
            if(centreMark)
            {
                EditorGUI.DrawRect(new Rect(r.center.x-9,r.center.y,19,1),Color.white);
                EditorGUI.DrawRect(new Rect(r.center.x,r.center.y-9,1,19),Color.white);
            }
            if(safeFrame)
            {
                var safe=new Rect(r.x+r.width*.05f,r.y+r.height*.05f,r.width*.9f,r.height*.9f);
                EditorGUI.DrawRect(new Rect(safe.x,safe.y,1,safe.height),guide);
                EditorGUI.DrawRect(new Rect(safe.xMax,safe.y,1,safe.height),guide);
                EditorGUI.DrawRect(new Rect(safe.x,safe.y,safe.width,1),guide);
                EditorGUI.DrawRect(new Rect(safe.x,safe.yMax,safe.width,1),guide);
            }
        }
        void Transport(Beat beat)
        {
            using(new HorizontalScope())
            {
                if(Button("‹",Width(27))) StepFrame(-1);
                if(Button("›",Width(27))) StepFrame(1);
                fpsIndex=EditorGUILayout.Popup(fpsIndex,FrameLabels,Width(68));
                int rate=EditorGUILayout.Popup(rateIndex,Speeds,Width(60));
                if(rate!=rateIndex){Sound();rateIndex=rate;}
                FlexibleSpace();
                loop=Toggle(loop,"Loop",EditorStyles.miniButton,Width(49));
                if(Button(new GUIContent("In","Loop from cursor"),Width(32))) MarkIn();
                if(Button(new GUIContent("Out","Loop to cursor"),Width(38))) MarkOut();
                if(Button("Segment",Width(70))) {inTime=beat.start;outTime=beat.End;loop=true;Seek(beat.start);}
                if(Button("Clear",Width(48))) ResetRange();
            }
            if(Rate!=1) Label("Audio is muted outside normal speed.",muted);
        }

        string BarTitle(Beat b, Track kind, string path)
        {
            var segment=b.segment;
            if(kind==Track.Camera) return b.shot?b.shot.path.ToString():"Camera";
            if(kind==Track.Sound) return segment.sound.clip?segment.sound.clip.name:"Carry / stop";
            if(kind==Track.Dialogue) return segment.cutsceneDialogue.speakerName.ToString();
            if(path==null) return "Stage cue";
            int start=path.IndexOf('[')+1;
            int index=int.Parse(path.Substring(start,path.IndexOf(']')-start));
            if(IsStageCue(path))
            {
                var cue=b.shot.cues[index];
                return cue.action+"   /   "+(cue.player?"Player":cue.owner?cue.owner.name:"Unassigned");
            }
            if(kind==Track.Movement) return ActorName(segment.characterMovementList[index].moveableEntity);
            var evt=segment.functionCall_List[index].functionToActivate;
            return evt.GetPersistentEventCount()>0?evt.GetPersistentMethodName(0):"Delay";
        }

        float dragOrigin, dragBase;
        float SnapDelay(float raw, bool free)
        {
            if(free || snapChoice==0) return Mathf.Max(raw,0);
            if(snapChoice==5)
            {
                float best=raw, tolerance=9/units;
                void Consider(float at)
                {
                    float distance=Mathf.Abs(raw+dragBase-at);
                    if(distance>=tolerance || Mathf.Abs(at-dragOrigin)<.0001f) return;
                    tolerance=distance;
                    best=at-dragBase;
                }
                foreach(var b in beats)
                {
                    Consider(b.start);
                    Consider(b.End);
                    foreach(var bar in b.bars)
                    {
                        if(bar.path==dragPath && b.index==dragBeat) continue;
                        Consider(b.start+bar.at);
                        Consider(b.start+bar.at+bar.duration);
                    }
                }
                return Mathf.Max(0,best);
            }
            float grid=snapChoice==4?1f/Fps:Grids[snapChoice];
            return Mathf.Max(0,Mathf.Round(raw/grid)*grid);
        }

        static bool IsStageCue(string path)=>path!=null && path.StartsWith("cues.",StringComparison.Ordinal);

        float Delay(Beat b,string path,float? set=null)
        {
            if(!IsStageCue(path))
            {
                var prop=Segments.GetArrayElementAtIndex(b.index).FindPropertyRelative(path);
                if(set.HasValue) prop.floatValue=set.Value;
                return prop.floatValue;
            }
            using var shot=new SerializedObject(b.shot);
            var value=shot.FindProperty(path);
            if(set.HasValue && !Mathf.Approximately(value.floatValue,set.Value))
            {
                BeforeChange();
                value.floatValue=set.Value;
                shot.ApplyModifiedProperties();
                plannedRevision=int.MinValue;
                Repaint();
            }
            return value.floatValue;
        }

        string dragPath;
        int dragBeat;
        bool retiming;
        float clickedAt;
        [SerializeField] bool pinned=true;
        string selectedPath;
        int selectedPart=-1;
        bool Selected(string path)=>selectedPart==segmentIndex && selectedPath==path;
        void PinnedTimeline()
        {
            using(new HorizontalScope())
            {
                pinned=Toggle(pinned,"Timeline",EditorStyles.miniButton,Width(80));
                if(pinned)
                {
                    Label("Click to edit    ·    Drag to retime",muted);
                    FlexibleSpace();
                    snapChoice=EditorGUILayout.Popup(snapChoice,Snaps,Width(72));
                    zoomTimeline=HorizontalSlider(zoomTimeline,1,36,Width(86));
                }
            }
            if(!pinned) {SegmentFooter();return;}
            var b=beats[segmentIndex];
            if(selectedPart==segmentIndex && selectedPath!=null)
            {
                var bar=b.bars.Find(item=>item.path==selectedPath);
                if(bar.path!=null && (bar.track==track || IsStageCue(bar.path) && track==Track.Camera))
                {
                    using(new HorizontalScope())
                    {
                        Label(BarTitle(b,bar.track,bar.path),strong,MinWidth(50));
                        FlexibleSpace();
                        Label("Delay (s)",muted,Width(58));
                        EditorGUI.BeginChangeCheck();
                        float delay=EditorGUILayout.FloatField(Delay(b,bar.path),Width(65));
                        if(EditorGUI.EndChangeCheck())Delay(b,bar.path,Mathf.Max(0,delay));
                        Label($"Starts ~{b.start+bar.at:0.00} s",muted,Width(98));
                    }
                }
            }
            cursor=b.start+shotCursor*b.length;
            SequenceCanvas(b);
        }
        void DragClip(Rect rect, Beat b, Track kind, string path, float at, float scale)
        {
            var e=Event.current;
            int id=GUIUtility.GetControlID(FocusType.Passive);
            EditorGUIUtility.AddCursorRect(rect,MouseCursor.SlideArrow);
            if(e.type==EventType.MouseDown && e.button==0 && rect.Contains(e.mousePosition))
            {
                retiming=false;
                selectedPath=path;
                selectedPart=b.index;
                if(e.clickCount==2) EditBeat(b.index,IsStageCue(path)?Track.Camera:kind);
                GUIUtility.hotControl=movingBar=id;
                dragPath=path;
                dragBeat=b.index;
                initialMouse=e.mousePosition.x;
                initialDelay=Delay(b,path);
                units=scale;
                dragOrigin=b.start+at;
                dragBase=dragOrigin-initialDelay;
                clickedAt=at;
                if(kind==Track.Dialogue)
                {
                    float local=at+(e.mousePosition.x-rect.x)/scale;
                    foreach(var line in b.lines)
                    {
                        if(local<line.until)break;
                        clickedAt=line.until;
                    }
                    clickedAt+=.001f;
                }
                Seek(b.start+clickedAt);
                Undo.IncrementCurrentGroup();
                dragGroup=Undo.GetCurrentGroup();
                e.Use();
            }
            if(movingBar!=id || GUIUtility.hotControl!=id) return;
            if(e.type==EventType.MouseDrag)
            {
                retiming=true;
                float next=SnapDelay(initialDelay+(e.mousePosition.x-initialMouse)/units,e.shift);
                Delay(b,path,next);
                cursor=dragBase+next;
                e.Use();
            }
            if(e.rawType==EventType.MouseUp)
            {
                GUIUtility.hotControl=movingBar=0;
                Undo.CollapseUndoOperations(dragGroup);
                if(!retiming)
                {
                    pinned=true;
                    if(page==Page.Segment){segmentIndex=b.index;shotCursor=Mathf.Clamp01(clickedAt/b.length);}
                    EditBeat(b.index,IsStageCue(path)?Track.Camera:kind);
                }
                e.Use();
            }
        }

        // Keep one lane per concurrent cue, with fixed track labels while zooming.
        void SequenceCanvas(Beat beat)
        {
            const float row=24, gutter=91, top=48;
            var counts=new int[6];
            var first=new int[6];
            int rowsCount=0;
            for(int i=1;i<=5;i++)
            {
                first[i]=rowsCount;
                counts[i]=Math.Max(1,beats.Max(b=>b.bars.Count(bar=>(int)bar.track==i)));
                rowsCount+=counts[i];
            }
            float height=top+rowsCount*row;
            var viewport=EditorGUILayout.GetControlRect(false,Mathf.Min(height+19,page==Page.Segment?Mathf.Clamp(position.height*.24f,132,232):Mathf.Max(204,position.height*.36f)));
            if(viewport.width<120 || Total<=0 || float.IsInfinity(Total) || float.IsNaN(Total)) return;
            float span=(viewport.width-gutter-20)*zoomTimeline;
            float scale=span/Total;
            if(running && (cursor*scale+gutter-timelineScroll.x>=viewport.width-22 || cursor*scale<timelineScroll.x))
                timelineScroll.x=Mathf.Max(0,cursor*scale-12);
            EditorGUI.DrawRect(viewport,Panel);
            timelineScroll=GUI.BeginScrollView(viewport,timelineScroll,new Rect(0,0,span+gutter,height));
            try
            {
                float X(float time)=>gutter+time*scale;
                float spacing=Mathf.Max(.05f,Mathf.Ceil(54/scale*20)/20);
                for(float tick=0;tick<Total;tick+=spacing)
                {
                    float x=X(tick);
                    EditorGUI.DrawRect(new Rect(x,0,1,height),Alpha(Ink,.14f));
                    GUI.Label(new Rect(x+3,0,52,21),$"{tick:0.##}s",muted);
                }
                if(loop)
                {
                    EditorGUI.DrawRect(new Rect(X(InTime),20,(OutTime-InTime)*scale,3),Hue(Track.Movement));
                    EditorGUI.DrawRect(new Rect(gutter,0,InTime*scale,height),new Color(0,0,0,.23f));
                    EditorGUI.DrawRect(new Rect(X(OutTime),0,(Total-OutTime)*scale,height),new Color(0,0,0,.23f));
                }
                for(int i=1;i<=5;i++)
                    EditorGUI.DrawRect(new Rect(gutter,top+first[i]*row,span,counts[i]*row-1),Alpha(Hue((Track)i),.065f));

                float left=timelineScroll.x+gutter;
                var e=Event.current;
                foreach(var b in beats)
                {
                    float x=X(b.start);
                    var head=new Rect(x,24,Mathf.Max(1,b.length*scale-1),22);
                    EditorGUI.DrawRect(head,Alpha(Hue(Track.Overview),b==beat?.32f:.1f));
                    GUI.Label(head,new GUIContent($" {b.index:00}   {SegmentName(b.segment)}",$"{b.length:0.00} s"),strong);
                    if(e.type==EventType.MouseDown && e.clickCount==2 && head.Contains(e.mousePosition) && e.mousePosition.x>=left)
                        EditBeat(b.index);
                    EditorGUI.DrawRect(new Rect(x,24,1,height-24),Alpha(Ink,.35f));
                    var lane=new int[6];
                    foreach(var bar in b.bars)
                    {
                        int i=(int)bar.track;
                        var rect=new Rect(X(b.start+bar.at),top+(first[i]+lane[i]++)*row+3,Mathf.Max(6,bar.duration*scale),row-6);
                        var color=Hue(bar.track);
                        EditorGUI.DrawRect(rect,Alpha(color,b.index==selectedPart && selectedPath==bar.path && bar.path!=null ? .55f:.23f));
                        EditorGUI.DrawRect(new Rect(rect.x,rect.y,3,rect.height),color);
                        string name=BarTitle(b,bar.track,bar.path);
                        GUI.Label(rect,new GUIContent("  "+name,$"{name}   •   {b.start+bar.at:0.00} s   /   {bar.duration:0.00} s"),muted);
                        if(bar.track==Track.Dialogue)
                        {
                            float from=bar.at;
                            foreach(var line in b.lines)
                            {
                                var lineRect=new Rect(X(b.start+from),rect.y,(line.until-from)*scale,rect.height);
                                EditorGUI.DrawRect(lineRect,Panel);
                                EditorGUI.DrawRect(lineRect,Alpha(color,.24f));
                                EditorGUI.DrawRect(new Rect(lineRect.x,rect.y,2,rect.height),color);
                                GUI.Label(lineRect,new GUIContent($"  {line.row}   {ShortLine(Line(line.row))}",
                                    DialogueTitle(b.segment.cutsceneDialogue,line.row)),muted);
                                from=line.until;
                            }
                        }
                        if(bar.path!=null)
                        {
                            rect.xMin=Mathf.Max(left,rect.xMin);
                            DragClip(rect,b,bar.track,bar.path,bar.at,scale);
                        }
                    }
                }
                EditorGUI.DrawRect(new Rect(X(cursor),0,2,height),Ink);
                EditorGUI.DrawRect(new Rect(X(cursor)-3,0,8,6),Ink);
                EditorGUI.DrawRect(new Rect(timelineScroll.x,0,gutter,height),Panel);
                GUI.Label(new Rect(timelineScroll.x,0,gutter,top),$"{Mathf.RoundToInt(cursor*Fps)} f",Centered(true));
                for(int i=1;i<=5;i++)
                {
                    var label=new Rect(timelineScroll.x,top+first[i]*row,gutter,counts[i]*row-1);
                    EditorGUI.DrawRect(new Rect(label.x,label.y,3,label.height),Hue((Track)i));
                    GUI.Label(label,"   "+Tracks[i],caption);
                    if(GUI.Button(label,GUIContent.none,GUIStyle.none)) EditBeat(beat.index,(Track)i);
                }
                int ruler=GUIUtility.GetControlID(FocusType.Passive);
                if(e.type==EventType.MouseDown && e.button==0 && e.mousePosition.x>=left && e.mousePosition.y>=0 && e.mousePosition.y<height)
                    GUIUtility.hotControl=ruler;
                if(GUIUtility.hotControl==ruler)
                {
                    if(e.type==EventType.MouseDown || e.type==EventType.MouseDrag)
                    {
                        Seek((e.mousePosition.x-gutter)/scale);
                        if(page==Page.Segment)
                        {
                            int next=CurrentBeat.index;
                            shotCursor=Mathf.InverseLerp(CurrentBeat.start,CurrentBeat.End,cursor);
                            if(next!=segmentIndex){segmentIndex=next;details=Vector2.zero;paintPath=-1;Repaint();}
                        }
                        e.Use();
                    }
                    if(e.rawType==EventType.MouseUp) {GUIUtility.hotControl=0;e.Use();}
                }
            }
            finally {GUI.EndScrollView();}
        }
    }
}
