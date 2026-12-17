using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static DebtHunt.World.WorldGrid;
using DebtHunt.World;

namespace DebtHunt.Art
{
    internal sealed class WorldLandscape
    {
        internal const float HeightRange = 96;
        readonly WorldGrid grid;
        readonly Vector2 offset;
        readonly float scale;
        readonly float[] pads = {22,29,16,42,34,12,6};
        readonly Vector2[] locations = {
            new(-90,-345),new(-295,-70),new(-316,287),new(202,-154),
            new(323,208),new(54,352),new(-22,15)
        };
        const int Cell = 24;
        readonly Dictionary<Vector2Int,List<Segment>> roads = new();
        struct Segment { public Vector2 a, dir; public float length, y, dy, radius; }

        public WorldLandscape(WorldGrid world)
        {
            grid=world;
            scale=world.size/1000f;
            var rng=new System.Random(world.seed);
            offset=new Vector2(rng.Next(20,4000),rng.Next(20,4000));
            grid.sites=new Vector3[locations.Length];
            for(int i=0;i<locations.Length;i++)
            {
                var p=locations[i]*scale;
                grid.sites[i]=new Vector3(p.x,Raw(locations[i],out _),p.y);
            }
            var routes=new List<Route>();
            if(world.roads)
            {
                Link(Site.Base,Site.Sawmill,5);
                Link(Site.Base,Site.Settlement,5);
                Link(Site.Settlement,Site.Storage,5.5f);
                Link(Site.Sawmill,Site.Junction,4.6f);
                Link(Site.Junction,Site.Storage,4.6f);
                Link(Site.Junction,Site.Settlement,2.2f);
                Link(Site.Sawmill,Site.RadioTower,2.4f);
                Link(Site.Junction,Site.DeepForest,2.1f);
                Link(Site.DeepForest,Site.RadioTower,1.9f);
                Link(Site.DeepForest,Site.Storage,2.2f);
            }
            grid.routes=routes.ToArray();
            void Link(Site a,Site b,float width)
            {
                var line=Plan(locations[(int)a]*scale,locations[(int)b]*scale,width);
                routes.Add(new Route {from=a,to=b,width=width,points=line});
                for(int i=1;i<line.Length;i++) Index(line[i-1],line[i],width*.5f);
            }
        }

        float Noise(Vector2 p,float period) =>
            PerlinNoise(offset.x+p.x/period,offset.y+p.y/period)-.5f;

        static float Fade(float low,float high,float x) =>
            SmoothStep(0,1,InverseLerp(low,high,x));

        // One continuous height field in design coordinates including the marsh and erosion gullies.
        float Raw(Vector2 p,out float wet)
        {
            float ridge=Fade(25,310,p.y-p.x*.43f);
            float h=25 + 24*Noise(p,205)+12*Noise(p,70)+3.5f*Noise(p,27);
            h+=ridge*(12+16*Abs(Noise(p,57))+5*Noise(p,14));
            float channel=Abs(p.x-124-43*Sin(p.y*.017f)-17*Noise(p,40));
            float valley=1-Fade(3,48,channel);
            h-=valley*8;
            float basin=new Vector2((p.x-127)*.8f,p.y-67).magnitude + 26*Noise(p,65);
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
        Vector3[] Plan(Vector2 a,Vector2 b,float width)
        {
            Vector2 d=b-a, normal=new Vector2(-d.y,d.x).normalized;
            int n=CeilToInt(d.magnitude/6);
            float best=float.PositiveInfinity;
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

        internal Biome Habitat(Vector2 p,float density,out float forest,out float stone,out float cover)
        {
            float height=Sample(p,out var road,out var wet,out var shoulder);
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
            float n=Noise(q,104)+.42f*Noise(q,34)+.16f*Noise(q,9);
            float canopy=Clamp01(.52f+n+(density-1)*.3f);
            float meadow=(1-Fade(.28f,.48f,canopy))*(1-danger);
            float dense=Max(danger,Fade(.55f,.78f,canopy));
            float rock=Fade(36,51,(height-5)/(grid.relief*Min(1,scale))+Noise(q,41)*11)*(1-danger);
            float margin=clear*Fade(.8f,2.4f,shoulder);
            forest=margin*(.52f+.44f*dense)*(1-.97f*meadow)*(1-.78f*rock)*(1-.9f*industrial)*(1-.94f*wet);
            stone=margin*(.024f+.4f*rock)*(1-.74f*wet);
            cover=clear*(1-road)*Fade(.05f,.9f,shoulder)*(1-.72f*industrial)*(1-.54f*rock)*
                (1.65f+meadow+.35f*wet)*Fade(-.4f,.08f,Noise(q,6));
            return industrial>.48f ? Biome.IndustrialArea : wet>.34f ? Biome.Wetlands :
                rock>.48f ? Biome.RockyHills : meadow>.5f ? Biome.Meadow :
                dense>.44f ? Biome.DenseForest : Biome.PineForest;
        }

        internal float Sample(Vector2 point,out float dirt,out float mud) => Sample(point,out dirt,out mud,out _);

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
            mud=Clamp01(wet*(.81f+Noise(point,9)*.6f))*(1-dirt);
            return weight>0 ? Lerp(h,bed/weight,influence) : h;
        }
    }
}
