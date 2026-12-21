using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        [SerializeField] bool inlineMonitor=true;
        [SerializeField] bool pauseChoices;
        int choiceRow=-1, choiceBeat=-1;
        float choiceTime;
        Vector2 inspectorScroll;

        bool InlineMonitor => inlineMonitor && !dock && page==Page.Segment && position.width>=1280;
        void DrawInspector()
        {
            var b=beats[segmentIndex];
            using(new VerticalScope(EditorStyles.helpBox, Width(Mathf.Clamp(position.width*.26f,321,460)),ExpandHeight(true)))
            {
                Section("Shot monitor",Track.Camera);
                var rect=GUILayoutUtility.GetAspectRect(Aspect);
                EditorGUI.DrawRect(rect,Color.black);
                float local=shotCursor*b.length;
                if(Event.current.type==EventType.Repaint)
                {
                    bool oldScreen=screen;
                    float oldCursor=cursor;
                    try
                    {
                        screen=true;
                        cursor=b.start+local;
                        RenderBeat(b,rect);
                    }
                    finally {screen=oldScreen;cursor=oldCursor;}
                }
                using(new HorizontalScope())
                {
                    if(Button(running?"Pause":"Play",Width(56)))
                    {
                        if(running) PauseLive();
                        else
                        {
                            if(shotCursor>=1f) shotCursor=0;
                            StartRehearsal(b.start+shotCursor*b.length);
                        }
                    }
                    EditorGUI.BeginChangeCheck();
                    shotCursor=HorizontalSlider(shotCursor,0,1);
                    if(EditorGUI.EndChangeCheck()) PauseLive();
                    Label($"{local:0.00} s",muted,Width(58));
                }
                using(new HorizontalScope())
                {
                    aspectChoice=EditorGUILayout.Popup(aspectChoice,Shapes,Width(75));
                    thirds=Toggle(thirds,"Thirds",EditorStyles.miniButtonLeft);
                    safeFrame=Toggle(safeFrame,"Safe area",EditorStyles.miniButtonMid);
                    centreMark=Toggle(centreMark,"Centre",EditorStyles.miniButtonRight);
                }
                using(new HorizontalScope())
                {
                    letterboxGuides=Toggle(letterboxGuides,"Letterbox bounds",EditorStyles.miniButton);
                    dialogueGuides=Toggle(dialogueGuides,"Dialogue bounds",EditorStyles.miniButton);
                }
                Space(6);
                Section("Cue list   /   select to scrub");
                Label(FinishSummary(b),EditorStyles.wordWrappedMiniLabel);
                inspectorScroll=EditorGUILayout.BeginScrollView(inspectorScroll);
                foreach(var bar in b.bars.OrderBy(x=>x.at))
                {
                    var row=EditorGUILayout.GetControlRect(false,31);
                    Color color=Hue(bar.track);
                    bool live=local>=bar.at && local<=bar.at+Mathf.Max(bar.duration,.06f);
                    EditorGUI.DrawRect(row,live?Alpha(color,.23f):Panel);
                    EditorGUI.DrawRect(new Rect(row.x,row.y,3,row.height),color);
                    string name=BarTitle(b,bar.track,bar.path);
                    GUI.Label(new Rect(row.x+8,row.y,53,31),$"+{bar.at:0.00}",muted);
                    GUI.Label(new Rect(row.x+62,row.y,row.width-123,31),new GUIContent(name,name),strong);
                    GUI.Label(new Rect(row.xMax-60,row.y,60,31),bar.duration>0?$"{bar.duration:0.00} s":"Cue",muted);
                    EditorGUIUtility.AddCursorRect(row,MouseCursor.Link);
                    if(GUI.Button(row,GUIContent.none,GUIStyle.none)) {PauseLive();shotCursor=Mathf.Clamp01(bar.at/b.length);}
                }
                visibilityInfo=EditorGUILayout.Foldout(visibilityInfo,"Actor visibility at playhead",true);
                if(visibilityInfo) VisibilityAt(b.start+local);
                if(b.lines.Count>0)
                {
                    Section("Dialogue route",Track.Dialogue);
                    float start=b.speechStart;
                    foreach(var line in b.lines)
                    {
                        if(Button($"{line.row:00}   {Line(line.row)}",EditorStyles.wordWrappedLabel))
                        {
                            PauseLive();
                            shotCursor=Mathf.Clamp01((start+.001f)/b.length);
                            if(track!=Track.Dialogue)EditBeat(segmentIndex,Track.Dialogue);
                        }
                        start=line.until;
                    }
                }
                EditorGUILayout.EndScrollView();
                using(new HorizontalScope())
                {
                    using(new EditorGUI.DisabledScope(segmentIndex==0))
                        if(Button("Previous")) EditBeat(segmentIndex-1,track);
                    using(new EditorGUI.DisabledScope(segmentIndex+1==beats.Count))
                        if(Button("Next")) EditBeat(segmentIndex+1,track);
                    if(Button("Timeline"))
                    {
                        cursor=b.start+local;
                        Navigate(Page.Timeline);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        // Stop before crossing a branch. Only rehearsal choices are changed.
        bool PauseAtBranch(float before,float after)
        {
            if(!pauseChoices || page!=Page.Timeline || rows.Count==0) return false;
            foreach(var b in beats)
            {
                if(b.End<before || b.start>after) continue;
                foreach(var line in b.lines)
                {
                    float end=b.start+line.until;
                    if(end<=before || end>after || !Links(line.row).Skip(1).Any()) continue;
                    PauseLive();
                    choiceRow=line.row;
                    choiceBeat=b.index;
                    choiceTime=end;
                    cursor=end-.001f;
                    return true;
                }
            }
            return false;
        }
        void BranchPrompt()
        {
            if(choiceRow<0 || choiceRow>=rows.Count || choiceBeat!=CurrentBeat?.index) return;
            using(new VerticalScope(card))
            {
                Section("Choose a rehearsal route",Track.Dialogue);
                Label(Line(choiceRow),EditorStyles.wordWrappedLabel);
                int index=0;
                foreach(var link in Links(choiceRow))
                {
                    using(new EditorGUI.DisabledScope(link.row<0 || link.row>=rows.Count))
                    {
                        if(Button($"{link.text}    →    {link.row:00}",Height(25)))
                        {
                            choices[choiceRow]=index;
                            choiceRow=-1;
                            ClearBoard();
                            Plan();
                            StartRehearsal(Mathf.Min(Total,choiceTime+.001f));
                            GUIUtility.ExitGUI();
                        }
                    }
                    index++;
                }
            }
        }
    }
}
