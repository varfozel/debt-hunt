using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    public static partial class CampaignRules
    {
        // Another card on this night, for the self-test alone.
        internal static void TestNight(int day,NightRule rule) { order=(NightRule[])order.Clone(); order[day-1]=rule; }
    }

    public sealed partial class CampaignState
    {
        internal void TestStrange(Kind kind)
        {
            strange=Array.FindIndex(Grid.locations,l=>l && l.kind==kind);
            PickTwo(devices.Values.Count(d=>d.action==WorldDevice.Action.Freight));
        }
        internal (int treasure,int nest) TestTwo => (treasure,nest);
        internal int[] TestBeds => beds;
        internal string DeckRaids => string.Join(" / ",raids.Select(r=>$"{r.phase} gate {r.gate} t {r.clock:0} {(r.wolf ? r.wolf.CurrentState.ToString() : "")}"))+$", {begun} of {planned} begun, {visits} at the cabin, rest {rest:0}";
        internal int DeckPhase => raids[0].phase;
        internal void TestWhistle(GameObject who) => Whistle(who);
        internal void DeckNext() { rest=0; }
        internal float DeckKnock { get => knock; set => knock=value; }
        internal Vector3 DeckLine => hunt.LineAt;
        internal void DeckTrap(int i,Vector3 at) { PutAt(TrapIds[i],at,0); settled[i]=0; SetLevel(TrapIds[i],Armed); }
    }

    // The second campaign: dealt nights, four new cards, a forecast, another bed, a site out of order.
    internal sealed partial class CampaignAutotest
    {
        internal static bool Cards;             // the deck is only dealt to a test that asks for it
        static readonly Dictionary<string,int> rung=new();
        internal static void Rang(string clip) { if(Wanted) { rung.TryGetValue(clip,out int n); rung[clip]=n+1; } }
        static int Rung(params string[] clips) => clips.Sum(c=>rung.TryGetValue(c,out int n) ? n : 0);

        static string Order() => string.Join(",",Enumerable.Range(1,Rules.Nights).Select(d=>$"{Rules.Rule(d)}({Rules.Named(d).one}/{Rules.Named(d).other})"));
        string Week() => Order()+$" bed {string.Join(",",State.TestBeds ?? Array.Empty<int>())} odd {State.Strange}";

        IEnumerable<Step> Cards_()
        {
            Quick();
            var codes=Argument("-dhcodes",Home+",777,24489").Split(',').Select(int.Parse).ToArray();
            string only=Argument("-dhcards");
            bool On(string name) => only==null || only.Split(',').Contains(name);
            yield return Do("he has seen one campaign",5,Seen());
            if(On("deal"))
            {
                yield return Chapter("the deal");
                foreach(int code in codes) yield return Do("forest "+code,900,SecondWeek(code));
                yield return Do("the first campaign teaches",900,FirstWeek());
            }
            if(On("nights"))
            {
                yield return Chapter("the cards");
                yield return Must("enter",900,Enter(codes[0]));
                yield return Do("silence",500,SilentNight());
                yield return Do("hunger",500,HungryNight());
                yield return Do("dead wire",500,WireNight());
            }
            if(On("nights") || On("voices"))
            {
                yield return Must("enter for the voices",900,Enter(codes[0]));
                yield return Do("voices",500,VoiceNight());
            }
            if(On("mast"))
            {
                yield return Chapter("the mast");
                yield return Must("enter again",900,Enter(codes[0]));
                yield return Do("a coil for two days, a television for good",200,TellsTheTruth());
            }
            if(On("odd"))
            {
                yield return Chapter("out of order");
                yield return Must("enter once more",900,Enter(codes[0]));
                yield return Do("the containers",100,TwoBoxes());
                yield return Do("the saw",200,LooseSaw());
                yield return Do("the mast hums",100,Hums());
                yield return Do("the bell",300,ByItself());
            }
            yield return Do("out",120,AsItWas());
        }

        IEnumerator Seen()
        {
            played=1;
            Cards=true;
            yield break;
        }
        IEnumerator AsItWas()
        {
            played=0;
            Cards=false;
            if(session.Playing) yield return Leave();
        }

        // --- the deal ------------------------------------------------------------------------------------------------

        IEnumerator SecondWeek(int code)
        {
            yield return Enter(code);
            string week=Week();
            Note(week);
            Check("the nights are dealt",Rules.Dealt && State.Seasoned && Rules.Rule(1) is NightRule.First or NightRule.Light or NightRule.Hearing && Rules.Rule(6)==NightRule.Siege,week);
            int bed=State.TestBeds[0],real=State.SleepsAt;
            Check("not at the nearest site on day 1",bed!=State.SiteOfRank(1),$"bed {bed}, nearest {State.SiteOfRank(1)}");
            Check("the site that is out of order has no bed",State.Strange is >=1 and <=4 && !State.TestBeds.Contains(State.Strange));
            if(real!=bed) Note($"no ground for the bed at {bed}, it stays in the den");
            var at=State.Grid.locations[real>0 ? real : (int)WorldGrid.Site.DeepForest];
            var wolf=WerewolfAI.All.FirstOrDefault(w=>w && w.IsAsleep);
            Check("it sleeps there",wolf && Flat(wolf.transform.position,at.transform.position)<at.radius+60,wolf ? $"{Flat(wolf.transform.position,at.transform.position):0} m from {at.Id}" : "nobody sleeps");
            Check("the ravens know it",(WerewolfAI.BedPlace-Hunt.Lair).magnitude<3,WerewolfAI.BedPlace);
            var den=State.Grid.locations[(int)WorldGrid.Site.DeepForest];
            int rust=Enumerable.Range(0,CampaignState.TrapIds.Length).Count(i=>State.On(CampaignState.TrapIds[i]) && Flat(State.TrapAt(i),den.transform.position)<den.radius+20);
            Same("traps around the den",rust,bed>0 ? 8 : 3);
            string two=State.TonightLine;
            Check("two cards, one of them true",State.TonightKnown || two.Contains(Rules.Title(Rules.Named(1).one)) && two.Contains(Rules.Title(Rules.Named(1).other)) && two.Contains("mast"),two);
            State.SaveNow();
            if(ownWins>=0) CampaignProfile.Played=0;                     // whatever the profile says by then
            yield return Enter(code,false);
            Same("the same after loading",Week(),week);
            Same("the same bed",State.SleepsAt,real);
            Same("no more traps",Enumerable.Range(0,CampaignState.TrapIds.Length).Count(i=>State.On(CampaignState.TrapIds[i])),(bed>0 ? 8 : 3)+Rules.WildTraps-3);
            played=1;
        }

        IEnumerator FirstWeek()
        {
            played=0;
            yield return Enter(Home);
            Check("nothing is dealt",!Rules.Dealt && !State.Seasoned && State.Strange==0 && State.SleepsAt==0 && State.TonightLine=="",Order());
            Same("the order that teaches",string.Join(",",Enumerable.Range(1,6).Select(Rules.Rule)),"First,Light,Pair,Hearing,Loner,Siege");
            played=1;
        }

        // Host and guest: `net --with "-dhonly cards -dhdeck 1"`.
        IEnumerator SameCards()
        {
            string there="";
            string mine=Week()+" "+State.TonightLine;
            Flag("cards",mine);
            yield return Meet("cards",60,t=>there=t);
            Same("both have the same week",mine,there);
            if(Argument("-dhdeck")!=null) Check("it is a dealt one",Rules.Dealt,mine);
        }

        // The host is far from home, the guest sits in the cabin, and something asks him in with the host's name.
        IEnumerator HostIsOutside()
        {
            guarded=true;
            Rules.TestNight(1,NightRule.Voices);
            Whole();
            Inside();
            yield return Rest(1);
            var home=State.Home.transform.position;
            for(int i=0;i<60;i++)
                if(State.Ground(home+Quaternion.Euler(0,i*37,0)*Vector3.forward*(60+i),out var floor) && CampaignState.Clear(floor,.9f) && !CampaignState.Steep(floor)) { Warp(floor); break; }
            Flag("outside");
            yield return Meet("inside",60);
            Day.ForceStartNight();
            yield return Rest(1);
            State.DeckKnock=0;
            yield return Until("it knocks",15,()=>State.TestKnocked,()=>State.DeckRaids);
            Flag("knocks");
            yield return Meet("opened",60);
            yield return Soon("it is in the yard",5,()=>State.AnyTorn,()=>State.DeckRaids);
            Note(State.DeckRaids);
            Flag("torn");
            yield return Meet("seen-torn",60);
            Day.SkipToDawn();
            yield return Rest(1);
        }

        IEnumerator GuestOpens()
        {
            Rules.TestNight(1,NightRule.Voices);
            yield return Meet("outside",60);
            Warp(State.Home.transform.TransformPoint(0,.12f,-.6f));
            Lamp(false);
            yield return Rest(1.5f);
            int since=said.Count;
            Flag("inside");
            yield return Meet("knocks",60);
            yield return Soon("he hears the voice of his friend",6,()=>said.Skip(since).Any(s=>s.Contains("It's ") && s.Contains("behind me")),()=>string.Join(" | ",said.Skip(since)));
            Note(said.LastOrDefault());
            State.CmdWhistle();
            yield return Soon("nobody whistles back",6,()=>said.Skip(since).Any(s=>s.Contains("whistles back")),()=>string.Join(" | ",said.Skip(since)));
            yield return Approach(State.HomeDoor);
            yield return Soon("the door is open",5,()=>State.HomeDoor.opened);
            Flag("opened");
            yield return Meet("torn",60);
            yield return Soon("he sees the torn gate",6,()=>State.AnyTorn);
            yield return Soon("he learns who it was",6,()=>said.Skip(since).Any(s=>s.Contains("no friend")),()=>string.Join(" | ",said.Skip(since)));
            Flag("seen-torn");
            yield return Rest(1);
        }

        // --- the cards ---------------------------------------------------------------------------------------------------

        // Into this night, with this card on it, a whole house and enough of everything.
        IEnumerator CardNight(int day,NightRule rule)
        {
            for(int i=0;i<14 && (Day.CurrentDay<day || Day.IsNight);i++)
            {
                if(State.DueNow>0) { Money(State.DueNow); State.Use(State.Home.Socket("pay"),Me.gameObject); yield return Frames(3); }
                if(Day.IsNight) Day.SkipToDawn(); else Day.ForceStartNight();
                yield return Frames(6);
            }
            Need("the day",Day.CurrentDay==day && !Day.IsNight,Around());
            Rules.TestNight(day,rule);
            guarded=true;
            Whole();
            Inside();
            Check("the door is shut",!State.HomeDoor.opened);
            Day.SetPaused(false);
            rung.Clear();
            int since=said.Count;
            Day.ForceStartNight();
            yield return Frames(3);
            Need("it is dark",Day.IsNight && Rules.Rule(Day.CurrentDay)==rule,Around());
            Spoke("the rule is said",since,Rules.Warning(rule));
        }

        void Whole()
        {
            foreach(string id in new[]{CampaignState.Line,CampaignState.Wrecked,CampaignState.Hostage,State.Home.Socket("door")+"/broken"}) State.TestLevel(id,0);
            for(int i=0;i<State.Scenery.Gates.Count;i++) State.TestLevel(CampaignState.GateId(i),0);
            State.TestLevel(CampaignState.PartsTin,9);
            State.TestTank(100);
            State.TestLevel(CampaignState.Power,1);
            Hunt.Fence();
        }

        // After every visit somebody mends what it broke and shuts the door behind him.
        void Mended()
        {
            if(State.DeckPhase!=0 || State.TestKnocked || Hunt.Out.Any(w=>State.Fenced(w.transform.position))) return;
            if(State.On(CampaignState.Line) || State.AnyTorn || State.HomeDoor.opened) { Whole(); Inside(); }
        }

        // Every night with what happens in it, one look per frame.
        IEnumerator Through(Action look,Func<bool> until=null)
        {
            int phase=-1;
            for(float t=0;Day.IsNight && t<400 && (until==null || !until());t+=Time.deltaTime)
            {
                if(State.DeckPhase!=phase) { phase=State.DeckPhase; Note($"{t:0} s: {State.DeckRaids}"); }
                look();
                yield return null;
            }
        }

        IEnumerator SilentNight()
        {
            State.TestLevel(Rules.Tins,1);
            yield return CardNight(2,NightRule.Silence);
            float fear=0,near=999;
            int phase=0;
            yield return Through(()=>
            {
                phase=Mathf.Max(phase,State.DeckPhase);
                foreach(var w in Hunt.Out)
                {
                    near=Mathf.Min(near,Vector3.Distance(w.transform.position,Me.transform.position));
                    fear=Mathf.Max(fear,CampaignScenery.Fear(w.transform.position+Vector3.right*22));
                }
            });
            Check("it was here",phase>=2,$"phase {phase}, nearest {near:0} m");
            Same("no howl, no growl, no crows, no steps",Rung("wolf","howl","snarl","stalk","branch","crows","claws_wall","wolf_sniff"),0);
            Check("the cans rattle all the same",Rung("tins")>0,string.Join(" ",rung.Select(r=>r.Key+" "+r.Value)));
            Check("a lamp 22 m away stutters",fear>.3f,fear);
            Same("a tenth slower",Rules.Wolf(NightRule.Silence,WorldCondition.Calm).speed,.9f);
        }

        IEnumerator HungryNight()
        {
            Rules.TestNight(3,NightRule.Light);
            int plain=Rules.Relics(3,1);
            yield return CardNight(3,NightRule.Hunger);
            Same("twice as many relics",State.TestItems.Count(p=>p.Value && p.Key.StartsWith(CampaignState.RelicKey+"3/")),2*plain);
            Around("the scent reaches half as far again",CampaignState.ScentReach,1.5,.01);
            var home=State.Home.transform.position;
            for(int i=0;i<60;i++)
                if(State.Ground(home+Quaternion.Euler(0,i*37,0)*Vector3.forward*(70+i),out var floor) && CampaignState.Clear(floor,.9f) && !CampaignState.Steep(floor)) { Warp(floor); break; }
            Lamp(false);
            int hunts=0,visits=0,phase=0,hits=State.TestData.hits;
            yield return Through(()=>
            {
                if(State.DeckPhase==phase) return;
                phase=State.DeckPhase;
                if(phase==9) hunts++;
                else if(phase>0) visits++;
            },()=>Day.PhaseTimeRemaining<50);
            Check("it goes for whoever is outside",hunts>=2 && visits==0,$"{hunts} hunts, {visits} times at the cabin, {State.TestData.hits-hits} bites");
            Inside();
            yield return Frames(3);
            Note("back inside: "+State.DeckRaids);
        }

        IEnumerator WireNight()
        {
            yield return CardNight(4,NightRule.Wire);
            int bites=0;
            bool was=false;
            string price="";
            yield return Through(()=>
            {
                bool now=State.On(CampaignState.Line);
                if(now && !was) { bites++; price=State.Prompt(Device(State.Home.Socket("generator"))); Note($"bitten: {price}"); }
                was=now;
                // Mended and started again as soon as it has gone.
                Mended();
            },()=>bites>=2);
            Same("in every act it bites the line",bites,2);
            Check("that takes two parts",price.Contains("2 parts"),price);
            Whole();
            yield return Until("it has gone",60,()=>State.DeckPhase==0,()=>State.DeckRaids);
            if(!Day.IsNight || Day.PhaseTimeRemaining<110) { yield return CardNight(5,NightRule.Wire); }
            State.DeckTrap(Rules.WildTraps,State.DeckLine+Vector3.right*.8f);
            State.TestLevel(CampaignState.PartsTin,9);
            float bent=0;
            State.DeckNext();
            yield return Through(()=>bent=Mathf.Max(bent,State.Level(CampaignState.TrapIds[Rules.WildTraps])),()=>bent>2 || State.On(CampaignState.Line));
            Check("a trap at the line has it first",bent>2 && !State.On(CampaignState.Line),State.DeckRaids);
        }

        IEnumerator VoiceNight()
        {
            const int day=2;
            yield return CardNight(day,NightRule.Voices);
            int knocks=0,since=said.Count,open=3;
            bool was=false,asked=false;
            float asks=0;
            yield return Through(()=>
            {
                bool now=State.TestKnocked;
                if(now && !was)
                {
                    knocks++;
                    Note($"{Day.PhaseProgress*Day.CurrentPhaseDuration:0} s, a knock: {said.LastOrDefault()}");
                    asks=Time.unscaledTime+.3f; // A prompt is read out again after a while only.
                }
                was=now;
                if(now && !asked && Time.unscaledTime>asks) { asked=true; Check("the door says what a friend would do",State.Prompt(State.HomeDoor).Contains("whistle"),State.Prompt(State.HomeDoor)); }
                Mended();
            });
            Check("the door was asked",asked);
            Check("it knocks two or three times",knocks is 2 or 3,knocks);
            Spoke("with somebody's voice",since,"Open up. It is behind me.");
            int talks=said.Skip(since).Count(s=>s.Contains("crackles"));
            Note($"the radio spoke {talks} times");
            // Once more, and somebody opens.
            yield return CardNight(day+1,NightRule.Voices);
            yield return Through(Mended,()=>State.TestKnocked);
            Need("a knock",State.TestKnocked,State.DeckRaids);
            since=said.Count;
            State.TestWhistle(Me.gameObject);
            yield return Wait(3);
            Spoke("nobody whistles back",since,"whistles back");
            since=said.Count;
            int hits=State.TestData.hits;
            State.Use(State.HomeDoor.id,Me.gameObject);
            yield return Frames(4);
            Check("it is in the yard at once",State.DeckPhase>=open && State.AnyTorn,State.DeckRaids);
            Spoke("he learns who it was",since,"no friend");
            var wolf=Hunt.Out.First();
            float told=0;
            string Where() => $"{State.DeckRaids}, {Vector3.Distance(wolf.transform.position,State.HomeDoor.ClosedAt):0.0} m from the door";
            yield return Until("it comes in",40,()=>
            {
                if((told-=Time.deltaTime)<0) { told=4; Note(Where()); }
                return State.DeckPhase==5 || State.Word(CampaignState.Took)!="" || State.On(CampaignState.Wrecked) || State.TestData.hits>hits;
            },Where);
        }

        // --- the mast ---------------------------------------------------------------------------------------------------------

        IEnumerator TellsTheTruth()
        {
            if(State.Strange==(int)WorldGrid.Site.RadioTower) State.TestStrange(Kind.Sawmill);
            string mast=State.Key(Kind.Radio,"mast");
            var set=Device(mast);
            Day.SetPaused(true);
            Need("he gets to the mast",Reach(set,out var spot)>0);
            Check("two cards before",!State.TonightKnown,State.TonightLine);
            Warp(spot.foot);
            State.TestHand(Me,"Loot_CopperCoil");
            Use(mast);
            yield return Frames(3);
            Same("one card now",State.TonightLine,$"Tonight: {Rules.Title(Rules.Rule(1))}.");
            Check("the map says it, too",State.Word("radio").StartsWith(State.TonightLine),State.Word("radio"));
            for(int day=2;day<=5;day++)
            {
                EmptyPockets();
                Day.SetPaused(false);
                Day.ForceStartNight();
                yield return Frames(4);
                Day.SkipToDawn();
                yield return Frames(6);
                if(State.DueNow>0) { Money(State.DueNow); State.Use(State.Home.Socket("pay"),Me.gameObject); }
                var (one,other)=Rules.Named(day);
                bool knows=day==2 || day>3;
                string line=State.TonightLine;
                Same($"day {day}: known",State.TonightKnown,knows);
                Check($"day {day}: the forecast is right",knows ? line==$"Tonight: {Rules.Title(Rules.Rule(day))}." : line.Contains(Rules.Title(one)) && line.Contains(Rules.Title(other)) && (one==Rules.Rule(day) || other==Rules.Rule(day)),line);
                Check($"day {day}: it stands on the card of the morning",State.MorningText().Contains(line),State.MorningText());
                if(day!=3) continue;
                // Something electric that works, for good.
                Warp(spot.foot);
                var tv=State.TestGive(Tv,Me.transform.position+Me.transform.forward);
                tv.mended=Rules.Pack(100,0,0);
                tv.Interact(Me.gameObject);
                // A prompt is asked for anew every .12 s, and not of game time: that runs ahead here.
                for(float t=Time.unscaledTime;Time.unscaledTime<t+.2f;) yield return null;
                Need("it is in his arms",Bag.Carried==tv);
                Check("the mast wants it",State.Prompt(set).Contains("Wire up"),State.Prompt(set));
                Use(mast);
                yield return Frames(3);
                Check("the television is built in",State.Level(mast)>=Rules.MastForGood && State.TonightKnown,State.TonightLine);
            }
        }

        // --- out of order ---------------------------------------------------------------------------------------------------------

        IEnumerator TwoBoxes()
        {
            State.TestStrange(Kind.Storage);
            Day.SetPaused(true);
            guarded=true;
            var (good,bad)=State.TestTwo;
            Need("two of them",good>=0 && bad>=0 && good!=bad,State.TestTwo);
            foreach(int n in new[]{good,bad})
            {
                var box=Device(State.Key(Kind.Storage,"freight/"+n));
                Need("he gets to it",Reach(box,out var spot)>0,box.id);
                Warp(spot.foot);
                Check("something scratches",State.Prompt(box).Contains("scratches"),State.Prompt(box));
                State.TestHand(Me,"Loot_OldTools");
                int fine=State.TestItems.Values.Count(i=>i && Rules.CraftOf(i.Prefab)==Rules.Craft.Fine),things=State.TestItems.Values.Count(i=>i),since=said.Count;
                Use(box.id);
                yield return Frames(3);
                Same(n==good ? "a fine piece" : "no fine piece",State.TestItems.Values.Count(i=>i && Rules.CraftOf(i.Prefab)==Rules.Craft.Fine)-fine,n==good ? 1 : 0);
                Note($"{things} things became {State.TestItems.Values.Count(i=>i)}. {string.Join(" | ",said.Skip(since))}");
            }
        }

        IEnumerator LooseSaw()
        {
            State.TestStrange(Kind.Sawmill);
            string saw=State.Key(Kind.Sawmill,"saw");
            Day.SetPaused(false);
            if(!Day.IsNight) Day.ForceStartNight();
            yield return Frames(3);
            Hunt.Calm();
            Need("he gets to the saw",Reach(Device(saw),out var spot)>0);
            Warp(spot.foot);
            Money(0);
            State.TestHand(Me,"Canister");
            Check("the prompt knows the pay",State.Prompt(Device(saw)).Contains("$360"),State.Prompt(Device(saw)));
            Use(saw);
            yield return Frames(3);
            int jams=0;
            for(float t=0;t<120 && State.On(saw);t+=Time.deltaTime)
            {
                if(State.On(State.Jam)) { jams++; Use(saw); yield return Frames(2); }
                yield return null;
            }
            Same("it jams three times",jams,3);
            Same("and pays double",Bank.CurrentMoney,360);
        }

        IEnumerator Hums()
        {
            State.TestStrange(Kind.Radio);
            int n=0;
            void Count(Vector3 at,float far,string tag) { if(tag=="MastHum" && Mathf.Approximately(far,75)) n++; }
            NoiseSystem.OnNoiseEmitted+=Count;
            yield return Wait(40);
            NoiseSystem.OnNoiseEmitted-=Count;
            Check("the mast is heard at night",n is 2 or 3,n);
            Day.SkipToDawn();
            yield return Frames(6);
            Check("and it knows without a coil",State.TonightKnown && State.RadioOnAir,State.TonightLine);
        }

        IEnumerator ByItself()
        {
            State.TestStrange(Kind.Settlement);
            yield return CardNight(Mathf.Max(2,Day.CurrentDay),NightRule.Light);
            int bells=0,phase=0,cabin=0;
            float near=999;
            var bell=State.Scenery.Bell.position;
            rung.Clear();
            yield return Through(()=>
            {
                if(State.DeckPhase==phase) { if(Rung("bell")>0 && phase==9) foreach(var w in Hunt.Out) near=Mathf.Min(near,Flat(w.transform.position,bell)); return; }
                phase=State.DeckPhase;
                if(phase==1) cabin++;
            });
            bells=Rung("bell");
            Same("it rings once",bells,1);
            Check("the wolf goes to look",near<16,$"{near:0} m");
            Same("the cabin has one visit less",cabin,Rules.Acts(2)-1);
        }
    }
}
