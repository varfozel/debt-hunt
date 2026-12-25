using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static DebtHunt.World.WorldGrid;
using static DebtHunt.World.WorldRecipe;

namespace DebtHunt.World
{
    public sealed partial class WorldLandscape
    {
        internal const float HeightRange = 96;
        readonly WorldGrid grid;
        readonly Vector2 offset;
        readonly float scale;
        readonly float[] pads = {22,29,16,42,34,12,6};
        readonly Vector2[] locations=new Vector2[7];
        readonly Vector2 marsh,biomeOffset;
        readonly float ridgeAngle;
        public float Radius(Site site) => pads[(int)site]*scale;
        const int Cell = 24;
        readonly Dictionary<Vector2Int,List<Segment>> roads = new();
        struct Segment { public Vector2 a, dir; public float length, y, dy, radius; }

        public WorldLandscape(WorldGrid world)
        {
            grid=world;
            grid.roadside=null;
            grid.roadsideLinks=null;
            scale=world.size/1000f;
            var rng=new System.Random(grid.recipe.Stream(Domain.Terrain));
            offset=new Vector2(rng.Next(20,4000),rng.Next(20,4000));
            ridgeAngle=(float)rng.NextDouble()*2*PI;
            rng=new System.Random(grid.recipe.Stream(Domain.Water));
            marsh=new Vector2(rng.Next(-255,256),rng.Next(-255,256));
            rng=new System.Random(grid.recipe.Stream(Domain.Biomes));
            biomeOffset=new Vector2(rng.Next(20,4000),rng.Next(20,4000));
            for(int i=0;i<pads.Length;i++) pads[i]/=scale;
            grid.sites=new Vector3[locations.Length];
            for(int attempt=0;attempt<12;attempt++)
            {
                if(!Place(attempt)) continue;
                if(!grid.roads) { grid.routes=System.Array.Empty<Route>(); grid.roadside=System.Array.Empty<Vector3>(); return; }
                if(Connect(attempt)) { Roadside(); return; }
            }
            throw new System.InvalidOperationException($"No accessible layout for seed {grid.seed}");
        }

        float Canopy(Vector2 p)
        {
            p+=biomeOffset;
            return Clamp01(.52f+Noise(p,104)+.42f*Noise(p,34)+.16f*Noise(p,9)+(grid.recipe.biomes-1)*.3f);
        }

        float Basin(Vector2 p) => new Vector2((p.x-marsh.x)*.8f,p.y-marsh.y).magnitude;

        bool Place(int attempt)
        {
            for(int i=0;i<locations.Length;i++)
            {
                var rng=new System.Random(grid.recipe.Stream(Domain.Sites,i,attempt));
                var site=(Site)i;
                float best=float.PositiveInfinity;
                float radius=pads[i];
                for(int k=0;k<180;k++)
                {
                    var p=new Vector2(rng.Next(-410,411),rng.Next(-410,411));
                    if(Basin(p)<114+radius || Max(Abs(p.x),Abs(p.y))+radius>455) continue;
                    float travel=Vector2.Distance(p,locations[0]);
                    if(i>0 && travel<(site==Site.DeepForest?510:site==Site.RadioTower?375:180)) continue;
                    bool blocked=false;
                    for(int j=0;j<i;j++)
                        if(Vector2.Distance(p,locations[j])<Max(132,radius+pads[j]+35/scale)) blocked=true;
                    if(blocked) continue;
                    float height=Raw(p,out _),slope=0;
                    for(int d=0;d<8;d++)
                    {
                        var edge=p+new Vector2(Cos(d*PI/4),Sin(d*PI/4))*radius;
                        slope=Max(slope,Abs(Raw(edge,out _)-height)/(radius*scale));
                    }
                    if(slope>.48f) continue;
                    float biome=Canopy(p);
                    float cost=slope*4+(float)rng.NextDouble()*.34f;
                    if(site==Site.Base) cost+=Abs(p.magnitude-325)/170+biome*.5f;
                    if(site==Site.Junction) cost+=p.magnitude/180;
                    if(site==Site.RadioTower) cost-=height*.044f;
                    if(site==Site.DeepForest || site==Site.Sawmill) cost-=biome;
                    if(site==Site.Settlement || site==Site.Storage) cost+=biome*.65f;
                    if(site==Site.Sawmill) cost+=Abs(travel-270)/240;
                    if(cost>=best) continue;
                    best=cost;
                    locations[i]=p;
                    grid.sites[i]=new Vector3(p.x*scale,height,p.y*scale);
                }
                if(float.IsInfinity(best)) return false;
            }
            return true;
        }

        // Cheapest accessible spanning tree first, then short alternate paths.
        bool Connect(int attempt)
        {
            var links=new List<(float cost,int a,int b,Route route)>();
            for(int a=0;a<locations.Length;a++)
            for(int b=a+1;b<locations.Length;b++)
            {
                float width=b==(int)Site.DeepForest || a==(int)Site.DeepForest ? 2.2f : 5;
                var path=Plan(a,b,width,out float cost);
                if(path==null) continue;
                var rng=new System.Random(grid.recipe.Stream(Domain.Roads,a,b,attempt));
                links.Add((cost*(.88f+.24f*(float)rng.NextDouble()),a,b,
                    new Route {from=(Site)a,to=(Site)b,width=width,points=path}));
            }
            links.Sort((x,y)=>x.cost!=y.cost ? x.cost.CompareTo(y.cost) : (x.a*10+x.b).CompareTo(y.a*10+y.b));
            var sets=new int[locations.Length];
            for(int i=0;i<sets.Length;i++) sets[i]=i;
            var routes=new List<Route>();
            var extras=new List<Route>();
            foreach(var edge in links)
            {
                int from=sets[edge.a],to=sets[edge.b];
                if(from==to) { extras.Add(edge.route); continue; }
                for(int i=0;i<sets.Length;i++) if(sets[i]==to) sets[i]=from;
                routes.Add(edge.route);
            }
            if(routes.Count!=locations.Length-1) return false;
            foreach(var trail in extras)
            {
                if(routes.Count>=10) break;
                var route=trail;
                route.width=2.2f;
                routes.Add(route);
            }
            roads.Clear();
            foreach(var route in routes)
                for(int i=1;i<route.points.Length;i++) Index(route.points[i-1],route.points[i],route.width*.5f);
            grid.routes=routes.ToArray();
            if(Traversable()) return true;
            roads.Clear();
            return false;
        }

        bool Traversable()
        {
            foreach(var route in grid.routes)
            {
                float previous=route.points[0].y;
                for(int i=1;i<route.points.Length;i++)
                {
                    var a=route.points[i-1];
                    var b=route.points[i];
                    float step=new Vector2(b.x-a.x,b.z-a.z).magnitude/6;
                    for(int j=1;j<=6;j++)
                    {
                        var p=Vector3.Lerp(a,b,j/6f);
                        float h=Sample(new Vector2(p.x,p.z),out _,out var wet);
                        if(wet>0 || Abs(h-previous)>.58f*step) return false;
                        previous=h;
                    }
                }
            }
            return true;
        }

        float Noise(Vector2 p,float period) =>
            PerlinNoise(offset.x+p.x/period,offset.y+p.y/period)-.5f;

        // The map ends in a bank too steep to climb, so nobody needs an invisible wall. Its foot wanders between 10 and 18 m
        // from the edge, roads and places end before it. Both noises run along the edge only: a ledge would be a way up.
        public float Bank(Vector2 p)
        {
            float half=grid.size*.5f,x=Abs(p.x),y=Abs(p.y),edge=half-Max(x,y);
            if(edge>19) return 0;
            var q=x>y ? new Vector2(Sign(p.x)*half,p.y) : new Vector2(p.x,Sign(p.y)*half);
            return Clamp01((14+6*Noise(q,41)+2*Noise(q,9)-edge)/6)*(17+6*Noise(q,67));
        }

        static float Fade(float low,float high,float x) =>
            SmoothStep(0,1,InverseLerp(low,high,x));

        // One continuous height field in design coordinates including the marsh and erosion gullies.
        float Raw(Vector2 p,out float wet)
        {
            float ridge=Fade(25,310,p.y*Cos(ridgeAngle)-p.x*Sin(ridgeAngle));
            float h=25 + 24*Noise(p,205)+12*Noise(p,70)+3.5f*Noise(p,27);
            h+=ridge*(12+16*Abs(Noise(p,57))+5*Noise(p,14));
            float channel=Abs(p.x-marsh.x-43*Sin(p.y*.017f)-17*Noise(p,40));
            float valley=1-Fade(3,48,channel);
            h-=valley*8;
            float basin=Basin(p) + 26*Noise(p,65);
            wet=1-Fade(43,97,basin);
            h=Lerp(h,12+Noise(p,38)*1.2f,1-Fade(47,154,basin));
            float rim=Max(Abs(p.x),Abs(p.y))+36*Noise(p,96);
            h+=Fade(401,528,rim)*(17+16*Noise(p,80));
            return 5 + Max(1,h)*grid.relief*Min(1,scale);
        }

        float Land(Vector2 p,out float wet)
        {
            float h=Raw(p/scale,out wet);
            for(int i=0;i<locations.Length;i++)
            {
                var delta=p-locations[i]*scale;
                float radius=pads[i]*scale;
                if(delta.sqrMagnitude>radius*radius*4) continue;
                float t=Fade(radius,radius*2,delta.magnitude);
                h=Lerp(grid.sites[i].y,h,t);
                wet*=t;
            }
            return h;
        }

        // Compare curved corridors by length, climbing cost, excessive grades and wet ground.
        Vector3[] Plan(int start,int end,float width,out float best)
        {
            Vector2 a=locations[start]*scale,b=locations[end]*scale;
            var direction=(b-a).normalized;
            a+=direction*(pads[start]*scale-2);
            b-=direction*(pads[end]*scale-2);
            Vector2 d=b-a, normal=new Vector2(-d.y,d.x).normalized;
            int n=CeilToInt(d.magnitude/6);
            best=float.PositiveInfinity;
            Vector3[] path=null;
            for(int bend=-4;bend<=4;bend++)
            for(int s=-2;s<=2;s++)
            {
                var trial=new Vector3[n+1];
                float cost=0;
                for(int i=0;i<=n;i++)
                {
                    float t=i/(float)n;
                    var p=a+d*t+normal*(d.magnitude*(.05f*bend*Sin(PI*t)+.034f*s*Sin(2*PI*t)));
                    var q=p/scale;
                    if(Basin(q)<113+6/scale || Max(Abs(q.x),Abs(q.y))>475) { cost=float.PositiveInfinity; break; }
                    for(int j=0;j<locations.Length;j++)
                        if(j!=start && j!=end && Vector2.Distance(q,locations[j])<pads[j]+9/scale)
                            cost=float.PositiveInfinity;
                    if(float.IsInfinity(cost)) break;
                    float h=Land(p,out float wet);
                    trial[i]=new Vector3(p.x,h,p.y);
                    if(i==0) continue;
                    var step=trial[i]-trial[i-1];
                    float grade=Abs(step.y)/step.magnitude;
                    float excess=Max(0,grade-(width>=4?.09f:.16f));
                    cost+=step.magnitude*(1+wet*4+grade*grade*6+excess*excess*65);
                }
                if(cost<best) { best=cost; path=trial; }
            }
            if(path==null) return null;
            // Ease sharp vertical changes without moving the shared endpoints.
            var smooth=(Vector3[])path.Clone();
            for(int k=0;k<(width>=4?12:5);k++)
            {
                for(int i=1;i<n;i++) smooth[i]=(path[i-1]+2*path[i]+path[i+1])*.25f;
                (path,smooth)=(smooth,path);
            }
            return path;
        }

        static Vector2Int Key(Vector2 p) => Vector2Int.FloorToInt(p/Cell);

        void Index(Vector3 start,Vector3 end,float radius)
        {
            var a=new Vector2(start.x,start.z);
            var b=new Vector2(end.x,end.z);
            var margin=Vector2.one*(radius+12);
            var min=Key(Vector2.Min(a,b)-margin);
            var max=Key(Vector2.Max(a,b)+margin);
            var segment=new Segment {a=a,dir=(b-a).normalized,length=(b-a).magnitude,
                radius=radius,y=start.y,dy=end.y-start.y};
            for(int z=min.y;z<=max.y;z++)
            for(int x=min.x;x<=max.x;x++)
            {
                var key=new Vector2Int(x,z);
                if(!roads.TryGetValue(key,out var bucket)) roads[key]=bucket=new List<Segment>();
                bucket.Add(segment);
            }
        }

        internal Biome Habitat(Vector2 p,out float forest,out float stone,out float cover)
        {
            float bank=Bank(p),height=Sample(p,out var road,out var wet,out var shoulder)-bank;
            var q=p/scale;
            float clear=1,industrial=0,danger=0;
            for(int i=0;i<locations.Length;i++)
            {
                float d=Vector2.Distance(q,locations[i]);
                clear=Min(clear,Fade(pads[i]+1,pads[i]+12,d));
                if(i==(int)Site.DeepForest) danger=1-Fade(45,145,d);
                if(i==(int)Site.Sawmill || i==(int)Site.Storage || i==(int)Site.RadioTower)
                    industrial=Max(industrial,1-Fade(pads[i]+10,pads[i]+56,d+Noise(q,26)*16));
            }
            float canopy=Canopy(q);
            float meadow=(1-Fade(.28f,.48f,canopy))*(1-danger);
            float dense=Max(danger,Fade(.55f,.78f,canopy));
            float rock=Fade(36,51,(height-5)/(grid.relief*Min(1,scale))+Noise(q,41)*11)*(1-danger);
            foreach(var stop in grid.roadside)
                clear=Min(clear,Fade(6,9,Vector2.Distance(p,new Vector2(stop.x,stop.z))));
            float margin=clear*Fade(.8f,2.4f,shoulder);
            forest=margin*(.52f+.44f*dense)*(1-.97f*meadow)*(1-.78f*rock)*(1-.9f*industrial)*(1-.94f*wet);
            stone=margin*(.024f+.4f*rock)*(1-.74f*wet);
            cover=clear*(1-Clamp01(bank))*(1-road)*Fade(.05f,.9f,shoulder)*(1-.72f*industrial)*(1-.54f*rock)*
                (1.65f+meadow+.35f*wet)*Fade(-.4f,.08f,Noise(q,6));
            return industrial>.48f ? Biome.IndustrialArea : wet>.34f ? Biome.Wetlands :
                rock>.48f ? Biome.RockyHills : meadow>.5f ? Biome.Meadow :
                dense>.44f ? Biome.DenseForest : Biome.PineForest;
        }

        public float Sample(Vector2 point,out float dirt,out float mud) => Sample(point,out dirt,out mud,out _);

        float Sample(Vector2 point,out float dirt,out float mud,out float shoulder)
        {
            shoulder=12;
            float h=Land(point,out float wet);
            float bed=0,weight=0,influence=0;
            dirt=0;
            if(roads.TryGetValue(Key(point),out var bucket))
            {
                float rough=Noise(point,5)*.54f;
                foreach(var seg in bucket)
                {
                    var delta=point-seg.a;
                    float along=Clamp(Vector2.Dot(delta,seg.dir),0,seg.length);
                    float edge=(delta-seg.dir*along).magnitude-seg.radius;
                    shoulder=Min(shoulder,edge);
                    if(edge>12) continue;
                    float f=1-Fade(0,seg.radius>2?12:7,edge);
                    float w=f*f/(1+Max(0,edge)*Max(0,edge));
                    bed+=w*(seg.y+seg.dy*along/seg.length);
                    weight+=w;
                    influence=Max(influence,f);
                    dirt=Max(dirt,1-Fade(-.45f,.68f,edge+rough));
                }
            }
            if(weight>0)
                for(int i=0;i<locations.Length;i++)
                {
                    float edge=Vector2.Distance(point,locations[i]*scale)-pads[i]*scale;
                    dirt*=Fade(-2,0,edge);
                    influence*=Fade(0,5,edge);
                }
            if(grid.roadside!=null)
                foreach(var stop in grid.roadside)
                {
                    var delta=point-new Vector2(stop.x,stop.z);
                    if(delta.sqrMagnitude<100) h=Lerp(stop.y,h,Fade(6,10,delta.magnitude));
                }
            mud=Clamp01(wet*(.81f+Noise(point,9)*.6f))*(1-dirt);
            return (weight>0 ? Lerp(h,bed/weight,influence) : h)+Bank(point);
        }
    }
}
