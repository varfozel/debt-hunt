using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static DebtHunt.World.YardPlan;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The clearings around cabins, sheds and camps: a meadow that people have walked through. Paths from the road to the doors, bare
    // earth where one works, dark soil and uncut grass at the foot of walls, posts and crates.
    // Only a picture, with random numbers of its own. The bytes of the world, its plants and everything one can touch know nothing of it.
    internal sealed class ForestYard
    {
        const float Close=6,Middle=16;      // within the first blades have a bend, beyond the second there are fewer
        const int Looks=3,Meshes=Looks*3;
        static readonly int Map=Shader.PropertyToID("_DhYard"),World=Shader.PropertyToID("_DhWorld"),Range=Shader.PropertyToID("_CoverDistance"),Meadow=Shader.PropertyToID("_Meadow");
        readonly WorldGrid grid;
        readonly CampaignScenery scenery;
        readonly WorldStreamingController stream;
        readonly float corner,density,tall;
        readonly int size;
        readonly List<Place> places=new(),later=new();     // the ones that are drawn, and the ones that still wait for it
        Place now;
        readonly Mesh[] meshes=new Mesh[Meshes];
        readonly Plane[] planes=new Plane[6];
        readonly MaterialPropertyBlock grass=new(),weed=new();
        readonly Matrix4x4[][] batches=new Matrix4x4[Meshes+32][];
        readonly int[] filled=new int[Meshes+32];
        Collider[] found=new Collider[2048];
        Task work;
        byte[] bytes;
        Texture2D texture;
        Camera eye;
        int asked,shown,fresh=400;
        bool stale;
        bool grown;
        Vector3 last;
        readonly System.Diagnostics.Stopwatch since=new();

        internal ForestYard(WorldGrid world,CampaignScenery forest,CampaignLook look)
        {
            grid=world;
            scenery=forest;
            stream=world.GetComponent<WorldStreamingController>();
            size=(int)(world.size/Step);
            corner=-world.size*.5f;
            density=look.meadow;
            tall=look.meadowHeight;
            grass.SetFloat(Range,View);
            grass.SetFloat(Meadow,1);
            weed.SetFloat(Range,WeedView);
            for(int i=0;i<Meshes;i++) meshes[i]=Clump(i%Looks*7+3,i/Looks);
            RenderPipelineManager.beginCameraRendering+=Draw;
            if(stream) stream.Mown+=Trample;
        }

        internal void Forget()
        {
            RenderPipelineManager.beginCameraRendering-=Draw;
            if(stream) stream.Mown-=Trample;
            foreach(var mesh in meshes) if(mesh) UnityEngine.Object.Destroy(mesh);
            if(texture) UnityEngine.Object.Destroy(texture);
            Shader.SetGlobalTexture(Map,Texture2D.blackTexture);
        }

        // Once per frame. The first frames ask the physics what stands where, then another thread draws paths and grass, one clearing
        // after the other and the nearest first. After that the grass is put on the ground square by square, as the viewer comes nearer.
        // Whatever is not ready when a picture opens grows before the eyes of the player, on a busy machine twenty seconds after the
        // start. So behind the loading screen, and when the eye jumps to another place, which happens in the dark, what he will see there
        // is waited for. Nobody sees a long frame then.
        // Behind the loading screen it is done in slices, too, and the screen stays until Settled.
        internal bool Settled { get; private set; }
        const long Slice=40;
        internal void Tick(Camera camera,bool ground,bool behind)
        {
            eye=camera;
            Settled=false;
            since.Restart();
            while(asked<grid.locations.Length)
            {
                if(grid.locations[asked]) later.Add(Ask(asked));
                asked++;
                if(!behind || since.ElapsedMilliseconds>=Slice) return;
            }
            found=null;
            if(!eye) return;
            var at=eye.transform.position;
            bool opens=behind || (at-last).sqrMagnitude>400;
            last=at;
            while(work!=null || later.Count>0)
            {
                if(work==null) Next(at);
                if(behind && !work.IsCompleted) return;
                if(opens && (Reaches(now,at) || Waits(at))) ((IAsyncResult)work).AsyncWaitHandle.WaitOne(20000);
                if(!ground || !work.IsCompleted) break;
                Take();
                if(behind && since.ElapsedMilliseconds>=Slice) return;
                if(!opens || !Waits(at)) break;
            }
            if(!stream || stream.vegetation<=0) { Show(at); Settled=ground; return; }
            Show(at);
            // At the start there is much to do and nothing to see yet, later a few squares per frame are enough for a runner.
            int before=fresh;
            since.Restart();
            for(int budget=opens ? int.MaxValue : fresh>0 ? 14 : 3,i=0;i<places.Count && budget>0;i++)
            {
                var p=places[i];
                if(!Reaches(p,at)) continue;
                foreach(var s in p.squares)
                    if(!s.planted && Away(s,at)<View+4) { Plant(s); fresh--; if(--budget==0) break; if(behind && since.ElapsedMilliseconds>=Slice) return; }
            }
            Settled=ground && !(work!=null && Reaches(now,at)) && !Waits(at);
            if(opens && before>fresh) Debug.Log($"{before-fresh} squares of grass at once within {since.ElapsedMilliseconds} ms");
        }

        bool Waits(Vector3 at)
        {
            foreach(var p in later) if(Reaches(p,at)) return true;
            return false;
        }

        void Next(Vector3 at)
        {
            int best=0;
            float Far(Place p) => (new Vector2(at.x,at.z)-p.middle).magnitude-p.radius;
            for(int i=1;i<later.Count;i++) if(Far(later[i])<Far(later[best])) best=i;
            now=later[best];
            later.RemoveAt(best);
            bytes??=Blank(size);
            var place=now;
            var into=bytes;
            work=Task.Run(()=>Work(place,into,size,corner,density,tall));
        }

        void Take()
        {
            if(work.IsFaulted) Debug.LogException(work.Exception);
            else { places.Add(now); stale=true; }
            work=null;
        }

        // The whole map goes to the card at once, that is not for every frame: when somebody can see a clearing that is not in it yet, and
        // when all of them are.
        void Show(Vector3 at)
        {
            if(!stale) return;
            bool all=work==null && later.Count==0,need=all;
            for(int i=shown;i<places.Count && !need;i++) need=Reaches(places[i],at);
            if(!need) return;
            stale=false;
            shown=places.Count;
            if(!texture) texture=new Texture2D(size,size,TextureFormat.RG16,false,true) {name="Forest yards",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            texture.SetPixelData(bytes,0);
            texture.Apply(false,all);
            if(all) bytes=null;
            Shader.SetGlobalTexture(Map,texture);
            Shader.SetGlobalVector(World,new Vector4(corner,corner,1f/grid.size,2));
            grown=true;
        }

        static bool Reaches(Place p,Vector3 at)
        {
            float reach=p.radius+Rim+View+4;
            return (new Vector2(at.x,at.z)-p.middle).sqrMagnitude<reach*reach;
        }

        static float Away(Square s,Vector3 at)
        {
            float x=Max(Abs(at.x-s.x-Cell*.5f)-Cell*.5f,0),z=Max(Abs(at.z-s.z-Cell*.5f)-Cell*.5f,0);
            return Sqrt(x*x+z*z);
        }

        // --- what stands there -------------------------------------------------------------------------------

        Place Ask(int i)
        {
            var poi=grid.locations[i];
            var at=poi.transform.position;
            var place=new Place {middle=Flat(at),radius=Pad(i),seed=grid.seed*31+i*7919,traffic=poi.kind switch
            {
                Kind.Sawmill or Kind.Storage => .42f, Kind.Radio or Kind.Truck => .32f, Kind.Base => .24f, Kind.Settlement => .16f, Kind.Danger => 0, _ => .2f
            }};
            if(poi.kind is Kind.Sawmill or Kind.Storage) place.lane=1.4f;
            float reach=place.radius+2;
            int n=Physics.OverlapBoxNonAlloc(at+Vector3.up*1.5f,new Vector3(reach,3,reach),found,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            for(int k=0;k<n;k++) if(Foot(found[k],out var block)) place.blocks.Add(block);
            Array.Clear(found,0,n);

            foreach(var link in poi.roadLinks)
            {
                var p=Flat(poi.transform.TransformPoint(link));
                place.links.Add(p);
                if(i<6) place.bare.Add(new Vector3(p.x,p.y,2.4f));
            }
            if(place.links.Count==0) place.links.Add(Flat(at-poi.transform.forward*place.radius));
            foreach(var door in poi.entrances)
            {
                // Those who live there wear the ground down in front of a door, and nothing may stand in the way of it.
                var p=Flat(poi.transform.TransformPoint(door));
                Goal(place,p,.5f,1.35f);
                place.free.Add(new Vector3(p.x,p.y,1.25f));
            }
            foreach(var t in poi.GetComponentsInChildren<Transform>())
            {
                var p=Flat(t.position);
                string name=t.name;
                if(name=="KitPortal") place.free.Add(new Vector3(p.x,p.y,1.9f));
                else if(name=="FireRing") Goal(place,p,.42f,1.75f);
                else if(name=="KitTruck") Goal(place,p,1.25f,2.1f);
                else if(name=="FieldGenerator" || name.StartsWith("DH_WELL")) Goal(place,p,.42f,1.4f);
                else if(name=="Woodshed") Goal(place,p,.42f,1.9f);
                else if(name=="KitAwning") Goal(place,p,.55f,2.2f);
                else if((name=="WoodenCrate" || name=="Stump" || name=="DH_TARP_TENT_0") &&
                    !Physics.Raycast(t.position+Vector3.up*1.4f,Vector3.up,6,~0,QueryTriggerInteraction.Ignore)) Goal(place,p,.34f,.9f);
            }
            foreach(var loot in poi.loot)
            {
                // What one may take has to be seen.
                var p=Flat(poi.transform.TransformPoint(loot));
                place.free.Add(new Vector3(p.x,p.y,.55f));
            }
            if(poi.kind!=Kind.Base) return place;
            Goal(place,Flat(scenery.GeneratorPosition),.45f,1.7f);
            Goal(place,Flat(scenery.CratePosition),.42f,1.1f);
            foreach(var gate in scenery.Gates)
            {
                var p=Flat(gate.position);
                Goal(place,p,1.1f,2.2f);
                place.free.Add(new Vector3(p.x,p.y,1.2f));
            }
            return place;
        }

        static void Goal(Place place,Vector2 at,float half,float bare)
        {
            place.goals.Add(new Vector3(at.x,at.y,half));
            place.bare.Add(new Vector3(at.x,at.y,bare));
        }

        static Vector2 Flat(Vector3 p) => new(p.x,p.z);

        float Height(Vector3 p)
        {
            var tile=grid.At(p);
            return tile && tile.surface ? tile.surface.SampleHeight(p)+tile.surface.transform.position.y : p.y;
        }

        // False for what hangs in the air, lies around loose or is the ground itself.
        bool Foot(Collider c,out Block b)
        {
            b=default;
            var all=c.bounds;
            if(c is TerrainCollider || all.size.x>40 || all.size.z>40) return false;
            var body=c.attachedRigidbody;
            if(body && !body.isKinematic || c.GetComponentInParent<LootItem>() || c.GetComponentInParent<CharacterController>()) return false;
            var t=c.transform;
            Vector3 centre=all.center,x=new(all.extents.x,0,0),y=new(0,all.extents.y,0),z=new(0,0,all.extents.z);
            if(c is BoxCollider box) Axes(box.center,box.size*.5f);
            else if(c is MeshCollider shape && shape.sharedMesh) Axes(shape.sharedMesh.bounds.center,shape.sharedMesh.bounds.extents);
            void Axes(Vector3 middle,Vector3 half)
            {
                centre=t.TransformPoint(middle);
                x=t.TransformVector(new Vector3(half.x,0,0));
                y=t.TransformVector(new Vector3(0,half.y,0));
                z=t.TransformVector(new Vector3(0,0,half.z));
            }
            float up=Abs(x.y)+Abs(y.y)+Abs(z.y),ground=Height(centre);
            if(centre.y-up>ground+.5f || centre.y+up<ground+.15f) return false;
            Vector2 a=Flat(x),d=Flat(y),e=Flat(z),along=a;
            if(d.sqrMagnitude>along.sqrMagnitude) along=d;
            if(e.sqrMagnitude>along.sqrMagnitude) along=e;
            along=along.sqrMagnitude>1e-6f ? along.normalized : Vector2.right;
            var across=new Vector2(-along.y,along.x);
            b.middle=Flat(centre);
            b.along=along;
            b.half=new Vector2(Abs(Vector2.Dot(a,along))+Abs(Vector2.Dot(d,along))+Abs(Vector2.Dot(e,along)),
                Abs(Vector2.Dot(a,across))+Abs(Vector2.Dot(d,across))+Abs(Vector2.Dot(e,across)));
            if(b.half.x<.12f && b.half.y<.12f && up<.2f) return false;
            // One mesh around a whole yard says nothing about its middle.
            if(c is MeshCollider && b.half.x>4 && b.half.y>4) return false;
            b.soft=t.parent && t.parent.name=="Fence" ? .28f : 0;
            return true;
        }

        // --- on the ground -----------------------------------------------------------------------------------

        // Nothing grows under a truck or a roof, and the ridge of a house is five metres up. Floors lie only a finger above the soil, Foot
        // takes them for the ground itself. So a second look goes down from the knee.
        static bool Covered(Vector3 p) =>
            Physics.Raycast(p+Vector3.up*.05f,Vector3.up,6,~0,QueryTriggerInteraction.Ignore) ||
            Physics.Raycast(p+Vector3.up*.45f,Vector3.down,out var hit,.44f,~0,QueryTriggerInteraction.Ignore) && hit.collider is not TerrainCollider;

        // What already stands there is made so small that nobody sees it: the order of the blades must not change.
        void Trample(Vector3 at)
        {
            if(!grown) return;
            foreach(var p in places)
                foreach(var s in p.squares)
                {
                    if(!s.planted || Away(s,at)>1.5f) continue;
                    Flatten(s.blades);
                    Flatten(s.weeds);
                }
            void Flatten(Matrix4x4[] plants)
            {
                for(int i=0;i<plants.Length;i++)
                {
                    float x=plants[i].m03,z=plants[i].m23;
                    if(stream.Trampled(x,z)) plants[i]=Matrix4x4.TRS(new Vector3(x,plants[i].m13,z),Quaternion.identity,Vector3.one*.0001f);
                }
            }
        }

        void Plant(Square s)
        {
            s.planted=true;
            int many=0,few=0;
            foreach(var seed in s.seeds) if(seed.kind<0) many++; else few++;
            s.blades=new Matrix4x4[many];
            s.weeds=new Matrix4x4[few];
            s.kinds=new byte[few];
            many=few=0;
            float low=float.MaxValue,high=float.MinValue;
            foreach(var seed in s.seeds)
            {
                var p=new Vector3(seed.x,0,seed.z);
                var tile=grid.At(p);
                if(!tile || !tile.surface) continue;
                var data=tile.surface.terrainData;
                var from=tile.surface.transform.position;
                float u=(p.x-from.x)/data.size.x,v=(p.z-from.z)/data.size.z;
                p.y=from.y+data.GetInterpolatedHeight(u,v);
                if(seed.close && Covered(p) || stream.Trampled(p.x,p.z)) continue;
                low=Min(low,p.y);
                high=Max(high,p.y);
                var turn=Quaternion.FromToRotation(Vector3.up,data.GetInterpolatedNormal(u,v))*Quaternion.Euler(0,seed.turn,0);
                var m=Matrix4x4.TRS(p,turn,new Vector3(seed.size,seed.height,seed.size));
                if(seed.kind<0)
                {
                    s.blades[many++]=m;
                    for(int band=0;band<s.upto.Length && band*Band<seed.limit;band++) s.upto[band]=many;
                }
                else
                {
                    s.kinds[few]=(byte)seed.kind;
                    s.weeds[few++]=m;
                }
            }
            Array.Resize(ref s.weeds,few);
            s.seeds=null;
            if(many+few==0) { low=high=0; }
            s.bounds=new Bounds(new Vector3(s.x+Cell*.5f,(low+high)*.5f+.3f,s.z+Cell*.5f),new Vector3(Cell+1.4f,high-low+1.4f,Cell+1.4f));
        }

        void Draw(ScriptableRenderContext context,Camera camera)
        {
            if(!grown || camera!=eye || !stream || !stream.litter || stream.vegetation<=0) return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            var at=camera.transform.position;
            float share=Min(stream.vegetation,1);
            foreach(var p in places)
            {
                if(!Reaches(p,at)) continue;
                foreach(var s in p.squares)
                {
                    if(!s.planted) continue;
                    float d=Away(s,at);
                    if(d>=View || !GeometryUtility.TestPlanesAABB(planes,s.bounds)) continue;
                    // One look per square is enough, every clump is turned and stretched.
                    int look=((int)(s.x*.25f)+(int)(s.z*.25f)*2&0xffff)%Looks;
                    Put(camera,look+(d<Close ? 0 : d<Middle ? Looks : Looks*2),s.blades,0,(int)(s.upto[(int)(d/Band)]*share));
                    if(d>=WeedView) continue;
                    for(int i=0;i<s.kinds.Length && i<s.weeds.Length;i++)
                        if(s.kinds[i]<stream.cover.Length) Put(camera,Meshes+s.kinds[i],s.weeds,i,1);
                }
            }
            for(int k=0;k<batches.Length;k++) Send(camera,k);
        }

        void Put(Camera camera,int kind,Matrix4x4[] from,int start,int count)
        {
            var batch=batches[kind]??=new Matrix4x4[500];
            while(count>0)
            {
                int n=Min(count,batch.Length-filled[kind]);
                Array.Copy(from,start,batch,filled[kind],n);
                filled[kind]+=n;
                start+=n;
                count-=n;
                if(filled[kind]==batch.Length) Send(camera,kind);
            }
        }

        void Send(Camera camera,int kind)
        {
            int n=filled[kind];
            if(n==0) return;
            filled[kind]=0;
            bool own=kind<Meshes;
            var rp=new RenderParams(stream.litter)
            {
                camera=camera,layer=stream.gameObject.layer,receiveShadows=true,shadowCastingMode=ShadowCastingMode.Off,
                lightProbeUsage=LightProbeUsage.Off,matProps=own ? grass : weed,
                // Known in advance, so that the engine need not walk through all places to find it out.
                worldBounds=new Bounds(camera.transform.position,Vector3.one*(View*2+Cell*3))
            };
            Graphics.RenderMeshInstanced(rp,own ? meshes[kind] : stream.cover[kind-Meshes],0,batches[kind],n);
        }

        static Mesh Clump(int seed,int tier)
        {
            var points=new List<Vector3>();
            var colors=new List<Color>();
            var index=new List<int>();
            Blades(seed,tier,points,colors,index);
            var mesh=new Mesh {name="Meadow "+tier};
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(index,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
