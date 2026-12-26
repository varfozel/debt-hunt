using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DebtHunt.World
{
    // Paths, bare earth and grass of the clearings in plain numbers. ForestYard says what stands where and lets another thread work
    // it out, so nothing in here may touch the engine.
    internal static class YardPlan
    {
        internal const float Step=.5f;      // metres per texel of the map
        internal const float Far=3;         // whatever stands further away leaves no trace on the ground
        internal const float Rim=12;        // the forest's own plants begin at the edge of a clearing and are all there after so many metres
        internal const float Cell=4,Band=4; // the grass is kept in squares of four metres
        internal const float View=40;       // nothing of it is left at this distance, most is gone earlier, see Litter.shader
        internal const float WeedView=28;   // ferns, sedge and stones end here
        const int Row=8;
        // The clearings of WorldLandscape in the order of its sites, the last one is a stop beside a road.
        static readonly float[] pads={22,29,16,42,34,12,6};
        internal static float Pad(int place) => pads[Min(place,6)];

        // A thing on the ground as a turned rectangle. soft keeps a wire fence from looking like a wall.
        internal struct Block { public Vector2 middle,along,half; public float soft; }

        internal sealed class Square
        {
            internal float x,z;
            internal Seed[] seeds;          // the ones that stay longest first
            internal readonly int[] upto=new int[(int)(View/Band)+1];
            internal Matrix4x4[] blades,weeds;
            internal byte[] kinds;
            internal Bounds bounds;
            internal bool planted;
        }
        internal struct Seed { public float x,z,turn,size,height,limit; public int kind; public bool close; }

        internal sealed class Place
        {
            internal Vector2 middle;
            internal float radius,traffic,lane=.8f;         // lane is half the width of what goes on where a road ends
            internal int seed;
            internal readonly List<Block> blocks=new();
            internal readonly List<Vector2> links=new();
            internal readonly List<Vector3> goals=new();    // x, z, half the width of the path that leads there
            internal readonly List<Vector3> bare=new();     // x, z, radius of the earth that is trodden bare
            internal readonly List<Vector3> free=new();     // x, z, radius in which nothing grows
            // From here on the work of the other thread.
            internal int x,z,side;                          // its square in the map
            internal float[] near,worn;
            internal bool[] shut;
            internal Square[] squares;
        }

        // The map of the clearings before anything is drawn into it.
        internal static byte[] Blank(int size)
        {
            var bytes=new byte[size*size*2];
            for(int i=0;i<bytes.Length;i+=2) bytes[i]=255;
            return bytes;
        }

        internal static void Work(List<Place> some,byte[] bytes,int size,float corner,float density,float tall)
        {
            foreach(var p in some)
            {
                float reach=p.radius+Rim+2;
                int n=p.side=(int)(reach*2/Step);
                p.x=(int)((p.middle.x-corner-reach)/Step);
                p.z=(int)((p.middle.y-corner-reach)/Step);
                p.near=new float[n*n];
                p.worn=new float[n*n];
                p.shut=new bool[n*n];
                Array.Fill(p.near,Far);
                foreach(var b in p.blocks) Stand(p,corner,b);
                Walk(p,corner);
                foreach(var c in p.bare) Tread(p,corner,c,c,c.z,1);
                for(int j=0;j<n;j++)
                    for(int i=0;i<n;i++)
                    {
                        int k=j*n+i;
                        // Where many people work there is little grass left anywhere, least of all in the middle.
                        float away=(Point(p,corner,i,j)-p.middle).magnitude/p.radius;
                        p.worn[k]=Max(p.worn[k],p.traffic*(1-Fade(.45f,1.05f,away)));
                        int x=p.x+i,z=p.z+j;
                        if(x<0 || z<0 || x>=size || z>=size) continue;
                        int at=(z*size+x)*2;
                        bytes[at]=Math.Min(bytes[at],Byte(p.near[k]/Far));
                        bytes[at+1]=Math.Max(bytes[at+1],Byte(p.worn[k]));
                    }
                Sow(p,corner,density,tall);
                p.near=p.worn=null;
                p.shut=null;
            }
        }

        static byte Byte(float v) => (byte)(Clamp01(v)*255+.5f);
        internal static float Fade(float from,float to,float v)
        {
            v=Clamp01((v-from)/(to-from));
            return v*v*(3-2*v);
        }

        static uint Hash(int x,int z)
        {
            uint h=(uint)x*374761393u+(uint)z*668265263u;
            h=(h^h>>13)*1274126177u;
            return h^h>>16;
        }

        // Smooth hills between 0 and 1, one per unit.
        internal static float Noise(float x,float z)
        {
            int i=FloorToInt(x),j=FloorToInt(z);
            float u=x-i,v=z-j;
            u=u*u*(3-2*u); v=v*v*(3-2*v);
            float H(int a,int b) => (Hash(a,b)&0xffff)/65535f;
            return Lerp(Lerp(H(i,j),H(i+1,j),u),Lerp(H(i,j+1),H(i+1,j+1),u),v);
        }

        static Vector2 Point(Place p,float corner,int i,int j) => new(corner+(p.x+i+.5f)*Step,corner+(p.z+j+.5f)*Step);

        static float Read(Place p,float corner,float[] map,float x,float z)
        {
            float u=(x-corner)/Step-.5f-p.x,v=(z-corner)/Step-.5f-p.z;
            int n=p.side,i=Math.Min(Math.Max((int)u,0),n-2),j=Math.Min(Math.Max((int)v,0),n-2);
            u=Clamp01(u-i); v=Clamp01(v-j);
            return Lerp(Lerp(map[j*n+i],map[j*n+i+1],u),Lerp(map[(j+1)*n+i],map[(j+1)*n+i+1],u),v);
        }

        static void Window(Place p,float corner,Vector2 low,Vector2 high,float margin,out int i0,out int i1,out int j0,out int j1)
        {
            i0=Math.Max(0,(int)((low.x-margin-corner)/Step)-p.x);
            i1=Math.Min(p.side-1,(int)((high.x+margin-corner)/Step)-p.x);
            j0=Math.Max(0,(int)((low.y-margin-corner)/Step)-p.z);
            j1=Math.Min(p.side-1,(int)((high.y+margin-corner)/Step)-p.z);
        }

        static void Stand(Place p,float corner,Block b)
        {
            var across=new Vector2(-b.along.y,b.along.x);
            var wide=new Vector2(Abs(b.along.x)*b.half.x+Abs(across.x)*b.half.y,Abs(b.along.y)*b.half.x+Abs(across.y)*b.half.y);
            Window(p,corner,b.middle-wide,b.middle+wide,Far,out int i0,out int i1,out int j0,out int j1);
            for(int j=j0;j<=j1;j++)
                for(int i=i0;i<=i1;i++)
                {
                    var q=Point(p,corner,i,j)-b.middle;
                    float u=Max(Abs(Vector2.Dot(q,b.along))-b.half.x,0),v=Max(Abs(Vector2.Dot(q,across))-b.half.y,0);
                    float d=Sqrt(u*u+v*v);
                    int k=j*p.side+i;
                    // Wide enough that no way slips through a thin wall between two texels.
                    if(d<.4f) p.shut[k]=true;
                    if(d+b.soft<p.near[k]) p.near[k]=d+b.soft;
                }
        }

        // Bare within half of the width, then less and less.
        static void Tread(Place p,float corner,Vector2 a,Vector2 b,float half,float strength)
        {
            float soft=half*.8f+.45f,reach=half*.5f+soft;
            Window(p,corner,Vector2.Min(a,b),Vector2.Max(a,b),reach,out int i0,out int i1,out int j0,out int j1);
            var way=b-a;
            float length=way.sqrMagnitude;
            for(int j=j0;j<=j1;j++)
                for(int i=i0;i<=i1;i++)
                {
                    var q=Point(p,corner,i,j)-a;
                    float t=length>1e-6f ? Clamp01(Vector2.Dot(q,way)/length) : 0;
                    float v=strength*Clamp01(1-((q-way*t).magnitude-half*.5f)/soft);
                    int k=j*p.side+i;
                    if(v>p.worn[k]) p.worn[k]=v;
                }
        }

        // Everybody takes the way that costs least, and a trodden way costs less than high grass. So the paths join like real ones.
        static void Walk(Place p,float corner)
        {
            int n=p.side;
            var price=new float[n*n];
            var cost=new float[n*n];
            for(int j=0;j<n;j++)
                for(int i=0;i<n;i++)
                {
                    int k=j*n+i;
                    var q=Point(p,corner,i,j);
                    // Nobody walks along the edge of the map, the slope needs a neighbour on every side.
                    bool out_=p.shut[k] || i==0 || j==0 || i==n-1 || j==n-1;
                    price[k]=out_ ? -1 : 1+.8f*Noise(q.x*.17f+3,q.y*.17f+11)+Max(0,1.15f-p.near[k])*2.6f;
                }
            int start=Free(p,corner,price,p.links[0]);
            if(start<0) return;
            Array.Fill(cost,float.PositiveInfinity);
            cost[start]=0;
            var goals=new List<Vector3>(p.goals);
            for(int i=1;i<p.links.Count;i++) goals.Add(new Vector3(p.links[i].x,p.links[i].y,p.lane));
            goals.Sort((a,b)=>((Vector2)a-p.links[0]).sqrMagnitude.CompareTo(((Vector2)b-p.links[0]).sqrMagnitude));
            var way=new List<Vector2>();
            foreach(var goal in goals)
            {
                int end=Free(p,corner,price,goal);
                if(end<0) continue;
                Spread(price,cost,n);
                if(float.IsInfinity(cost[end])) continue;
                Descend(p,corner,price,cost,end,way);
                // Real feet cut corners, but not through a wall.
                for(int pass=0;pass<16;pass++)
                    for(int i=1;i<way.Count-1;i++)
                    {
                        var q=(way[i-1]+2*way[i]+way[i+1])*.25f;
                        if(Read(p,corner,p.near,q.x,q.y)>=Min(.7f,Read(p,corner,p.near,way[i].x,way[i].y))) way[i]=q;
                    }
                for(int i=1;i<way.Count;i++)
                    Tread(p,corner,way[i-1],way[i],goal.z*Lerp(.75f,1.3f,Noise(way[i].x*.35f,way[i].y*.35f)),.97f);
            }
        }

        // Downhill from the goal to the start, in any direction and not only in the eight of the grid.
        static void Descend(Place p,float corner,float[] price,float[] cost,int from,List<Vector2> way)
        {
            int n=p.side;
            float x=from%n,z=from/n;
            way.Clear();
            for(int guard=0;guard<n*16;guard++)
            {
                int i=(int)(x+.5f),j=(int)(z+.5f),k=j*n+i;
                if((guard&1)==0) way.Add(new Vector2(corner+(p.x+x+.5f)*Step,corner+(p.z+z+.5f)*Step));
                price[k]=Min(price[k],.72f);
                if(cost[k]<=0) return;
                float Fall(int low,int high) => cost[low]<cost[high] ? Min(cost[low]-cost[k],0) : Max(cost[k]-cost[high],0);
                float u=Fall(k-1,k+1),v=Fall(k-n,k+n),l=Sqrt(u*u+v*v);
                if(l>1e-6f)
                {
                    u=x+u/l*.5f; v=z+v/l*.5f;
                    int to=(int)(v+.5f)*n+(int)(u+.5f);
                    if(to==k || cost[to]<cost[k]) { x=u; z=v; continue; }
                }
                // Beside a wall the slope says nothing. The lowest neighbour does.
                int best=k;
                for(int b=-1;b<=1;b++) for(int a=-1;a<=1;a++) if(cost[k+b*n+a]<cost[best]) best=k+b*n+a;
                if(best==k) return;
                x=best%n; z=best/n;
            }
        }

        // The nearest place where one can stand.
        static int Free(Place p,float corner,float[] price,Vector2 at)
        {
            int n=p.side,x=(int)((at.x-corner)/Step)-p.x,z=(int)((at.y-corner)/Step)-p.z,best=-1,least=int.MaxValue;
            for(int j=-9;j<=9;j++)
                for(int i=-9;i<=9;i++)
                {
                    int a=x+i,b=z+j;
                    if(a<0 || b<0 || a>=n || b>=n || price[b*n+a]<0 || i*i+j*j>=least) continue;
                    least=i*i+j*j;
                    best=b*n+a;
                }
            return best;
        }

        // What it costs to get to every place, like the front of a wave. Sweeps from the four corners until no way gets cheaper.
        // The next goal goes on from the costs of the last one, for prices only fall.
        static void Spread(float[] price,float[] cost,int n)
        {
            for(bool again=true;again;)
            {
                again=false;
                for(int sweep=0;sweep<4;sweep++)
                    for(int b=1;b<n-1;b++)
                        for(int a=1;a<n-1;a++)
                        {
                            int k=((sweep&2)==0 ? b : n-1-b)*n+((sweep&1)==0 ? a : n-1-a);
                            float f=price[k];
                            if(f<0) continue;
                            float u=cost[k-1],v=cost[k-n];
                            if(cost[k+1]<u) u=cost[k+1];
                            if(cost[k+n]<v) v=cost[k+n];
                            float low=u<v ? u : v,high=u<v ? v : u;
                            if(low>=cost[k]) continue;
                            float c=high-low>=f ? low+f : (low+high+(float)Math.Sqrt(2*f*f-(high-low)*(high-low)))*.5f;
                            if(c>=cost[k]-1e-3f) continue;
                            cost[k]=c;
                            again=true;
                        }
            }
        }

        // The number after which a clump leaves, as DhHash and Litter.shader work it out from its place.
        internal static float Limit(float x,float z,float range)
        {
            float a=x*13.7f*.1031f,b=z*13.7f*.1031f;
            a-=Floor(a); b-=Floor(b);
            float add=a*(b+33.33f)+b*(a+33.33f)+a*(a+33.33f);
            float u=a+add,v=b+add,w=a+add;
            float chance=(u+v)*w;
            chance-=Floor(chance);
            return (Lerp(.42f,.86f,Sqrt(chance))+.15f)*range;
        }

        static void Sow(Place p,float corner,float density,float tall)
        {
            var dice=new System.Random(p.seed);
            float R() => (float)dice.NextDouble();
            var squares=new List<Square>();
            var seeds=new List<Seed>();
            float reach=p.radius+Rim;
            for(float z=p.middle.y-reach;z<p.middle.y+reach;z+=Cell)
                for(float x=p.middle.x-reach;x<p.middle.x+reach;x+=Cell)
                {
                    seeds.Clear();
                    for(int k=0;k<Row*Row;k++)
                    {
                        // Every place asks for the same numbers, so one clump more or less moves no other.
                        float px=x+(k%Row+R())*Cell/Row,pz=z+(k/Row+R())*Cell/Row,chance=R(),tone=R(),grow=R(),turn=R()*360,other=R();
                        float away=(new Vector2(px,pz)-p.middle).magnitude;
                        if(away>=reach) continue;
                        float near=Read(p,corner,p.near,px,pz),worn=Read(p,corner,p.worn,px,pz);
                        if(near<.07f) continue;
                        bool free=true;
                        foreach(var f in p.free) if((px-f.x)*(px-f.x)+(pz-f.y)*(pz-f.y)<f.z*f.z) { free=false; break; }
                        if(!free) continue;
                        float edge=Fade(p.radius*.5f,p.radius+1,away),wall=1-Fade(.25f,.95f,near);
                        float patch=Noise(px*.41f,pz*.41f),broad=Noise(px*.085f+40,pz*.085f+7);
                        float open=1-Fade(.24f,.60f,worn+(patch-.5f)*.28f);
                        float dense=(open*(.62f+.26f*patch+.24f*broad+.30f*edge)+wall*.4f*open)*(1-Fade(p.radius+1,reach,away))*density;
                        var s=new Seed {x=px,z=pz,turn=turn,close=near<2.9f,size=Lerp(.82f,1.25f,tone),kind=-1};
                        if(chance>=dense)
                        {
                            // Gravel and dead leaves on bare earth.
                            if(worn<.3f || other>.045f) continue;
                            s.kind=other<.028f ? 5 : 7;
                            s.size=s.height=.4f+.6f*grow;
                        }
                        else if(other<.006f+.030f*edge+.06f*wall)
                        {
                            // Ferns, dry stalks and sedge where no scythe gets to.
                            s.kind=tone<.30f ? 3 : tone<.45f ? 4 : tone<.75f ? 16 : 10;
                            s.size=s.height=Lerp(.55f,1.05f,grow);
                        }
                        else
                            s.height=Clamp((.12f+.15f*broad+.09f*patch+.21f*edge+.17f*wall-.20f*worn)*Lerp(.72f,1.34f,grow),.05f,.62f)*tall;
                        s.limit=Limit(px,pz,s.kind<0 ? View : WeedView);
                        seeds.Add(s);
                    }
                    if(seeds.Count==0) continue;
                    seeds.Sort((a,b)=>b.limit.CompareTo(a.limit));
                    squares.Add(new Square {x=x,z=z,seeds=seeds.ToArray()});
                }
            p.squares=squares.ToArray();
        }

        // Nine tufts on a good square metre, one metre high. Further away the picture makes do with the first blades of the same tufts,
        // wider and without a bend.
        const int Tufts=9;
        static readonly int[] share={48,22,11};
        internal static void Blades(int seed,int tier,List<Vector3> points,List<Color> colors,List<int> index)
        {
            var dice=new System.Random(seed);
            float R() => (float)dice.NextDouble();
            for(int i=0;i<share[0];i++)
            {
                // A sunflower has no rows, and every tuft has its first blade before one gets a second.
                int tuft=i%Tufts;
                float ring=.6f*Sqrt((tuft+.5f)/Tufts),around=tuft*2.39996f+seed,lean=R()*PI*2,far=.015f+.055f*R();
                float type=R(),height=Lerp(.45f,1,R()),bend=Lerp(.06f,.27f,R()),wide=Lerp(.0050f,.0088f,R()),face=lean+PI*.5f+(R()-.5f)*1.2f;
                Color root,middle,tip;
                if(type<.58f) { root=new Color(.052f,.053f,.021f); middle=new Color(.108f,.106f,.040f); tip=new Color(.180f,.162f,.066f); }
                else if(type<.87f) { root=new Color(.088f,.069f,.032f); middle=new Color(.205f,.158f,.073f); tip=new Color(.310f,.236f,.118f); height*=1.12f; wide*=.8f; }
                else { root=new Color(.050f,.036f,.019f); middle=new Color(.112f,.078f,.039f); tip=new Color(.168f,.116f,.060f); height*=.72f; bend*=1.6f; }
                float tone=Lerp(.80f,1.20f,R());
                root*=tone; middle*=tone; tip*=tone;
                root.a=0; middle.a=.45f; tip.a=1.1f;
                if(i>=share[tier]) continue;
                var foot=new Vector3(Cos(around)*ring+Cos(lean)*far,-.04f,Sin(around)*ring+Sin(lean)*far);
                var side=new Vector3(Cos(face),0,Sin(face))*(wide*(tier==0 ? 1 : tier==1 ? 2.2f : 4));
                var over=new Vector3(Cos(lean),0,Sin(lean))*bend;
                int start=points.Count;
                points.Add(foot-side); points.Add(foot+side);
                colors.Add(root); colors.Add(root);
                if(tier>0)
                {
                    // A triangle shows more of its foot than of its tip, so the tip makes up for the middle that is not there.
                    var top=Color.Lerp(middle,tip,.7f)*1.1f;
                    top.a=1;
                    points.Add(foot+over+Vector3.up*height);
                    colors.Add(top);
                    index.Add(start); index.Add(start+2); index.Add(start+1);
                    continue;
                }
                var knee=foot+over*.32f+Vector3.up*(height*.56f);
                points.Add(knee-side*.82f); points.Add(knee+side*.82f); points.Add(foot+over+Vector3.up*height);
                colors.Add(middle); colors.Add(middle); colors.Add(tip);
                index.Add(start); index.Add(start+2); index.Add(start+1);
                index.Add(start+1); index.Add(start+2); index.Add(start+3);
                index.Add(start+2); index.Add(start+4); index.Add(start+3);
            }
        }
    }
}
