using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Steps.EditorTools
{
    [FilePath("ProjectSettings/StepsStudio.asset",FilePathAttribute.Location.ProjectFolder)]
    sealed class StudioNotebook : ScriptableSingleton<StudioNotebook>
    {
        [Serializable] public class Entry
        {
            public string key,title,notes;
            public int scene,segment;
        }
        [Serializable] public class Preset
        {
            public string title;
            public Vector3 offset, rotation;
            public float speed;
            public bool easeIn=true,easeOut=true;
            public Preset(string name,Vector3 delta,Vector3 angles,float rate)
            { title=name;offset=delta;rotation=angles;speed=rate; }
        }
        public List<Entry> notes=new();
        public List<Preset> shots=new()
        {
            new Preset("Slow push",Vector3.forward*3,Vector3.zero,1.2f),
            new Preset("Reveal • pull back",new Vector3(0,2,-5),new Vector3(12,0,0),2),
            new Preset("Track right",Vector3.right*5,Vector3.zero,2.5f),
            new Preset("Crane up",Vector3.up*4,new Vector3(22,0,0),1.6f),
            new Preset("Pan left",Vector3.zero,new Vector3(0,-55,0),23)
        };
        public void Persist()=>Save(true);
    }
}
