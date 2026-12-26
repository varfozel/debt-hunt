using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        internal int TestHeavyHome => HeavyAtHome;
        internal string TestCovers(int missing) => Words(Covering(missing));
        internal string TestLies => LiesInYard(out string word,out _) ? word : "";
    }

    // Somebody who wants the most money for the least trouble. Every step is a way that once paid for nothing.
    internal sealed partial class CampaignAutotest
    {
        static readonly System.Reflection.FieldInfo doorLeft=typeof(WerewolfAI).GetField("stateTimer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        static string Fixed_(string prefab) => prefab+"|"+Rules.Pack(Rules.Whole,0,0);

        IEnumerable<Step> Cheats()
        {
            Quick();
            yield return Chapter("for nothing");
            yield return Must("enter",600,Enter(Home));
            yield return Do("a wrecked bench still buys",120,WreckedBuys());
            yield return Do("machines stay in the yard",60,MachinesStay());
            yield return Do("the collector is no buyer",900,NoBuyer());
            yield return Must("evening 3",300,ToNight(3));
            yield return Do("the cart outside the fence",200,CartOutside(false));
            yield return Do("somebody beside it",300,CartOutside(true));
            yield return Do("a piece it cannot reach",300,OutOfReach());
            yield return Do("one relic a night from the light",300,OneWisp());
            yield return Do("E again and again at the door",300,DoorFlicked());
            yield return Do("leaving is no way home: the glass",200,LeftAt(State.Key(Kind.Lookout,"glass")));
            yield return Do("leaving is no way home: the bell",200,LeftAt(State.Key(Kind.Settlement,"bell")));
            yield return Do("leaving is no way home: the mast",200,LeftAt(State.Key(Kind.Radio,"mast")));
            yield return Do("the saw a moment before dawn",120,SawAtDawn());
            yield return Do("out",120,Leave());
        }

        IEnumerator WreckedBuys()
        {
            guarded=true;
            string bench=State.Home.Socket("sale");
            State.TestLevel(CampaignState.Wrecked,1);
            State.TestLevel(CampaignState.PartsTin,0);
            Need("he gets to the bench",Reach(Device(bench),out var spot)>0);
            Warp(spot.foot);
            Money(0);
            var tv=State.TestHand(Me,"Loot_CopperCoil");
            Need("a coil in the pocket",tv);
            Use(bench);
            yield return Frames(3);
            Check("the coil is sold",Bank.CurrentMoney>0,Bank.CurrentMoney);
            State.TestBench(Fixed_(Tv));
            Use(bench);
            yield return Frames(3);
            Check("the piece comes off",Bag.Carried && Bag.Carried.Prefab==Tv && State.Word(CampaignState.OnBench)=="",State.Prompt(Device(bench)));
            if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
            State.TestLevel(CampaignState.Wrecked,0);
        }

        IEnumerator MachinesStay()
        {
            State.TestLoad("Loot_DrillPress");
            yield return Frames(2);
            Check("the cart is at home",State.CartHome);
            Same("nothing for the wolf",State.TestLies,"");
            State.TestLoad("Loot_DrillPress",Fixed_(Tv));
            Same("only the piece",State.TestLies,Fixed_(Tv));
            State.TestLoad();
            InYard();
            int before=State.TestHeavyHome;
            Lift(Tv).mended=Rules.Pack(Rules.Whole,0,0);
            Same("what he holds in his arms counts",State.TestHeavyHome-before,Rules.Worth(Tv,Rules.Pack(Rules.Whole,0,0)));
            Bag.ServerConsume(PlayerInventory.Arms);
            yield return Frames(2);
        }

        // Letting him have the pieces must not be a second van that pays the whole price.
        IEnumerator NoBuyer()
        {
            guarded=true;
            yield return ToDay(2);
            yield return Clean();
            State.TestBench("");
            State.TestLoad();
            Money(10);
            Inside();
            Day.SetPaused(false);
            Day.ForceStartNight();
            yield return Frames(3);
            State.TestQuiet();
            int since=said.Count;
            yield return Wait(29);
            Same("he says in the evening that goods count less",said.Skip(since).Count(s=>s.Contains("for less than the buyer pays")),1);
            Day.SkipToDawn();
            yield return Frames(6);
            Same("day",Day.CurrentDay,3);
            string box=Fixed_(Rules.Strongbox),bench=State.Home.Socket("sale");
            Need("he gets to the bench",Reach(Device(bench),out var spot)>0);
            Warp(spot.foot);
            State.TestBench(Fixed_(Tv));
            yield return Rest(1);
            Check("a television alone is sold without a word",State.Prompt(Device(bench)).Contains("[R] Sell it"),State.Prompt(Device(bench)));
            State.Put(box,State.Home.transform.position+new Vector3(5,0,1));
            for(float t=Time.unscaledTime;Time.unscaledTime<t+.3f;) yield return null;
            Check("beside an opened strongbox he is warned",State.Prompt(Device(bench)).Contains("Then the van has no room for the strongbox today"),State.Prompt(Device(bench)));
            Same("the strongbox goes last",State.TestCovers(100),Fixed_(Tv));
            State.TestBench("");
            Same("and only when nothing else is enough",State.TestCovers(100),box);
            int due=State.DueNow,gives=Rules.Pledged(State.Price(Rules.Strongbox,Rules.Pack(Rules.Whole,0,0))),paid=State.PaidIn,room=State.VanRoom;
            Money(due-100);
            since=said.Count;
            yield return Collector();
            yield return HeLeaves();
            yield return Wait(12);
            Same("no strike",State.Strikes,0);
            Same("four fifths of the price, all of it paid in",State.PaidIn-paid,due-100+gives);
            Same("nothing comes back as money",Bank.CurrentMoney,0);
            Same("the van is as it was",State.VanRoom,room);
            Check("he says what it counts for",said.Skip(since).Any(s=>s.Contains($"${gives-100} of it counts for day 5")),string.Join(" / ",said.Skip(since)));
        }

        // Twenty meters outside the fence.
        bool PutOutside(out Vector3 floor)
        {
            var home=State.Home.transform.position;
            for(int i=0;i<36;i++)
                if(State.Ground(home+Quaternion.Euler(0,i*10,0)*Vector3.forward*(State.Scenery.Ring+20),out floor) && CampaignState.Clear(floor,1)) return true;
            floor=home;
            return false;
        }

        IEnumerator CartOutside(bool watched)
        {
            if(Day.IsNight) { Day.SkipToDawn(); yield return Frames(8); }
            if(Rules.IsVisit(Day.CurrentDay)) { Money(State.DueNow); State.Use(State.Home.Socket("pay"),Me.gameObject); yield return Frames(3); }
            guarded=true;
            Need("open ground outside",PutOutside(out var floor));
            State.TestCartAt(floor,0);
            State.TestBench("");
            State.TestLoad();
            yield return Frames(2);
            Check("the cart is out",!State.CartHome);
            int before=State.TestHeavyHome;
            State.TestLoad(Tv,Fixed_(Tv),Fixed_(Clockwork));
            Same("the wolf counts what is finished",State.TestHeavyHome-before,Rules.Worth(Tv,Rules.Pack(Rules.Whole,0,0))+Rules.Worth(Clockwork,Rules.Pack(Rules.Whole,0,0)));
            Inside();
            if(!watched)
            {
                int since=said.Count;
                Day.SetPaused(false);
                float t=0;
                while(!Day.IsNight && Day.PhaseTimeRemaining>86 && t<700) { t+=Time.deltaTime; yield return null; }
                yield return Frames(5);
                Same("one hint, 90 s before dusk",said.Skip(since).Count(s=>s.Contains("cart is outside")),1);
            }
            Day.ForceStartNight();
            yield return Frames(5);
            State.TestQuiet();
            if(watched) Warp(floor+Vector3.right*3);
            yield return Frames(3);
            Day.SkipToDawn();
            yield return Frames(8);
            Same(watched ? "nothing is gone" : "one is gone",State.CargoCount,watched ? 3 : 2);
            Check("what is still raw stays",State.TestCargo.Contains(Tv),string.Join(",",State.TestCargo));
            if(!watched)
            {
                string took=State.Word(CampaignState.Took);
                Check("the news say why",State.MorningText().Contains(State.Word(CampaignState.TookOut).TrimEnd('.')) && State.Word(CampaignState.TookOut).Length>0,State.Word(CampaignState.TookOut));
                Check("it is written down",took.Length>0,took);
                string prefab=CampaignState.Loaded(took.Split(';')[0],out int mended);
                Check("and lies beside the bed",State.TestItems.Values.Any(i=>i && i.Prefab==prefab && i.mended==mended && Flat(i.transform.position,Hunt.Lair)<6),took);
            }
        }

        // The best piece lies where no wolf gets to. The second best is not protected by it.
        IEnumerator OutOfReach()
        {
            if(Day.IsNight) { Day.SkipToDawn(); yield return Frames(8); }
            yield return ToNight(Day.CurrentDay);
            State.TestBench("");
            State.TestLoad();
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            var home=State.Home.transform.position;
            var free=new List<Vector3>();
            for(int i=0;i<24;i++)
                if(State.Ground(home+Quaternion.Euler(0,i*15,0)*Vector3.forward*(State.Scenery.Ring*.68f),out var p) && CampaignState.Clear(p,.6f) && !State.Indoors(p) &&
                    State.Scenery.Gates.All(g=>Flat(g.position,p)>7)) free.Add(p);
            Need("room in the yard",free.Count>1,free.Count);
            var far=free[0];
            var near=free.OrderByDescending(p=>Flat(p,far)).First();
            Need("two places",Flat(near,far)>9,Flat(near,far));
            var high=State.Put(Fixed_(Clockwork),far);
            var low=State.Put(Fixed_(Tv),near);
            var hole=new GameObject("no way").AddComponent<UnityEngine.AI.NavMeshObstacle>();
            hole.transform.position=far;
            hole.shape=UnityEngine.AI.NavMeshObstacleShape.Capsule;
            hole.radius=5;
            hole.height=8;
            hole.carving=true;
            State.Best(out var best,out _,out _);
            Same("the best one is where it cannot get",best,Fixed_(Clockwork));
            Inside();
            Day.ForceStartNight();
            yield return Frames(3);
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            yield return NextAct(-1);
            yield return Until("it takes the other one",150,()=>State.Word(CampaignState.Took).Contains(Tv) || !low,()=>State.TestRaid);
            Check("the best one is still there",high && Flat(high.transform.position,far)<1,high ? high.transform.position : Vector3.zero);
            UnityEngine.Object.Destroy(hole.gameObject);
            if(high) high.OnSold();
            Day.SetPaused(false);
        }

        IEnumerator OneWisp()
        {
            Day.ForceStartNight();
            yield return Frames(4);
            State.TestQuiet();
            guarded=true;
            yield return Clearing(12);
            int Relics() => State.TestItems.Values.Count(i=>Named(i,"Loot_SwampArtifact"));
            int had=Relics();
            yield return Until("a light in the forest",80,()=>State.WispAt!=Vector3.zero);
            Warp(State.Ground(State.WispAt,out var floor) ? floor : State.WispAt);
            yield return Frames(3);
            Same("a relic",Relics(),had+1);
            bool again=false;
            for(float t=0;t<115 && Day.IsNight;t+=Time.deltaTime) { again|=State.WispAt!=Vector3.zero; yield return null; }
            Check("no second one tonight",!again);
        }

        IEnumerator DoorFlicked()
        {
            if(Day.IsNight) { Day.SkipToDawn(); yield return Frames(8); }
            yield return ToNight(Day.CurrentDay);
            State.TestLoad();
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            Inside();
            State.TestBench(Fixed_(Tv));
            Day.ForceStartNight();
            yield return Frames(3);
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            yield return NextAct(-1);
            yield return Until("it is at the door",120,()=>State.DoorUnderAttack,()=>State.TestRaid);
            WerewolfAI At() => Hunt.Out.FirstOrDefault(w=>w.Breaks(State.HomeDoor));
            var wolf=At();
            Need("the wolf works on it",wolf);
            float left=(float)doorLeft.GetValue(wolf);
            string door=State.HomeDoor.id;
            Need("he gets to the door",Reach(State.HomeDoor,out var spot)>0);
            Warp(State.HomeDoor.ClosedAt+State.HomeDoor.Inward*1.1f);
            yield return Frames(2);
            Look(State.HomeDoor.ClosedAt+Vector3.up*1.2f);
            // Again and again: E only leans on it, nobody opens it and starts the claws anew.
            bool opened=false,grew=false;
            for(int i=0;i<60 && wolf.Breaks(State.HomeDoor);i++)
            {
                State.HomeDoor.Interact(Me.gameObject);
                yield return Frames(3);
                opened|=State.HomeDoor.opened;
                if(!wolf.Breaks(State.HomeDoor)) break;
                float now=(float)doorLeft.GetValue(wolf);
                grew|=now>left+.01f;
                left=now;
            }
            Check("it stays shut",!opened);
            Check("the claws never start anew",!grew,left);
            State.TestLevel(door+"/broken",0);
            Day.SetPaused(false);
        }

        // In the middle of an act, with something in his arms, the cart left on the way.
        IEnumerator LeftAt(string id)
        {
            Need("there is a "+id,Device(id));
            guarded=true;
            if(!Day.IsNight) Day.ForceStartNight();
            yield return Frames(3);
            Day.SetPaused(false);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            if(State.Level(CampaignState.Act)==0) yield return NextAct(-1);
            Need("open ground outside",PutOutside(out var cartAt));
            State.TestCartAt(cartAt,30);
            State.TestLoad(Tv,Fixed_(Clockwork));
            if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
            Need("he gets there",Reach(Device(id),out var spot)>0,Why(Device(id)));
            Warp(spot.foot);
            yield return Frames(4);
            Lift(Tv).mended=Rules.Pack(37,0,0);
            Warp(spot.foot);
            yield return Frames(4);
            var stood=Feet;
            float light=Day.PhaseProgress;
            int day=Day.CurrentDay,act=(int)State.Level(CampaignState.Act),gate=(int)State.Level(CampaignState.ActGate);
            yield return Leave();
            yield return Enter(report.seed,false);
            guarded=true;
            Check("he is where he was",Flat(Feet,stood)<6.5f && Standing(out _),$"{Flat(Feet,stood):0.0} m, {Feet.y-stood.y:0.0} m higher, {id}");
            Check("on the same level",Mathf.Abs(Feet.y-stood.y)<1.5f,$"{Feet.y-stood.y:0.0}");
            var held=State.TestItems.Values.FirstOrDefault(i=>i && i.Prefab==Tv && i.mended==Rules.Pack(37,0,0));
            Check("what he held is beside him",held && Vector3.Distance(held.transform.position,Feet)<7,held ? Vector3.Distance(held.transform.position,Feet) : -1);
            Check("the cart stands where it stood",Flat(State.Scenery.Cart.position,cartAt)<1 && State.CargoCount==2,Flat(State.Scenery.Cart.position,cartAt));
            Check("the same moment",Day.IsNight && Day.CurrentDay==day && Mathf.Abs(Day.PhaseProgress-light)<.03f,$"{light:0.00} became {Day.PhaseProgress:0.00}");
            yield return Wait(8);                                       // its howl is over by then
            Check("the act goes on",((int)State.Level(CampaignState.Act)==act || act>=3 && State.Level(CampaignState.Act)>=3) && (act==0 || (int)State.Level(CampaignState.ActGate)==gate),$"{act} at gate {gate} became {State.TestRaid}");
            if(held) held.OnSold();
            State.TestLoad();
        }

        IEnumerator SawAtDawn()
        {
            if(!Day.IsNight) Day.ForceStartNight();
            yield return Frames(3);
            State.TestQuiet();
            guarded=true;
            string saw=State.Key(Kind.Sawmill,"saw");
            Need("he gets to the saw",Reach(Device(saw),out var spot)>0);
            Warp(spot.foot);
            State.TestHand(Me,"Canister");
            State.TestLevel(State.Key(Kind.Sawmill,"done"),0);
            Hold("Canister");
            Use(saw);
            yield return Frames(3);
            Need("the saw runs",State.On(saw));
            int all=Bank.CurrentMoney+State.PaidIn;
            Day.SkipToDawn();
            yield return Frames(6);
            Check("it has stopped",!State.On(saw));
            Same("not paid for what is not sawn",Bank.CurrentMoney+State.PaidIn,all);
        }
    }
}
