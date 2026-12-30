using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Everything the campaign places or plays at run time. References only, so a player build keeps the assets.
    public sealed class CampaignKit : ScriptableObject
    {
        [Serializable] public struct Prop { public string name; public GameObject prefab; }
        [Serializable] public struct Sound { public string name; public AudioClip[] clips; }

        public Prop[] props=Array.Empty<Prop>();
        public Sound[] sounds=Array.Empty<Sound>();
        [Tooltip("Particle materials: light that adds up, and smoke that covers.")]
        public Material glow,smoke,rain,paper,metal,ink,beam,bright;

        static CampaignKit active;
        static readonly Dictionary<string,GameObject> byName=new();
        static readonly Dictionary<string,AudioClip[]> byCue=new();
        static readonly HashSet<string> missing=new();

        // The disk reads while the forest grows.
        static ResourceRequest asked;
        internal static void Ask() { if(!active) asked??=Resources.LoadAsync<CampaignKit>("CampaignKit"); }
        internal static bool Ready => active || asked is not {isDone: false};

        public static CampaignKit Active
        {
            get
            {
                if(active) return active;
                active=Resources.Load<CampaignKit>("CampaignKit");
                byName.Clear();
                byCue.Clear();
                if(!active)
                {
                    Debug.LogError("CampaignKit is missing in Resources.");
                    active=CreateInstance<CampaignKit>();
                }
                foreach(var p in active.props) if(p.prefab) byName[p.name]=p.prefab;
                foreach(var s in active.sounds) if(s.clips is {Length:>0}) byCue[s.name]=s.clips;
                return active;
            }
        }

        public static GameObject Find(string name)
        {
            _=Active;
            if(byName.TryGetValue(name,out var prefab) && prefab) return prefab;
            if(missing.Add(name)) Debug.LogWarning("CampaignKit has no "+name);
            return null;
        }

        public static bool Has(string name)
        {
            _=Active;
            return byName.TryGetValue(name,out var prefab) && prefab;
        }

        public static AudioClip Clip(string name)
        {
            _=Active;
            if(byCue.TryGetValue(name,out var clips)) return clips[UnityEngine.Random.Range(0,clips.Length)];
            if(missing.Add("sound "+name)) Debug.LogWarning("CampaignKit has no sound "+name);
            return null;
        }

        public static AudioClip[] Clips(string name)
        {
            _=Active;
            return byCue.TryGetValue(name,out var clips) ? clips : Array.Empty<AudioClip>();
        }

        // Render parts only. A prop never brings a network identity or a script into the campaign.
        public static Transform Place(string name,Transform parent,Vector3 position,Quaternion rotation,float scale=1)
        {
            var prefab=Find(name);
            var go=prefab ? Instantiate(prefab,position,rotation,parent) : new GameObject(name+" (missing)");
            if(!prefab)
            {
                go.transform.SetParent(parent,false);
                go.transform.SetPositionAndRotation(position,rotation);
            }
            go.name=name;
            go.transform.localScale*=scale;
            return go.transform;
        }

        // Soft round spot, shared by lamps, smoke, sparks and the will-o'-the-wisp.
        static Texture2D spot;
        public static Texture2D Spot
        {
            get
            {
                if(spot) return spot;
                const int n=64;
                spot=new Texture2D(n,n,TextureFormat.RGBA32,true) {name="Soft spot",wrapMode=TextureWrapMode.Clamp};
                var px=new Color32[n*n];
                for(int y=0;y<n;y++)
                    for(int x=0;x<n;x++)
                    {
                        float dx=(x+.5f)/n*2-1,dy=(y+.5f)/n*2-1;
                        float a=Mathf.Clamp01(1-Mathf.Sqrt(dx*dx+dy*dy));
                        a=a*a*(3-2*a);
                        px[y*n+x]=new Color32(255,255,255,(byte)(a*255));
                    }
                spot.SetPixels32(px);
                spot.Apply(true,true);
                return spot;
            }
        }

        static readonly Dictionary<(Material,Color),Material> tinted=new();
        public static Material Tint(Material source,Color color)
        {
            if(!source) return null;
            if(tinted.TryGetValue((source,color),out var m) && m) return m;
            m=new Material(source) {name=source.name+" tint"};
            if(m.HasProperty("_BaseMap") && !m.GetTexture("_BaseMap")) m.SetTexture("_BaseMap",Spot);
            m.SetColor("_BaseColor",color);
            tinted[(source,color)]=m;
            return m;
        }
    }
}
