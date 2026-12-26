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
        static readonly FieldInfo byDay=Secret("work"),talking=Secret("talk"),jamming=Secret("jamAt");
        const string DayWork="work/day";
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
            yield return Do("rusty traps",300,WildTraps());
            yield return Do("a trap of his own",200,OwnTraps());
            yield return Do("the shop",200,Shopping());
            yield return Do("the trader's can",60,TraderSells());
            yield return Do("all work the radio may ask for",300,AllWork());
            yield return Do("the bell by day",200,BellByDay());
            yield return Do("binoculars",60,Glass());
            yield return Do("a whistle",60,WhistleBlown());
            yield return Do("the container that is not empty",60,Scratched());
            for(int day=2;day<=5;day++)
            {
                yield return Must($"dawn {day}",300,Tomorrow());
                if(day==2) yield return Do("day 2: an hour on the bunk",120,SleptByDay());
                if(day==3) yield return Do("day 3: nobody sleeps while the collector is here",60,TooExciting("the collector is here",()=>State.CollectorHere));
                yield return Do($"day {day}: what lies about",300,Finds());
                if(day==4) yield return Do("day 4: two relics in his bed",120,LayRelics());
                if(day==5) yield return Must("day 5: asleep until dusk",300,AsleepUntilDusk());
                else yield return Must($"night {day}",60,Evening());
                if(day==3) yield return Do("night 3: the radio talks",120,RadioTalks());
                if(day==4) yield return Do("night 4: he stays at home",300,FedAndHome());
                if(day==3) yield return Do("night 3: nobody frees the log",200,SawDies());
                if(day==4) yield return Do("night 4: a running saw is saved",600,SawSaved());
                yield return Do($"night {day}: saved and loaded",900,SameAgain());
            }
            yield return Must("dawn 6",300,Tomorrow());
            yield return Do("day 6: two relics in his bed",120,LayRelics());
            yield return Must("night 6",60,SiegeOfOne());
        }

        IEnumerator InnerNames()
        {
            Need("fields of the state",byDay!=null && talking!=null && jamming!=null);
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
            Same("the work starts over",State.Level(DayWork)+State.Level(DayWork+"/done"),0f);
        }

        static string Title(Task w) => $"{w.job}{(w.prefab==null ? "" : " "+w.prefab)}{((int)w.place==0 ? "" : " "+(Kind)(int)w.place)} x{w.need} for {(w.can ? "a can" : w.parts+" parts")}";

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

        IEnumerator Once(string id) { Use(id); yield return Frames(2); }

        // --- the shop, the trader, the radio's work ---------------------------------------------------------------------------------

        int Parcels(string prefab) => State.TestItems.Values.Where(i=>i && Named(i,prefab) && !i.IsInInventory && State.Fenced(i.transform.position)).Sum(i=>i.StackCount);

        // One can a day, nothing on credit, a machine only with the next dawn and only once.
        IEnumerator Shopping()
        {
            EmptyPockets();
            Need("the shop is reached",Reach(Device(State.Home.Socket("radio")),out var spot)>0);
            Warp(spot.foot);
            yield return Frames(2);
            int can=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="Canister"),price=State.Price(can),before=Parcels("Canister");
            Money(price*3);
            for(int i=0;i<2;i++) { State.Buy(can,Me.gameObject); yield return Frames(2); }
            Same("one can a day",Parcels("Canister")-before,1);
            Same("and paid once",Bank.CurrentMoney,price*2);
            for(int i=0;i<CampaignRules.Fittings.Length;i++)
            {
                var f=CampaignRules.Fittings[i];
                if(!State.Offers(i)) { Note(f.name+": this build has no model of it"); continue; }
                Money(f.price-1);
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                yield return Frames(2);
                Check(f.name+": not on credit",!State.On(f.id) && Bank.CurrentMoney==f.price-1,Bank.CurrentMoney);
                Money(f.price*2+5);
                for(int k=0;k<2;k++) { State.Buy(CampaignState.FirstFitting+i,Me.gameObject); yield return Frames(2); }
                Check(f.name+": bought once",State.Fitted(i) && Bank.CurrentMoney==f.price+5,$"${Bank.CurrentMoney}");
                if(f.prefab!=null) Same(f.name+": it comes with the dawn",Parcels(f.prefab),0);
            }
            Money(0);
        }

        IEnumerator TraderSells()
        {
            string buyer=State.Key(Kind.Shelter,"buyer");
            EmptyPockets();
            Money(CampaignRules.TraderCan-1);
            Use(buyer);
            yield return Frames(2);
            Same("no can on credit",Count("Canister"),0);
            Money(CampaignRules.TraderCan*2);
            Use(buyer);
            yield return Frames(2);
            Check("a can for his price",Count("Canister")==1 && Bank.CurrentMoney==CampaignRules.TraderCan,$"{Count("Canister")} cans, ${Bank.CurrentMoney}");
            EmptyPockets();
            Use(buyer);
            yield return Frames(2);
            Check("he had only one",Count("Canister")==0 && Bank.CurrentMoney==CampaignRules.TraderCan,$"{Count("Canister")} cans, ${Bank.CurrentMoney}");
            Money(0);
        }

        // Every kind of work is done with the hands of a player and paid once, with parts or with a can.
        IEnumerator AllWork()
        {
            var kinds=new Dictionary<string,Task>();
            for(int stream=1;stream<4000;stream+=7)
                for(int day=1;day<=5;day++) { var w=CampaignRules.ByDay(stream*7919,day); kinds[Title(w)]=w; }
            foreach(var pair in kinds.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                var w=pair.Value;
                _=State.WorkToday;
                byDay.SetValue(State,w);
                State.TestLevel(DayWork,0);
                State.TestLevel(DayWork+"/done",0);
                State.TestLevel(State.Key(Kind.Radio,"mast"),0);
                Check(pair.Key+": it says what to do",State.WorkText.Length>8,State.WorkText);
                English(pair.Key,State.WorkText);
                Check(pair.Key+": it has a place on the map",State.WorkPlace.HasValue);
                EmptyPockets();
                int parts=State.Parts,cans=Parcels("Canister");
                for(int i=0;i<w.need && !State.WorkDone;i++)
                {
                    if(w.job==Job.Cook) Hold("ForestMushroom",w.need); else if(w.prefab!=null) Hold(w.prefab);
                    Use(w.job switch { Job.Sell => Bench, Job.Read => State.Home.Socket("note/"+(int)w.place), Job.Cook => State.Key(Kind.Settlement,"kitchen"), _ => State.Key(Kind.Radio,"mast") });
                    yield return Frames(2);
                    if(CampaignMenu.Open) CampaignMenu.Close();
                }
                Check(pair.Key+": done",State.WorkDone,State.WorkHave);
                Check(pair.Key+": paid",State.Parts-parts==(w.can ? 0 : w.parts) && Parcels("Canister")-cans==(w.can ? 1 : 0),$"{State.Parts-parts} parts, {Parcels("Canister")-cans} cans");
            }
            EmptyPockets();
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

        // --- the frame -----------------------------------------------------------------------------------------------------------------------------

        IEnumerator SameAgain()
        {
            Inside();
            yield return Wait(4);
            // A running saw would earn on while the test compares. It has a check of its own.
            yield return Until("nothing earns money by itself",150,()=>!Clocks.ContainsKey(State.Key(Kind.Sawmill,"saw")));
            var before=Snapshot();
            string offer=Title(State.WorkToday),traps=string.Join(" ",CampaignState.TrapIds.Select(i=>State.Level(i)));
            yield return Leave();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("it comes back as it was",changed.Count==0,string.Join("; ",changed));
            Same("the same work",Title(State.WorkToday),offer);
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

        // --- the wire between him and the wolf ---------------------------------------------------------------------------------------------------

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

    }
}
