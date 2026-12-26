using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using End=GameManager.RunState;

namespace DebtHunt.World
{
    // The book of a week, one line for every day and every night: where the money came from, what the seconds went into, how far he went, what
    // it cost him, and what the wolf did at the house. It only looks. The lines have the same names in every build, so two builds can be compared.
    internal sealed partial class CampaignAutotest
    {
        // --- where the money comes from --------------------------------------------------------------------------------

        // What leaves his pockets or the cart in the moment in which the cash box fills has been sold.
        sealed class Ware { public LootItem item; public string name,kind; public int value,mended; }
        static readonly string[] sources={"small places","big places","relics","jobs","safe","finds","bench","double price","tools at the start","other"};
        const string SmallBy="small: ",BigBy="big: ";
        static string Coarse(string fine) => fine.StartsWith(SmallBy,StringComparison.Ordinal) ? sources[0] : fine.StartsWith(BigBy,StringComparison.Ordinal) ? sources[1] :
            Array.IndexOf(sources,fine)>=0 ? fine : "other";
        readonly Ware[] carried=new Ware[PlayerInventory.SlotCount];
        readonly List<Ware> boards=new(),gone=new();
        readonly Dictionary<string,string> lifted=new();                 // taken off the cart again: where that had come from
        readonly List<LootItem> goldAtHome=new();                        // laid down in the cabin, it waits for the collector
        int hadEarned;

        void Unpacked()
        {
            hadEarned=State.TestData.earned;
            Array.Clear(carried,0,carried.Length);
            boards.Clear();
            lifted.Clear();
            goldAtHome.Clear();
            spending=wasDoing="";
            tankWas=State.TestFuel;
            doorWas=false;
            houseOut=99;
            sinceStart=0;
            nextMark=0;
        }

        // The id of a thing says where it has come from.
        string SourceOf(LootItem item,string name)
        {
            string id=item ? State.TestItems.FirstOrDefault(p=>p.Value==item).Key : null;
            bool Of(string key) => id.StartsWith(key,StringComparison.Ordinal);
            if(id==null || Of("made/")) return lifted.TryGetValue(name,out var from) ? from : id!=null && name=="Loot_GoldBar" && State.SafeOpen ? "safe" : "other";
            if(Of(CampaignState.RelicKey)) return "relics";
            if(Of(CampaignState.SpotKey)) return SmallBy+WorldSpots.Name(State.Spots[int.Parse(id.Split('/')[1])].kind);
            if(id==State.Home.Socket("tools")) return "tools at the start";
            if(Of("find/")) return "finds";
            foreach(var site in State.Grid.locations) if(site && Of(site.Id+"/")) return BigBy+CampaignState.PlaceName(site.kind);
            return "other";
        }

        Ware Weighed(string name,int mended,LootItem item) =>
            new() {item=item,name=name,kind=SourceOf(item,name),mended=mended,value=State.TestPrefabs.TryGetValue(name,out var model) && model.CanBeSold ? model.Value : 0};

        void Origins()
        {
            int gained=State.TestData.earned-hadEarned;
            hadEarned+=gained;
            gone.Clear();
            for(int i=0;i<carried.Length;i++)
            {
                var item=Bag.GetSlot(i);
                var was=carried[i];
                if(item && was!=null && was.item==item) { was.mended=item.mended; continue; }
                if(was!=null) gone.Add(was);
                carried[i]=item ? Weighed(Plain(item),item.mended,item) : null;
            }
            if(gone.Count>0) gone.RemoveAll(w=>w.item && Array.Exists(carried,c=>c!=null && c.item==w.item));
            var cargo=State.TestCargo;
            if(cargo.Count!=boards.Count)
            {
                int k=0;
                var left=new List<Ware>();
                foreach(var w in boards)
                    if(k<cargo.Count && cargo[k]==(w.mended==0 ? w.name : w.name+"|"+w.mended)) { left.Add(w); k++; }
                    else { gone.Add(w); if(gained<=0) lifted[w.name]=w.kind; }
                for(;k<cargo.Count;k++)
                {
                    int bar=cargo[k].IndexOf('|');
                    string name=bar<0 ? cargo[k] : cargo[k].Substring(0,bar);
                    int n=gone.FindLastIndex(w=>w.name==name);
                    left.Add(n>=0 ? gone[n] : Weighed(name,bar<0 ? 0 : int.Parse(cargo[k].Substring(bar+1)),null));
                    if(n>=0) gone.RemoveAt(n);
                }
                boards.Clear();
                boards.AddRange(left);
            }
            if(gained<=0) return;
            string twice=State.DoubleToday;
            int rest=gained;
            void Adds(string kind,int sum) { if(sum==0) return; leaf.from[kind]=(leaf.from.TryGetValue(kind,out int n) ? n : 0)+sum; rest-=sum; }
            // The radio pays in the moment in which the work is done. What he has handed over for it has not been sold.
            for(int i=0;i<2;i++) if(!hadWork[i] && State.WorkDone(i==1) && rest>=State.Work(i==1).pay) Adds("jobs",State.Work(i==1).pay);
            foreach(var w in gone)
            {
                bool gold=w.name=="Loot_GoldBar" && rest>=CampaignRules.GoldCredit; // the collector has taken it
                int one=gold ? CampaignRules.GoldCredit : w.value,whole=gold ? one : CampaignRules.Mended(one,w.mended);
                if(one<=0 || rest<one) continue;
                Adds(w.kind,one);
                Adds("bench",whole-one);
                if(gold || w.name!=twice) continue;
                Adds("double price",whole);
                leaf.doubled+=2*whole;
            }
            Adds(spending is "finds" or "jobs" ? spending : "other",rest);
        }
        static int From(IEnumerable<Leaf> some,string kind) => some.Sum(l=>l.from.Where(p=>Coarse(p.Key)==kind).Sum(p=>p.Value));
        static string Whence(IEnumerable<Leaf> some) => string.Join(", ",sources.Select(k=>$"{k} {From(some,k)}"));

        // --- what the seconds go into ----------------------------------------------------------------------------------

        string spending="",wasDoing="";
        LootItem reachFor;

        void Hours(float dt)
        {
            spending=Purpose();
            leaf.spent[spending]=(leaf.spent.TryGetValue(spending,out float n) ? n : 0)+dt;
            Marks_(dt);
        }

        string Purpose()
        {
            if(Body.IsDead) return "dead";
            if(CampaignTalk.On && State.Meeting) return "the talk";
            if(State.Lies(Me)) return "asleep";
            string now=reading && page!=null ? "goal "+page.id : doing;
            if(now==wasDoing && spending is not ("dead" or "the talk" or "asleep")) return spending;
            wasDoing=now;
            bool Does(string with) => now.StartsWith(with,StringComparison.Ordinal);
            if(Does("goal "))
            {
                string id=page.id;
                if(id.StartsWith("search/",StringComparison.Ordinal)) return SmallBy+WorldSpots.Name(State.Spots[int.Parse(id.Substring(7))].kind);
                return id switch
                {
                    "talk" => "the talk",
                    "take" => "tools at the start",
                    "gather" => page.mark is Vector3 at && State.TestItems.Values.Where(i=>i && !i.IsInInventory).OrderBy(i=>(i.transform.position-at).sqrMagnitude).FirstOrDefault() is LootItem one && one ?
                        SourceOf(one,Plain(one)) : "other",
                    "mend" => "bench",
                    "relic" => "relics",
                    "far" => "looking around",
                    "cart" or "load" => "the cart",
                    "sell" or "sell/first" or "sell/now" or "sell/relic" => "selling",
                    "pay" or "pay/now" or "short" => "paying",
                    "power" or "fuel" or "can" or "dry" or "dry/poor" => "fuel",
                    "home" or "home/full" or "carry" => "way home",
                    _ => "waiting"
                };
            }
            if(Does("picks up")) return reachFor ? SourceOf(reachFor,Plain(reachFor)) is "other" ? "fuel" : SourceOf(reachFor,Plain(reachFor)) : spending;
            if(Does("searches: ")) return SmallBy+now.Substring(10);
            if(Does("searches ")) return BigBy+now.Substring(9);
            if(Does("opens a crate, ")) return BigBy+now.Substring(15);
            if(Does("opens the find") || Does("looks for find")) return "finds";
            if(Does("mends ")) return "bench";
            if(Does("sells")) return "selling";
            if(Does("goes home")) return "way home";
            if(Does("orders") || Does("fills the tank") || Does("starts the gen") || Does("stops the gen") || Does("clears the fuel")) return "fuel";
            if(Does("does the work") || Does("waits for the saw") || Does("frees the log") || Does("listens") && !State.Meeting) return "jobs";
            if(Does("looks for a light")) return "relics";
            if(Does("looks around")) return "looking around";
            if(Does("looks for a number") || Does("opens the safe")) return "safe";
            if(Does("gives the collector") || Does("lays the gold")) return "paying";
            if(Does("flees") || Does("hides") || Does("keeps the lamp")) return "the wolf";
            if(Does("uses a medkit") || Does("brews")) return "healing";
            if(Does("fetches his backpack")) return "after a death";
            return now=="" ? "other" : "waiting";
        }

        // When he had so much, in the box and in gold bars at home: seconds since he could move, and what the clock of the day showed.
        static readonly int[] marks_={500,1000,1500,2000,2600,4200};
        float sinceStart;
        int nextMark;
        void Marks_(float dt)
        {
            sinceStart+=dt;
            if(nextMark>=marks_.Length) return;
            int has=State.TestData.earned+CampaignRules.GoldCredit*(goldAtHome.Count(b=>b && !b.IsInInventory)+(AtHome ? Count("Loot_GoldBar") : 0));
            for(;nextMark<marks_.Length && has>=marks_[nextMark];nextMark++)
            {
                float gone_=Lasts(Day.CurrentDay,Day.IsNight)-Day.PhaseTimeRemaining;
                string text=FormattableString.Invariant($"{State.TestData.recipe.seed} {self.name}: ${marks_[nextMark]} after {Clocked(sinceStart)}, {(Day.IsNight ? "night" : "day")} {Day.CurrentDay} at {Clocked(gone_)} (cash {State.TestData.earned}, {goldAtHome.Count+Count("Loot_GoldBar")} gold bars, {leaf.walked:0} m on foot)");
                Note(text);
                firsts.Add((self.name,State.TestData.recipe.seed,marks_[nextMark],sinceStart,Day.CurrentDay,gone_));
            }
        }
        readonly List<(string who,int code,int dollars,float seconds,int day,float clock)> firsts=new();

        // --- the wolf at the house -------------------------------------------------------------------------------------

        float tankWas,houseOut;
        bool doorWas;
        void AtTheHouse(float dt)
        {
            float tank=State.TestFuel;
            if(tank<tankWas) leaf.burnt+=tankWas-tank;
            tankWas=tank;
            var door=Device(State.Home.Socket("door"));
            bool broken=door && State.On(door.id+"/broken"),open=!door || door.opened || broken;
            if(broken && !doorWas) leaf.broke++;
            doorWas=broken;
            var home=State.Home.transform.position;
            float ring=State.Scenery.Ring;
            bool inside=!Body.IsDead && Indoors(Feet),near=false;
            foreach(var w in Hunt.Out)
            {
                var at=w.transform.position;
                float d=Flat(at,home);
                if(w.CurrentState is WerewolfState.Asleep or WerewolfState.Inactive || d>ring+12) continue;
                near=true;
                leaf.stood+=dt;
                string act=w.CurrentState.ToString();
                leaf.acts[act]=(leaf.acts.TryGetValue(act,out float n) ? n : 0)+dt;
                if(d<ring) leaf.yard+=dt;
                if(Indoors(at)) leaf.within+=dt;
                if(!inside || d>=ring) continue;
                if(open) leaf.danger+=dt;
                else leaf.held+=dt;
            }
            if(near && houseOut>5) leaf.came++;
            houseOut=near ? 0 : houseOut+dt;
        }

        // --- one line for a day or a night -----------------------------------------------------------------------------

        static string Quoted(IEnumerable<KeyValuePair<string,int>> some) => "{"+string.Join(",",some.OrderByDescending(p=>p.Value).Select(p=>$"\"{p.Key}\":{p.Value}"))+"}";
        static string Quoted(IEnumerable<KeyValuePair<string,float>> some) =>
            "{"+string.Join(",",some.Where(p=>p.Value>=.5f).OrderByDescending(p=>p.Value).Select(p=>FormattableString.Invariant($"\"{p.Key}\":{p.Value:0}")))+"}";

        void PhaseLine(Leaf l)
        {
            string line=FormattableString.Invariant($"{{\"build\":\"{Argument("-dhbuild") ?? ""}\",\"who\":\"{self.name}\",\"forest\":{State.TestData.recipe.seed},\"day\":{l.day},\"night\":{(l.night ? 1 : 0)},\"seconds\":{l.seconds:0},")+
                FormattableString.Invariant($"\"earned\":{l.earned},\"money\":{l.left},\"gold_bars_home\":{l.barsHome},\"paid\":{l.paid},\"lent\":{l.lent},\"dollars\":{Quoted(l.from)},\"spent_s\":{Quoted(l.spent)},")+
                FormattableString.Invariant($"\"metres\":{l.walked:0},\"hits\":{l.hits},\"hits_indoors\":{l.hurtIn},\"hits_in_the_yard\":{l.hurtYard},\"deaths\":{l.deaths},\"fuel_burnt\":{l.burnt:0},\"fuel_bought\":{l.fuel},\"tank\":{l.tankLeft},\"dark_s\":{l.dark:0},")+
                FormattableString.Invariant($"\"wolf\":{{\"came\":{l.came},\"stood_s\":{l.stood:0},\"in_the_yard_s\":{l.yard:0},\"in_the_cabin_s\":{l.within:0},\"door_broken\":{l.broke},\"door_held_s\":{l.held:0},\"danger_s\":{l.danger:0},")+
                FormattableString.Invariant($"\"near_him_s\":{l.near:0},\"circled_s\":{l.circled:0},\"chased_s\":{l.hunted:0},\"did_at_the_house\":{Quoted(l.acts)}}},\"small_places\":{l.spots},\"crates\":{l.opened},\"relics\":{l.relics},\"mended\":{l.mended},\"slept_s\":{l.slept:0},\"indoors_s\":{l.indoors:0}}}");
            Write("phase "+line);
            File.AppendAllText(Path.Combine(folder,"phases.jsonl"),line+"\n");
        }

        // Every day and every night on the average over the forests.
        IEnumerator Phases()
        {
            yield return null;
            foreach(var f in firsts.GroupBy(f=>(f.who,f.dollars)).OrderBy(g=>g.Key.who).ThenBy(g=>g.Key.dollars))
                Note(FormattableString.Invariant($"{f.Key.who}: ${f.Key.dollars} after {Clocked(f.Average(x=>x.seconds))} on the average ({f.Count()} forests: {string.Join(", ",f.OrderBy(x=>x.seconds).Select(x=>$"{x.code} {Clocked(x.seconds)}"))})"));
            foreach(var who in weeks.GroupBy(w=>w.who))
                foreach(var phase in who.SelectMany(w=>w.leaves).Where(l=>l.seconds>=5).GroupBy(l=>(l.day,l.night)).OrderBy(g=>g.Key))
                {
                    int n=phase.Count();
                    string Top(Func<Leaf,IEnumerable<KeyValuePair<string,float>>> of,int most) => string.Join(", ",phase.SelectMany(of).GroupBy(p=>p.Key).Select(g=>(g.Key,sum:g.Sum(p=>p.Value)/n)).OrderByDescending(p=>p.sum).Where(p=>p.sum>=1).Take(most)
                        .Select(p=>FormattableString.Invariant($"{p.Key} {p.sum:0}")));
                    Note(FormattableString.Invariant($"{who.Key}, {(phase.Key.night ? "night" : "day")} {phase.Key.day} ({n} forests, {phase.Average(l=>l.seconds):0} s): ${phase.Average(l=>l.earned):0}; dollars by source: {Top(l=>l.from.Select(p=>new KeyValuePair<string,float>(p.Key,p.Value)),9)}; ")+
                        FormattableString.Invariant($"seconds: {Top(l=>l.spent,9)}; {phase.Average(l=>l.walked):0} m, {phase.Average(l=>(float)l.hits):0.0} wounds, {phase.Sum(l=>l.deaths)} deaths in all, {phase.Average(l=>l.burnt):0} % of a tank burnt; ")+
                        FormattableString.Invariant($"the wolf at the house {phase.Average(l=>(float)l.came):0.0} times, {phase.Average(l=>l.stood):0} s ({Top(l=>l.acts,4)}), in the yard {phase.Average(l=>l.yard):0} s, door broken {phase.Sum(l=>l.broke)} times, ")+
                        FormattableString.Invariant($"somebody inside with nothing between them {phase.Average(l=>l.danger):0} s, with a shut door between them {phase.Average(l=>l.held):0} s, wounds indoors {phase.Sum(l=>l.hurtIn)}"));
                }
        }
    }
}
