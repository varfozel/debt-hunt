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
        internal void TestStray(bool may) { if(may) { begun=Mathf.Min(begun,planned-1); mains=Mathf.Max(1,mains); breath=0; rest=300; } else breath=60; }
        internal (int planned,int begun,int mains,int extras,float rest,float breath) TestPlan
        { get => (planned,begun,mains,extras,rest,breath); set => (planned,begun,mains,extras,rest,breath)=value; }
        internal void TestRages() { Rages(); }
        internal string TestSmashed { get => Word(Smashed); set => SetWord(Smashed,value); }
        internal string TestHours { get { var all=new string[main]; for(int k=0;k<main;k++) all[k]=Hour(k,FedTonight).ToString("0"); return string.Join(" ",all); } }
        internal void TestTier(int tier) { data.tier=tier; bittenAtHome.Clear(); foreach(var p in players.Values) SetLevel(BiteId(p)+AtHomeToo,0); }
        // As if every act of tonight were over.
        internal void TestQuiet() { foreach(var r in raids) if(r.phase!=Idle) Finish(r,false); begun=planned; visits=Mathf.Max(1,visits); }
        // And as if somebody had hung the door again.
        internal void TestRepose() { TestQuiet(); if(HomeDoor is WorldDevice door && door.opened) { SetLevel(door.id+"/broken",0); Set(door,true); } }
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
            var hours=new NightHours(this);
            int act=0,hits=State.TestData.hits,acts=0,gates=0;
            string line="";
            while(Day.IsNight && t<span+5 && !Body.IsDead)
            {
                t+=Time.deltaTime;
                hours.Watch();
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
            hours.Tell(night,Body.IsDead);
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
            yield return Do("no open sleeve",1500,Sleeves());
            if(Environment.GetEnvironmentVariable("DH_ONLY")=="arms") yield break;
            yield return Do("the floor is empty again",10,Swept());
            yield return Do("the open leaf",60,LeafAside_());
            yield return Do("the floor before the bench",60,BeforeBench_());
            yield return Must("night 2",200,NightFor(2));
            yield return Do("a lamp in its eyes",200,LampHolds());
            yield return Do("the surge",200,SurgeThrows());
            yield return Do("a gate is mended",60,Mends(()=>Hunt.Fence(),CampaignState.GateId(0),CampaignState.GateId(0),6));
            yield return Do("the line is mended",60,Mends(()=>State.TestLevel(CampaignState.Power,0),CampaignState.Line,State.Home.Socket("generator"),6));
            yield return Do("the bench is mended",60,Mends(null,CampaignState.Wrecked,State.Home.Socket("sale"),20,3));
            yield return Do("the door is mended",60,Mends(null,State.Home.Socket("door")+"/broken",State.Home.Socket("door"),8));
            yield return Do("the door holds nobody",60,NeverHolds());
            yield return Do("a shoulder against the door",300,Leans());
            yield return Do("one bite a night in the cabin",300,OneBite());
            yield return Do("two of us and nobody does anything",300,TwoThings());
            yield return Do("a torn gate and a hammer",400,FollowsNoise());
            yield return Do("what friends do not defend breaks",60,Shatters());
            yield return Do("in the middle of an act: leave and come back",600,ComesBack());
            yield return Do("the rest of a night nobody sees",60,Unseen());
        }

        // The things for the sleeves still lie about, and the wolf would take those instead of what a step has laid out for it.
        IEnumerator Swept()
        {
            EmptyPockets();
            State.TestLoad();
            State.TestBench("");
            foreach(var item in LootItem.All.Where(i=>i && !i.IsInInventory && CampaignRules.Heavy(i.Prefab) && State.Fenced(i.transform.position)).ToArray()) item.OnSold();
            yield return Frames(4);
            Check("nothing heavy lies about",!State.Best(out string word,out _,out _),word);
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

        // Driven off by the lamp it goes to another gate, and that one gets its touch and its seconds, too.
        IEnumerator QuietRunsRound()
        {
            HaveCurrent();
            State.TestQuietOne();
            int Step()=>(int)State.Level(CampaignState.Act2);
            int At()=>(int)State.Level(CampaignState.Act2Gate);
            yield return Until("the quiet one is at the wire",90,()=>Step()==2,()=>State.TestRaid);
            int first=At();
            var g=State.Scenery.Gates[first];
            Warp(g.position-g.rotation*Vector3.forward*4);
            // It has touched the wire once before the light drives it away.
            float fuel=State.TestFuel,t=0;
            while(t<14 && Step()==2 && State.TestFuel>fuel-2) { t+=Time.deltaTime; yield return null; }
            Note(FormattableString.Invariant($"touched after {t:0.0} s, fuel {fuel-State.TestFuel:0.0}"));
            Lamp(true);
            for(t=0;t<60 && At()==first && Step() is 1 or 2;t+=Time.deltaTime) { Aim(Hunt.Upright(null)); yield return null; }
            Lamp(false);
            Check("it runs round to a second gate",At()!=first && Step() is 1 or 2,$"after {t:0} s, {State.TestRaid}");
            for(t=0;t<60 && Step()==1;t+=Time.deltaTime) yield return null;
            fuel=State.TestFuel;
            float came=Time.time;
            yield return new WaitForSecondsRealtime(.6f);
            Check("he is told of the second gate",CampaignState.Speaks_(State.Aim.text+" "+State.Aim.more+" "+string.Join(" ",CampaignHud.TestLines),State.GateName(At())),State.Aim.text);
            while(Time.time-came<60 && Step()==2) yield return null;
            t=Time.time-came;
            Check("the second gate holds as long as a first one",t>=CampaignRules.QuietTouch-CampaignRules.TouchFirst+CampaignRules.TearAfter-1.5f && Step()==3,FormattableString.Invariant($"{t:0.0} s from the wire to the gate, fuel {fuel-State.TestFuel:0.0}, {State.TestRaid}"));
            State.TestQuiet();
            for(int i=0;i<State.Scenery.Gates.Count;i++) State.TestLevel(CampaignState.GateId(i),0);
            Hunt.Fence();
            foreach(var w in Hunt.Out.ToArray()) w.Release();
            yield return Frames(3);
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
            yield return Until("the wolf is free again",90,()=>State.Level(CampaignState.Act)>0 || Hunt.Upright(null) is WerewolfAI w && w.Idles,()=>State.TestRaid);
            // It may just be after somebody or on its way home. Then once more, until the act has really begun.
            for(int i=0;i<40 && State.Level(CampaignState.Act)==0;i++) { State.TestAct(gate); if(State.Level(CampaignState.Act)==0) yield return Wait(1); }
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

        // The corner between the open leaf and the wall was a trap, and so was the leaf that fell shut on somebody.
        IEnumerator NeverHolds()
        {
            var door=State.HomeDoor;
            State.TestQuiet();
            foreach(var w in Hunt.Out.ToArray()) w.Release();
            State.TestLoad();
            if(State.On(door.id+"/broken")) State.TestLevel(door.id+"/broken",0);
            if(!door.opened) State.Use(door.id,Me.gameObject);
            yield return Wait(1.5f);
            Vector3 foot=door.ClosedAt,inside=door.Inward,right=Vector3.Cross(Vector3.up,inside),leaf=door.GetComponent<Collider>().bounds.center;
            leaf.y=foot.y;
            Need("the door stands open",door.opened,leaf-foot);

            // It lies along the wall. Whoever stands in the wood when it opens gets out into the room.
            Warp(leaf+inside*.2f);
            yield return Frames(2);
            yield return Strides(leaf+inside*3,1.2f);
            Check("out of the open leaf",Vector3.Dot(Feet-leaf,inside)>.8f,FormattableString.Invariant($"{Vector3.Dot(Feet-leaf,inside):0.00} m from the leaf"));

            Warp(foot);
            yield return Frames(2);
            State.Use(door.id,Me.gameObject);
            yield return Wait(1.2f);
            Check("it falls shut on him",!door.opened);
            yield return Strides(foot+inside*4,1);
            Check("and does not hold him",Vector3.Dot(Feet-foot,inside)>.8f,FormattableString.Invariant($"{Vector3.Dot(Feet-foot,inside):0.00} m inside"));
            yield return Strides(foot-inside*4,1.6f);
            Check("shut, it lets nobody through",Vector3.Dot(Feet-foot,inside)>.2f,FormattableString.Invariant($"{Vector3.Dot(Feet-foot,inside):0.00} m inside"));
        }
        IEnumerator Strides(Vector3 to,float seconds)
        {
            CampaignKeys.On=true;
            for(float t=0;t<seconds;t+=Time.deltaTime) { Look(to+Vector3.up*1.6f); CampaignKeys.Stick=Vector2.up; yield return null; }
            CampaignKeys.Rest();
            CampaignKeys.On=false;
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
            // And his arms are no safe place either.
            Inside();
            EmptyPockets();
            var tv=State.TestGive("Loot_Television",Me.transform.position+Me.transform.forward*.8f);
            tv.mended=CampaignRules.Pack(CampaignRules.Whole,0,0);
            yield return Frames(3);
            tv.Interact(Me.gameObject);
            yield return Wait(.3f);
            Need("the television is in his arms",Bag.Carried is LootItem held && held.Prefab=="Loot_Television",Bag.Carried ? Bag.Carried.name : "nothing");
            int hearts=Body.CurrentHearts;
            hits=State.TestData.hits;
            yield return NextAct(-1);
            yield return Until("it knocks it out of his arms",120,()=>!Bag.Carried,()=>State.TestRaid);
            yield return Until("and takes it",60,()=>State.Word(CampaignState.Took).Contains("Loot_Television"),()=>State.TestRaid);
            Check("without a heart",State.TestData.hits==hits && Body.CurrentHearts==hearts,$"{hearts} -> {Body.CurrentHearts}");
            yield return Until("it is gone with it",90,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
        }

        // Between two acts, a torn gate and a hammer: it comes in, takes what it has heard and goes. Right after an act it stays outside.
        IEnumerator FollowsNoise()
        {
            HaveCurrent();
            var plan=State.TestPlan;
            State.TestQuiet();
            State.TestLoad("Loot_Television");
            State.TestBench("Loot_Register");
            State.TestLevel(CampaignState.GateId(0),1);
            Hunt.Fence();
            Inside();
            yield return Until("the wolf has nothing to do",90,()=>Hunt.Upright(null) is WerewolfAI w && w.Idles,()=>State.TestRaid);
            var wolf=Hunt.Upright(null);
            var bench=State.Scenery.BenchTop;
            State.TestStray(false);
            wolf.Appear(Hunt.Front(0));
            wolf.Told(bench);
            Check("soon after an act it only listens",!wolf.Seeks(out var at) || !State.Fenced(at),$"{at}");
            float t=Time.time;
            while(Time.time<t+12) { Check_(!State.Fenced(wolf.transform.position),"it stays outside"); yield return null; }
            int acts=State.TestVisits;
            State.TestStray(true);
            wolf.Told(bench);
            string said="",told="";
            bool Told() { said=State.Aim.text ?? ""; if(said.StartsWith("It is inside")) told=said; return true; }
            yield return Until("it is inside",90,()=>{ if(State.Level(CampaignState.Act)==0) wolf.Told(bench); return State.Level(CampaignState.Act)==5; },()=>State.TestRaid);
            Quick(0); // The goal is chosen four times in a second of the clock on the wall.
            yield return Until("it takes what it has heard",60,()=>Told() && State.Word(CampaignState.OnBench)=="",()=>State.TestRaid);
            for(int i=0;i<20 && told=="" && State.Level(CampaignState.Act)>0;i++) { Told(); yield return null; }
            Quick();
            Check("the screen says so",told!="",said);
            Same("the television stays",State.CargoCount,1);
            Same("one act",State.TestVisits,acts+1);
            yield return Until("the act ends",90,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
            for(int i=0;i<State.Scenery.Gates.Count;i++) State.TestLevel(CampaignState.GateId(i),0);
            Hunt.Fence();
            State.TestPlan=plan;
        }
        bool wrong_;
        void Check_(bool fine,string what) { if(!fine && !wrong_) Check(what,false,State.TestRaid); wrong_|=!fine; }

        // A friend costs one thing more.
        IEnumerator TwoThings()
        {
            State.TestFriends=1;
            State.TestLoad("Loot_Register");
            State.TestBench("Loot_Television");
            string before=State.Word(CampaignState.Took);
            Inside();
            yield return NextAct(-1);
            yield return Until("the register is gone",120,()=>State.CargoCount==0,()=>State.TestRaid);
            yield return Until("it comes back for the television",120,()=>State.Word(CampaignState.OnBench)=="",()=>State.TestRaid);
            yield return Until("the act ends",90,()=>State.Level(CampaignState.Act)==0,()=>State.TestRaid);
            Same("two things are gone",State.Word(CampaignState.Took).Split(';',StringSplitOptions.RemoveEmptyEntries).Length-before.Split(';',StringSplitOptions.RemoveEmptyEntries).Length,2);
            State.TestFriends=0;
        }

        IEnumerator Shatters()
        {
            string whole="|"+CampaignRules.Pack(CampaignRules.Whole,0,0),kept=State.TestSmashed;
            int Cracks(string word) { CampaignState.Loaded(word,out int state); CampaignRules.Unpack(state,out _,out _,out int n); return n; }
            string Floor() => string.Join(";",LootItem.All.Where(i=>i && !i.IsInInventory && i.Prefab=="Loot_Register" && i.mended!=0 && State.Indoors(i.transform.position)).Select(i=>i.Prefab+"|"+i.mended));
            State.TestLoad();
            State.TestSmashed="";
            State.TestBench("Loot_Television"+whole);
            var piece=State.Put("Loot_Register"+whole,Inside_());
            yield return Frames(4);
            Need("a mended register stands in the cabin",piece && State.Indoors(piece.transform.position),Floor());
            State.TestFriends=0;
            State.TestRages();
            Check("alone nothing breaks",State.TestSmashed=="" && Cracks(State.Word(CampaignState.OnBench))==0,State.TestSmashed);
            State.TestFriends=1;
            State.TestRages();
            yield return Frames(4);
            Same("one friend, one crack",Cracks(State.Word(CampaignState.OnBench))+Floor().Split(';').Sum(w=>w=="" ? 0 : Cracks(w)),1);
            Check("the morning tells it",State.MorningText().Contains("broke the "),State.MorningText());
            for(int i=0;i<3;i++) { State.TestRages(); yield return Frames(4); }
            Check("two cracks are the end of both",State.Word(CampaignState.OnBench)=="" && Floor()=="",State.Word(CampaignState.OnBench)+" / "+Floor()+" / "+State.TestSmashed);
            State.TestFriends=0;
            State.TestSmashed=kept;
        }
        Vector3 Inside_() => State.HomeDoor.ClosedAt+State.HomeDoor.Inward*2.6f+Vector3.up*.3f;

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
