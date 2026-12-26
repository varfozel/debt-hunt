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
    // What the debt may be, and whether the night is worth its name. Nobody here is a machine: he follows the goal line, but on crooked ways, he
    // stands and looks around before he touches anything, and he runs only every second stretch. Four of them: one stays in at night, one
    // fixes up everything before he sells it, one fetches a relic every night, one does both.
    internal sealed partial class CampaignAutotest
    {
        // One way out at night and back.
        sealed class Outing
        {
            public int code,day,hits,wolves,nth;                         // nth: which way of this night it is
            public string who="",end="still out",why="",pose="";         // why he ran at him, and what the player did at that moment
            // Seconds since he left the yard: the relic in his hand, the wolf comes to look, goes round him, runs at him. Metres: how far the
            // relic lay from the cabin, the wolf at that moment, the nearest he came, and where he was when the gate was reached.
            public float start,lasted,ducked,low,upright,got=-1,heard=-1,circled=-1,saw=-1,way=-1,atGot=-1,near=999,atHome=-1;
            public bool behind,shown;                                    // still after him at the gate
        }
        readonly List<Outing> trips=new();
        Outing trip;
        int tripHearts,tripCode;

        // What the wolf himself gives as the reason of a chase.
        string roused="";
        void Roused(string text)
        {
            int a=text.IndexOf("ТЕЛЕГРАФ (",StringComparison.Ordinal);
            if(a<0) return;
            a+=10;
            int b=text.IndexOf(") —",a,StringComparison.Ordinal);
            string why=b>a ? text.Substring(a,b-a) : text.Substring(a);
            roused=why.Replace("побіг","he ran while it circled").Replace("терпець урвався","it had circled long enough").Replace("близька дистанція","close by").Replace("світло ліхтарика","the lamp").Replace("гучний звук","a noise").Replace(" м)"," m)");
        }

        float gaitPace,trackAt;
        Vector3 gaitAt;
        readonly Queue<string> track=new();                             // twice a second: what the nearest wolf does, how far he is, and how far from the place where he ducked
        string Gait() => (Me.IsCrouching ? "creeps" : gaitPace>5.3f ? "runs" : gaitPace>.8f ? "walks" : "stands")+(Me.TryGetComponent(out PlayerFlashlight lamp) && lamp.IsOn ? " with the lamp on" : "")+
            (Count(CampaignState.Relics)>0 ? " with a relic" : "")+(crept ? $" {told-downAt:0} s after he ducked" : quietUntil>0 && told-quietUntil+4<20 ? $" {told-quietUntil+4:0} s after he got up" : "");

        int Fetched() => trips.Count(t=>t.code==tripCode && t.who==self.name && t.day==Day.CurrentDay && t.got>=0);

        void Shadow()
        {
            bool night=Day.IsNight;
            gaitPace=Mathf.Lerp(gaitPace,Mathf.Min(12,Flat(Feet,gaitAt)/Mathf.Max(.001f,Time.deltaTime)),.25f);
            gaitAt=Feet;
            // The week has to go on after everything is paid.
            if(lender && State.VisitDay>=CampaignRules.LastMorning && Bank.TargetDebt<50000) Bank.SetDebt(Bank.TargetDebt+50000);
            if(trip==null)
            {
                if(!night || AtHome || Body.IsDead || State.Aim.id is not ("relic" or "carry")) return;
                trip=new Outing {code=tripCode,who=self.name,day=Day.CurrentDay,start=told,wolves=Hunt.Out.Count()};
                track.Clear();
                trackAt=0;
                trip.nth=1+trips.Count(t=>t.code==trip.code && t.who==trip.who && t.day==trip.day);
                trips.Add(trip);
                tripHearts=Body.CurrentHearts;
            }
            float t=told-trip.start;
            trip.lasted=t;
            if(crept) { trip.low+=Time.deltaTime; if(!Me.IsCrouching) trip.upright+=Time.deltaTime; }
            if(Body.CurrentHearts<tripHearts) trip.hits+=tripHearts-Body.CurrentHearts;
            tripHearts=Body.CurrentHearts;
            float near=999;
            bool hot=false;
            foreach(var w in Hunt.Out)
            {
                near=Mathf.Min(near,Flat(w.transform.position,Feet));
                var s=w.CurrentState;
                if(trip.heard<0 && s is WerewolfState.Lured or WerewolfState.Investigate) trip.heard=t;
                if(trip.circled<0 && s==WerewolfState.Stalking) trip.circled=t;
                if(trip.saw<0 && s==WerewolfState.Alert && trip.pose=="") trip.pose=$"{Flat(w.transform.position,Feet):0} m away, he {Gait()}";
                if(!w.IsChasingPlayer) continue;
                hot=true;
                if(trip.saw<0) { trip.saw=t; trip.why=roused; if(trip.pose=="") trip.pose=$"{Flat(w.transform.position,Feet):0} m away, he {Gait()}"; }
            }
            trip.near=Mathf.Min(trip.near,near);
            if(told>=trackAt)
            {
                trackAt=told+.5f;
                var w=Hunt.Out.OrderBy(x=>Flat(x.transform.position,Feet)).FirstOrDefault();
                if(w) track.Enqueue($"{w.CurrentState.ToString().Substring(0,2)}{Flat(w.transform.position,Feet):0}{(crept ? $"/{Flat(w.transform.position,duckedAt):0}/{Flat(Feet,duckedAt):0}" : "")}{(Me.IsCrouching ? "" : gaitPace>5.3f ? "R" : "u")}");
                while(track.Count>70) track.Dequeue();
            }
            if(trip.saw>=0 && !trip.shown) { trip.shown=true; Note("track (state, metres to him / from the wolf to the place where he ducked / from him to that place, u upright, R running): "+string.Join(" ",track)); }
            int glow=Count(CampaignState.Relics);
            if(glow>0 && trip.got<0) { trip.got=t; trip.way=Flat(Feet,State.Home.transform.position); trip.atGot=near; }
            if(Body.IsDead) trip.end="dead";
            else if(!night) trip.end="dawn";
            else if(AtHome) { trip.end=glow>0 ? "home" : trip.got>=0 ? "lost it" : "without"; trip.atHome=near; trip.behind=hot; }
            else return;
            Write("trip  "+Told(trip));
            trip=null;
        }

        static string Told(Outing t)
        {
            string At(float s) => s<0 ? "   -" : FormattableString.Invariant($"{s,4:0}");
            return FormattableString.Invariant($"{t.code,6} {t.who,-8} night {t.day}: {t.wolves} out, relic {At(t.way)} m from the cabin after {At(t.got)} s with the wolf {At(t.atGot)} m away, ")+
                FormattableString.Invariant($"he comes to look {At(t.heard)} s, circles {At(t.circled)} s, runs at him {At(t.saw)} s, nearest {At(t.near)} m, at the gate {At(t.atHome)} m{(t.behind ? " BEHIND HIM" : "")}, {t.lasted,3:0} s{(t.ducked>0 ? $" ({t.ducked:0} s ducked)" : "")}, {t.hits} bites, {t.end}{(t.saw>=0 ? $" | {t.why}: {t.pose}" : "")}");
        }

        // Nobody walks out of the gate into the arms of a wolf that stands before it. He hears him and waits until he has gone.
        bool Lurks()
        {
            var home=State.Home.transform.position;
            return Hunt.Out.Any(w=>w.CurrentState is not (WerewolfState.Asleep or WerewolfState.GoingHome) && Flat(w.transform.position,home)<45);
        }

        // One heart left, and the screen has told him what gives one back: he orders a medkit when he is at home and uses it where he stands.
        IEnumerator Cares()
        {
            if(!self.heals || Body.CurrentHearts>=Body.MaxHearts || InTheShafts) return null;
            if(Count("Medkit")>0) return Bandage();
            if(!AtHome) return null;
            var home=State.Home.transform.position;
            if(State.TestItems.Values.FirstOrDefault(i=>i && !i.IsInInventory && Named(i,"Medkit") && Flat(i.transform.position,home)<State.Scenery.Ring) is LootItem kit && Fits(kit) && !refused.Contains(kit))
                return Fetch(kit,"his medkit");
            // On the last morning the collector stands in the yard, and every dollar is his.
            if(Day.CurrentDay>=CampaignRules.LastMorning) return null;
            return !Full && State.Sold(1) && Bank.CurrentMoney>=State.Price(1)+State.Price(0) && !orders.ContainsKey((Day.CurrentDay,Day.IsNight,1)) ? Order(1) : null;
        }

        // Only the nights, one after the other: he is healthy, the tank is full and everything is paid. The quick way to see how a rule of the
        // night plays: how often the relic brings the wolf, how often it costs a heart or the life.
        IEnumerable<Step> Hunted()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            foreach(string who in Players("hunted,ducks"))
                foreach(int code in Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : woods)
                {
                    yield return Chapter($"{code} {who}");
                    yield return Must($"{code} {who}: start",900,Enter(code));
                    tripCode=code;
                    for(int day=1;day<=CampaignRules.Nights;day++) yield return Do($"{code} {who}: night {day}",1200,NightByNight(day,who));
                    yield return Do($"{code} {who}: leave",120,LeaveIfInside());
                }
            yield return Do("the ways at night",30,Trails());
        }

        IEnumerator NightByNight(int day,string who)
        {
            guarded=true;
            Need($"it is day {day}",Day.CurrentDay==day && !Day.IsNight,$"day {Day.CurrentDay}, night {Day.IsNight}");
            yield return Until("he lives",20,()=>!Body.IsDead);
            if(State.Lies(Me))
            {
                CampaignKeys.On=true;
                for(float t=0;t<3 && State.Lies(Me);t+=Time.deltaTime) { CampaignKeys.Stick=Vector2.up; yield return null; }
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                Check("a step gets him up",!State.Lies(Me));
            }
            // Whoever has slept until dawn needs a moment until his eyes are over his feet again.
            yield return Wait(1.5f);
            Day.SetPaused(false);
            if(State.VisitDay-day<=1 && State.DueNow>0 && State.VisitDay<CampaignRules.LastMorning) yield return PayAhead();
            EmptyPockets();
            Inside();
            Body.RestoreHearts(Body.MaxHearts);
            State.TestLevel(CampaignState.BiteId(Me),0);                  // or his own growl gives him away in every night after the first bite
            State.TestTank(CampaignRules.TankSize);
            Day.ForceStartNight();
            yield return Frames(3);
            yield return Obeys(9999,who,day+1,false);
        }

        // What is worth fixing up waits for the evening, the generator and the door do not.
        IEnumerator Keeps()
        {
            doing="keeps it for the evening";
            if(!State.On(CampaignState.Power) && !State.On(CampaignState.Hostage) && !Day.IsNight)
            {
                string engine=State.Home.Socket("generator");
                var deed=State.TestFuel>1 ? Attend("starts the generator",engine,"") : Count("Canister")>0 ? Attend("fills the tank",engine,"Canister") :
                    Parcel() is LootItem can ? Fetch(can,"fuel") : Bank.CurrentMoney>=State.Price(0) && !Full ? Order(0) : null;
                if(deed!=null) { yield return deed; yield return Wait(.6f); yield break; }
            }
            yield return ByHead(new CampaignState.Goal("evening","",HudIcon.Moon));
        }

        IEnumerable<Step> Balance()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            var codes=Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : woods;
            int dawn=Argument("-dhdawn",CampaignRules.LastMorning);
            foreach(int code in codes)
                foreach(string who in Players("stays,mends,fetches,both"))
                {
                    yield return Chapter($"{code} {who}");
                    yield return Must($"{code} {who}: start",900,Enter(code,welcome:true));
                    tripCode=code;
                    var home=State.Home.transform.position;
                    var away=State.Spots.Select(s=>Flat(s.at,home)).OrderBy(d=>d).ToArray();
                    Note(FormattableString.Invariant($"{code}: the cart stands {(State.Scenery.Cart ? Flat(State.Scenery.Cart.position,home) : -1):0} m from the cabin"));
                    Note(FormattableString.Invariant($"{code}: {away.Length} small places, the nearest {string.Join(" ",away.Take(8).Select(d=>d.ToString("0")))} m, within 60 m {away.Count(d=>d<60)}, 100 m {away.Count(d=>d<100)}, 150 m {away.Count(d=>d<150)}, 220 m {away.Count(d=>d<220)}, ")+
                        FormattableString.Invariant($"to the nearest neighbour {State.Spots.Select(s=>State.Spots.Where(o=>o.at!=s.at).Min(o=>Flat(o.at,s.at))).OrderBy(d=>d).ElementAt(away.Length/2):0} m in the middle"));
                    yield return Do($"{code} {who}: six days and nights",7200,natures.First(n=>n.name==who).plans ? Live(who,true,dawn) : Obeys(99999,who,dawn));
                    yield return Do($"{code} {who}: the book",30,Kept_(code,who));
                    yield return Do($"{code} {who}: leave",120,LeaveIfInside());
                }
            yield return Do("every day and every night",30,Phases());
            yield return Do("what the debt may be",30,PriceOfIt());
            yield return Do("the ways at night",30,Trails());
        }

        IEnumerator Kept_(int code,string who)
        {
            yield return null;
            weeks.Add(new Purse {code=code,who=who,debt=State ? Bank.TargetDebt : 0,leaves=diary.ToList()});
            Tale($"{code}_{who}",false);
            Note(Told(weeks[^1]));
            int spent=State.TestData.earned+diary.Sum(l=>l.lent)-Bank.CurrentMoney-State.PaidIn;
            Note(FormattableString.Invariant($"{code} {who}: earned {State.TestData.earned}, in the box {Bank.CurrentMoney}, paid in {State.PaidIn}, spent {spent}, {story.Count(p=>p.id.StartsWith("search/") && p.end=="done")} small places, ")+
                FormattableString.Invariant($"{diary.Sum(l=>l.mended)} things fixed up for {diary.Sum(l=>l.gain)} in {diary.Sum(l=>l.bench):0} s, {diary.Sum(l=>l.walked)/1000:0.0} km, {diary.Sum(l=>l.deaths)} deaths"));
            Note($"{code} {who}: the money came from "+Whence(diary));
            Note(FormattableString.Invariant($"{code} {who}: {diary.Sum(l=>l.fuel)} for fuel ({string.Join(" ",diary.GroupBy(l=>l.day).Select(g=>g.Sum(l=>l.fuel)))}), without current ")+
                string.Join(", ",diary.Where(l=>l.night).Select(l=>FormattableString.Invariant($"night {l.day} {l.dark:0} of {l.seconds:0} s{(l.choked>0 ? $" ({l.choked:0} choked)" : "")}{(l.deaths>0 ? " DEAD" : "")}"))));
        }

        // The cash he has earned by each dawn, and the dawn by which a debt of that size could have been paid.
        IEnumerator PriceOfIt()
        {
            yield return null;
            var text=new StringBuilder("earned by the dawn of day     2     3     4     5     6     7\n");
            var csv=new StringBuilder("who;forest;dawn2;dawn3;dawn4;dawn5;dawn6;dawn7;places;mended;gain;bench_s;deaths\n");
            foreach(var group in weeks.GroupBy(w=>w.who))
            {
                foreach(var w in group)
                {
                    text.Append(FormattableString.Invariant($"{w.who,-10} {w.code,8}       ")).Append(string.Concat(Enumerable.Range(2,6).Select(d=>$"{By(w,d),6}"))).Append('\n');
                    csv.Append(FormattableString.Invariant($"{w.who};{w.code};{string.Join(";",Enumerable.Range(2,6).Select(d=>By(w,d)))};{w.leaves.Sum(l=>l.spots)};{w.leaves.Sum(l=>l.mended)};{w.leaves.Sum(l=>l.gain)};{w.leaves.Sum(l=>l.bench):0};{w.leaves.Sum(l=>l.deaths)}\n"));
                }
                string Line(string name,Func<IEnumerable<int>,double> how) => $"{group.Key,-10} {name,8}       "+string.Concat(Enumerable.Range(2,6).Select(d=>$"{how(group.Select(w=>By(w,d))),6:0}"))+"\n";
                text.Append(Line("lowest",v=>v.Min())).Append(Line("MEAN",v=>v.Average())).Append(Line("highest",v=>v.Max()));
                foreach(int debt in new[]{2400,2800,3200,3600,4000,4400,4800,5600})
                    text.Append(FormattableString.Invariant($"{group.Key,-10} a debt of {debt} is earned by the dawn of day {string.Join(", ",group.Select(w=>Enumerable.Range(2,6).FirstOrDefault(d=>By(w,d)>=debt) is >0 and var on ? on.ToString() : "never"))}\n"));
            }
            // What is left of it after fuel, tools and the rangers: the money a debt could be paid with.
            text.Append("in the box or paid in by dawn    2     3     4     5     6     7\n");
            foreach(var group in weeks.GroupBy(w=>w.who))
            {
                foreach(var w in group) text.Append(FormattableString.Invariant($"{w.who,-10} {w.code,8}       ")).Append(string.Concat(Enumerable.Range(2,6).Select(d=>$"{Cash(w,d),6}"))).Append('\n');
                text.Append($"{group.Key,-10} {"MEAN",8}       "+string.Concat(Enumerable.Range(2,6).Select(d=>$"{group.Average(w=>Cash(w,d)),6:0}"))+"\n");
                foreach(int debt in new[]{2400,2600,2800,3000,3200,3600})
                    text.Append(FormattableString.Invariant($"{group.Key,-10} a debt of {debt} could be paid by the dawn of day {string.Join(", ",group.Select(w=>Enumerable.Range(2,6).FirstOrDefault(d=>Cash(w,d)>=debt) is >0 and var on ? on.ToString() : "never"))}\n"));
            }
            // Where it came from, on the average and with the one who had least.
            var parts=new StringBuilder("who;forest;dawn;earned;"+string.Join(";",sources.Select(k=>k.Replace(' ','_')))+"\n");
            foreach(var group in weeks.GroupBy(w=>w.who))
                for(int d=2;d<=CampaignRules.LastMorning;d++)
                {
                    int dawn=d;
                    IEnumerable<Leaf> Till(Purse w) => w.leaves.Where(l=>l.day<dawn);
                    foreach(var w in group) parts.Append($"{w.who};{w.code};{d};{By(w,d)};{string.Join(";",sources.Select(k=>From(Till(w),k)))}\n");
                    var least=group.OrderBy(w=>By(w,dawn)).First();
                    text.Append(FormattableString.Invariant($"{group.Key} by the dawn of day {d}: mean {group.Average(w=>By(w,dawn)):0} ("))
                        .Append(string.Join(", ",sources.Select(k=>FormattableString.Invariant($"{k} {group.Average(w=>From(Till(w),k)):0}"))))
                        .Append($"); the weakest {least.code} with {By(least,d)}: {Whence(Till(least))}\n");
                }
            File.WriteAllText(Path.Combine(folder,"sources.csv"),parts.ToString());
            foreach(string line in text.ToString().Split('\n')) if(line.Length>0) Note(line);
            File.WriteAllText(Path.Combine(folder,"balance.txt"),text.ToString());
            File.WriteAllText(Path.Combine(folder,"balance.csv"),csv.ToString());
        }

        IEnumerator Trails()
        {
            yield return null;
            var csv=new StringBuilder("who;forest;night;wolves;relic_m;got_s;wolf_at_got_m;looks_s;circles_s;runs_s;nearest_m;at_gate_m;behind;lasted_s;bites;end;nth;ducked_s\n");
            foreach(var t in trips)
                csv.Append(FormattableString.Invariant($"{t.who};{t.code};{t.day};{t.wolves};{t.way:0};{t.got:0};{t.atGot:0};{t.heard:0};{t.circled:0};{t.saw:0};{t.near:0};{t.atHome:0};{(t.behind ? 1 : 0)};{t.lasted:0};{t.hits};{t.end};{t.nth};{t.ducked:0}\n"));
            File.WriteAllText(Path.Combine(folder,"trips.csv"),csv.ToString());
            foreach(var night in trips.Where(t=>t.got>=0).GroupBy(t=>(t.who,t.day)).OrderBy(g=>g.Key))
            {
                string Mean(IEnumerable<float> v) { var a=v.Where(x=>x>=0).ToArray(); return a.Length==0 ? "-" : a.Average().ToString("0"); }
                Note(FormattableString.Invariant($"{night.Key.who}, night {night.Key.day}: {night.Count()} ways with a relic, the wolf came to look on {night.Count(t=>t.heard>=0)} (after {Mean(night.Select(t=>t.heard))} s), circled on {night.Count(t=>t.circled>=0)}, ")+
                    FormattableString.Invariant($"ran at him on {night.Count(t=>t.saw>=0)} (after {Mean(night.Select(t=>t.saw))} s), nearest {Mean(night.Select(t=>t.near))} m, at the gate {Mean(night.Select(t=>t.atHome))} m, {night.Count(t=>t.behind)} times still behind him, {night.Sum(t=>t.hits)} bites, {night.Count(t=>t.end=="dead")} deaths"));
            }
        }
    }
}
