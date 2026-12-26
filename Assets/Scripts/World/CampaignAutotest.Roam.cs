using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using End=GameManager.RunState;

namespace DebtHunt.World
{
    // What the living player does in the forest between the big places: looks around, searches what shows a question mark, looks for the lights
    // of the night, mends his finds at the workbench. And the ledger: what a week brings to whom.
    internal sealed partial class CampaignAutotest
    {
        // --- what he has seen of the forest ----------------------------------------------------------------------------

        const float MarkFar=70;                                          // so far away he sees the question mark of a small place
        readonly HashSet<int> marked=new(),hopeless=new();
        readonly List<Vector3> ways=new();                               // points on the roads and between them where he has something to look for
        readonly List<bool> been=new();
        readonly Dictionary<LootItem,int> atBench=new();
        bool lender;
        // Lazy legs run only from something or when it gets dark.
        bool Hurries => !self.walks || Threat() || !AtHome && Day.PhaseTimeRemaining<WayHome+20;
        static string SpotId(int i) => CampaignState.SpotKey+i;
        // Relics of the night are dust in the morning.
        static bool Dust(string id) => id.StartsWith(CampaignState.RelicKey,StringComparison.Ordinal);
        int Glowing() => Enumerable.Range(0,PlayerInventory.SlotCount).Count(i=>Named(Bag.GetSlot(i),CampaignState.Relics));

        // A new life: he knows nothing yet.
        void Forget()
        {
            marked.Clear();
            hopeless.Clear();
            atBench.Clear();
            ways.Clear();
            been.Clear();
            void Way(Vector3 p)
            {
                float edge=State.Grid.size*.5f-45;
                if(Mathf.Abs(p.x)>edge || Mathf.Abs(p.z)>edge || !State.Ground(p,out var floor) || ways.Any(w=>Flat(w,floor)<45)) return;
                if(Hunt.Ready && Flat(floor,Hunt.Lair)<45) return;        // the den is no place for a walk
                ways.Add(floor);
                been.Add(false);
            }
            foreach(var road in State.Grid.routes)
                for(int i=1;i<road.points.Length;i++)
                {
                    float length=Flat(road.points[i-1],road.points[i]);
                    for(float d=0;d<length;d+=15) Way(Vector3.Lerp(road.points[i-1],road.points[i],d/length));
                }
            float half=State.Grid.size*.5f;
            for(float x=-half+60;x<half;x+=80) for(float z=-half+60;z<half;z+=80) Way(new Vector3(x,0,z));
        }

        // Twice in every step or so: what shows itself here.
        void LookAround()
        {
            var at=Feet;
            for(int i=0;i<State.Spots.Count;i++)
                if(!marked.Contains(i) && !State.Searched(i) && Flat(State.Spots[i].at,at)<MarkFar) marked.Add(i);
            for(int i=0;i<ways.Count;i++) if(!been[i] && Flat(ways[i],at)<45) been[i]=true;
        }

        // Dusk: lights may be anywhere round the cabin. Dawn: near the cabin somebody may have left something new.
        void NewLight()
        {
            marked.RemoveWhere(i=>State.Searched(i));
            var home=State.Home.transform.position;
            for(int i=0;i<ways.Count;i++) if(Day.IsNight || Flat(ways[i],home)<240) been[i]=false;
        }

        // Where he could go for them. The big places have their own list.
        void SmallPlaces(Action<string,float,Vector3,float,Func<IEnumerator>> offer)
        {
            float room=Full ? .4f : 1;
            foreach(int i in marked)
            {
                if(State.Searched(i) || hopeless.Contains(i)) continue;
                var spot=State.Spots[i];
                int one=i;
                offer("searches: "+WorldSpots.Name(spot.kind),130*room,spot.at,6,()=>Rummage(one));
            }
            bool night=Day.IsNight;
            var home=State.Home.transform.position;
            var ring=CampaignRules.RelicRing(Day.CurrentDay);
            for(int i=0;i<ways.Count;i++)
            {
                if(been[i]) continue;
                float far=Flat(ways[i],home);
                if(night && (far<ring.from-40 || far>ring.to+40)) continue;
                var to=ways[i];
                offer(night ? "looks for a light" : "looks around",(night ? 110 : 75)*room,to,0,()=>Wander(to));
            }
        }

        IEnumerator Wander(Vector3 to)
        {
            doing=Day.IsNight ? "looks for a light" : "looks around";
            int known=marked.Count,lying=seen.Count;
            yield return March(to,6,()=>BrokenByDay() is {Length: >0} why ? why : marked.Count>known || seen.Count>lying ? "something" : "",90);
            if(halted is "no way" or "too long") for(int i=0;i<ways.Count;i++) if(Flat(ways[i],to)<1) been[i]=true;
        }

        // --- by hand ------------------------------------------------------------------------------------------------------

        IEnumerator Rummage(int i)
        {
            var spot=State.Spots[i];
            string name=WorldSpots.Name(spot.kind);
            doing="searches: "+name;
            var d=Device(SpotId(i));
            if(!d) { hopeless.Add(i); Check("every small place can be used",false,$"{SpotId(i)} {name} at {Spot3(spot.at)}"); yield break; }
            yield return Touch(d,null,KeyCode.E,()=>State.Searched(i));
            if(State.Searched(i))
            {
                marked.Remove(i);
                if(leaf!=null) leaf.spots++;
                yield return Wait(.6f);
                Glance();
                yield break;
            }
            if(halted is "wolf" or "dead" or "over" or "late") yield break;
            hopeless.Add(i);
            Check("every small place can be searched",false,$"{SpotId(i)} {name} at {Spot3(spot.at)}, he stands at {Spot3(Feet)}: {halted}",false);
        }

        // Worth a minute of his time at the bench, by day only what is dear.
        bool ToMend(out int slot)
        {
            slot=-1;
            if(!self.bench || State.CollectorHere && Bank.CurrentMoney<State.DueNow) return false;
            int best=self.greedy ? BenchFrom : self.all ? 1 : Day.IsNight ? 25 : 55;
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var item=Bag.GetSlot(i);
                if(!item || atBench.ContainsKey(item) || !CampaignRules.Mendable(Plain(item)) || State.Worth(item)<best) continue;
                best=State.Worth(item);
                slot=i;
            }
            return slot>=0;
        }
        static string Plain(LootItem item) => item.name.Replace("(Clone)","").Trim();

        IEnumerator Mend(int slot)
        {
            var item=Bag.GetSlot(slot);
            atBench[item]=0;
            doing="mends "+Plain(item);
            int worth=State.Worth(item);
            float since=Time.time;
            yield return Touch(Device(State.Home.Socket("sale")),()=>Bag.SelectSlot(slot),KeyCode.R);
            if(halted!="") yield break;
            for(float t=0;t<1.5f && !(CampaignToil.On && CampaignToil.Bench);t+=Time.deltaTime) yield return null;
            if(!Check("the bench takes it",CampaignToil.On && CampaignToil.Bench,$"{Plain(item)} worth ${worth}",false)) yield break;
            yield return Blows();
            yield return Frames(3);
            if(leaf==null) yield break;
            leaf.bench+=Time.time-since;
            if(item && State.Worth(item)>worth) { leaf.mended++; leaf.gain+=State.Worth(item)-worth; }
        }

        // He watches the needle and strikes. Some blows go wrong, as with everybody.
        IEnumerator Blows()
        {
            int blow=-1;
            bool sure=true;
            for(float t=0;t<30 && CampaignToil.On && CampaignToil.Bench && Broken()=="";t+=Time.deltaTime)
            {
                if(CampaignToil.Blow!=blow) { blow=CampaignToil.Blow; sure=luck.NextDouble()<self.hand; yield return Wait(.25f); continue; }
                if(InZone(CampaignToil.Needle)==sure) { CampaignKeys.Strike(KeyCode.R); yield return Frames(2); }
                yield return null;
            }
        }
        readonly System.Random luck=new(7);
        // The zone may lie across the top of the ring.
        static bool InZone(float needle)
        {
            float wide=Mathf.Repeat(CampaignToil.To-CampaignToil.From,1),at=Mathf.Repeat(needle-CampaignToil.From,1);
            return at>wide*.15f && at<wide*.85f;
        }

        // --- what a week brings --------------------------------------------------------------------------------------------

        // The collector is about to count and something is missing. For the ledger the week goes on.
        void Lend()
        {
            if(!lender || State.Visit!=CampaignState.Call.Waiting || State.CollectorLeft>2.5f) return;
            int missing=State.DueNow-Bank.CurrentMoney;
            if(missing<=0) return;
            Bank.AddMoney(missing);
            leaf.lent+=missing;
        }

        sealed class Purse { public int code; public string who; public int debt; public List<Leaf> leaves; }
        readonly List<Purse> weeks=new();
        static readonly int[] woods={8651,111,103,24489,777,888};

        // How much a careful, a bold and a lazy player earn per day in several forests. No test: the debts are set by these numbers.
        IEnumerable<Step> Income()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            var codes=Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : woods;
            foreach(int code in codes)
                foreach(string who in Players("careful,lazy,bold"))
                {
                    yield return Chapter($"{code} {who}");
                    yield return Must($"{code} {who}: start",900,Enter(code,welcome:true));
                    yield return Do($"{code} {who}: seven mornings",7200,Live(who,true));
                    yield return Do($"{code} {who}: the diary",30,Booked(code,who));
                    yield return Do($"{code} {who}: leave",120,LeaveIfInside());
                }
            yield return Do("what a week brings",30,Ledgers());
        }

        IEnumerator Booked(int code,string who)
        {
            weeks.Add(new Purse {code=code,who=who,debt=State ? Bank.TargetDebt : 0,leaves=diary.ToList()});
            yield return Written($"{code}_{who}");
            Note(Told(weeks[^1]));
        }

        static int By(Purse w,int dawn) => w.leaves.Where(l=>l.day<dawn).Sum(l=>l.earned);
        // What he has not spent: in the box, or already with the collector.
        static int Cash(Purse w,int dawn) => (w.leaves.LastOrDefault(l=>l.day<dawn)?.left ?? 0)+w.leaves.Where(l=>l.day<dawn).Sum(l=>l.paid-l.lent);
        static string Told(Purse w)
        {
            var text=new StringBuilder(FormattableString.Invariant($"week  {w.code,6} {w.who,-8}"));
            for(int day=1;day<=CampaignRules.Nights;day++)
            {
                int Of(bool night) => w.leaves.Where(l=>l.day==day && l.night==night).Sum(l=>l.earned);
                text.Append(FormattableString.Invariant($" {Of(false),5}+{Of(true),-4}"));
            }
            text.Append(FormattableString.Invariant($" | by the visits {By(w,3),5} {By(w,5),5} {By(w,CampaignRules.LastMorning),5} | {w.leaves.Sum(l=>l.spots),3} places {w.leaves.Sum(l=>l.relics),2} relics {w.leaves.Sum(l=>l.jobs)} jobs, mended for {w.leaves.Sum(l=>l.gain)}, {w.leaves.Sum(l=>l.deaths)} deaths, {w.leaves.Sum(l=>l.hits)} hits, short by {w.leaves.Sum(l=>l.lent)}"));
            return text.ToString();
        }

        IEnumerator Ledgers()
        {
            Note("week   code  who      day 1      day 2      day 3      day 4      day 5      day 6      earned by day and by night");
            foreach(var w in weeks.OrderBy(w=>w.who,StringComparer.Ordinal).ThenBy(w=>w.code)) Note(Told(w));
            var csv=new StringBuilder("code;who;day;night;earned;spots;relics;jobs;wages;mended;gain;deaths;hits;walked;seconds;short\n");
            foreach(var w in weeks)
                foreach(var l in w.leaves)
                    csv.Append(string.Join(";",new object[]{w.code,w.who,l.day,l.night ? 1 : 0,l.earned,l.spots,l.relics,l.jobs,l.wages,l.mended,l.gain,l.deaths,l.hits,Mathf.Round(l.walked),Mathf.Round(l.seconds),l.lent}
                        .Select(o=>Convert.ToString(o,CultureInfo.InvariantCulture)))).Append('\n');
            File.WriteAllText(Path.Combine(folder,"income.csv"),csv.ToString());
            foreach(var group in weeks.GroupBy(w=>w.who))
                foreach(var (name,dawn) in new[]{("dawn of day 3",3),("dawn of day 5",5),("the last morning",CampaignRules.LastMorning)})
                {
                    var all=group.Select(w=>By(w,dawn)).OrderBy(x=>x).ToArray();
                    Measure($"{group.Key}: earned by {name}, least",all[0],"$");
                    Measure($"{group.Key}: earned by {name}, middle",all[all.Length/2],"$");
                    Measure($"{group.Key}: earned by {name}, most",all[^1],"$");
                }
            Check("every week has come to its end",weeks.All(w=>w.leaves.Any(l=>l.day==CampaignRules.LastMorning)),
                string.Join(", ",weeks.Where(w=>!w.leaves.Any(l=>l.day==CampaignRules.LastMorning)).Select(w=>$"{w.code} {w.who}")));
            yield break;
        }
    }
}
