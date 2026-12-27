using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace DebtHunt.World
{
    public enum Biome { PineForest, DenseForest, RockyHills, Meadow, Wetlands, IndustrialArea }

    // Resident terrain and static physics. Only expand visual instances around the viewing camera.
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(WorldGrid))]
    public sealed class WorldStreamingController : MonoBehaviour
    {
        [Serializable]
        public struct Model
        {
            public Mesh[] tiers;
            public Material[] materials;
        }

        public Model[] models;
        public Mesh[] cover;
        public Material litter;
        public float distance=350, lodScale=1, vegetation=1;
        public const int Trees=10, CellSize=16;
        // Groups that only cast a shadow into the picture are kept apart from the ones that are seen.
        const int Shade=1<<20;
        // Undergrowth has its own groups, so that nothing in them can be taken for a tree.
        const int Low=1<<18;
        // Small things throw shadows only as far as somebody sees that they are missing.
        const float LowShadows=32,LowLimit=170;

        public struct Instance
        {
            public Vector3 position;
            public float scale, yaw;
            public int model;
            public Matrix4x4 Matrix => Matrix4x4.TRS(position,Quaternion.Euler(0,yaw,0),Vector3.one*scale);
        }

        sealed class Cell
        {
            public Bounds bounds;
            public int x,z,seed;
            public Instance[] objects;
            public Matrix4x4[] transforms;
            public List<Matrix4x4>[] grass;
            public Undergrowth.Thing[] low;
            // What is in sight of the eye from where it was asked last: seen, only its shadow seen, and the shadows of small things in both cases.
            public readonly List<Pick> seen=new(),unseen=new(),shadows=new();
            public Vector3 eye;
            public Vector3 setting; // lod, distance, whether there are shadows
            public bool picked;
        }

        // One mesh of a square, ready to be copied.
        struct Pick { public int group,count; public Matrix4x4[] at; }

        sealed class Region
        {
            public WorldChunk tile;
            public byte[] mask;
            public Cell[] cells;
            public Bounds bounds;
            public bool active;
            public Mesh collision;
            public MeshCollider collider;
        }

        readonly List<Region> regions=new();
        readonly Plane[] planes=new Plane[6];
        const int Batch=500;
        readonly Dictionary<int,Heap> visible=new();
        MaterialPropertyBlock properties;
        Ferns ferns;        // painted plants that stand in for some entries of cover
        Vector3 rays;
        float shadows;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering+=Draw;
            // A lobby may switch away from the baked seed. Only cook the selected terrain.
            if(Application.IsPlaying(gameObject) && GetComponent<WorldGrid>().Campaign!=null) Prepare();
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=Draw;
            foreach(var r in regions)
            {
                if(r.collider) { r.collider.enabled=false; Destroy(r.collider); }
                if(r.collision) Destroy(r.collision);
            }
            regions.Clear();
        }

        void LateUpdate()
        {
            var cam=Camera.main;
            var grid=GetComponent<WorldGrid>();
            if(!Application.isPlaying || !cam || grid.locations==null) return;
            foreach(var site in grid.locations) if(site) site.Stream(cam.transform.position,distance);
        }

        void Prepare()
        {
            foreach(var _ in PrepareTiles()) { }
        }

        internal IEnumerable<string> PrepareTiles()
        {
            if(regions.Count>0) yield break;
            var grid=GetComponent<WorldGrid>();
            properties=new MaterialPropertyBlock();
            properties.SetFloat("_CoverDistance",28);
            ferns=Ferns.Active;
            int size=grid.chunkSize;
            glade=new Glade(grid);
            foreach(var tile in grid.chunks)
            {
                if(tile.generated==null && !tile.forest) throw new InvalidDataException(tile.Id);
                using var reader=new BinaryReader(new MemoryStream(tile.generated??tile.forest.bytes));
                var r=new Region {tile=tile, mask=reader.ReadBytes(size*size)};
                int side=CeilToInt(size/(float)CellSize);
                r.cells=new Cell[side*side];
                var origin=tile.transform.position;
                r.bounds=new Bounds(origin+new Vector3(size/2f,0,size/2f),new Vector3(size,400,size));
                for(int i=0;i<r.cells.Length;i++)
                {
                    var cell=r.cells[i]=new Cell { x=i%side*CellSize,z=i/side*CellSize,
                        seed=grid.recipe.Stream(WorldRecipe.Domain.Grass,tile.index.x,tile.index.y,i) };
                    var centre=origin+new Vector3(cell.x+8,0,cell.z+8);
                    centre.y=tile.surface.SampleHeight(centre)+5;
                    cell.bounds=new Bounds(centre,new Vector3(20,32,20));
                    cell.objects=new Instance[reader.ReadUInt16()];
                    int kept=0;
                    for(int j=0;j<cell.objects.Length;j++)
                    {
                        var item=new Instance { model=reader.ReadByte(),
                            position=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()),
                            scale=reader.ReadSingle(),yaw=reader.ReadSingle() };
                        // A rock or a log may stand at the edge of a small place, a tree with its branches may not.
                        if(item.model<Trees ? glade.Holds(item.position.x,item.position.z) : glade.Yard(item.position.x,item.position.z,.3f)) continue;
                        cell.objects[kept++]=item;
                        var box=models[item.model].tiers[0].bounds;
                        var ext=box.extents;
                        float radius=new Vector2(ext.x,ext.z).magnitude*item.scale+1;
                        cell.bounds.Encapsulate(new Bounds(item.Matrix.MultiplyPoint3x4(box.center),
                            new Vector3(radius,ext.y*item.scale+1,radius)*2));
                    }
                    if(kept<cell.objects.Length) System.Array.Resize(ref cell.objects,kept);
                }
                if(reader.BaseStream.Position!=reader.BaseStream.Length) throw new InvalidDataException(tile.Id);
                regions.Add(r);
                yield return "Undergrowth";
            }
            foreach(var _ in Overgrow(grid)) yield return "Undergrowth";
            int ready=0;
            foreach(var r in regions)
            {
                ready++;
                var tile=r.tile;
                if(Application.IsPlaying(gameObject))
                {
                    r.collision=Collision(r);
                    if(r.collision) r.collider=tile.gameObject.AddComponent<MeshCollider>();
                    if(r.collider) r.collider.sharedMesh=r.collision;
                }
                yield return $"Collisions {ready}/{grid.chunks.Length}";
            }
        }

        // The tiles know trees and rocks only, and a walk of a hundred metres showed trunks, grass and sky. What lies and grows between them
        // comes from the recipe when all tiles are read. The bytes of the world and their fingerprint stay as they are.
        Undergrowth forest;
        int[] alike;    // for every kind and distance the first kind that wears the same mesh

        IEnumerable<object> Overgrow(WorldGrid grid)
        {
            forest=Undergrowth.Active;
            if(!forest || forest.kinds==null || forest.kinds.Length==0 || !Application.IsPlaying(gameObject)) yield break;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            int all=0;
            alike=new int[forest.kinds.Length*3];
            for(int i=0;i<alike.Length;i++) alike[i]=Array.FindIndex(forest.kinds,k => k.tiers[i%3].mesh==forest.kinds[i/3].tiers[i%3].mesh);
            var planner=new Undergrowth.Planner(grid,glade,forest);
            yield return null;
            foreach(var r in regions)
                foreach(var c in r.cells)
                    foreach(var item in c.objects) planner.Stands(item.position,item.model<Trees,item.model<Trees ? 0 : models[item.model].tiers[0].bounds.extents.x*item.scale);
            var things=new List<Undergrowth.Thing>();
            var rocks=new List<Instance>();
            foreach(var r in regions)
            {
                int size=grid.chunkSize;
                Biome Here(float x,float z) => (Biome)(r.mask[Clamp((int)z,0,size-1)*size+Clamp((int)x,0,size-1)]>>5);
                for(int i=0;i<r.cells.Length;i++)
                {
                    var c=r.cells[i];
                    things.Clear();
                    rocks.Clear();
                    planner.Fill(r.tile,i,c.x,c.z,CellSize,Here,things,rocks);
                    if(rocks.Count>0)
                    {
                        int had=c.objects.Length;
                        Array.Resize(ref c.objects,had+rocks.Count);
                        rocks.CopyTo(c.objects,had);
                        foreach(var rock in rocks)
                        {
                            var box=models[rock.model].tiers[0].bounds;
                            c.bounds.Encapsulate(new Bounds(rock.Matrix.MultiplyPoint3x4(box.center),Vector3.one*(box.extents.magnitude*rock.scale*2+.5f)));
                        }
                    }
                    if(things.Count==0) continue;
                    c.low=things.ToArray();
                    all+=things.Count;
                    foreach(var thing in c.low) c.bounds.Encapsulate(new Bounds(thing.middle,Vector3.one*(thing.size*2+.5f)));
                    if(i%4==3) yield return null;
                }
            }
            Debug.Log($"Undergrowth of {all} things within {watch.ElapsedMilliseconds} ms");
        }

        // One static mesh per tile instead of a GameObject and collider for each trunk.
        Mesh Collision(Region region)
        {
            int count=0;
            foreach(var c in region.cells)
            {
                count+=c.objects.Length;
                if(c.low!=null) foreach(var thing in c.low) if(thing.solid) count+=forest.kinds[thing.kind].beams.Length;
            }
            var vertices=new List<Vector3>(12*count);
            var indices=new List<int>(60*count);
            foreach(var cell in region.cells)
            foreach(var item in cell.objects)
            {
                bool tree=item.model<Trees;
                var box=models[item.model].tiers[0].bounds;
                var origin=item.position-region.tile.transform.position;
                var matrix=item.Matrix;
                if(!tree) origin+=matrix.MultiplyVector(box.center);
                var extent=tree ? new Vector3(.235f,2.5f,.235f) : box.extents*.78f;
                int start=vertices.Count;
                for(int layer=0;layer<2;layer++)
                for(int k=0;k<6;k++)
                {
                    float a=k*PI/3;
                    float y=tree ? layer*5-.4f : (layer*2-1)*extent.y;
                    vertices.Add(origin+matrix.MultiplyVector(new Vector3(Cos(a)*extent.x,y,Sin(a)*extent.z)));
                }
                for(int k=0;k<6;k++)
                {
                    int a=start+k,b=start+(k+1)%6;
                    Tri(a,a+6,b); Tri(b,a+6,b+6);
                    if(k>0 && k<5) { Tri(start,a,b); Tri(start+6,b+6,a+6); }
                }
            }
            // A trunk is a long box with a flat top: a player climbs over it, a wolf walks across.
            foreach(var cell in region.cells)
            {
                if(cell.low==null) continue;
                foreach(var thing in cell.low)
                {
                    if(!thing.solid) continue;
                    foreach(var beam in forest.kinds[thing.kind].beams)
                    {
                        var at=thing.at;
                        Vector3 from=at.MultiplyPoint3x4(beam.a),to=at.MultiplyPoint3x4(beam.b),axis=(to-from).normalized;
                        var side=Vector3.Cross(axis,Abs(axis.y)>.8f ? Vector3.right : Vector3.up).normalized;
                        var up=Vector3.Cross(side,axis);
                        float unit=at.MultiplyVector(Vector3.right).magnitude,corner=1/Cos(PI/beam.sides);
                        int start=vertices.Count,n=beam.sides;
                        for(int end=0;end<2;end++)
                        for(int k=0;k<n;k++)
                        {
                            float a=(k+.5f)*2*PI/n,r=(end==0 ? beam.ra : beam.rb)*unit*(n==4 ? corner : 1);
                            vertices.Add((end==0 ? from : to)-region.tile.transform.position+side*(Cos(a)*r)+up*(Sin(a)*r));
                        }
                        for(int k=0;k<n;k++)
                        {
                            int a=start+k,b=start+(k+1)%n;
                            Tri(a,a+n,b); Tri(b,a+n,b+n);
                            if(k>0 && k<n-1) { Tri(start,a,b); Tri(start+n,b+n,a+n); }
                        }
                    }
                }
            }
            void Tri(int a,int b,int c) { indices.Add(a);indices.Add(b);indices.Add(c); }
            if(vertices.Count==0) return null;
            var mesh=new Mesh {name=region.tile.Id+" static obstacles",indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0);
            return mesh;
        }

        List<Matrix4x4>[] Cover(Region region,Cell cell)
        {
            var result=fallow.Count>0 ? fallow.Pop() : new List<Matrix4x4>[cover.Length];
            var rng=new System.Random(cell.seed);
            float Rand() => (float)rng.NextDouble();
            var terrain=region.tile.surface;
            var data=terrain.terrainData;
            int size=RoundToInt(data.size.x);
            // Only what can lie in this square.
            near.Clear();
            var corner=terrain.transform.position;
            float west=corner.x+cell.x,south=corner.z+cell.z;
            void Nearby(List<Vector3> places)
            {
                foreach(var b in places)
                    if(b.x+b.z>west && b.x-b.z<west+CellSize && b.y+b.z>south && b.y-b.z<south+CellSize) near.Add(b);
            }
            Nearby(bare);
            Nearby(pressed);
            for(int z=cell.z;z<Min(size,cell.z+CellSize);z++)
            for(int x=cell.x;x<Min(size,cell.x+CellSize);x++)
            {
                int bits=region.mask[z*size+x];
                int count=FloorToInt((bits&31)*vegetation*.1f+Rand());
                var biome=(Biome)(bits>>5);
                for(int i=0;i<count;i++)
                {
                    float u=(x+Rand())/size,v=(z+Rand())/size;
                    float roll=Rand();
                    bool moist=biome==Biome.Wetlands || biome==Biome.DenseForest;
                    int id=roll<.09f ? 7 : roll<.17f || biome==Biome.RockyHills && roll<.55f ? 5 :
                        roll<.2f && moist ? 6 : roll<(moist ? .42f : .25f) ? rng.Next(3,5) :
                        biome==Biome.IndustrialArea ? 2 : rng.Next(0,3);
                    // Visual substitutions only. Consume exactly the same recipe v2 random sequence.
                    if (cover.Length>=17 && id<5)
                    {
                        if (biome==Biome.Wetlands)
                        {
                            if (roll<.31f) id=8+((x+z)&1); // reeds
                            else if (roll<.42f) id=10+((x+z)&1); // sedge
                            else if (roll<.54f) id=10+(x+z)%2; // sedge again: the cushions of moss looked like green boxes
                        }
                        else if (biome==Biome.DenseForest || biome==Biome.PineForest)
                        {
                            if (roll>.96f) id=15; // bilberry
                            else if (roll>.91f) id=16; // pine cones
                        }
                    }
                    var p=terrain.transform.position+new Vector3(u*size,data.GetInterpolatedHeight(u,v),v*size);
                    var rotation=Quaternion.FromToRotation(Vector3.up,data.GetInterpolatedNormal(u,v))*Quaternion.Euler(0,Rand()*360,0);
                    var plant=Matrix4x4.TRS(p,rotation,Vector3.one*(.58f+Rand()*.76f));
                    if((near.Count==0 || !Under(near,p.x,p.z)) && !glade.Yard(p.x,p.z,PerlinNoise(p.x*.6f+300,p.z*.6f+300)*2.6f-2.7f)) (result[id]??=spare.Count>0 ? spare.Pop() : new()).Add(plant);
                }
            }
            return result;
        }

        Glade glade;

        // A trap is fair only if a careful eye can find it. Where it lies the grass is trampled down, and stays so.
        readonly List<Vector3> bare=new(),pressed=new(),near=new();      // x, z and how far
        internal event Action<Vector3> Mown;

        internal bool Trampled(float x,float z) => Under(bare,x,z);

        static bool Under(List<Vector3> places,float x,float z)
        {
            foreach(var b in places) if((b.x-x)*(b.x-x)+(b.y-z)*(b.y-z)<b.z*b.z) return true;
            return false;
        }

        // What lies in the grass presses it down. Asked for once, when the small places are put up.
        internal void Press(List<Vector3> places)
        {
            pressed.AddRange(places);
            foreach(var r in regions)
                foreach(var c in r.cells)
                    if(c.grass!=null && places.Exists(p => c.bounds.SqrDistance(new Vector3(p.x,c.bounds.center.y,p.y))<p.z*p.z)) Reap(c);
        }

        internal void Mow(Vector3 at,float radius)
        {
            foreach(var b in bare) if((b.x-at.x)*(b.x-at.x)+(b.y-at.z)*(b.y-at.z)<.01f && b.z>=radius) return;
            bare.Add(new Vector3(at.x,at.z,radius));
            // Nor does anything soft hang over it.
            foreach(var r in regions)
                foreach(var c in r.cells)
                    if(c.low!=null && c.bounds.SqrDistance(at)<1)
                    {
                        c.low=Array.FindAll(c.low,t => t.solid || (t.middle.x-at.x)*(t.middle.x-at.x)+(t.middle.z-at.z)*(t.middle.z-at.z)>(radius+1)*(radius+1));
                        c.picked=false;
                    }
            foreach(var r in regions)
                if(r.active)
                    foreach(var c in r.cells) if(c.grass!=null && c.bounds.SqrDistance(at)<1) Reap(c);
            Mown?.Invoke(at);
        }

        Heap Group(int key)
        {
            if(!visible.TryGetValue(key,out var list)) visible.Add(key,list=new());
            return list;
        }

#if UNITY_EDITOR
        public void ValidateStreaming()
        {
            Prepare();
            foreach(var r in regions)
            {
                var mesh=Collision(r);
                if(mesh) DestroyImmediate(mesh);
            }
            var first=regions[0].cells[0];
            Collect(first.bounds.center,true);
            if(first.transforms==null || (vegetation>0 && first.grass==null))
                throw new InvalidDataException("Near vegetation failed to load");
            Collect(first.bounds.center+Vector3.right*(distance+1000),true);
            if(first.transforms!=null || first.grass!=null)
                throw new InvalidDataException("Distant vegetation failed to unload");
            Debug.Log($"Validated {regions.Count} static obstacle tiles and near/far vegetation streaming.");
        }
#endif

        // Whoever walks leaves a square of grass behind for every new one. The lists are used again.
        readonly Stack<List<Matrix4x4>> spare=new();
        readonly Stack<List<Matrix4x4>[]> fallow=new();
        void Reap(Cell c)
        {
            if(c.grass==null) return;
            for(int i=0;i<c.grass.Length;i++)
            {
                if(c.grass[i]==null) continue;
                c.grass[i].Clear();
                spare.Push(c.grass[i]);
                c.grass[i]=null;
            }
            fallow.Push(c.grass);
            c.grass=null;
        }

        static void Forget(Cell c)
        {
            c.transforms=null;
            c.picked=false;
            c.seen.Clear();
            c.unseen.Clear();
            c.shadows.Clear();
        }

        void Collect(Vector3 eye,bool evict)
        {
            foreach(var list in visible.Values) list.count=0;
            bool sown=false;
            foreach(var r in regions)
            {
                float range=distance+(r.active?75:40);
                if(r.bounds.SqrDistance(eye)>range*range)
                {
                    if(evict && r.active)
                    {
                        foreach(var c in r.cells) { Forget(c); Reap(c); }
                        r.active=false;
                    }
                    continue;
                }
                r.active=true;
                foreach(var c in r.cells)
                {
                    float d=c.bounds.SqrDistance(eye);
                    if(evict && d>52*52) Reap(c);
                    if(d>(distance+30)*(distance+30))
                    {
                        if(evict && d>(distance+55)*(distance+55) && c.transforms!=null) Forget(c);
                        continue;
                    }
                    if(c.transforms==null)
                    {
                        c.transforms=new Matrix4x4[c.objects.Length];
                        for(int i=0;i<c.objects.Length;i++) c.transforms[i]=c.objects[i].Matrix;
                    }
                    // One square of grass in a picture is enough, it is needed only at 28 metres.
                    if(d<36*36 && vegetation>0 && c.grass==null && (!sown || d<29*29)) { c.grass=Cover(r,c); sown=true; }
                    if(d>distance*distance) continue;
                    bool seen=GeometryUtility.TestPlanesAABB(planes,c.bounds);
                    if(!seen && !Shades(c.bounds,eye)) continue;
                    if(seen && d<28*28 && c.grass!=null)
                        for(int i=0;i<c.grass.Length;i++) if(c.grass[i]!=null)
                        {
                            var to=Group(~i);
                            to.Room(c.grass[i].Count);
                            c.grass[i].CopyTo(to.items,to.count);
                            to.count+=c.grass[i].Count;
                        }
                    // A tree changes its shape or goes at some distance, half a step more or less nobody can see. So a square is sorted
                    // again when the eye has moved, not in every picture.
                    var setting=new Vector3(lodScale,distance,shadows>0 ? 1 : 0);
                    float slack=.2f+Sqrt(d)*.01f;
                    if(!c.picked || c.setting!=setting || (c.eye-eye).sqrMagnitude>slack*slack)
                    {
                        c.picked=true;
                        c.setting=setting;
                        c.eye=eye;
                        Sort(c,eye,d);
                    }
                    Show(seen ? c.seen : c.unseen);
                    if(seen || d<=LowShadows*LowShadows) Show(c.shadows);
                }
            }
        }

        void Show(List<Pick> picks)
        {
            for(int i=0;i<picks.Count;i++)
            {
                var pick=picks[i];
                if(pick.count==0) continue;
                var to=Group(pick.group);
                to.Room(pick.count);
                Array.Copy(pick.at,0,to.items,to.count,pick.count);
                to.count+=pick.count;
            }
        }

        // Pictures of one frame, kept by the group. The list of the system copies through an extra layer.
        sealed class Heap
        {
            public Matrix4x4[] items=new Matrix4x4[64];
            public int count;
            public void Room(int more) { if(count+more>items.Length) Array.Resize(ref items,Max(items.Length*2,count+more)); }
        }

        readonly Dictionary<int,Heap> sorting=new();
        readonly List<Heap> used=new();
        readonly List<int> usedAs=new();

        void Put(int group,in Matrix4x4 at)
        {
            if(!sorting.TryGetValue(group,out var heap)) sorting.Add(group,heap=new());
            if(heap.count==0) { used.Add(heap); usedAs.Add(group); }
            heap.Room(1);
            heap.items[heap.count++]=at;
        }

        void Sorted(List<Pick> picks)
        {
            int n=0;
            for(;n<used.Count;n++)
            {
                var heap=used[n];
                var pick=n<picks.Count ? picks[n] : default;
                pick.group=usedAs[n];
                pick.count=heap.count;
                if(pick.at==null || pick.at.Length<heap.count) pick.at=new Matrix4x4[heap.count+heap.count/4+2];
                Array.Copy(heap.items,pick.at,heap.count);
                heap.count=0;
                if(n<picks.Count) picks[n]=pick; else picks.Add(pick);
            }
            for(;n<picks.Count;n++) { var pick=picks[n]; pick.count=0; picks[n]=pick; }
            used.Clear();
            usedAs.Clear();
        }

        void Sort(Cell c,Vector3 eye,float d)
        {
            for(int pass=0;pass<2;pass++)
            {
                for(int i=0;i<c.objects.Length;i++)
                {
                    ref var item=ref c.objects[i];
                    float metres=Vector3.Distance(eye,item.position);
                    float limit=item.model>=Trees ? Min(distance,135*lodScale) : distance;
                    if(metres>limit*(.82f+.18f*item.yaw/360)) continue;
                    float lod=metres/(lodScale*item.scale);
                    int tier=item.model>=Trees || lod<18 ? 0 : lod<57 ? 1 : 2;
                    if(pass==0) Put(item.model*3+tier,c.transforms[i]);
                    else if(tier<2) Put(Shade+item.model*3+tier,c.transforms[i]);
                }
                if(pass==0 && c.low!=null)
                    for(int i=0;i<c.low.Length;i++)
                    {
                        ref var thing=ref c.low[i];
                        float far=(thing.middle-eye).sqrMagnitude/(lodScale*lodScale);
                        if(far>thing.limit) continue;
                        var reach=forest.kinds[thing.kind].reach;
                        int tier=far<reach.x*reach.x ? 0 : far<reach.y*reach.y ? 1 : 2;
                        // Every group is a call more for the processor, in every pass and every step of the shadows. So shadows come from the
                        // middle shapes, and the young trees of a sort share theirs, and look alike from far.
                        Put(Low+alike[thing.kind*3+tier]*4+tier,thing.at);
                    }
                Sorted(pass==0 ? c.seen : c.unseen);
            }
            if(c.low!=null && shadows>0)
                for(int i=0;i<c.low.Length;i++)
                {
                    ref var thing=ref c.low[i];
                    float far=(thing.middle-eye).sqrMagnitude/(lodScale*lodScale);
                    int shadow=forest.kinds[thing.kind].shadow;
                    if(far<=thing.limit && far<LowShadows*LowShadows && shadow>=0) Put(Low+shadow*4+3,thing.at);
                }
            Sorted(c.shadows);
        }

        // Low light throws the shadow of a tree behind the viewer far into the picture. Without this
        // the shadows on the ground come and go as the head turns.
        bool Shades(Bounds box,Vector3 eye)
        {
            if(shadows<=0) return false;
            float reach=Min(box.size.y/Max(.12f,-rays.y),2*shadows);
            if(box.SqrDistance(eye)>(shadows+reach)*(shadows+reach)) return false;
            for(float t=14;t<reach+14;t+=14)
            {
                var fallen=new Bounds(box.center+rays*Min(t,reach),box.size);
                if(fallen.SqrDistance(eye)<shadows*shadows && GeometryUtility.TestPlanesAABB(planes,fallen)) return true;
            }
            return false;
        }

        void Draw(ScriptableRenderContext context,Camera cam)
        {
            if(!cam || (cam.cameraType!=CameraType.Game && cam.cameraType!=CameraType.SceneView) ||
                (cam.cullingMask & (1<<gameObject.layer))==0 || !SystemInfo.supportsInstancing ||
                models==null || models.Length==0) return;
            if(Application.IsPlaying(gameObject) && GetComponent<WorldGrid>().Campaign==null) return;
            if(regions.Count==0) Prepare();
            var eye=cam.transform.position;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            var sun=RenderSettings.sun;
            var pipeline=UniversalRenderPipeline.asset;
            shadows=sun && sun.isActiveAndEnabled && sun.shadows!=LightShadows.None && pipeline ? pipeline.shadowDistance : 0;
            if(shadows>0) rays=sun.transform.forward;
            // Secondary editor cameras must not evict the active player's working set.
            var main=Camera.main;
            Collect(eye,!Application.isPlaying || !main || cam==main);
            foreach(var pair in visible)
            {
                if(pair.Value.count==0) continue;
                int key=pair.Key;
                if(key>=Low && key<Shade) { DrawLow(cam,key-Low,pair.Value); continue; }
                bool ground=key<0, unseen=key>=Shade;
                if(unseen) key-=Shade;
                var model=ground ? default : models[key/3];
                var painted=ground && ferns ? ferns.At(~key) : null;
                var mesh=painted ? painted : ground ? cover[~key] : model.tiers[key%3];
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    var rp=new RenderParams(painted ? ferns.material : ground ? litter : model.materials[sub]) {
                        camera=cam,layer=gameObject.layer,receiveShadows=true, lightProbeUsage=LightProbeUsage.Off,
                        matProps=ground ? properties : null,
                        shadowCastingMode=ground || key%3==2 ? ShadowCastingMode.Off :
                            unseen ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On };
                    for(int i=0;i<pair.Value.count;i+=Batch)
                    {
                        int count=Min(Batch,pair.Value.count-i);
                        Graphics.RenderMeshInstanced(rp,mesh,sub,pair.Value.items,count,i);
                    }
                }
            }
        }

        void DrawLow(Camera cam,int key,Heap list)
        {
            bool shadow=(key&3)==3;
            var tier=forest.kinds[key/4].tiers[shadow ? 1 : key&3];
            int parts=shadow ? forest.kinds[key/4].parts : tier.mesh.subMeshCount;
            for(int sub=0;sub<parts;sub++)
            {
                var rp=new RenderParams(tier.materials[sub]) {camera=cam,layer=gameObject.layer,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,
                    shadowCastingMode=shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off};
                for(int i=0;i<list.count;i+=Batch)
                {
                    int count=Min(Batch,list.count-i);
                    Graphics.RenderMeshInstanced(rp,tier.mesh,sub,list.items,count,i);
                }
            }
        }
    }
}
