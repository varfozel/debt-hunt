using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Mirror;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // Two, three or four games on one PC: -dhgames n, and every one of them has its seat. One comes on the first morning, one in the middle of an act
    // of the night, one on the second day to a full cart and a piece on the bench. Then everybody is busy for two days and two nights, and what
    // goes over the wire is counted.
    internal sealed partial class CampaignAutotest
    {
        static readonly int games=Argument("-dhgames",3);
        int guests;                                                     // so many have come in so far

        // --- what goes over the wire ------------------------------------------------------------------------------

        sealed class Meter
        {
            internal long sent,got,sentN,gotN;
            internal readonly Dictionary<string,long> kinds=new();
            internal double since;
        }
        Meter meter;
        void Out(NetworkDiagnostics.MessageInfo m) { meter.sent+=(long)m.bytes*m.count; meter.sentN+=m.count; Add("out ",m); }
        void In(NetworkDiagnostics.MessageInfo m) { meter.got+=(long)m.bytes*m.count; meter.gotN+=m.count; Add("in ",m); }
        void Add(string way,NetworkDiagnostics.MessageInfo m)
        {
            string kind=way+(m.message is RpcMessage rpc ? "rpc "+Called(rpc.functionHash) : m.message is CommandMessage cmd ? "cmd "+Called(cmd.functionHash) : m.message.GetType().Name);
            meter.kinds.TryGetValue(kind,out long n);
            meter.kinds[kind]=n+(long)m.bytes*m.count;
        }
        static readonly System.Reflection.FieldInfo calls=typeof(Mirror.RemoteCalls.RemoteProcedureCalls).GetField("remoteCallDelegates",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        static readonly Dictionary<ushort,string> called=new();
        static string Called(ushort hash)
        {
            if(called.TryGetValue(hash,out var name)) return name;
            name=hash.ToString();
            if(calls?.GetValue(null) is IDictionary all && all.Contains(hash))
            {
                var invoker=all[hash];
                if(invoker.GetType().GetField("function")?.GetValue(invoker) is Delegate f) name=f.Method.Name.Replace("InvokeUserCode_","").Split(new[]{"__"},StringSplitOptions.None)[0];
            }
            return called[hash]=name;
        }
        void Counting(bool on)
        {
            NetworkDiagnostics.OutMessageEvent-=Out;
            NetworkDiagnostics.InMessageEvent-=In;
            if(!on) return;
            meter=new Meter {since=Real};
            NetworkDiagnostics.OutMessageEvent+=Out;
            NetworkDiagnostics.InMessageEvent+=In;
        }
        void Counted(string when)
        {
            double s=Math.Max(.1,Real-meter.since);
            Measure($"{when}: sent",meter.sent/s/1024,"KB/s");
            Measure($"{when}: received",meter.got/s/1024,"KB/s");
            Measure($"{when}: messages out",meter.sentN/s,"1/s");
            Note(when+": "+string.Join(", ",meter.kinds.OrderByDescending(k=>k.Value).Take(10).Select(k=>FormattableString.Invariant($"{k.Key} {k.Value/s:0} B/s"))));
            Counting(true);
        }

        // --- the plan ---------------------------------------------------------------------------------------------------

        IEnumerable<Step> Party()
        {
            Slow();
            ClearFlags();
            CampaignOnline.Welcome=false;
            if(seat==0)
            {
                yield return Must("open the game",900,PartyOpens());
                yield return Do("the numbers for one",60,Table(1));
                for(int k=1;k<games;k++)
                {
                    int who=k;
                    yield return Do($"before guest {k}",400,Before(k));
                    yield return Must($"guest {k} comes",900,GuestAt(who));
                    yield return Do($"the numbers for {k+1}",60,Table(k+1));
                    yield return Do($"all see the same with {k+1}",120,HostShows("with"+(k+1)));
                }
                foreach(var step in Together_()) yield return step;
                yield return Do("they go, one after the other",500,HostSeesThemGo());
                yield break;
            }
            yield return Must("come in",3000,PartyJoins());
            for(int k=seat;k<games;k++) { string at="with"+(k+1); yield return Do("all see the same "+at,1200,GuestSees(at)); }
            foreach(var step in Together_()) yield return step;
            yield return Do("they go, one after the other",500,Goes());
        }

        IEnumerable<Step> Together_()
        {
            for(int half=0;half<Argument("-dhhalves",4);half++)
            {
                int no=half;
                yield return Do($"half {no+1}",1500,Busy(no));
                yield return Do($"the same after half {no+1}",200,seat==0 ? HostShows("half"+no) : GuestSees("half"+no));
            }
        }

        // --- the way in -----------------------------------------------------------------------------------------------------

        IEnumerator PartyOpens()
        {
            yield return Enter(report.seed,true,"host");
            State.TestStill=true;
            Day.SetPaused(true);
            guarded=true;
            Flag("open",session.Digest);
        }

        // What each of them walks into.
        IEnumerator Before(int k)
        {
            if(k==1) { Flag("come1"); yield break; }
            if(k==2)
            {
                Day.SetPaused(false);
                if(!Day.IsNight) Day.ForceStartNight();
                yield return Rest(1);
                Day.SetPaused(true);
                HaveCurrent();
                State.TestTank(100);
                State.TestLevel(CampaignState.PartsTin,9);
                State.TestLoad("Loot_Television","Loot_Clock");
                State.TestQuiet();
                yield return NextAct(0);
                yield return Soon("an act goes on",90,()=>State.Level(CampaignState.Act)>=2,()=>State.TestRaid);
                Flag("come2");
                yield break;
            }
            State.TestQuiet();
            Hunt.Calm();
            Day.SetPaused(false);
            if(Day.IsNight) Day.SkipToDawn();
            yield return Rest(1);
            if(Day.CurrentDay<2) Day.ForceStartNextDay();
            yield return Rest(1);
            Day.SetPaused(true);
            Outfit();
            State.TestLoad("Loot_Television|"+Rules.Pack(100,0,0),"Loot_Clock","Loot_Pump","Loot_Stove");
            State.TestLay("Loot_Register|"+Rules.Pack(55,0,1));
            Flag("come3");
        }

        IEnumerator GuestAt(int k)
        {
            yield return MeetOf("s"+k,"in",1500);
            guests=k;
            Same($"{k+1} people",PlayerHealth.AllPlayers.Count,k+1);
            Same("the campaign knows all of them",State.TestPlayers.Count,k+1);
            var all=PlayerHealth.AllPlayers.Where(p=>p).ToArray();
            float near=all.SelectMany(a=>all.Where(b=>b!=a).Select(b=>Vector3.Distance(a.transform.position,b.transform.position))).DefaultIfEmpty(9).Min();
            Check("nobody stands inside the other",near>.6f,$"{near:0.00} m");
            Same("every one of them has a name of his own",all.Select(p=>State.NameOf(p.gameObject)).Distinct().Count(),k+1);
            Flag("welcome"+k);
        }

        IEnumerator PartyJoins()
        {
            string digest="";
            yield return MeetOf("s0","open",1500,t=>digest=t);
            yield return MeetOf("s0","come"+seat,2400);
            yield return Enter(report.seed,false,"join",Address);
            Same("the same forest",session.Digest,digest);
            yield return Rest(1);
            Same("so many people",PlayerHealth.AllPlayers.Count(p=>p),seat+1);
            Check("stands on the ground",Standing(out var why),why);
            guests=seat;
            Flag("in");
            yield return MeetOf("s0","welcome"+seat,120);
        }

        // --- the numbers, as FINAL.md has them --------------------------------------------------------------------------------------

        static readonly int[] debts={2400,3840,4800,5280},vans={2,3,4,5},boards_={6,8,10,12};
        int alone,owes,owesFrom=1;
        IEnumerator Table(int n)
        {
            yield return Rest(.5f);
            // Whoever comes in after the first day changes the debt at dawn.
            Same("debt",Rules.Debt(n),debts[n-1]);
            // By hand: each new one brings his step of the debt, by the share of the six days that are left.
            if(n>1)
            {
                int left=6-Day.CurrentDay+(Day.IsNight ? 0 : 1);
                bool fresh=Day.CurrentDay==1 && !Day.IsNight;
                int more=(int)Math.Round((debts[n-1]-debts[n-2])*left/60.0)*10;
                owes+=more;
                owesFrom=fresh ? 1 : Day.CurrentDay+1;
                Note($"debtor {n} comes on day {Day.CurrentDay}{(Day.IsNight ? " by night" : "")}: {left} of 6 days left, {more} more, {owes} in all from day {owesFrom} on; asked for now {Bank.TargetDebt}");
            }
            else { owes=debts[0]; owesFrom=1; }
            if(owesFrom<=Day.CurrentDay) Same("the debt that is asked for",Bank.TargetDebt,owes+State.Fines);
            Same("what is kept for the next dawn",Rules.Debt(n)+State.TestData.extra,owes);
            Same("the van takes",Rules.VanHolds(1,n),vans[n-1]);
            Same("and from day 3 on",Rules.VanHolds(3,n),new[]{3,4,6,7}[n-1]);
            if(!Day.IsNight) Around("the van has room for as many here",State.VanRoom,Rules.VanHolds(Day.CurrentDay,n),.01);
            Same("boards of the cart",State.CartBoards,boards_[n-1]);
            Same("rescues",State.Rescues,1+n+1);
            int pieces=State.TestItems.Values.Count(i=>i && !i.IsInInventory && Rules.CraftOf(i.Prefab)!=Rules.Craft.None && State.TestSite(i.transform.position)>0);
            if(n==1) alone=pieces;
            Measure($"heavy pieces out there for {n}",pieces,"");
            double want=alone*new[]{1,1.5,2,2.4}[n-1];
            Check("so many more pieces for them",Math.Abs(pieces-want)<=want*.2+2,$"{pieces}, expected about {want:0}");
        }

        // --- the same for everybody --------------------------------------------------------------------------------------------------

        string Everything() => Around()+FormattableString.Invariant($"\ndebt {Bank.TargetDebt} due {State.DueNow}\nclock {Day.IsPaused} {Day.PhaseTimeRemaining:0}")+"\npeople "+
            string.Join(" ",PlayerHealth.AllPlayers.Where(p=>p).Select(p=>FormattableString.Invariant($"{p.netId}:{p.CurrentHearts}:{p.GetComponent<PlayerController>().Carrying}")).OrderBy(t=>t,StringComparer.Ordinal))+"\n"+Ground();

        IEnumerator HostShows(string at)
        {
            // The first morning lets the clock go by itself.
            bool stood=Day.IsPaused,still=State.TestStill;
            State.TestStill=true;
            Day.SetPaused(true);
            for(int k=1;k<=guests;k++) yield return MeetOf("s"+k,"ask-"+at,300);
            yield return Rest(2);
            Check("the clock of the host stands",Day.IsPaused);
            // The debt of a friend who came in by night or later is asked for from the next dawn on.
            if(owesFrom<=Day.CurrentDay) Same("the debt that is asked for",Bank.TargetDebt,owes+State.Fines);
            Flag("all-"+at,Everything());
            for(int k=1;k<=guests;k++) yield return MeetOf("s"+k,"saw-"+at,60);
            State.TestStill=still;
            if(!stood) Day.SetPaused(false);
        }

        IEnumerator GuestSees(string at)
        {
            Flag("ask-"+at);
            string his="";
            yield return MeetOf("s0","all-"+at,1200,t=>his=t);
            Compare("the same world",his,Everything());
            Check("the clock stands here, too",Day.IsPaused,$"{Day.PhaseTimeRemaining:0.0}, {(his.Contains("clock True") ? "it stands" : "it goes")} at the host");
            Flag("saw-"+at);
        }

        // --- busy hands ------------------------------------------------------------------------------------------------------------------

        // One half: by day at the cart, the crates and the bench, at night in the cabin and at the fence. Everybody walks, shines, lifts and lays down.
        IEnumerator Busy(int half)
        {
            guarded=true;
            if(seat==0)
            {
                Day.SetPaused(false);
                if(half>0) { if(Day.IsNight) Day.SkipToDawn(); else Day.ForceStartNight(); }
                else if(Day.IsNight) Day.SkipToDawn();
                yield return Rest(1);
                if(Day.IsNight) { State.TestTank(100); HaveCurrent(); State.TestLevel(CampaignState.PartsTin,9); }
                Flag("half-"+half,(Day.IsNight ? "night" : "day")+" "+Day.CurrentDay);
            }
            string when="";
            if(seat>0) yield return MeetOf("s0","half-"+half,300,t=>when=t); else when=(Day.IsNight ? "night" : "day")+" "+Day.CurrentDay;
            yield return Rest(1);
            Counting(true);
            var luck=new System.Random(seat*31+half);
            var home=State.Home.transform;
            double end=Real+Argument("-dhminutes",3)*60;
            float turn=seat*90+luck.Next(60);
            int lifted=0,laid=0;
            while(Real<end)
            {
                if(seat==0) foreach(var p in PlayerHealth.AllPlayers) if(p && !p.IsDead && p.CurrentHearts<2) p.Heal(2);
                // Some seconds round the cabin, inside the fence, now and then at a run and with the lamp on.
                Lamp(luck.Next(2)==0);
                float pace=luck.Next(3)==0 ? 5.5f : 3;
                double until=Real+4+luck.Next(5);
                while(Real<until)
                {
                    turn+=Time.deltaTime*pace*7;
                    var to=home.position+Quaternion.Euler(0,turn,0)*Vector3.forward*(State.Scenery.Ring-3.5f);
                    var way=Vector3.ProjectOnPlane(to-Feet,Vector3.up);
                    if(way.magnitude>6) { if(State.Ground(to,out var floor)) Warp(floor); }
                    else if(way.sqrMagnitude>.01f && Hull.enabled)
                    {
                        Me.transform.rotation=Quaternion.RotateTowards(Me.transform.rotation,Quaternion.LookRotation(way),360*Time.deltaTime);
                        Hull.Move((way.normalized*pace+Vector3.down*3)*Time.deltaTime);
                    }
                    yield return null;
                }
                // Then something with the hands. What does not work this time is no fault: two may want the same.
                int what=luck.Next(5);
                if(what<2)
                {
                    if(Bag.Carried) { Bag.DropSelectedItem(); laid++; }
                    else if(LootItem.All.Where(i=>i && !i.IsInInventory && i.Heavy && State.Fenced(i.transform.position)).OrderBy(i=>Flat(i.transform.position,Feet)).FirstOrDefault() is LootItem near)
                    {
                        if(State.Ground(near.transform.position+(Feet-near.transform.position).normalized*1.3f,out var floor)) Warp(floor);
                        yield return Rest(.4f);
                        if(near) near.Interact(Me.gameObject);
                        yield return Rest(.6f);
                        if(Bag.Carried) lifted++;
                    }
                }
                else if(what==2 && State.CargoCount>0 && !Bag.Carried) { InYardQuietly(); yield return Rest(.4f); State.Unload(Me.gameObject,luck.Next(State.CargoCount)); yield return Rest(.6f); }
                else if(what==3 && Bag.Carried) { InYardQuietly(); yield return Rest(.4f); State.Use(Barrow.id,Me.gameObject); yield return Rest(.6f); if(State.CartTaken && State.CartPuller==Me.transform) State.Use(Barrow.id,Me.gameObject); }
                else if(what==4) { var door=State.HomeDoor; Warp(door.ClosedAt-door.Inward*1.4f); yield return Rest(.4f); State.Use(door.id,Me.gameObject); yield return Rest(.5f); }
            }
            Counted($"{games} players, {when}");
            Counting(false);
            Note($"{lifted} things lifted, {laid} laid down");
            if(Bag.Carried) Bag.DropSelectedItem();
            yield return Rest(1.5f);
            if(seat==0)
            {
                State.TestQuiet();
                Hunt.Calm();
                Same("they are all still here",PlayerHealth.AllPlayers.Count(p=>p),games);
            }
        }
        void InYardQuietly()
        {
            foreach(float x in new[]{1.9f,-1.9f,2.4f,-2.4f})
                if(State.Ground(State.Scenery.Cart.TransformPoint(x,0,.5f),out var floor) && CampaignState.Clear(floor,.45f)) { Warp(floor); return; }
        }

        // --- the way out ---------------------------------------------------------------------------------------------------------------------

        // The last one simply stops talking, as a cut cable does. The others say goodbye.
        IEnumerator HostSeesThemGo()
        {
            guarded=true;
            for(int k=games-1;k>0;k--)
            {
                bool cut=k==games-1;
                var who=State.TestPlayers.Values.Where(p=>p && p!=Me).OrderBy(p=>p.netId).Last();
                Need("something heavy in his arms",who.GetComponent<PlayerInventory>().Carried || State.TestHand(who,"Loot_Stove"));
                yield return Rest(1);
                int all=Heavies();
                Flag("go"+k);
                yield return Soon(cut ? "a cut line is noticed" : "he is gone",60,()=>PlayerHealth.AllPlayers.Count(p=>p)==k,()=>PlayerHealth.AllPlayers.Count(p=>p));
                yield return Rest(1);
                Same("the campaign has let him go",State.TestPlayers.Count,k);
                Same("what he carried lies here",Heavies(),all);
                Same("the debt stays",Bank.TargetDebt-State.TestData.extra-State.Fines,debts[games-1]);
            }
            var file=Snapshot();
            Same("all of them stand in the file",file.survivors.Count,games);
            Flag("closed");
            yield return Leave();
        }

        IEnumerator Goes()
        {
            yield return MeetOf("s0","go"+seat,400);
            if(seat==games-1)
            {
                Transport.active.enabled=false;                          // nothing goes out and nothing comes in
                int before=said.Count;
                yield return Rest(12);
                Check("he is told that the line is dead",said.Skip(before).Any(t=>t.Contains("No word from the host")));
                yield return Rest(48);
                if(Transport.active) Transport.active.enabled=true;
                yield return Soon("he hears that the host is lost, or is back in the menu",60,()=>session.Failed || !session.Playing,()=>session.Message);
                Note("message: "+session.Message);
            }
            if(session && (session.Playing || session.Failed)) yield return Leave();
            Check("the menu works",session && !session.Playing && !session.Failed);
        }
    }
}
