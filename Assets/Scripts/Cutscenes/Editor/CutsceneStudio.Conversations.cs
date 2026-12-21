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
        readonly Dictionary<int,int> choices=new();
        readonly HashSet<int> omitted=new();
        NPCs generatorSpeaker;
        Interactable_NPC performer;
        bool generation, skipUsed=true;
        string filterLines="";
        int selectedLine=-1;
        bool EndRow(int i)=>!string.IsNullOrWhiteSpace(rows[i][5]);
        string Option(int i,int n)=>rows[i][language==1?17+4*n:TextColumns[language]+1+n].Trim().Trim('"');
        IEnumerable<(int row,string text)> Links(int i)
        {
            if(EndRow(i)) yield break;
            var cells=rows[i];
            if(Option(i,0).Length==0)
            {
                var raw=cells[16].Trim();
                yield return (raw.Length==0?i+1:int.TryParse(raw,out var id)?id-1:-1,"Continue");
                yield break;
            }
            for(int n=0;n<4;n++)
            {
                string text=Option(i,n);
                if(text.Length>0) yield return (int.TryParse(cells[18+n*4],out int id)?id-1:-1,text);
            }
        }
        IEnumerable<int> Route(int start)
        {
            var visited=new HashSet<int>();
            while(start>=0 && start<rows.Count && visited.Add(start))
            {
                yield return start;
                var links=Links(start).ToList();
                if(links.Count==0) break;
                choices.TryGetValue(start,out int next);
                start=links[Mathf.Clamp(next,0,links.Count-1)].row;
            }
        }

        IEnumerable<string> DialogueChecks()
        {
            if(!cachedSheet || sheetError!=null) yield break;
            var graph=Enumerable.Range(0,rows.Count).Select(i=>Links(i).Select(x=>x.row).ToList()).ToArray();
            var seen=new HashSet<int>();
            var todo=new Stack<int>(startRows);
            while(todo.Count>0)
            {
                int i=todo.Pop();
                if(i<0 || i>=rows.Count || !seen.Add(i)) continue;
                foreach(int next in graph[i]) todo.Push(next);
            }
            // Reverse reachability finds traps even when a branch rejoins a loop.
            var exits=new HashSet<int>(Enumerable.Range(0,rows.Count).Where(EndRow));
            bool changed;
            do
            {
                changed=false;
                for(int i=rows.Count-1;i>=0;i--)
                    if(!exits.Contains(i) && graph[i].Any(exits.Contains)) changed|=exits.Add(i);
            }while(changed);
            if(startRows.Count==0) yield return "No starting rows marked in column E.";
            for(int i=0;i<rows.Count;i++)
            {
                string prefix=$"Dialogue {i}  •  ";
                if(!int.TryParse(rows[i][0],out int id) || id!=i+1) yield return prefix+"Check the index in column A.";
                if(!seen.Contains(i)) yield return prefix+"Unreachable from any E marker.";
                if(!exits.Contains(i)) yield return prefix+"No route to an F marker.";
                if(graph[i].Any(j=>j<0 || j>=rows.Count)) yield return prefix+"Broken destination or missing end.";
                if(graph[i].Contains(i)) yield return prefix+"Links back to itself.";
                if(string.IsNullOrWhiteSpace(Line(i))) yield return prefix+"Empty translation for "+languages[language]+".";
                if(Enumerable.Range(0,4).Any(n=>Option(i,n).Length==0 && !string.IsNullOrWhiteSpace(rows[i][18+n*4])))
                    yield return prefix+"An option link has no translated button text.";
                if(EndRow(i) && graph[i].Count==0 && (!string.IsNullOrWhiteSpace(rows[i][16]) || Option(i,0).Length>0))
                    yield return prefix+"F ends this conversation. Outgoing links are ignored.";
            }
        }
        void DrawConversations()
        {
            Heading("Conversation map");
            Field(SceneField,"cutsceneDocument_ToUseInCutscene","Shared CSV");
            if(!cachedSheet || languages==null || sheetError!=null){Note(sheetError??"Assign a dialogue document to see its branches.");return;}
            language=EditorGUILayout.Popup("Preview language",language,languages);
            generation=EditorGUILayout.Foldout(generation,"Generate segments from starting rows",true);
            if(generation)
            {
                using(new VerticalScope(card))
                {
                    performer=(Interactable_NPC)EditorGUILayout.ObjectField("Performing NPC",performer,typeof(Interactable_NPC),true);
                    generatorSpeaker=(NPCs)EditorGUILayout.EnumPopup("Speaker",generatorSpeaker);
                    if(performer && performer.characterName!=NPCs.None && Button("Use "+performer.characterName)) generatorSpeaker=performer.characterName;
                    skipUsed=Toggle(skipUsed,"Skip rows already in this cutscene");
                    var add=new List<int>();
                    foreach(int i in startRows)
                    {
                        if(skipUsed && SceneData.cutsceneSegmentList.Any(s=>Active(s,Track.Dialogue) && s.cutsceneDialogue.dialogueSegmentNo==i)) continue;
                        bool enabled=Toggle(!omitted.Contains(i),new GUIContent($"{i:00}    {Line(i)}",Line(i)));
                        if(!enabled) omitted.Add(i);
                        else { omitted.Remove(i);add.Add(i); }
                    }
                    Note("Each checked E marker appends one editable segment. Branches stay in the document. Existing segments are preserved.");
                    using(new EditorGUI.DisabledScope(generatorSpeaker==NPCs.None || add.Count==0))
                        if(Button($"Append {add.Count} dialogue segments",Height(27)))
                            Change("Generate dialogue",()=>{
                                foreach(int row in add)
                                    SceneData.cutsceneSegmentList.Add(new CutSceneSegment{studioId=Guid.NewGuid().ToString("N"),cutsceneDialogue=new CutsceneDialogue{
                                        speakerName=generatorSpeaker,actor=performer,dialogueSegmentNo=row}});
                            });
                }
            }
            using(new HorizontalScope())
            {
                filterLines=EditorGUILayout.TextField(filterLines,EditorStyles.toolbarSearchField);
                if(Button("Reset route",Width(97))) {choices.Clear();selectedLine=-1;}
            }
            Note("Each card shows one zero-based row. Select an outgoing link to follow it in rehearsal. Cutscenes use primary option links only. See Review for broken routes.");
            var graph=Enumerable.Range(0,rows.Count).Select(i=>Links(i).ToList()).ToArray();
            var incoming=Enumerable.Range(0,rows.Count).Select(i=>new List<int>()).ToArray();
            for(int i=0;i<graph.Length;i++) foreach(var edge in graph[i])
                if(edge.row>=0 && edge.row<rows.Count) incoming[edge.row].Add(i);
            var rects=new Dictionary<int,Rect>();
            for(int i=0;i<rows.Count;i++)
            {
                if(!string.IsNullOrEmpty(filterLines) && Line(i).IndexOf(filterLines,StringComparison.OrdinalIgnoreCase)<0 &&
                    i.ToString()!=filterLines) continue;
                using(new HorizontalScope())
                {
                    Space(58);
                    using(var block=new EditorGUILayout.VerticalScope(card))
                    {
                        using(new HorizontalScope())
                        {
                            Label($"{i:00}   {(startRows.Contains(i)?"START   ":"")}{(EndRow(i)?"END":"")}",strong,Width(125));
                            Label(incoming[i].Count==0?"":"From  "+string.Join(", ",incoming[i]),muted);
                            FlexibleSpace();
                            int index=SceneData.cutsceneSegmentList.FindIndex(s=>Active(s,Track.Dialogue) && s.cutsceneDialogue.dialogueSegmentNo==i);
                            if(index>=0 && Button("Edit "+index,Width(64))) EditBeat(index,Track.Dialogue);
                        }
                        Label(Line(i),EditorStyles.wordWrappedLabel);
                        choices.TryGetValue(i,out int selected);
                        for(int j=0;j<graph[i].Count;j++)
                        {
                            var link=graph[i][j];
                            bool valid=link.row>=0 && link.row<rows.Count;
                            using(new EditorGUI.DisabledScope(!valid))
                                if(Button(new GUIContent($"{(selected==j?"●":"○")}    {link.text}   →   {(valid?link.row.ToString():"BROKEN")}",Line(link.row))))
                                { choices[i]=j; selectedLine=link.row; }
                        }
                        if(Event.current.type==EventType.Repaint) rects[i]=block.rect;
                    }
                }
            }
            if(Event.current.type!=EventType.Repaint) return;
            foreach(var pair in rects)
            {
                int i=pair.Key;
                Rect r=pair.Value;
                EditorGUI.DrawRect(new Rect(r.x,r.y,3,r.height),Hue(i==selectedLine?Track.Overview:Track.Dialogue));
                choices.TryGetValue(i,out int chosen);
                for(int j=0;j<graph[i].Count;j++)
                {
                    if(!rects.TryGetValue(graph[i][j].row,out var dest)) continue;
                    float x=r.x-12-((i+j)%5)*9;
                    var color=Alpha(Hue(Track.Dialogue),j==chosen?.9f:.28f);
                    using(new Handles.DrawingScope(color)) Handles.DrawAAPolyLine(2,
                        new Vector3(r.x,r.yMax-12-j*5),new Vector3(x,r.yMax-12-j*5),new Vector3(x,dest.y+12),new Vector3(dest.x,dest.y+12));
                    EditorGUI.DrawRect(new Rect(dest.x-5,dest.y+9,5,6),color);
                }
            }
        }
    }
}
