using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        bool checkedPlayer;
        double nextAuto;
        string[] versions;
        string HistoryPath=>Path.Combine("Library","StepsStudio",Key);
        void ResetProjectView()
        {
            ResetFilters();
            actionOptions=null;
            actionTarget=null;
            selectedPath=null;
            selectedPart=-1;
            ResetRange();
            readings.Clear();
            startHeading=MovementDirection.None;
            ClearBoard();
            nextAuto=0;
            versions=null;
            managerKey=null;
            plannedRevision=-1;
            checkedPlayer=false;
            playerAsset=null;
            playerStart=Vector3.zero;
            cursor=0;
            overrideStart=false;
            choices.Clear();
            omitted.Clear();
            beats.Clear();
        }
        [Serializable] sealed class Record
        {
            public List<CutScenes> scenes;
            public List<StudioNotebook.Entry> notes;
        }
        [Serializable] sealed class Reference
        {
            public int id;
            public string global,name,shot;
        }
        [Serializable] sealed class Version
        {
            public string key,body;
            public List<Reference> references=new();
        }
        static readonly Regex Instance=new Regex(@"\{""instanceID"":(-?\d+)\}");
        void PrimeHistory()
        {
            if(!string.IsNullOrEmpty(manager.gameObject.scene.path) && managerKey==null)
                managerKey=GlobalObjectId.GetGlobalObjectIdSlow(manager).ToString();
        }
        void BeforeChange()
        {
            ClearBoard();
            if(EditorApplication.timeSinceStartup<nextAuto || !manager) return;
            nextAuto=EditorApplication.timeSinceStartup+45;
            SaveVersion("auto");
        }
        void SaveVersion(string label)
        {
            if(string.IsNullOrEmpty(manager.gameObject.scene.path)) return;
            try
            {
                var entry=new Version {key=Key,body=JsonUtility.ToJson(new Record{
                    scenes=manager.cutScenesList,notes=Book.notes.Where(n=>n.key==Key).ToList()})};
                // JsonUtility uses session-local IDs, including persistent UnityEvent
                // arguments. Record their stable equivalents alongside the payload.
                var seen=new HashSet<int>();
                void Remember(string json)
                {
                    foreach(Match match in Instance.Matches(json))
                    {
                        int id=int.Parse(match.Groups[1].Value);
                        if(id==0 || !seen.Add(id)) continue;
                        var obj=EditorUtility.InstanceIDToObject(id);
                        if(!obj) throw new InvalidDataException("Missing reference "+id);
                        var reference=new Reference{id=id,name=obj.name,global=GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString()};
                        entry.references.Add(reference);
                        if(obj is StudioShot shot)
                        {
                            reference.shot=JsonUtility.ToJson(shot);
                            Remember(reference.shot);
                        }
                    }
                }
                Remember(entry.body);
                Directory.CreateDirectory(HistoryPath);
                string file=Path.Combine(HistoryPath,DateTime.Now.ToString("yyyy-MM-dd  HH-mm-ss-fff")+"  "+label+".json");
                File.WriteAllText(file,JsonUtility.ToJson(entry));
                foreach(string old in Directory.GetFiles(HistoryPath,"*  auto.json").OrderByDescending(x=>x).Skip(30)) File.Delete(old);
                versions=null;
            }
            catch(Exception ex) {Debug.LogWarning("Studio backup failed. "+ex.Message);}
        }
        void RestoreVersion(string file)
        {
            if(!EditorUtility.DisplayDialog("Restore cutscene list","Replace all cutscenes and notes on this manager with this version? Other scene settings are preserved.","Restore","Cancel")) return;
            RestoreFile(file);
            GUIUtility.ExitGUI();
        }
        void RestoreFile(string file)
        {
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try
            {
                var version=JsonUtility.FromJson<Version>(File.ReadAllText(file));
                if(version.key!=Key) throw new InvalidDataException("This belongs to a different manager.");
                var ids=new Dictionary<int,int>{{0,0}};
                var shots=new Dictionary<StudioShot,string>();
                foreach(var r in version.references)
                {
                    if(!GlobalObjectId.TryParse(r.global,out var global)) throw new InvalidDataException(r.name);
                    var obj=GlobalObjectId.GlobalObjectIdentifierToObjectSlow(global);
                    if(!string.IsNullOrEmpty(r.shot))
                    {
                        var shot=obj as StudioShot;
                        if(!shot || shot.gameObject!=manager.gameObject) shot=Undo.AddComponent<StudioShot>(manager.gameObject);
                        shots.Add(shot,r.shot);
                        obj=shot;
                    }
                    if(!obj) throw new InvalidDataException("Reopen the scene or restore the missing reference first. "+r.name);
                    ids.Add(r.id,obj.GetInstanceID());
                }
                string BindIds(string str)=>Instance.Replace(str,m=>"{\"instanceID\":"+ids[int.Parse(m.Groups[1].Value)]+"}");
                var state=JsonUtility.FromJson<Record>(BindIds(version.body));
                if(state.scenes==null || state.notes==null) throw new InvalidDataException("Invalid version.");
                SaveVersion("before restore");
                Undo.RegisterCompleteObjectUndo(manager,"Restore cutscenes");
                Undo.RegisterCompleteObjectUndo(Book,"Restore notes");
                foreach(var pair in shots)
                {
                    Undo.RegisterCompleteObjectUndo(pair.Key,"Restore effects");
                    JsonUtility.FromJsonOverwrite(BindIds(pair.Value),pair.Key);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(pair.Key);
                }
                manager.cutScenesList=state.scenes;
                Book.notes.RemoveAll(n=>n.key==Key);
                Book.notes.AddRange(state.notes);
                Book.Persist();
                PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
                EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                data.Update();
                ClearBoard();
                Navigate(Page.Setup);
            }
            catch(Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogError("Version was not restored. "+ex.Message);
                ShowNotification(new GUIContent("Restore stopped. See Console."));
            }
        }
        string checkpointName="";
        void DrawHistory()
        {
            Heading("Version history");
            Note("Local to this computer in Library/StepsStudio. The first Studio edit in each 45-second window saves the previous cutscene list, shot effects and notes for this manager. Keeps 30 automatic versions plus manual checkpoints. Referenced assets, triggers and actors stay in the scene.");
            if(string.IsNullOrEmpty(manager.gameObject.scene.path)){Warn("Save the scene before creating versions.");return;}
            using(new HorizontalScope())
            {
                checkpointName=EditorGUILayout.TextField("Checkpoint name",checkpointName);
                if(Button("Save checkpoint",Width(140)))
                {
                    string label=Regex.Replace(checkpointName.Trim(),@"[^\p{L}0-9 _-]","").Trim();
                    SaveVersion(label.Length==0?"checkpoint":"checkpoint "+label.Substring(0,Math.Min(48,label.Length)));
                    checkpointName="";
                }
            }
            versions??=Directory.Exists(HistoryPath)?Directory.GetFiles(HistoryPath,"*.json").OrderByDescending(x=>x).ToArray():Array.Empty<string>();
            foreach(var file in versions)
            {
                using(new HorizontalScope(card))
                {
                    Label(Path.GetFileNameWithoutExtension(file),strong);
                    if(Button("Restore…",Width(80))) RestoreVersion(file);
                }
            }
        }

        sealed class Listing
        {
            public string path;
            public int index,trigger,count;
        }
        string search="";
        Task<List<Listing>> scan;
        List<Listing> catalog;
        string scanError;
        static readonly Regex OverridePath=new Regex(@"cutScenesList\.Array\.data\[(\d+)\]\.(TriggerPoint_ToStartCutscene|cutsceneSegmentList\.Array\.size)$");
        static List<Listing> ParseScene(string path,string absolute)
        {
            var found=new Dictionary<int,Listing>();
            Listing Item(int n)
            {
                if(!found.TryGetValue(n,out var item)) found.Add(n,item=new Listing{path=path,index=n});
                return item;
            }
            int direct=-1;
            bool inList=false;
            using var file=File.OpenText(absolute);
            string line;
            while((line=file.ReadLine())!=null)
            {
                if(line.Contains("propertyPath: cutScenesList.Array.data["))
                {
                    var m=OverridePath.Match(line);
                    if(!m.Success) continue;
                    var value=file.ReadLine();
                    if(value==null || !int.TryParse(value.Substring(value.IndexOf(':')+1),out int number)) continue;
                    var item=Item(int.Parse(m.Groups[1].Value));
                    if(m.Groups[2].Value.StartsWith("Trigger")) item.trigger=number;
                    else item.count=number;
                }
                if(line=="  cutScenesList:") inList=true;
                else if(inList && line.StartsWith("  - TriggerPoint_ToStartCutscene:"))
                {
                    var item=Item(++direct);
                    int.TryParse(line.Substring(line.IndexOf(':')+1),out item.trigger);
                }
                else if(inList && direct>=0 && line.StartsWith("    - waitTimeAfter:")) Item(direct).count++;
                else if(inList && !line.StartsWith("    ")) inList=false;
            }
            return found.Values.OrderBy(x=>x.index).ToList();
        }
        void StartScan()
        {
            if(scan!=null) return;
            var paths=AssetDatabase.FindAssets("t:Scene",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>p.EndsWith(".unity")).OrderBy(p=>p).Select(p=>(p,full:Path.GetFullPath(p))).ToArray();
            scanError=null;
            scan=Task.Run(()=>{
                var result=new List<Listing>();
                foreach(var path in paths) result.AddRange(ParseScene(path.p,path.full));
                return result;
            });
            EditorApplication.update-=ScanNext;
            EditorApplication.update+=ScanNext;
        }
        void ScanNext()
        {
            if(scan==null || !scan.IsCompleted) return;
            EditorApplication.update-=ScanNext;
            if(scan.IsFaulted) scanError=scan.Exception.GetBaseException().Message;
            else catalog=scan.Result;
            scan=null;
            Repaint();
        }
        void DrawLibrary()
        {
            if(scan==null && catalog==null && scanError==null) StartScan();
            using(new HorizontalScope(card))
            {
                if(Button("Back",Width(65))) {Navigate(Page.Setup);GUIUtility.ExitGUI();}
                Heading("Game library");
                search=EditorGUILayout.TextField(search,EditorStyles.toolbarSearchField);
                using(new EditorGUI.DisabledScope(scan!=null))
                    if(Button(scan!=null?"Scanning…":"Rescan",Width(85))) StartScan();
            }
            if(scanError!=null) Warn(scanError);
            Note("Search saved text scenes by level or trigger. The current manager includes unsaved edits. Opening a different level will prompt for unsaved work.");
            var all=catalog?.ToList()??new List<Listing>();
            if(manager)
            {
                all.RemoveAll(x=>x.path==manager.gameObject.scene.path);
                all.InsertRange(0,manager.cutScenesList.Select((s,i)=>new Listing{path=manager.gameObject.scene.path,
                    trigger=(int)s.TriggerPoint_ToStartCutscene,index=i,count=s.cutsceneSegmentList.Count}));
            }
            details=EditorGUILayout.BeginScrollView(details);
            foreach(var item in all)
            {
                string name=ObjectNames.NicifyVariableName(((CutscenesTriggerPoints)item.trigger).ToString());
                if((name+" "+item.path).IndexOf(search,StringComparison.OrdinalIgnoreCase)<0) continue;
                using(new HorizontalScope(card))
                {
                    using(new VerticalScope())
                    {
                        Label($"{Path.GetFileNameWithoutExtension(item.path)}    /    {item.index:00}    {name}",strong);
                        Label(item.path,muted);
                    }
                    Label(item.count+" segments",muted,Width(90));
                    if(Button("Open",Width(70)))
                    {
                        if(!manager || manager.gameObject.scene.path!=item.path)
                        {
                            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) GUIUtility.ExitGUI();
                            var level=EditorSceneManager.OpenScene(item.path);
                            Bind(level.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<CutSceneManager>(true)).FirstOrDefault());
                        }
                        sceneIndex=item.index;
                        segmentIndex=0;
                        Navigate(Page.Setup);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
