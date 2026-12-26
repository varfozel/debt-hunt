using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Job=DebtHunt.World.CampaignRules.Job;
using Task=DebtHunt.World.CampaignRules.Work;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // Everything the forest offers besides loot: work from the radio, finds, traps, the safe, fittings for the cabin, a swap, a bell.
    internal sealed partial class CampaignAutotest
    {
        static FieldInfo Secret(string name) => typeof(CampaignState).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly FieldInfo byDay=Secret("light"),byNight=Secret("dark"),choking=Secret("choke"),talking=Secret("talk"),jamming=Secret("jamAt");
        const string DayWork="work/day",NightWork="work/night";
        static string WorkLevel(bool night) => night ? NightWork : DayWork;
        string Bench => State.Home.Socket("sale");

        IEnumerable<Step> Extras()
        {
            Quick();
            OpenTrack();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the inner names are the same",5,InnerNames());
            yield return Do("the clock waits",5,Still());
            yield return Do("safe, bell and binoculars stand free",120,StandFree());
            yield return Do("the safe stays shut",60,SafeShut());
            yield return Do("four notes, four numbers, one safe",300,SafeOpens());
            yield return Do("what the cabin can be given",200,FitOut());
            yield return Do("rusty traps",300,WildTraps());
            yield return Do("a trap of his own",200,OwnTraps());
            yield return Do("the trader's swap",200,Swaps());
            yield return Do("the bell by day",200,BellByDay());
            yield return Do("binoculars",60,Glass());
            yield return Do("a whistle",60,WhistleBlown());
            yield return Do("the container that is not empty",60,Scratched());
            yield return Do("day 1: the work the radio has",300,TodaysWork(false));
            yield return Do("every kind of work by day",1500,EveryWork(false));
            for(int day=2;day<=5;day++)
            {
                yield return Must($"dawn {day}",300,Tomorrow());
                if(day==2) yield return Do("day 2: an hour on the bunk",120,SleptByDay());
                if(day==3) yield return Do("day 3: nobody sleeps while the collector is here",60,TooExciting("the collector is here",()=>State.CollectorHere));
                yield return Do($"day {day}: what lies about",300,Finds());
                yield return Do($"day {day}: the work of the day",900,TodaysWork(false));
                if(day==3) yield return Do("day 3: nobody frees the log",200,SawDies());
                if(day==4) yield return Do("day 4: a running saw is saved",600,SawSaved());
                if(day==4) yield return Do("day 4: two relics in his bed",120,LayRelics());
                if(day==5) yield return Must("day 5: asleep until dusk",300,AsleepUntilDusk());
                else yield return Must($"night {day}",60,Evening());
                if(day==2) yield return Do("night 2: every kind of work after dark",3000,EveryWork(true));
                if(day==2) yield return Do("night 2: watching him through the wire is no work",120,ThroughTheWire());
                if(day==3) yield return Do("night 3: the generator chokes",120,Choked());
                if(day==3) yield return Do("night 3: the radio talks",120,RadioTalks());
                if(day==4) yield return Do("night 4: he stays at home",300,FedAndHome());
                if(day==4) yield return Do("night 4: what gets a sleeper up",200,SleptByNight());
                if(day==5) yield return Do("night 5: mushrooms on a stick",300,Roasted());
                yield return Do($"night {day}: the work of the night",900,TodaysWork(true));
                yield return Do($"night {day}: saved and loaded",900,SameAgain());
            }
            yield return Must("dawn 6: asleep until the morning",600,AsleepUntilDawn());
            yield return Do("day 6: two relics in his bed",120,LayRelics());
            yield return Must("night 6",60,SiegeOfOne());
            yield return Do("night 6: nobody sleeps in the siege",60,TooExciting("in the siege",()=>CampaignRules.Rule(Day.CurrentDay)==NightRule.Siege));
            yield return Do("the siege is not paid to the dead",900,SiegeUnpaid());
            yield return Do("the siege is paid in the morning",900,SiegePaid());
        }

        IEnumerator InnerNames()
        {
            Need("fields of the state",byDay!=null && byNight!=null && choking!=null && talking!=null && jamming!=null);
            Same("nothing of the new content is without its device",string.Join(" ",new[]{State.Home.Socket("safe"),State.Key(Kind.Lookout,"glass"),
                State.Key(Kind.Settlement,"bell"),CampaignState.Crate,CampaignState.Pack}.Concat(CampaignState.TrapIds).Where(id=>!Device(id))),"");
            yield break;
        }

        // Without the wolves of the night test: they are somewhere else, and nobody dies of a job.
        IEnumerator Tomorrow()
        {
            guarded=true;
            Inside();
            int day=Day.CurrentDay;
            Day.SetPaused(false);
            Day.ForceStartNextDay();
            yield return Frames(3);
            Same("a new day",Day.CurrentDay,day+1);
            // The collector takes his share by himself while the test is busy elsewhere.
            if(CampaignRules.IsVisit(Day.CurrentDay)) Money(State.DueNow+600);
            Day.SetPaused(true);
            EmptyPockets();
            Unbitten();
            foreach(string id in new[]{DayWork,NightWork}) Same(id+" starts over",State.Level(id)+State.Level(id+"/done"),0f);
        }

        // Pay that arrives with a delay of two seconds is announced, the money is there at once.
        IEnumerator Paid(string what,bool night,int pay,Func<IEnumerator> deed,bool more=false)
        {
            int before=Bank.CurrentMoney,since=said.Count;
            yield return deed();
            yield return Frames(3);
            int got=Bank.CurrentMoney-before;
            Check(what+": paid",State.WorkDone(night) && (more ? got>pay : got==pay),$"${got} instead of ${pay}{(more ? " and the goods" : "")}, {State.WorkHave(night)} of {State.Work(night).need}, done {State.WorkDone(night)}");
            yield return Wait(3);
            Spoke(what+": the radio says so",since,"$"+pay);
            int after=Bank.CurrentMoney;
            Same(what+": only once",after-before,got);
        }

        static string Title(Task w) => $"{w.job}{(w.prefab==null ? "" : " "+w.prefab)}{((int)w.place==0 ? "" : " "+(Kind)(int)w.place)} x{w.need} ${w.pay}";

        IEnumerator TodaysWork(bool night)
        {
            var w=State.Work(night);
            Same("the same offer for everybody",Title(w),Title(night ? CampaignRules.ByNight(State.Grid.recipe.Stream(WorldRecipe.Domain.Work),Day.CurrentDay,State.World,State.Scenery.Bell) :
                CampaignRules.ByDay(State.Grid.recipe.Stream(WorldRecipe.Domain.Work),Day.CurrentDay)));
            Note((night ? "tonight: " : "today: ")+Title(w)+": "+State.WorkText(night));
            if(w.job==Job.None) { Check("no work only where none is meant",night && Day.CurrentDay==1); yield break; }
            if(State.WorkDone(night) || State.WorkHave(night)>0)
            {
                Note("an earlier step has done some of it, so it starts over");
                State.TestLevel(WorkLevel(night),0);
                State.TestLevel(WorkLevel(night)+"/done",0);
                Ready(w,night);
            }
            Check("it can be done with what lies in the forest",Possible(w,out string why),why);
            yield return Perform(w,night);
        }

        // As much as lies about, not counting what the test itself has used up.
        bool Possible(Task w,out string why)
        {
            why="";
            if(w.prefab==null || w.job==Job.Case) return true;
            int there=State.TestItems.Values.Where(i=>Named(i,w.prefab) && !i.IsInInventory).Sum(i=>i.StackCount);
            why=$"{there} x {w.prefab} in the forest, {w.need} wanted";
            return there>=w.need;
        }

        IEnumerator EveryWork(bool night)
        {
            var kinds=new Dictionary<string,Task>();
            for(int stream=1;stream<4000;stream+=7)
                for(int day=1;day<=5;day++)
                {
                    var w=night ? CampaignRules.ByNight(stream*7919,day,State.World,State.Scenery.Bell) : CampaignRules.ByDay(stream*7919,day);
                    if(w.job!=Job.None && w.job!=Job.Power) kinds[Title(w)]=w;
                }
            Check(night ? "all kinds of work after dark" : "all kinds of work by day",kinds.Values.Select(w=>w.job).Distinct().Count()>=(night ? State.World==WorldCondition.Downpour ? 6 : 7 : 6),
                string.Join(", ",kinds.Keys));
            foreach(var pair in kinds.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                State.Work(night);
                (night ? byNight : byDay).SetValue(State,pair.Value);
                State.TestLevel(WorkLevel(night),0);
                State.TestLevel(WorkLevel(night)+"/done",0);
                Ready(pair.Value,night);
                yield return Frames(2);
                Check(pair.Key+": it says what to do",State.WorkText(night).Length>8,State.WorkText(night));
                English(pair.Key,State.WorkText(night));
                var goal=State.WorkPlace(night);
                Same(pair.Key+": it has a place on the map",goal.HasValue,pair.Value.job!=Job.Watch);
                if(goal.HasValue && (int)pair.Value.place>0)
                {
                    var site=State.SiteOf((Kind)(int)pair.Value.place);
                    Check(pair.Key+": and it is the right one",pair.Value.job==Job.Haul || Flat(goal.Value,site.transform.position)<site.radius+2,$"{Flat(goal.Value,site.transform.position):0} m away");
                }
                yield return Try(Perform(pair.Value,night),()=>{});
                EmptyPockets();
                guarded=true;
            }
        }

        // What an earlier job has used up today is there again.
        void Ready(Task w,bool night)
        {
            foreach(string key in new[]{State.Key(Kind.Sawmill,"saw"),State.Key(Kind.Camp,"fire"),State.Key(Kind.Settlement,"bell"),State.Key(Kind.Lookout,"lamp")}) Clocks.Remove(key);
            foreach(string key in new[]{State.Key(Kind.Sawmill,"done"),State.Key(Kind.Sawmill,"saw"),State.Key(Kind.Camp,"burnt"),State.Key(Kind.Camp,"fire"),State.Key(Kind.Radio,"mast"),
                State.Key(Kind.Settlement,"cooked"),State.Key(Kind.Settlement,"bell"),State.Key(Kind.Lookout,"lamp")}) State.TestLevel(key,0);
            if(night && w.job==Job.Case)
            {
                var site=State.SiteOf((Kind)(int)w.place);
                State.TestGive("Loot_MilitaryCase",site.transform.TransformPoint(site.loot[0]));
            }
        }

        // The hands of a player, and nothing else, do what the radio asks for.
        IEnumerator Perform(Task w,bool night)
        {
            string name=Title(w);
            EmptyPockets();
            Unbitten();
            switch(w.job)
            {
                case Job.Sell:
                    for(int i=1;i<w.need;i++)
                    {
                        Hold(w.prefab);
                        Use(Bench);
                        yield return Frames(2);
                        Same($"{name}: {i} of {w.need} counted",State.WorkHave(night),i);
                    }
                    Hold(w.prefab);
                    yield return Paid(name,night,w.pay,()=>Once(Bench),true);
                    break;
                case Job.Haul:
                    yield return CartHome();
                    for(int i=0;i<w.need;i++)
                    {
                        Hold(i%2==0 ? "Loot_ScrapMetal" : "Loot_OldTools");
                        Use(State.Key(Kind.Settlement,"cart"));
                        yield return Frames(2);
                    }
                    Same(name+": loaded",State.CargoCount,w.need);
                    EmptyPockets();
                    yield return Paid(name,night,w.pay,()=>Once(Bench),true);
                    break;
                case Job.Read:
                    paused=true;
                    yield return Paid(name,night,w.pay,()=>Once(State.Home.Socket("note/"+(int)w.place)));
                    CampaignMenu.Close();
                    paused=false;
                    break;
                case Job.Trade:
                    Hold("Loot_SwampArtifact");
                    yield return Paid(name,night,w.pay,()=>Once(State.Key(Kind.Shelter,"buyer")),true);
                    break;
                case Job.Cook:
                    Hold("ForestMushroom",w.need-1);
                    Use(State.Key(Kind.Settlement,"kitchen"));
                    yield return Frames(2);
                    Same(name+": one too few changes nothing",Bag.CountUnits("forest_mushroom"),w.need-1);
                    Hold("ForestMushroom",2);
                    yield return Paid(name,night,w.pay,()=>Once(State.Key(Kind.Settlement,"kitchen")));
                    Same(name+": the rest stays in the pocket",Bag.CountUnits("forest_mushroom"),1);
                    break;
                case Job.Mast:
                    Hold("Loot_CopperCoil");
                    yield return Paid(name,night,w.pay,()=>Once(State.Key(Kind.Radio,"mast")));
                    break;
                case Job.Lamp:
                    yield return Paid(name,night,w.pay,()=>Once(State.Key(Kind.Lookout,"lamp")));
                    break;
                case Job.Fire:
                    yield return Paid(name,night,w.pay,()=>Once(State.Key(Kind.Camp,"fire")));
                    break;
                case Job.Saw:
                    Hold("Canister");
                    yield return Paid(name,night,w.pay,()=>Shift(night),true);
                    break;
                case Job.Bell:
                    yield return Paid(name,night,w.pay,()=>Once(State.Key(Kind.Settlement,"bell")));
                    yield return Until("he goes to the bell",20,()=>Hunt.Out.Any(x=>x.CurrentState is WerewolfState.Lured) || !Hunt.Out.Any(),()=>How(Wolf));
                    break;
                case Job.Listen:
                    yield return Paid(name,night,w.pay,ListenIn);
                    break;
                case Job.Watch:
                    yield return Paid(name,night,w.pay,()=>Beside(w.need));
                    break;
                case Job.Case:
                {
                    var box=State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && Named(p.Value,"Loot_MilitaryCase")).Select(p=>p.Value)
                        .OrderBy(i=>Flat(i.transform.position,State.SiteOf((Kind)(int)w.place).transform.position)).FirstOrDefault();
                    Need(name+": it lies there",box && Flat(box.transform.position,State.SiteOf((Kind)(int)w.place).transform.position)<State.SiteOf((Kind)(int)w.place).radius+4);
                    Grab(name+": it can be picked up",box);
                    yield return Frames(2);
                    Need(name+": it is in the hand",Pick("Loot_MilitaryCase"));
                    yield return Paid(name,night,w.pay,()=>Once(Bench),true);
                    break;
                }
            }
        }

        IEnumerator Once(string id) { Use(id); yield return Frames(2); }

        // Beside the saw until everything is sawn. The radio pays for all three parts or for nothing.
        IEnumerator Shift(bool night)
        {
            string saw=State.Key(Kind.Sawmill,"saw");
            Use(saw);
            yield return Frames(2);
            Need("the saw runs",State.On(saw));
            bool early=false;
            int freed=0;
            for(float t=0;t<130 && State.On(saw);t+=Time.deltaTime)
            {
                early|=State.WorkDone(night);
                if(State.On(State.Jam))
                {
                    yield return Wait(1);
                    Use(saw);
                    yield return Frames(2);
                    if(!State.On(State.Jam)) freed++;
                }
                yield return null;
            }
            Check("the radio waits for the last part",!early);
            Check("the saw has run to its end",!State.On(saw) && freed==1,$"freed {freed} times, still running {State.On(saw)}");
        }

        IEnumerator CartHome()
        {
            var door=Doorstep();
            var p=door+(door-State.Home.transform.position).normalized*3;
            if(!State.Ground(p,out var floor)) floor=p;
            State.Scenery.CartAt(new Vector4(floor.x,floor.y,floor.z,30));
            Physics.SyncTransforms();
            yield return Frames(3);
            while(State.CargoCount>0) { Warp(BesideCart()); int n=State.CargoCount; State.Unload(Me.gameObject); yield return Frames(2); if(State.CargoCount==n) break; }
        }

        // Twenty seconds with the headphones on. Whoever leaves too early has heard nothing.
        IEnumerator ListenIn()
        {
            string mast=State.Key(Kind.Radio,"mast");
            EmptyPockets();
            Use(mast);
            yield return Frames(2);
            Check("he listens",State.On(State.ListenId));
            var set=Feet;
            yield return Wait(4);
            Warp(Doorstep());
            yield return Wait(1);
            Check("whoever walks away hears nothing",!State.On(State.ListenId) && !State.WorkDone(true));
            Use(mast);
            yield return Frames(2);
            Warp(set);
            yield return Until("he has heard it",25,()=>!State.On(State.ListenId));
        }

        // Close to him, as if somebody followed him with nerves of steel.
        IEnumerator Beside(int need)
        {
            guarded=true;
            var wolf=Wolf;
            Need("a wolf is out",wolf);
            yield return Clearing(18);
            for(float t=0;t<need+6 && !State.WorkDone(true);t+=Time.deltaTime)
            {
                if(Flat(wolf.transform.position,Feet) is >23 or <3) wolf.GetComponent<NavMeshAgent>().Warp(there);
                yield return null;
            }
            Inside();
        }

        // --- new things in old places ----------------------------------------------------------------------------------------------

        // Somebody can stand before it, nothing cuts through it, and nobody falls.
        IEnumerator StandFree()
        {
            foreach(var (name,id) in new[]{("safe",State.Home.Socket("safe")),("bell",State.Key(Kind.Settlement,"bell")),("binoculars",State.Key(Kind.Lookout,"glass"))})
            {
                var d=Device(id);
                if(!Check(name+": it is there",d,id)) continue;
                string kind=name=="bell" ? $" in village {State.SiteOf(Kind.Settlement).variant}" : name=="binoculars" ? $" on tower {State.SiteOf(Kind.Lookout).variant}" : "";
                int places=Reach(d,out var spot,60);
                if(!Check($"{name}{kind}: room to stand before it",places>=3,places>0 ? $"{places} places" : Why(d))) { if(places==0) continue; }
                var cut=new HashSet<string>();
                foreach(var f in d.GetComponentsInChildren<MeshFilter>())
                {
                    if(!f.sharedMesh || !f.TryGetComponent<Renderer>(out var r) || !r.enabled) continue;
                    var b=f.sharedMesh.bounds;
                    var scale=f.transform.lossyScale;
                    var half=Vector3.Scale(b.extents,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)))-Vector3.one*.035f;
                    int n=Physics.OverlapBoxNonAlloc(f.transform.TransformPoint(b.center),Vector3.Max(half,Vector3.one*.004f),around,f.transform.rotation,~0,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<n;i++)
                        if(!around[i].transform.IsChildOf(d.transform) && !Mine(around[i]) && around[i] is not TerrainCollider && !around[i].GetComponentInParent<LootItem>()) cut.Add(f.name+" and "+Whole(around[i]));
                }
                Check($"{name}{kind}: nothing cuts through it",cut.Count==0,string.Join(", ",cut.Take(6)));
                Warp(spot.foot);
                Look(spot.aim);
                yield return Wait(.6f);
                Look(spot.aim);                                         // a low board may have moved him by half a step
                yield return Wait(.4f);
                Check($"{name}{kind}: he stands there",Vector3.Distance(Feet,spot.foot)<.45f && Me.IsGrounded,$"{Vector3.Distance(Feet,spot.foot):0.00} m from {Spot3(spot.foot)}, grounded {Me.IsGrounded}");
                Check($"{name}{kind}: he has the thing before him",Focus()==d.GetComponentInParent<IInteractable>());
                if(name!="binoculars") continue;
                Check("binoculars: he stands on the platform",State.Scenery.OnTower(Feet),Spot3(Feet));
                // One step to every side: the rail holds him.
                for(int a=0;a<8;a++)
                {
                    Warp(spot.foot);
                    var way=Quaternion.Euler(0,a*45,0)*Vector3.forward;
                    for(float t=0;t<1.2f;t+=Time.deltaTime) { Hull.Move((way*3+Vector3.down*4)*Time.deltaTime); yield return null; }
                    if(!State.Scenery.OnTower(Feet)) Check("binoculars: nobody falls off beside them",false,$"{a*45} degrees, {Spot3(spot.foot)} to {Spot3(Feet)}");
                }
            }
        }

        // --- the safe --------------------------------------------------------------------------------------------------

        string Dial => string.Join("",Enumerable.Range(0,4).Select(k=>State.SafeDigit(k)<0 ? "?" : State.SafeDigit(k).ToString()));

        IEnumerator SafeShut()
        {
            string safe=State.Home.Socket("safe");
            Same("nobody knows a number",Dial,"????");
            int things=State.TestItems.Count,since=said.Count;
            Use(safe);
            yield return Frames(2);
            Check("it stays shut",!State.SafeOpen && State.TestItems.Count==things);
            Spoke("it says why",since);
            Note("prompt: "+Ask(safe));
        }

        IEnumerator SafeOpens()
        {
            string safe=State.Home.Socket("safe");
            var kinds=new HashSet<Kind>();
            for(int k=0;k<4;k++)
            {
                var kind=State.DigitAt(k);
                kinds.Add(kind);
                Need($"a note at the {CampaignState.PlaceName(kind)}",Device(State.Home.Socket("note/"+(int)kind)));
                Same($"number {k} is not known yet",State.SafeDigit(k),-1);
                paused=true;
                Use(State.Home.Socket("note/"+(int)kind));
                yield return Frames(3);
                Check($"number {k} is pencilled on it",State.Pencilled((int)kind,out int which)>=0 && which==k,CampaignNotes.Pencil(State,(int)kind));
                English("pencil",CampaignNotes.Pencil(State,(int)kind));
                CampaignMenu.Close();
                paused=false;
                yield return Frames(2);
                Check($"number {k} is known",State.SafeDigit(k) is >=0 and <=9,Dial);
            }
            Same("four different places",kinds.Count,4);
            Note($"the code is {Dial}, prompt: "+Ask(safe));
            EmptyPockets();
            var before=OnGround();
            Use(safe);
            yield return Frames(3);
            Need("the safe is open",State.SafeOpen);
            var inside=State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key)).Select(p=>p.Value).ToArray();
            Same("what was in it",string.Join(" ",inside.Select(i=>i.name).OrderBy(n=>n,StringComparer.Ordinal)),"Flare Flare HuntingWeapon Loot_GoldBar");
            foreach(var item in inside)
            {
                string name=item.name;
                Check($"safe: {name} lies well",Lies(item)=="",Lies(item)+" "+Below(item,State.Home.transform));
                Grab($"safe: {name} can be picked up",item);
                yield return Frames(2);
            }
            EmptyPockets();
            paused=true;
            Use(safe);
            yield return Frames(3);
            Check("the letter can be read",CampaignMenu.Open);
            CampaignMenu.Close();
            paused=false;
            yield return Frames(2);
            Check("nothing comes out twice",OnGround().Count<=before.Count,$"{before.Count} before, {OnGround().Count} now");
        }

        // --- fittings ----------------------------------------------------------------------------------------------------

        IEnumerator FitOut()
        {
            EmptyPockets();
            Need("the shop is reached",Reach(Device(State.Home.Socket("radio")),out var spot)>0);
            Warp(spot.foot);
            yield return Frames(2);
            for(int i=0;i<CampaignRules.Fittings.Length;i++)
            {
                var f=CampaignRules.Fittings[i];
                if(f.id==CampaignRules.Braces) Around("a door holds",State.Hold(Device(State.Home.Socket("door"))),CampaignRules.DoorHold,.1);
                Money(f.price-1);
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                yield return Frames(2);
                Check(f.name+": not on credit",!State.On(f.id) && Bank.CurrentMoney==f.price-1,Bank.CurrentMoney);
                Money(f.price*2+5);
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                yield return Frames(2);
                Check(f.name+": bought",State.On(f.id) && Bank.CurrentMoney==f.price+5,$"${Bank.CurrentMoney}");
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                yield return Frames(2);
                Same(f.name+": only once",Bank.CurrentMoney,f.price+5);
            }
            Around("with braces it holds twice as long",State.Hold(Device(State.Home.Socket("door"))),CampaignRules.DoorHold*2,.1);
            Check("the ranger's map knows what lies where",State.Word("stock").Length>4,State.Word("stock"));
            foreach(var part in State.Word("stock").Split(';'))
            {
                var pair=part.Split(':');
                Check("a place and a number: "+part,pair.Length==2 && int.TryParse(pair[0],out int kind) && int.TryParse(pair[1],out int n) && n>0 && State.SiteOf((Kind)kind),part);
            }
        }

        // --- traps ----------------------------------------------------------------------------------------------------------

        string[] Traps(int state) => CampaignState.TrapIds.Where(id=>(int)State.Level(id)==state).ToArray();
        bool Owned => State.TestPrefabs.ContainsKey("Trap");

        IEnumerator WildTraps()
        {
            var armed=Traps(CampaignState.Armed);
            Same("rusty traps in the grass",armed.Length,CampaignRules.WildTraps);
            foreach(string id in armed)
            {
                var pose=State.PoseOf(id);
                Check(id+" lies on the ground",State.Ground(pose.position,out var floor) && Mathf.Abs(floor.y-pose.position.y)<.1f,$"{pose.position:0.0}");
                Check(id+" lies on level ground",!Physics.Raycast(pose.position+Vector3.up,Vector3.down,out var under,2,~0,QueryTriggerInteraction.Ignore) || under.normal.y>.88f,
                    $"{Mathf.Acos(Mathf.Clamp01(under.normal.y))*Mathf.Rad2Deg:0} degrees at {Spot3(pose.position)}");
                Check(id+" can be seen",Device(id) && Device(id).gameObject.activeInHierarchy && Device(id).GetComponentsInChildren<Renderer>().Any(r=>r.enabled));
            }
            if(armed.Length==0 || !CampaignKeys.Listened) yield break;
            guarded=true;
            // Straight through it, with the legs of a player.
            string trap=armed[0];
            yield return Into(trap,false,"walking",true);
            Check("it has snapped",(int)State.Level(trap)==CampaignState.Snapped,State.Level(trap));
            yield return Into(trap,false,"over a shut one",false);
            if(armed.Length>1) yield return Into(armed[1],true,"jumping over it",false);
            if(armed.Length>2)
            {
                string near=armed[2];
                Grab(near+" can be picked up by hand",Device(near));
                yield return Frames(2);
                if(Owned) { Same("it is in the pocket",Count("Trap"),1); Same("and no longer in the grass",(int)State.Level(near),0); }
                else Same("without the thing in the catalogue E lets it snap",(int)State.Level(near),CampaignState.Snapped);
            }
            EmptyPockets();
        }

        // Four metres before it, then W until he is past it or held.
        IEnumerator Into(string id,bool leap,string how,bool caught)
        {
            var at=State.PoseOf(id).position;
            Vector3 from=default,way=default;
            bool room=false;
            for(int a=0;a<24 && !room;a++)
            {
                way=Quaternion.Euler(0,a*15,0)*Vector3.forward;
                room=Footing(at-way*3.4f,out from) && Footing(at+way*2.6f,out var to) && Mathf.Abs(from.y-at.y)<.7f && Mathf.Abs(to.y-at.y)<.7f &&
                    !Physics.SphereCast(from+Vector3.up*.9f,.3f,way,out _,6,~0,QueryTriggerInteraction.Ignore);
            }
            if(!room) { Note($"no room to walk through {id} at {Spot3(at)}"); yield break; }
            int snaps=Noise("Trap");
            float hearts=Body.CurrentHearts;
            Warp(from,Quaternion.LookRotation(way).eulerAngles.y);
            Calmly();
            CampaignKeys.On=true;
            yield return Wait(.3f);
            CampaignKeys.Stick=Vector2.up;
            float held=0,air=0;
            var last=Feet;
            Vector3 fixedAt=default;
            for(float t=0;t<8;t+=Time.deltaTime)
            {
                if(leap && Flat(Feet,at)<1.05f && Vector3.Dot(at-Feet,way)>0) { CampaignKeys.Strike(KeyCode.Space); leap=false; }
                yield return null;
                if(State.HeldUntil>0)
                {
                    if(held==0) fixedAt=Feet;
                    held+=Time.deltaTime;
                    if(held>.8f && State.Ground(Feet,out var floor)) air=Mathf.Max(air,Feet.y-floor.y);
                }
                if(Vector3.Dot(Feet-at,way)>2) break;
                last=Feet;
            }
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            if(caught)
            {
                Around($"{how}: it holds him",held,CampaignRules.TrapPlayer,.35);
                Check($"{how}: it holds him where it lies",Flat(fixedAt,at)<.6f,$"{Flat(fixedAt,at):0.00} m from it");
                Check($"{how}: the forest hears it",Noise("Trap")>snaps);
            }
            else Same($"{how}: it does not hold him",held,0f);
            Check($"{how}: he does not hang in the air",air<.25f,$"{air:0.00} m");
            Check($"{how}: he gets on",Vector3.Dot(Feet-at,way)>1.8f && Me.IsMovementEnabled,$"{Spot3(Feet)}, movement {Me.IsMovementEnabled}");
        }

        IEnumerator OwnTraps()
        {
            if(!Owned) { Note("this build has no bear trap in its catalogue"); yield break; }
            EmptyPockets();
            int before=Traps(CampaignState.Armed).Length;
            Warp(Doorstep());
            var trap=Hold("Trap");
            Look(Feet+Me.transform.forward*2);
            Click();
            yield return Frames(3);
            Same("one more trap is set",Traps(CampaignState.Armed).Length,before+1);
            Same("it has left the hand",Count("Trap"),0);
            int most=CampaignRules.Traps-CampaignRules.WildTraps,set=1;
            for(int i=0;i<most+2;i++)
            {
                Warp(Doorstep()+Quaternion.Euler(0,i*29,0)*Vector3.forward*(3+i*.35f));
                if(!Hold("Trap")) break;
                Look(Feet+Me.transform.forward*2);
                Click();
                yield return Frames(2);
                if(Count("Trap")==0) set++;
                EmptyPockets();
            }
            Check("there is a limit",set<=most,$"{set} set, {most} allowed");
            foreach(string id in Traps(CampaignState.Armed).Skip(CampaignRules.WildTraps).ToArray()) State.TestLevel(id,0);
        }

        // --- finds ----------------------------------------------------------------------------------------------------------------

        IEnumerator Finds()
        {
            int day=Day.CurrentDay;
            var there=new[]{CampaignState.Crate,CampaignState.Pack}.Where(id=>(int)State.Level(id)==1).ToArray();
            Same("one thing lies about today",there.Length,day is >=2 and <=5 ? 1 : 0);
            foreach(string id in there)
            {
                var at=State.PoseOf(id).position;
                var thing=Device(id);
                Check(id+" is there to see",thing.gameObject.activeInHierarchy && Vector3.Distance(thing.transform.position,at)<.1f,Spot3(at));
                Check(id+" lies on level ground",Physics.Raycast(at+Vector3.up*1.5f+Vector3.right*.9f,Vector3.down,out var under,4,~0,QueryTriggerInteraction.Ignore) && under.normal.y>.85f && State.Ground(at,out var floor) &&
                    Mathf.Abs(floor.y-at.y)<.15f,Spot3(at));
                var gate=State.Scenery.Gates[0];
                var corners=new List<Vector3>();
                Check(id+": a way on foot",Route(gate.position+gate.rotation*Vector3.forward*3,at,corners) && corners.Count>0 && Flat(corners[^1],at)<3,corners.Count==0 ? "none" : $"{Flat(corners[^1],at):0.0} m short of it");
                float road=State.Grid.routes.SelectMany(r=>r.points).Min(p=>Flat(p,at));
                Measure($"day {day}: {id} lies off the road",road,"m");
                EmptyPockets();
                var before=OnGround();
                int money=Bank.CurrentMoney;
                Use(id);
                yield return Frames(3);
                Same(id+" has been searched",(int)State.Level(id),2);
                var inside=State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key)).Select(p=>p.Value).ToArray();
                Same(id+" holds things",inside.Length,id==CampaignState.Crate ? 3 : 2);
                if(id==CampaignState.Pack) Check("and money",Bank.CurrentMoney-money is >=40 and <=120,Bank.CurrentMoney-money);
                foreach(var item in inside)
                {
                    string name=item.name;
                    Check($"{id}: {name} lies well",Lies(item)=="",Lies(item));
                    Grab($"{id}: {name} can be picked up",item);
                    yield return Frames(2);
                }
                EmptyPockets();
                Use(id);
                yield return Frames(2);
                Same(id+" gives nothing twice",State.TestItems.Count(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key)),0);
            }
        }

        // --- trader, bell, binoculars, whistle -------------------------------------------------------------------------------------------

        IEnumerator Swaps()
        {
            var s=State.SwapToday;
            string buyer=State.Key(Kind.Shelter,"buyer");
            Need("something for something",State.TestPrefabs.ContainsKey(s.want) && State.TestPrefabs.ContainsKey(s.give) && s.count>0,$"{s.want} for {s.count} {s.give}");
            Note($"today: {s.want} for {s.count} x {s.give}, he says: {Ask(buyer)}");
            EmptyPockets();
            int stack=Mathf.Min(3,State.TestPrefabs[s.want].MaxStackSize),money=Bank.CurrentMoney;
            Hold(s.want,stack);
            var before=OnGround();
            Use(buyer);
            yield return Frames(3);
            Same("he takes one piece",Count(s.want),stack-1);
            int got=Count(s.give)+State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key) && Named(p.Value,s.give)).Sum(p=>p.Value.StackCount);
            Same("he gives what he promised",got,s.count);
            Same("no money changes hands",Bank.CurrentMoney,money);
            foreach(var item in State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key)).Select(p=>p.Value).ToArray())
            {
                Check($"swap: {item.name} lies well",Lies(item)=="",Lies(item));
                Grab($"swap: {item.name} can be picked up",item);
                yield return Frames(2);
            }
            EmptyPockets();
            Hold(s.want);
            Use(buyer);
            yield return Frames(2);
            Same("one swap a day, then he pays half",Bank.CurrentMoney-money,State.TestPrefabs[s.want].Value/2);
            EmptyPockets();
        }

        IEnumerator BellByDay()
        {
            string bell=State.Key(Kind.Settlement,"bell");
            var sleeper=WerewolfAI.All.FirstOrDefault(w=>w.IsAsleep);
            float far=sleeper ? Flat(sleeper.transform.position,Device(bell).transform.position) : -1;
            Measure("from the bell to his bed",far,"m");
            Use(bell);
            yield return Wait(1);
            Check("it swings",State.On(bell));
            if(sleeper) Check("by day only the crows mind",sleeper.IsAsleep,$"{far:0} m away, {How(sleeper)}");
            int loud=Noise("Bell");
            Use(bell);
            yield return Frames(2);
            Same("it needs a rest",Noise("Bell"),loud);
            Check("it rests for four minutes",Clocks.TryGetValue(bell,out float rest) && rest>200,rest);
            Clocks[bell]=3;                                             // nobody waits for that here
            yield return Until("it comes to rest",20,()=>!State.On(bell));
            if(sleeper && !sleeper.IsAsleep) yield return BackToBed(sleeper);
        }

        IEnumerator Glass()
        {
            string glass=State.Key(Kind.Lookout,"glass");
            int since=said.Count;
            paused=true;                                                // the test looks for itself otherwise
            Use(glass);
            yield return Wait(.6f);
            Check("he stands on the platform to look",State.Scenery.OnTower(Me.transform.position),Spot3(Feet));
            Spoke("it shows where things lie",since);
            Check("it has counted them",State.Word("stock").Length>4,State.Word("stock"));
            Check("his eyes are at the glass",State.Peering && Vector3.Distance(Eye.transform.position,Device(glass).transform.position)<1.6f && Eye.fieldOfView<20,
                $"peering {State.Peering}, eyes {Vector3.Distance(Eye.transform.position,Device(glass).transform.position):0.0} m from it, view {Eye.fieldOfView:0}");
            // What he sees is the forest, not the wall before him.
            Check("nothing stands before them",!Physics.Raycast(Eye.transform.position,Eye.transform.forward,out var wall,12,~0,QueryTriggerInteraction.Ignore),
                wall.collider ? $"{Whole(wall.collider)} {wall.distance:0.0} m away" : "");
            yield return Wait(3);
            Check("he may look as long as he likes",State.Peering);
            Warp(Feet+Vector3.ProjectOnPlane(Me.transform.position-Device(glass).transform.position,Vector3.up).normalized*.45f);
            yield return Wait(.8f);
            Check("a step takes his eyes back",!State.Peering && Vector3.Distance(Eye.transform.position,Feet)<2.2f && Eye.fieldOfView>40,$"peering {State.Peering}, view {Eye.fieldOfView:0}");
            yield return Rest(.5f);                                      // E that puts it down must not lift it again, the game counts real time there
            Use(glass);
            yield return Wait(.6f);
            Need("a second look",State.Peering);
            Body.TakeDamage(1);
            yield return Wait(.6f);
            Check("so does a blow",!State.Peering && Eye.fieldOfView>40);
            yield return Unhurt();
            yield return Rest(.5f);
            Use(glass);
            yield return Wait(.6f);
            CampaignMenu.Show(CampaignMenu.Page.Journal);
            yield return Wait(.6f);
            Check("so does the journal",!State.Peering);
            CampaignMenu.Close();
            yield return Wait(.6f);
            paused=false;
        }

        IEnumerator WhistleBlown()
        {
            if(!CampaignKeys.Listened) { Note("not tried, the keys are not ours"); yield break; }
            Warp(Doorstep());
            CampaignKeys.On=true;
            Cursor.lockState=CursorLockMode.Locked;
            yield return Wait(2);
            int before=Noise("Whistle");
            CampaignKeys.Strike(KeyCode.Q);
            yield return Frames(3);
            int once=Noise("Whistle");
            CampaignKeys.Strike(KeyCode.Q);
            yield return Frames(3);
            int twice=Noise("Whistle");
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            if(Cursor.lockState!=CursorLockMode.Locked) { Note("without a window the mouse is never locked, so Q was not tried"); yield break; }
            Same("Q whistles",once,before+1);
            Same("it takes breath",twice,once);
        }

        IEnumerator Scratched()
        {
            var box=State.devices.Values.FirstOrDefault(d=>d.action==UseType.Freight && State.Scratches(d));
            if(!box) { Note("no container scratches in this forest"); yield break; }
            Note("prompt: "+Ask(box));
            EmptyPockets();
            Hold("Loot_OldTools");
            Use(box.id);
            yield return Frames(3);
            var inside=State.TestItems.Where(p=>p.Key.StartsWith(box.id+"/contents")).Select(p=>p.Value).Where(i=>i).ToArray();
            Check("it left everything behind",inside.Any(i=>Named(i,"Loot_MilitaryCase")) && inside.Any(i=>Named(i,"Loot_SwampArtifact")),string.Join(", ",inside.Select(i=>i.name)));
            foreach(var item in inside) { Grab($"{item.name} can be picked up",item); yield return Frames(2); }
            Check("nothing scratches any more",!State.Scratches(box));
            EmptyPockets();
        }

        // --- the saw, the generator, the radio ------------------------------------------------------------------------------------------------

        // The clocks of fires, lamps and saws. A level that is taken back does not stop them.
        static readonly FieldInfo clocks=Secret("timers");
        Dictionary<string,float> Clocks => (Dictionary<string,float>)clocks.GetValue(State);

        // The saw runs on after loading and pays every part exactly once, also when it was jammed in the moment of leaving.
        IEnumerator SawSaved()
        {
            string saw=State.Key(Kind.Sawmill,"saw");
            Clocks.Remove(saw);
            State.TestLevel(State.Key(Kind.Sawmill,"done"),0);
            State.TestLevel(saw,0);
            Hold("Canister");
            int money=Bank.CurrentMoney;
            Use(saw);
            yield return Frames(2);
            Need("the saw runs",State.On(saw));
            jamming.SetValue(State,30f);                                // after half a minute
            yield return Until("the first part is paid",25,()=>Bank.CurrentMoney==money+CampaignRules.SawPart);
            yield return Wait(4);
            for(int k=0;k<2;k++)
            {
                if(k==1) yield return Until("it jams",20,()=>State.On(State.Jam));
                float left=Clocks.TryGetValue(saw,out float t) ? t : -1;
                int had=Bank.CurrentMoney-money;
                yield return Leave();
                yield return Enter(report.seed,false);
                guarded=true;
                float now=Clocks.TryGetValue(saw,out t) ? t : -1;
                Check(k==0 ? "it runs on after loading" : "it is still jammed after loading",State.On(saw) && now>0 && Mathf.Abs(left-now)<4 && (k==0 || State.On(State.Jam)),
                    $"{left:0.0} s left before, {now:0.0} s now, jammed {State.On(State.Jam)}");
                Check("nothing was paid twice",Bank.CurrentMoney-money>=had && Bank.CurrentMoney-money<=had+CampaignRules.SawPart,$"${had} before, ${Bank.CurrentMoney-money} now");
                if(k==0) jamming.SetValue(State,Mathf.Min(30,now-1));
            }
            Use(saw);
            yield return Frames(2);
            Check("E frees it",State.On(saw) && !State.On(State.Jam));
            yield return Until("it ends",70,()=>!State.On(saw));
            yield return Frames(3);
            Same("all of it, and not a cent more",Bank.CurrentMoney-money,CampaignRules.SawPay);
            Day.SetPaused(true);
        }

        IEnumerator SawDies()
        {
            string saw=State.Key(Kind.Sawmill,"saw");
            Clocks.Remove(saw);
            State.TestLevel(State.Key(Kind.Sawmill,"done"),0);
            State.TestLevel(saw,0);
            Hold("Canister");
            // The collector can take his share meanwhile.
            int money=Bank.CurrentMoney+State.PaidIn;
            Use(saw);
            yield return Frames(2);
            Need("the saw runs",State.On(saw));
            float jam=(float)jamming.GetValue(State);
            Check("it will jam in the middle",jam is >12 and <48,jam);
            yield return Until("it jams",60,()=>State.On(State.Jam));
            int parts=(Bank.CurrentMoney+State.PaidIn-money)/CampaignRules.SawPart;
            Note($"it has paid {parts} of {CampaignRules.SawParts} parts so far, prompt: {Ask(saw)}");
            yield return Until("without help it dies",45,()=>!State.On(saw));
            Same("no more money",Bank.CurrentMoney+State.PaidIn-money,parts*CampaignRules.SawPart);
            Check("nothing is jammed any more",!State.On(State.Jam));
        }

        IEnumerator Choked()
        {
            string power=State.Home.Socket("generator");
            if(!Device(power)) power=State.devices.Values.First(d=>d.action==UseType.Generator).id;
            State.TestTank(60);
            if(!State.On("base/on")) { Use(power); yield return Frames(2); }
            Need("the generator runs",State.On("base/on"));
            Check("tonight the fuel line will clog",!float.IsInfinity((float)choking.GetValue(State)),choking.GetValue(State));
            choking.SetValue(State,0f);
            yield return Frames(3);
            Check("it coughs and stops",!State.On("base/on") && State.On(CampaignState.Choke));
            Note("prompt: "+Ask(power));
            Use(power);
            yield return Frames(2);
            Check("the line is cleared first",!State.On(CampaignState.Choke) && !State.On("base/on"));
            Use(power);
            yield return Frames(2);
            Check("then it runs again",State.On("base/on"));
            Use(power);
            yield return Frames(2);
        }

        IEnumerator RadioTalks()
        {
            var set=State.Scenery.Radio ? State.Scenery.Radio.position : State.Home.transform.position;
            Inside();
            yield return Peace(Wolf);
            Need("he stands beside the radio",Vector3.Distance(Feet,set)<7,Vector3.Distance(Feet,set));
            var far=Hunt.Lair;
            foreach(var w in Hunt.Out) if(Flat(w.transform.position,set)<75) w.GetComponent<NavMeshAgent>().Warp(far);
            int since=said.Count;
            talking.SetValue(State,0f);
            yield return Frames(3);
            Spoke("a voice says where it is",since);
            Check("only once a night",float.IsPositiveInfinity((float)talking.GetValue(State)),talking.GetValue(State));
        }

        IEnumerator LayRelics()
        {
            for(int i=0;i<2;i++)
            {
                var p=Hunt.Lair+Quaternion.Euler(0,i*140+30,0)*Vector3.forward*3.5f;
                if(!Footing(p,out var foot) && !State.Ground(p,out foot)) continue;
                Warp(foot);
                EmptyPockets();
                Hold("Loot_SwampArtifact");
                Need("he puts it down",Bag.DropSelectedItem());
                yield return Frames(3);
            }
            Same("two relics in his den",Relics,2);
            Inside();
        }
        int Relics => State.TestItems.Values.Count(i=>Named(i,"Loot_SwampArtifact") && !i.IsInInventory && Vector3.Distance(i.transform.position,Hunt.Lair)<9);

        IEnumerator FedAndHome()
        {
            Check("he has eaten",State.FedTonight && Relics==0,$"fed {State.FedTonight}, {Relics} relics left");
            // Whoever laid them there may have woken him. A man who runs is not at home a moment later, so that chase does not count.
            if(Hunt.Out.Any(w=>w.CurrentState is WerewolfState.Alert or WerewolfState.Chase or WerewolfState.Search))
            {
                Note("he had been woken in the den: "+How(Wolf));
                Inside();
                Hunt.Calm();
                Hunt.Night(Day.CurrentDay,false,true);
                yield return Frames(3);
            }
            int since=said.Count;
            Inside();
            yield return Wait(12);
            Spoke("the rule comes first, then the news from the den",since);
            // First from place to place, as somebody who works, then hidden in the cabin for a long time.
            foreach(bool hides in new[]{false,true})
            {
                float far=0,moved=0;
                string where="";
                int step=0;
                for(float t=0;t<200;t+=Time.deltaTime)
                {
                    if(!hides && (moved-=Time.deltaTime)<=0) { moved=40; if(step++%2==0) Warp(Doorstep()+(Doorstep()-State.Home.transform.position).normalized*24); else Inside(); }
                    foreach(var w in Hunt.Out)
                    {
                        float d=Flat(w.transform.position,Hunt.Lair);
                        if(d>far) { far=d; where=How(w); }
                    }
                    yield return null;
                }
                Check(hides ? "and does not come for somebody who hides far away" : "and stays near his den",far<140,$"{far:0} m from it at most, {where}");
                Hunt.Calm();
                Hunt.Night(Day.CurrentDay,false,true);
                yield return Frames(3);
            }
        }

        IEnumerator Roasted()
        {
            if(State.World==WorldCondition.Downpour) { Note("no fire in a downpour"); yield break; }
            string fire=State.Key(Kind.Camp,"fire");
            State.TestLevel(State.Key(Kind.Camp,"burnt"),0);
            guarded=false;
            yield return Unhurt();
            EmptyPockets();
            Use(fire);
            yield return Frames(2);
            Need("the fire burns",State.On(fire));
            Hold("ForestMushroom",3);
            Use(fire);
            yield return Frames(2);
            Same("the healthy keep their mushrooms",Bag.CountUnits("forest_mushroom"),3);
            Body.TakeDamage(1);
            int hearts=Body.CurrentHearts;
            Use(fire);
            yield return Frames(2);
            Same("a heart for two mushrooms",Body.CurrentHearts,hearts+1);
            Same("one is left",Bag.CountUnits("forest_mushroom"),1);
            guarded=true;
            EmptyPockets();
        }

        // --- the frame -----------------------------------------------------------------------------------------------------------------------------

        IEnumerator SameAgain()
        {
            Inside();
            yield return Wait(4);
            // A running saw would earn on while the test compares. It has a check of its own.
            yield return Until("nothing earns money by itself",150,()=>!Clocks.ContainsKey(State.Key(Kind.Sawmill,"saw")));
            var before=Snapshot();
            string offer=Title(State.Work(false))+Title(State.Work(true)),traps=string.Join(" ",CampaignState.TrapIds.Select(i=>State.Level(i)));
            yield return Leave();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("it comes back as it was",changed.Count==0,string.Join("; ",changed));
            Same("the same work",Title(State.Work(false))+Title(State.Work(true)),offer);
            Same("the same traps",string.Join(" ",CampaignState.TrapIds.Select(i=>State.Level(i))),traps);
            foreach(string id in CampaignState.TrapIds.Append(CampaignState.Pack).Append(CampaignState.Crate))
            {
                bool there=State.Level(id)>=1;
                if(Device(id).gameObject.activeInHierarchy!=there || there && Vector3.Distance(Device(id).transform.position,State.PoseOf(id).position)>.1f)
                    Check(id+" stands where it belongs",false,$"level {State.Level(id)}, seen {Device(id).gameObject.activeInHierarchy}, {Vector3.Distance(Device(id).transform.position,State.PoseOf(id).position):0.0} m off");
            }
            Day.SetPaused(true);
            guarded=true;
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
        }

        // --- the bunk --------------------------------------------------------------------------------------------------------------------------------

        string Bunk => State.Home.Socket("bunk");
        float Gone => Day.PhaseProgress*Day.CurrentPhaseDuration;
        static readonly FieldInfo atTheDoor=Secret("atDoor"),knocking=Secret("knock");

        // How fast the hours run, and what the generator takes for each of them.
        IEnumerator Tempo(float seconds,Action<float,float> told)
        {
            float from=Gone,fuel=State.TestFuel,time=0;
            while(time<seconds) { yield return null; time+=Time.deltaTime; }
            float ran=Gone-from;
            told(ran/time,ran>0 ? (fuel-State.TestFuel)/ran : 0);
        }

        // The eyes take two thirds of a second from the pillow back into the head. Who is put somewhere else meanwhile sees the way between the two places.
        IEnumerator EyesBack() { if(!State.Lies(Me)) yield return Wait(.8f); }

        IEnumerator LiesDown(string what="he lies down")
        {
            EmptyPockets();
            yield return EyesBack();
            Use(Bunk);
            yield return Frames(3);
            Need(what,State.Lies(Me) && State.Dozing,$"lies {State.Lies(Me)}, dozing {State.Dozing}, last words: {(said.Count>0 ? said[^1] : "none")}");
        }

        bool Up => !State.Lies(Me) && !State.Dozing && Mathf.Abs(Day.Haste-1)<.001f;

        IEnumerator SleptByDay()
        {
            guarded=true;
            EmptyPockets();
            Use(Bunk);
            yield return Frames(3);
            Check("while the clock stands nobody lies down",Up);
            FenceOn();
            Day.SetPaused(false);
            float awake=0,burns=0,runs=0,burnt=0;
            yield return Tempo(4,(a,b)=>{ awake=a; burns=b; });
            Around("awake the hours walk",awake,1,.08);
            yield return LiesDown();
            Note("prompt: "+Ask(Bunk));
            yield return Tempo(2,(a,b)=>{ runs=a; burnt=b; });
            Measure("the hours run",runs,"times as fast");
            Around("asleep they run",runs,9,.7);
            Around("an hour costs as much fuel as ever",burnt,burns,Mathf.Max(.03f,burns*.15f));
            // His eyes are on the boards of the roof, so E counts wherever he looks, and nothing else answers to it.
            var door=Device(State.Home.Socket("door"));
            bool open=door.opened;
            State.Use(door.id,Me.gameObject);
            yield return Frames(3);
            Check("E gets him up, whatever he looks at",Up && door.opened==open);
            yield return Tempo(2,(a,b)=>awake=a);
            Around("and the hours walk again",awake,1,.1);
            yield return LiesDown("he lies down once more");
            var floor=State.Home.transform.TransformPoint(0,.12f,-.6f);
            Warp(Flat(floor,Feet)>.8f ? floor : Doorstep());
            yield return Frames(3);
            Check("a step gets him up",Up);
            yield return LiesDown("and a third time");
            Body.TakeDamage(1);
            yield return Frames(3);
            Note(State.Lies(Me) ? "a blow alone does not wake him" : "a blow wakes him");
            if(State.Lies(Me) && CampaignKeys.Listened)
            {
                Look(Feet+Vector3.up*9);
                CampaignKeys.On=true;
                CampaignKeys.Strike(KeyCode.E);
                yield return Frames(3);
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                Check("the key does it with nothing before his eyes",Up);
            }
            if(State.Lies(Me)) State.Use(Bunk,Me.gameObject);
            yield return Frames(3);
            Check("he can walk away from it",Up && Me.IsMovementEnabled);
            yield return EyesBack();
            Day.SetPaused(true);
            State.Use(State.Home.Socket("generator"),Near(State.Home.Socket("generator")));
        }

        IEnumerator TooExciting(string why,Func<bool> now)
        {
            bool still=Day.IsPaused;
            Need(why,now());
            FenceOn();
            Day.SetPaused(false);
            EmptyPockets();
            int since=said.Count;
            Use(Bunk);
            yield return Frames(3);
            Check("nobody lies down "+why,Up);
            Spoke("he is told why",since);
            Day.SetPaused(still);
        }

        // Never the same take twice in a row: so the number changes whenever one is played.
        static readonly FieldInfo takesOf=typeof(CampaignSound).GetField("takes",BindingFlags.NonPublic|BindingFlags.Instance);
        static int LastTake(string cue) => CampaignSound.Active && takesOf?.GetValue(CampaignSound.Active) is Dictionary<string,int> t && t.TryGetValue(cue,out int i) ? i : -1;

        IEnumerator SleptByNight()
        {
            guarded=true;
            string power=State.Home.Socket("generator");
            FenceOn();
            State.Use(power,Near(power));
            Inside();
            object hour=elapsed.GetValue(Day);
            Day.SetPaused(false);
            try
            {
                Need("the fence is dead",!State.On(CampaignState.Power));
                // Nothing of its own accord, or nobody knows what has woken him.
                knocking?.SetValue(State,float.PositiveInfinity);
                choking.SetValue(State,float.PositiveInfinity);
                EmptyPockets();
                int since=said.Count;
                Use(Bunk);
                yield return Frames(3);
                Check("nobody sleeps while the fence is dead",Up);
                Spoke("he is told why",since);
                FenceOn();
                yield return Wait(.5f);
                float quiet=Hunt.Out.Any() ? Hunt.Out.Min(w=>Flat(w.transform.position,State.Home.transform.position)) : 999;
                Need("nothing is near",quiet>State.Scenery.Ring+8,$"{quiet:0} m");
                // The first half of the night is for the wolf.
                elapsed.SetValue(Day,.2f*Day.CurrentPhaseDuration);
                yield return Wait(.3f);
                since=said.Count;
                Note("prompt: "+Ask(Bunk));
                Use(Bunk);
                yield return Frames(3);
                Check("nobody sleeps before midnight",Up && !State.Sleepy);
                Spoke("he is told why",since);
                // At midnight he gives voice, unless he is close to somebody.
                bool alone=Hunt.Out.Any(w=>Flat(w.transform.position,Feet)>55);
                int take=LastTake("howl");
                elapsed.SetValue(Day,(CampaignRules.Midnight+.02f)*Day.CurrentPhaseDuration);
                yield return Wait(.3f);
                if(alone && takesOf!=null) Check("a howl tells midnight",LastTake("howl")!=take,$"{take}, {LastTake("howl")}");
                take=LastTake("howl");
                yield return Wait(1);
                Same("only once",LastTake("howl"),take);
                Check("after midnight he may",State.Sleepy);
                yield return LiesDown();
                State.Zapped(State.Scenery.Gates[0].position);
                yield return Frames(3);
                Check("a touch on the wire gets him up",Up);
                yield return EyesBack();
                Use(Bunk);
                yield return Frames(3);
                Check("not again right after it",Up);
                yield return Wait(6.3f);
                yield return LiesDown("a while later he can");
                atTheDoor?.SetValue(State,2f);
                yield return Frames(3);
                Check("a knock gets him up",atTheDoor!=null && Up);
                yield return Wait(2.3f);
                yield return LiesDown("when it is quiet he can");
                State.TestTank(.01f);
                yield return Frames(12);
                Check("a generator that dies gets him up",Up && !State.On(CampaignState.Power));
                yield return EyesBack();
            }
            finally
            {
                Day.SetPaused(true);
                elapsed.SetValue(Day,hour);
            }
        }

        // Somebody who wants nothing but the next change of light. He gets up only for the generator.
        IEnumerator SleepThrough(bool night,float most,Action<float,int> told)
        {
            float time=0;
            int downs=0;
            while(Day.IsNight==night && time<most)
            {
                if(State.Lies(Me)) { time+=Time.deltaTime; yield return null; continue; }
                if(night && !State.On(CampaignState.Power))
                {
                    if(State.TestFuel<5) State.TestTank(60);
                    Use(State.Home.Socket("generator"));
                }
                else
                {
                    yield return EyesBack();
                    if(!State.CollectorHere) { Use(Bunk); if(State.Lies(Me)) downs++; }
                }
                for(float t=0;t<1 && Day.IsNight==night && !State.Lies(Me);t+=Time.deltaTime) { time+=Time.deltaTime; yield return null; }
            }
            told(time,downs);
        }

        IEnumerator AsleepUntilDusk()
        {
            EmptyPockets();
            int day=Day.CurrentDay;
            float left=Day.PhaseTimeRemaining,slept=0;
            Inside();
            Day.SetPaused(false);
            yield return SleepThrough(false,400,(t,n)=>slept=t);
            yield return Frames(3);
            Need("it is dusk",Day.IsNight && Day.CurrentDay==day,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Check("dusk wakes him",Up);
            yield return EyesBack();
            Check("the hours ran",slept<left*.5f+90,$"{left:0} s of daylight took {slept:0} s");
            Check("the night has only begun",Gone<9,$"{Gone:0.0} s are gone");
            Same("wolves tonight",Hunt.Out.Count(),CampaignRules.Wolves(day,State.World));
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
        }

        IEnumerator AsleepUntilDawn()
        {
            guarded=true;
            Inside();
            int day=Day.CurrentDay,downs=0;
            FenceOn();
            float left=Day.PhaseTimeRemaining,slept=0;
            int deaths=State.TestData.deaths;
            Day.SetPaused(false);
            yield return SleepThrough(true,600,(t,n)=>{ slept=t; downs=n; });
            yield return Frames(3);
            Need("it is morning",!Day.IsNight && Day.CurrentDay==day+1,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Check("dawn wakes him",Up);
            yield return EyesBack();
            Check("nobody died of it",State.TestData.deaths==deaths && !Body.IsDead);
            Measure("a night on the bunk",slept,"s");
            Note($"{left:0} s of night took {slept:0} s, he lay down {downs} times");
            Check("the hours ran",slept<left,$"{left:0} s of night took {slept:0} s");
            Day.SetPaused(true);
            EmptyPockets();
            Unbitten();
            foreach(string id in new[]{DayWork,NightWork}) Same(id+" starts over",State.Level(id)+State.Level(id+"/done"),0f);
        }

        // --- the wire between him and the wolf ---------------------------------------------------------------------------------------------------

        // Twenty seconds beside him are worth a lot of money. Not from behind the live fence.
        IEnumerator ThroughTheWire()
        {
            var wolf=Wolf;
            Need("a wolf is out",wolf);
            State.Work(true);
            var kept=byNight.GetValue(State);
            byNight.SetValue(State,new Task {job=Job.Watch,need=20,pay=240});
            State.TestLevel(NightWork,0);
            State.TestLevel(NightWork+"/done",0);
            try
            {
                FenceOn();
                var home=State.Home.transform.position;
                var gate=State.Scenery.Gates[0].position;
                var way=Vector3.ProjectOnPlane(gate-home,Vector3.up).normalized;
                Need("there is ground on both sides of the gate",State.Ground(home+way*(State.Scenery.Ring-3),out var yard) & State.Ground(home+way*(State.Scenery.Ring+9),out var road));
                Warp(yard);
                float beside=0;
                for(float t=0;t<6;t+=Time.deltaTime)
                {
                    if(Flat(wolf.transform.position,road)>4) Bring(wolf,road);
                    if(Vector3.Distance(wolf.transform.position,Feet)<24) beside+=Time.deltaTime;
                    yield return null;
                }
                Check("he stood close to the wolf, the live wire between them",beside>3,$"{beside:0.0} s, {How(wolf)}");
                Same("that is no work",State.WorkHave(true),0);
            }
            finally
            {
                byNight.SetValue(State,kept);
                State.TestLevel(NightWork,0);
                State.TestLevel(NightWork+"/done",0);
                string power=State.Home.Socket("generator");
                if(State.On(CampaignState.Power)) State.Use(power,Near(power));
                Inside();
            }
        }

        // --- the siege -------------------------------------------------------------------------------------------------------------------------------

        // One of the two has found the relics and stays where they were.
        IEnumerator SiegeOfOne()
        {
            guarded=true;
            Day.SetPaused(false);
            EmptyPockets();
            FenceOn();
            int day=Day.CurrentDay;
            Day.ForceStartNight();
            yield return Frames(3);
            Need("night 6",Day.IsNight && Day.CurrentDay==day && CampaignRules.Rule(day)==NightRule.Siege,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Check("the den was fed",State.FedTonight && Relics==0,$"fed {State.FedTonight}, {Relics} relics left");
            Same("one of them stays there",Hunt.Out.Count(),1);
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
        }

        // A night that nobody saw the end of. The same evening is played again afterwards.
        IEnumerator SiegeUnpaid()
        {
            var evening=Snapshot();
            var w=State.Work(true);
            State.TestTank(200);
            Need("the generator runs",State.On("base/on"));
            guarded=false;
            Day.SetPaused(false);
            int day=Day.CurrentDay;
            Money(500);
            for(int i=0;i<4 && !Body.IsDead;i++)
            {
                yield return Until("the next blow counts",30,()=>!Body.IsInvulnerable);
                Body.TakeDamage(1);
                yield return Frames(2);
            }
            Need("nobody is alive",Body.IsDead);
            yield return Until("dawn does not wait",14,()=>Day.CurrentDay==day+1 && !Day.IsNight,()=>$"day {Day.CurrentDay}");
            yield return Wait(3);
            Check("nobody is paid for a night he did not see",Bank.CurrentMoney==500-CampaignRules.ReviveCost,$"${Bank.CurrentMoney}, the job was worth ${w.pay}");
            yield return Leave();
            System.IO.File.WriteAllText(WorldCampaign.PathFor(report.seed),evening.Save());
            yield return Enter(report.seed,false);
            guarded=true;
            Day.SetPaused(true);
            Need("the same evening once more",Day.IsNight && Day.CurrentDay==day,$"day {Day.CurrentDay}, night {Day.IsNight}");
            yield return Until("the howl is over",12,()=>Hunt.Out.All(x=>x.CurrentState!=WerewolfState.Howling));
        }

        IEnumerator SiegePaid()
        {
            var w=State.Work(true);
            Same("in the siege the work is at home",w.job,Job.Power);
            yield return Wait(30);
            Check("it has not failed",!State.WorkFailed(true));
            Inside();
            int money=Bank.CurrentMoney;
            State.TestTank(200);
            Need("the generator still runs",State.On("base/on"));
            Day.SetPaused(false);
            Day.ForceStartNextDay();
            yield return Frames(4);
            Check("the morning pays for it",Bank.CurrentMoney-money>=w.pay || Bank.CurrentRunState!=GameManager.RunState.Playing,$"+${Bank.CurrentMoney-money}, state {Bank.CurrentRunState}");
        }
    }
}
