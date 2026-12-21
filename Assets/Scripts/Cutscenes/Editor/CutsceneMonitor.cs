using UnityEditor;
using UnityEngine;

namespace Steps.EditorTools
{
    // This dock can sit alongside the Scene view while handles are dragged.
    sealed class CutsceneMonitor : EditorWindow
    {
        internal CutsceneStudio studio;
        internal static CutsceneMonitor Open(CutsceneStudio owner)
        {
            var window=CreateInstance<CutsceneMonitor>();
            window.studio=owner;
            window.titleContent=new GUIContent("Shot Monitor");
            window.minSize=new Vector2(320,215);
            window.Show();
            return window;
        }

        void OnGUI()
        {
            if(!studio || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Open Shot Monitor from Cutscene Studio in Edit Mode.",MessageType.Info);
                return;
            }
            studio.DrawMonitor(position.size);
        }
        void OnDisable()
        {
            if(studio) studio.MonitorClosed();
        }
    }

    public sealed partial class CutsceneStudio
    {
        CutsceneMonitor dock;
        float shotCursor;
        bool DockPreview=>(dock || InlineMonitor) && page==Page.Segment && manager && segmentIndex>=0 && segmentIndex<beats.Count;
        void ToggleDock()
        {
            if(dock) dock.Close();
            else dock=CutsceneMonitor.Open(this);
        }
        internal void MonitorClosed()
        {
            dock=null;
            if(page!=Page.Timeline) DisposeStage();
            Repaint();
        }

        internal void DrawMonitor(Vector2 size)
        {
            if(!manager || beats.Count==0 || (page!=Page.Timeline && !DockPreview))
            {
                EditorGUILayout.HelpBox("Open a segment to frame a shot, or use Timeline for synchronized playback.",MessageType.Info);
                return;
            }
            bool live=page==Page.Timeline;
            var b=live ? CurrentBeat : beats[segmentIndex];
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label($"Shot {b.index:00}",EditorStyles.miniBoldLabel,GUILayout.Width(64));
                if(live)
                {
                    GUILayout.Label("Timeline",EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                }
                else
                {
                    if (GUILayout.Button(running ? "Pause" : "Play",EditorStyles.toolbarButton,GUILayout.Width(46)))
                    {
                        if (running) PauseLive();
                        else
                        {
                            if (shotCursor >= 1f) shotCursor = 0f;
                            StartRehearsal(b.start+shotCursor*b.length);
                        }
                    }
                    EditorGUI.BeginChangeCheck();
                    shotCursor=GUILayout.HorizontalSlider(shotCursor,0,1);
                    if (EditorGUI.EndChangeCheck()) PauseLive();
                }
                GUILayout.Label($"{(live?cursor-b.start:shotCursor*b.length):0.00} s",GUILayout.Width(64));
            }
            if(Event.current.type!=EventType.Repaint) return;
            float width=Mathf.Min(size.x,(size.y-22)*Aspect);
            var area=new Rect((size.x-width)/2,(size.y+22-width/Aspect)/2,width,width/Aspect);
            EditorGUI.DrawRect(new Rect(0,22,size.x,size.y-22),Color.black);
            float saved=cursor;
            bool previous=screen;
            try
            {
                screen=true;
                if(!live) cursor=b.start+shotCursor*b.length;
                RenderBeat(b,area);
            }
            finally {cursor=saved;screen=previous;}
        }
    }
}
