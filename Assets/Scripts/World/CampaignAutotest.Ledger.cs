using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using End=GameManager.RunState;

namespace DebtHunt.World
{
    // Whole campaigns of the newcomer, one line for every day and every night: what came home, what was mended, sold, bought and lost,
    // and where the time went. It only looks. From these lines one reads whether the goals are good advice.
    internal sealed partial class CampaignAutotest
    {
        sealed class LedgerPage
        {
            public int day,earned,paid,spent,deaths,hits,cash,parts,partsLeft;
            public bool night;
            public float seconds,fuel,fuelLeft,idle;
            public string due="";
            public readonly List<string> hauled=new(),mended=new(),sold=new(),bought=new(),lost=new();
            public readonly Dictionary<string,float> time=new();
        }
        readonly List<LedgerPage> ledger=new();
        readonly List<string> campaigns=new();
        LedgerPage today;
        int ledgerCash,ledgerEarned,ledgerPaid,ledgerHearts,ledgerDone;
        string ledgerBench="",ledgerTook="",ledgerGave="",strayed="";
        bool ledgerHome;
        int ledgerLoad,broughtHome;            // heavy pieces on the cart when it left, and all that came home on it
        static bool Counts_(string word) => CampaignRules.CraftOf(CampaignState.Loaded(word,out _))!=CampaignRules.Craft.None;

        static string Bare(string word)
        {
            int bar=word.IndexOf('|');
            return (bar<0 ? word : word.Substring(0,bar)).Replace("Loot_","");
        }
        static int DoneOf(string word)
        {
            int bar=word.IndexOf('|');
            if(bar<0) return 0;
            CampaignRules.Unpack(int.Parse(word.Substring(bar+1),CultureInfo.InvariantCulture),out int done,out _,out _);
            return done;
        }

        void OpenLedger()
        {
            ledger.Clear();
            today=null;
            ledgerCash=Bank.CurrentMoney; ledgerEarned=State.TestData.earned; ledgerPaid=State.PaidIn; ledgerHearts=Body.CurrentHearts;
            ledgerBench=State.Word(CampaignState.OnBench); ledgerDone=DoneOf(ledgerBench); ledgerTook=ledgerGave=strayed=""; ledgerHome=State.CartHome;
            ledgerLoad=State.TestCargo.Count(Counts_); broughtHome=0;
        }

        void Keep_(float dt)
        {
            if(today==null || today.day!=Day.CurrentDay || today.night!=Day.IsNight)
            {
                CloseSheet();
                today=new LedgerPage {day=Day.CurrentDay,night=Day.IsNight,parts=State.Parts,fuel=State.TestFuel,cash=Bank.CurrentMoney,due=$"${State.DueNow} by day {State.VisitDay}"};
                ledger.Add(today);
            }
            today.seconds+=dt;
            string id=Body.IsDead ? "dead" : page==null || page.id=="" ? "talk" : page.id.StartsWith("search/",StringComparison.Ordinal) ? "search" : page.id.StartsWith("site/",StringComparison.Ordinal) ? "site" : page.id;
            Trips_(id);
            today.time[id]=(today.time.TryGetValue(id,out float n) ? n : 0)+dt;
            if(!Body.IsDead && id is "wait" or "sleep" or "evening" or "hide" or "quiet" or "broken" or "dry/poor" or "short") today.idle+=dt;
            int earned=State.TestData.earned-ledgerEarned,paid=State.PaidIn-ledgerPaid,cash=Bank.CurrentMoney;
            int spent=ledgerCash+earned-Mathf.Max(0,paid)-cash;
            string bench=State.Word(CampaignState.OnBench);
            if(earned!=0) { today.earned+=earned; today.sold.Add($"{(bench=="" && ledgerBench!="" ? Bare(ledgerBench) : "small")} {earned}"); }
            if(paid>0) today.paid+=paid;
            if(spent>0) { today.spent+=spent; today.bought.Add($"{spent} at '{id}'"); }
            ledgerEarned+=earned; ledgerPaid+=paid; ledgerCash=cash;
            int done=DoneOf(bench);
            if(done>=CampaignRules.Whole && ledgerDone<CampaignRules.Whole && Bare(bench)==Bare(ledgerBench)) today.mended.Add(Bare(bench));
            ledgerBench=bench; ledgerDone=done;
            bool home=State.CartHome;
            if(home && !ledgerHome) today.hauled.Add($"[{string.Join(" ",State.TestCargo.Select(Bare))}] {(Day.IsNight ? "at night" : FormattableString.Invariant($"{Day.PhaseTimeRemaining:0} s before dark"))}");
            int load=State.TestCargo.Count(Counts_);
            if(home && !ledgerHome) broughtHome+=Mathf.Max(0,load-ledgerLoad);
            if(home) ledgerLoad=load;
            ledgerHome=home;
            string took=State.Word(CampaignState.Took),gave=State.Word("gave");
            if(took!=ledgerTook && took.Length>ledgerTook.Length) today.lost.Add(string.Join(" ",took.Substring(ledgerTook.Length).Split(';').Where(w=>w.Length>0).Select(Bare)));
            ledgerTook=took;
            if(gave!=ledgerGave && gave!="") today.lost.Add("to the collector: "+string.Join(" ",gave.Split(';').Select(Bare)));
            ledgerGave=gave;
            if(Body.CurrentHearts<ledgerHearts)
            {
                today.hits++;
                if(Body.IsDead) today.deaths++;
                Wounded(ledgerHearts,Body.IsDead);
            }
            ledgerHearts=Body.CurrentHearts;
            today.partsLeft=State.Parts; today.fuelLeft=State.TestFuel;
        }

        // What the big places offered when he set out, or when he was sent on foot instead.
        string tripTold="";
        void Trips_(string id)
        {
            if(Day.IsNight || id is not ("site" or "search")) return;
            string key=$"{Day.CurrentDay} {(id=="site" ? page.id : id)} {today.hauled.Count}";
            if(key==tripTold) return;
            tripTold=key;
            string line=FormattableString.Invariant($"TRIP day {Day.CurrentDay}, {Day.PhaseTimeRemaining:0} s of light, sent to {page.id}, {(State.CartHome ? "cart at home" : "cart out there")}: ")+State.TestTrips(Feet);
            Write(line);
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),line+"\n");
        }

        static string Sort_(string goal) => goal.Split('/')[0] switch
        {
            "site" or "cart" or "park" or "home" or "push" => "road",
            "load" => "loading",
            "search" or "gather" or "crate" => "searching",
            "evening" or "wait" or "quiet" => "standing",
            "power" or "dry" or "can" or "fuel" => "fuel",
            "talk" => "talk",
            _ => "home work"
        };

        static string Line_(LedgerPage s)
        {
            string List(string name,List<string> all) => all.Count==0 ? "" : $", {name} {all.Count} ({string.Join(", ",all)})";
            return FormattableString.Invariant($"day {s.day}{(s.night ? "n" : " ")} {s.seconds,4:0} s: ${s.cash} at first, due {s.due}, earned {s.earned}, paid {s.paid}, spent {s.spent}, parts {s.parts}>{s.partsLeft}, fuel {s.fuel:0}>{s.fuelLeft:0}")+
                List("hauled",s.hauled)+List("mended",s.mended)+List("sold",s.sold)+List("bought",s.bought)+List("LOST",s.lost)+
                (s.hits>0 ? $", {s.hits} wounds" : "")+(s.deaths>0 ? ", DEAD" : "")+FormattableString.Invariant($", idle {s.idle:0} s. Time: ")+
                string.Join(", ",s.time.Where(p=>p.Value>=1).OrderByDescending(p=>p.Value).Take(12).Select(p=>FormattableString.Invariant($"{p.Key} {p.Value:0}")));
        }

        // Every wound and every death: when, where, in what state, what the line said and what he did.
        void Wounded(int hearts,bool dead)
        {
            var last=story.Where(p=>p.lasted>0 && p.at+p.lasted>told-20).Select(p=>FormattableString.Invariant($"{Math.Max(0,told-p.at):0} s ago {p.id} '{p.text}'"));
            string line=FormattableString.Invariant($"day {Day.CurrentDay}{(Day.IsNight ? "n" : "")}, {Day.PhaseTimeRemaining:0} s left of it, {(Indoors(Feet) ? "in the cabin" : AtHome ? "in the yard" : $"{Flat(Feet,State.Home.transform.position):0} m from home")}, {hearts} hearts before, fuel {State.TestFuel:0}, {State.Holes()}, act {State.ActNow}, he {doing}, {(Me.IsCrouching ? "crouching" : "upright")}. ")+string.Join(" > ",last);
            Write((dead ? "DEATH " : "WOUND ")+line);
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),$"   {(dead ? "DEATH" : "WOUND")} {line}\n");
        }

        void CloseSheet()
        {
            if(today==null) return;
            Write("LEDGER "+Line_(today));
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),$"{State.TestData.recipe.seed} {Line_(today)}\n");
            today=null;
        }

        void Campaigned(int code)
        {
            var run=Bank.CurrentRunState;
            string end=run is End.DebtPaidDecision or End.Extracted or End.Escaped ? "WON" : run==End.Defeated ? State.On("end/dead") ? "LOST: dead" : "LOST: could not pay" : "broken off";
            int Sum(Func<LedgerPage,int> f) => ledger.Sum(f);
            string line=FormattableString.Invariant($"{code}: {end} on day {Day.CurrentDay}{(Day.IsNight ? " at night" : "")}, first payment {(State.On("paid/3") ? "in time" : Day.CurrentDay<3 ? "-" : "MISSED")}, second {(State.On("paid/5") ? "in time" : Day.CurrentDay<5 ? "-" : "MISSED")}, ")+
                FormattableString.Invariant($"earned {Sum(s=>s.earned)}, paid {State.PaidIn} of {Bank.TargetDebt}, spent {Sum(s=>s.spent)}, hauled in {Sum(s=>s.hauled.Count)} trips, mended {Sum(s=>s.mended.Count)}, lost {Sum(s=>s.lost.Count)}, {Sum(s=>s.deaths)} deaths, idle {ledger.Sum(s=>s.idle):0} s, first piece mended after {Clocked(mendedBy)}, first sold after {Clocked(soldBy)}");
            campaigns.Add(line);
            Write("CAMPAIGN "+line);
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),"CAMPAIGN "+line+"\n");
            // What the money went to, and what became of the pieces.
            int Bought(Func<int,bool> price) => ledger.SelectMany(s=>s.bought).Select(b=>int.Parse(b.Substring(0,b.IndexOf(' ')),CultureInfo.InvariantCulture)).Where(price).Sum();
            int left=State.TestCargo.Count(Counts_)+(State.Word(CampaignState.OnBench) is {Length:>0} lies && Counts_(lies) ? 1 : 0)+
                LootItem.All.Count(i=>i && !i.IsInInventory && CampaignRules.CraftOf(i.Prefab)!=CampaignRules.Craft.None && Flat(i.transform.position,State.Home.transform.position)<20);
            int stolen=ledger.SelectMany(s=>s.lost).Where(l=>!l.StartsWith("to the collector")).Sum(l=>l.Split(' ').Length),given=ledger.SelectMany(s=>s.lost).Where(l=>l.StartsWith("to the collector")).Sum(l=>l.Split(' ').Length-3);
            string money=FormattableString.Invariant($"MONEY {code}: earned per day {string.Join(" ",ledger.GroupBy(s=>s.day).Select(g=>g.Sum(s=>s.earned)))}; fuel {Bought(p=>p is >=60 and <100)}, medkits {Bought(p=>p==100)}, other {Bought(p=>p is <60 or >100)}; pieces: home {broughtHome}, mended {Sum(s=>s.mended.Count)}, sold {ledger.SelectMany(s=>s.sold).Count(x=>!x.StartsWith("small"))}, to the collector {given}, stolen {stolen}, unsold {left}");
            Write(money);
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),money+"\n");
            // What was bought and never used.
            var eve=ledger.LastOrDefault(l=>l.day==CampaignRules.Nights && l.night);
            int Unused(string prefab) => LootItem.All.Count(i=>Named(i,prefab));
            string waste=FormattableString.Invariant($"WASTE {code}: fuel in the tank at the last dawn {(eve!=null ? eve.fuelLeft : -1):0}, at the dawns before {string.Join(" ",ledger.Where(l=>l.night && l.day<CampaignRules.Nights).Select(l=>l.fuelLeft.ToString("0",CultureInfo.InvariantCulture)))}; cans never opened {Unused("Canister")}, medkits never used {Unused("Medkit")}");
            Write(waste);
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),waste+"\n");
            // Where the seconds of each day went.
            string hours="";
            foreach(var g in ledger.Where(s=>!s.night))
            {
                var sums=new Dictionary<string,float>();
                foreach(var t in g.time) { string k=Sort_(t.Key); sums[k]=sums.TryGetValue(k,out float had) ? had+t.Value : t.Value; }
                hours+=FormattableString.Invariant($"HOURS {code} day {g.day}, {g.seconds:0} s: ")+string.Join(", ",sums.OrderByDescending(k=>k.Value).Select(k=>FormattableString.Invariant($"{k.Key} {k.Value:0}")))+"\n";
            }
            Note(hours);
            File.AppendAllText(Path.Combine(folder,"ledger.txt"),hours);
            foreach(var s in ledger) Note(Line_(s));
        }
    }

    public sealed partial class CampaignState
    {
        internal string TestTrips(Vector3 here)
        {
            var all=new StringBuilder();
            float light=clock.PhaseTimeRemaining;
            int room=CartBoards-CargoBoards;
            for(int i=1;i<=Den && i<Grid.locations.Length;i++)
            {
                int left=PiecesLeft(i),n=Mathf.Min(left,room);
                while(n>0 && light<Takes(here,i,n)+Margin) n--;
                all.Append(FormattableString.Invariant($"{i} {SiteName(i)} {Road(i):0} m, {left} left, {n} possible{(n>0 ? FormattableString.Invariant($" in {Takes(here,i,n):0} s worth {Load(i,n):0}") : "")}{(i==SleepsAt ? ", the wolf sleeps there" : "")}; "));
            }
            return all.ToString();
        }
    }
}
