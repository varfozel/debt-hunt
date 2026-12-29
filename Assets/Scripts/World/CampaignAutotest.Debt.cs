using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Call=DebtHunt.World.CampaignState.Call;
using End=GameManager.RunState;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The debt week by week and every way it can end. Each run is a fresh campaign that is played, finished, saved and opened again.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Debt()
        {
            Quick();
            foreach(var s in Week("paid three times, home",PaidAndHome(),End.Extracted)) yield return s;
            foreach(var s in Week("twice with empty hands",TwiceEmpty(),End.Defeated)) yield return s;
            foreach(var s in Week("one dollar short on the last morning",OneShort(),End.Defeated)) yield return s;
            foreach(var s in Week("a mended piece instead of cash",Mended_(),End.Defeated)) yield return s;
            foreach(var s in Week("the truck",ByTruck(),End.Escaped)) yield return s;
            foreach(var s in Week("stay and win",StayAndWin(),End.CompleteVictory)) yield return s;
            foreach(var s in Week("goods for the collector",Goods(),End.Extracted)) yield return s;
            foreach(var s in Week("stay after the fifth day and die",StayAndDie(5),End.Defeated)) yield return s;
            foreach(var s in Week("stay on the last morning and die",StayAndDie(7),End.Defeated)) yield return s;
            foreach(var s in Week("everyone dead on the last morning",DeadOnTheLast(),End.Defeated)) yield return s;
            foreach(var s in Week("the clock runs by itself, nobody pays",ByItself(false),End.Defeated)) yield return s;
            foreach(var s in Week("the clock runs by itself, the box is full",ByItself(true),End.Extracted)) yield return s;
            yield return Chapter("the debt grows with every win");
            yield return Do("the sums",10,Sums());
            yield return Do("a debtor who has won before",1500,Experienced());
            yield return Do("the debtor leaves",120,LeaveIfInside());
        }

        IEnumerable<Step> Week(string name,IEnumerator play,End end)
        {
            yield return Chapter(name);
            yield return Must(name+": start",900,Enter(report.seed));
            yield return Must(name,1500,play);
            yield return Do(name+": the end",900,Ending(end));
            yield return Do(name+": leave",120,LeaveIfInside());
        }

        IEnumerator LeaveIfInside() { if(session.Playing) yield return Leave(); }

        // --- a debtor who has paid before -----------------------------------------------------------------

        IEnumerator Sums()
        {
            int[] fewer=null;
            for(int n=1;n<=4;n++)
            {
                var row=Enumerable.Range(0,5).Select(t=>CampaignRules.Debt(n,t)).ToArray();
                Note($"{n} on the list: {string.Join(" ",row)}");
                Check($"for {n} it grows with the first win and then stays",row[1]>row[0] && row.Skip(1).Distinct().Count()==1,string.Join(" ",row));
                if(fewer!=null) Check($"{n} owe more than {n-1}, but not {n} times as much",row.Zip(fewer,(a,b)=>a>b).All(x=>x) && row.All(d=>d<n*CampaignRules.Debt(1,1)));
                fewer=row;
            }
            yield break;
        }

        // The campaign keeps what it began with, whatever is won elsewhere in the meantime.
        IEnumerator Experienced()
        {
            try
            {
                Winner(2);
                yield return Enter(report.seed);
                int debt=CampaignRules.Debt(1,2);
                Same("two wins, a bigger debt",Bank.TargetDebt,debt);
                Winner(4);
                yield return Leave();
                yield return Enter(report.seed,false);
                Same("a win elsewhere does not change this campaign",Bank.TargetDebt,debt);
                yield return ToDay(2);
                Same("and neither does the next dawn",Bank.TargetDebt,debt);
                yield return Leave();
                var old=Read(report.seed);
                old.tier=0;
                File.WriteAllText(WorldCampaign.PathFor(report.seed),old.Save());
                yield return Enter(report.seed,false);
                Same("a file from before this was counted has the ordinary debt",CampaignRules.Tier,1);
                Same("and its own sum",Bank.TargetDebt,debt);
            }
            finally { wins=0; }
        }

        IEnumerator Ending(End end)
        {
            yield return Soon("the end is "+end,40,()=>Bank.CurrentRunState==end,()=>$"it is {Bank.CurrentRunState}");
            Check("nothing can be used any more",!State.Live);
            var card=State.Summary;
            Need("there is a card at the end",card!=null);
            Same("the card names the end",card.state,(int)end);
            Check("the card knows the day",card.day is >=1 and <=CampaignRules.Nights,card.day);
            Same("the card knows the money",card.balance,Bank.CurrentMoney);
            Check("the card knows the people",card.crew.Length==1 && card.crew[0].name.Length>0,card.crew.Length>0 ? card.crew[0].name : "nobody");
            int day=Day.CurrentDay;
            float at=Day.PhaseProgress;
            yield return Wait(4);
            Check("the clock stands",Day.CurrentDay==day && Mathf.Abs(Day.PhaseProgress-at)<.001f,$"{at:0.000} then {Day.PhaseProgress:0.000}");
            Same("a campaign that was won counts, and only once",CampaignProfile.Wins,wins+(end==End.Defeated ? 0 : 1));
            Check("no wolf walks",!Hunt.Out.Any());
            var file=Read(report.seed);
            Check("the file is finished",file.Finished && file.state==end,file.state);
            yield return Leave();
            yield return Enter(report.seed,false);
            Same("still finished after loading",Bank.CurrentRunState,end);
            yield return Wait(1);
            Same("a win that is looked at again is not a second one",CampaignProfile.Wins,wins+(end==End.Defeated ? 0 : 1));
            Check("the card is still there",State.Summary!=null && State.Summary.state==(int)end);
            at=Day.PhaseProgress;
            yield return Wait(4);
            Check("the clock still stands",Mathf.Abs(Day.PhaseProgress-at)<.001f && Day.CurrentDay==day,$"day {day} {at:0.000} then day {Day.CurrentDay} {Day.PhaseProgress:0.000}");
            Check("still no wolf",!Hunt.Out.Any());
        }

        // Night and dawn by the clock's own steps, with everything they set off.
        IEnumerator ToDay(int day)
        {
            while(Day.CurrentDay<day)
            {
                int now=Day.CurrentDay;
                if(!Day.IsNight)
                {
                    Day.ForceStartNight();
                    yield return Wait(1);
                    Check($"night {now}",Day.IsNight && Day.CurrentDay==now);
                }
                Day.ForceStartNextDay();
                yield return Frames(3);
                Check($"morning {now+1}",Day.CurrentDay==now+1 && !Day.IsNight,$"day {Day.CurrentDay}");
            }
        }

        IEnumerator Collector()
        {
            // After a step that took its time he may stand there already.
            Check("the collector is on his way or here",State.Collector is Call.Arriving or Call.Waiting,State.Collector);
            yield return Until("he stops at the gate",State.Scenery.DriveTime+5,()=>State.Collector==Call.Waiting,()=>State.Collector);
            yield return Frames(3);
            var truck=State.Scenery.Truck;
            Check("his truck stands there",truck.gameObject.activeInHierarchy && Vector3.Distance(truck.position,State.Scenery.TruckStop)<3,truck.position);
        }

        // The man himself. The list of things only knows his truck, but he answers to E as well.
        Transform Himself()
        {
            string id=State.Home.Socket("collector");
            var truck=Device(id);
            return FindObjectsByType<WorldDevice>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(d=>d.id==id && d!=truck).Select(d=>d.transform).FirstOrDefault();
        }

        string SticksIn(Transform man)
        {
            var at=man.position;
            var found=Physics.OverlapCapsule(at+Vector3.up*.45f,at+Vector3.up*1.5f,.2f,~0,QueryTriggerInteraction.Ignore).Where(c=>c is not TerrainCollider &&
                !c.transform.IsChildOf(man) && !c.transform.IsChildOf(State.Scenery.Truck) && !c.GetComponentInParent<PlayerController>()).Select(c=>c.name);
            return string.Join(", ",found);
        }

        // He climbs out of the cab, walks round the bumper and waits there for whoever owes him money.
        IEnumerator HeGetsOut()
        {
            yield return Until("he opens the door of his truck",3,()=>Himself() && Himself().gameObject.activeInHierarchy);
            var man=Himself();
            if(!man) yield break;
            var from=man.position;
            bool early=State.CallTime<1;
            string way="";
            while(State.Collector==Call.Waiting && State.CallTime<2.7f)
            {
                if(way.Length==0 && SticksIn(man) is {Length:>0} thing) way=$"{thing} at {man.position:0.0}";
                yield return null;
            }
            Check("nothing is in his way",way.Length==0,way);
            var at=man.position;
            if(early) Check("he comes on foot",Flat(from,at)>1,$"{Flat(from,at):0.0} m");
            State.Ground(at+Vector3.up,out var floor);
            Around("he stands on the ground",at.y-floor.y,0,.1);
            yield return Wait(1);
            Check("he waits in one place",Flat(man.position,at)<.1f,Flat(man.position,at));
            var skill=man.GetComponentInChildren<Animator>();
            if(Check("he can move",skill && skill.runtimeAnimatorController))
                foreach(string act in new[]{"Walk","Nod","Take","Leave"}) Check("he knows how to: "+act,skill.HasState(0,Animator.StringToHash(act)));
        }

        IEnumerator HeLeaves()
        {
            yield return Until("he counts and leaves",CampaignRules.Wait(Day.CurrentDay)+4,()=>State.Collector!=Call.Waiting,()=>State.Collector);
            if(!State.Live) yield break;
            var man=Himself();
            if(man && man.gameObject.activeInHierarchy && State.Collector==Call.Leaving)
            {
                Vector3 from=man.position,stop=State.Scenery.Truck.position;
                Same("he has nothing more to say",Ask(State.Home.Socket("collector")),"");
                yield return Until("he gets into his truck again",State.Scenery.WalkTime+2,()=>!man || !man.gameObject.activeInHierarchy);
                if(man) Check("on foot",Flat(from,man.position)>1,$"{Flat(from,man.position):0.0} m");
                Check("the truck has waited for him",Flat(State.Scenery.Truck.position,stop)<.6f,Flat(State.Scenery.Truck.position,stop));
            }
            yield return Until("he is gone",State.Scenery.WalkTime+State.Scenery.DriveTime+5,()=>State.Collector==Call.None,()=>State.Collector);
            yield return Frames(3);
            Check("the road is empty",!State.Scenery.Truck.gameObject.activeInHierarchy);
        }

        void Money(int amount)
        {
            Bank.SpendMoney(Bank.CurrentMoney);
            if(amount>0) Bank.AddMoney(amount);
        }

        IEnumerator PaidAndHome()
        {
            string pay=State.Home.Socket("pay"),man=State.Home.Socket("collector");
            Money(100);
            Use(pay);
            yield return null;
            Same("a bit in advance",State.PaidIn,100);
            yield return ToDay(3);
            yield return Collector();
            int due=CampaignRules.Due(Bank.TargetDebt,3,State.Signed);
            Same("the first sum",State.DueNow,due-100);
            yield return HeGetsOut();
            Money(due+300);
            FreeHand();
            // From every side of his truck, not only from the middle.
            Check("the collector can be spoken to",Reach(Device(man),out _,3)>0);
            yield return SidesOf(man);
            Use(man);
            yield return Frames(2);
            Same("he takes what is due",State.PaidIn,due);
            Same("not a dollar more",Bank.CurrentMoney,400);

            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("saved in the middle of the visit",changed.Count==0,string.Join("; ",changed));
            yield return Collector();
            // Nothing is missing any more. He does not let anybody wait for the end of his patience.
            Check("he expects nothing",!State.Awaited,State.Awaiting);
            yield return Until("he counts for ten seconds and drives off",State.Scenery.DriveTime+CampaignRules.CollectorCounts+3,()=>State.Collector!=Call.Waiting && State.Collector!=Call.Arriving,()=>State.Collector);
            yield return HeLeaves();
            Same("no strike",State.Strikes,0);
            before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            yield return Wait(3);
            Same("he does not come twice",State.Collector,Call.None);

            yield return ToDay(5);
            yield return Collector();
            due=CampaignRules.Due(Bank.TargetDebt,5,State.Signed);
            int paid=State.PaidIn;
            Money(due-paid+270);
            yield return HeLeaves();
            Same("he helps himself from the box",State.PaidIn,due);
            Same("and counts right",Bank.CurrentMoney,270);

            yield return ToDay(7);
            yield return Collector();
            Same("the rest is due",State.DueNow,Bank.TargetDebt-due);
            Check("the last morning waits for him",Day.IsPaused);
            Money(State.DueNow+600);
            Use(pay);
            yield return Frames(3);
            Same("free",Bank.CurrentRunState,End.DebtPaidDecision);
            Same("all paid in",State.PaidIn,Bank.TargetDebt);
            Check("nothing walks while you think",!Hunt.Out.Any() && Day.IsPaused);
            before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            Same("the question is still open after loading",Bank.CurrentRunState,End.DebtPaidDecision);
            State.Decide(false);
        }

        // The prompt shows all around the truck, so E has to work all around it.
        IEnumerator SidesOf(string id)
        {
            var d=Device(id);
            var box=Shape(d);
            int seen=0,works=0;
            string bad="";
            for(int a=0;a<24;a++)
            {
                var way=Quaternion.Euler(0,a*15,0)*Vector3.forward;
                float edge=1/Mathf.Max(Mathf.Abs(way.x)/box.extents.x,Mathf.Abs(way.z)/box.extents.z);
                if(!Stand(box.center+way*(edge+.8f),box,out var foot)) continue;
                var eye=foot+Vector3.up*EyeHeight;
                var aim=box.ClosestPoint(eye);
                aim=Vector3.Lerp(aim,box.center,.2f);
                if(Seen(eye,(aim-eye).normalized,Arm)!=(IInteractable)d) continue;
                seen++;
                Warp(foot);
                if(State.TestNear(Me.gameObject,id)) works++; else bad+=$" {foot:0.0}";
                yield return null;
            }
            Check(id+" answers from every side",seen>0 && works==seen,$"{works} of {seen} places, silent from{bad}");
        }

        IEnumerator TwiceEmpty()
        {
            State.TestTank(80);
            Use(State.Home.Socket("generator"));
            yield return ToDay(3);
            Money(0);
            yield return Collector();
            yield return HeLeaves();
            Same("one strike",State.Strikes,1);
            Check("the generator is gone",State.On(CampaignState.Hostage) && !State.On(CampaignState.Power) && !State.Scenery.Generator.gameObject.activeInHierarchy);
            State.Use(State.Home.Socket("generator"),Me.gameObject);
            yield return Frames(2);
            Check("nothing to start",!State.On(CampaignState.Power));
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("the strike is saved",changed.Count==0 && State.Strikes==1,string.Join("; ",changed));
            Check("the generator is still gone",!State.Scenery.Generator.gameObject.activeInHierarchy);
            yield return ToDay(4);
            Check("the generator is back",!State.On(CampaignState.Hostage) && State.Scenery.Generator.gameObject.activeInHierarchy);
            Use(State.Home.Socket("generator"));
            yield return Frames(2);
            Check("and it runs",State.On(CampaignState.Power));
            yield return ToDay(5);
            Money(0);
            yield return Collector();
            yield return Clean();
            yield return Until("the second time he takes everything",CampaignRules.Wait(5)+4,()=>Bank.CurrentRunState==End.Defeated,()=>Bank.CurrentRunState);
        }

        IEnumerator PayUpTo(int day)
        {
            yield return ToDay(day);
            Money(State.DueNow);
            yield return Collector();
            yield return HeLeaves();
            Same($"day {day} is paid",State.PaidIn,CampaignRules.Due(Bank.TargetDebt,day,State.Signed));
        }

        // A key that bounces, or two friends at once. The second press must not carry off the money for food and fuel.
        IEnumerator PressedTwice()
        {
            string pay=State.Home.Socket("pay");
            int due=State.DueNow,paid=State.PaidIn;
            Need("something is due",due>0,due);
            Near(pay);
            FreeHand();
            State.Patience=.45f;
            Money(due+700);
            State.Use(pay,Me.gameObject);
            State.Use(pay,Me.gameObject);
            Same("two presses in one moment pay what is due once",State.PaidIn,paid+due);
            Same("the rest stays in the box",Bank.CurrentMoney,700);
            float since=Time.unscaledTime;
            double from=Real;
            while(Time.unscaledTime<since+.5f && Real<from+20) yield return null;
            Check("half a second goes by",Time.unscaledTime>=since+.5f,Real-from);
            int heard=said.Count;
            State.Use(pay,Me.gameObject);
            Same("a third press, a moment later, takes nothing: nothing more is due",State.PaidIn,paid+due);
            Same("and the box is as full as before",Bank.CurrentMoney,700);
            Spoke("the player learns why",heard);
            Check("the text at the box says so, too",Ask(pay).Length>0 && !Ask(pay).StartsWith("[E]"),Ask(pay));
            State.Patience=0;
        }

        IEnumerator OneShort()
        {
            yield return ToDay(3);
            yield return PressedTwice();
            yield return Collector();
            yield return HeLeaves();
            Same("nothing more is taken on the third day",State.PaidIn,CampaignRules.Due(Bank.TargetDebt,3,State.Signed));
            yield return PayUpTo(5);
            yield return ToDay(7);
            Money(State.DueNow-1);
            yield return Collector();
            yield return Clean();
            yield return Until("one dollar short is short",CampaignRules.Wait(7)+4,()=>Bank.CurrentRunState==End.Defeated,()=>Bank.CurrentRunState);
        }

        // Nothing at home that he could take instead of money.
        IEnumerator Clean()
        {
            EmptyPockets();
            foreach(var item in State.TestItems.Values.ToArray())
                if(item && !item.IsInInventory && item.CanBeSold && Flat(item.transform.position,State.Home.transform.position)<17) item.OnSold();
            yield return Frames(2);
        }

        // Nobody loses for a few dollars while goods lie in the yard or in a pocket.
        IEnumerator Goods()
        {
            yield return ToDay(3);
            Money(0);
            yield return Collector();
            Hold("Loot_ScrapMetal");
            yield return HeLeaves();
            Same("the first time he takes the generator, not the scrap",State.Strikes,1);
            Same("the scrap is still in the pocket",Count("Loot_ScrapMetal"),1);
            yield return ToDay(5);
            yield return Clean();
            int worth=Hold("Loot_ScrapMetal").TotalValue,since=said.Count;
            Money(State.DueNow-Mathf.Min(worth/3,20));
            yield return Collector();
            Warp(Doorstep());
            yield return HeLeaves();
            Same("scrap in the pocket saves the visit",Bank.CurrentRunState,End.Playing);
            Same("the scrap is gone",Count("Loot_ScrapMetal"),0);
            Same("day 5 is paid, and what is over counts",State.PaidIn,CampaignRules.Due(Bank.TargetDebt,5,State.Signed)-Mathf.Min(worth/3,20)+CampaignRules.Pledged(worth));
            Same("nothing of it comes back as money",Bank.CurrentMoney,0);
            Spoke("everyone is told",since);
            yield return ToDay(7);
            yield return Clean();
            Money(State.DueNow-1);
            Hold("Loot_GoldBar");
            Warp(Doorstep());
            Need("the bar lies in the yard",Bag.DropSelectedItem());
            yield return Frames(3);
            yield return Collector();
            yield return Until("gold in the yard pays the last dollar",CampaignRules.Wait(7)+4,()=>Bank.CurrentRunState==End.DebtPaidDecision,()=>Bank.CurrentRunState);
            State.Decide(false);
        }

        // The van holds two a day and does not come at night. The collector takes what is mended, and only when it covers the sum.
        IEnumerator Mended_()
        {
            Same("the van takes two",State.VanRoom,CampaignRules.VanHolds(1,1));
            Check("a strongbox needs three places",!State.TakeInVan(CampaignRules.Strongbox) && State.VanRoom==2,State.VanRoom);
            Check("one",State.TakeInVan() && State.VanRoom==1,State.VanRoom);
            Check("two, and no third",State.TakeInVan() && !State.TakeInVan(),State.VanRoom);
            Day.ForceStartNight();
            yield return Frames(3);
            Same("nobody comes at night",State.VanRoom,0);
            yield return ToDay(3);
            Same("a new day, an empty van",State.VanRoom,CampaignRules.VanHolds(3,1));
            Money(0);
            string piece=CampaignRules.Fines.Concat(CampaignRules.Electrics).Concat(CampaignRules.Metals).FirstOrDefault(p=>State.TestPrefabs.ContainsKey(p));
            Need("this build has a heavy piece",piece!=null);
            for(int i=0;i<4;i++) State.Put(piece+"|"+CampaignRules.Pack(CampaignRules.Whole,0,0),State.Home.transform.position+new Vector3(5,0,-3+i*2));
            yield return Frames(3);
            int due=State.DueNow,one=CampaignRules.Pledged(CampaignRules.Full(piece)),takes=(due+one-1)/one;
            yield return Collector();
            yield return HeLeaves();
            Same("no strike",State.Strikes,0);
            Same("the payment is made, and what is over counts for the next",State.PaidIn,takes*one);
            Same("he took no more than needed",State.TestItems.Values.Count(i=>i && Named(i,piece) && CampaignRules.WorkState(i.mended)>0 && !i.IsInInventory),4-takes);
            Same("no change in the box",Bank.CurrentMoney,0);
            yield return TwiceEmpty_();
        }

        // And from here on he has nothing any more.
        IEnumerator TwiceEmpty_()
        {
            foreach(var item in State.TestItems.Values.Where(i=>i && CampaignRules.WorkState(i.mended)>0).ToArray()) item.OnSold();
            foreach(int day in new[]{5,7})
            {
                yield return ToDay(day);
                Money(0);
                yield return Collector();
                yield return Until("he settles",CampaignRules.Wait(day)+5,()=>State.Collector==Call.Leaving || Bank.CurrentRunState==End.Defeated);
                if(Bank.CurrentRunState==End.Defeated) yield break;
            }
        }

        IEnumerator ByTruck()
        {
            string truck=State.Key(Kind.Truck,"truck");
            guarded=true;                                                // the engine calls the whole forest
            State.TestLevel(truck+"/power",1);
            foreach(var prefab in new[]{"Loot_OldTools","Canister"})
            {
                Hold(prefab);
                Use(truck);
                yield return Frames(2);
            }
            Same("nothing is missing",State.Missing(truck),"");
            EmptyPockets();
            yield return Refused(truck,"on the first day");
            Day.ForceStartNight();
            yield return Frames(3);
            yield return Refused(truck,"in the first night");
            yield return PayUpTo(CampaignRules.EscapeFrom);
            yield return Refused(truck,"on the fifth day before dark");
            Day.ForceStartNight();
            yield return Frames(3);
            Use(truck);
            yield return Frames(2);
            Check("the engine warms up",State.On(truck+"/run"));
            Warp(Doorstep());
            yield return Until("without you it does not leave",66,()=>!State.On(truck+"/run"));
            Same("nobody left",Bank.CurrentRunState,End.Playing);
            Use(truck);
            yield return Frames(2);
            Check("the engine starts again",State.On(truck+"/run"));
            float minute=0;
            while(Bank.CurrentRunState==End.Playing && minute<70) { minute+=Time.deltaTime; yield return null; }
            Same("off into the dark",Bank.CurrentRunState,End.Escaped);
            Around("it needed a minute",minute,60,3);
            guarded=false;
        }

        IEnumerator Refused(string truck,string when)
        {
            int since=said.Count;
            Use(truck);
            yield return Frames(2);
            Check("no way out "+when,!State.On(truck+"/run"));
            Spoke("the player learns why "+when,since);
            Check("the text says so "+when,Ask(truck).Length>0 && !Ask(truck).StartsWith("[E]"),Ask(truck));
        }

        IEnumerator Stay(int day)
        {
            yield return PayUpTo(3);
            Around("paid once in time, the buyer gives more",State.BuyerRate,CampaignRules.Rate(1),.001);
            yield return PayUpTo(5);
            Around("paid twice in time",State.BuyerRate,CampaignRules.Rate(2),.001);
            yield return ToDay(day);
            Need("there is a wolf to stay for",Hunt.Ready);
            if(day!=5) yield return Collector();
            // After the visit of the fifth day the whole rest is due.
            Money(State.StillOwed+200);
            Use(State.Home.Socket("pay"));
            yield return Frames(2);
            Same("free",Bank.CurrentRunState,End.DebtPaidDecision);
            if(day<CampaignRules.LastMorning)
            {
                State.Decide(true);
                yield return Frames(3);
                Same("the days go on",Bank.CurrentRunState,End.Playing);
                Check("the clock runs",!Day.IsPaused);
                int money=Bank.CurrentMoney;
                Hold("Loot_OldTools");
                Use(State.Home.Socket("sale"));
                yield return Frames(3);
                Check("what he earns is his own",State.Own>0 && State.Own==Bank.CurrentMoney-money,$"own ${State.Own}, earned ${Bank.CurrentMoney-money}");
                yield return ToDay(CampaignRules.LastMorning);
                yield return Frames(3);
                Same("the last morning asks again",Bank.CurrentRunState,End.DebtPaidDecision);
            }
            int items=State.TestItems.Values.Count(i=>i);
            State.Decide(true);
            yield return Frames(3);
            Same("the last hunt",Bank.CurrentRunState,End.EndlessHunt);
            Check("the night does not end",Day.IsPermanentNight && Day.IsNight);
            Same("a spear and two flares",State.TestItems.Values.Count(i=>i)-items,3);
            Check("one wolf, and he can die",Hunt.Out.Count()==1 && Hunt.Out.First().Mortal);
        }

        IEnumerator StayAndWin()
        {
            yield return Stay(5);
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("the last hunt is saved",changed.Count==0,string.Join("; ",changed));
            Same("it goes on",Bank.CurrentRunState,End.EndlessHunt);
            Check("the wolf is back and can die",Hunt.Out.Count()==1 && Hunt.Out.First().Mortal);
            yield return Wait(7);
            var wolf=Hunt.Out.First();
            float health=wolf.CurrentHealth;
            // The fight itself belongs to the scenario of the nights. Here only its result counts.
            for(int i=0;i<30 && !wolf.IsDead;i++)
            {
                wolf.ApplyFlareBlind(4,6);
                wolf.TakeWeaponDamage(10,40,wolf.transform.position);
                yield return Wait(.3f);
            }
            Check("the wolf is dead",wolf.IsDead,$"{health:0} health at first");
            yield return Frames(3);
            Same("written down",State.TestData.kills,1);
        }

        IEnumerator StayAndDie(int day)
        {
            yield return Stay(day);
            yield return Wait(1);
            yield return Dies();
            yield return Until("nobody is left to hunt",12,()=>Bank.CurrentRunState==End.Defeated,()=>$"it is {Bank.CurrentRunState} on day {Day.CurrentDay}, everyone is dead");
        }

        IEnumerator Dies()
        {
            for(int i=0;i<4 && !Body.IsDead;i++)
            {
                yield return Until("the next blow counts",30,()=>!Body.IsInvulnerable);
                Body.TakeDamage(1);
                yield return Frames(2);
            }
            Need("dead",Body.IsDead);
        }

        IEnumerator DeadOnTheLast()
        {
            yield return PayUpTo(3);
            yield return PayUpTo(5);
            yield return ToDay(7);
            Money(10);
            yield return Collector();
            yield return Dies();
            yield return Until("he settles it without you",12,()=>Bank.CurrentRunState==End.Defeated,()=>Bank.CurrentRunState);
        }

        // Nobody touches the clock. The player sits in the cabin behind a shut door and a running fence.
        IEnumerator ByItself(bool rich)
        {
            var home=State.Home.transform;
            guarded=true;                                                // this is about the clock, the nights have scenarios of their own
            Money(rich ? Bank.TargetDebt+400 : 0);
            State.TestTank(CampaignRules.TankSize);
            Use(State.Home.Socket("generator"));
            yield return Frames(2);
            Use(State.Home.Socket("door"));
            Warp(home.TransformPoint(0,.12f,-.6f));
            var dawns=new List<int>();
            var dusks=new List<int>();
            var visits=new List<int>();
            void Morning(int d) => dawns.Add(d);
            void Evening(int d) => dusks.Add(d);
            Day.OnDayStarted+=Morning;
            Day.OnNightStarted+=Evening;
            var last=Call.None;
            Quick(1/30f,3);
            float time=0,most=WholeWeek+200;
            while(Bank.CurrentRunState==End.Playing && time<most)
            {
                time+=Time.deltaTime;
                if(State.Collector==Call.Waiting && last!=Call.Waiting && CampaignRules.IsVisit(Day.CurrentDay)) visits.Add(Day.CurrentDay);
                last=State.Collector;
                if(State.TestFuel<20) State.TestTank(CampaignRules.TankSize);
                if(!State.On(CampaignState.Power) && !State.On(CampaignState.Hostage) && !Body.IsDead)
                {
                    // Somebody has to go out for that. When the line is clogged, the first grip clears it and the second one starts the engine.
                    string power=State.Home.Socket("generator");
                    for(int i=0;i<2 && !State.On(CampaignState.Power);i++)
                    {
                        State.Use(power,Near(power));
                        yield return Frames(3);
                    }
                    Warp(home.TransformPoint(0,.12f,-.6f));
                }
                yield return null;
            }
            Quick();
            Day.OnDayStarted-=Morning;
            Day.OnNightStarted-=Evening;
            Measure(rich ? "length of a paid week" : "length of a lost week",time,"s of play");
            Note($"dusks {string.Join(" ",dusks)}, dawns {string.Join(" ",dawns)}, visits {string.Join(" ",visits)}");
            if(rich)
            {
                Same("three visits",string.Join(" ",visits),"3 5 7");
                Same("six nights",string.Join(" ",dusks),"1 2 3 4 5 6");
                Same("free on the last morning",Bank.CurrentRunState,End.DebtPaidDecision);
                State.Decide(false);
            }
            else
            {
                Same("two visits",string.Join(" ",visits),"3 5");
                Same("lost on the fifth day",Day.CurrentDay,5);
            }
        }
    }
}
