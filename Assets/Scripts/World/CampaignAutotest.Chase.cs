using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // The chase by itself, about a minute: how he gets going, runs, turns, climbs, brakes and strikes. Every frame is measured and stands in
    // chase.csv, so two versions of his movement can be laid side by side (tools/chase.py BEFORE AFTER).
    internal sealed partial class CampaignAutotest
    {
        static readonly MethodInfo alarm=typeof(WerewolfAI).GetMethod("EnterAlert",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly MethodInfo stroll=typeof(WerewolfAI).GetMethod("EnterPatrol",BindingFlags.NonPublic|BindingFlags.Instance);
        const float Legs=6.6f;                                           // a runner. The wolf makes 8.3

        sealed class Stride
        {
            public string name;
            public WerewolfAI wolf;
            public Vector3 last,way,stoodAt,slowAt,lagsAt;
            public float time,chase,ran,speed,top,twenty;
            public float still,stood;                                    // the longest time on one spot while he hunts
            public float slow,slowest;                                   // the same for a crawl, once he has been at full speed
            public float best=float.PositiveInfinity,lag,lags;           // the longest time without getting nearer
            public float low=float.PositiveInfinity,high=float.NegativeInfinity;
            public float under=float.PositiveInfinity,above=float.NegativeInfinity,soles;   // the lowest of his paws over the ground
            public float turn,crab,crabs,brake,kick,near=float.PositiveInfinity;
            public int moving,steps,off;
        }
        StreamWriter strides;
        float legs;                                                      // how far the runner is along his line
        int floats;
        WerewolfAI shod;
        readonly List<Transform> paws=new();

        IEnumerable<Step> Hounds()
        {
            Quick(1/60f);
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the hunt is ready",10,HuntIsReady());
            yield return Must("day 2",60,ToDay(2));
            yield return Must("night 2",60,Evening());
            yield return Must("the measure",10,Rulers());
            yield return Do("in a straight line",90,StraightOn());
            yield return Do("round the cabin",90,RoundTheCabin());
            yield return Do("round trees",90,RoundTrees());
            yield return Do("up a slope and down again",120,UpAndDown());
            yield return Do("the growl stops him",90,GrowlStops());
            yield return Do("somebody stands still",90,StandsStill());
            yield return Do("into a trap",90,IntoTrap());
            yield return Do("the flare stops him",90,FlareStops());
            strides?.Dispose();
            strides=null;
        }

        IEnumerator Rulers()
        {
            Need("he can be set on somebody",alarm!=null && stroll!=null);
            strides=new StreamWriter(Path.Combine(folder,"chase.csv"),false,new UTF8Encoding(false)) {AutoFlush=true};
            strides.WriteLine("run,time,state,x,y,z,speed,gap,over,facing,going,paw,his x,his z,his way");
            yield break;
        }

        // --- lines ------------------------------------------------------------------------------------------

        static Vector3 On(IReadOnlyList<Vector3> line,float s,out Vector3 way)
        {
            way=Vector3.forward;
            for(int i=1;i<line.Count;i++)
            {
                float leg=Flat(line[i-1],line[i]);
                if(leg>.01f) way=Vector3.ProjectOnPlane(line[i]-line[i-1],Vector3.up).normalized;
                if(s<=leg || i==line.Count-1) return Vector3.Lerp(line[i-1],line[i],leg>.01f ? s/leg : 1);
                s-=leg;
            }
            return line[^1];
        }
        static float Long(IReadOnlyList<Vector3> line)
        {
            float sum=0;
            for(int i=1;i<line.Count;i++) sum+=Flat(line[i-1],line[i]);
            return sum;
        }
        // The way that is left for him. Round a house it can be shorter on the other side.
        float Remaining(Vector3 p)
        {
            path??=new NavMeshPath();
            if(!NavMesh.SamplePosition(Feet,out var goal,2,NavMesh.AllAreas) || !NavMesh.CalculatePath(p,goal.position,NavMesh.AllAreas,path) ||
                path.status!=NavMeshPathStatus.PathComplete) return Flat(p,Feet);
            float sum=0;
            for(int i=1;i<path.corners.Length;i++) sum+=Flat(path.corners[i-1],path.corners[i]);
            return sum;
        }

        // Nobody looks at him in a test without pictures, and an animal nobody looks at does not move its legs.
        void Shoes(WerewolfAI wolf)
        {
            if(shod==wolf) return;
            shod=wolf;
            paws.Clear();
            foreach(var t in wolf.GetComponentsInChildren<Transform>(true))
                if(t.name is "Toe_2_R" or "Toe_2_L" or "Paw_R" or "Paw_L" or "Hand_R" or "Hand_L" or "Middle_03_R" or "Middle_03_L") paws.Add(t);
            foreach(var a in wolf.GetComponentsInChildren<Animator>(true)) a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            typeof(WerewolfAI).Assembly.GetType("WolfMotion")?.GetField("Everywhere",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static)?.SetValue(null,true);
            Note($"{paws.Count} bones of his paws");
        }
        float Paw()
        {
            float least=float.PositiveInfinity;
            foreach(var t in paws) { float y=t.position.y-Under(t.position); if(y<least) least=y; }
            return float.IsInfinity(least) ? float.NaN : least;
        }

        // What carries somebody here: the highest thing under his hip that is neither wolf nor player nor loot.
        float Under(Vector3 p)
        {
            float y=float.NaN;
            int n=Physics.RaycastNonAlloc(new Vector3(p.x,p.y+1,p.z),Vector3.down,floors,5,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var c=floors[i].collider;
                if(Mine(c) || c.GetComponentInParent<WerewolfAI>() || c.GetComponentInParent<LootItem>()) continue;
                if(float.IsNaN(y) || floors[i].point.y>y) y=floors[i].point.y;
            }
            return y;
        }

        // A stretch where nothing stands between two people, and nothing in the way of the wolf either.
        bool Open(float metres,out List<Vector3> line)
        {
            line=null;
            var home=State.Home.transform.position;
            foreach(var road in State.Grid.routes)
                for(int i=2;i<road.points.Length-3;i++)
                {
                    if(Flat(road.points[i],home)<70 || Flat(road.points[i],Hunt.Lair)<70) continue;
                    for(int j=i+1;j<road.points.Length-2;j++)
                    {
                        float d=Flat(road.points[i],road.points[j]);
                        if(d<metres) continue;
                        if(d<metres+6 && Clean(road.points[i],road.points[j],out line)) return true;
                        break;
                    }
                }
            return false;
        }
        bool Clean(Vector3 from,Vector3 to,out List<Vector3> line)
        {
            line=null;
            if(!State.Ground(from,out from) || !State.Ground(to,out to) || !NavMesh.SamplePosition(from,out var a,1.5f,NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(to,out var b,1.5f,NavMesh.AllAreas) || NavMesh.Raycast(a.position,b.position,out _,NavMesh.AllAreas) ||
                !Free(a.position+Vector3.up*1.6f,b.position+Vector3.up*1.2f)) return false;
            line=new List<Vector3> {a.position,b.position};
            return true;
        }
        List<Vector3> Stretch(float most,float least)
        {
            for(float d=most;d>=least;d-=6) if(Open(d,out var line)) return line;
            Need($"a straight stretch of {least} m",false);
            return null;
        }

        // --- the measure ---------------------------------------------------------------------------------------

        void Put(IReadOnlyList<Vector3> line,float s)
        {
            var p=On(line,s,out var way);
            float y=Under(p);
            if(!float.IsNaN(y)) p.y=y;
            Warp(p,Quaternion.LookRotation(way).eulerAngles.y);
        }

        void Mark(Stride t,float gap)
        {
            float dt=Time.deltaTime;
            if(dt<=0) return;
            var body=t.wolf.transform;
            var p=body.position;
            var step=Vector3.ProjectOnPlane(p-t.last,Vector3.up);
            float speed=step.magnitude/dt,over=p.y-Under(p);
            if(speed>25) { speed=0; step=Vector3.zero; }                  // he was put there
            t.time+=dt;
            t.near=Mathf.Min(t.near,Flat(p,Feet));
            if(t.wolf.CurrentState==WerewolfState.Chase)
            {
                t.chase+=dt;
                t.ran+=speed*dt;
                if(t.twenty==0 && t.ran>=20) t.twenty=t.chase;
                t.top=Mathf.Max(t.top,speed);
                if(gap>3.4f)
                {
                    t.still=speed<.4f ? t.still+dt : 0;
                    if(t.still>t.stood) { t.stood=t.still; t.stoodAt=p; }
                    t.slow=t.top>6 && speed<2.5f ? t.slow+dt : 0;
                    if(t.slow>t.slowest) { t.slowest=t.slow; t.slowAt=p; }
                    if(gap<t.best-.1f) { t.best=gap; t.lag=0; }
                    else if((t.lag+=dt)>t.lags) { t.lags=t.lag; t.lagsAt=p; }
                }
            }
            if(speed>3)
            {
                if(t.speed>3) t.turn=Mathf.Max(t.turn,Vector3.Angle(t.way,step)/dt);
                float off=Vector3.Angle(Vector3.ProjectOnPlane(body.forward,Vector3.up),step);
                t.crab=Mathf.Max(t.crab,off);
                t.crabs+=off;
                t.moving++;
            }
            float paw=Paw();
            if(!float.IsNaN(paw) && t.time>.3f)
            {
                t.under=Mathf.Min(t.under,paw);
                t.above=Mathf.Max(t.above,paw);
                t.soles+=paw;
                t.steps++;
                if(paw is <-.15f or >.45f && t.off++%10==0)
                {
                    var low=paws.OrderBy(b=>b.position.y-Under(b.position)).First();
                    float floor=Under(low.position);
                    int n=Physics.OverlapSphereNonAlloc(new Vector3(low.position.x,floor,low.position.z),.05f,around,~0,QueryTriggerInteraction.Ignore);
                    Note($"{t.name}: {low.name} is {paw:0.00} m over what is there at {Spot3(low.position)}: "+string.Join(", ",Enumerable.Range(0,n).Select(i=>around[i])
                        .Where(c=>!Mine(c) && !c.GetComponentInParent<WerewolfAI>()).Select(Whole).Distinct()));
                }
            }
            t.brake=Mathf.Max(t.brake,(t.speed-speed)/dt);
            t.kick=Mathf.Max(t.kick,(speed-t.speed)/dt);
            if(!float.IsNaN(over)) { t.low=Mathf.Min(t.low,over); t.high=Mathf.Max(t.high,over); }
            if(over is >.45f or <-.3f && floats++%20==0 && floats<90)
            {
                int n=Physics.OverlapSphereNonAlloc(p,1.1f,around,~0,QueryTriggerInteraction.Collide);
                Note($"{t.name}: his feet are {over:0.00} m over the ground at {Spot3(p)}, beside him "+string.Join(", ",Enumerable.Range(0,n).Select(i=>around[i])
                    .Where(c=>!Mine(c) && !c.GetComponentInParent<WerewolfAI>()).Select(c=>FormattableString.Invariant($"{Whole(c)} up to {c.bounds.max.y:0.00}")).Distinct()));
            }
            strides?.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1:0.000},{2},{3:0.000},{4:0.000},{5:0.000},{6:0.00},{7:0.00},{8:0.000},{9:0.0},{10:0.0},{11:0.000},{12:0.000},{13:0.000},{14:0.00}",
                t.name,t.time,t.wolf.CurrentState,p.x,p.y,p.z,speed,gap,over,body.eulerAngles.y,step.sqrMagnitude>1e-6f ? Quaternion.LookRotation(step).eulerAngles.y : float.NaN,paw,Feet.x,Feet.z,legs));
            t.last=p;
            t.way=step;
            t.speed=speed;
        }

        // The wolf stands at the beginning of the line, the player so many metres further on. Nobody has seen anybody yet.
        IEnumerator OnYourMarks(string name,IReadOnlyList<Vector3> line,float ahead,Action<Stride> told)
        {
            guarded=true;
            Unbitten();
            EmptyPockets();
            var wolf=Wolf;
            Need(name+": he is out",wolf);
            Shoes(wolf);
            stroll.Invoke(wolf,null);
            Away(wolf);
            legs=ahead;
            floats=0;
            Put(line,legs);
            yield return Frames(3);
            Need(name+": he stands there",Bring(wolf,line[0]));
            On(line,0,out var way);
            wolf.transform.rotation=Quaternion.LookRotation(way);
            Lamp(true);
            yield return null;
            told(new Stride {name=name,wolf=wolf,last=wolf.transform.position});
        }

        void Sets(Stride t) => alarm.Invoke(t.wolf,new object[]{Body,Me.transform.position,"test"});

        // One runs, the other one comes after him, until he is bitten or the time is over.
        IEnumerator Flees(Stride t,IReadOnlyList<Vector3> line,float pace,float seconds,Action<bool> told)
        {
            int hits=State.TestData.hits;
            float length=Long(line);
            Sets(t);
            while(t.time<seconds && State.TestData.hits==hits)
            {
                legs=Mathf.Min(length,legs+pace*Time.deltaTime);
                Put(line,legs);
                yield return null;
                Mark(t,Remaining(t.wolf.transform.position));
            }
            told(State.TestData.hits>hits);
        }

        // Every number of a run, and what must be true of every run.
        void Judge(Stride t,bool caught)
        {
            string n=t.name;
            Measure(n+": time for 20 m",t.twenty,"s");
            Measure(n+": top speed",t.top,"m/s");
            Measure(n+": he was at his heels after",t.time,"s");
            Measure(n+": longest time on one spot",t.stood,"s");
            Measure(n+": longest time at a crawl",t.slowest,"s");
            Measure(n+": longest time without getting nearer",t.lags,"s");
            Measure(n+": mean speed of the chase",t.chase>0 ? t.ran/t.chase : 0,"m/s");
            Measure(n+": sharpest turn",t.turn,"degrees/s");
            Measure(n+": looks past his way by at most",t.crab,"degrees");
            Measure(n+": looks past his way by",t.moving>0 ? t.crabs/t.moving : 0,"degrees");
            Measure(n+": hardest brake",t.brake,"m/s2");
            Measure(n+": hardest start",t.kick,"m/s2");
            Measure(n+": lowest over the ground",t.low,"m");
            Measure(n+": highest over the ground",t.high,"m");
            Paws(t);
            Check(n+": he gets him",caught,$"{t.time:0.0} s, {How(t.wolf)}, {Navigation(t.wolf)}",false);
            Check(n+": he does not stand still on the way",t.stood<=.7f,$"{t.stood:0.00} s at {Spot3(t.stoodAt)}",false);
            Check(n+": no corner makes him crawl",t.slowest<=.7f,$"{t.slowest:0.00} s under 2.5 m/s at {Spot3(t.slowAt)}",false);
            // Round the cabin the way between them grows and shrinks with every side of it. His curve at full speed is as wide as the yard, a lap takes him 7.3 s:
            // after one lap he has to be nearer.
            // Among trees he may take the wrong side of one. He is faster, and after some seconds he is there again.
            Check(n+": he gets nearer all the time",t.lags<(n=="round the cabin" ? 7.5f : n=="round trees" ? 6.5f : 4),$"{t.lags:0.0} s without it at {Spot3(t.lagsAt)}",false);
            Check(n+": his feet are on the ground",t.low>-.3f && t.high<.45f,$"{t.low:0.00} to {t.high:0.00} m",false);
        }

        // His place may hang over the ground by the thickness of a step, his paws may not. In a leap all four are in the air for a moment.
        void Paws(Stride t)
        {
            if(t.steps==0) return;
            Measure(t.name+": his lowest paw is at least",t.under,"m over the ground");
            Measure(t.name+": his lowest paw is at most",t.above,"m over the ground");
            Measure(t.name+": his lowest paw is as a rule",t.soles/t.steps,"m over the ground");
            Measure(t.name+": his paws hang in the air or in the ground for",100f*t.off/t.steps,"% of the time");
            Check(t.name+": his paws are on the ground",t.off<=t.steps*.04f && t.soles/t.steps<.14f,
                $"{100f*t.off/t.steps:0} % of the time they are not, {t.under:0.00} to {t.above:0.00} m, as a rule {t.soles/t.steps:0.00} m",false);
        }

        // From the moment he should stand until he stands.
        IEnumerator Slides(Stride t,string what)
        {
            float speed=t.speed,time=0,rest=0;
            var from=t.wolf.transform.position;
            while(time<2.5f && rest<.1f)
            {
                yield return null;
                Mark(t,99);
                time+=Time.deltaTime;
                rest=t.speed<.25f ? rest+Time.deltaTime : 0;
            }
            Measure($"{what}: he comes with",speed,"m/s");
            Measure($"{what}: he slides",Flat(from,t.wolf.transform.position),"m");
            Measure($"{what}: he stands after",time-rest,"s");
            Check($"{what}: he stops",rest>=.1f && Flat(from,t.wolf.transform.position)<4.5f,$"{Flat(from,t.wolf.transform.position):0.0} m, {t.speed:0.0} m/s after {time:0.0} s",false);
        }

        // --- the runs ----------------------------------------------------------------------------------------------

        IEnumerator StraightOn()
        {
            var line=Stretch(60,36);
            Stride t=null;
            bool caught=false;
            yield return OnYourMarks("straight on",line,9,s=>t=s);
            Measure("straight on: length",Long(line),"m");
            yield return Flees(t,line,Legs,16,b=>caught=b);
            Judge(t,caught);
            Around("straight on: he is as fast as he is meant to be",t.top,8.3*CampaignRules.Wolf(CampaignRules.Rule(Day.CurrentDay),State.World).speed,.7);
            Check("straight on: he gets going",t.twenty is >1.8f and <3.8f,$"{t.twenty:0.0} s for the first 20 m",false);
        }

        IEnumerator RoundTheCabin()
        {
            var home=State.Home.transform.position;
            var line=new List<Vector3>();
            var leg=new List<Vector3>();
            for(int k=0;k<=24;k++)
            {
                var p=home+Quaternion.Euler(0,k*30,0)*Vector3.forward*7.2f;
                if(!State.Ground(p,out var floor) || !NavMesh.SamplePosition(floor,out var hit,2.5f,NavMesh.AllAreas)) continue;
                if(line.Count==0) { line.Add(hit.position); continue; }
                if(Route(line[^1],hit.position,leg) && Long(leg)<20) line.AddRange(leg);
            }
            Need("a way round the cabin",Long(line)>70,$"{Long(line):0} m, {line.Count} corners");
            Measure("round the cabin: length",Long(line),"m");
            Stride t=null;
            bool caught=false;
            yield return OnYourMarks("round the cabin",line,9,s=>t=s);
            yield return Flees(t,line,Legs,22,b=>caught=b);
            Judge(t,caught);
        }

        // Left and right between the trunks, where the forest is thick.
        IEnumerator RoundTrees()
        {
            var dice=new System.Random(8);
            var home=State.Home.transform.position;
            List<Vector3> best=null;
            for(int k=0;k<900 && (best==null || best.Count<26);k++)
            {
                var a=new Vector3((float)dice.NextDouble()*700-350,0,(float)dice.NextDouble()*700-350);
                if(Flat(a,home)<80 || Flat(a,Hunt.Lair)<80 || State.Grid.locations.Any(s=>Flat(s.transform.position,a)<60)) continue;
                var way=Quaternion.Euler(0,(float)dice.NextDouble()*360,0)*Vector3.forward;
                var line=new List<Vector3>();
                var leg=new List<Vector3>();
                bool good=true;
                for(int i=0;i<7 && good;i++)
                {
                    var p=a+way*(i*8.5f)+Vector3.Cross(Vector3.up,way)*(i%2==0 ? 3.2f : -3.2f);
                    if(!State.Ground(p,out var floor) || !NavMesh.SamplePosition(floor,out var hit,2,NavMesh.AllAreas) || line.Count>0 && !Leads(line[^1],hit.position,leg)) good=false;
                    else if(line.Count==0) line.Add(hit.position);
                    else line.AddRange(leg);
                }
                if(good && Long(line)<90 && (best==null || line.Count>best.Count)) best=line;
            }
            Need("a thick piece of forest",best!=null);
            Note($"{best.Count} corners at {Spot3(best[0])}");
            Measure("round trees: length",Long(best),"m");
            Stride t=null;
            bool caught=false;
            yield return OnYourMarks("round trees",best,9,s=>t=s);
            yield return Flees(t,best,Legs,18,b=>caught=b);
            Judge(t,caught);
        }

        bool Leads(Vector3 from,Vector3 to,List<Vector3> corners)
        {
            corners.Clear();
            path??=new NavMeshPath();
            if(!NavMesh.CalculatePath(from,to,NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete) return false;
            corners.AddRange(path.corners.Skip(1));
            return corners.Count>0 && Long(corners)<Flat(from,to)*1.5f+2;
        }
        NavMeshPath path;

        IEnumerator UpAndDown()
        {
            var dice=new System.Random(11);
            var home=State.Home.transform.position;
            List<Vector3> best=null;
            float rise=0;
            for(int k=0;k<6000;k++)
            {
                var a=new Vector3((float)dice.NextDouble()*800-400,0,(float)dice.NextDouble()*800-400);
                var b=a+Quaternion.Euler(0,(float)dice.NextDouble()*360,0)*Vector3.forward*32;
                if(Flat(a,home)<60 || Flat(b,home)<60 || !State.Ground(a,out a) || !State.Ground(b,out b) || b.y-a.y<rise+.3f || b.y-a.y>17) continue;
                // As steep as a person still runs, everywhere.
                float before=a.y;
                bool even=true;
                for(int i=1;i<=16 && even;i++) even=State.Ground(Vector3.Lerp(a,b,i/16f),out var floor) && Mathf.Abs(floor.y-before)<1.35f && (before=floor.y)>-99;
                if(!even || !Clean(a,b,out var line)) continue;
                best=line;
                rise=b.y-a.y;
            }
            Need("a slope",best!=null && rise>4,$"{rise:0.0} m on 32");
            Measure("up a slope: degrees",Mathf.Atan(rise/32)*Mathf.Rad2Deg,"degrees");
            foreach(bool up in new[]{true,false})
            {
                string name=up ? "up a slope" : "down a slope";
                if(!up) best.Reverse();
                Stride t=null;
                bool caught=false;
                yield return OnYourMarks(name,best,8,s=>t=s);
                yield return Flees(t,best,Legs*.8f,14,b=>caught=b);
                Judge(t,caught);
            }
        }

        IEnumerator GrowlStops()
        {
            var line=Stretch(54,36);
            Stride t=null;
            yield return OnYourMarks("the growl",line,Long(line),s=>t=s);
            Lamp(false);
            t.wolf.Lure(line[^1],30);
            Need("he runs there",t.wolf.CurrentState==WerewolfState.Lured,How(t.wolf));
            for(float far=0;t.time<9 && far<11;far+=t.speed*Time.deltaTime) { yield return null; Mark(t,99); }
            Check("he is at a run",t.speed>4,$"{t.speed:0.0} m/s",false);
            Lamp(true);
            Sets(t);
            float from=t.time;
            yield return Slides(t,"the growl");
            while(t.wolf.CurrentState==WerewolfState.Alert && t.time-from<3) { yield return null; Mark(t,99); }
            Measure("the growl: it takes",t.time-from,"s");
            Same("the growl: then he comes",t.wolf.CurrentState,WerewolfState.Chase);
            Paws(t);
        }

        IEnumerator StandsStill()
        {
            var line=Stretch(48,30);
            Stride t=null;
            bool caught=false;
            yield return OnYourMarks("the strike",line,Long(line),s=>t=s);
            Sets(t);
            int hits=State.TestData.hits;
            float reach=0,speed=0;
            while(t.time<14 && State.TestData.hits==hits)
            {
                yield return null;
                Mark(t,Flat(t.wolf.transform.position,Feet));
                if(Flat(t.wolf.transform.position,Feet)<2.4f) { if(reach==0) speed=t.speed; reach+=Time.deltaTime; }
            }
            caught=State.TestData.hits>hits;
            float at=Flat(t.wolf.transform.position,Feet);
            Measure("the strike: he arrives with",speed,"m/s");
            Measure("the strike: from his arrival to the bite",reach,"s");
            Measure("the strike: he bites from",at,"m");
            for(float s=0;s<.8f;s+=Time.deltaTime) { yield return null; Mark(t,99); }
            Measure("the strike: closest to the middle of the victim",t.near,"m");
            Judge(t,caught);
            Check("the strike: he does not run through him",t.near>.75f,$"{t.near:0.00} m",false);
        }

        IEnumerator IntoTrap()
        {
            if(!Owned) { Note("this build has no bear trap in its catalogue"); yield break; }
            var line=Stretch(48,30);
            Stride t=null;
            // On the last metres, where he comes straight on and no longer along the road.
            yield return OnYourMarks("the trap",line,Long(line)-10,s=>t=s);
            Lamp(false);
            var before=Traps(CampaignState.Armed);
            Need("a trap in the hand",Hold("Trap"));
            Look(Feet+Me.transform.forward*2);
            Click();
            yield return Frames(3);
            string id=Traps(CampaignState.Armed).Except(before).FirstOrDefault();
            Need("it is set",id!=null);
            var trap=State.PoseOf(id).position;
            Measure("the trap: beside his way",DistanceToLine(line,trap),"m");
            Put(line,Long(line));
            Lamp(true);
            stroll.Invoke(t.wolf,null);
            Need("he stands there",Bring(t.wolf,line[0]));
            yield return null;
            Sets(t);
            while(t.time<14 && t.wolf.CurrentState!=WerewolfState.Stunned) { yield return null; Mark(t,Flat(t.wolf.transform.position,Feet)); }
            Need("the trap: it has him",t.wolf.CurrentState==WerewolfState.Stunned,$"{How(t.wolf)}, {Flat(t.wolf.transform.position,trap):0.0} m from it");
            float from=t.time;
            yield return Slides(t,"the trap");
            Measure("the trap: he stands beside it",Flat(t.wolf.transform.position,trap),"m");
            Check("the trap: it holds him where it lies",Flat(t.wolf.transform.position,trap)<1.6f,$"{Flat(t.wolf.transform.position,trap):0.0} m",false);
            Inside();
            while(t.wolf.CurrentState==WerewolfState.Stunned && t.time-from<20) { yield return null; Mark(t,99); }
            Around("the trap: it holds him",t.time-from,CampaignRules.TrapWolf,.6);
            var stood=t.wolf.transform.position;
            for(float s=0;s<8 && Flat(stood,t.wolf.transform.position)<3;s+=Time.deltaTime) { yield return null; Mark(t,99); }
            Check("the trap: then he goes on",Flat(stood,t.wolf.transform.position)>=3,$"{How(t.wolf)}, {Navigation(t.wolf)}",false);
            State.TestLevel(id,0);
        }

        static float DistanceToLine(IReadOnlyList<Vector3> line,Vector3 p)
        {
            float least=float.PositiveInfinity;
            for(float s=0;s<Long(line);s+=.1f) least=Mathf.Min(least,Flat(On(line,s,out _),p));
            return least;
        }

        IEnumerator FlareStops()
        {
            var line=Stretch(48,30);
            Stride t=null;
            yield return OnYourMarks("the flare",line,Long(line),s=>t=s);
            Need("a flare in the hand",Hold("Flare") && Pick("Flare"));
            Sets(t);
            while(t.time<14 && Flat(t.wolf.transform.position,Feet)>10) { yield return null; Mark(t,Flat(t.wolf.transform.position,Feet)); }
            Aim(t.wolf);
            Click();
            float from=t.time;
            while(t.time-from<1 && t.wolf.CurrentState!=WerewolfState.Stunned) { yield return null; Mark(t,Flat(t.wolf.transform.position,Feet)); }
            Need("the flare: it blinds him",t.wolf.CurrentState==WerewolfState.Stunned,How(t.wolf));
            Measure("the flare: it works after",t.time-from,"s");
            yield return Slides(t,"the flare");
            Check("the flare: he does not reach him",Flat(t.wolf.transform.position,Feet)>3,$"{Flat(t.wolf.transform.position,Feet):0.0} m",false);
            while(t.wolf.CurrentState==WerewolfState.Stunned && t.time-from<20) { yield return null; Mark(t,99); }
            Measure("the flare: he is dazed for",t.time-from,"s");
            Check("the flare: his feet are on the ground",t.low>-.3f && t.high<.45f,$"{t.low:0.00} to {t.high:0.00} m",false);
            Paws(t);
        }
    }
}
