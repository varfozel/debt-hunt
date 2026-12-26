using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        internal void TestBench(string word) => SetWord("bench",word);
        internal void TestLoad(params string[] words) { cargo.Clear(); cargo.AddRange(words); PublishCargo(); }
        internal void TestAct(int gate) { Begin(true); foreach(var r in raids) if(r.phase!=Idle && r.loud && gate>=0) { r.gate=gate; Phase(r,Sign); } }
        internal string TestRaid => string.Join(" / ",Array.ConvertAll(raids,r=>$"{r.phase} gate {r.gate} t {r.clock:0} touches {r.touches} held {r.held} {(r.wolf ? r.wolf.CurrentState+" "+Vector3.Distance(r.wolf.transform.position,Home.transform.position).ToString("0")+" m" : "")}"));
        internal int TestVisits => visits;
        internal void TestTier(int tier) { data.tier=tier; bittenAtHome.Clear(); foreach(var p in players.Values) SetLevel(BiteId(p)+AtHomeToo,0); }
        // As if every act of tonight were over.
        internal void TestQuiet() { foreach(var r in raids) if(r.phase!=Idle) Finish(r,false); begun=planned; visits=Mathf.Max(1,visits); }
    }

    // The acts of the night. acts: every night with nobody lifting a finger. hands: every answer once. sitting: crouched in the forest.
    internal sealed partial class CampaignAutotest
    {
        int[] WhichForests => Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : new[]{report.seed};
        int[] WhichNights => Argument("-dhnights") is string only ? only.Split(',').Select(int.Parse).ToArray() : new[]{1,2,3,4,5,6};
        int lostNights,playedNights,foundNights,satNights;

        // Through to the evening of this day, money enough for every visit.
        IEnumerator ToNight(int night)
        {
            for(int i=0;i<9 && Day.CurrentDay<night;i++)
            {
                Money(CampaignRules.IsVisit(Day.CurrentDay) || CampaignRules.IsVisit(Day.CurrentDay+1) ? State.DueNow : 0);
                State.Use(State.Home.Socket("pay"),Me.gameObject);
                yield return Frames(3);
                if(Day.IsNight) Day.SkipToDawn(); else Day.ForceStartNight();
                yield return Frames(6);
            }
            Need($"day {night}",Day.CurrentDay==night,$"day {Day.CurrentDay}");
            if(CampaignRules.IsVisit(night)) Money(State.DueNow);
            guarded=true; // A bite counts, but nobody dies of it here.
            Body.Heal(2);
            State.TestLevel(CampaignState.Line,0);
            State.TestLevel(CampaignState.Wrecked,0);
            State.TestLevel(State.Home.Socket("door")+"/broken",0);
            for(int i=0;i<State.Scenery.Gates.Count;i++) State.TestLevel(CampaignState.GateId(i),0);
            State.TestLevel(CampaignState.PartsTin,9);
            State.TestTank(100);
            State.TestLevel(CampaignState.Power,1);
            Hunt.Fence();
            Day.SetPaused(false);
        }

        // The collector may just have taken the engine along.
        void HaveCurrent()
        {
            State.TestLevel(CampaignState.Hostage,0);
            State.TestLevel(CampaignState.Line,0);
            State.TestLevel(CampaignState.Power,1);
            Hunt.Fence();
        }

        void ShutHome()
        {
            var door=State.HomeDoor;
            if(door.opened) State.Use(door.id,Me.gameObject);
        }

        IEnumerable<Step> Acts()
        {
            Quick();
            foreach(int code in WhichForests)
            {
                yield return Must($"{code}: start",900,Enter(code));
                foreach(int n in WhichNights) yield return Do($"{code}: night {n}, nobody does anything",400,Undone(n));
                yield return Do($"{code}: leave",90,Leave());
            }
            yield return Do("what the nights cost",10,Sum("a piece or a heart was lost",()=>(lostNights,playedNights),.8f));
        }

        IEnumerator Sum(string what,Func<(int,int)> count,float share)
        {
            var (hit,all)=count();
            Check(what,all==0 || hit>=share*all-.01f,$"{hit} of {all} nights from night 2 on");
            yield break;
        }

        IEnumerator Undone(int night)
        {
            yield return ToNight(night);
            Inside();
            bool cart=night%2==0;
            if(cart) { State.TestBench(""); State.TestLoad("Loot_Television","Loot_Register","Loot_Pump","Loot_Register","Loot_Register","Loot_Register"); }
            else { State.TestLoad(); State.TestBench("Loot_Strongbox"); }
            yield return Frames(3);
            ShutHome();
            Day.ForceStartNight();
            yield return Frames(3);
            HaveCurrent();
            float t=0,span=Day.PhaseTimeRemaining;
            int act=0,hits=State.TestData.hits,acts=0,gates=0;
            string line="";
            while(Day.IsNight && t<span+5 && !Body.IsDead)
            {
                t+=Time.deltaTime;
                int now=(int)State.Level(CampaignState.Act);
                if(now!=act)
                {
                    if(now==1) acts++;
                    line+=FormattableString.Invariant($" {t:0}:{now}{(now==1 ? "g"+(int)State.Level(CampaignState.ActGate) : "")}");
                    act=now;
                }
                if((int)t%30==0 && (int)(t-Time.deltaTime)%30!=0) Note($"{t:0} s: {State.TestRaid}");
                yield return null;
            }
            for(int i=0;i<State.Scenery.Gates.Count;i++) if(State.On(CampaignState.GateId(i))) gates++;
            string took=State.Word(CampaignState.Took);
            int lost=State.TestData.hits-hits;
            Note($"night {night}: acts{line} | took '{took}' | bites {lost} | gates torn {gates} | fuel left {State.TestFuel:0} | line {State.On(CampaignState.Line)} bench {State.On(CampaignState.Wrecked)}");
            Measure($"night {night}: fuel used",100-State.TestFuel);
            Check($"night {night}: the cabin was visited",State.TestVisits>0 || lost>0,State.TestRaid);
            if(night>1) { playedNights++; if(took!="" || lost>0) lostNights++; }
            if(Body.IsDead) { yield return Frames(3); Day.SkipToDawn(); yield return Frames(8); }
        }

        // --- crouched in the forest ------------------------------------------------------------------------------

        IEnumerable<Step> Sitting()
        {
            Quick();
            foreach(int code in WhichForests)
            {
                yield return Must($"{code}: start",900,Enter(code));
                foreach(int n in WhichNights) yield return Do($"{code}: night {n}, crouched in the forest",400,Sits(n));
                yield return Do($"{code}: leave",90,Leave());
            }
            yield return Do("who sits still",10,Sum("he was found",()=>(foundNights,satNights),.7f));
        }

        IEnumerator Sits(int night)
        {
            yield return ToNight(night);
            State.TestLoad("Loot_Register","Loot_Register","Loot_Register");
            var home=State.Home.transform.position;
            for(int i=0;i<60;i++)
                if(State.Ground(home+Quaternion.Euler(0,night*77+i*37,0)*Vector3.forward*(110+i*2),out var floor) && CampaignState.Clear(floor,.9f) && !CampaignState.Steep(floor)) { Warp(floor); break; }
            Lamp(false);
            CampaignKeys.On=true;
            CampaignKeys.Hold(KeyCode.LeftControl);
            Day.ForceStartNight();
            float t=0,found=-1,near=999;
            int hits=State.TestData.hits;
            while(Day.IsNight && t<310 && !Body.IsDead && State.TestData.hits==hits)
            {
                t+=Time.deltaTime;
                foreach(var w in Hunt.Out)
                {
                    near=Mathf.Min(near,Vector3.Distance(w.transform.position,Me.transform.position));
                    if(found<0 && w.IsChasingPlayer) found=t;
                }
                yield return null;
            }
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Note(FormattableString.Invariant($"night {night}: seen after {found:0} s, bitten {State.TestData.hits>hits}, nearest {near:0.0} m, visits {State.TestVisits}, took '{State.Word(CampaignState.Took)}'"));
            if(night>1) { satNights++; if(found>=0) foundNights++; }
            if(Day.IsNight) Day.SkipToDawn();
            yield return Frames(8);
        }

        // --- every answer once ----------------------------------------------------------------------------------------

        IEnumerable<Step> Answers()
        {
            Quick();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("night 2",200,NightFor(2));
            yield return Do("a lamp in its eyes",200,LampHolds());
            yield return Do("the surge",200,SurgeThrows());
            yield return Do("a gate is mended",60,Mends(()=>Hunt.Fence(),CampaignState.GateId(0),CampaignState.GateId(0),6));
            yield return Do("the line is mended",60,Mends(()=>State.TestLevel(CampaignState.Power,0),CampaignState.Line,State.Home.Socket("generator"),6));
            yield return Do("the bench is mended",60,Mends(null,CampaignState.Wrecked,State.Home.Socket("sale"),20,3));
            yield return Do("the door is mended",60,Mends(null,State.Home.Socket("door")+"/broken",State.Home.Socket("door"),8));
            yield return Do("a shoulder against the door",300,Leans());
            yield return Do("one bite a night in the cabin",300,OneBite());
            yield return Do("two of us and nobody does anything",300,TwoThings());
            yield return Do("in the middle of an act: leave and come back",600,ComesBack());
            yield return Do("the rest of a night nobody sees",60,Unseen());
        }

        IEnumerator NightFor(int night)
        {
            yield return ToNight(night);
            Inside();
            Day.ForceStartNight();
            yield return Frames(3);
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
        }

        IEnumerator LampHolds()
        {
            guarded=true;
            State.TestAct(0);
            yield return Until("it comes to the wire",60,()=>(int)State.Level(CampaignState.Act)==2,()=>State.TestRaid);
            int gate=(int)State.Level(CampaignState.ActGate);
            var g=State.Scenery.Gates[gate];
            Warp(State.Scenery.Gates[gate].position-g.rotation*Vector3.forward*4);
            Lamp(true);
            float fuel=State.TestFuel,t=0;
            while(t<40 && (int)State.Level(CampaignState.ActGate)==gate && State.Level(CampaignState.Act)>0) { Aim(Hunt.Upright(null)); t+=Time.deltaTime; yield return null; }
            Check("it runs round to another gate",(int)State.Level(CampaignState.ActGate)!=gate,$"after {t:0} s, {State.TestRaid}, fuel {fuel-State.TestFuel:0.0}");
            Check("this gate still stands",!State.On(CampaignState.GateId(gate)));
            // Again at the next one: the third time in one act is enough.
            gate=(int)State.Level(CampaignState.ActGate);
            g=State.Scenery.Gates[gate];
            Warp(g.position-g.rotation*Vector3.forward*4);
            t=0;
            while(t<60 && State.Level(CampaignState.Act) is >0 and <3) { Aim(Hunt.Upright(null)); t+=Time.deltaTime; yield return null; }
            Check("the third refusal ends the act",State.Level(CampaignState.Act)==0 && !State.On(CampaignState.GateId(gate)),$"after {t:0} s, {State.TestRaid}");
            Lamp(false);
        }

        IEnumerator Press(WorldDevice thing,float seconds)
        {
            Need("he gets to it",Reach(thing,out var spot)>0,thing.id);
            Warp(spot.foot);
            Look(spot.aim);
            yield return Frames(3);
            var seen=Focus() as WorldDevice;
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            bool works=false;
            for(float t=0;t<seconds;t+=Time.deltaTime) { Look(spot.aim); yield return null; works|=CampaignToil.On; }
            Check("his hands are at work",works,$"before him {(seen ? seen.id : "nothing")}: {(seen ? State.Prompt(seen) : "")}");
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            yield return Frames(3);
        }

        // The next act as it would come by itself: the wolf has nothing else on its mind.
        IEnumerator NextAct(int gate)
        {
            yield return Until("the wolf is free again",90,()=>State.Level(CampaignState.Act)>0 || Hunt.Upright(null).Idles,()=>State.TestRaid);
            if(State.Level(CampaignState.Act)==0) State.TestAct(gate);
        }

        IEnumerator SurgeThrows()
        {
            Inside();
            yield return NextAct(-1);
            yield return Until("it is at the wire",60,()=>State.Level(CampaignState.Act)>=2,()=>State.TestRaid);
            float before=State.TestFuel;
            yield return Press(Device(State.Home.Socket("generator")),3.4f);
            Check("the surge is spent",State.On(CampaignState.Surged),State.TestRaid);
            Check("the act is over",State.Level(CampaignState.Act)==0,State.TestRaid);
            Check("it cost ten",before-State.TestFuel is >=10 and <17,$"{before-State.TestFuel:0.0}");
            Check("the engine runs on",State.Powered);
        }

        IEnumerator Mends(Action also,string level,string id,float seconds,int parts=1)
        {
            State.TestLevel(level,1);
            also?.Invoke();
            State.TestLevel(CampaignState.PartsTin,parts+1);
            yield return Frames(3);
            yield return Press(Device(id),seconds+.6f);
            Check("it is whole",!State.On(level),level);
            Same("parts left",State.Parts,1);
        }

        IEnumerator Leans()
        {
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            Inside();
            ShutHome();
            State.TestLoad();
            State.TestBench("Loot_Register");
            yield return Frames(3);
            yield return NextAct(-1);
            Check("the door is shut and nobody is in",!State.HomeDoor.opened && !Hunt.Out.Any(w=>State.Indoors(w.transform.position)),State.TestRaid);
            yield return Until("it is at the door",90,()=>State.DoorUnderAttack,()=>State.TestRaid);

            Need("the door can be reached",Reach(State.HomeDoor,out var spot)>0);
            Warp(State.HomeDoor.ClosedAt+State.HomeDoor.Inward*1.1f);
            yield return Frames(2);
            Look(State.HomeDoor.ClosedAt+Vector3.up*1.2f);
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            float t=0;
            bool leaned=false,hands=false;
            while(t<60 && !State.HomeDoor.opened && State.DoorUnderAttack) { t+=Time.deltaTime; leaned|=State.Leaning; hands|=CampaignLabor.Now==Labor.Door; Look(State.HomeDoor.ClosedAt+Vector3.up*1.2f); yield return null; }
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Check("he leans on it",leaned);
            Check("his hands are on the leaf",hands);
            Check("it lasts longer",t is >26 and <40,$"{t:0.0} s, breath left {Me.StaminaNormalized:0.00}, {State.TestRaid}");
            yield return Until("the act ends",60,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
        }

        // In a first campaign: bitten once in there, then the things. He stands in the open, upright, in the middle of the room.
        IEnumerator OneBite()
        {
            State.TestTier(1);
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            State.TestLoad();
            State.TestBench("Loot_Register");
            Body.Heal(2);
            Inside();
            int hits=State.TestData.hits;
            yield return NextAct(-1);
            yield return Until("it bites him",120,()=>State.TestData.hits>hits,()=>State.TestRaid);
            Check("he is spared from now on",Hunt.Spares(Body));
            Body.Heal(2);
            yield return Until("the act ends",60,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
            Inside();
            yield return NextAct(-1);
            yield return Until("it takes the register",120,()=>State.Word(CampaignState.OnBench)=="",()=>State.TestRaid);
            Same("no second bite",State.TestData.hits,hits+1);
            yield return Until("it gets away with it",90,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
            Check("and it is written down",State.Word(CampaignState.Took).Contains("Loot_Register"),State.Word(CampaignState.Took));
        }

        // A friend costs one thing more, and what lies on the bench gets a crack.
        IEnumerator TwoThings()
        {
            State.TestFriends=1;
            State.TestLoad("Loot_Register");
            State.TestBench("Loot_Television");
            string before=State.Word(CampaignState.Took);
            Inside();
            yield return NextAct(-1);
            yield return Until("the register is gone",120,()=>State.CargoCount==0,()=>State.TestRaid);
            yield return Until("the television has a crack",120,()=>State.Word(CampaignState.OnBench).Contains("|"),()=>State.TestRaid);
            CampaignRules.Unpack(int.Parse(State.Word(CampaignState.OnBench).Split('|')[1]),out _,out _,out int cracks);
            Same("one crack",cracks,1);
            yield return Until("the act ends",90,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
            Same("one thing is gone",State.Word(CampaignState.Took).Split(';',StringSplitOptions.RemoveEmptyEntries).Length-before.Split(';',StringSplitOptions.RemoveEmptyEntries).Length,1);
            State.TestFriends=0;
        }

        IEnumerator ComesBack()
        {
            State.TestLevel(State.Home.Socket("door")+"/broken",0);
            HaveCurrent();
            State.TestTank(80);
            Inside();
            ShutHome();
            yield return NextAct(0);
            State.Tear(1);
            yield return Until("it is at the wire",60,()=>(int)State.Level(CampaignState.Act)==2,()=>State.TestRaid);
            int visits=State.TestVisits;
            yield return Leave();
            yield return Enter(report.seed,false);
            Same("the act goes on",(int)State.Level(CampaignState.Act),2);
            Check("the torn gate is still torn",State.On(CampaignState.GateId(1)));
            Same("the visits are counted on",State.TestVisits,visits);
            Day.SetPaused(true);
            yield return Until("and it goes on to the gate",90,()=>State.Level(CampaignState.Act)>2,()=>State.TestRaid);
        }

        IEnumerator Unseen()
        {
            State.TestLoad("Loot_Register","Loot_Television");
            State.Hot(CampaignRules.LoudCalls+1);  // one more act, however many there have been
            var gone=State.PlayOutNight();
            Check("something is gone",gone.Count>0,string.Join(",",gone));
            Same("no act is left",(int)State.Level(CampaignState.Act),0);
            yield return Frames(3);
        }
    }
}
