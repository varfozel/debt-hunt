using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DebtHunt.World;

namespace DebtHunt.Art
{
    static partial class Production
    {
        const string Props="Assets/Art/ProceduralProps/";
        const string Sites="Assets/Art/WorldLocations/";
        const string Mid="Production LOD1", Far="Production LOD2";
        static MeshRenderer Tier(Entry e,int index) =>
            Need<GameObject>(e.Prefab).transform.Find("Tier"+index).GetComponent<MeshRenderer>();

        static MeshRenderer Apply(GameObject target,Entry e,int tier=0,string sizeFile=null)
        {
            var src=Tier(e,tier);
            if (sizeFile==null) return Bind(target,src.GetComponent<MeshFilter>().sharedMesh,src.sharedMaterials);
            // Narrow members omit pegs. Resolve the used slots from this exact FBX.
            var model=Need<GameObject>(sizeFile).GetComponentInChildren<MeshFilter>();
            var slots=model.GetComponent<MeshRenderer>().sharedMaterials
                .Select(m=>Need<Material>(Root+"Materials/"+m.name.Split('.')[0]+".mat")).ToArray();
            return Bind(target,model.sharedMesh,slots);
        }

        // The Sculta path can rebake a collision mesh. Keep the approved render binding separate.
        internal static bool HasProp(string name) => Available().Any(e=>e.Target==Props+name+".prefab");

        internal static MeshRenderer Glove()
        {
            var e=Available().FirstOrDefault(a=>a.id=="DH_RANGER_GLOVE");
            return e==null ? null : Tier(e,0);
        }

        internal static void GroundCover(WorldStreamingController stream)
        {
            var all=Available().Where(e=>e.Meadow).ToDictionary(e=>e.key);
            if (all.TryGetValue("DH_DRY_GRASS_V01",out var grass)) stream.cover[2]=MeshAt(grass.Model(0));
            var extras=new[]{"DH_BOG_REEDS_V01","DH_BOG_REEDS_V03","DH_SEDGE_V01","DH_SEDGE_V02",
                "DH_MOSS_PAD_V01","DH_MOSS_PAD_V02","DH_MOSS_PAD_V03","DH_BILBERRY_V01","DH_CONE_LITTER_V01"};
            if (extras.All(all.ContainsKey))
                stream.cover=stream.cover.Concat(extras.Select(k=>MeshAt(all[k].Model(0)))).ToArray();
        }

        internal static bool RestoreProp(GameObject go)
        {
            if (!Directory.Exists(Root+"Variants")) return false;
            var e=Available().FirstOrDefault(x=>x.Target==Props+go.name+".prefab");
            if (e==null) return false;
            Apply(go,e);
            return true;
        }

        static List<Entry> library;
        static List<Entry> Available() => library ??= Scan().Where(e=>e.reason==null && File.Exists(e.Prefab)).ToList();

        static void Actor(GameObject root,Entry e)
        {
            var visual=root.transform.Find(e.id=="DH_BERRY_BUSH" ? "Visual/FoliageVisual" : "Visual");
            if (!visual) throw new InvalidDataException("Unknown Visual "+e.key);
            // Retain the old model instances and all component references. Inactive render-only
            // branches are also excluded by the local and remote held-item copy routines.
            foreach (var old in visual.GetComponentsInChildren<MeshRenderer>())
            {
                if (old.transform==visual || old.name==Mid || old.name==Far) continue;
                if (e.id=="DH_WEREWOLF" && old.name.StartsWith("Eye_"))
                {
                    // The new atlas already contains both eyes. Keep anchors and separate glow intact.
                    old.enabled=false;
                    continue;
                }
                if (old.GetComponentsInChildren<Collider>(true).Length!=0 ||
                    old.GetComponentsInChildren<MonoBehaviour>(true).Length!=0 ||
                    old.GetComponentsInChildren<Light>(true).Length!=0)
                    throw new InvalidDataException("Non-visual dependency "+root.name+"/"+old.name);
                old.gameObject.SetActive(false);
                if (PrefabUtility.IsPartOfPrefabInstance(old.gameObject))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(old.gameObject);
            }
            var near=Apply(visual.gameObject,e);
            if (e.id=="DH_BERRY_BUSH")
            {
                var unit=MeshAt(e.Folder+e.key+"_BerryUnit.fbx");
                foreach (Transform berry in root.transform.Find("Visual/BerriesVisual"))
                    if (berry.name.StartsWith("Berry_")) Bind(berry.gameObject,unit,near.sharedMaterials);
            }
            // Pickups must expose exactly one tier to inventory, first-person and remote copies.
            if (e.id=="DH_WEREWOLF" || e.id=="DH_BERRY_BUSH")
            {
                if (!visual.TryGetComponent<LODGroup>(out var lod)) lod=visual.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.35f,new Renderer[]{near}),
                    new LOD(.12f,new Renderer[]{Apply(Child(visual,Mid),e,1)}),
                    new LOD(.004f,new Renderer[]{Apply(Child(visual,Far),e,2)})});
                lod.RecalculateBounds();
            }
        }

        internal static void Dress(GameObject root)
        {
            var all=Available();
            if (all.Count==0) return;
            var poi=root.GetComponent<WorldPoi>();
            var group=root.GetComponent<LODGroup>();
            var original=group.GetLODs();
            // Read the original near list and preserve the existing shell/detail classification.
            // On subsequent updates the mid tier stores the same shell membership.
            var near=new List<Renderer>();
            var middle=new List<Renderer>();
            var far=new List<Renderer>();
            var shell=original.Last().renderers.Select(r=>r.name==Far ? r.transform.parent : r.transform).ToHashSet();
            var groups=all.Where(e=>e.Target!=null && e.Target.StartsWith(Props)).ToLookup(e=>e.Name);
            var counters=new Dictionary<string,int>();
            var nodes=all.Where(e=>e.Adapter && e.spec["target_nodes"]!=null).SelectMany(e=>
                e.spec["target_nodes"].Children<Newtonsoft.Json.Linq.JProperty>().Select(t=>(t.Name,e))).ToLookup(x=>x.Name,x=>x.e);
            var joinery=all.FirstOrDefault(e=>e.id=="DH_CABIN_JOINERY");
            foreach (var r in original[0].renderers)
            {
                if (r.name.StartsWith("DH_") && r.transform.parent.name=="Production dressing") continue;
                var t=r.transform;
                near.Add(r);
                var options=groups[r.name].ToArray();
                counters.TryGetValue(r.name,out int n);
                counters[r.name]=n+1;
                Entry e=options.Length==0 ? null : options[(n+poi.variant)%options.Length];
                string sized=null;
                if (poi.kind==WorldPoi.Kind.Base)
                {
                    if (nodes.Contains(r.name))
                    {
                        e=nodes[r.name].SingleOrDefault(x=>(XYZ(x.report["dimensions_m_xyz"])-t.localScale).magnitude<.002f);
                        if (e==null) throw new InvalidDataException("Adapter mismatch "+r.name);
                    }
                    if (r.name=="Timber" && joinery!=null)
                    {
                        var targets=joinery.spec["scale_targets"].ToArray();
                        int index=Array.FindIndex(targets,x=>(XYZ(x["xyz_m"])-t.localScale).magnitude<.001f);
                        if (index<0) throw new InvalidDataException("Unmapped timber "+t.localScale.ToString("F5"));
                        if (index>=0)
                        {
                            e=joinery;
                            sized=e.Destination(e.Files().Single(p=>p.Contains($"_Size{index:00}_")));
                        }
                    }
                }
                if (e!=null) Apply(r.gameObject,e,0,sized);
                if (!shell.Contains(t)) continue;
                if (e==null) { middle.Add(r); far.Add(r); continue; }
                middle.Add(Apply(Child(t,Mid),e,1));
                far.Add(Apply(Child(t,Far),e,2));
            }
            // Retain positions and object IDs when a delivery fills an earlier empty slot.
            var dressing=Child(root.transform,"Production dressing").transform;
            int serial=0;
            void Place(string id,float x,float y,float z,float yaw=0,string parent=null)
            {
                var label="DH_"+id+"_"+serial++;
                var choices=all.Where(a=>a.id=="DH_"+id && (string)a.spec["action"]=="NEW").ToArray();
                if (choices.Length==0) return;
                var e=choices[poi.variant%choices.Length];
                var obj=Child(dressing,label);
                var frame=parent==null ? root.transform : root.transform.Find(parent);
                obj.transform.position=frame.TransformPoint(x,y,z);
                obj.transform.rotation=frame.rotation*Quaternion.Euler(0,yaw,0);
                obj.transform.localScale=frame.localScale;
                if (id=="SNAG") obj.transform.position-=obj.transform.TransformVector(XYZ(e.report["attachments"]["Root"]["position_unity"]));
                near.Add(Apply(obj,e));
                var box=obj.GetComponent<MeshFilter>().sharedMesh.bounds;
                if (Mathf.Max(box.size.x,box.size.y,box.size.z)>1.5f || id=="DISH")
                {
                    middle.Add(Apply(Child(obj.transform,Mid),e,1));
                    far.Add(Apply(Child(obj.transform,Far),e,2));
                }
                // Small props stay visual-only. Large, solid yard pieces get one inset proxy.
                if (id is "WELL" or "TRAILER" or "OUTCROP" or "LOG_CARRIAGE" or "TARP_STACK" or "AIR_COMPRESSOR" or "CABLE_REEL")
                {
                    if (!obj.TryGetComponent<BoxCollider>(out var proxy)) proxy=obj.AddComponent<BoxCollider>();
                    proxy.center=box.center;
                    proxy.size=Vector3.Scale(box.size,new Vector3(.82f,.94f,.82f));
                }
                if (id=="SNAG")
                {
                    if (!obj.TryGetComponent<CapsuleCollider>(out var trunk)) trunk=obj.AddComponent<CapsuleCollider>();
                    trunk.radius=.22f;
                    trunk.height=2.4f;
                    trunk.center=XYZ(e.report["attachments"]["Root"]["position_unity"])+Vector3.up*1.2f;
                }
            }
            int s=poi.variant==0 ? 1 : -1;
            switch (poi.kind)
            {
                case WorldPoi.Kind.Base:
                    Place("MAP_BOARD",2.35f,1.7f,-2.656f,180,"Abandoned_Ranger_Cabin");
                    Place("BOOT_PAIR",1.16f,.021f,2.37f,12,"Abandoned_Ranger_Cabin");
                    break;
                case WorldPoi.Kind.Sawmill:
                    Place("LOG_CARRIAGE",2.67f*s,.32f,-2.04f,90,"Saw hall");
                    Place("SAW_WASTE",1.63f*s,.321f,-.77f,15,"Saw hall");
                    break;
                case WorldPoi.Kind.Radio:
                    Place("DISH",1.48f,19,-1.92f,0,"Lattice mast");
                    Place("CABLE_REEL",5.5f*s,0,-2);
                    Place("RADIO_RECEIVER",3.53f,1.32f,s-.47f,90,"Relay");
                    break;
                case WorldPoi.Kind.Settlement:
                    Place("WELL",.6f,0,6.4f);
                    Place("FIRE_BUCKET",1.94f,0,6.28f);
                    Place("HANDCART",-17.7f,0,-10,15);
                    Place("BIRCH_SAPLING",16,0,17);
                    for (int i=0;i<4;i++)
                    {
                        string house="House "+i;
                        int side=(i+poi.variant)%2==0 ? 1 : -1;
                        Place("WASHSTAND",-3.81f*side,.32f,-2.19f,-90*side,house);
                        Place("RATIONS",-2.96f*side,1.086f,-.7f,0,house);
                        Place(i%2==0 ? "WALL_SHELF":"COAT_RACK",4.33f*side,1.6f,-1.55f,90*side,house);
                    }
                    break;
                case WorldPoi.Kind.Storage:
                    Place("AIR_COMPRESSOR",3.35f,.32f,1.65f,90,"Garage 0");
                    Place("TARP_STACK",11,0,12);
                    Place("TRAILER",4,0,-11,-7);
                    break;
                case WorldPoi.Kind.Danger:
                    Place("SNAG",5,0,4);
                    Place("WINDTHROW",-6,0,-3,12);
                    Place("OUTCROP",3,0,-6.8f);
                    Place("BRACKET_CLUSTER",5.02f,.73f,3.81f);
                    break;
                case WorldPoi.Kind.Camp: Place("TARP_TENT",-2,0,3.22f); break;
                case WorldPoi.Kind.Lookout: Place("LOOKOUT_SHUTTER",1.03f,7.22f,-1.6f,0,"Lattice mast"); break;
                case WorldPoi.Kind.Shed:
                    Place("FIRE_BUCKET",2.67f,0,-.93f);
                    Place("AXE",2.1f,0,-1.37f);
                    break;
                case WorldPoi.Kind.Truck: Place("WAYPOST",3.8f,0,-1.4f,30); break;
            }
            group.SetLODs(new[]{new LOD(.19f,near.ToArray()),new LOD(.064f,middle.ToArray()),new LOD(.007f,far.ToArray())});
            group.RecalculateBounds();
        }
    }
}
