using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using UnityEngine.AI;
using End=GameManager.RunState;

namespace DebtHunt.World
{
    // Scenario "life": what a bite and a death cost, alone and with a friend, and that quitting is no way out of it.
    // The friend is a second body without a person behind it, so his own machine is the business of `net`.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Wounds()
        {
            Quick();
            yield return Chapter("alone");
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the first night spares the last heart",60,FirstNightSpares());
            yield return Do("a bite bleeds until it is treated",120,Bleeds());
            yield return Do("the scent of it",120,Scented());
            yield return Do("he is where he was, and as he was",400,StandsWhereHeStood());
            yield return Do("dead at night, alone",200,DeadAtNight());
            yield return Do("dead by day, alone",200,DeadByDay());
            yield return Do("dead in the last second of the night before a payment",200,DeadBeforePayday());
            yield return Do("quitting does not raise the dead",600,QuitsDying());
            yield return Do("dead with the cart in his hands",200,DeadAtTheCart());
            yield return Do("nobody comes any more",200,NobodyComes());
            yield return Chapter("the last hunt");
            yield return Must("start again",900,Enter(report.seed));
            yield return Do("dead in the last hunt",200,DeadInTheHunt());
            yield return Chapter("with a friend");
            yield return Must("start with a friend",900,Enter(report.seed,mode:"host"));
            yield return Do("the friend dies by day",300,FriendFalls());
            yield return Do("he leaves dead and comes back",300,FriendLeavesDead());
            yield return Do("nobody comes, but a friend has a defibrillator",200,FriendIsShocked());
            yield return Do("both die, and there is one rescue",200,BothDie());
            yield return Do("out",120,Leave());
        }

        int Used { get => (int)State.Level(CampaignState.RescuesUsed); set => State.TestLevel(CampaignState.RescuesUsed,value); }
        WorldCampaign.Survivor Filed(string key) => Snapshot().survivors.Find(s=>s.key==key);

        // The black card is over and he can move.
        IEnumerator Wakes(string what)
        {
            yield return Until(what+": he wakes",12,()=>!Body.IsDead || State.Game.CurrentRunState!=End.Playing);
            Need(what+": he lives",!Body.IsDead,State.Game.CurrentRunState);
            Check(what+": a card tells what happened",CampaignDark.On);
            Same(what+": one heart",Body.CurrentHearts,1);
            Check(what+": he does not bleed",!State.Bleeding(Body));
            yield return Frames(2);
            Check(what+": it holds his feet",!Me.IsMovementEnabled);
            CampaignDark.Close();
            yield return Frames(3);
            Check(what+": he stands in the cabin",State.Indoors(Feet+Vector3.up*.2f) && Standing(out _),$"{State.Home.transform.InverseTransformPoint(Feet)}");
            Check(what+": his hands and feet are free",Me.IsMovementEnabled && Hull.enabled);
        }

        IEnumerator FirstNightSpares()
        {
            Winner(0);
            guarded=false;
            Same("three rescues in a first campaign, alone",State.Rescues,3);
            Day.SetPaused(false);
            Day.ForceStartNight();
            yield return Frames(3);
            Body.TakeDamage(1);
            yield return Soon("one heart",1,()=>Body.CurrentHearts==1,()=>Body.CurrentHearts);
            yield return Wait(3.3f);
            Body.TakeDamage(1);
            Check("the last heart is left to him in the first night",!Body.IsDead && Body.CurrentHearts==1,Body.CurrentHearts);
            yield return Wait(3.3f);
        }

        IEnumerator Bleeds()
        {
            int cured=State.TestData.cured;
            State.Bitten(Body);
            Check("he bleeds",State.Bleeding(Body));
            Around("a bite makes nobody fast",Me.SpeedMultiplier,1,.26);
            Hold("Medkit");
            Check("the medkit is used",Click());
            yield return Frames(2);
            Check("the medkit stops it",!State.Bleeding(Body) && Body.CurrentHearts==2,Body.CurrentHearts);
            yield return Wait(3.3f);
            Body.TakeDamage(1);
            State.Bitten(Body);
            EmptyPockets();
            Hold("ForestMushroom",CampaignRules.MushroomsPerBrew);
            Use(State.Home.Socket("stove"));
            yield return Frames(2);
            Check("the brew stops it",!State.Bleeding(Body) && Body.CurrentHearts==2,Body.CurrentHearts);
            Same("both were counted",State.TestData.cured,cured+2);
        }

        static readonly System.Reflection.FieldInfo trailOf=typeof(WerewolfAI).GetField("scent",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        IEnumerator Scented()
        {
            Need("the wolf has a nose",trailOf!=null);
            yield return Clearing(24);
            var spot=Feet;
            // He looks for the smell alone: every time from the same place, and only until the first breath of it.
            foreach(var (what,bleeds,low,far,wanted) in new[]
                {("bleeding",true,false,45f,true),("not hurt",false,false,45f,false),("bleeding far away",true,false,130f,false),("bleeding, ducked in the dark",true,true,45f,false)})
            {
                if(low && !CampaignKeys.Listened) { Note("ducking not tried without DHTEST"); continue; }
                State.TestLevel(CampaignState.BiteId(Me),bleeds ? 1 : 0);
                Warp(spot);
                Lamp(false);
                if(low) { CampaignKeys.On=true; CampaignKeys.Hold(KeyCode.LeftControl); }
                yield return Wait(.6f);
                var wolf=Wolf;
                Need("a wolf is out",wolf);
                bool caught=false;
                for(int round=0;round<14 && !caught;round++)
                {
                    bool there=false;
                    for(int a=0;a<12 && !there;a++) there=Bring(wolf,spot+Quaternion.Euler(0,a*30+15,0)*Vector3.forward*far);
                    typeof(WerewolfAI).GetMethod("EnterPatrol",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.Invoke(wolf,null);
                    trailOf.SetValue(wolf,0f);
                    for(float t=0;t<.5f && !caught;t+=Time.deltaTime) { yield return null; caught=(float)trailOf.GetValue(wolf)>Time.time; }
                }
                Same($"{what}, {far:0} m: he gets wind of it",caught,wanted);
                if(low) { CampaignKeys.Rest(); CampaignKeys.On=false; }
            }
            State.TestLevel(CampaignState.BiteId(Me),0);
            Away(Wolf);
        }

        IEnumerator StandsWhereHeStood()
        {
            yield return Clearing(24);
            var at=Feet;
            Body.TakeDamage(1);
            State.Bitten(Body);
            Used=1;
            Hold("Loot_ScrapMetal");
            int left=State.Rescues;
            yield return Leave();
            yield return Enter(report.seed,false);
            Check("he stands where he stood",Flat(Feet,at)<1.5f,$"{Flat(Feet,at):0.0} m away");
            Check("he stands well",Standing(out string why),why);
            Check("he still bleeds",State.Bleeding(Body));
            Same("with one heart",Body.CurrentHearts,1);
            Same("with the scrap in his pocket",Count("Loot_ScrapMetal"),1);
            Same("and the rangers come as often as before",State.Rescues,left);
            Used=0;
        }

        IEnumerator DeadAtNight()
        {
            // Night 1. What he carries is gone, what is heavy lies where he fell, the generator burned on.
            Need("it is night",Day.IsNight);
            Money(400);
            EmptyPockets();
            Hold("Loot_ScrapMetal");
            string heavy=State.TestPrefabs.Keys.FirstOrDefault(CampaignRules.Heavy);
            LootItem big=null;
            if(heavy==null) Note("no heavy thing in this build, so none falls down");
            else if(FreeHand()) big=Hold(heavy);
            State.TestTank(100);
            State.TestLevel(CampaignState.Power,1);
            int day=Day.CurrentDay,debt=Bank.TargetDebt,rescues=State.Rescues;
            float rest=Day.PhaseTimeRemaining;
            var fell=Feet;
            Body.Die();
            string first=State.TestItems.FirstOrDefault(i=>i.Value && i.Value.name.StartsWith("Loot_ScrapMetal") && i.Value.IsInInventory).Key;
            float stood=Day.PhaseTimeRemaining;
            yield return Wait(2);
            Check("he is still dead, and the clock stands",Body.IsDead && Mathf.Abs(Day.PhaseTimeRemaining-stood)<.2f,$"{stood:0.0} s became {Day.PhaseTimeRemaining:0.0} s");
            yield return Wakes("night");
            Same("it is the next day",Day.CurrentDay,day+1);
            Check("at noon",!Day.IsNight && Mathf.Abs(Day.PhaseProgress-CampaignRules.Noon)<.05f,Day.PhaseProgress);
            Same("one rescue less",State.Rescues,rescues-1);
            Same("the rangers are on the debt",Bank.TargetDebt,debt+CampaignRules.ReviveCost);
            Same("nothing was taken from the box",Bank.CurrentMoney,400);
            Same("and are due in full at the next payment",State.DueNow,CampaignRules.Due(debt,3,State.Signed)+CampaignRules.ReviveCost);
            Same("his pockets are empty",Enumerable.Range(0,PlayerInventory.SlotCount).Count(i=>Bag.GetSlot(i)),0);
            Check("what he carried is nowhere",first!=null && !State.TestItems.ContainsKey(first),first);
            Same("no bag is left",FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None).Length,0);
            if(heavy!=null) Check(heavy+" lies where he fell",big && !big.IsInInventory && Flat(big.transform.position,fell)<3,big ? $"{Flat(big.transform.position,fell):0.0} m" : "gone");
            float least=(rest+Lasts(day+1,false)*CampaignRules.Noon)*CampaignRules.FuelPerSecond;
            Check("the generator burned all the while",State.TestFuel<=100-least*.95f || State.TestFuel<=0 || !State.On(CampaignState.Power),$"{State.TestFuel:0} left, {least:0} for the hours alone");
            Check("no relic of the night lies about",!State.TestItems.Any(i=>i.Value && i.Key.StartsWith("relic",StringComparison.OrdinalIgnoreCase)));
            var file=Filed("owner");
            Same("the file knows it: one heart",file.hearts,1);
        }

        IEnumerator DeadByDay()
        {
            int day=Day.CurrentDay,rescues=State.Rescues;
            Need("it is day",!Day.IsNight);
            Day.SetPaused(false);
            yield return Wait(3.2f);
            Body.Die();
            yield return Wakes("day");
            Check("it is dusk of the same day",Day.IsNight && Day.CurrentDay==day && Day.PhaseProgress<.12f,$"day {Day.CurrentDay}, night {Day.IsNight}, {Day.PhaseProgress:0.00}");
            Same("one rescue less",State.Rescues,rescues-1);
        }

        IEnumerator DeadBeforePayday()
        {
            // Night 2. The collector comes at dawn, and nobody is there but the box.
            Need("the night before the first payment",Day.IsNight && CampaignRules.IsVisit(Day.CurrentDay+1),Day.CurrentDay);
            Used=0;
            int due=State.DueNow+CampaignRules.ReviveCost,paid=State.PaidIn;
            Money(due+70);
            Day.Advance(Day.PhaseTimeRemaining-1);
            Body.Die();
            yield return Wakes("payday");
            Check("it is noon of the day of the payment",!Day.IsNight && Day.CurrentDay==3 && Day.PhaseProgress is >.45f and <.56f,$"day {Day.CurrentDay}, {Day.PhaseProgress:0.00}");
            Same("he took what was due, the rangers with it",State.PaidIn,paid+due);
            Same("and left the rest",Bank.CurrentMoney,70);
            Same("no strike",State.Strikes,0);
            Check("he is gone",!State.CollectorHere && State.Collector==CampaignState.Call.None,State.Collector);
        }

        IEnumerator QuitsDying()
        {
            Used=0;
            Hold("Loot_ScrapMetal");
            yield return Wait(3.2f);
            int day=Day.CurrentDay;
            Body.Die();
            yield return Wait(.6f);
            Check("he is dead in the file",Filed("owner").hearts==0);
            yield return Leave();
            yield return Enter(report.seed,false);
            Check("he is still dead",Body.IsDead);
            yield return Wakes("after loading");
            Check("the day is lost all the same",Day.IsNight && Day.CurrentDay==day,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Same("and the rescue",Used,1);
            Same("and what he carried",Count("Loot_"),0);
            Check("which lies nowhere",!State.TestItems.Any(i=>i.Value && i.Value.name=="Loot_ScrapMetal" && i.Key.StartsWith("made/")));
        }

        IEnumerator DeadAtTheCart()
        {
            Used=0;
            var cart=State.Scenery.Cart;
            Need("there is a cart",cart);
            EmptyPockets();
            Hold("Loot_ScrapMetal");
            Approach_(cart.position);
            string id=State.devices.First(d=>d.Value && d.Value.action==WorldDevice.Action.Cart).Key;
            State.Use(id,Me.gameObject);
            yield return Frames(3);
            int load=State.TestCargo.Count;
            Same("one thing on the cart",load,1);
            State.Use(id,Me.gameObject);
            yield return Frames(3);
            Check("he pulls it",State.CartPuller==Me.transform);
            yield return Wait(3.2f);
            Body.Die();
            yield return Frames(2);
            Check("he lets go of it",!State.CartPuller);
            yield return Wakes("cart");
            Check("the cart stands, and nobody pulls it",!State.CartPuller);
            Note($"{State.TestCargo.Count} things on the cart, {load} before");
        }
        void Approach_(Vector3 at)
        {
            for(int a=0;a<12;a++)
                if(NavMesh.SamplePosition(at+Quaternion.Euler(0,a*30,0)*Vector3.forward*1.9f,out var hit,.8f,NavMesh.AllAreas)) { Warp(hit.position); return; }
        }

        IEnumerator NobodyComes()
        {
            Used=(int)State.Level(CampaignState.RescuesAll);
            Same("no rescue is left",State.Rescues,0);
            yield return Wait(3.2f);
            Body.Die();
            yield return Until("it is over",10,()=>State.Game.CurrentRunState!=End.Playing);
            Same("the campaign is lost",State.Game.CurrentRunState,End.Defeated);
            Same("and the card knows why",State.Summary?.why,"dead");
            yield return Leave();
        }

        IEnumerator DeadInTheHunt()
        {
            Bank.BeginLastHunt();
            Day.SetPaused(false);
            Day.EnterPermanentNight();
            yield return Frames(4);
            Body.Die();
            yield return Until("it is over",12,()=>State.Game.CurrentRunState!=End.EndlessHunt);
            Same("nobody is left to hold out for the rangers",State.Game.CurrentRunState,End.Defeated);
            Same("lost in the hunt",State.Summary?.why,"hunt");
            yield return Leave();
        }

        // --- two ------------------------------------------------------------------------------------------------------

        const string Pal="0123456789abcdef0123456789abcdef";
        PlayerHealth pal;
        IEnumerator PalComes()
        {
            if(!State.WhereHeStood(Pal,out var pose)) pose=session.Spawn(1);
            var body=Instantiate(NetworkManager.singleton.playerPrefab,pose.position,pose.rotation);
            NetworkServer.Spawn(body);
            State.Enter(Pal,body.GetComponent<PlayerController>(),name:"Pal");
            State.Crew(2);
            pal=body.GetComponent<PlayerHealth>();
            yield return Frames(3);
        }

        IEnumerator FriendFalls()
        {
            yield return PalComes();
            guarded=true;
            Same("four rescues for two in a first campaign",State.Rescues,4);
            Need("he has something",State.TestHand(pal.GetComponent<PlayerController>(),"Loot_ScrapMetal"));
            var at=pal.transform.position;
            int day=Day.CurrentDay,debt=Bank.TargetDebt;
            Day.SetPaused(false);
            pal.Die();
            yield return Wait(6);
            Check("he stays dead, and the day goes on",pal.IsDead && !Day.IsNight && Day.CurrentDay==day);
            var bag=pal.LastDeathBackpack;
            Check("his bag lies where he fell",bag && bag.StoredItemCount==1 && Flat(bag.transform.position,at)<1.5f);
            Day.ForceStartNight();
            yield return Frames(3);
            Check("at dusk he is back, with one heart",!pal.IsDead && pal.CurrentHearts==1,pal.CurrentHearts);
            Same("one rescue less",State.Rescues,3);
            Same("the rangers are on the debt",Bank.TargetDebt,debt+CampaignRules.ReviveCost);
            Check("the bag still lies there",bag && bag.StoredItemCount==1);
            Same("and stands in the file",Snapshot().bags.Sum(b=>b.items.Count),1);
            int before=Count("Loot_ScrapMetal");
            bag.TransferItemsTo(Bag);
            yield return Frames(2);
            Same("a friend can fetch it",Count("Loot_ScrapMetal"),before+1);
            State.TestHand(pal.GetComponent<PlayerController>(),"Loot_ScrapMetal");
            pal.Die();
            bag=pal.LastDeathBackpack;
            Day.ForceStartNextDay();
            yield return Frames(3);
            Check("at dawn he is back",!pal.IsDead);
            Check("and the bag is gone",!bag);
            Same("two rescues less",State.Rescues,2);
        }

        IEnumerator FriendLeavesDead()
        {
            Used=0;
            Inside();
            var spot=pal.transform.position;
            State.TestHand(pal.GetComponent<PlayerController>(),"Loot_ScrapMetal");
            pal.Die();
            yield return Frames(3);
            State.Depart(Pal);
            NetworkServer.Destroy(pal.gameObject);
            yield return Frames(5);
            Check("somebody who plays on is not carried away",!Body.IsDead);
            Same("his bag waits",Snapshot().bags.Sum(b=>b.items.Count),1);
            yield return PalComes();
            Check("he comes back dead",pal.IsDead);
            Check("beside his own bag",FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None).Any(b=>b.CanFieldRevive && b.OwnerHealth==pal && b.StoredItemCount==1));
            yield return Wait(3);
            Check("and stays dead until dusk",pal.IsDead && Used==0);
            State.Depart(Pal);
            NetworkServer.Destroy(pal.gameObject);
            yield return Frames(3);
            Day.ForceStartNight();
            yield return Frames(3);
            Same("nobody is fetched who is not there",Used,0);
            yield return PalComes();
            yield return Until("whoever comes back after dusk is carried in",6,()=>!pal.IsDead);
            Same("for one rescue",Used,1);
        }

        IEnumerator FriendIsShocked()
        {
            Used=(int)State.Level(CampaignState.RescuesAll);
            Inside();
            pal.Die();
            Day.ForceStartNextDay();
            yield return Wait(4);
            Check("nobody carries him home",pal.IsDead);
            Same("the campaign goes on",State.Game.CurrentRunState,End.Playing);
            var bag=FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None).FirstOrDefault(b=>b.CanFieldRevive);
            Need("his bag is still there",bag);
            int debt=Bank.TargetDebt;
            Warp(bag.transform.position+Vector3.right);
            Hold("Defibrillator");
            State.UseHeld(Bag);
            yield return Frames(4);
            Check("he gets up, with one heart",!pal.IsDead && pal.CurrentHearts==1,pal.CurrentHearts);
            Same("and that is no matter for the rangers",Bank.TargetDebt,debt);
        }

        IEnumerator BothDie()
        {
            guarded=false;
            Day.ForceStartNight();
            yield return Wait(3.3f);
            int day=Day.CurrentDay;
            Used=(int)State.Level(CampaignState.RescuesAll)-1;
            Inside();
            pal.Die();
            Body.Die();
            yield return Until("the hours have run by",12,()=>!Day.IsNight);
            Same("it is the next dawn",Day.CurrentDay,day+1);
            Check("just light, not noon",Day.PhaseProgress<.1f,Day.PhaseProgress);
            Check("whoever fell first is fetched",!pal.IsDead && Body.IsDead);
            Same("no rescue is left",State.Rescues,0);
            Same("the campaign goes on",State.Game.CurrentRunState,End.Playing);
            pal.Die();
            yield return Until("and with him it is over",10,()=>State.Game.CurrentRunState!=End.Playing);
            Same("lost",State.Game.CurrentRunState,End.Defeated);
        }
    }
}
