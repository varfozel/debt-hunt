using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    internal enum RoadThing : byte { None, Hare, Ravens, Snap, Prints, Gift, Kill, Motor, Gust }

    // Nobody walks a minute through nothing. The owner of the campaign knows for everybody outdoors how long nothing has happened to him, and then lets
    // one small thing happen where he is going. What it looks like is made by every machine itself, see CampaignScenery.Wayside.cs.
    public sealed partial class CampaignState
    {
        const float RoadBeat=.5f,RoadPause=40,RoadNight=75;     // seconds: between two looks, between two events, by night
        const int RoadMost=8;                                   // events of one day
        const string RoadFirst="road/first",RoadGift="road/gift",RoadKill="road/kill",RoadTold="road/told";

        sealed class Walker { internal Vector3 at,way; internal float quiet,need=24; internal bool been,known; internal string why=""; internal readonly HashSet<int> met=new(); }
        readonly Dictionary<PlayerController,Walker> walkers=new();
        static readonly int kinds=Enum.GetValues(typeof(RoadThing)).Length;
        readonly int[] roadUsed=new int[kinds];
        readonly float[] roadWeight=new float[kinds];
        float roadAsk,roadRest;
        int roadDay,roadToday;
        RoadThing roadLast;
        Vector3 printsAt;
        string roadAim;

        // For the self-test: nothing happens at all, and what has happened on this machine (kind, place, where it leads).
        internal static bool RoadEmpty;
        internal static Action<RoadThing,Vector3,Vector3> RoadSeen;

        // He has used something, so something has happened to him.
        void Stirred(GameObject actor)
        {
            if(actor.TryGetComponent<PlayerController>(out var p) && walkers.TryGetValue(p,out var w)) (w.quiet,w.why)=(0,"used");
        }

        void TickRoad(float dt)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing) return;
            roadRest-=dt;
            if((roadAsk-=dt)>0) return;
            roadAsk=RoadBeat;
            if(roadDay!=clock.CurrentDay)
            {
                roadDay=clock.CurrentDay;
                roadToday=0;
                Array.Clear(roadUsed,0,kinds);
                printsAt=Vector3.zero;
            }
            foreach(var p in players.Values) if(p) Walk(p);
        }

        void Walk(PlayerController p)
        {
            if(!walkers.TryGetValue(p,out var w)) walkers[p]=w=new Walker();
            var at=p.transform.position;
            var step=at-w.at;
            step.y=0;
            w.at=at;
            float speed=step.magnitude/RoadBeat;
            // The first look, and whoever was put somewhere else.
            if(!w.known || speed>16 || p.GetComponent<PlayerHealth>().IsDead) { w.known=true; w.way=Vector3.zero; w.quiet=0; return; }
            if(speed<1) return;
            w.way=Vector3.Lerp(w.way,step/RoadBeat,.5f);
            if(printsAt!=Vector3.zero && !On(RoadTold) && (printsAt-at).sqrMagnitude<5*5)
            {
                SetLevel(RoadTold,1);
                Tell(p.gameObject,"Fresh prints. It crossed here on its way to sleep.",6);
            }
            if(Eventful(p,at,w)) { w.quiet=0; return; }
            w.quiet+=RoadBeat;
            if(RoadEmpty || w.way.sqrMagnitude<1 || Opening(p,at,w)) return;
            if(w.quiet<w.need || roadRest>0 || roadToday>=RoadMost) return;
            Deal(p,at,w);
        }

        // Something to look at, to take or to be afraid of is about, or the screen has just said something new. A find is news once: whoever comes by
        // again on his way home has seen it.
        bool Eventful(PlayerController p,Vector3 at,Walker w)
        {
            var me=PlayerHealth.LocalPlayer;
            if(me && me.gameObject==p.gameObject && Aim.id!=roadAim) { roadAim=Aim.id; w.why="goal"; return true; }
            for(int i=0;i<Grid.locations.Length;i++)
            {
                var l=Grid.locations[i];
                if(!l) continue;
                float near=Mathf.Max(35,l.radius+8);
                if((l.transform.position-at).sqrMagnitude>near*near) continue;
                if(i is >0 and <=BigSites) w.been=true;
                w.why="site";
                return true;
            }
            var spots=Grid.Spots;
            for(int i=0;i<spots.Length;i++)
                if((spots[i].at-at).sqrMagnitude<12*12 && !Searched(i) && w.met.Add(i)) { w.why="find"; return true; }
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && (item.transform.position-at).sqrMagnitude<12*12 && w.met.Add(item.GetInstanceID())) { w.why="thing"; return true; }
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.IsActiveInWorld && !wolf.IsAsleep && (wolf.transform.position-at).sqrMagnitude<60*60) { w.why="wolf"; return true; }
            if(!scenery.Flock(at,20,out int flock) || !w.met.Add(-1-flock)) return false;
            w.why="flock";
            return true;
        }

        // The first way out of a first campaign is always the same good one: the hare on the way there, the ravens on the way back.
        // True: the deck waits for it.
        bool Opening(PlayerController p,Vector3 at,Walker w)
        {
            int stage=(int)Level(RoadFirst);
            if(stage>1 || Seasoned || clock.CurrentDay>1 || clock.IsNight) return false;
            var from=at-Home.transform.position;
            from.y=0;
            float far=from.magnitude;
            bool outward=Vector3.Dot(from,w.way)>0;
            if(stage==0)
            {
                if(w.been || far>230 || w.quiet>38) { SetLevel(RoadFirst,1); return false; }
                if(!outward || far<Mathf.Min(85,.36f*Road(SiteOfRank(1)))) return true;
                if(Stage(RoadThing.Hare,p,at,w)) SetLevel(RoadFirst,1);
                return true;
            }
            if(outward || !w.been) return false;
            if(far<92) { SetLevel(RoadFirst,2); return false; }
            if(far>190) return false;
            if(roadRest<=0 && Stage(RoadThing.Ravens,p,at,w)) SetLevel(RoadFirst,2);
            return true;
        }

        // What there was least of today comes first, never the same twice running. What finds no place here leaves it to the next one.
        // What tells of the wolf comes once a day at most and says something, so it goes before the rest.
        void Deal(PlayerController p,Vector3 at,Walker w)
        {
            bool night=clock.IsNight;
            for(int i=1;i<kinds;i++) roadWeight[i]=(RoadThing)i!=roadLast && Fits((RoadThing)i,night) ? ((RoadThing)i is RoadThing.Prints or RoadThing.Kill ? 4f : 1f)/(1+3*roadUsed[i]) : 0;
            for(int tries=0;tries<kinds;tries++)
            {
                float sum=0;
                foreach(float one in roadWeight) sum+=one;
                if(sum<=0) break;
                float pick=UnityEngine.Random.value*sum;
                int k=1;
                while(k<kinds-1 && (pick-=roadWeight[k])>0) k++;
                if(roadWeight[k]<=0) continue;
                if(Stage((RoadThing)k,p,at,w)) return;
                roadWeight[k]=0;
            }
            w.quiet=w.need-2; // Not here. In a few steps it is another place.
        }

        bool Fits(RoadThing kind,bool night)
        {
            int day=clock.CurrentDay;
            // By night only what is far away and cannot be seen. Nothing of it sounds like a sign at a gate.
            if(night) return kind==RoadThing.Snap;
            return kind switch
            {
                RoadThing.Hare => scenery.Hares!=null && scenery.Hares.All.Count>0,
                RoadThing.Prints => day>1 && roadUsed[(int)kind]==0 && WerewolfAI.BedPlace!=Vector3.zero,
                RoadThing.Gift => (int)Level(RoadGift)<day,
                RoadThing.Kill => day>2 && (int)Level(RoadKill)<day,
                RoadThing.Motor => roadUsed[(int)kind]==0 && clock.PhaseTimeRemaining>40,
                RoadThing.Gust => roadUsed[(int)kind]<2 && scenery.Ears && scenery.Ears.Storm<.3f,
                _ => true
            };
        }

        bool Stage(RoadThing kind,PlayerController p,Vector3 at,Walker w)
        {
            var way=w.way.normalized;
            Vector3 place,to,along;
            float wide;
            switch(kind)
            {
                case RoadThing.Hare:
                    if(!Onward(at,way,44,28,out place,out along,out _) || !scenery.Hares.Room(place)) return false;
                    to=place+along*20;
                    break;
                case RoadThing.Ravens:
                case RoadThing.Kill:
                    // They sit there already when he comes, so they are set down where one cannot see it: farther off than the rest.
                    if(!Onward(at,way,46,30,out place,out along,out wide) || wide<=0) return false;
                    var bed=WerewolfAI.BedPlace-place;
                    bed.y=0;
                    to=place+(clock.CurrentDay>2 && bed.sqrMagnitude>400 ? bed.normalized : along)*45;
                    if(kind==RoadThing.Kill) SetLevel(RoadKill,clock.CurrentDay);
                    break;
                case RoadThing.Snap:
                    place=to=at+Quaternion.Euler(0,UnityEngine.Random.Range(28f,60f)*(UnityEngine.Random.value<.5f ? -1 : 1),0)*way*UnityEngine.Random.Range(27f,36f)+Vector3.up*2;
                    if((place-Home.transform.position).sqrMagnitude<(clock.IsNight ? 120*120 : 45*45)) return false;
                    break;
                case RoadThing.Prints:
                    if(!Onward(at,way,24,15,out place,out along,out wide) || wide<=0) return false;
                    to=WerewolfAI.BedPlace-place;
                    to.y=0;
                    // Across the road, not along it: whoever walks there has to step over them.
                    var side=Across(along);
                    if(Vector3.Dot(side,to)<0) side=-side;
                    to=place+Vector3.RotateTowards(side,to.normalized,40*Mathf.Deg2Rad,0);
                    printsAt=place;
                    break;
                case RoadThing.Gift:
                    if(!Onward(at,way,30,17,out place,out along,out wide) || wide<=0) return false;
                    // In one of the ruts, where the wheel or the foot comes by.
                    if(!Ground(place+Across(along)*((UnityEngine.Random.value<.5f ? -1 : 1)*wide*.27f)+Vector3.up,out place)) return false;
                    to=place;
                    var thing=Give(Dropped(place),place);
                    if(!thing) return false;
                    SetLevel(RoadGift,clock.CurrentDay);
                    break;
                case RoadThing.Motor:
                    if(!SomeRoad(at,95,150,out place)) return false;
                    to=place;
                    break;
                default:
                    place=to=at;
                    break;
            }
            roadLast=kind;
            roadUsed[(int)kind]++;
            roadToday++;
            roadRest=clock.IsNight ? RoadNight : RoadPause;
            // Whoever walks with him sees it, too.
            foreach(var other in walkers.Values)
                if((other.at-at).sqrMagnitude<60*60) { (other.quiet,other.why)=(0,"event"); other.need=UnityEngine.Random.Range(22f,30f); }
            if(isServer) RpcWayside((byte)kind,place,to);
            else ShowWayside((byte)kind,place,to);
            return true;
        }
        [ClientRpc] void RpcWayside(byte kind,Vector3 place,Vector3 to) => ShowWayside(kind,place,to);
        void ShowWayside(byte kind,Vector3 place,Vector3 to)
        {
            RoadSeen?.Invoke((RoadThing)kind,place,to);
            if(scenery) scenery.Happen((RoadThing)kind,place,to);
        }

        // It fell off a truck. Never money, and on the first day always something for the bench.
        string Dropped(Vector3 at)
        {
            if(clock.CurrentDay==1) return "Loot_ScrapMetal";
            float luck=UnityEngine.Random.value;
            if(luck<.15f) return "Flare";
            // Mushrooms grow only far from the cabin, so they are not lost near it either.
            return luck<.55f && (at-Home.transform.position).sqrMagnitude>200*200 && prefabs.ContainsKey("ForestMushroom") ? "ForestMushroom" : "Loot_ScrapMetal";
        }

        static Vector3 Across(Vector3 along) => new(along.z,0,-along.x);

        // So many meters on along his road, at least the least of them and not more than 35 degrees off his way. Without a road it is straight on, and width is 0.
        bool Onward(Vector3 at,Vector3 way,float far,float least,out Vector3 place,out Vector3 along,out float width)
        {
            (place,along,width)=(at,way,0);
            WorldGrid.Route road=default;
            int leg=0;
            float best=float.MaxValue;
            foreach(var r in Grid.routes)
                for(int i=1;i<r.points.Length;i++)
                {
                    float off=Off(at,r.points[i-1],r.points[i],out _);
                    if(off<best) (best,road,leg)=(off,r,i);
                }
            if(road.points!=null && best<road.width*.5f+5)
            {
                Off(at,road.points[leg-1],road.points[leg],out var here);
                var line=road.points[leg]-road.points[leg-1];
                line.y=0;
                // Across the road he goes somewhere else.
                if(Mathf.Abs(Vector3.Dot(line.normalized,way))>.6f)
                {
                    int turn=Vector3.Dot(line,way)>0 ? 1 : -1;
                    for(float d=far;d>=least;d-=4)
                    {
                        if(!Follow(road.points,leg,turn,here,d,out place,out along)) continue;
                        var to=place-at;
                        to.y=0;
                        if(Vector3.Angle(to,way)>35 || Built(place)) continue;
                        // Not behind the next rise or a bend with trees: he has to see it from here.
                        if(!Ground(place+Vector3.up*3,out place) || Physics.Linecast(at+Vector3.up*1.6f,place+Vector3.up*.22f,~0,QueryTriggerInteraction.Ignore)) continue;
                        width=road.width;
                        return true;
                    }
                    return false;
                }
            }
            place=at+way*far;
            return !Built(place) && Ground(place+Vector3.up*3,out place);
        }

        static bool Follow(Vector3[] points,int leg,int turn,Vector3 at,float far,out Vector3 place,out Vector3 along)
        {
            place=at;
            along=default;
            for(int i=turn>0 ? leg : leg-1;i>=0 && i<points.Length;i+=turn)
            {
                var to=points[i]-place;
                to.y=0;
                float gone=to.magnitude;
                if(gone<.01f) continue;
                along=to/gone;
                if(gone>=far) { place+=along*far; return true; }
                far-=gone;
                place=points[i];
            }
            return false;
        }

        // Meters from the line a to b, seen from above, and the nearest point on it.
        static float Off(Vector3 p,Vector3 a,Vector3 b,out Vector3 on)
        {
            var line=b-a;
            line.y=0;
            var to=p-a;
            to.y=0;
            on=a+(b-a)*Mathf.Clamp01(Vector3.Dot(to,line)/Mathf.Max(.01f,line.sqrMagnitude));
            float x=p.x-on.x,z=p.z-on.z;
            return Mathf.Sqrt(x*x+z*z);
        }

        bool Built(Vector3 p)
        {
            foreach(var l in Grid.locations)
            {
                if(!l) continue;
                float x=l.transform.position.x-p.x,z=l.transform.position.z-p.z,r=l.radius+4;
                if(x*x+z*z<r*r) return true;
            }
            return false;
        }

        bool SomeRoad(Vector3 at,float close,float far,out Vector3 place)
        {
            place=default;
            int seen=0;
            foreach(var r in Grid.routes)
                foreach(var q in r.points)
                {
                    float d=(q-at).sqrMagnitude;
                    if(d>close*close && d<far*far && (q-Home.transform.position).sqrMagnitude>90*90 && UnityEngine.Random.Range(0,++seen)==0) place=q;
                }
            return seen>0;
        }

        // For the self-test: how long he has been on the move with nothing, and one thing of the deck here and now.
        internal float TestQuiet(PlayerController p) => walkers.TryGetValue(p,out var w) ? w.quiet : 0;
        internal string TestWhy(PlayerController p) => walkers.TryGetValue(p,out var w) ? w.why : "";
        internal bool TestStage(RoadThing kind,PlayerController p,Vector3 way) => Stage(kind,p,p.transform.position,new Walker {at=p.transform.position,way=way});
    }
}
