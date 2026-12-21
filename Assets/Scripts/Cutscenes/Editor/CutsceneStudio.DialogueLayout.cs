using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityEngine.GUILayout;

namespace Steps.EditorTools
{
    public sealed partial class CutsceneStudio
    {
        // Render just the two UI branches. No PlayerManager, gameplay listeners or animators.
        sealed class LineLayout : IDisposable
        {
            Scene scene;
            Camera camera;
            RectTransform root,box;
            TextMeshProUGUI words,name;
            RenderTexture output;
            string lastLine,lastName;
            float aspect,letterbox;
            Rect nameBounds,textBounds;
            public string warning;
            public bool Ready=>camera && words && name;

            public LineLayout(GameObject player)
            {
                var dm=player?player.GetComponentInChildren<DialogueManager>(true):null;
                if(!dm || !dm.dialogueCanvas || !dm.nameBoxImage)return;
                var background=dm.dialogueCanvas.transform.Find("TextBackground");
                var plate=dm.nameBoxImage.transform;
                if(!background || !plate || !background.GetComponentInChildren<TextMeshProUGUI>(true))return;
                foreach(var t in new[]{background,plate})
                    if(t.GetComponentsInChildren<MonoBehaviour>(true).Any(component=>component &&
                        !(component is Graphic || component is LayoutGroup || component is LayoutElement ||
                        component is ContentSizeFitter || component is TMP_SubMeshUI)))return;
                scene=EditorSceneManager.NewPreviewScene();
                try
                {
                    var host=new GameObject("Studio dialogue",typeof(RectTransform)){hideFlags=HideFlags.HideAndDontSave};
                    SceneManager.MoveGameObjectToScene(host,scene);
                    root=(RectTransform)host.transform;
                    var canvas=host.AddComponent<Canvas>();
                    canvas.renderMode=RenderMode.WorldSpace;
                    var cam=new GameObject("UI camera"){hideFlags=HideFlags.HideAndDontSave};
                    SceneManager.MoveGameObjectToScene(cam,scene);
                    camera=cam.AddComponent<Camera>();
                    camera.scene=scene;
                    camera.enabled=false;
                    camera.orthographic=true;
                    camera.transform.position=Vector3.back*10;
                    camera.clearFlags=CameraClearFlags.SolidColor;
                    camera.backgroundColor=Color.clear;
                    canvas.worldCamera=camera;
                    box=(RectTransform)new GameObject("Dialogue",typeof(RectTransform)){hideFlags=HideFlags.HideAndDontSave}.transform;
                    box.SetParent(root,false);
                    var source=(RectTransform)dm.dialogueCanvas.transform;
                    box.anchorMin=source.anchorMin;
                    box.anchorMax=source.anchorMax;
                    box.pivot=source.pivot;
                    box.sizeDelta=source.sizeDelta;
                    box.anchoredPosition=source.anchoredPosition+Vector2.up*100;
                    TextMeshProUGUI Copy(Transform part)
                    {
                        var copy=UnityEngine.Object.Instantiate(part,box,false);
                        copy.gameObject.SetActive(true);
                        var text=copy.GetComponentInChildren<TextMeshProUGUI>(true);
                        text.maxVisibleCharacters=int.MaxValue;
                        return text;
                    }
                    words=Copy(background);
                    name=Copy(plate);
                }
                catch {Dispose();throw;}
            }

            Rect BoundsOf(RectTransform target)
            {
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(root,target);
                Vector2 size=root.rect.size;
                return new Rect(.5f+bounds.min.x/size.x,.5f-bounds.max.y/size.y,bounds.size.x/size.x,bounds.size.y/size.y);
            }
            public void Draw(Rect rect,string speaker,string value,float ratio,float bars,bool guides,bool show)
            {
                if(!Ready || Event.current.type!=EventType.Repaint)return;
                if(lastLine!=value || lastName!=speaker || aspect!=ratio || letterbox!=bars || !output)
                {
                    lastLine=value;lastName=speaker;letterbox=bars;
                    if(!output || ratio!=aspect)
                    {
                        if(output){camera.targetTexture=null;output.Release();DestroyImmediate(output);}
                        aspect=ratio;
                        // Player v3 CanvasScaler matches width and height equally at 1920 x 1080.
                        float h=Mathf.Sqrt(1920f*1080f/ratio);
                        root.sizeDelta=new Vector2(ratio*h,h);
                        output=new RenderTexture(Mathf.RoundToInt(ratio*h),Mathf.RoundToInt(h),24,RenderTextureFormat.ARGB32)
                            {hideFlags=HideFlags.HideAndDontSave};
                        camera.targetTexture=output;
                        camera.orthographicSize=h/2;
                        camera.aspect=ratio;
                    }
                    name.text=speaker;
                    words.text=value;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(box);
                    name.ForceMeshUpdate();
                    words.ForceMeshUpdate();
                    Canvas.ForceUpdateCanvases();
                    textBounds=BoundsOf(words.rectTransform);
                    nameBounds=BoundsOf((RectTransform)name.transform.parent);
                    warning="";
                    if(words.isTextOverflowing || words.preferredHeight>words.rectTransform.rect.height+1) warning+="Text overflows. ";
                    int count=words.textInfo.lineCount;
                    if(count>1 && words.textInfo.lineInfo[count-1].visibleCharacterCount<6) warning+="Short final line. ";
                    if(nameBounds.yMax>1-bars || nameBounds.yMin<bars) warning+="Nameplate crosses letterbox. ";
                    if(nameBounds.xMin<0 || nameBounds.xMax>1)warning+="Nameplate outside frame. ";
                    if(textBounds.yMax>1-bars || textBounds.yMin<bars)warning+="Text crosses letterbox. ";
                    var active=RenderTexture.active;
                    try {camera.Render();}
                    finally {RenderTexture.active=active;}
                }
                if(show)GUI.DrawTexture(rect,output,ScaleMode.StretchToFill,true);
                if(guides)
                {
                    Outline(rect,textBounds,Color.cyan);
                    Outline(rect,nameBounds,Color.yellow);
                }
            }
            static void Outline(Rect parent,Rect area,Color color)
            {
                var r=new Rect(parent.x+parent.width*area.x,parent.y+parent.height*area.y,parent.width*area.width,parent.height*area.height);
                EditorGUI.DrawRect(new Rect(r.x,r.y,r.width,1),color);
                EditorGUI.DrawRect(new Rect(r.x,r.yMax,r.width,1),color);
                EditorGUI.DrawRect(new Rect(r.x,r.y,1,r.height),color);
                EditorGUI.DrawRect(new Rect(r.xMax,r.y,1,r.height),color);
            }
            public void Dispose()
            {
                if(camera)camera.targetTexture=null;
                if(output){output.Release();DestroyImmediate(output);}
                if(scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        readonly LineLayout[] layouts=new LineLayout[3];
        [SerializeField] bool dialogueGuides, letterboxGuides, bilingual;
        void DisposeLayouts()
        {
            for(int i=0;i<layouts.Length;i++){layouts[i]?.Dispose();layouts[i]=null;}
        }
        bool DialogueOverlay(Rect rect,Beat beat,int row,int lang,int index,bool show)
        {
            if(!playerAsset)return false;
            var layout=layouts[index]??=new LineLayout(playerAsset);
            if(!layout.Ready)return false;
            var d=beat.segment.cutsceneDialogue;
            var speaker=d.actor && d.actor.characterName!=NPCs.None?d.actor.characterName:d.speakerName;
            string line=row<0||row>=rows.Count?"":rows[row][TextColumns[lang]].Trim().Trim('"').Replace("\"\"","\"");
            layout.Draw(rect,speaker==NPCs.None?"Stepellier":speaker.ToString(),line,Aspect,manager.letterboxHeight,dialogueGuides,show);
            return true;
        }
        void TranslationFrames(Beat beat)
        {
            if(!bilingual || !screen || phase!=Phase.Sequence)return;
            float t=cursor-beat.start;
            int index=beat.lines.FindIndex(x=>x.until>t);
            if(index<0 || t<beat.speechStart) {Label("Seek to a spoken line to compare both layouts.",muted);return;}
            using(new HorizontalScope())
            for(int i=0;i<2;i++)
            using(new VerticalScope(ExpandWidth(true)))
            {
                Label(languages[i],strong);
                var rect=GUILayoutUtility.GetAspectRect(Aspect);
                if(Event.current.type==EventType.Repaint && frame)
                {
                    GUI.DrawTexture(rect,frame,ScaleMode.StretchToFill,false);
                    bool ok=DialogueOverlay(rect,beat,beat.lines[index].row,i,i+1,true);
                    float h=rect.height*manager.letterboxHeight;
                    EditorGUI.DrawRect(new Rect(rect.x,rect.y,rect.width,h),Color.black);
                    EditorGUI.DrawRect(new Rect(rect.x,rect.yMax-h,rect.width,h),Color.black);
                    if(!ok)GUI.Label(rect,"Player dialogue layout unavailable",strong);
                }
                var message=EditorGUILayout.GetControlRect(false,36);
                GUI.Label(message,layouts[i+1]?.warning??"",EditorStyles.wordWrappedMiniLabel);
            }
        }
    }
}
