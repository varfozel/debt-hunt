using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // guard: nights with somebody who defends the cabin as a reasonable man would. He works at the bench, goes out at the sign, holds the lamp
    // on the wolf, uses the surge once when a gate has fallen, mends what is torn and goes back to the bench. On his own feet, with the keys.
    //   -dhcodes 8651,111   -dhnights 2,3   -dhhand .6: so often he does the right thing at all
    internal sealed partial class CampaignAutotest
    {
        int guardNights,guardLost,guardBites;
        float handy=1;

        IEnumerable<Step> Guard()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            handy=float.TryParse(Argument("-dhhand"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float h) ? h : 1;
            foreach(int code in WhichForests)
            {
                yield return Must($"{code}: start",900,Enter(code));
                yield return Do($"{code}: from the bench to every gate",300,ToEveryGate());
                foreach(int n in WhichNights) yield return Do($"{code}: night {n}, he defends the cabin",900,Guarded(n));
                yield return Do($"{code}: leave",90,Leave());
            }
            // Without the clock and without the loud one: what the lamp does to the quiet one.
            yield return Must("again from the start",900,Enter(WhichForests.First()));
            yield return Must("night 3 for the quiet one",300,NightFor(3));
            yield return Do("the quiet one at its second gate",200,QuietRunsRound());
            yield return Do("away again",90,Leave());
            yield return Do("what it cost him",10,Counted());
        }
        IEnumerator Counted()
        {
            Measure("things lost per defended night",guardLost/Mathf.Max(1f,guardNights));
            Measure("bites per defended night",guardBites/Mathf.Max(1f,guardNights));
            Check("a careful man loses at most one thing a night",guardLost<=guardNights,$"{guardLost} in {guardNights} nights");
            yield break;
        }

        Vector3 AtBench { get { var bench=Device(State.Home.Socket("sale")); return Reach(bench,out var spot)>0 ? spot.foot : State.Home.transform.position; } }
        Vector3 Behind(int gate,float inward=4)
        {
            var at=State.Scenery.Gates[gate].position;
            var p=at-Vector3.ProjectOnPlane(at-State.Home.transform.position,Vector3.up).normalized*inward;
            return State.Ground(p,out var floor) ? floor : p;
        }

        // The seconds that every sign has to leave him.
        IEnumerator ToEveryGate()
        {
            CampaignKeys.On=true;
            float worst=0;
            for(int g=0;g<State.Scenery.Gates.Count;g++)
            {
                Warp(AtBench);
                ShutHome();
                Breathing=Me.MaxStamina;
                yield return Wait(1);
                float t=Time.time;
                yield return March(Behind(g),1.5f,null,60);
                float took=Time.time-t;
                worst=Mathf.Max(worst,took);
                Note(FormattableString.Invariant($"gate {g}: {took:0.0} s from the bench, {halted}"));
            }
            CampaignKeys.On=false;
            Measure("bench to the farthest gate",worst,"s");
            Check("the first touch leaves time enough",worst+2.5f<CampaignRules.TouchFirst+2,$"{worst:0.0} s on foot, the first touch comes after {CampaignRules.TouchFirst:0}");
        }

        // When the acts of a night came, and how long it was quiet between them.
        sealed class NightHours
        {
            readonly CampaignAutotest test;
            readonly float night;
            readonly List<float> signs=new();
            readonly string planned;
            float ended,gone=-1,longest;
            bool runs;
            float Now => night-test.Day.PhaseTimeRemaining;
            internal NightHours(CampaignAutotest test)
            {
                this.test=test;
                night=CampaignRules.NightLength(test.Day.CurrentDay,test.State.Signed);
                planned=test.State.TestHours;
            }
            internal void Watch()
            {
                if(!test.Day.IsNight) return;
                bool now=test.State.Level(CampaignState.Act)>0 || test.State.Level(CampaignState.Act2)>0;
                if(now && !runs) { signs.Add(Now); if(signs.Count>1) longest=Mathf.Max(longest,Now-ended); }
                if(!now && runs) ended=Now;
                runs=now;
                if(gone<0 && test.State.On(CampaignState.GoneTonight)) gone=Now;
                else if(gone>=0 && !test.State.On(CampaignState.GoneTonight)) gone=-1;
            }
            internal void Tell(int day,bool dead)
            {
                string all=string.Join(" ",signs.Select(s=>s.ToString("0")));
                float last=runs || dead || signs.Count==0 ? 0 : night-ended;
                test.Note(FormattableString.Invariant($"HOURS night {day} of {night:0} s: planned {planned} | signs {all} | longest quiet between {longest:0} s | after the last {last:0} s | said to be gone at {gone:0} | in all {signs.Count} | dead {dead}"));
                test.Check($"night {day}: no sign too late for the dawn",signs.All(s=>s<night-20),all);
                test.Check($"night {day}: the first sign comes in time",signs.Count>0 && Mathf.Abs(signs[0]-CampaignRules.FirstSign(day))<8,all);
            }
        }

        IEnumerator Guarded(int night)
        {
            yield return ToNight(night);
            // A normal household: four pieces, one of them mended. With less at home the night has an act less.
            State.TestLoad("Loot_Television","Loot_Clock","Loot_Register|"+CampaignRules.Pack(CampaignRules.Whole,0,0));
            State.TestBench("Loot_Pump");
            Warp(AtBench);
            ShutHome();
            Breathing=Me.MaxStamina;
            Day.ForceStartNight();
            yield return Frames(3);
            HaveCurrent();
            CampaignKeys.On=true;
            int hits=State.TestData.hits,act=0,acts=0,gate=-1,touches=0;
            float t=0,since=0,bench=0,longest=0,stretch=0,sees=0,arrived=-1;
            var line="";
            bool does=true;
            string Changed()
            {
                Watch();
                int now=(int)State.Level(CampaignState.Act),g=(int)State.Level(CampaignState.ActGate);
                return now!=act || now>0 && g!=gate ? "something happens" : Body.IsDead || !Day.IsNight ? "over" : "";
            }
            float clock=Time.time;
            var hours=new NightHours(this);
            int told=hits;
            var words=new Orders_(this);
            void Watch()
            {
                hours.Watch();
                words.Watch();
                if(State.TestData.hits!=told)
                {
                    told=State.TestData.hits;
                    var by=Hunt.Out.OrderBy(w=>Flat(w.transform.position,Feet)).FirstOrDefault();
                    line+=FormattableString.Invariant($" [{t:0} bitten {(State.Indoors(Feet) ? "indoors" : "in the yard")} by the {(by && by.thief ? "quiet" : "loud")} one, heard {(by ? by.TestWarned : -1):0.0} s before]");
                    if(!State.Indoors(Feet)) Check($"night {night}: it could be heard before the bite",by && by.TestWarned>=1.9f,by ? by.TestWarned : -1);
                }
                float dt=Time.time-clock;
                clock=Time.time;
                t+=dt;
                since+=dt;
                if(act==0 && Flat(Feet,AtBench)<1.6f) { bench+=dt; stretch+=dt; longest=Mathf.Max(longest,stretch); }
                else if(act!=0) stretch=0;
            }
            while(Day.IsNight && !Body.IsDead && t<320)
            {
                if(!weighed && night==3 && Hunt.Out.Count()>1) { weighed=true; ThiefOrOther_(); }
                int now=(int)State.Level(CampaignState.Act),g=(int)State.Level(CampaignState.ActGate);
                if(now!=act || now>0 && g!=gate)
                {
                    if(now==1 && act==0) { acts++; does=UnityEngine.Random.value<handy; }
                    line+=FormattableString.Invariant($" {t:0}:{now}{(now==1 ? "g"+g : "")}");
                    if(now==1) { since=0; arrived=-1; sees=2; touches=0; }     // he hears it, puts the thing down, and knows where
                    act=now;
                    gate=g;
                }
                if((sees-=Time.deltaTime)>0) { CampaignKeys.Rest(); Watch(); yield return null; continue; }
                var wolf=Hunt.Out.Where(w=>Flat(w.transform.position,Feet)<24).OrderBy(w=>Flat(w.transform.position,Feet)).FirstOrDefault();
                // A gate has cracked somewhere and there is one inside the wire: that comes before the one outside.
                bool inside=State.AnyTorn && Hunt.Out.Any(w=>Flat(w.transform.position,State.Home.transform.position)<State.Scenery.Ring-1 && !w.Beaten);
                if(act is 1 or 2 && does && !(inside && State.SurgeReady))
                {
                    if(Flat(Feet,Behind(gate))>1.8f) { yield return March(Behind(gate),1.5f,Changed,25); if(halted=="no way" || halted=="too long") { Note($"gate {gate}: "+halted); Warp(Behind(gate)); } yield return null; continue; }
                    if(arrived<0) { arrived=since; line+=FormattableString.Invariant($" (there after {since:0.0})"); }
                    CampaignKeys.Stick=Vector2.zero;
                    Lamp(true);
                    if(wolf) Look(wolf.transform.position+Vector3.up*1.6f); else Look(State.Scenery.Gates[gate].position+Vector3.up*1.4f);
                }
                else if((inside || act is >=3 and <9) && (act!=0 || State.Level(CampaignState.Act2) is >=3 and <9) && does && State.SurgeReady)
                {
                    var engine=Device(State.Home.Socket("generator"));
                    if(Reach(engine,out var spot)>0 && Flat(Feet,spot.foot)>1.2f) { yield return March(spot.foot,.8f,()=>{ Watch(); return State.Level(CampaignState.Act)==0 && State.Level(CampaignState.Act2)==0 ? "over" : ""; },20); if(halted!="" && halted!="over") { Note("on his way to the engine: "+halted); Warp(spot.foot); } yield return null; continue; }
                    Look(spot.aim);
                    CampaignKeys.Strike(KeyCode.E);
                    CampaignKeys.Hold(KeyCode.E);
                    for(float s=0;s<3.6f && State.SurgeReady;s+=Time.deltaTime) { Look(spot.aim); Watch(); yield return null; }
                    CampaignKeys.Rest();
                    line+=State.On(CampaignState.Surged) ? " (surge)" : " (no surge)";
                }
                else if(act==0 && Torn() is WorldDevice broken && State.Parts>0)
                {
                    if(Reach(broken,out var spot)<=0) { State.TestLevel(broken.id,0); Hunt.Fence(); Note("not reached: "+broken.id); yield return null; continue; }
                    if(Flat(Feet,spot.foot)>1.2f) { yield return March(spot.foot,.8f,Changed,30); if(halted!="" && halted!="something happens") Warp(spot.foot); yield return null; continue; }
                    CampaignKeys.Stick=Vector2.zero;
                    Look(spot.aim);
                    CampaignKeys.Strike(KeyCode.E);
                    CampaignKeys.Hold(KeyCode.E);
                    for(float s=0;s<9 && State.Level(CampaignState.Act)==0 && Torn()==broken;s+=Time.deltaTime) { Look(spot.aim); Watch(); yield return null; }
                    CampaignKeys.Rest();
                    if(State.On(CampaignState.Line)==false && !State.On(CampaignState.Power)) State.Use(State.Home.Socket("generator"),Me.gameObject);
                }
                else if(Flat(Feet,AtBench)>1.4f)
                {
                    // Home, whether it is quiet or he can do nothing more.
                    yield return March(AtBench,1,Changed,30);
                    if(halted=="no way" || halted=="too long") Warp(AtBench);
                    if(Flat(Feet,AtBench)<1.6f) { Lamp(false); ShutHome(); }
                    yield return null; continue;
                }
                else { CampaignKeys.Rest(); Lamp(false); CampaignKeys.Hold(KeyCode.LeftControl,act>=3); }
                Watch();
                yield return null;
            }
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            string took=State.Word(CampaignState.Took);
            int things=took.Split(';',StringSplitOptions.RemoveEmptyEntries).Length,bites=State.TestData.hits-hits;
            if(night>1) { guardNights++; guardLost+=things; guardBites+=bites; }
            Note(FormattableString.Invariant($"guard night {night}: acts {acts}{line} | took '{took}' | bites {bites} | fuel used {100-State.TestFuel:0} | parts used {9-State.Parts} | bench {bench:0} s, longest {longest:0} s | visits {State.TestVisits}"));
            hours.Tell(night,Body.IsDead);
            words.Tell(night);
            Check($"night {night}: he lived",!Body.IsDead);
            if(Day.IsNight) Day.SkipToDawn();
            yield return Frames(8);
        }

        WorldDevice Torn()
        {
            if(State.On(CampaignState.Line)) return Device(State.Home.Socket("generator"));
            for(int i=0;i<State.Scenery.Gates.Count;i++) if(State.On(CampaignState.GateId(i))) return Device(CampaignState.GateId(i));
            return State.On(State.Home.Socket("door")+"/broken") ? State.HomeDoor : null;
        }
    }
}
