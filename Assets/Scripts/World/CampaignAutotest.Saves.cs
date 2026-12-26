using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Call=DebtHunt.World.CampaignState.Call;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Task=DebtHunt.World.CampaignRules.Work;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // Somebody leaves in the middle of everything new and comes back. What was going on goes on, nothing is paid, given or lost twice.
    // The visits, the question at the end, the last hunt, the saw and the siege are saved in the scenarios they belong to.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Saves()
        {
            Quick();
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the clock waits",5,Still());
            yield return Do("three numbers of four",300,SafeBetween());
            yield return Do("the safe has just been opened",300,SafeLeft());
            yield return Do("with his eyes at the glass",200,GlassLeft());
            yield return Do("fittings",300,FittingsKept());
            yield return Do("with a foot in a trap",400,TrapsKept());
            yield return Do("a thing in the air",400,FlightKept());
            yield return Do("half a job",300,HalfJob());
            yield return Do("the swap of the day",200,SwapKept());
            yield return Do("while the bell swings",200,BellKept());
            yield return Do("with the cart in his hands",300,CartKept());
            yield return Do("bitten, one door wedged, one broken",300,DoorsKept());
            yield return Must("dawn 2",300,Tomorrow());
            yield return Do("day 2: the crate",400,FindKept(CampaignState.Crate));
            yield return Do("day 2: a container and a wooden box",300,BoxesKept());
            yield return Do("day 2: asleep on the bunk",200,BunkLeft());
            yield return Must("night 2",60,Evening());
            yield return Do("night 2: lamp and fire",300,FiresKept());
            yield return Do("night 2: half a job after dark",300,HalfWatch());
            yield return Do("night 2: with the headphones on",300,ListenLeft());
            yield return Must("dawn 3",300,Tomorrow());
            yield return Do("day 3: half of the money is paid",400,VisitKept());
            yield return Do("day 3: the backpack",400,FindKept(CampaignState.Pack));
            yield return Do("day 3: two relics in his bed",300,DenKept());
            yield return Must("night 3",60,Evening());
            yield return Do("night 3: what goes wrong tonight",300,TroubleKept());
            yield return Do("night 3: he has eaten",300,FedKept());
            yield return Do("night 3: the generator has choked",300,ChokeKept());
            yield return Do("night 3: the engine of the truck",300,EngineLeft());
            yield return Do("night 3: dead",400,DeadKept());
            yield return Do("a world of an older build",1200,OldWorlds());
        }

        // Out in the middle of it, and in again. The player begins at home, whatever he was doing.
        IEnumerator Again(string what,string expected=null,bool alive=true)
        {
            bool still=Day.IsPaused,safe=guarded;
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            guarded=safe;
            var after=Snapshot();
            if(still) Day.SetPaused(true);
            var changed=Differences(before,after).Where(d=>expected==null || !d.StartsWith(expected,StringComparison.Ordinal)).ToArray();
            Check(what+": it comes back as it was",changed.Length==0,string.Join("; ",changed));
            if(!alive) yield break;
            yield return Wait(1.8f);                                    // the door of an open safe swings open once more
            bool stands=Standing(out string why);
            Check(what+": he is at home",stands && Flat(Feet,State.Home.transform.position)<24,$"{why}, {Flat(Feet,State.Home.transform.position):0} m from the cabin");
            Check(what+": his hands and feet are free",Me.IsMovementEnabled && Hull.enabled && !Me.Held && State.HeldUntil==0 && !Me.Burdened && !State.Peering && Eye.fieldOfView>40 && Up,
                $"moves {Me.IsMovementEnabled}, held {Me.Held}, burdened {Me.Burdened}, peering {State.Peering}, view {Eye.fieldOfView:0}, on the bunk {!Up}");
        }

        IEnumerator ReadNote(int note)
        {
            paused=true;
            Use(State.Home.Socket("note/"+note));
            yield return Frames(3);
            CampaignMenu.Close();
            yield return Frames(2);
            paused=false;
        }

        // --- the safe ------------------------------------------------------------------------------------------------------------

        IEnumerator SafeBetween()
        {
            string safe=State.Home.Socket("safe");
            for(int k=0;k<3;k++) yield return ReadNote((int)State.DigitAt(k));
            string dial=Dial;
            Same("one number is missing",dial.Count(c=>c=='?'),1);
            yield return Again("three numbers of four");
            Same("the same three numbers are known",Dial,dial);
            Use(safe);
            yield return Frames(2);
            Check("it stays shut",!State.SafeOpen);
            yield return ReadNote((int)State.DigitAt(3));
            Check("the last number is known",!Dial.Contains('?') && Dial.StartsWith(dial.Substring(0,3),StringComparison.Ordinal),$"{dial} became {Dial}");
        }

        IEnumerator SafeLeft()
        {
            string safe=State.Home.Socket("safe");
            var at=State.Scenery.Safe.position;
            EmptyPockets();
            string before=Loot(at,2.6f);
            Use(safe);
            yield return Frames(3);
            Need("the safe is open",State.SafeOpen);
            yield return Wait(4);                                       // the door takes its time
            string lies=Loot(at,2.6f),seen=Apparent();
            Same("four things lie before it",Pieces(lies)-Pieces(before),4);
            yield return Again("the safe is open");
            yield return Wait(4);
            Same("the same things lie before it",Loot(at,2.6f),lies);
            Same("and it looks the same",Apparent(),seen);
            foreach(var item in State.TestItems.Values.Where(i=>i && !i.IsInInventory && Vector3.Distance(i.transform.position,at)<2.6f).ToArray())
            {
                string name=item.name;
                Check($"{name} lies well after loading",Lies(item)=="",Lies(item));
                Grab($"{name} can be picked up after loading",item);
                yield return Frames(2);
            }
            EmptyPockets();
            int things=State.TestItems.Count;
            paused=true;
            Use(safe);
            yield return Frames(3);
            Check("the letter can be read, and nothing comes out twice",CampaignMenu.Open && State.TestItems.Count==things,$"{things} things, now {State.TestItems.Count}");
            CampaignMenu.Close();
            yield return Frames(2);
            paused=false;
        }

        // --- by day ---------------------------------------------------------------------------------------------------------------

        IEnumerator GlassLeft()
        {
            paused=true;
            Use(State.Key(Kind.Lookout,"glass"));
            yield return Wait(.6f);
            Need("his eyes are at the glass",State.Peering);
            string stock=State.Word("stock");
            yield return Again("with his eyes at the glass");
            Same("what he has seen is still on the map",State.Word("stock"),stock);
        }

        IEnumerator FittingsKept()
        {
            EmptyPockets();
            Need("the shop is reached",Reach(Device(State.Home.Socket("radio")),out var spot)>0);
            Warp(spot.foot);
            yield return Frames(2);
            Money(CampaignRules.Fittings.Sum(f=>f.price)+20);
            for(int i=0;i<CampaignRules.Fittings.Length;i++) { State.Buy(CampaignState.FirstFitting+i,Me.gameObject); yield return Frames(2); }
            Same("all of it is paid",Bank.CurrentMoney,20);
            string seen=Fitted(),stock=State.Word("stock");
            Check("all of it can be seen",!seen.Contains(" x0") && stock.Length>4,seen.Replace('\n',',')+" "+stock);
            yield return Again("fittings");
            Same("all of it is still there",Fitted(),seen);
            Around("the door still holds twice as long",State.Hold(Device(State.Home.Socket("door"))),CampaignRules.DoorHold*2,.1);
            Same("the ranger's map still knows what lies where",State.Word("stock"),stock);
            Money(1000);
            Need("the shop is reached once more",Reach(Device(State.Home.Socket("radio")),out spot)>0);
            Warp(spot.foot);
            yield return Frames(2);
            for(int i=0;i<CampaignRules.Fittings.Length;i++) { State.Buy(CampaignState.FirstFitting+i,Me.gameObject); yield return Frames(2); }
            Same("nobody buys it twice",Bank.CurrentMoney,1000);
        }

        // One sprung, one bent, one set by himself, and his own foot in the next one.
        IEnumerator TrapsKept()
        {
            guarded=true;
            string mine=null;
            if(Owned)
            {
                Yard(4);
                Hold("Trap");
                var before=Traps(CampaignState.Armed);
                for(int a=0;a<6 && mine==null;a++)
                {
                    Me.transform.rotation*=Quaternion.Euler(0,a*60,0);
                    Look(Feet+Me.transform.forward*2);
                    Click();
                    yield return Frames(3);
                    mine=Traps(CampaignState.Armed).Except(before).FirstOrDefault();
                }
                Need("his own trap is set",mine!=null);
            }
            // The first ones lie around the den, and somebody sleeps there. He steps into one of the village.
            var wild=Traps(CampaignState.Armed).Where(id=>id!=mine).Reverse().ToArray();
            if(!Check("three rusty ones are armed",wild.Length>=3,wild.Length)) yield break;
            State.TestLevel(wild[1],CampaignState.Snapped);
            State.TestLevel(wild[2],CampaignState.Bent);
            Warp(State.PoseOf(wild[0]).position);
            yield return Until("the iron holds him",3,()=>State.HeldUntil>0);
            string seen=Apparent();
            yield return Again("with a foot in a trap");
            Same("every trap is as it was",Apparent(),seen);
            if(mine==null) yield break;
            yield return Wait(1.5f);
            Warp(State.PoseOf(mine).position);
            yield return Until("his own one bites after loading, too",3,()=>State.HeldUntil>0 && (int)State.Level(mine)==CampaignState.Snapped,()=>State.Level(mine));
            yield return Until("and lets go",CampaignRules.TrapPlayer+1,()=>State.HeldUntil==0 && !Me.Held);
        }

        IEnumerator FlightKept()
        {
            foreach(bool thrown in new[]{true,false})
            {
                string how=thrown ? "thrown" : "dropped";
                Yard(5);
                EmptyPockets();
                var thing=Hold("Loot_ScrapMetal");
                Look(Eye.transform.position+Me.transform.forward*9+Vector3.up*1.6f);
                if(thrown) Click(); else Need("G lets it fall",Bag.DropSelectedItem());
                yield return Frames(3);
                Check(how+": it is still in the air",!thing.IsInInventory && !Rests(thing));
                var at=thing.transform.position;
                yield return Again(how);
                var there=State.TestItems.Values.FirstOrDefault(i=>Named(i,"Loot_ScrapMetal") && !i.IsInInventory && Vector3.Distance(i.transform.position,at)<.1f);
                if(!Check(how+": it lies where it was going to",there,Spot3(at))) continue;
                Check(how+": and lies well",Rests(there) && Lies(there)=="",Lies(there));
                Grab(how+": it can be picked up",there);
                yield return Frames(2);
            }
            EmptyPockets();
        }

        IEnumerator HalfJob()
        {
            State.Work(false);
            void Offered() => byDay.SetValue(State,together);
            Offered();
            State.TestLevel(DayWork,0);
            State.TestLevel(DayWork+"/done",0);
            Hold(together.prefab);
            Use(Bench);
            yield return Frames(2);
            Same("one of two is delivered",State.WorkHave(false),1);
            yield return Again("half a job");
            Offered();                                                  // the test has made this job up, so the test has to repeat it
            Same("one of two is still delivered",State.WorkHave(false),1);
            Hold(together.prefab);
            yield return Paid("the other half",false,together.pay,()=>Once(Bench),true);
            yield return Again("a job that is done");
            Offered();
            Check("it stays done",State.WorkDone(false));
            int money=Bank.CurrentMoney,worth=State.Worth(Hold(together.prefab));
            Use(Bench);
            yield return Frames(2);
            Same("and is not paid once more",Bank.CurrentMoney-money,worth);
        }

        IEnumerator SwapKept()
        {
            var s=State.SwapToday;
            string buyer=State.Key(Kind.Shelter,"buyer"),deal=Bargain;
            EmptyPockets();
            Hold(s.want);
            Use(buyer);
            yield return Frames(3);
            Same("today's swap is taken",(int)State.Level(CampaignState.Swapped),Day.CurrentDay);
            yield return Again("after the swap");
            Same("he wants the same as before",Bargain,deal);
            EmptyPockets();
            int money=Bank.CurrentMoney;
            Hold(s.want);
            Use(buyer);
            yield return Frames(2);
            Check("one swap a day, also after loading",Bank.CurrentMoney>money && Count(s.want)==0,$"${Bank.CurrentMoney-money}");
            EmptyPockets();
        }

        IEnumerator BellKept()
        {
            string bell=State.Key(Kind.Settlement,"bell");
            Use(bell);
            yield return Wait(2);
            Need("it swings",State.On(bell));
            yield return Again("while the bell swings");
            float left=Clocks.TryGetValue(bell,out float t) ? t : 0;
            int since=said.Count;
            Use(bell);
            yield return Frames(2);
            Check("nobody rings it twice in a row",State.On(bell) && Clocks[bell]<=left,$"{left:0} s, then {Clocks[bell]:0} s");
            Spoke("he is told why",since);
            Clocks[bell]=1;
            yield return Until("then it rests",5,()=>!State.On(bell));
        }

        IEnumerator CartKept()
        {
            string id=State.Key(Kind.Settlement,"cart");
            yield return CartHome();
            foreach(string prefab in new[]{"Loot_ScrapMetal","Loot_OldTools"}) { Hold(prefab); Use(id); yield return Frames(2); }
            EmptyPockets();
            Use(id);
            yield return Frames(2);
            Need("he pulls the cart",State.CartTaken && Me.Burdened);
            var way=(Doorstep()-State.Home.transform.position).normalized;
            var from=State.Scenery.Cart.position;
            for(float t=0;t<2.5f;t+=Time.deltaTime) { Hull.Move((way*2.2f+Vector3.down*4)*Time.deltaTime); yield return null; }
            var at=State.Scenery.Cart.position;
            Check("he has pulled it for some metres",Flat(at,from)>2,$"{Flat(at,from):0.0} m");
            yield return Again("with the cart in his hands");
            Check("nobody pulls it",!State.CartTaken);
            Around("it stands where he let go",Vector3.Distance(State.Scenery.Cart.position,at),0,.35);
            Same("everything is still on it",State.CargoCount,2);
            FreeHand();
            Use(id);
            yield return Frames(2);
            Check("he can take it again",State.CartTaken && Me.Burdened);
            State.Use(id,Me.gameObject);
            yield return Frames(2);
        }

        static string Hinge(WorldDevice d) => FormattableString.Invariant($"{(d.opened ? "open" : "shut")} at {d.transform.localPosition:0.00} turned {d.transform.localEulerAngles:0}, ")+
            (d.TryGetComponent<Collider>(out var c) && c.enabled ? "solid" : "fallen");
        static int Bars() => FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t=>t.name=="Brace");

        IEnumerator DoorsKept()
        {
            var home=Device(State.Home.Socket("door"));
            var other=State.devices.Values.Where(d=>d.action==UseType.Door && d.site && d.site.kind!=Kind.Base).OrderBy(d=>d.id,StringComparer.Ordinal).FirstOrDefault(d=>Reach(d,out _)>0);
            Need("there are two doors",home && other);
            EmptyPockets();
            foreach(var d in new[]{home,other}) if(d.opened) { Use(d.id); yield return Frames(2); }
            Hold("Loot_ScrapMetal");
            Use(home.id);
            yield return Frames(2);
            Hunt.Break(other);
            yield return Wait(2);                                       // it falls
            Need("one is wedged, one is broken",State.Propped(home) && State.On(other.id+"/broken"));
            string one=Hinge(home),two=Hinge(other),first=home.id,second=other.id;
            int bars=Bars();
            State.TestLevel(CampaignState.BiteId(Body),2);
            guarded=true;
            yield return Again("bitten, one door wedged, one broken");
            Same("the bite has not healed",(int)State.Level(CampaignState.BiteId(Body)),2);
            Same("the wedged door is as it was",Hinge(Device(first)),one);
            Same("the bar is still under it",Bars(),bars);
            Same("the broken door is as it was",Hinge(Device(second)),two);
            EmptyPockets();
            Use(first);
            yield return Frames(2);
            Check("the wedged one opens from inside",Device(first).opened && !State.Propped(Device(first)));
            State.Use(second,Near(second));
            yield return Frames(2);
            Check("the broken one stays broken",State.On(second+"/broken") && Device(second).opened);
            Unbitten();
        }

        // --- finds and boxes ---------------------------------------------------------------------------------------------------------

        IEnumerator FindKept(string id)
        {
            Need(id+" lies about today",(int)State.Level(id)==1);
            var at=State.PoseOf(id).position;
            Inside();
            yield return Frames(3);
            string seen=Apparent();
            yield return Again(id+", closed");
            Same(id+": it looks as before",Apparent(),seen);
            Check(id+": it stands where it stood",Vector3.Distance(Device(id).transform.position,at)<.1f && Device(id).gameObject.activeInHierarchy,Spot3(Device(id).transform.position));
            if(id==CampaignState.Pack) Check("the crows are back on it",State.Scenery.Feeding);
            EmptyPockets();
            string before=Loot(at,3);
            Use(id);
            yield return Frames(3);
            Same(id+" has been searched",(int)State.Level(id),2);
            yield return Wait(2);
            string lies=Loot(at,3);
            Same(id+": things around it",Pieces(lies)-Pieces(before),id==CampaignState.Crate ? 3 : 2);
            seen=Apparent();
            yield return Again(id+", searched");
            Same(id+": the same things around it",Loot(at,3),lies);
            Same(id+": it still looks searched",Apparent(),seen);
            if(id==CampaignState.Pack) Check("no crow sits on an empty one",!State.Scenery.Feeding);
            int money=Bank.CurrentMoney,things=State.TestItems.Count;
            EmptyPockets();
            Use(id);
            yield return Frames(2);
            Check(id+" gives nothing twice",Bank.CurrentMoney==money && State.TestItems.Count==things,$"${Bank.CurrentMoney-money}, {State.TestItems.Count-things} more things");
        }

        IEnumerator BoxesKept()
        {
            var box=State.devices.Values.FirstOrDefault(d=>d.action==UseType.Freight && State.Scratches(d)) ?? State.devices.Values.FirstOrDefault(d=>d.action==UseType.Freight && !State.On(d.id));
            var crate=State.devices.Values.Where(d=>d.action==UseType.Chest && !d.opened).OrderBy(d=>d.id,StringComparer.Ordinal).FirstOrDefault(d=>Reach(d,out _)>0);
            Need("there is something to open",box && crate);
            string one=box.id,two=crate.id;
            guarded=true;
            EmptyPockets();
            Hold("Loot_OldTools");
            Use(one);
            yield return Frames(3);
            Use(two);
            yield return Frames(3);
            string Inside(string id) => string.Join(", ",State.TestItems.Where(p=>p.Value && p.Key.StartsWith(id+"/contents",StringComparison.Ordinal)).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value.name+" "+Put(p.Value.transform.position)));
            string first=Inside(one),second=Inside(two);
            Check("both had something in them",first.Length>0 && second.Length>0,first+"; "+second);
            yield return Again("both boxes are open");
            Same("what was in the container",Inside(one),first);
            Same("what was in the box",Inside(two),second);
            Check("nothing scratches in it any more",!State.Scratches(Device(one)) && State.On(one));
            Check("the box is still open",Device(two).opened);
            int things=State.TestItems.Count;
            EmptyPockets();
            Hold("Loot_OldTools");
            State.Use(one,Near(one));
            yield return Frames(2);
            Same("the tools are not wasted on it",Count("Loot_OldTools"),1);
            EmptyPockets();
            State.Use(two,Near(two));
            yield return Frames(2);
            Check("nothing comes out twice",State.TestItems.Count<=things,$"{things} things, now {State.TestItems.Count}");
        }

        IEnumerator BunkLeft()
        {
            guarded=true;
            Day.SetPaused(false);
            yield return LiesDown();
            yield return Wait(1);
            Check("the hours run",Day.Haste>8,Day.Haste);
            yield return Again("asleep on the bunk");
            Check("nobody lies there after loading",!State.LevelIds.Any(l=>l.StartsWith("lie/",StringComparison.Ordinal) && State.On(l)));
            yield return LiesDown("he can lie down again");
            State.Use(Bunk,Me.gameObject);
            yield return Frames(3);
            Check("and get up",Up);
            yield return EyesBack();
            Day.SetPaused(true);
        }

        // --- after dark -----------------------------------------------------------------------------------------------------------------

        // Lights are switched off when nobody is near enough to see them, so he goes there and looks.
        int shine;
        IEnumerator Shine(params string[] ids)
        {
            shine=0;
            foreach(string id in ids)
            {
                Near(id);
                yield return Wait(1.5f);
                // Beside the big lamp on the tower stands a small one that burns every night, and the player may have his own.
                bool tower=id.EndsWith("/lamp") && State.Scenery.TowerLamp;
                var at=tower ? State.Scenery.TowerLamp.position+Vector3.up*.42f : Device(id).transform.position;
                if(FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l=>l.enabled && l.intensity>.01f && !l.GetComponentInParent<PlayerController>() &&
                    Vector3.Distance(l.transform.position,at)<(tower ? .6f : 2.4f))) shine++;
            }
        }
        static bool Ringed() => FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None).Any(o=>o.name=="Fire keeps him away" && o.enabled);

        IEnumerator FiresKept()
        {
            string fire=State.Key(Kind.Camp,"fire"),lamp=State.Key(Kind.Lookout,"lamp");
            bool wet=State.World==WorldCondition.Downpour;
            EmptyPockets();
            State.TestLevel(State.Key(Kind.Camp,"burnt"),0);
            if(!wet) Use(fire);
            Use(lamp);
            yield return Wait(14);
            Need("both burn",(wet || State.On(fire)) && State.On(lamp));
            var burning=wet ? new[]{lamp} : new[]{lamp,fire};
            yield return Shine(burning);
            Same("both give light",shine,burning.Length);
            if(!wet) Check("the wolf is kept out of the light",Ringed());
            Inside();
            yield return Again("while lamp and fire burn");
            yield return Wait(14);
            Need("both still burn",(wet || State.On(fire)) && State.On(lamp));
            yield return Shine(burning);
            Same("both still give light",shine,burning.Length);
            if(!wet) Check("the wolf is still kept out of it",Ringed());
            Clocks[lamp]=1;
            if(!wet) Clocks[fire]=1;
            yield return Until("they burn down as ever",5,()=>!State.On(lamp) && !State.On(fire));
            yield return Wait(2);
            yield return Shine(burning);
            Check("no light is left",shine==0 && !Ringed(),$"{shine} still shine, ring {Ringed()}");
            Inside();
        }

        IEnumerator HalfWatch()
        {
            var watch=new Task {job=Job.Watch,need=20,pay=240};
            State.Work(true);
            byNight.SetValue(State,watch);
            State.TestLevel(NightWork,0);
            State.TestLevel(NightWork+"/done",0);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            var wolf=Wolf;
            Need("a wolf is out",wolf);
            yield return Clearing(18);
            for(float t=0;t<20 && State.WorkHave(true)<8;t+=Time.deltaTime)
            {
                if(Flat(wolf.transform.position,Feet) is >23 or <3) wolf.GetComponent<NavMeshAgent>().Warp(there);
                yield return null;
            }
            Inside();
            int have=State.WorkHave(true);
            Need("a part of it is done",have is >=8 and <20,have);
            yield return Again("in the middle of watching him");
            byNight.SetValue(State,watch);
            Same("nothing of it is forgotten",State.WorkHave(true),have);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            yield return Paid("the other half",true,watch.pay,()=>Beside(watch.need-have));
        }

        IEnumerator ListenLeft()
        {
            string mast=State.Key(Kind.Radio,"mast");
            State.Work(true);
            byNight.SetValue(State,atTheMast);
            State.TestLevel(NightWork,0);
            State.TestLevel(NightWork+"/done",0);
            EmptyPockets();
            Use(mast);
            yield return Wait(6);
            Need("he listens",State.On(State.ListenId));
            yield return Again("with the headphones on","running lost: "+State.ListenId);
            byNight.SetValue(State,atTheMast);
            Check("he does not listen from home",!State.On(State.ListenId) && !State.WorkDone(true));
            Use(mast);
            yield return Frames(2);
            Check("he can listen again",State.On(State.ListenId));
            yield return Until("until he has heard it",25,()=>!State.On(State.ListenId));
            Check("and is paid for it",State.WorkDone(true));
            Inside();
        }

        // --- day 3 ------------------------------------------------------------------------------------------------------------------------

        IEnumerator VisitKept()
        {
            string pay=State.Home.Socket("pay");
            yield return Collector();
            int due=State.DueNow;
            Need("something is due",due>100,due);
            EmptyPockets();
            Money(due-100);
            Use(pay);
            yield return Frames(2);
            Same("most of it is paid",State.DueNow,100);
            yield return Wait(10);
            yield return Again("half of the money is paid");
            Same("he still waits",State.Collector,Call.Waiting);
            Same("for the rest of it",State.DueNow,100);
            Money(135);
            Use(pay);
            yield return Frames(2);
            Check("the rest is paid",State.DueNow==0 && Bank.CurrentMoney==35,$"${State.DueNow} due, ${Bank.CurrentMoney} left");
            yield return HeLeaves();
            Same("no strike",State.Strikes,0);
        }

        IEnumerator DenKept()
        {
            yield return LayRelics();
            yield return Again("two relics in his den");
            Same("they still lie there",Relics,2);
            guarded=true;
        }

        static readonly FieldInfo senses=typeof(WerewolfAI).GetField("senses",BindingFlags.NonPublic|BindingFlags.Instance);
        float Roam => Wolf && senses?.GetValue(Wolf) is CampaignRules.Senses s ? s.roam : -1;

        IEnumerator FedKept()
        {
            Check("he has eaten",State.FedTonight && Relics==0,$"fed {State.FedTonight}, {Relics} relics left");
            float roam=Roam;
            Check("and stays near his den",roam is >0 and <100,$"{roam} m");
            yield return Again("he has eaten");
            Check("he has still eaten",State.FedTonight && Relics==0,$"fed {State.FedTonight}, {Relics} relics left");
            Same("and still stays there",Roam,roam);
            Same("as many wolves as before",Hunt.Out.Count(),CampaignRules.Wolves(Day.CurrentDay,State.World));
        }

        // The dusk draws them, and nobody writes them down. Whoever loads must not get a quieter night for it.
        IEnumerator TroubleKept()
        {
            string Ahead() => string.Join(", ",new[]{("knock",Secret("knock")),("choke",choking),("voice",talking)}.Where(x=>(float)x.Item2.GetValue(State)<999).Select(x=>x.Item1));
            Same("a knock, a choke and a voice lie ahead",Ahead(),"knock, choke, voice");
            yield return Again("trouble lies ahead");
            Same("it still does",Ahead(),"knock, choke, voice");
        }

        IEnumerator ChokeKept()
        {
            string power=State.Home.Socket("generator");
            FenceOn();
            choking.SetValue(State,0f);
            yield return Frames(3);
            Need("the generator has choked",State.On(CampaignState.Choke) && !State.On(CampaignState.Power));
            yield return Again("the generator has choked");
            Check("it is still choked",State.On(CampaignState.Choke) && !State.On(CampaignState.Power));
            EmptyPockets();
            Use(power);
            yield return Frames(2);
            Check("the line is cleared first",!State.On(CampaignState.Choke) && !State.On(CampaignState.Power));
            Use(power);
            yield return Frames(2);
            Check("then it runs",State.On(CampaignState.Power));
            yield return Again("the generator runs");
            Check("it still runs",State.On(CampaignState.Power));
        }

        IEnumerator EngineLeft()
        {
            string truck=State.Key(Kind.Truck,"truck");
            guarded=true;
            foreach(string prefab in new[]{"Loot_CopperCoil","Loot_OldTools","Canister"}) { Hold(prefab); Use(truck); yield return Frames(2); }
            EmptyPockets();
            Use(truck);
            yield return Wait(5);
            Need("the engine warms up",State.On(truck+"/run"));
            yield return Again("the engine is running");
            Check("nobody drives off from home",!State.On(truck+"/run") && Bank.CurrentRunState==GameManager.RunState.Playing);
            Same("nothing is missing",State.Missing(truck),"");
            EmptyPockets();
            Use(truck);
            yield return Frames(2);
            Check("it starts again",State.On(truck+"/run"));
            Clocks.Remove(truck+"/run");
            State.TestLevel(truck+"/run",0);
        }

        // Nobody escapes the price of a death by leaving, and nobody dies twice of it.
        IEnumerator DeadKept()
        {
            Inside();
            Unbitten();
            guarded=false;
            Money(500);
            Day.SetPaused(false);
            yield return Dies();
            yield return Frames(3);
            int day=Day.CurrentDay,deaths=State.TestData.deaths;
            yield return Again("dead",null,false);
            Check("he is still dead",Body.IsDead);
            yield return Until("dawn does not wait",14,()=>Day.CurrentDay==day+1 && !Day.IsNight,()=>$"day {Day.CurrentDay}, night {Day.IsNight}");
            yield return Wait(1);
            Check("the rangers have brought him back",!Body.IsDead && Me.IsMovementEnabled && Standing(out _),$"{Body.CurrentHearts} hearts");
            Same("for their price",Bank.CurrentMoney,500-CampaignRules.ReviveCost);
            Same("he died once",State.TestData.deaths,deaths);
        }

        // --- a world of an older build --------------------------------------------------------------------------------------------

        // Since it was saved the small places of its forest have been put elsewhere. One is made here: what this build writes, without the
        // word that says how its places were drawn up. "-dhold a.json,b.json" names real ones.
        const string PlanMark="spots/plan",Anew="/again";
        IEnumerator OldWorlds()
        {
            yield return Enter(report.seed);
            guarded=true;
            Day.SetPaused(true);
            foreach(int i in Enumerable.Range(0,State.Spots.Count).Where(i=>Reach(Device(SpotId(i)),out _,3)>=3).Take(4).ToArray()) yield return Empties(i,null);
            Warp(Doorstep());
            var made=Snapshot();
            yield return Leave();
            made.marks.RemoveAll(m=>m.id==PlanMark);
            yield return OldWorld("made here",made.Save());
            foreach(var file in Argument("-dhold","").Split(',',StringSplitOptions.RemoveEmptyEntries))
                if(Check("there is "+file,File.Exists(file),null,false)) yield return OldWorld(Path.GetFileNameWithoutExtension(file),File.ReadAllText(file));
        }

        IEnumerator OldWorld(string name,string json)
        {
            var old=WorldCampaign.Load(json);
            int seed=old.recipe.seed;
            static bool Small_(WorldCampaign.Mark m) => m.id==PlanMark || m.id.StartsWith(CampaignState.SpotKey,StringComparison.Ordinal);
            var robbed=old.marks.Where(m=>m.value>0 && Small_(m) && m.id!=PlanMark && !m.id.EndsWith(Anew,StringComparison.Ordinal))
                .Select(m=>int.Parse(m.id.Substring(CampaignState.SpotKey.Length))).ToArray();
            Need(name+": it is an old one",old.marks.All(m=>m.id!=PlanMark) && robbed.Length>0,$"{robbed.Length} places searched");
            if(session.Playing || session.Failed) yield return Leave();
            Slot(seed);
            Wipe(seed);
            File.WriteAllText(WorldCampaign.PathFor(seed),json);
            yield return Enter(seed,false);
            guarded=true;
            Day.SetPaused(true);
            yield return Wait(1.5f);
            Write($"      {name}: forest {seed}, day {old.day}, {robbed.Length} places searched, {old.dropped.Count} things on the ground, {old.load.Count} on the cart");
            Same(name+": no small place counts as searched",Enumerable.Range(0,State.Spots.Count).Count(State.Searched),0);
            Same(name+": it knows how the places are drawn up now",(int)State.Level(PlanMark),WorldSpots.Edition);
            // All the rest is as it was written down.
            var now=Snapshot();
            foreach(var one in new[]{old,now}) one.marks.RemoveAll(Small_);
            var changed=Differences(old,now);
            Check(name+": nothing else has changed",changed.Count==0,string.Join("; ",changed));
            // What had fallen out of the old places lies where it lay, not inside a new one, and he can still take it.
            foreach(var item in old.dropped)
            {
                string thing=$"{name}: {item.prefab} ({item.id})";
                if(!State.TestItems.TryGetValue(item.id,out var it) || !it) { Check(thing+" still lies there",false,null,false); continue; }
                if(Lies(it)!="") Check(thing+" lies well",false,Lies(it),false);
                if(Reach(it,out _)==0) Check(thing+" can be picked up",false,Why(it),false);
            }
            int again=robbed.Where(i=>i<State.Spots.Count && Reach(Device(SpotId(i)),out _,3)>=3).DefaultIfEmpty(-1).First();
            Need(name+": one of the same number can be reached",again>=0);
            LootItem[] found=null;
            yield return Empties(again,x=>found=x);
            Check($"{name}: {Small(again,State.Spots[again])} can be searched, and something falls out",State.Searched(again) && found.Length is >=1 and <=4,
                $"searched {State.Searched(again)}, {found.Length} things");
            var ids=State.TestItems.Where(p=>found.Contains(p.Value)).Select(p=>p.Key).ToArray();
            Check(name+": with names of their own",!ids.Any(old.collected.Contains),string.Join(", ",ids));
            Warp(Doorstep());
            var saved=Snapshot();
            yield return Leave();
            yield return Enter(seed,false);
            guarded=true;
            Day.SetPaused(true);
            var kept=Differences(saved,Snapshot());
            Check(name+": saved and loaded once more it stays as it is",kept.Count==0,string.Join("; ",kept));
            Same(name+": this place is searched, and no other",string.Join(" ",Enumerable.Range(0,State.Spots.Count).Where(State.Searched)),again.ToString());
        }

        // Goes there and searches it. Where it does not work he takes another place to stand.
        IEnumerator Empties(int i,Action<LootItem[]> told)
        {
            var stands=new List<Stance>();
            var had=new HashSet<string>(State.TestItems.Keys);
            Reach(Device(SpotId(i)),out _,999,stands);
            EmptyPockets();
            for(int t=0;t<4 && stands.Count>0 && !State.Searched(i);t++)
            {
                var spot=stands[stands.Count*t/4];
                Warp(spot.foot);
                Look(spot.aim);
                yield return Frames(2);
                yield return HoldE(i,spot.aim,9,new Labours());
            }
            CampaignKeys.On=false;
            yield return Wait(.9f);
            told?.Invoke(Contents(i,had));
        }
    }
}
