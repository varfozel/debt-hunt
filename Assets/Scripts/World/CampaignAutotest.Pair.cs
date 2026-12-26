using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // What has to be right for the one who came in, not only for the one who opened the game: heavy things from hand to hand, the bench seen
    // from both sides, the night with the guest at the generator and at the door, death before a payment, a goal for each of them.
    internal sealed partial class CampaignAutotest
    {
        static string Lifted(PlayerHealth who) => who.GetComponent<PlayerInventory>().Carried is LootItem i && i ? i.Prefab+"|"+i.mended : "";
        PlayerInventory His => Friend.GetComponent<PlayerInventory>();
        // Heavy things that exist, wherever they are: in arms, on the ground, on the boards, on the bench. Nothing may double or get lost.
        int Heavies() => LootItem.All.Count(i=>i && CampaignRules.Heavy(i.Prefab))+State.Word("cart").Split(';').Count(w=>w.Length>0 && CampaignRules.Heavy(CampaignState.Loaded(w,out _)))+
            (State.Word(CampaignState.OnBench).Length>0 ? 1 : 0);
        LootItem Heavy(string prefab) => LootItem.All.Where(i=>i && !i.IsInInventory && i.Prefab==prefab).OrderBy(i=>Flat(i.transform.position,Feet)).FirstOrDefault();
        Vector3 Beside(float x) { var cart=State.Scenery.Cart; return State.Ground(cart.TransformPoint(x,0,.4f),out var floor) ? floor : cart.position; }

        // --- hand to hand ------------------------------------------------------------------------------------------

        IEnumerator HostArms()
        {
            friendGuarded=true;
            EmptyPockets();
            Strip(Friend);
            if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
            if(State.CartTaken) State.Use(Barrow.id,State.CartPuller.gameObject);
            Bare();
            yield return Rest(.5f);
            int all=Heavies();
            Yard(6);
            var tv=State.TestGive(Tv,Doorstep()-State.Home.transform.forward*3);
            tv.mended=CampaignRules.Pack(40,0,1);
            all++;
            yield return Rest(.5f);
            Flag("arms-tv");
            yield return Meet("arms-has",60);
            yield return Soon("the friend holds it, half mended and cracked",5,()=>Lifted(Friend)==Tv+"|"+CampaignRules.Pack(40,0,1),()=>Lifted(Friend));
            Check("and it is seen",Friend.GetComponent<PlayerController>().Carrying);
            Same("nothing doubled",Heavies(),all);

            // On the boards, one by the host, one by the guest, and the first one off again.
            Flag("arms-load");
            string his="";
            yield return Meet("arms-loaded",60,t=>his=t);
            Same("the same load",State.Word("cart"),his);
            InYard();
            Lift(Clockwork);
            all++;
            yield return Rest(.5f);
            State.Use(Barrow.id,Me.gameObject);
            yield return Soon("the host lays one on, too",5,()=>State.CargoCount==2 && !Bag.Carried);
            Flag("arms-two",State.Word("cart"));
            yield return Meet("arms-off",60,t=>his=t);
            Same("the first one is off, the second one stays",State.Word("cart"),Clockwork);
            Same("as the guest sees it",his,State.Word("cart"));
            Check("it is in his arms as it was",Lifted(Friend)==Tv+"|"+CampaignRules.Pack(40,0,1),Lifted(Friend));

            // Both at the shafts in the same moment: only one of them has them, and the other one can still lay something on.
            InYard();
            yield return Rest(.5f);
            State.Use(Barrow.id,Me.gameObject);
            yield return Soon("the host has the shafts",5,()=>InTheShafts);
            Flag("arms-shafts");
            yield return Meet("arms-onto",60);
            Check("the guest has loaded it while the host pulls",State.CargoCount==2 && InTheShafts && Lifted(Friend)=="",State.Word("cart"));
            Flag("arms-try");
            yield return Meet("arms-tried",60);
            Check("the guest does not take the shafts from him",InTheShafts);
            State.Use(Barrow.id,Me.gameObject);
            yield return Soon("let go",5,()=>!State.CartTaken);
            Flag("arms-free");
            yield return Meet("arms-pulls",60);
            Check("now the guest has them",State.CartTaken && State.CartPuller==Friend.transform);
            InYard();
            yield return Rest(.3f);
            State.Unload(Me.gameObject,1);
            yield return Soon("the host takes one off while the guest pulls",5,()=>Lifted(Body)==Tv+"|"+CampaignRules.Pack(40,0,1),()=>Lifted(Body));
            Check("the guest keeps the shafts",State.CartTaken && State.CartPuller==Friend.transform);
            Flag("arms-gift");

            // From the host to the guest: he lays it down, the guest lifts it. No key passes a thing from arm to arm.
            Yard(4);
            yield return Rest(.5f);
            Check("he lays it down",Bag.DropSelectedItem());
            yield return Rest(1);
            Flag("arms-down");
            yield return Meet("arms-took",60);
            Same("nothing doubled, nothing lost",Heavies(),all);

            // On the bench and into the arms of the other one.
            yield return Meet("arms-bench",60,t=>his=t);
            Same("the same piece on the bench",State.Word(CampaignState.OnBench),his);
            yield return AtAnvil();
            CampaignKeys.On=false;
            State.TakeOff();
            yield return Soon("the host takes it off the bench",5,()=>Lifted(Body)==Tv+"|"+CampaignRules.Pack(40,0,1) && State.Word(CampaignState.OnBench)=="",()=>Lifted(Body)+" / "+State.Word(CampaignState.OnBench));

            // Two hands, one thing, the same moment.
            Yard(4);
            yield return Rest(.3f);
            Bag.DropSelectedItem();
            yield return Rest(1);
            var one=Heavy(Tv);
            Need("it lies there",one);
            Flag("arms-both");
            yield return Meet("arms-ready",60);
            Flag("arms-now");
            one.Interact(Me.gameObject);
            yield return Rest(1.5f);
            Flag("arms-who",(Lifted(Body)!="" ? "host" : "")+(Lifted(Friend)!="" ? "guest" : ""));
            Check("one of the two has it, not both",Lifted(Body)!="" != (Lifted(Friend)!=""),$"host '{Lifted(Body)}' guest '{Lifted(Friend)}'");
            Same("and there is still one",Heavies(),all);
            yield return Meet("arms-agreed",30);
            if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
            if(His.Carried) His.ServerConsume(PlayerInventory.Arms);
            State.TestLoad();

            // A bite knocks it out of his arms, whole, and leaves him his pockets.
            Need("a generator for the friend",State.TestHand(Friend.GetComponent<PlayerController>(),"Loot_Generator"));
            Need("and something for his pocket",State.TestHand(Friend.GetComponent<PlayerController>(),"Loot_ScrapMetal"));
            yield return Rest(1);
            friendGuarded=false;
            Friend.Heal(2);
            Friend.TakeDamage(1);
            yield return Rest(1);
            var down=Heavy("Loot_Generator");
            Check("the bite has knocked it down beside him",down && Lifted(Friend)=="" && Flat(down.transform.position,Friend.transform.position)<3,Lifted(Friend));
            Same("without a crack",down ? down.mended : -1,0);
            Same("his pocket is as it was",Friend.GetComponent<PlayerInventory>().CountUnits(State.TestItems.Values.First(i=>i && i.Prefab=="Loot_ScrapMetal").ItemTypeId)>0,true);
            Flag("arms-bitten",(down ? Put(down.transform.position) : "0 0 0"));
            yield return Meet("arms-hurt",60);
            Same("he can lift it again",Lifted(Friend),"Loot_Generator|0");
            yield return Rest(3.3f);
            int tier=State.TestData.tier;
            State.TestTier(2);
            Friend.TakeDamage(1);
            yield return Rest(1);
            State.TestTier(tier);
            Need("he is dead",Friend.IsDead);
            var fell=Heavy("Loot_Generator");
            Check("the heavy thing lies beside him",fell && Flat(fell.transform.position,Friend.transform.position)<3,fell ? Flat(fell.transform.position,Friend.transform.position) : -1);
            var bag=Friend.LastDeathBackpack;
            Need("his bag lies there",bag);
            Same("with the small thing",bag.StoredItemCount,1);
            Flag("arms-dead",fell ? Put(fell.transform.position) : "0 0 0");
            yield return Meet("arms-saw",60);
            // The host fetches the bag and keeps it for him.
            bag.TransferItemsTo(Bag);
            yield return Rest(.5f);
            Same("the bag is fetched",Count("Loot_ScrapMetal"),1);
            EmptyPockets();
            Need("something to wake him",Hold("Defibrillator"));
            var b=FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None).FirstOrDefault(x=>x.CanFieldRevive && x.OwnerHealth==Friend);
            Check("he can still be raised where he fell, although his bag is empty",b);
            if(b)
            {
                Warp(b.transform.position+Vector3.right);
                yield return Rest(.5f);
                State.UseHeld(Bag);
                yield return Soon("he gets up",5,()=>!Friend.IsDead);
            }
            else Friend.RestoreHearts(1);
            if(Friend.IsDead) Friend.RestoreHearts(1);
            Friend.Heal(1);
            if(fell) fell.OnSold();
            EmptyPockets();
            Strip(Friend);
            Flag("arms-end");
        }

        IEnumerator GuestArms()
        {
            yield return Meet("arms-tv",60);
            yield return Soon("it lies before the door",10,()=>Heavy(Tv));
            yield return Approach(Heavy(Tv));
            yield return Soon("in his arms",10,()=>Lifted(Body)==Tv+"|"+CampaignRules.Pack(40,0,1),()=>Lifted(Body));
            Flag("arms-has");
            yield return Meet("arms-load",60);
            yield return Approach(Barrow);
            yield return Soon("on the boards",10,()=>State.CargoCount==1 && !Bag.Carried && !Me.Carrying,()=>$"{State.Word("cart")}, in the arms {Lifted(Body)}, carrying {Me.Carrying}");
            Flag("arms-loaded",State.Word("cart"));
            string his="";
            yield return Meet("arms-two",60,t=>his=t);
            yield return Soon("the same order on the boards",5,()=>State.Word("cart")==his,()=>State.Word("cart"));
            InYard();
            yield return Rest(1);
            State.Unload(Me.gameObject,0);
            yield return Soon("the first one comes off",10,()=>Lifted(Body)==Tv+"|"+CampaignRules.Pack(40,0,1),()=>Lifted(Body));
            Flag("arms-off",State.Word("cart"));
            yield return Meet("arms-shafts",60);
            Warp(Beside(-1.9f));
            yield return Rest(1);
            State.Use(Barrow.id,Me.gameObject);
            yield return Soon("he loads while the friend pulls",10,()=>State.CargoCount==2 && !Bag.Carried);
            Flag("arms-onto");
            yield return Meet("arms-try",60);
            State.Use(Barrow.id,Me.gameObject);
            yield return Rest(1);
            Check("the shafts stay with the one who has them",State.CartTaken && State.CartPuller==Friend.transform);
            Flag("arms-tried");
            yield return Meet("arms-free",60);
            yield return Rest(.5f);
            State.Use(Barrow.id,Me.gameObject);
            yield return Soon("now they are his",10,()=>State.CartTaken && State.CartPuller==Me.transform);
            Flag("arms-pulls");
            yield return Meet("arms-gift",60);
            Same("one is left on the boards",State.CargoCount,1);
            State.Use(Barrow.id,Me.gameObject);
            yield return Soon("let go",10,()=>!State.CartTaken);
            yield return Meet("arms-down",60);
            yield return Approach(Heavy(Tv));
            yield return Soon("what the friend has laid down is in his arms",10,()=>Lifted(Body)==Tv+"|"+CampaignRules.Pack(40,0,1),()=>Lifted(Body));
            Flag("arms-took");
            yield return Rest(.5f);
            yield return Approach(Device(State.Home.Socket("sale")));
            yield return Soon("on the bench",10,()=>State.Word(CampaignState.OnBench).StartsWith(Tv) && !Bag.Carried,()=>State.Word(CampaignState.OnBench));
            Flag("arms-bench",State.Word(CampaignState.OnBench));
            yield return Meet("arms-both",60);
            var one=Heavy(Tv);
            Need("it lies there",one);
            Warp(Feet.x==0 ? Feet : one.transform.position+(Doorstep()-one.transform.position).normalized*-1.6f);
            yield return Rest(1);
            Flag("arms-ready");
            yield return Meet("arms-now",60);
            one.Interact(Me.gameObject);
            string who="";
            yield return Meet("arms-who",60,t=>who=t);
            yield return Rest(1);
            Same("both know who has it",(Friend.GetComponent<PlayerController>().Carrying ? "host" : "")+(Lifted(Body)!="" ? "guest" : ""),who);
            Flag("arms-agreed");
            Yard(8);
            Vector3 at=default;
            yield return Meet("arms-bitten",60,t=>at=Point(t));
            yield return Soon("a bite empties his arms here, too",3,()=>!Bag.Carried && !Me.Carrying && Count("Loot_ScrapMetal")==1,()=>Lifted(Body));
            yield return Rest(1);
            var low=Heavy("Loot_Generator");
            Check("it lies where the host sees it",low && Vector3.Distance(low.transform.position,at)<.5f,low ? Vector3.Distance(low.transform.position,at) : -1);
            yield return Approach(low);
            yield return Soon("he lifts it again",10,()=>Lifted(Body)=="Loot_Generator|0",()=>Lifted(Body));
            Same("one heart left",Body.CurrentHearts,1);
            Flag("arms-hurt");
            Vector3 there=default;
            yield return Meet("arms-dead",60,t=>there=Point(t));
            yield return Soon("dead, with empty arms",10,()=>Body.IsDead && !Bag.Carried && !Me.Carrying);
            yield return Rest(1);
            var fell=Heavy("Loot_Generator");
            Check("he sees it lie where the host has it",fell && Vector3.Distance(fell.transform.position,there)<.5f,fell ? Vector3.Distance(fell.transform.position,there) : -1);
            Flag("arms-saw");
            yield return Meet("arms-end",60);
            yield return Soon("alive",10,()=>!Body.IsDead);
        }

        // --- one bench, four hands ---------------------------------------------------------------------------------------

        IEnumerator HostAnvil()
        {
            friendGuarded=guarded=true;
            Bare();
            Outfit();
            Money(0);
            Strip(Friend);
            EmptyPockets();
            State.TestLevel(CampaignState.MachineId(CampaignRules.Craft.Fine),0);
            Need("a machine for the friend",State.TestHand(Friend.GetComponent<PlayerController>(),"Loot_JewelCase"));
            Flag("anvil-case");
            string his="";
            yield return Meet("anvil-bolted",90,t=>his=t);
            Check("the machine of the guest is on the bench",State.Machine(CampaignRules.Craft.Fine));
            Same("the same number of parts",State.Parts.ToString(),his);

            // The guest cracks it. Both hear it, both read it.
            State.TestLay(Tv);
            int heard=Rung("bench_crack","bench_miss");
            Yard(5);
            Flag("anvil-crack");
            float most=0;
            var cracked=Meet("anvil-cracked",90,t=>his=t);
            while(cracked.MoveNext()) { most=Mathf.Max(most,State.Level(CampaignState.Heat)); yield return cracked.Current; }
            Check("the host has seen the tension rise",most>=60,most);
            Check("the host has heard the crack",Rung("bench_crack","bench_miss")>heard);
            yield return Rest(.5f);
            Same("the same piece on both sides",State.Word(CampaignState.OnBench),his);
            Check("it is cracked once",Lies(out _,out _,out int cracks) && cracks==1,cracks);

            // The host works, the guest looks on, then holds it, then lets go, then works himself.
            yield return AtAnvil();
            Flag("anvil-host");
            yield return Meet("anvil-steady",60);
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Soon("the host works",5,()=>State.Worker==Me.netId);
            Flag("anvil-works");
            int from=Lies(out int done,out _,out _) ? done : 0;
            double begun=Real;
            float low=-1;
            for(int turns=0;Real<begun+10;)
            {
                float t=CampaignToil.Tension;
                if(t>=65 && turns%2==0) { CampaignKeys.Hold(KeyCode.E,false); turns++; low=t; }
                else if(t<=25 && turns%2==1) { CampaignKeys.Strike(KeyCode.E); CampaignKeys.Hold(KeyCode.E); turns++; }
                yield return null;
            }
            Check("somebody helped him",State.Helper==Friend.netId,State.Helper);
            Flag("anvil-go");
            yield return Meet("anvil-gone",60);
            yield return Soon("the helper has let go, the host works on",3,()=>State.Helper==0);
            Check("the work is still his",State.Worker==Me.netId || CampaignToil.On,State.Worker);
            CampaignKeys.Rest();
            yield return LetGo();
            yield return Rest(1.7f);
            CampaignKeys.On=false;
            Same("nobody works there now",State.Worker,0u);
            Lies(out done,out _,out _);
            Check("something was done",done>from,$"{from} to {done}");
            Flag("anvil-left",State.Word(CampaignState.OnBench)+"#"+State.Level(CampaignState.Heat));
            yield return Meet("anvil-alone",60,t=>his=t);
            Check("the guest goes on where the host left off",Lies(out int later,out _,out _) && later>done,$"{done} to {later}");

            // The van, the box and the tin after the guest has sold.
            State.TestLay(Tv+"|"+CampaignRules.Pack(100,0,0));
            int room=State.VanRoom,worth=State.Price(Tv,CampaignRules.Pack(100,0,0));
            Need("the van has room",room>0,room);
            Flag("anvil-sell",$"{room} {worth}");
            yield return Meet("anvil-sold",60,t=>his=t);
            Same("the same box, van and tin",$"{Bank.CurrentMoney} {State.VanRoom} {State.Parts}",his);
            Same("he got the price of a mended one",Bank.CurrentMoney,worth);
            Same("one less for the van",State.VanRoom,room-1);
            Strip(Friend);
            Need("scrap for the friend",State.TestHand(Friend.GetComponent<PlayerController>(),"Loot_ScrapMetal"));
            int tin=State.Parts;
            Flag("anvil-apart");
            yield return Meet("anvil-aparted",60);
            Same("the parts are in the tin",State.Parts,tin+CampaignRules.PartsIn("Loot_ScrapMetal"));
            friendGuarded=guarded=false;
        }

        IEnumerator GuestAnvil()
        {
            yield return Meet("anvil-case",60);
            yield return Gets("Loot_JewelCase");
            yield return Press(Device(State.Home.Socket("sale")),CampaignRules.WorkFor("Loot_JewelCase")+2);
            yield return Soon("the guest has bolted it on",10,()=>State.Machine(CampaignRules.Craft.Fine) && Count("Loot_JewelCase")==0);
            Flag("anvil-bolted",State.Parts.ToString());
            yield return Meet("anvil-crack",60);
            yield return AtAnvil();
            int heard=Rung("bench_crack","bench_miss");
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Soon("too long, and it cracks",20,()=>CampaignToil.Cracks>0,()=>CampaignToil.Tension);
            CampaignKeys.Rest();
            yield return LetGo();
            CampaignKeys.On=false;
            yield return Rest(2);
            Check("he has heard it himself",Rung("bench_crack","bench_miss")>heard);
            Flag("anvil-cracked",State.Word(CampaignState.OnBench));

            yield return Meet("anvil-host",60);
            yield return AtAnvil();
            Flag("anvil-steady");
            yield return Meet("anvil-works",60);
            float most=0,least=100;
            for(double end=Real+4;Real<end;) { float t=State.Level(CampaignState.Heat); most=Mathf.Max(most,t); if(most>30) least=Mathf.Min(least,t); yield return null; }
            Check("the guest sees the tension of the host rise and fall",most>=45 && least<=most-15,$"{least} to {most}");
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Soon("he holds it for him",5,()=>State.Helper==Me.netId && CampaignToil.Steadies);
            yield return Meet("anvil-go",60);
            CampaignKeys.Rest();
            yield return LetGo();
            Flag("anvil-gone");
            string his="";
            yield return Meet("anvil-left",60,t=>his=t);
            yield return Rest(.5f);
            Same("the same piece and the same tension",State.Word(CampaignState.OnBench)+"#"+State.Level(CampaignState.Heat),his);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Push(3,60);
            yield return LetGo();
            CampaignKeys.On=false;
            yield return Rest(1);
            Flag("anvil-alone",State.Word(CampaignState.OnBench));
            yield return Meet("anvil-sell",60,t=>his=t);
            yield return Soon("the same room in the van",5,()=>State.VanRoom==int.Parse(his.Split(' ')[0]),()=>State.VanRoom);
            FreeHand();
            yield return AtAnvil();
            yield return PressR();
            yield return Soon("sold",10,()=>State.Word(CampaignState.OnBench)=="");
            CampaignKeys.On=false;
            yield return Rest(1);
            Flag("anvil-sold",$"{Bank.CurrentMoney} {State.VanRoom} {State.Parts}");
            yield return Meet("anvil-apart",60);
            yield return Gets("Loot_ScrapMetal");
            yield return AtAnvil();
            yield return PressR();
            yield return Soon("taken apart",10,()=>Count("Loot_ScrapMetal")==0);
            CampaignKeys.On=false;
            yield return Rest(.5f);
            Flag("anvil-aparted");
            Yard();
        }

        // --- the night with the guest at work --------------------------------------------------------------------------------

        IEnumerator HostStands()
        {
            friendGuarded=guarded=true;
            if(!Day.IsNight) { Day.SetPaused(false); Day.ForceStartNight(); yield return Rest(1); }
            Day.SetPaused(true);
            Bare();
            Roused();
            State.TestLevel(CampaignState.PartsTin,9);
            State.TestTank(100);
            State.TestLevel(CampaignState.Wrecked,0);
            for(int i=0;i<State.Scenery.Gates.Count;i++) State.TestLevel(CampaignState.GateId(i),0);
            Hunt.Fence();
            HaveCurrent();
            State.TestLevel(CampaignState.Surged,0);
            State.TestQuiet();
            State.TestLoad(Tv);
            Inside();
            yield return NextAct(-1);
            yield return Soon("it is at the wire",90,()=>State.Level(CampaignState.Act)>=2,()=>State.TestRaid);
            float tank=State.TestFuel;
            Flag("surge-now",$"{State.Level(CampaignState.Act)} {ActAt}");
            yield return Meet("surge-done",60);
            Check("the surge of the guest has thrown it off",State.On(CampaignState.Surged) && State.Level(CampaignState.Act)==0,State.TestRaid);
            Check("it has cost what it costs",tank-State.TestFuel>=CampaignRules.SurgeFuel && tank-State.TestFuel<CampaignRules.SurgeFuel+12,$"{tank-State.TestFuel:0.0}");
            Flag("surge-tank",State.Level(CampaignState.Fuel).ToString());

            // The guest leans against the door while the host does nothing.
            State.TestQuiet();
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            State.TestLoad();
            State.TestBench("Loot_Register");
            Flag("lean-in");
            yield return Meet("lean-ready",60);
            Inside();
            yield return NextAct(-1);
            yield return Soon("it is at the door",120,()=>State.DoorUnderAttack,()=>State.TestRaid);
            Flag("lean-now");
            var leans=Meet("lean-told",60);
            bool held=false;
            while(leans.MoveNext()) { held|=State.Wear(State.HomeDoor)<1; yield return leans.Current; }
            Check("the door holds longer because the guest leans on it",held);
            State.TestQuiet();
            State.TestBench("");
            HaveCurrent();
            Hunt.Fence();

            // A real bite, out in the yard of the forest.
            Hunt.Calm();
            Flag("bite-out");
            yield return Meet("bite-there",60);
            Roused();
            yield return Soon("the howl is over",20,()=>Wolf && Wolf.CurrentState!=WerewolfState.Howling);
            Friend.Heal(2);
            State.TestLevel(CampaignState.BiteId(Friend),0);
            Need("a heavy thing in his arms",State.TestHand(Friend.GetComponent<PlayerController>(),Clockwork));
            friendGuarded=false;
            int hearts=Friend.CurrentHearts;
            var wolf=Wolf;
            bool set=false;
            for(int a=0;a<24 && !set;a++) set=Bring(wolf,Friend.transform.position+Quaternion.Euler(0,a*15,0)*Vector3.forward*22) && Flat(wolf.transform.position,Friend.transform.position) is >10 and <40;
            Need("the wolf stands near him",set,How(wolf));
            Hunt.Tell(wolf,Friend.transform.position,0);
            yield return Soon("it bites the guest",45,()=>Friend.CurrentHearts<hearts,()=>How(wolf));
            friendGuarded=true;
            Hunt.Calm();
            yield return Rest(1);
            Flag("bite-had",$"{Friend.CurrentHearts} {State.Level(CampaignState.BiteId(Friend))} {Lifted(Friend)}");
            yield return Meet("bite-same",60);
            if(His.Carried) His.ServerConsume(PlayerInventory.Arms);
            State.TestLevel(CampaignState.BiteId(Friend),0);
            Friend.Heal(2);
            Unbitten();
            friendGuarded=guarded=false;
        }

        IEnumerator GuestStands()
        {
            string his="";
            if(Reach(Device(State.Home.Socket("generator")),out var spot)>0) Warp(spot.foot);
            yield return Meet("surge-now",200,t=>his=t);
            yield return Rest(.3f);
            Check("he knows of the act and of the gate",State.Level(CampaignState.Act)>=2 && ActAt==int.Parse(his.Split(' ')[1]),$"{State.Level(CampaignState.Act)} {ActAt}, host {his}");
            yield return Press(Device(State.Home.Socket("generator")),3.4f);
            yield return Soon("the surge is spent",5,()=>State.On(CampaignState.Surged));
            Check("and the act is over here, too",State.Level(CampaignState.Act)==0,State.Level(CampaignState.Act));
            Flag("surge-done");
            yield return Meet("surge-tank",30,t=>his=t);
            Around("the same tank",State.Level(CampaignState.Fuel),float.Parse(his),1.1);

            yield return Meet("lean-in",60);
            Warp(State.Home.transform.TransformPoint(.7f,.12f,-.6f));
            yield return Rest(1);
            Flag("lean-ready");
            yield return Meet("lean-now",220);
            Need("he sees that it is at the door",State.DoorUnderAttack);
            Warp(State.HomeDoor.ClosedAt+State.HomeDoor.Inward*1.1f);
            yield return Rest(.4f);
            Look(State.HomeDoor.ClosedAt+Vector3.up*1.2f);
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            bool leaned=false;
            float breath=Me.StaminaNormalized;
            for(double end=Real+4;Real<end;) { leaned|=State.Leaning; Look(State.HomeDoor.ClosedAt+Vector3.up*1.2f); yield return null; }
            Check("the guest leans on the door",leaned);
            Check("it costs his breath",Me.StaminaNormalized<breath-.05f,$"{breath:0.00} to {Me.StaminaNormalized:0.00}");
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Flag("lean-told");

            yield return Meet("bite-out",60);
            Yard(State.Scenery.Ring+26);
            Lamp(true);
            yield return Rest(1);
            Flag("bite-there");
            yield return Meet("bite-had",120,t=>his=t);
            yield return Rest(.5f);
            Lamp(false);
            Same("the same hearts, the same wound, the same thing in his arms",$"{Body.CurrentHearts} {State.Level(CampaignState.BiteId(Body))} {Lifted(Body)}",his);
            Yard();
            Flag("bite-same");
        }

        // --- everybody dead in the night before he comes -------------------------------------------------------------------------

        IEnumerator HostEve()
        {
            Need("a day before the visit",Day.CurrentDay<=2 && State.DueNow>0,Day.CurrentDay);
            EmptyPockets();
            Strip(Friend);
            State.TestLevel(CampaignState.RescuesUsed,0);
            Day.SetPaused(false);
            while(Day.CurrentDay<2) { Day.ForceStartNextDay(); yield return Rest(.5f); }
            if(!Day.IsNight) Day.ForceStartNight();
            yield return Rest(3.4f);
            Money(State.DueNow+2*CampaignRules.ReviveCost+60);
            int strikes=State.Strikes,paid=State.PaidIn,due=State.DueNow;
            guarded=friendGuarded=false;
            Friend.Die();
            Body.Die();
            Need("both are dead",Body.IsDead && Friend.IsDead);
            yield return Soon("the third morning",20,()=>Day.CurrentDay==3 && !Day.IsNight,()=>$"day {Day.CurrentDay}");
            yield return Rest(2);
            Check("both are up again",!Body.IsDead && !Friend.IsDead);
            // Either he has been paid out of the box while they lay there, or he stands at the gate now and waits for all of it, the rangers included.
            Check("nobody has got a strike for being dead",State.Strikes==strikes,State.Strikes);
            Note($"due {due} before, paid in {paid} to {State.PaidIn}, still due {State.DueNow}, box {Bank.CurrentMoney}, collector {State.Collector}");
            Check("nothing is lost on the way",State.PaidIn-paid+Bank.CurrentMoney==due+2*CampaignRules.ReviveCost+60,$"{State.PaidIn-paid} + {Bank.CurrentMoney}");
            Flag("eve",$"{Day.CurrentDay} {Bank.CurrentMoney} {State.DueNow} {State.PaidIn} {State.Strikes} {State.Rescues} {State.Collector}");
            yield return Meet("eve-same",60);
        }

        IEnumerator GuestEve()
        {
            string his="";
            Yard(3);
            yield return Meet("eve",90,t=>his=t);
            yield return Rest(1);
            Same("the same morning for the guest",$"{Day.CurrentDay} {Bank.CurrentMoney} {State.DueNow} {State.PaidIn} {State.Strikes} {State.Rescues} {State.Collector}",his);
            Check("alive with one heart",!Body.IsDead && Body.CurrentHearts==1,Body.CurrentHearts);
            Flag("eve-same");
        }

        // The quiet that is left means something, and it means it for both.
        IEnumerator GoneBoth(bool host)
        {
            if(host)
            {
                friendGuarded=guarded=true;
                Day.SetPaused(true);
                State.TestQuiet();
                Bare();
                HaveCurrent();
                State.TestLevel(CampaignState.GoneTonight,0);
            }
            Inside();
            yield return Rest(1);
            int before=said.Count;
            Flag("gone-listens");
            yield return Meet("gone-listens",60);
            if(host) State.TestGone();
            yield return Soon("both know that it is gone for tonight",10,()=>State.On(CampaignState.GoneTonight) && said.Skip(before).Any(t=>t.Contains("It is gone for tonight")));
            Flag("gone-known");
            yield return Meet("gone-known",60);
            if(host) { State.TestLevel(CampaignState.GoneTonight,0); friendGuarded=guarded=false; }
        }

        // --- the clock, as each of them reads it -------------------------------------------------------------------------

        // Does the line under the number say that the first morning waits? And what does the page say.
        static bool Waits_() => FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Any(t=>t.enabled && t.text.Contains("It waits while you are home"));
        string dial_="";
        IEnumerator Dial_()
        {
            bool waits=Waits_(),stands=Day.IsPaused;
            CampaignMenu.Show(CampaignMenu.Page.Board);
            yield return Rest(.6f);
            bool dark=FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Any(t=>t.enabled && t.text.Contains("dark in "));
            CampaignMenu.Close();
            yield return Rest(.4f);
            dial_=$"stands {stands}, waits {waits}, the page counts {dark}";
        }
        IEnumerator BothClocks(bool host)
        {
            if(host) { friendGuarded=guarded=true; State.TestStill=true; }
            Yard(host ? 4 : 6);
            foreach(bool stands in new[]{true,false})
            {
                string at="clock-"+(stands ? "stands" : "goes"),his="";
                if(host) { Day.SetPaused(stands); yield return Rest(3); yield return Dial_(); Flag(at,dial_); }
                else yield return Meet(at,60,t=>his=t);
                float left=Day.PhaseTimeRemaining;
                if(!host)
                {
                    yield return Dial_();
                    Same("the clock reads the same for the guest",dial_,his);
                    left=Day.PhaseTimeRemaining;
                    yield return Rest(2);
                    Check(stands ? "and it does not move" : "and it moves",Mathf.Abs(Day.PhaseTimeRemaining-left)<.05f==stands,$"{left:0.0} -> {Day.PhaseTimeRemaining:0.0}");
                    Flag(at+"-read");
                }
                else
                {
                    Same("the host sees what he should",dial_,$"stands {stands}, waits {stands}, the page counts {!stands}");
                    // With a friend in the forest the menu of the host stops nobody.
                    if(!stands) CampaignMenu.Show(CampaignMenu.Page.Board);
                    yield return Meet(at+"-read",60);
                    if(!stands) { Check("the menu of the host stops nothing",Day.PhaseTimeRemaining<left-1,$"{left:0.0} -> {Day.PhaseTimeRemaining:0.0}"); CampaignMenu.Close(); }
                }
            }
            if(host) { Day.SetPaused(true); friendGuarded=guarded=false; }
        }

        // --- something to do for each of them ---------------------------------------------------------------------------------------

        IEnumerator HostTwoGoals() => TwoGoals(true);
        IEnumerator GuestTwoGoals() => TwoGoals(false);
        // By day, at home: two broken things in the yard and one on the bench, both with empty hands beside each other.
        IEnumerator TwoGoals(bool host)
        {
            if(host)
            {
                friendGuarded=guarded=true;
                Bare();
                Outfit();
                EmptyPockets();
                Strip(Friend);
                Money(0);
                State.TestLay(Tv);
                State.TestGive(Clockwork,Doorstep()-State.Home.transform.forward*4+State.Home.transform.right*2);
                State.TestGive("Loot_Pump",Doorstep()-State.Home.transform.forward*4-State.Home.transform.right*2);
                Flag("goals-laid");
            }
            else yield return Meet("goals-laid",60);
            Yard(host ? 3 : 4.5f);
            string Told() => $"{State.Aim.id}: {State.Aim.text}{(State.Aim.at is Vector3 p ? FormattableString.Invariant($" at {p.x:0} {p.z:0}") : "")}";
            void Pairwise(string what,string mine,string his) => Check($"{what}: two people, two things to do",mine!=his,$"{mine}  /  {his}");
            foreach(string part in new[]{"home","works","carries"})
            {
                if(part=="works" && host) { yield return AtAnvil(); CampaignKeys.Strike(KeyCode.E); CampaignKeys.Hold(KeyCode.E); yield return Rest(1.4f); }
                if(part=="carries")
                {
                    if(host) { yield return LetGo(); CampaignKeys.On=false; yield return Rest(2); Need("the host lifts one",State.TestHand(Me,"Loot_Stove")); }
                }
                Flag("goals-at-"+part);
                yield return Meet("goals-at-"+part,60);
                // A goal stands for two seconds and a half before it goes. The worker keeps clear of the crack.
                for(double end=Real+3.5;Real<end;)
                {
                    if(host && part=="works") { if(CampaignToil.Tension>60) CampaignKeys.Hold(KeyCode.E,false); else if(CampaignToil.Tension<25 && !Input.GetKey(KeyCode.E)) { CampaignKeys.Strike(KeyCode.E); CampaignKeys.Hold(KeyCode.E); } }
                    yield return null;
                }
                Note($"{part}: {Told()}");
                Flag("goals-"+part,Told());
                string his="";
                var read=Meet("goals-"+part,30,t=>his=t);
                while(read.MoveNext())
                {
                    if(host && part=="works") CampaignKeys.Hold(KeyCode.E,CampaignToil.Tension<40);
                    yield return read.Current;
                }
                if(host) Pairwise(part,Told(),his);
            }
            if(host) { EmptyPockets(); Bare(); friendGuarded=guarded=false; }
            Flag("goals-end");
            yield return Meet("goals-end",60);
        }
    }
}
