using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DebtHunt.World;
using static DebtHunt.World.WorldPoi;
using Object=UnityEngine.Object;

namespace DebtHunt.Art
{
    public sealed partial class WorldBuilder
    {
        const string Props="Assets/Art/ProceduralProps/";
        const string Library="Assets/Art/WorldLocations/";

        [MenuItem("Debt Hunt/Scene Builders/Build POIs")]
        public static void RebuildLocations() => BuildLocations(Read());

        static void BuildLocations(WorldRecipe recipe)
        {
            if(recipe.Problem() is string issue) throw new InvalidOperationException(issue);
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Use Edit Mode outside Prefab Mode");
            if(!AssetDatabase.IsValidFolder(Library.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Art","WorldLocations");
            foreach(var path in Directory.GetFiles(Props,"Kit*.glb").OrderBy(p=>p))
                if (!Production.HasProp(Path.GetFileNameWithoutExtension(path))) ScultaProps.Bake(path);
            foreach(Kind kind in Enum.GetValues(typeof(Kind)))
                for(int variant=0;variant<Variants(kind);variant++) new Assembly(kind,variant).Save();
            Generate(recipe,null);
        }

        static int Variants(Kind kind) => (int)kind>=1 && (int)kind<=5 ? 2 : 1;

        static void BindLocations(WorldGrid grid,WorldLandscape field)
        {
            var library=new List<WorldPoi>();
            foreach(Kind kind in Enum.GetValues(typeof(Kind)))
            for(int v=0;v<Variants(kind);v++)
            {
                var poi=Need<GameObject>($"{Library}{kind}_{v}.prefab").GetComponent<WorldPoi>();
                if(!poi || poi.kind!=kind || poi.variant!=v || poi.entrances.Length==0 ||
                    poi.GetComponentInChildren<Mirror.NetworkIdentity>(true) ||
                    poi.GetComponentsInChildren<Renderer>().Any(r=>r.sharedMaterials.Any(m=>!m)))
                    throw new InvalidDataException($"Invalid location {kind}/{v}");
                library.Add(poi);
            }
            grid.library=library.ToArray();
            WorldPoi.Place(grid,field,(source,parent)=>
                ((GameObject)PrefabUtility.InstantiatePrefab(source.gameObject,parent)).GetComponent<WorldPoi>());
            Debug.Log("World POIs: "+string.Join(", ",grid.locations.Select(p=>p.name)));
        }

        // Batch-only smoke check. Never save the alternate campaign into the authored scene.
        public static void VerifyLocations()
        {
            if(!Application.isBatchMode) throw new InvalidOperationException("Batch only");
            var scene=EditorSceneManager.OpenScene(Target);
            var grid=scene.GetRootGameObjects().Select(o=>o.GetComponent<WorldGrid>()).Single(g=>g);
            var original=grid.recipe;
            var placements=grid.locations.Select(p=>p.transform.position).ToArray();
            var layouts=grid.locations.Select(p=>p.variant).ToArray();
            CheckLocations(grid);
            var recipe=WorldCampaign.Create(original,original.seed^731).recipe;
            recipe.Apply(grid);
            var field=new WorldLandscape(grid);
            var stream=grid.GetComponent<WorldStreamingController>();
            stream.enabled=false;
            int trees=0,rocks=0;
            var counts=new int[6];
            foreach(var tile in grid.chunks.Reverse())
            {
                var data=new TerrainData();
                field.Paint(tile,data,tile.surface.terrainData.terrainLayers);
                tile.generated=field.Plants(tile,data,counts,ref trees,ref rocks);
                tile.surface.terrainData=data;
                tile.GetComponent<TerrainCollider>().terrainData=data;
            }
            grid.Connect();
            Validate(grid);
            BindLocations(grid,field);
            CheckLocations(grid);
            if(layouts.SequenceEqual(grid.locations.Select(p=>p.variant)) ||
                placements.SequenceEqual(grid.locations.Select(p=>p.transform.position)))
                throw new InvalidDataException("Expected distinct layouts");
            var before=grid.locations.ToArray();
            BindLocations(grid,new WorldLandscape(grid));
            if(!before.SequenceEqual(grid.locations)) throw new InvalidDataException("Repeated placement duplicated sites");
            Debug.Log($"Verified second seed {recipe.seed} in reverse tile order and repeat placement");
        }

        static void CheckLocations(WorldGrid grid)
        {
            Physics.SyncTransforms();
            int doors=0;
            if(grid.GetComponentsInChildren<WorldPoi>().Length!=11 || grid.locations.Select(p=>p.Id).Distinct().Count()!=11)
                throw new InvalidDataException("Incomplete POI set");
            foreach(var poi in grid.locations)
            {
                if(poi.roadLinks.Length==0 || poi.loot.Length==0 || poi.patrol.Length==0 ||
                    grid.library[WorldPoi.Layout(grid.recipe,(int)poi.kind)].variant!=poi.variant)
                    throw new InvalidDataException(poi.Id);
                foreach(var portal in poi.GetComponentsInChildren<Transform>().Where(t=>t.name=="KitPortal"))
                {
                    var hits=Physics.OverlapBox(portal.TransformPoint(0,1.1f,0),new Vector3(.81f,.98f,1.38f),
                        portal.rotation,~0,QueryTriggerInteraction.Ignore);
                    if(hits.Length>0) throw new InvalidDataException($"Blocked doorway {poi.name} by {hits[0].name}");
                    doors++;
                }
            }
            if(doors==0) throw new InvalidDataException("Missing portals");
            Debug.Log($"Verified seed {grid.seed}: 11 stable locations, {doors} clear modular doorways");
        }

        sealed class Assembly
        {
            readonly Kind kind;
            readonly int v;
            readonly GameObject root;
            readonly WorldPoi poi;
            readonly List<Vector3> entrances=new(),loot=new(),devices=new();
            readonly List<Bounds> decor=new();
            readonly List<Renderer> details=new(),shell=new();
            readonly List<Bounds> plots=new();
            const float Floor=.32f;
            int Sign => v==0 ? 1 : -1;

            public Assembly(Kind kind,int variant)
            {
                this.kind=kind; v=variant;
                root=new GameObject($"{kind}_{v}");
                poi=root.AddComponent<WorldPoi>();
                poi.kind=kind; poi.variant=v;
                poi.radius=(int)kind<6 ? new[]{15,26,13,39,31,9.9f}[(int)kind] : 5.9f;
                poi.separation=4;
                poi.biomes=kind==Kind.Radio || kind==Kind.Storage || kind==Kind.Sawmill ?
                    new[]{Biome.IndustrialArea} : Enum.GetValues(typeof(Biome)).Cast<Biome>().Where(b=>b!=Biome.Wetlands).ToArray();
            }

            Transform Group(string name,float x,float z,float angle=0)
            {
                var t=new GameObject(name).transform;
                t.SetParent(root.transform,false);
                t.localPosition=new Vector3(x,0,z);
                t.localRotation=Quaternion.Euler(0,angle,0);
                return t;
            }

            Transform Part(string name,float x,float z,float y=0,float yaw=0,Transform parent=null,bool detail=false)
            {
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(Props+name+".prefab"),parent ? parent : root.transform);
                var t=obj.transform;
                t.localPosition=new Vector3(x,y,z);
                t.localRotation=Quaternion.Euler(0,yaw,0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                (detail ? details : shell).AddRange(obj.GetComponentsInChildren<Renderer>());
                return t;
            }

            void Furniture(Transform room,string name,float x,float z,float angle=0,float y=Floor)
            {
                var t=Part(name,x,z,y,angle,room,true);
                var bounds=t.GetComponent<Renderer>().bounds;
                if(name=="RepairBench" || name=="KitSwitchboard" || name=="KitMillSaw")
                    devices.Add(bounds.center);
                if(name=="TrestleTable" || name=="WoodenCrate" || name=="RepairBench")
                    loot.Add(bounds.center+Vector3.up*(bounds.extents.y+.06f));
            }

            // Three-metre bays, front along -Z. Reserve a two-metre through aisle.
            Transform Building(string name,float x,float z,float angle,int bays,bool factory,bool rear)
            {
                float half=1.5f*bays;
                var room=Group(name,x,z,angle);
                var size=new Vector3(9.85f,6,half*2+1.8f);
                if(angle%180!=0) size=new Vector3(size.z,size.y,size.x);
                var plot=new Bounds(room.position,size);
                if(plots.Any(p=>p.Intersects(plot))) throw new InvalidDataException("Building overlap "+root.name);
                plots.Add(plot);
                string wall=factory ? "KitConcrete" : "KitTimber";
                void Piece(string part,float px,float pz,float y,float yaw=0) => Part(part,px,pz,y,yaw,room);
                for(int i=0;i<bays;i++)
                {
                    float dz=3*i+1.5f-half;
                    for(int k=-1;k<=1;k++) Piece("KitDeck",3*k,dz,0);
                    foreach(int s in new[]{-1,1})
                        Piece(i%2==v ? "KitWindow" : wall,4.5f*s,dz,Floor,-90*s);
                    Piece("KitRoof",0,dz,Floor+3);
                    if(factory) for(int k=-1;k<=1;k++) Piece("KitBeam",3*k,dz,Floor+2.7f);
                }
                foreach(int s in new[]{-1,1})
                {
                    float face=s*half;
                    float yaw=s<0?0:180;
                    Piece("KitGable",0,face,Floor+3,yaw);
                    for(int k=-1;k<=1;k+=2) Piece(factory ? wall : "KitWindow",k*3,face,Floor,yaw);
                    if(s>0 && !rear) { Piece(wall,0,face,Floor,yaw); continue; }
                    Piece("KitPortal",0,face,Floor,yaw);
                    Piece("KitSteps",0,face+s*.45f,0,yaw);
                    if(!factory)
                    {
                        Piece("KitLeaf",1.16f,face+s*.65f,Floor,90);
                        Piece("KitLeaf",-1.16f,face+s*.65f,Floor,-90);
                    }
                    entrances.Add(room.TransformPoint(0,0,face+s*1.55f));
                }
                decor.Add(new Bounds(room.TransformPoint(-3*Sign,Floor+.6f,0),new Vector3(1.5f,1.2f,1.5f)));
                return room;
            }

            void Cottage(float x,float z,float angle,int index)
            {
                var t=Building("House "+index,x,z,angle,2,false,(index+v)%2==0);
                int side=(index+v)%2==0 ? 1 : -1;
                Furniture(t,"Bunk",side*3.55f,1.15f,180);
                Furniture(t,"TrestleTable",-side*2.55f,-.64f);
                Furniture(t,"SpindleChair",-side*2.32f,.25f,180);
                Furniture(t,"Cup",-side*2.6f,-.6f,0,1.09f);
                Furniture(t,"IronStove",-side*3.45f,2.05f);
                Furniture(t,"WoodenCabinet",side*2,2.44f,180);
                Furniture(t,index%2==0 ? "WoodenCrate":"SplitLogs",side*3.4f,-1.8f);
                if(index%2==v) Furniture(t,"Logbook",-side*2.15f,-.46f,25,1.09f);
                else Furniture(t,"KitLeaf",side*2.9f,0,32);
            }

            void Canopy(float x,float z,float angle=0)
            {
                var roof=Group("Loading canopy",x,z,angle);
                foreach(int s in new[]{-1,1})
                {
                    Part("KitAwning",1.5f*s,0,3,0,roof);
                    foreach(int d in new[]{-1,1}) Part("KitColumn",2.75f*s,1.26f*d,0,0,roof);
                }
                Part("Pallet",-1.42f,0,0,0,roof,true);
                Part("SplitLogs",-1.42f,0,.136f,0,roof,true);
                Furniture(roof,"WoodenCrate",1.05f,0,0,0);
            }

            void Mast(float x,float z,int tiers)
            {
                var tower=Group("Lattice mast",x,z);
                for(int i=0;i<tiers;i++) Part("KitLattice",0,0,3*i,0,tower);
                Part("KitDeck",0,0,3*tiers,0,tower);
                if(tiers>2)
                {
                    Part("KitColumn",0,0,3*tiers+.32f,0,tower);
                    for(int i=0;i<3;i++) Part("KitBeam",0,0,3*tiers+.62f+i,60*i,tower);
                    Part("StormLamp",0,0,3*tiers+3.32f,0,tower);
                }
                else
                {
                    Part("KitTimber",0,1.4f,6.32f,0,tower);
                    Part("KitWindow",0,-1.4f,6.32f,0,tower);
                    foreach(int s in new[]{-1,1}) Part("KitWindow",1.4f*s,0,6.32f,90,tower);
                    Part("KitAwning",0,0,9.32f,0,tower);
                }
            }

            void Base()
            {
                var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Archive/SceneForCodex.unity");
                try
                {
                    var nodes=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
                    foreach(string name in new[]{"Abandoned_Ranger_Cabin","Ranger quarters","Joinery","Camp"})
                    {
                        var src=nodes.Single(t=>t.name==name);
                        var target=Group(name,0,0,180);
                        target.localScale=src.lossyScale;
                        foreach(Transform t in src) Copy(t,target,name=="Camp");
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
                entrances.Add(new Vector3(0,0,-3.85f));
                foreach(var r in shell)
                {
                    if(r.name.Contains("RepairBench") || r.name.Contains("FieldGenerator") || r.name.Contains("TrestleTable"))
                        devices.Add(r.bounds.center);
                    if(r.name.Contains("WoodenCrate")) loot.Add(r.bounds.center+Vector3.up*(r.bounds.extents.y+.05f));
                }

                void Copy(Transform source,Transform parent,bool yard)
                {
                    if(!source.gameObject.activeSelf) return;
                    var obj=new GameObject(source.name);
                    var t=obj.transform;
                    t.SetParent(parent,false);
                    var pos=source.localPosition;
                    if(yard) pos.y=source.name=="Woodshed" ? -.04f : source.name=="Pallet" && source.childCount>0 ? .136f : 0;
                    t.localPosition=pos;
                    t.localRotation=source.localRotation;
                    t.localScale=source.localScale;
                    foreach(var component in source.GetComponents<Component>())
                        if(component is MeshFilter || component is MeshRenderer || component is Collider)
                            EditorUtility.CopySerialized(component,obj.AddComponent(component.GetType()));
                    if(obj.TryGetComponent<MeshRenderer>(out var r)) shell.Add(r);
                    foreach(Transform child in source) Copy(child,t,false);
                }
            }

            void Layout()
            {
                int s=Sign;
                switch(kind)
                {
                    case Kind.Base: Base(); return;
                    case Kind.Sawmill:
                        var mill=Building("Saw hall",v*5,4,v*90,v==0?5:4,true,true);
                        Furniture(mill,"KitMillSaw",2.65f*s,0,90);
                        Furniture(mill,"RepairBench",-3.4f*s,2,-90*s);
                        Furniture(mill,"SupplyRack",-3.75f*s,-2,-90*s);
                        Furniture(mill,"SplitLogs",2.7f*s,4);
                        Furniture(mill,"RustyBarrel",3*s,-4);
                        Canopy(-12,-5,v*90);
                        Canopy(12*s,-11,90);
                        if(v==0) Part("Woodshed",13,7);
                        else Part("KitTruck",-9,11,0,-12);
                        for(int i=0;i<5;i++) Part("SplitLogs",-16,2+i*1.45f,0,8,null,true);
                        Part("KitTruck",5,-15,0,15);
                        break;
                    case Kind.Radio:
                        var room=Building("Relay",v==0 ? -2:2,1,v==0?0:180,2,true,v==1);
                        for(int i=0;i<3;i++) Furniture(room,"KitSwitchboard",-3.86f,-1.35f+1.38f*i,-90);
                        Furniture(room,"KitCable",-3.35f,0,90);
                        Furniture(room,"RepairBench",3.48f,s,90);
                        Furniture(room,"SpindleChair",2.48f,s,75);
                        Furniture(room,"SupplyRack",2.5f,-2.45f*s,s==1?180:0);
                        Mast(7*s,4,9);
                        Part("FieldGenerator",7*s,-2,0,90,null,true);
                        Part("KitCable",7*s,0,0,90,null,true);
                        if(v==1) Part("Woodshed",6,-6);
                        else Part("KitFence",-5,-7);
                        break;
                    case Kind.Settlement:
                        Cottage(-11,-9,-90,0); Cottage(11,-7,90,1);
                        Cottage(-12,10,v==0?0:-90,2); Cottage(11,11,90,3);
                        if(v==1) Cottage(0,23,0,4);
                        else Canopy(-4,23);
                        Part("Woodshed",-22,9,0,-90);
                        if(v==0) Part("Woodshed",20,-15,0,60);
                        for(int i=0;i<5-v;i++) Part("SplitFence",-18+i*2.37f,-16,0,i*2);
                        Part("FireRing",4,1,0,12);
                        Part("Stump",5,2);
                        Part("KitTruck",-7,-22,0,23);
                        break;
                    case Kind.Storage:
                        var warehouse=Building("Warehouse",0,5,90*v,6,true,true);
                        for(int i=0;i<5;i++)
                        {
                            Furniture(warehouse,"SupplyRack",-3.9f*s,-6+i*3,-90*s);
                            Furniture(warehouse,"Pallet",2.85f*s,-6+i*3);
                            Furniture(warehouse,"WoodenCrate",2.85f*s,-6+i*3,12*i,.456f);
                        }
                        for(int i=0;i<2-v;i++)
                        {
                            var garage=Building("Garage "+i,-17,10-i*13,-90,2,true,false);
                            Furniture(garage,"RepairBench",-3.4f,1,-90);
                            Furniture(garage,"RustyBarrel",3.4f,-1);
                        }
                        for(int i=0;i<3+v;i++) Part("KitFreight",16,10-i*4,0,v*3);
                        Part("KitTruck",-6,-14,0,-15);
                        Canopy(9,-14,v*90);
                        break;
                    case Kind.Danger:
                        if(v==0) { Part("Woodshed",-3,3,0,-20); Part("Deadfall",4,-2,0,69); }
                        else { Canopy(2,4,15); Part("Deadfall",-4,0,0,75); }
                        Part("FireRing",2*s,-1); Part("Stump",-2,-3);
                        Part("SplitFence",3,-5,0,24);
                        Furniture(root.transform,"WoodenCrate",-2,1,23,0);
                        break;
                    case Kind.Lookout: Mast(0,1,2); Part("Stump",-2,-2); break;
                    case Kind.Camp:
                        Part("FireRing",1,0); Part("Stump",2,1);
                        Part("TrestleTable",-2,1); Part("StormLamp",-2,1,.766f,0,null,true);
                        break;
                    case Kind.Shelter: Canopy(0,1); break;
                    case Kind.Truck: Part("KitTruck",0,1,0,14); Part("JerryCan",-2,-1,0,30,null,true); break;
                    case Kind.Shed: Part("Woodshed",0,1); Part("RustyBarrel",2,-1); break;
                }
            }

            public void Save()
            {
                try
                {
                    Layout();
                    if(entrances.Count==0) entrances.Add(new Vector3(0,0,-poi.radius+.75f));
                    if(loot.Count==0) loot.Add(new Vector3(-1,.12f,-2.5f));
                    if(devices.Count==0) devices.Add(loot[0]);
                    poi.entrances=entrances.ToArray();
                    poi.loot=loot.ToArray();
                    poi.interactions=devices.ToArray();
                    poi.patrol=new[]{new Vector3(0,.05f,-poi.radius+.4f),new Vector3(-poi.radius+.4f,.05f,0)};
                    poi.audioOrigin=entrances[0]+Vector3.up;
                    if(decor.Count==0) decor.Add(new Bounds(new Vector3(0,.5f,-poi.radius+.95f),Vector3.one));
                    poi.decor=decor.ToArray();
                    var lod=root.AddComponent<LODGroup>();
                    var far=new LOD(.007f,shell.ToArray());
                    lod.SetLODs(details.Count==0 ? new[]{far} :
                        new[]{new LOD(.19f,shell.Concat(details).ToArray()),far});
                    lod.RecalculateBounds();
                    Production.Dress(root);
                    if(!PrefabUtility.SaveAsPrefabAsset(root,Library+root.name+".prefab"))
                        throw new IOException(root.name);
                }
                finally { Object.DestroyImmediate(root); }
            }
        }
    }
}
