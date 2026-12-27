using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace DebtHunt.World
{
    // The rest of a night: it is gone for tonight, and whoever has nothing left to do sleeps until dawn. Alone in "rest", for two in the
    // chapters "rest" and "awake" of "net".
    internal sealed partial class CampaignAutotest
    {
        const string TilDawn="[E] Lie down until dawn",OutThere="Not while it is still out there";
        static readonly FieldInfo cardUntil=typeof(CampaignHud).GetField("morningUntil",BindingFlags.NonPublic|BindingFlags.Instance);

        IEnumerable<Step> RestOfNight()
        {
            Quick();
            yield return Must("start",900,Enter(report.seed));
            yield return Do("night 1: first the relic, then the bench, then the bunk",300,GoesToBed());
            yield return Do("night 2: not before it is gone",300,NotYet(2));
            yield return Do("the hours run",120,NightHoursRun());
            yield return Do("whatever happens wakes him",400,Wakes());
            yield return Do("saved and loaded in his sleep",900,RestLoaded());
            yield return Do("until dawn",200,UntilDawn());
            yield return Do("night 3: loud work calls it back",300,CalledBack());
            foreach(int n in new[]{3,4}) yield return Do($"night {n}: gone means gone",900,GoneMeansGone(n));
            yield return Do("what is loud",300,WhatIsLoud());
            yield return Do("night 6: nobody sleeps",300,LastNight());
            yield return Do("leave",120,Leave());
        }

        IEnumerator BedAsk(string what,string expected)
        {
            yield return Wait(.2f);
            Same(what,Ask(Bunk),expected);
        }

        // As if its last act was over. The rest is what the night does by itself.
        IEnumerator GoesAway()
        {
            Roused();
            State.TestQuiet();
            // The night's own knock and its radio come when the test calls them, not by chance.
            talking.SetValue(State,float.PositiveInfinity);
            knocking.SetValue(State,float.PositiveInfinity);
            yield return Until("it is gone for tonight",70,()=>State.On(CampaignState.GoneTonight),Whereabouts);
            yield return Frames(3);
        }

        IEnumerator Darkens(int night)
        {
            yield return ToNight(night);
            Day.SetPaused(false);
            if(night==CampaignRules.Nights) { Money(0); Need("the debt is still open",Bank.CurrentRunState==GameManager.RunState.Playing,Bank.CurrentRunState); }
            Day.ForceStartNight();
            yield return Frames(6);
            FenceOn();
            EmptyPockets();
            Bare();
            ShutHome();
            Unbitten();
        }

        IEnumerator GoesToBed()
        {
            yield return Darkens(1);
            Body.Heal(3);
            yield return GoesAway();
            Slow();                                                     // goals are chosen by the real clock
            yield return Rest(2);
            var relic=LootItem.All.FirstOrDefault(i=>i && !i.IsInInventory && Named(i,"Loot_SwampArtifact"));
            if(relic) yield return Soon("first the walk to the relic",10,()=>State.Aim.id=="relic",()=>$"{State.Aim.id} {State.Aim.text}, {Flat(relic.transform.position,State.Home.transform.position):0} m away, {Day.PhaseTimeRemaining:0} s left");
            else Check("a relic glows in the first night",false,"none");
            crumbles.Invoke(State,null);
            yield return Frames(3);
            State.TestLevel(CampaignState.PartsTin,9);
            State.TestLevel(CampaignState.MachineId(CampaignRules.CraftOf("Loot_Register")),1);
            State.TestBench("Loot_Register");
            yield return Soon("then what can be mended",10,()=>State.Aim.id=="mend",()=>State.Aim.id+" "+State.Aim.text);
            State.TestTank(0);
            State.TestLevel(CampaignState.Power,0);
            Money(0);
            yield return Soon("without fuel only the bunk is left",10,()=>State.Aim.id=="sleep",()=>State.Aim.id+" "+State.Aim.text);
            Same("the goal",State.Aim.text,"Lie down until dawn");
            Check("it points at the bunk",State.Aim.at is Vector3 at && Flat(at,Device(Bunk).transform.position)<1.5f);
            State.TestBench("");
            FenceOn();
            yield return Rest(3);
            Same("and when everything is mended",State.Aim.id,"sleep");
            Quick();
        }

        IEnumerator NotYet(int night)
        {
            yield return Darkens(night);
            Check("it is not gone yet",!State.On(CampaignState.GoneTonight));
            yield return BedAsk("the bunk says why",OutThere);
            int since=said.Count;
            Use(Bunk);
            yield return Frames(3);
            Check("he does not lie down before the last act",Up);
            Spoke("he is told why",since,OutThere);
            yield return GoesAway();
            yield return BedAsk("now it offers the bed",TilDawn);
        }

        IEnumerator NightHoursRun()
        {
            guarded=false;
            Body.Heal(3);
            Body.TakeDamage(1);
            State.TestLevel(CampaignState.BiteId(Body),1);
            int hearts=Body.CurrentHearts;
            float awake=0,burns=0,runs=0,burnt=0;
            yield return Tempo(4,(a,b)=>{ awake=a; burns=b; });
            Around("awake the hours walk",awake,1,.08);
            yield return LiesDown();
            yield return BedAsk("and may get up","[E] Get up");
            yield return Tempo(3,(a,b)=>{ runs=a; burnt=b; });
            Around("asleep they run",runs,9,.7);
            Around("an hour costs as much fuel as ever",burnt,burns,Mathf.Max(.03f,burns*.15f));
            Same("sleep heals nothing",Body.CurrentHearts,hearts);
            Check("and stops no bleeding",State.Bleeding(Body));
            State.TestTank(.4f);
            yield return Until("the generator dies",10,()=>!State.On(CampaignState.Power));
            yield return Wait(.5f);
            Check("he sleeps on without it",State.Lies(Me) && State.Dozing,said.Count>0 ? said[^1] : "");
            State.Use(Bunk,Me.gameObject);
            yield return Frames(3);
            Check("E gets him up",Up);
            Unbitten();
            guarded=true;
            Body.Heal(3);
            FenceOn();
            ShutHome();
        }

        // He sleeps, this happens, and he is awake.
        IEnumerator WokenBy(string what,Action happens,Func<bool> over,string told)
        {
            yield return LiesDown("he lies down, and then "+what);
            yield return Wait(.6f);
            if(!State.Lies(Me)) { Check(what+": nothing else has woken him",false,said[^1]); yield break; }
            int since=said.Count;
            happens();
            float t=0;
            while(!Up && t<3) { yield return null; t+=Time.deltaTime; }
            Check(what+" wakes him",Up,$"after {t:0.00} s, {string.Join(" | ",said.Skip(since))}");
            if(told!=null) Spoke("he is told why",since,told);
            yield return EyesBack();
            foreach(var w in Hunt.Out) if(State.Fenced(w.transform.position)) w.Appear(Hunt.Lair);   // it does not find the way out by itself here
            if(over!=null) yield return Until("it is over",30,over);
            yield return Until("he may lie down again",20,()=>Ask(Bunk)==TilDawn,()=>Ask(Bunk));
        }

        IEnumerator Wakes()
        {
            var den=Hunt.Lair;
            void Away() { foreach(var w in Hunt.Out) w.Appear(den); }
            Inside();
            yield return WokenBy("a step",()=>Warp(Doorstep()),null,null);
            ShutHome();
            Away();
            yield return WokenBy("the radio",()=>talking.SetValue(State,0f),null,"radio");
            Away();
            knocking.SetValue(State,0f);
            yield return Wait(3);
            Check("who is gone does not knock",!State.TestKnocked);
            knocking.SetValue(State,float.PositiveInfinity);
            yield return WokenBy("a leap at the wire",()=>State.Zapped(State.Scenery.Gates[0].position),null,"wire");
            var wolf=Hunt.Out.First();
            yield return WokenBy("the wolf in the yard",()=>wolf.Appear(Hunt.Yard(0)),null,"inside the fence");
        }

        IEnumerator RestLoaded()
        {
            if(!State.On(CampaignState.GoneTonight)) yield return GoesAway();
            Unbitten();
            yield return LiesDown();
            yield return Wait(.5f);
            float left=Day.PhaseTimeRemaining;
            yield return Again("asleep by night");
            Check("it is still the same night",Day.IsNight && Day.CurrentDay==2,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Around("and as late as it was",Day.PhaseTimeRemaining,left,6);
            Check("nobody lies there after loading",Up);
            yield return Until("it stays gone",10,()=>State.On(CampaignState.GoneTonight));
            yield return Until("he may lie down again",20,()=>Ask(Bunk)==TilDawn,()=>Ask(Bunk));
        }

        IEnumerator UntilDawn()
        {
            float left=Day.PhaseTimeRemaining,slept=0;
            int day=Day.CurrentDay,downs=0;
            Day.SetPaused(false);
            yield return SleepThrough(true,200,(t,n)=>{ slept=t; downs=n; });
            yield return Frames(3);
            Need("it is dawn",!Day.IsNight && Day.CurrentDay==day+1,$"day {Day.CurrentDay}, night {Day.IsNight}");
            Check("the hours ran",slept<left*.4f+6,$"{left:0} s of night took {slept:0} s, lay down {downs} times");
            Check("dawn wakes him",Up);
            var hud=FindFirstObjectByType<CampaignHud>();
            if(cardUntil!=null && hud) yield return Until("the card of the morning comes",12,()=>(float)cardUntil.GetValue(hud)>Time.time);
            else Check("the card can be read",false,"no such field",false);
        }

        IEnumerator CalledBack()
        {
            yield return NotYet(3);
            yield return LiesDown();
            yield return Wait(.5f);
            State.Hot(2);
            yield return Frames(3);
            Check("when it comes back he is awake",Up && !State.On(CampaignState.GoneTonight));
            yield return BedAsk("and the bunk is shut again",OutThere);
        }

        // --- gone, or called back ---------------------------------------------------------------------------------------------------------

        // How far the nearest wolf is from the fence.
        float FromFence => Hunt.Out.Select(w=>Flat(w.transform.position,State.Home.transform.position)-State.Scenery.Ring).DefaultIfEmpty(999).Min();
        string Whereabouts() => string.Join(", ",Hunt.Out.Select(w=>$"{w.CurrentState} {Flat(w.transform.position,State.Home.transform.position)-State.Scenery.Ring:0} m from the fence"));

        // Seconds at the bench as the hands of a player report them. The piece is changed before it is finished.
        IEnumerator BenchWork(float seconds,bool hot,Func<bool> until=null)
        {
            string word="Loot_Register";
            State.TestLevel(CampaignState.MachineId(CampaignRules.CraftOf(word)),1);
            State.TestLevel(CampaignState.PartsTin,9);
            State.TestBench(word);
            yield return Frames(2);
            Near(State.Home.Socket("sale"));
            int laid=1;
            for(float t=0;t<seconds && (until==null || !until());t+=Time.deltaTime)
            {
                var parts=State.Word(CampaignState.OnBench).Split('|');
                CampaignRules.Unpack(parts.Length>1 ? int.Parse(parts[1]) : 0,out int done,out _,out _);
                if(done>80) { State.TestBench(word); State.TestLevel(CampaignState.PartsTin,9); laid++; }
                State.Toil(hot ? 0 : Time.deltaTime*.5f,hot ? 0 : Time.deltaTime*.5f,hot ? Time.deltaTime : 0,hot ? 90 : 40,false,false);
                yield return null;
            }
            State.Toil(0,0,0,0,false,true);
            Check("he has worked at the bench",State.Word(CampaignState.OnBench).Contains('|'),State.Word(CampaignState.OnBench)+$", {laid} pieces");
        }

        IEnumerator GoneMeansGone(int night)
        {
            if(Day.CurrentDay==night && Day.IsNight) { Day.SkipToDawn(); yield return Frames(6); night=Day.CurrentDay; }
            yield return Darkens(night);
            Breathing=Me.MaxStamina;
            State.TestQuiet();
            foreach(var w in Hunt.Out) w.Appear(Hunt.Front(0,12));                 // as if its last act had just ended here
            talking.SetValue(State,float.PositiveInfinity);
            int since=said.Count;
            yield return Until("it goes, and only then it is said to be gone",90,()=>State.On(CampaignState.GoneTonight),Whereabouts);
            Spoke("the sentence",since,"gone for tonight");
            Check("no wolf is near when it is said",FromFence>=60,Whereabouts());
            float least=999;
            bool stays=true;
            void Watch() { least=Mathf.Min(least,FromFence); stays&=State.On(CampaignState.GoneTonight); }
            float end=Time.time+60;
            yield return BenchWork(40,false,()=>{ Watch(); return false; });
            State.TestBench("");
            // The small noises of a home: the door, the engine, a thing put down.
            for(int i=0;Time.time<end;i++)
            {
                if(i%3==0) State.Use(State.HomeDoor.id,Near(State.HomeDoor.id));
                else if(i%3==1) State.Use(State.Home.Socket("generator"),Near(State.Home.Socket("generator")));
                else NoiseSystem.EmitNoise(Feet,26,"Thrown");
                for(float t=0;t<2;t+=Time.deltaTime) { Watch(); yield return null; }
            }
            Check("a minute of cool work and small noises: still gone",stays,said[^1]);
            Check("and no wolf has come nearer than 60 m to the fence",least>=60,$"{least:0} m");
            FenceOn();
            ShutHome();
            Note($"{Day.PhaseTimeRemaining:0} s are left of the night");
            since=said.Count;
            int visits=State.TestVisits;
            float from=Time.time;
            yield return BenchWork(6,true,()=>!State.On(CampaignState.GoneTonight));
            Check("hot work calls it back within three seconds",!State.On(CampaignState.GoneTonight) && Time.time-from<3.2f,$"{Time.time-from:0.0} s");
            Spoke("and the screen says so",since,"Your work has called it back");
            Slow();
            yield return Rest(1);
            Check("the goal is that of a night with a wolf",State.Aim.id!="sleep" && State.Aim.text!="It is gone for tonight",State.Aim.id+" "+State.Aim.text);
            Quick();
            State.TestBench("");
            yield return Until("the visit comes",60,()=>State.Level(CampaignState.Act)>0,Whereabouts);
            yield return Until("and it is gone again",Mathf.Max(5,Day.PhaseTimeRemaining-3),()=>State.On(CampaignState.GoneTonight),()=>State.TestRaid);
            Same("visits after one call",State.TestVisits-visits,1);
            if(Day.PhaseTimeRemaining<50 || !State.On(CampaignState.GoneTonight)) { Note($"{Day.PhaseTimeRemaining:0} s left, too late for the walk"); yield break; }
            since=said.Count;
            Warp(OutsideFence());
            yield return Wait(1);
            Check("whoever leaves the fence calls it back",!State.On(CampaignState.GoneTonight));
            Spoke("and is told so",since,"left the fence");
            Inside();
        }

        // Every noise by itself: which ones call it back, and in which words.
        IEnumerator WhatIsLoud()
        {
            if(!Day.IsNight) { Day.SetPaused(false); Day.ForceStartNight(); yield return Frames(6); }
            Inside();
            State.TestQuiet();
            foreach(var (tag,radius,words) in new[]
            {
                ("Door",7f,""),("Thrown",26f,""),("Repair",CampaignRules.BenchLoud,""),("GeneratorHum",40f,""),("Search",10f,""),("Voice",30f,""),
                ("HuntingWeapon",60f,"Your shot"),("Engine",600f,"The engine"),("Bell",300f,"The bell"),("Search",26f,"Breaking wood"),("Repair",CampaignRules.BenchCrack,"Your work")
            })
            {
                State.TestQuiet();
                State.TestLevel(CampaignState.GoneTonight,1);
                int since=said.Count;
                NoiseSystem.EmitNoise(Feet,radius,tag);
                Check($"{tag} {radius:0} m "+(words.Length>0 ? "calls it back" : "does not"),State.On(CampaignState.GoneTonight)==(words.Length==0));
                if(words.Length>0) Spoke("in these words",since,words+" has called it back");
            }
            State.TestQuiet();
        }

        IEnumerator LastNight()
        {
            // ToNight would pay for day 7, too, and then there is no sixth night to be lived through.
            yield return ToNight(5);
            Money(0);
            Day.ForceStartNight();
            yield return Frames(6);
            Day.SkipToDawn();
            yield return Frames(6);
            yield return Darkens(CampaignRules.Nights);
            State.TestQuiet();
            State.TestLevel(CampaignState.GoneTonight,1);
            Note($"the game: {Bank.CurrentRunState}");
            yield return BedAsk("the last night has no bed","Nobody sleeps in the last night.");
            Use(Bunk);
            yield return Frames(3);
            Check("nobody lies down in it",Up);
            Slow();
            yield return Rest(3);
            Quick();
            Check("and no goal sends him there",State.Aim.id!="sleep",State.Aim.id);
        }

        // --- for two ------------------------------------------------------------------------------------------------------------------

        // When only these chapters are played the host shuts the game while both of them sleep.
        bool LeavesAsleep => Argument("-dhonly") is string only && !only.Split(',').Contains("bye");

        IEnumerator BothQuiet()
        {
            State.TestQuiet();
            Roused();
            talking.SetValue(State,float.PositiveInfinity);
            knocking.SetValue(State,float.PositiveInfinity);
            foreach(var w in Hunt.Out) if(FromFence<70) w.Appear(Hunt.Lair);
            for(double end=Real+8;Real<end && !State.On(CampaignState.GoneTonight);) yield return null;
            if(!State.On(CampaignState.GoneTonight)) { Note($"night {Day.CurrentDay} never says it is gone, so the test does. {Whereabouts()}"); State.TestLevel(CampaignState.GoneTonight,1); }
        }

        IEnumerator HostRests()
        {
            friendGuarded=guarded=true;
            Repaired_();
            Day.SetPaused(false);
            if(Day.CurrentDay==1)
            {
                if(!Day.IsNight) Day.ForceStartNight();
                yield return Rest(1);
                yield return BothQuiet();
                Flag("first-night");
                yield return Meet("first-goal",90);
            }
            while(Day.CurrentDay<2) { Day.ForceStartNextDay(); yield return Rest(.5f); }
            if(!Day.IsNight) Day.ForceStartNight();
            yield return Rest(1);
            Bare();
            yield return PowerOn();
            Strip(Friend);
            crumbles.Invoke(State,null);
            Flag("night");
            yield return Meet("refused",60);
            Inside();
            yield return BothQuiet();
            float near=999;
            yield return BenchWork(20,false,()=>{ near=Mathf.Min(near,FromFence); return false; });
            State.TestBench("");
            Check("with a guest, too, it stays gone and sixty meters off",State.On(CampaignState.GoneTonight) && near>=60,$"{near:0} m");
            int since=said.Count;
            Flag("gone-now");
            yield return Meet("in-forest",60);
            yield return Soon("the friend outside the fence calls it back",3,()=>!State.On(CampaignState.GoneTonight));
            Spoke("both are told",since,"left the fence");
            Inside();
            State.Use(Bunk,Me.gameObject);
            yield return Rest(.5f);
            Check("nobody lies down then",!State.Lies(Me));
            Flag("come-home");
            yield return Meet("inside-again",60);
            yield return BothQuiet();
            Flag("gone-again");
            yield return Meet("home",60);
            ShutHome();
            yield return Approach(Device(Bunk));
            yield return Soon("the host lies down",10,()=>State.Lies(Me),()=>said.Count>0 ? said[^1] : "");
            Check("alone he does not hurry the hours",!State.Dozing && Mathf.Abs(Day.Haste-1)<.001f);
            Flag("one-in-bed");
            yield return Meet("two-in-bed",60);
            float from=Gone;
            double at=Real;
            yield return Rest(2);
            Around("nine times as fast",(Gone-from)/(Real-at),9,1.5);
            Flag("night-ran");
            yield return Meet("guest-up",60);
            yield return Soon("his friend got up, and the host is awake, too",5,()=>!State.Lies(Me) && !State.Dozing && Mathf.Abs(Day.Haste-1)<.001f);
            Flag("both-up");
            yield return Rest(1);
            yield return Approach(Device(Bunk));
            yield return Soon("the host lies down again",10,()=>State.Lies(Me),()=>said.Count>0 ? said[^1] : "");
            Flag("in-bed-again");
            yield return Meet("two-again",60);
            Check("both sleep",State.Dozing);
            State.Hot(2);
            yield return Soon("called back, and the host is awake",5,()=>!State.Lies(Me) && !State.Dozing);
            Flag("knocked");
            yield return Meet("knock-heard",60);
            yield return BothQuiet();
            if(LeavesAsleep)
            {
                yield return Rest(1);
                yield return Approach(Device(Bunk));
                yield return Soon("the host lies down for the third time",10,()=>State.Lies(Me),()=>said.Count>0 ? said[^1] : "");
                Flag("last-bed");
                yield return Meet("two-asleep",60);
                Check("both sleep when the game is shut",State.Dozing);
            }
            Flag("rested");
            friendGuarded=guarded=false;
        }

        IEnumerator GuestRests()
        {
            if(Day.CurrentDay==1)
            {
                yield return Meet("first-night",120);
                Inside();
                yield return Rest(3);
                Check("a guest has a goal in the first night, too",State.Aim.id!="",State.Aim.id+" "+State.Aim.text);
                Flag("first-goal");
            }
            yield return Meet("night",120);
            FreeHand();
            yield return Approach(Device(Bunk));
            yield return Rest(1);
            Check("the guest does not lie down before the last act",!State.Lies(Me));
            yield return BedAsk("the bunk tells the guest why",OutThere);
            Flag("refused");
            yield return Meet("gone-now",120);
            yield return Soon("the guest sees that it is gone",5,()=>State.On(CampaignState.GoneTonight));
            int told=said.Count;
            Warp(OutsideFence());
            yield return Rest(1.5f);
            Flag("in-forest");
            yield return Soon("the guest has called it back",5,()=>!State.On(CampaignState.GoneTonight));
            Spoke("and is told so",told,"left the fence");
            yield return Meet("come-home",90);
            Inside();
            yield return Rest(1);
            Flag("inside-again");
            yield return Meet("gone-again",60);
            yield return Soon("the guest is offered the bed",10,()=>Ask(Bunk)==TilDawn,()=>Ask(Bunk));
            yield return Soon("and sent there",10,()=>State.Aim.id=="sleep",()=>State.Aim.id+" "+State.Aim.text);
            Flag("home");
            yield return Meet("one-in-bed",60);
            yield return Approach(Device(Bunk));
            yield return Soon("the guest lies down, too",10,()=>State.Lies(Me) && State.Dozing,()=>said.Count>0 ? said[^1] : "");
            float from=Day.PhaseProgress;
            Flag("two-in-bed");
            yield return Meet("night-ran",60);
            Check("the hours run on this side, too",Day.PhaseProgress>from+.02f,$"{from:0.000} to {Day.PhaseProgress:0.000}");
            Inside();
            yield return Soon("a step gets him up",10,()=>!State.Lies(Me) && !State.Dozing);
            Flag("guest-up");
            yield return Meet("in-bed-again",60);
            yield return Approach(Device(Bunk));
            yield return Soon("both lie down again",10,()=>State.Lies(Me) && State.Dozing,()=>said.Count>0 ? said[^1] : "");
            int since=said.Count;
            Flag("two-again");
            yield return Meet("knocked",60);
            yield return Soon("and so is the guest",10,()=>!State.Lies(Me) && !State.Dozing);
            Spoke("the guest is told why",since,"called it back");
            Flag("knock-heard");
            if(LeavesAsleep)
            {
                yield return Meet("last-bed",120);
                yield return Approach(Device(Bunk));
                yield return Soon("both sleep once more",10,()=>State.Lies(Me) && State.Dozing,()=>said.Count>0 ? said[^1] : "");
                Flag("two-asleep");
            }
            yield return Meet("rested",60);
        }

        Vector3 OutsideFence()
        {
            var home=State.Home.transform.position;
            var gate=State.Scenery.Gates[0].position;
            var p=gate+Vector3.ProjectOnPlane(gate-home,Vector3.up).normalized*7;
            return State.Ground(p,out var floor) ? floor : p;
        }

        // After the host has opened the game again: the same night, and both sleep until dawn.
        IEnumerator HostAwakes()
        {
            friendGuarded=guarded=true;
            Need("it is still night",Day.IsNight,$"day {Day.CurrentDay}");
            Check("nobody lies there after loading",!State.Lies(Me) && !State.Lies(Friend) && !State.Dozing);
            int day=Day.CurrentDay;
            Unbitten();
            State.TestLevel(CampaignState.BiteId(Friend),0);
            Day.SetPaused(false);
            Inside();
            yield return BothQuiet();
            ShutHome();
            Flag("still-gone");
            yield return Meet("guest-inside",60);
            yield return Soon("the bed is offered to the host",40,()=>Ask(Bunk)==TilDawn,()=>Ask(Bunk));   // somebody may have knocked just now
            yield return Approach(Device(Bunk));
            yield return Soon("the host lies down",20,()=>State.Lies(Me),()=>said.Count>0 ? said[^1] : "");
            Flag("host-sleeps");
            yield return Meet("guest-sleeps",60);
            yield return Soon("dawn",60,()=>!Day.IsNight && Day.CurrentDay==day+1,()=>$"day {Day.CurrentDay}, {Day.PhaseTimeRemaining:0} s left, {(said.Count>0 ? said[^1] : "")}");
            yield return Rest(.5f);
            Check("dawn wakes both",!State.Lies(Me) && !State.Lies(Friend) && !State.Dozing);
            Flag("dawned");
            yield return Meet("dawn-seen",60);
            friendGuarded=guarded=false;
        }

        IEnumerator GuestAwakes()
        {
            Inside();
            yield return Meet("still-gone",60);
            yield return Soon("the guest sees that it is gone",10,()=>State.On(CampaignState.GoneTonight));
            Inside();
            Flag("guest-inside");
            yield return Meet("host-sleeps",120);
            yield return Approach(Device(Bunk));
            yield return Soon("both sleep",10,()=>State.Lies(Me) && State.Dozing,()=>said.Count>0 ? said[^1] : "");
            Flag("guest-sleeps");
            yield return Meet("dawned",90);
            yield return Soon("it is dawn for the guest",10,()=>!Day.IsNight);
            yield return Soon("and he is up",5,()=>!State.Lies(Me) && !State.Dozing);
            var hud=FindFirstObjectByType<CampaignHud>();
            if(cardUntil!=null && hud) yield return Soon("the card of the morning comes for the guest",12,()=>(float)cardUntil.GetValue(hud)>Time.time);
            Flag("dawn-seen");
        }
    }
}
