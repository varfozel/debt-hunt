using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed partial class CampaignScenery { internal CampaignHares Hares; }

    // What lives here by day: six to eight hares on the meadows and beside the roads. They feed, sit up when they hear somebody and run off in hooks.
    // At dusk they sit up and look to where the wolf is, whoever watches them knows from where he will come. At night they press themselves to the ground.
    // Decoration: every machine has its own, they begin at the same places, nothing of them is saved or sent and nobody bumps into one.
    internal sealed class CampaignHares
    {
        const float Near=118,Far=126;                       // metres from the eye: here one wakes up, there it is switched off. So far away it is four pixels high.
        const float Ask=.15f;

        internal struct Somebody { internal Vector3 at; internal float hear,flee; }

        readonly CampaignState state;
        readonly HareGround ground;
        readonly List<CampaignHare> all=new();
        readonly Dictionary<int,Vector3> seen=new();        // where somebody was the last time (x, z), and how quick
        internal readonly List<Somebody> About=new();
        internal IReadOnlyList<CampaignHare> All => all;
        float ask,look;
        int next,awake;

        internal CampaignHares(CampaignState state,Transform root)
        {
            this.state=state;
            if(!CampaignKit.Has("Hare")) return;
            ground=new HareGround(state);
            foreach(var home in ground.Homes())
            {
                var body=CampaignKit.Place("Hare",root,home,Quaternion.identity);
                foreach(var c in body.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                all.Add(new CampaignHare(this,ground,body,home,all.Count));
            }
        }

        internal void Step(Vector3 view,float dt)
        {
            if(all.Count==0) return;
            // The menu of a solo game stops the clock, but the animator goes on writing the heads.
            if(dt<=0) { if(awake>0) foreach(var h in all) if(h.Awake) h.Look(0); return; }
            dt=Mathf.Min(dt,.05f);
            // One after the other is asked whether somebody has come near. For those far away that is all that happens.
            if((look-=dt)<=0)
            {
                look=.1f;
                var h=all[next=(next+1)%all.Count];
                if(!h.Awake) h.Home(view,Far);
                float d=(h.At-view).sqrMagnitude;
                if(!h.Awake && d<Near*Near) { h.Wake(state.Clock.IsNight); awake++; }
                else if(h.Awake && d>Far*Far) { h.Sleep(); awake--; }
            }
            if(awake==0) return;
            if((ask-=dt)<=0)
            {
                Listen(Ask-ask);
                ask=Ask;
            }
            foreach(var h in all) if(h.Awake) h.Step(view,dt);
        }

        // Is there room for one, there on the road?
        readonly List<Vector3> close=new();
        internal bool Room(Vector3 at)
        {
            if(ground==null || ground.Barred(at.x,at.z)) return false;
            ground.Near(at,4,close);
            return !ground.Touches(at,.6f,close);
        }

        // One of those nobody looks at sits there and feeds. The rest it does by itself: it hears him, sits up, and is off.
        internal void Settle(Vector3 at,Vector3 view)
        {
            CampaignHare one=null;
            float best=45*45;
            foreach(var h in all)
            {
                float d=(h.At-view).sqrMagnitude;
                if(d>best) (best,one)=(d,h);
            }
            if(one==null) return;
            if(!one.Awake) { one.Wake(state.Clock.IsNight); awake++; }
            one.Settle(at,view);
        }

        internal bool Night => state.Clock.IsNight;
        // The last light and the first dark.
        internal bool Dusk => state.Clock.IsNight ? state.Clock.CurrentPhaseDuration-state.Clock.PhaseTimeRemaining<25 : state.Clock.PhaseTimeRemaining<75;

        internal bool Wolf(Vector3 from,float within,out Vector3 at)
        {
            at=from;
            float best=within*within;
            foreach(var w in WerewolfAI.All)
            {
                if(!w || !w.IsActiveInWorld) continue;
                float d=(w.transform.position-from).sqrMagnitude;
                if(d<best) (best,at)=(d,w.transform.position);
            }
            return best<within*within;
        }

        // Who is about, and from how far away one hears him. By night a hare trusts in not being seen and goes off under one's feet.
        void Listen(float dt)
        {
            About.Clear();
            bool night=Night;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                float speed=Quick(p,dt);
                bool low=speed<.5f || p.TryGetComponent<PlayerController>(out var c) && c.IsCrouching,runs=speed>5.2f;
                Hear(p.transform.position,low ? 9 : runs ? 24 : 16,(low ? 5 : runs ? 16 : 9)*(night ? .4f : 1));
            }
            foreach(var w in WerewolfAI.All)
                if(w && w.IsActiveInWorld) Hear(w.transform.position,w.IsAsleep ? 0 : 34,w.IsAsleep || night ? 7 : 22);
            var truck=state.Scenery ? state.Scenery.Truck : null;
            if(truck && truck.gameObject.activeInHierarchy && Quick(truck,dt)>1) Hear(truck.position,40,17);

            void Hear(Vector3 at,float far,float near) => About.Add(new Somebody {at=at,hear=night ? 0 : far,flee=near});
        }

        // Measured by the way he makes. What the controller knows of others in the forest is not enough.
        float Quick(Component who,float dt)
        {
            int id=who.GetInstanceID();
            var p=who.transform.position;
            float speed=0;
            if(seen.TryGetValue(id,out var was))
            {
                speed=new Vector2(p.x-was.x,p.z-was.y).magnitude/dt;
                speed=speed>16 ? 0 : Mathf.Lerp(was.z,speed,.6f);
            }
            seen[id]=new Vector3(p.x,p.z,speed);
            return speed;
        }
    }

    // The forest as a hare knows it, without asking the physics: everything solid, places of people, wet ground.
    internal sealed class HareGround
    {
        // x, z and radius of everything solid, sorted into cells. The first ones of a cell are standing trunks, so many as tall says.
        sealed class Tile { internal byte[] raw; internal List<Vector3>[] cells; internal int[] tall; }

        readonly WorldGrid grid;
        readonly float edge,half;
        readonly int across,rows,n;                         // cells in one row of a tile, tiles in one row of the world, metres of a tile
        readonly Tile[] tiles;
        readonly List<Vector3> yards=new();                 // x, z and radius: nobody runs through a house, a fence or somebody's camp

        internal HareGround(CampaignState state)
        {
            grid=state.Grid;
            (half,n,rows)=(grid.size*.5f,grid.chunkSize,grid.Side);
            edge=half-26;
            across=Mathf.CeilToInt(n/(float)WorldStreamingController.CellSize);
            foreach(var l in grid.locations)
                if(l) yards.Add(Circle(l.transform.position,(l.kind==WorldPoi.Kind.Base && state.Scenery ? Mathf.Max(l.radius,state.Scenery.Ring) : l.radius)+2));
            foreach(var s in grid.Spots) yards.Add(Circle(s.at,s.radius+.6f));
            // Everything at once, while the world is being made, not in the middle of a flight.
            tiles=System.Array.ConvertAll(grid.chunks,Read);
        }

        static Vector3 Circle(Vector3 p,float r) => new(p.x,p.z,r);

        Tile Read(WorldChunk chunk)
        {
            var raw=!chunk ? null : chunk.generated ?? (chunk.forest ? chunk.forest.bytes : null);
            if(raw==null) return null;
            var tile=new Tile {raw=raw,cells=new List<Vector3>[across*across],tall=new int[across*across]};
            Solids(chunk,tile);
            return tile;
        }

        // The streaming makes one mesh out of everything solid in a tile, a prism for every trunk, boulder and fallen tree. This is what is read, not the
        // bytes of the tile: what the undergrowth lays down stands in no file. The first triangle of a prism goes from its first corner to the one
        // across and on to the second one, so it says how many sides the prism has.
        void Solids(WorldChunk chunk,Tile tile)
        {
            if(!chunk.TryGetComponent<MeshCollider>(out var solid) || !solid.sharedMesh) return;
            var v=new List<Vector3>();
            var t=new List<int>();
            solid.sharedMesh.GetVertices(v);
            solid.sharedMesh.GetIndices(t,0);
            var corner=chunk.transform.position;
            for(int i=0;i+1<t.Count;)
            {
                int start=t[i],n=t[i+1]-start,end=start+2*n;
                if(n<3 || end>v.Count) break;
                i+=12*(n-1);
                // From above: the middle, the long axis, half the length and half the width.
                Vector3 mid=default;
                float low=float.MaxValue,high=float.MinValue,xx=0,xz=0,zz=0,length=0,width=0;
                for(int k=start;k<end;k++)
                {
                    mid+=v[k]/(2*n);
                    low=Mathf.Min(low,v[k].y);
                    high=Mathf.Max(high,v[k].y);
                }
                for(int k=start;k<end;k++)
                {
                    float x=v[k].x-mid.x,z=v[k].z-mid.z;
                    xx+=x*x;
                    xz+=x*z;
                    zz+=z*z;
                }
                float a=.5f*Mathf.Atan2(2*xz,xx-zz),ax=Mathf.Cos(a),az=Mathf.Sin(a);
                for(int k=start;k<end;k++)
                {
                    float x=v[k].x-mid.x,z=v[k].z-mid.z;
                    length=Mathf.Max(length,Mathf.Abs(x*ax+z*az));
                    width=Mathf.Max(width,Mathf.Abs(z*ax-x*az));
                }
                if(length<width*1.35f) { Put(mid.x,mid.z,length,high-low>1.5f); continue; }
                // A row of circles, so close that nobody gets through between two of them.
                float half=length-width,gap=2*Mathf.Sqrt(2*(width+Wide)*Over+Over*Over);
                int more=Mathf.CeilToInt(2*half/gap);
                for(int k=0;k<=more;k++)
                {
                    float along=half*(2f*k/more-1);
                    Put(mid.x+ax*along,mid.z+az*along,width+Over,false);
                }
            }

            void Put(float x,float z,float r,bool trunk)
            {
                int cell=Cell(z)*across+Cell(x);
                var list=tile.cells[cell] ??= new List<Vector3>();
                list.Insert(trunk ? tile.tall[cell]++ : list.Count,new Vector3(x+corner.x,z+corner.z,r));
            }
        }

        int Cell(float metres) => Mathf.Clamp((int)(metres/WorldStreamingController.CellSize),0,across-1);

        const float Out=12;                                 // so far a fallen tree reaches out of its tile
        internal const float Wide=.2f,Body=.1f;             // half a hare, with and without a hand's breadth
        const float Over=.06f;                              // a fallen trunk counts so much thicker than it is, that saves every third circle

        Biome Kind(float x,float z)
        {
            int a=(int)(x+half),b=(int)(z+half);
            var tile=tiles[b/n*rows+a/n];
            return tile==null ? Biome.Wetlands : (Biome)(tile.raw[b%n*n+a%n]>>5);
        }

        internal bool Barred(float x,float z) => Mathf.Abs(x)>edge || Mathf.Abs(z)>edge || Kind(x,z)==Biome.Wetlands;

        float soil;
        internal float Soil(Vector3 p)
        {
            var tile=grid.At(p);
            if(tile) soil=tile.surface.SampleHeight(p)+tile.transform.position.y;
            return soil;
        }

        // Everything solid within some metres, as circles. Or only the trunks that hide what is behind them.
        internal void Near(Vector3 p,float reach,List<Vector3> list,bool trunks=false)
        {
            list.Clear();
            if(!trunks) foreach(var y in yards) Take(y);
            // Every tile has cells of its own, counted from its corner, and what lies across its border belongs to the cell at the border.
            float west=p.x-reach+half,east=p.x+reach+half,south=p.z-reach+half,north=p.z+reach+half;
            for(int tz=Mathf.Max(0,Mathf.FloorToInt((south-Out)/n));tz<rows && tz*n<north+Out;tz++)
                for(int tx=Mathf.Max(0,Mathf.FloorToInt((west-Out)/n));tx<rows && tx*n<east+Out;tx++)
                {
                    var tile=tiles[tz*rows+tx];
                    if(tile==null) continue;
                    for(int cz=Cell(south-tz*n);cz<=Cell(north-tz*n);cz++)
                        for(int cx=Cell(west-tx*n);cx<=Cell(east-tx*n);cx++)
                        {
                            int cell=cz*across+cx;
                            var all=tile.cells[cell];
                            if(all==null) continue;
                            for(int i=0,to=trunks ? tile.tall[cell] : all.Count;i<to;i++) Take(all[i]);
                        }
                }

            void Take(Vector3 c)
            {
                float dx=c.x-p.x,dz=c.y-p.z,r=reach+c.z;
                if(dx*dx+dz*dz<r*r) list.Add(c);
            }
        }

        // How far one gets from here in a straight line, before one touches something or gets wet feet.
        internal float Free(Vector3 from,Vector3 way,float far,float wide,List<Vector3> near)
        {
            float free=far;
            foreach(var c in near)
            {
                float dx=c.x-from.x,dz=c.y-from.z,along=dx*way.x+dz*way.z,r=c.z+wide,gap=dx*dx+dz*dz;
                if(along<=0 || along-r>free) continue;
                float off=gap-along*along;
                if(gap<r*r)
                {
                    // Whoever already sits close beside something may leave it or pass along it, but not go on into it.
                    float s=Mathf.Min(far,along),close=Mathf.Sqrt(Mathf.Max(0,gap-2*along*s+s*s));
                    if(close<c.z+Body && Mathf.Sqrt(gap)-close>.02f) return 0;
                    continue;
                }
                if(off<r*r) free=Mathf.Min(free,along-Mathf.Sqrt(r*r-off));
            }
            // Whoever has wet feet already may go on, but looks round for the shortest way out.
            bool wet=Barred(from.x,from.z);
            float swims=0;
            for(float s=0;s<free;)
            {
                float next=Mathf.Min(s+1,free);
                bool here=Barred(from.x+way.x*next,from.z+way.z*next);
                if(here && !wet) return s;
                if(here) swims+=next-s;
                (wet,s)=(here,next);
            }
            return far>9 ? free-swims : free;
        }

        // Does somebody as wide as that touch something here?
        internal bool Touches(Vector3 p,float wide,List<Vector3> near)
        {
            foreach(var c in near)
            {
                float dx=c.x-p.x,dz=c.y-p.z,r=c.z+wide;
                if(dx*dx+dz*dz<r*r) return true;
            }
            return false;
        }

        // Where they live. Two of them near the cabin, so that the first morning already shows one.
        internal List<Vector3> Homes()
        {
            var rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.Hunt,7));
            var list=new List<Vector3>();
            var around=new List<Vector3>();
            var cabin=grid.locations[0].transform.position;
            float Any() => (float)rng.NextDouble();
            static float Flat(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
            int want=6+rng.Next(3);
            for(int tries=0;tries<1400 && list.Count<want;tries++)
            {
                bool first=list.Count<2 && tries<500,road=first ? tries%2==0 : tries%3>0;
                Vector3 p;
                if(road)
                {
                    var route=grid.routes[rng.Next(grid.routes.Length)];
                    if(route.points.Length<4) continue;
                    int j=rng.Next(1,route.points.Length-1);
                    var side=Vector3.Cross(Vector3.up,route.points[j+1]-route.points[j-1]).normalized*(rng.Next(2)*2-1);
                    p=route.points[j]+side*(route.width*.5f+3+Any()*9);
                }
                else if(first) p=cabin+Quaternion.Euler(0,Any()*360,0)*Vector3.forward*(46+Any()*60);
                else p=new Vector3((Any()*2-1)*edge,0,(Any()*2-1)*edge);
                float gone=Flat(p,cabin);
                if(first ? gone<46 || gone>106 : gone<60) continue;
                bool crowd=false;
                foreach(var h in list) crowd|=Flat(h,p)<(first ? 45 : 75);
                if(crowd || Barred(p.x,p.z)) continue;
                var kind=Kind(p.x,p.z);
                if(kind==Biome.DenseForest || !road && !first && kind!=Biome.Meadow) continue;
                // One has to be able to see it.
                Near(p,9,around,true);
                if(around.Count>(tries<900 ? 4 : 9)) continue;
                Near(p,4,around);
                bool tight=false;
                foreach(var c in around)
                {
                    float d=new Vector2(c.x-p.x,c.y-p.z).magnitude-c.z;
                    tight|=d<1.6f || c.z>3;
                }
                if(tight) continue;
                float x=Soil(p+Vector3.right*2)-Soil(p-Vector3.right*2),z=Soil(p+Vector3.forward*2)-Soil(p-Vector3.forward*2);
                if(x*x+z*z>.8f*.8f) continue;
                p.y=Soil(p);
                list.Add(p);
            }
            return list;
        }
    }

    // One hare and how it moves. The way over the ground turns the cycle of the legs, so that no foot slides, and it can only push or brake while feet are down.
    internal sealed class CampaignHare
    {
        const float Deg=Mathf.Rad2Deg;
        // Metres of one cycle and metres per second of the three gaits. HareImport mixes them by the same speeds.
        const float HopLong=.3f,BoundLong=1.75f,RunLong=2.7f,HopFast=.53f,BoundFast=4.2f,RunFast=9;
        const float HookIn=5,HookOut=4.2f,HookTime=22/60f;  // as quick as this into a hook and out of it
        const float Wide=HareGround.Wide;
        // A hook to the left, sixty times a second: metres to the side and ahead, degrees.
        static readonly Vector3[] bend=
        {
            new(0,0,0),new(.002f,.08f,1.5f),new(.007f,.154f,4),new(.016f,.219f,7),new(.031f,.275f,11),new(.05f,.322f,16.3f),new(.072f,.362f,22.4f),
            new(.097f,.399f,28.9f),new(.122f,.434f,36.6f),new(.147f,.47f,45),new(.172f,.506f,52.7f),new(.197f,.541f,58.9f),new(.222f,.577f,64.7f),
            new(.247f,.613f,69.9f),new(.272f,.648f,74.4f),new(.298f,.683f,78.3f),new(.326f,.716f,82),new(.361f,.744f,85.1f),new(.402f,.767f,87),
            new(.451f,.784f,88.2f),new(.507f,.795f,89.1f),new(.57f,.8f,89.8f),new(.638f,.802f,90)
        };
        static readonly int Phase=Animator.StringToHash("Phase"),Speed=Animator.StringToHash("Speed"),Turn=Animator.StringToHash("Turn"),
            Hooked=Animator.StringToHash("Hook"),Pace=Animator.StringToHash("Pace"),Move=Animator.StringToHash("Move"),
            Left=Animator.StringToHash("HookLeft"),Right=Animator.StringToHash("HookRight");
        static readonly int[] states=System.Array.ConvertAll(System.Enum.GetNames(typeof(Pose)),Animator.StringToHash);

        internal enum Does { Rests, Hops, Runs, Hooks }
        internal enum Pose { Sit, Feed, Lie, Thump, Up, Alert, Down }

        readonly CampaignHares hares;
        readonly HareGround ground;
        readonly Transform body;
        readonly Animator anim;
        readonly Transform[] neck;
        readonly Quaternion[] written;
        readonly Vector3 home;
        readonly float pace,bold;                           // what makes this one another than the next
        readonly List<Vector3> near=new();
        uint dice;

        internal bool Awake { get; private set; }
        internal Vector3 At => at;
        internal Does Doing { get; private set; }
        internal Pose Posture { get; private set; }
        internal float Quick => v;

        Vector3 at;
        float yaw,v,phase,pitch,tilt;                       // degrees, metres per second, 0 to 1

        // At rest.
        float until,since,wary,longUp;
        int beats;
        bool heard,back;
        Vector3 threat;
        float gaze,gazeSpeed;

        // A few slow hops.
        int hops;
        float swing;
        bool leaves;                                        // because of somebody, not to feed

        // In flight.
        Vector3 start,checkedAt;
        float gait,turn,aim,think,far,flown,leg,course,wish,free,clear,swung;
        int zig,side;
        bool stops,brakes,last;                             // last: the landing after which it stands
        bool sharp,trapped;                                 // it hooks because something is in its way, or it cannot even do that
        float hook,hookYaw;
        Vector3 hookAt;

        internal CampaignHare(CampaignHares hares,HareGround ground,Transform body,Vector3 home,int number)
        {
            (this.hares,this.ground,this.body,this.home)=(hares,ground,body,home);
            dice=(uint)(number*7919+(int)(home.x*13)+(int)(home.z*31))*2654435761u+11;
            for(int i=0;i<3;i++) Dice(0,1);
            pace=Dice(.94f,1.07f);
            bold=Dice(.92f,1.1f);
            body.localScale=Vector3.one*Dice(.95f,1.05f);
            anim=body.GetComponentInChildren<Animator>();
            anim.cullingMode=AnimatorCullingMode.CullCompletely;
            anim.keepAnimatorStateOnDisable=true;
            var bones=new List<Transform>();
            foreach(var t in body.GetComponentsInChildren<Transform>()) if(t.name is "Neck1" or "Neck2" or "Head") bones.Add(t);
            neck=bones.ToArray();
            written=new Quaternion[neck.Length];
            at=home;
            yaw=Dice(0,360);
            body.gameObject.SetActive(false);
        }

        // Its own dice: the ones of the game stay as they are, wherever a hare is looked at.
        float Dice(float low,float high)
        {
            dice^=dice<<13;
            dice^=dice>>17;
            dice^=dice<<5;
            return low+(high-low)*(dice&0xffffff)/0x1000000;
        }

        static float Bearing(Vector3 way) => Mathf.Atan2(way.x,way.z)*Deg;
        static Vector3 Ahead(float bearing) => new(Mathf.Sin(bearing*Mathf.Deg2Rad),0,Mathf.Cos(bearing*Mathf.Deg2Rad));
        static float Flat(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
        static float Soft(float a,float b,float x) { x=Mathf.Clamp01((x-a)/(b-a)); return x*x*(3-2*x); }

        // --- far away -------------------------------------------------------------------------------------------

        internal void Sleep()
        {
            Awake=false;
            body.gameObject.SetActive(false);
        }

        // Nobody sees how it comes home. Somebody who stands there would see it appear.
        internal void Home(Vector3 view,float far)
        {
            if((at-view).sqrMagnitude>far*far && (home-view).sqrMagnitude>far*far) at=home;
        }

        internal void Wake(bool night)
        {
            Awake=true;
            pitch=tilt=v=wary=gaze=0;
            heard=back=false;
            body.gameObject.SetActive(true);
            anim.SetFloat(Pace,pace);
            start=home;
            Doing=Does.Rests;
            Posture=night ? Pose.Lie : Pose.Feed;
            until=Dice(2,9);
            anim.Play(states[(int)Posture],0,Dice(0,.4f));
            Stand(1);
        }

        // --- at rest ----------------------------------------------------------------------------------------------

        void Take(Pose pose,float fade,float seconds)
        {
            Doing=Does.Rests;
            if(pose!=Posture || fade>0) anim.CrossFadeInFixedTime(states[(int)pose],fade,0,0);
            Posture=pose;
            until=seconds;
            since=0;
            beats=0;
        }

        // Whoever comes too near, and whoever can be heard.
        bool Afraid(out Vector3 from)
        {
            heard=false;
            from=at;
            foreach(var s in hares.About)
            {
                float d=Flat(s.at,at);
                if(d<s.flee*bold) { from=s.at; return true; }
                if(d>=s.hear*bold) continue;
                heard=true;
                threat=s.at;
            }
            return false;
        }

        void Rest(float dt)
        {
            if(Afraid(out var from)) { Bolt(from); return; }
            wary-=dt;
            since+=dt*pace;
            if(Posture==Pose.Thump && beats<2 && since>(beats==0 ? .285f : .505f))
            {
                beats++;
                CampaignSound.At("hare_thump",at,.7f,32);
            }
            // It takes it a moment to lift its head.
            if(heard && Posture is Pose.Sit or Pose.Feed) until=Mathf.Min(until,.12f+.3f*(bold-.92f)/.18f);
            if((until-=dt)<=0) Next();
        }

        void Next()
        {
            switch(Posture)
            {
                case Pose.Up: longUp=0; Take(Pose.Alert,.1f,Dice(4,8)); return;
                case Pose.Alert:
                    longUp+=since;
                    since=0;
                    if(heard && longUp<16) { until=Dice(1.5f,3); return; }
                    Take(Pose.Down,.12f,.6f/pace);
                    return;
                case Pose.Down:
                    Take(Pose.Sit,.08f,Dice(1.2f,3.5f));
                    // Somebody who does not go away is given more room, without haste.
                    if(heard) Trip(Bearing(at-threat)+Dice(-30,30),5,true);
                    return;
                case Pose.Thump: Take(Pose.Up,.1f,.6f/pace); return;
            }
            // He will come from there.
            if(hares.Dusk && hares.Wolf(at,90,out var wolf))
            {
                threat=wolf;
                float round=Mathf.DeltaAngle(yaw,Bearing(wolf-at));
                if(Posture==Pose.Lie) Take(Pose.Sit,.5f,.6f);
                else if(Mathf.Abs(round)>25) Trip(yaw+round,1);
                else if(Dice(0,1)<.45f) Take(Pose.Thump,.12f,.9f/pace);
                else Take(Pose.Up,.15f,.6f/pace);
                return;
            }
            if(hares.Night)
            {
                Take(Pose.Lie,Posture==Pose.Lie ? 0 : .8f,Dice(10,30));
                return;
            }
            if(Posture==Pose.Lie) { Take(Pose.Sit,.7f,Dice(1,6)); return; }
            if(heard || back) { back=false; Take(Pose.Up,.15f,.6f/pace); return; }
            if(wary>0) { Take(Pose.Sit,.3f,Dice(2,6)); return; }
            float what=Dice(0,1);
            if(Posture==Pose.Feed && what<.45f) Take(Pose.Sit,.4f,Dice(1.5f,4));
            else if(what<.68f) Take(Pose.Feed,.45f,Dice(5,14));
            else if(what<.9f) Trip(Flat(at,start)>5 ? Bearing(start-at) : yaw+Dice(-80,80),1+(int)Dice(0,3.99f));
            else Take(Pose.Up,.2f,.6f/pace);
        }

        // --- slow hops ------------------------------------------------------------------------------------------------

        void Trip(float bearing,int count,bool leaves=false)
        {
            this.leaves=leaves;
            ground.Near(at,4,near);
            float round=Mathf.DeltaAngle(yaw,bearing);
            for(int i=0;count>1 && ground.Free(at,Ahead(yaw+round),count*HopLong+.3f,Wide,near)<count*HopLong;i++)
                if(i<11) round+=(i%2==0 ? 1 : -1)*(i+1)*30;
                else count=1;
            Doing=Does.Hops;
            hops=count;
            swing=Mathf.DeltaAngle(0,round);
            phase=turn=0;
            v=HopFast*pace;
            anim.SetFloat(Phase,0);
            anim.SetFloat(Speed,HopFast);
            anim.SetFloat(Turn,0);
            anim.CrossFadeInFixedTime(Move,.05f,0,0);
        }

        // It turns on the two feet that stand, while the other two are in the air.
        void Hop(float dt)
        {
            if(Afraid(out var from)) { Bolt(from); return; }
            if(heard && !leaves) hops=1;                    // whoever hears something does not finish the trip first
            float was=phase,round=Mathf.Clamp(swing,-76,76);
            phase=Mathf.Min(1,phase+v*dt/HopLong);
            at+=Ahead(yaw)*((phase-was)*HopLong);
            Pivot(-.066f-HopLong*phase,round*.5f*(Soft(.1f,.36f,phase)-Soft(.1f,.36f,was)));
            Pivot(.06f+HopLong*(1-phase),round*.5f*(Soft(.66f,.97f,phase)-Soft(.66f,.97f,was)));
            anim.SetFloat(Phase,Mathf.Min(phase,.9999f));
            Stand(dt);
            if(phase<1) return;
            phase=0;
            swing-=round;
            if(--hops>0 || Mathf.Abs(swing)>12) return;
            Take(Pose.Sit,.05f,heard ? .1f : Dice(.8f,3));
        }

        void Pivot(float ahead,float degrees)
        {
            var on=at+Ahead(yaw)*ahead;
            yaw+=degrees;
            at=on-Ahead(yaw)*ahead;
        }

        // --- flight ---------------------------------------------------------------------------------------------------------

        // Sideways to him, so that one sees what it is.
        internal void Settle(Vector3 there,Vector3 view)
        {
            at=start=there;
            yaw=Bearing(view-there)+(Dice(0,1)<.5f ? 1 : -1)*Dice(60,100);
            v=turn=wary=gaze=0;
            heard=back=false;
            Take(Pose.Feed,.01f,Dice(6,12));
            Stand(1);
        }

        internal void Bolt(Vector3 from)
        {
            threat=from;
            start=at;
            far=Dice(35,50);
            flown=0;
            ground.Near(at,20,near);
            checkedAt=at;
            course=Escape();
            zig=Dice(0,1)<.5f ? -1 : 1;
            wish=course+zig*Dice(8,28);
            // The first strides cannot dodge anything yet.
            if(ground.Free(at,Ahead(wish),6,Wide+.2f,near)<6) wish=course;
            leg=Dice(8,13);
            // The hind feet stay where they are and throw it round. What is left of the turn comes in the first strides, if there is room beside it.
            swing=Mathf.Clamp(Mathf.DeltaAngle(yaw,wish),-105,105);
            if(ground.Free(at,Ahead(yaw+swing),3.5f,Wide+.1f,near)<3.5f) swing=Mathf.DeltaAngle(yaw,wish);
            swung=0;
            stops=brakes=last=sharp=trapped=false;
            v=turn=aim=0;
            free=clear=9;
            think=.17f;
            if(Doing==Does.Hops)
            {
                // In the middle of a hop: the feet that stand push from where they are, the ones in the air come down for it.
                gait=HopFast*2;
                phase=phase<.64f ? (.136f+HopLong*phase)/BoundLong : Mathf.Lerp(.85f,.99f,(phase-.64f)/.36f);
            }
            else if(Doing==Does.Runs) phase=.078f;          // it was trapped, and has just come down
            else
            {
                gait=BoundFast;
                phase=.078f;
                anim.CrossFadeInFixedTime(Move,.07f,0,0);
            }
            Doing=Does.Runs;
            Show();
        }

        // A long free lane, rather away from him than past him, and not a whole turn on the spot.
        float Escape()
        {
            float best=float.MinValue,found=yaw,fear=Bearing(at-threat);
            for(int i=0;i<24;i++)
            {
                float a=fear+i*15,good=ground.Free(at,Ahead(a),18,Wide+.2f,near)/18+.75f*Mathf.Cos(i*15*Mathf.Deg2Rad)-Mathf.Abs(Mathf.DeltaAngle(yaw,a))/600;
                if(good>best) (best,found)=(good,a);
            }
            return found;
        }

        // How much of the gallop is in the gait. Below a bound there are hops in it.
        float Gallop => Mathf.InverseLerp(BoundFast,RunFast,gait);
        float Bounds => Mathf.InverseLerp(HopFast,BoundFast,gait);
        float Mix(float hop,float bound,float run) => gait<BoundFast ? Mathf.Lerp(hop,bound,Bounds) : Mathf.Lerp(bound,run,Gallop);

        void Show()
        {
            anim.SetFloat(Speed,gait);
            anim.SetFloat(Turn,turn);
            anim.SetFloat(Phase,phase);
        }

        void Run(float dt)
        {
            bool pushes=phase<Mix(.64f,.24f,.16f),lands=phase>Mix(.36f,.46f,.42f) && phase<Mix(1,.7f,.612f);
            float want=last ? HopFast : trapped ? 1.5f : stops ? 3.6f : brakes ? HookIn-.2f : Mathf.Clamp(2.4f+free,BoundFast,RunFast);
            if(want>v && pushes) v=Mathf.Min(want,v+dt*25);
            if(want<v && (pushes || lands)) v=Mathf.Max(want,v-dt*(brakes ? 26 : 20));
            // A bound can only become a hop where the prints of the two cross. Anywhere else the feet that stand would be pulled along.
            if(last) gait=Mathf.Min(gait,Mathf.Lerp(BoundFast,HopFast,phase/.19f));
            else gait=Mathf.MoveTowards(gait,Mathf.Max(v,BoundFast),dt*(swung<1 ? 40 : 14));

            turn=Mathf.MoveTowards(turn,stops && v<2 ? 0 : aim,dt*8);
            float step=v*dt,curve=turn*step*Deg/Mathf.Lerp(2.4f,5,Mathf.InverseLerp(4,8,v));
            if(swung<1)
            {
                // Round the hind feet, wherever they stand by now.
                float was=Soft(0,1,swung);
                swung=Mathf.Min(1,swung+dt/.16f);
                Pivot(Mix(-.066f-HopLong*phase,.065f-BoundLong*phase,.06f-RunLong*phase),swing*(Soft(0,1,swung)-was));
            }
            at+=Ahead(yaw+curve*.5f)*step;
            yaw+=curve;
            flown+=step;
            leg-=step;
            float before=phase,touch=Mix(.36f,.46f,.42f);
            phase+=step/Mix(HopLong,BoundLong,RunLong);
            if(phase>=1)
            {
                phase-=1;
                // It stops short, and throws itself round.
                if(trapped) { Bolt(threat); Stand(dt); return; }
                if(last && v<.95f) { Stand(dt); Halt(); return; }
                last=stops && v<3.9f && turn*turn<.1f;
            }
            Show();
            Stand(dt);
            if((think-=dt)<=0)
            {
                think=.1f;
                Think();
            }
            if(brakes && before<touch && phase>=touch && v<HookIn+.7f)
            {
                brakes=false;
                float room=Hooks(side,0);
                if(sharp && room<3 && Hooks(-side,0)>room) (side,room)=(-side,Hooks(-side,0));
                if(room>(sharp ? 1.5f : 6)) Hook();
                else leg=2.5f;
                sharp=false;
            }
        }

        void Think()
        {
            float danger=float.MaxValue;
            foreach(var s in hares.About)
            {
                float d=Flat(s.at,at)-s.flee;
                if(d<danger) (danger,threat)=(d,s.at);
            }
            if(stops && danger<3) stops=last=false;
            if(!stops && !brakes && danger>12 && (Flat(at,start)>far || flown>far*1.9f)) stops=true;
            if(Flat(at,checkedAt)>5)
            {
                ground.Near(at,16,near);
                checkedAt=at;
            }
            float later=Mathf.Max(0,v-HookIn)*.75f;
            if(leg<=0 && !brakes && !stops)
            {
                side=-zig;
                if(v>4 && Hooks(side,later)>6) brakes=true;
                else if(leg<-7) Veer();
            }
            Steer();
            trapped=false;
            if(brakes || last || clear>later+2.4f) return;
            // No curve leads past what is ahead. A hook does, to the side with more room.
            float left=Hooks(-1,later),right=Hooks(1,later);
            if(v>4 && Mathf.Max(left,right)>1.5f)
            {
                side=left>right ? -1 : 1;
                brakes=sharp=true;
                stops=false;
            }
            else trapped=clear<1.5f;
        }

        // The next leg: again away from him, and to the other side.
        void Veer()
        {
            zig=-zig;
            course=Escape();
            wish=course+zig*Dice(18,42);
            leg=Dice(7,13);
        }

        // How far it can run on after a hook there. Nothing when there is no room for the hook itself.
        float Hooks(int to,float later)
        {
            var ahead=Ahead(yaw);
            if(ground.Free(at,ahead,later+.9f,Wide,near)<later+.85f) return 0;
            Vector3 across=new Vector3(ahead.z,0,-ahead.x)*to,from=at+ahead*later;
            for(int i=6;i<bend.Length;i+=4) if(ground.Touches(from+ahead*bend[i].y+across*bend[i].x,Wide,near)) return 0;
            return ground.Free(from+ahead*.8f+across*.64f,across,6.5f,Wide,near);
        }

        // Nine curves, and how far each of them leads. It takes a moment to lean into one.
        void Steer()
        {
            float most=Deg/Mathf.Lerp(2.4f,5,Mathf.InverseLerp(4,8,brakes || stops ? v : v+1)),best=float.MinValue,level=at.y;
            for(int i=-4;i<=4;i++)
            {
                float t=i*.25f,lag=Mathf.Abs(t-turn)*v/8,a=yaw+Round(.7f),room=ground.Free(at,Ahead(a),1.4f,Wide,near),open;
                if(room>=1.39f)
                {
                    var p=at+Ahead(a)*1.4f;
                    a=yaw+Round(2.2f);
                    room+=ground.Free(p,Ahead(a),1.6f,Wide+.05f,near);
                    p+=Ahead(a)*1.6f;
                    if(room>=2.99f) room+=ground.Free(p,Ahead(yaw+Round(3)),5,Wide+.1f,near);
                    open=room;
                    if(Mathf.Abs(ground.Soil(p)-level)>2.2f) room=Mathf.Min(room,2);
                }
                else open=room;
                float good=Mathf.Min(room,7)*.32f-(room<2.6f ? 1.4f : 0)-Mathf.Abs(Mathf.DeltaAngle(yaw+Round(3),wish))/75-Mathf.Abs(t-turn)*.16f;
                if(good<=best) continue;
                best=good;
                aim=t;
                free=room;
                clear=open;

                // Degrees after so many metres.
                float Round(float s) => most*(t*s-(t-turn)*(s<lag ? s-s*s/(2*lag) : lag*.5f));
            }
        }

        void Hook()
        {
            Doing=Does.Hooks;
            hook=0;
            hookAt=at;
            hookYaw=yaw;
            anim.SetFloat(Hooked,0);
            anim.CrossFadeInFixedTime(side<0 ? Left : Right,.04f,0,0);
        }

        void Hook(float dt)
        {
            hook=Mathf.Min(1,hook+dt/HookTime);
            float f=hook*(bend.Length-1);
            int i=Mathf.Min((int)f,bend.Length-2);
            var w=Vector3.Lerp(bend[i],bend[i+1],f-i);
            var ahead=Ahead(hookYaw);
            at=hookAt+ahead*w.y+new Vector3(ahead.z,0,-ahead.x)*(side*w.x);
            yaw=hookYaw+side*w.z;
            anim.SetFloat(Hooked,Mathf.Min(hook,.9999f));
            Stand(dt);
            if(hook<1) return;
            Doing=Does.Runs;
            v=gait=HookOut;
            phase=.265f;
            turn=aim=0;
            free=8;
            think=.03f;
            flown+=1.1f;
            ground.Near(at,16,near);
            checkedAt=at;
            Veer();
            Show();
            anim.CrossFadeInFixedTime(Move,.05f,0,0);
        }

        void Halt()
        {
            v=0;
            last=false;
            start=at;
            wary=Dice(22,32);
            back=true;
            Take(Pose.Sit,.08f,Dice(.3f,.8f));
        }

        // --- how it stands ------------------------------------------------------------------------------------------------

        void Stand(float dt)
        {
            Vector3 ahead=Ahead(yaw)*.17f,right=new Vector3(ahead.z,0,-ahead.x)*.6f;
            float a=ground.Soil(at+ahead),b=ground.Soil(at-ahead),c=ground.Soil(at+right),d=ground.Soil(at-right),soft=dt>=1 ? 1 : 1-Mathf.Exp(-14*dt);
            pitch=Mathf.Lerp(pitch,Mathf.Atan2(a-b,.34f)*Deg,soft);
            tilt=Mathf.Lerp(tilt,Mathf.Atan2(c-d,.204f)*Deg*.7f,soft);
            at.y=(a+b)*.5f;
            body.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0)*Quaternion.Euler(-pitch,0,tilt));
        }

        // Neck and head turn to what it hears, on top of what the animator has written. Out of sight that writes nothing, and nothing may add up.
        internal void Look(float dt)
        {
            bool looks=Doing==Does.Rests && Posture is Pose.Sit or Pose.Up or Pose.Alert or Pose.Down && (heard || wary>8 || hares.Dusk && threat!=Vector3.zero);
            float round=looks ? Mathf.Clamp(Mathf.DeltaAngle(yaw,Bearing(threat-at)),-72,72) : 0;
            if(dt>0) gaze=Mathf.SmoothDamp(gaze,round,ref gazeSpeed,Doing==Does.Rests ? .16f : .06f,900,dt);
            if(Mathf.Abs(gaze)<.3f) return;
            var turned=Quaternion.AngleAxis(gaze/neck.Length,Vector3.up);
            for(int i=0;i<neck.Length;i++)
            {
                if(neck[i].localRotation==written[i]) continue;
                neck[i].rotation=turned*neck[i].rotation;
                written[i]=neck[i].localRotation;
            }
        }

        // --- every frame -----------------------------------------------------------------------------------------------------

        internal void Step(Vector3 view,float dt)
        {
            float was=phase;
            switch(Doing)
            {
                case Does.Rests: Rest(dt); break;
                case Does.Hops: Hop(dt); break;
                case Does.Runs: Run(dt); break;
                default: Hook(dt); break;
            }
            // The hind feet come down. One hears it only close by.
            if(Doing==Does.Runs && phase<was && v>3 && (at-view).sqrMagnitude<22*22) CampaignSound.At("step_grass",at,.3f,18);
            Look(dt);
        }
    }
}
