using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Mirror;
using UnityEngine;
using UnityEngine.AI;
using End=GameManager.RunState;

namespace DebtHunt.World
{
    // One campaign, two players with a plan of their own, in two games. The host has the cart, the guest works on foot and at the bench. Nothing is
    // given to them. What comes out: who stood idle and when, and what the line on the screen told him meanwhile.
    internal sealed partial class CampaignAutotest
    {
        // The hunt itself lives on the machine of the host. A guest has the animals he can see.
        IEnumerable<WerewolfAI> Prowling_ => State.Owner ? Hunt.Out : Abroad.Where(w=>!w.IsAsleep);
        Vector3 Lair_ => State.Owner ? Hunt.Lair : WerewolfAI.BedPlace;

        IEnumerable<Step> Duo()
        {
            Slow();
            ClearFlags();
            CampaignOnline.Welcome=false;
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("both are in",1500,DuoStarts());
            yield return Do("one campaign",9000,DuoPlays());
            yield return Do("leave",120,LeaveIfInside());
        }

        IEnumerator DuoStarts()
        {
            if(seat==0)
            {
                Winner(0);
                yield return Enter(report.seed,true,"host");
                State.TestStill=true;
                Day.SetPaused(true);
                Flag("open",session.Digest);
                yield return MeetOf("s1","ready",1200);
                State.TestStill=false;
                Day.SetPaused(false);
                Flag("go");
                yield break;
            }
            yield return MeetOf("s0","open",1200);
            yield return Enter(report.seed,false,"join",Address);
            // The host has learned every way for the wolf. A guest has no map, and this one walks by it.
            var land=new Bounds(Vector3.up*48,new Vector3(State.Grid.size,112,State.Grid.size));
            var sources=DebtHunt.Art.PrototypeSurvival.CollectObstacles(land);
            sources.RemoveAll(s=>s.component && s.component.GetComponent<WorldDevice>() is WorldDevice d && d.action==WorldDevice.Action.Door);
            var feet=NavMesh.GetSettingsByID(DebtHunt.Art.CoopCatalogue.Load().identities.First(e=>e.prefab.GetComponent<WerewolfAI>()).prefab.GetComponent<NavMeshAgent>().agentTypeID);
            feet.maxJobWorkers=2;
            var map=new NavMeshData(feet.agentTypeID);
            var learning=NavMeshBuilder.UpdateNavMeshDataAsync(map,feet,sources,land);
            while(!learning.isDone) yield return null;
            var added=NavMesh.AddNavMeshData(map);
            Need("he knows the ways",added.valid && Route(Feet,State.Home.transform.TransformPoint(0,0,-12),new List<Vector3>()));
            Flag("ready");
            yield return MeetOf("s0","go",120);
        }

        double idleSince;
        float idleSeen,idleGap;
        string idleWhat="",idleWhen="";
        StreamWriter seconds_;
        double nextSecond;
        readonly List<string> stretches=new();
        readonly Dictionary<string,float> idleAims=new();

        // Every frame: does he wait for something? A gap of four seconds, a look or two steps, does not end a stretch.
        void Idles_()
        {
            float now=diary.Sum(l=>l.idle);
            bool waits=now>idleSeen;
            idleSeen=now;
            if(waits)
            {
                if(idleSince<0) { idleSince=Real; idleWhat=doing; idleWhen=$"day {Day.CurrentDay}{(Day.IsNight ? " night" : "")} at {Day.PhaseProgress*100:0} %"; idleAims.Clear(); }
                idleGap=0;
                string aim=State.Aim.id;
                idleAims[aim]=(idleAims.TryGetValue(aim,out float n) ? n : 0)+Time.deltaTime;
                if(!idleWhat.Contains(doing)) idleWhat+=" / "+doing;
            }
            else if(idleSince>=0 && (idleGap+=Time.deltaTime)>4) EndIdle();
            if(Real<nextSecond) return;
            nextSecond=Real+1;
            var goal=State.Aim;
            seconds_.WriteLine(string.Join(";",new object[]{Day.CurrentDay,Day.IsNight ? 1 : 0,Math.Round(Day.PhaseProgress,4),waits ? 1 : 0,(doing ?? "").Replace(';',','),goal.id,(goal.text ?? "").Replace(';',','),Lifted(Body),
                Math.Round(Flat(Feet,State.Home.transform.position)),Body.CurrentHearts,Bank.CurrentMoney,(int)State.Level(CampaignState.Act),State.VanRoom}.Select(o=>Convert.ToString(o,CultureInfo.InvariantCulture))));
        }
        void EndIdle()
        {
            if(idleSince<0) return;
            double took=Real-idleSince-idleGap;
            if(took>60) { string line=FormattableString.Invariant($"idle  {idleWhen}, {took:0} s: {idleWhat}; the line said {string.Join(", ",idleAims.OrderByDescending(a=>a.Value).Take(4).Select(a=>$"{a.Key} {a.Value:0} s"))}"); stretches.Add(line); Write(line); }
            idleSince=-1;
        }

        IEnumerator DuoPlays()
        {
            string who=(Argument("-dhwho") ?? "strong").Split(',') is var names && names.Length>seat ? names[seat] : names[0];
            self=natures.First(n=>n.name==who);
            Forget();
            guarded=paused=friendGuarded=false;
            diary.Clear(); seen.Clear(); looked.Clear(); searched.Clear(); refused.Clear(); tried.Clear(); orders.Clear(); story.Clear(); refuses.Clear(); given.Clear(); tries_.Clear();
            pages_.Clear();
            leaf=null; day_=null; cleared_=-1; triedAt=-99; plan_=""; destination=-1; homeward=false; deed=""; foughtDay=-1; tankSeen=-1; allowed=99;
            if(seat>0) refuses.Add("cart");
            trod=Feet; hadHearts=Body.CurrentHearts; hadThings=0; idleSince=-1; idleSeen=0;
            Unpacked();
            seconds_=new StreamWriter(Path.Combine(folder,"seconds.csv")) {AutoFlush=true};
            seconds_.WriteLine("day;night;part;waits;doing;aim;text;arms;far;hearts;money;act;van");
            living=true;
            keeps_=seat==0;
            Cursor.lockState=CursorLockMode.Locked;
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            Counting(true);
            int dawn=Argument("-dhdawn",99),wrongs=0;
            try
            {
                yield return null;
                while(session && session.Playing && State && Bank.CurrentRunState==End.Playing && Day.CurrentDay<dawn)
                {
                    var at=Feet;
                    float clock=Time.time;
                    var deed_=Watched(Strives());
                    yield return deed_;
                    CampaignKeys.Stick=Vector2.zero;
                    yield return null;
                    if(!session || !session.Playing || !State) break;
                    if(CampaignDark.On && !Body.IsDead) { CampaignDark.Close(); yield return Frames(3); }
                    string bad=Bank.CurrentRunState==End.Playing ? Wrong() : null;
                    for(int i=0;i<90 && bad!=null;i++) { yield return Rest(1); if(!session || !session.Playing || !State) { bad=null; break; } bad=Bank.CurrentRunState==End.Playing ? Wrong() : null; }
                    if(bad!=null && wrongs++<5) Check($"everything is in order after '{doing}'",false,bad,false);
                    if(Time.time-clock<.1f && Flat(at,Feet)<.1f) yield return Watched(Pause(1,"without a plan"));
                }
                EndIdle();
                if(session && State)
                {
                    Counted($"the whole campaign, seat {seat}");
                    Note($"{who}: {Bank.CurrentRunState} on day {Day.CurrentDay}, {State.PaidIn} of {Bank.TargetDebt} paid, {Bank.CurrentMoney} left");
                    EndLeaf();
                }
                Measure("stretches of more than a minute with nothing to do",stretches.Count);
                Measure("waited",idleSeen,"s");
                foreach(var line in stretches) Note(line);
            }
            finally
            {
                Counting(false);
                living=keeps_=false;
                leaf=null;
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                seconds_.Dispose();
                if(CampaignMenu.Open) CampaignMenu.Close();
            }
            Flag("over_");
            yield return MeetOf(seat==0 ? "s1" : "s0","over_",240);
        }

        // Steps through a deed and all that is inside it, and looks at him in every frame.
        IEnumerator Watched(IEnumerator deed)
        {
            var inner=new Stack<IEnumerator>();
            inner.Push(deed);
            while(inner.Count>0)
            {
                if(!session || !session.Playing || !State || !Me) yield break;
                var top=inner.Peek();
                bool more;
                try { more=top.MoveNext(); }
                // Two people take things from under each other's hands. That ends what he was at and not the campaign.
                catch(Halt) { more=false; inner.Clear(); inner.Push(top); }
                if(!more) { inner.Pop(); (top as IDisposable)?.Dispose(); continue; }
                if(top.Current is IEnumerator next) { inner.Push(next); continue; }
                if(leaf!=null) Idles_();
                yield return top.Current;
            }
        }
    }
}
