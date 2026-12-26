using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace DebtHunt.World
{
    // Nobody walks a minute through nothing: the first two days of the strong player, once in an empty forest and once with the things beside the road.
    internal sealed partial class CampaignAutotest
    {
        sealed class Idleness { internal int code,day; internal bool night,empty; internal float seconds; internal Vector3 at; internal string why; }
        sealed class Happened { internal int code,day; internal bool night; internal RoadThing kind; internal float when,far,off,home; internal Vector3 at; }
        readonly List<Idleness> roadStretches=new();
        readonly List<Happened> happened=new();
        bool roadWatched;

        IEnumerable<Step> RoadDays()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            var codes=Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : woods.Take(3).ToArray();
            int dawn=Argument("-dhdawn",3);
            foreach(int code in codes)
                foreach(string who in Players("strong"))
                    foreach(bool empty in Argument("-dhfull",0)>0 ? new[]{false} : new[]{true,false})
                    {
                        string name=$"{code} {who} {(empty ? "before" : "after")}";
                        yield return Chapter(name);
                        yield return Must(name+": start",900,Enter(code,welcome:true));
                        tripCode=code;
                        yield return Do(name+": the days",3600,RoadDay(code,who,dawn,empty));
                        yield return Do(name+": leave",120,LeaveIfInside());
                    }
            yield return Do("what the roads are like",30,RoadTable());
        }

        IEnumerator RoadDay(int code,string who,int dawn,bool empty)
        {
            CampaignState.RoadEmpty=empty;
            CampaignState.RoadSeen=(kind,at,to)=>
            {
                var way=Me.transform.forward;
                happened.Add(new Happened {code=code,day=Day.CurrentDay,night=Day.IsNight,kind=kind,when=Time.time,at=at,far=Flat(at,Feet),
                    off=Vector3.Angle(Vector3.ProjectOnPlane(at-Feet,Vector3.up),Vector3.ProjectOnPlane(way,Vector3.up)),home=Flat(at,State.Home.transform.position)});
                Write(FormattableString.Invariant($"road  {code} day {Day.CurrentDay}{(Day.IsNight ? " night" : "")} {Day.PhaseTimeRemaining:0} s left: {kind} {Flat(at,Feet):0} m away, he is {Flat(Feet,State.Home.transform.position):0} m from the cabin"));
            };
            roadWatched=true;
            StartCoroutine(RoadWatch(code,empty));
            yield return natures.First(n=>n.name==who).plans ? Live(who,true,dawn) : Obeys(99999,who,dawn);
            roadWatched=false;
            yield return null;
            CampaignState.RoadSeen=null;
            CampaignState.RoadEmpty=false;
        }

        IEnumerator RoadWatch(int code,bool empty)
        {
            float last=0;
            var at=Vector3.zero;
            while(roadWatched && State && Me)
            {
                float now=State.TestQuiet(Me);
                if(now<last-3) roadStretches.Add(new Idleness {code=code,day=Day.CurrentDay,night=Day.IsNight,empty=empty,seconds=last,at=at,why=State.TestWhy(Me)});
                last=now;
                at=Feet;
                yield return null;
            }
        }

        IEnumerator RoadTable()
        {
            yield return null;
            var text=new StringBuilder("seconds on the move with nothing: how many stretches of 25, 40, 60 s and more, and the longest\n");
            foreach(var g in roadStretches.GroupBy(s=>(s.empty,s.code,s.day,s.night)).OrderBy(g=>g.Key.code).ThenByDescending(g=>g.Key.empty).ThenBy(g=>g.Key.day).ThenBy(g=>g.Key.night))
                text.Append(FormattableString.Invariant($"{g.Key.code,7} {(g.Key.empty ? "before" : "after"),-6} day {g.Key.day}{(g.Key.night ? " night" : "      ")} {g.Count(s=>s.seconds>=25),3} {g.Count(s=>s.seconds>=40),3} {g.Count(s=>s.seconds>=60),3}   {g.Max(s=>s.seconds):0} s\n"));
            foreach(var s in roadStretches.Where(s=>s.seconds>=40).OrderByDescending(s=>s.seconds))
                text.Append(FormattableString.Invariant($"   {(s.empty ? "before" : "after"),-6} {s.code} day {s.day}{(s.night ? " night" : "")}: {s.seconds:0} s, ended by {s.why} at {s.at.x:0},{s.at.z:0}\n"));
            text.Append("what ended them: "+string.Join(", ",roadStretches.Where(s=>s.seconds>=10).GroupBy(s=>(s.empty,s.why)).OrderBy(g=>g.Key.empty).ThenByDescending(g=>g.Count()).Select(g=>$"{(g.Key.empty ? "before" : "after")} {g.Key.why} {g.Count()}"))+"\n");
            text.Append("what happened: "+string.Join(", ",happened.GroupBy(h=>h.kind).OrderByDescending(g=>g.Count()).Select(g=>FormattableString.Invariant($"{g.Key} {g.Count()} ({g.Average(h=>h.far):0} m, {g.Average(h=>h.off):0} degrees off his way)")))+"\n");
            Note(text.ToString());
            Check("something happened",happened.Count>0);
            float gap=float.MaxValue;
            for(int i=1;i<happened.Count;i++)
            {
                if(happened[i].code!=happened[i-1].code) continue;
                gap=Mathf.Min(gap,happened[i].when-happened[i-1].when);
                if(happened[i].kind==happened[i-1].kind) Check("never the same twice running",false,$"{happened[i].kind} in {happened[i].code}");
            }
            Check("never two within 40 s",gap>39.4f,gap);
            Check("at most eight a day",happened.GroupBy(h=>(h.code,h.day)).All(g=>g.Count()<=8));
            Check("one gift a day",happened.Where(h=>h.kind==RoadThing.Gift).GroupBy(h=>(h.code,h.day)).All(g=>g.Count()==1));
            Check("nothing near the gates by night",happened.All(h=>!h.night || h.home>=119));
            Check("by night only what cannot be seen",happened.All(h=>!h.night || h.kind==RoadThing.Snap));
            foreach(var g in happened.Where(h=>h.day==1 && !h.night).GroupBy(h=>h.code))
                Check($"{g.Key}: the first thing of all is the hare",g.First().kind==RoadThing.Hare,g.First().kind);
            var after=roadStretches.Where(s=>!s.empty && !s.night).ToArray();
            Check("by day nobody walks a minute through nothing",after.All(s=>s.seconds<60),after.Length>0 ? after.Max(s=>s.seconds) : 0);
        }

        // --- two games -------------------------------------------------------------------------------------------

        static readonly RoadThing[] shownToBoth={RoadThing.Hare,RoadThing.Ravens,RoadThing.Snap,RoadThing.Gift,RoadThing.Prints,RoadThing.Kill,RoadThing.Motor,RoadThing.Gust};

        IEnumerator HostRoad()
        {
            var route=State.Grid.routes.OrderByDescending(r=>r.points.Length).First();
            int at=route.points.Length/2;
            Warp(State.Ground(route.points[at]+Vector3.up*3,out var floor) ? floor : route.points[at],0);
            yield return Rest(.5f);
            string mine="";
            CampaignState.RoadSeen=(kind,place,to)=>mine=$"{kind} {Put(place)}";
            foreach(var kind in shownToBoth)
            {
                mine="";
                bool done=false;
                for(int turn=1;turn>=-1 && !done;turn-=2)
                    done=State.TestStage(kind,Me,Vector3.ProjectOnPlane(route.points[at+turn]-route.points[at],Vector3.up).normalized*4);
                Need(kind+": it finds a place",done);
                yield return Soon(kind+": the host sees it",10,()=>mine!="");
                Flag("road-"+kind,mine);
                yield return Meet("road-seen-"+kind,60);
            }
            CampaignState.RoadSeen=null;
        }

        IEnumerator GuestRoad()
        {
            var all=new List<string>();
            CampaignState.RoadSeen=(kind,place,to)=>all.Add($"{kind} {Put(place)}");
            foreach(var kind in shownToBoth)
            {
                string his="";
                yield return Meet("road-"+kind,120,t=>his=t);
                yield return Soon(kind+": the guest sees the same at the same place",15,()=>all.Contains(his));
                if(kind==RoadThing.Gift) yield return Soon("and it lies there",10,()=>FindObjectsByType<LootItem>(FindObjectsSortMode.None).Any(i=>!i.IsInInventory && Flat(i.transform.position,Point(his.Substring(his.IndexOf(' ')+1)))<1.5f));
                Flag("road-seen-"+kind);
            }
            CampaignState.RoadSeen=null;
        }
    }
}
