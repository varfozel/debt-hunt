using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Ten forests: one for every condition, the first screen's own, and codes that look unusual.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> World()
        {
            Quick();
            yield return Must("codes",60,Codes());
            foreach(int seed in codes.ToArray())
            {
                yield return Chapter("world "+seed);
                yield return Must($"{seed}: grows",900,Enter(seed));
                yield return Do($"{seed}: the player stands",30,Arrived(seed));
                yield return Do($"{seed}: every thing is there",60,EverythingIsThere());
                yield return Do($"{seed}: safe, bell and binoculars stand free",120,StandFree());
                yield return Do($"{seed}: fence",120,Fence());
                yield return Do($"{seed}: roads and ways",400,Ways());
                yield return Do($"{seed}: signposts",30,Signposts());
                yield return Do($"{seed}: every thing answers",400,AllInReach());
                yield return Do($"{seed}: every find can be picked up",600,AllFinds());
                yield return Do($"{seed}: leave",120,LeaveIfInside());
                yield return Do($"{seed}: memory",60,Memory(seed));
            }
        }

        readonly List<int> codes=new();
        readonly List<long> memory=new();

        IEnumerator Codes()
        {
            Need("the session is there",session);
            var recipe=session.Grid.recipe;
            // "-dhcodes 111,103" plays only these, to look at one forest again.
            if(Argument("-dhcodes") is string only)
            {
                codes.AddRange(only.Split(',').Select(s=>int.Parse(s,CultureInfo.InvariantCulture)));
                yield break;
            }
            codes.Add(report.seed);
            foreach(WorldCondition condition in Enum.GetValues(typeof(WorldCondition)))
            {
                int seed=101;
                while(seed<400 && WorldCampaign.Create(recipe,seed).Condition!=condition) seed++;
                if(Check("some code gives: "+condition,seed<400,seed)) codes.Add(seed);
            }
            // The menu draws any whole number, also a negative one.
            codes.Add(-1);
            codes.Add(int.MinValue);
            Note("codes: "+string.Join(" ",codes));
            yield break;
        }

        IEnumerator Arrived(int seed)
        {
            var start=Feet;
            yield return Wait(1.5f);
            if(!Check("stands on the ground",Standing(out var why),why)) yield return Falling(start);
            else Same("nothing stands where he started",Crowd(start,false),"nothing");
            Check("inside the fence",Flat(Feet,State.Home.transform.position)<State.Scenery.Ring,$"{Flat(Feet,State.Home.transform.position):0.0} m from the cabin");
            var recipe=State.Grid.recipe;
            Same("the world has its own code",recipe.seed,seed);
            Same("and its condition",State.World,WorldCampaign.Create(recipe,seed).Condition);
            Note($"{State.World}: {CampaignRules.Note(State.World)}");
            Around("fuel at the start",State.TestFuel,State.World==WorldCondition.ShortFuel ? 0 : CampaignRules.StartFuel,.01);
            Same("price of a canister",State.Price(0),CampaignRules.Shop[0].price*(State.World==WorldCondition.ShortFuel ? 2 : 1));
            Same("due on the third day",CampaignRules.Due(Bank.TargetDebt,3,State.World),State.DueNow);
            Need("the hunt is ready",Hunt && Hunt.Ready);
            Navigable();
            Measure("from the lair to the cabin",Flat(Hunt.Lair,State.Home.transform.position),"m");
            Check("the lair is far enough",Flat(Hunt.Lair,State.Home.transform.position)>=80);
        }

        // The ground gave way. Is it there for a ray, is something else in the way, and what makes it firm again?
        IEnumerator Falling(Vector3 start)
        {
            var tile=State.Grid.At(start);
            var floor=tile.GetComponent<TerrainCollider>();
            float height=tile.surface.SampleHeight(start)+tile.transform.position.y;
            var ray=new Ray(new Vector3(start.x,height+6,start.z),Vector3.down);
            Note(FormattableString.Invariant($"he started at {start.x:0.00} {start.y:0.00} {start.z:0.00}, ground {height:0.00}, tile {tile.Id}, collider on {floor.enabled}, its own data {floor.terrainData==tile.surface.terrainData}, {floor.bounds.min.y:0.0} to {floor.bounds.max.y:0.0}, layer {tile.gameObject.layer}"));
            Note("a ray at the ground: "+(floor.Raycast(ray,out var own,40) ? FormattableString.Invariant($"{own.point.y:0.00}") : "nothing")+
                ", a ray at everything: "+(Physics.Raycast(ray,out var any,40,~0,QueryTriggerInteraction.Ignore) ? FormattableString.Invariant($"{Whole(any.collider)} at {any.point.y:0.00}") : "nothing"));
            Note("he would stand in: "+Crowd(start,false));
            foreach(var (what,cure) in new (string,Action)[]
            {
                ("nothing done",null),
                ("after SyncTransforms",()=>Physics.SyncTransforms()),
                ("after the collider was off and on",()=>{ floor.enabled=false; floor.enabled=true; }),
                ("after its data was set again",()=>{ var data=floor.terrainData; floor.terrainData=null; floor.terrainData=data; }),
                ("five metres beside",()=>start+=Vector3.right*5)
            })
            {
                cure?.Invoke();
                Hull.enabled=false;
                Me.transform.position=start+Vector3.up*.1f;
                Hull.enabled=true;
                yield return Wait(.25f);
                Note(FormattableString.Invariant($"{what}: {Feet.y-start.y:0.00} m from where he stood, grounded {Me.IsGrounded}"));
            }
            Note("everything near: "+Crowd(start));
        }

        // What a body standing there would be inside of, with its layer: whoever starts in something is pushed out of it, and be it downwards.
        string Crowd(Vector3 foot,bool sync=true)
        {
            float r=Hull.radius;
            if(sync) Physics.SyncTransforms();
            var all=Physics.OverlapCapsule(foot+Vector3.up*(r+.02f),foot+Vector3.up*(Hull.height-r),r+.02f,~0,QueryTriggerInteraction.Collide);
            var names=all.Where(c=>!Mine(c)).Select(c=>
            {
                var b=c.bounds;
                return FormattableString.Invariant($"{Whole(c)} [{c.GetType().Name}, layer {c.gameObject.layer}, {b.min.x:0.0} {b.min.y:0.0} {b.min.z:0.0} to {b.max.x:0.0} {b.max.y:0.0} {b.max.z:0.0}]");
            }).ToArray();
            return names.Length>0 ? string.Join("; ",names) : "nothing";
        }

        // --- fence ------------------------------------------------------------------------------------

        IEnumerator Fence()
        {
            var home=State.Home.transform.position;
            float ring=State.Scenery.Ring;
            Check("there is a gate",State.Scenery.Gates.Count>0,State.Scenery.Gates.Count);
            Warp(Doorstep());
            yield return null;
            // Something as wide as a wolf's shoulders tries every half a degree, low and high.
            var agent=WerewolfAI.All[0].GetComponent<NavMeshAgent>();
            float shoulder=Mathf.Clamp(agent.radius*agent.transform.lossyScale.x*.8f,.25f,.6f);
            var open=new List<float>();
            for(float a=0;a<360;a+=.5f)
            {
                var way=Quaternion.Euler(0,a,0)*Vector3.forward;
                if(!State.Ground(home+way*ring,out var floor)) { open.Add(a); continue; }
                bool Passes(float height) => !Physics.SphereCast(floor+way*1.6f+Vector3.up*height,shoulder,-way,out _,3.2f,~0,QueryTriggerInteraction.Ignore);
                if(Passes(shoulder+.12f) && Passes(1.3f)) open.Add(a);
            }
            int leaks=0;
            foreach(float a in open)
            {
                var p=home+Quaternion.Euler(0,a,0)*Vector3.forward*ring;
                if(State.Scenery.Gates.Any(g=>Flat(g.position,p)<g.width*.5f+.4f)) continue;
                leaks++;
                if(leaks<5) Check("the fence is closed",false,FormattableString.Invariant($"a wolf fits through at {p.x:0.0} {p.z:0.0}, {a:0.0} degrees"));
            }
            if(leaks==0) Check("the fence is closed, except for the gates",true,$"{open.Count*.5f*Mathf.Deg2Rad*ring:0.0} m of gates");
            foreach(var gate in State.Scenery.Gates)
            {
                // The middle of a gap for two roads lies more than a metre inside the ring.
                float bearing=Mathf.Atan2(gate.position.x-home.x,gate.position.z-home.z)*Mathf.Rad2Deg;
                Check("a gate is open",open.Any(a=>Mathf.Abs(Mathf.DeltaAngle(a,bearing))<3),FormattableString.Invariant($"{gate.position.x:0.0} {gate.position.z:0.0}, {gate.width:0.0} m wide"));
            }

            // The same for the wolf's own map, with and without current.
            Need("the yard is on the map",NavMesh.SamplePosition(Doorstep(),out var yard,2.5f,NavMesh.AllAreas),Doorstep());
            foreach(bool live in new[]{false,true})
            {
                State.TestTank(CampaignRules.TankSize);
                string id=State.Home.Socket("generator");
                if(State.On(CampaignState.Power)!=live) { State.Use(id,Near(id)); }
                yield return Frames(6);
                Need(live ? "the current is on" : "the current is off",State.On(CampaignState.Power)==live);
                int found=0,all=0;
                var path=new NavMeshPath();
                for(int a=0;a<360;a+=20)
                {
                    var p=home+Quaternion.Euler(0,a,0)*Vector3.forward*(ring+5);
                    if(!State.Ground(p,out var floor) || !NavMesh.SamplePosition(floor,out var hit,2.5f,NavMesh.AllAreas) || Flat(hit.position,home)<ring+1.5f) continue;
                    all++;
                    if(NavMesh.CalculatePath(hit.position,yard.position,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete) found++;
                }
                if(live) Same("no way in while the current is on",found,0);
                else Check("ways in without current",all>8 && found>=all*3/4,$"{found} of {all}");
            }
            State.Use(State.Home.Socket("generator"),Near(State.Home.Socket("generator")));
            yield return Frames(6);
        }

        // --- roads -------------------------------------------------------------------------------------

        IEnumerator Ways()
        {
            foreach(var road in State.Grid.routes)
                Check($"road {road.from} to {road.to} has a middle",road.points.Length>=3,road.points.Length);
            var gate=State.Scenery.Gates[0];
            Need("the gate is on the map",NavMesh.SamplePosition(gate.position+gate.rotation*Vector3.forward*3,out var start,3,NavMesh.AllAreas));
            routes??=new HuntRoutes(State.Grid);
            var legs=new List<Vector3>();
            double worst=0;
            foreach(var site in State.Grid.locations.Where(l=>l && l.kind!=Kind.Base).ToArray())
            {
                string name=CampaignState.PlaceName(site.kind);
                var goals=site.entrances.Length>0 ? site.entrances : new[]{Vector3.zero};
                int reached=0;
                float length=0;
                foreach(var local in goals)
                {
                    if(!NavMesh.SamplePosition(site.transform.TransformPoint(local),out var goal,3,NavMesh.AllAreas)) continue;
                    // The best of three: another program on this PC may take the time of one search, hardly that of all.
                    bool way=false;
                    double least=1e9;
                    for(int i=0;i<3 && least>.03;i++)
                    {
                        double from=Real;
                        way=routes.Plan(start.position,goal.position,legs);
                        least=Math.Min(least,Real-from);
                    }
                    worst=Math.Max(worst,least);
                    if(!way) continue;
                    reached++;
                    var at=start.position;
                    length=0;
                    foreach(var leg in legs) { length+=Vector3.Distance(at,leg); at=leg; }
                }
                if(Check($"{name} can be reached on foot",reached>0,$"{reached} of {goals.Length} entrances")) Measure("way to "+name,length,"m");
                yield return null;
            }
            Measure("longest search for a way",worst*1000,"ms");
            Check("a search does not stop the game",worst<.05,$"{worst*1000:0} ms");
        }

        IEnumerator Signposts()
        {
            int wanted=0;
            foreach(var road in State.Grid.routes)
                foreach(var end in new[]{road.from,road.to})
                    if(end is WorldGrid.Site.Base or WorldGrid.Site.Junction && road.points.Length>=3) wanted++;
            var posts=FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None).Where(c=>c.name=="DH_WAYPOST_V01").ToArray();
            Check("signposts where roads begin",posts.Length>0 && posts.Length<=wanted && posts.Length>=wanted-1,$"{posts.Length} posts, {wanted} beginnings");
            foreach(var post in posts)
            {
                var lines=post.GetComponentsInChildren<TextMeshPro>().Select(t=>t.text).ToArray();
                // At home one board only names the cabin, it needs no distance.
                int far=lines.Count(l=>l.Any(char.IsDigit));
                Check("a post says where",far>0 && lines.Length-far<2 && lines.All(l=>l.Count(char.IsLetter)>2),string.Join(" | ",lines));
                State.Ground(post.transform.position,out var floor);
                Around("a post stands on the ground",post.transform.position.y-floor.y,0,.35);
            }
            yield break;
        }

        IEnumerator Memory(int seed)
        {
            yield return Done(Resources.UnloadUnusedAssets());
            GC.Collect();
            yield return null;
            memory.Add(Profiler.GetTotalAllocatedMemoryLong());
            Measure($"memory after {seed}",memory[^1]/1048576.0,"MB");
            // The first generated world stays around as a cache, later ones must not add to it.
            if(memory.Count>3) Check("forests do not pile up",memory[^1]<memory[1]*1.15+(64<<20),$"{memory[1]>>20} MB after the second, {memory[^1]>>20} MB now");
        }
    }
}
