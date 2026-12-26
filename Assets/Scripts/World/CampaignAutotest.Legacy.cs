using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;
using End=GameManager.RunState;
using Yarn=DebtHunt.World.Tale;
using Call=DebtHunt.World.CampaignState.Call;

namespace DebtHunt.World
{
    // One campaign after the other: what the last one leaves in the next, the clauses one at a time, trust, and the story at the end.
    internal sealed partial class CampaignAutotest
    {
        const string Souvenir="HuntingWeapon";

        IEnumerable<Step> Legacy()
        {
            Quick();
            yield return Chapter("an old profile");
            yield return Do("it loads",10,OldProfile());
            yield return Chapter("the first campaign is lost");
            yield return Must("enter",900,Enter(Home));
            yield return Do("nothing of an earlier one",60,Unseasoned());
            yield return Must("lost on day 5",1500,LosesIt());
            yield return Do("the card",60,TellsStory(End.Defeated,Yarn.Missed,Yarn.Dry,Yarn.Died));
            yield return Do("the hints he had seen in the old game",10,HintsAgain());
            yield return Do("out",120,Leave());
            yield return Chapter("the second one is won");
            yield return Must("enter again",900,Enter(777));
            yield return Do("what the first one left",60,Finds(1,false));
            yield return Must("his own pack",900,OwnPack());
            yield return Must("paid",900,WinsIt());
            yield return Do("out again",120,Leave());
            yield return Chapter("the third one, signed");
            yield return Must("enter with everything signed",900,Signs());
            yield return Do("what the second one left",60,Finds(2,true));
            yield return Must("the same after loading",900,SameLater());
            yield return Must("won, and trusted",900,WinsIt());
            yield return Do("out once more",120,Leave());
            yield return Chapter("each clause by itself");
            foreach(var one in new[]{Clause.None}.Concat(CampaignRules.Clauses))
                yield return Do("signed: "+(one==Clause.None ? "nothing" : CampaignRules.Title(one)),900,Alone(one));
            yield return Do("he knows the name",900,Named());
            yield return Do("a world of the old edition comes to its end",30,OldWorld());
            yield return Do("the debtor leaves",120,LeaveIfInside());
        }

        // Exactly what the game before this edition has left behind for somebody who won once, lost once and has seen every hint.
        static readonly string[] hints={"heart","stalk","echo","chase","trap","throw","asleep","dusk","tab","flare","light","short","fuel","safe","whistle","truck"};
        static readonly (string key,int value)[] oldNumbers={("Wins",1),("Perks",1<<(int)Perk.QuietBoots|1<<(int)Perk.FirstAid),("Perk",(int)Perk.QuietBoots),("Notes",127)};
        static readonly (string key,float value)[] oldSettings={("Volume",.35f),("Music",.2f),("Sensitivity",1.7f),("Fov",85),("HeadBob",0),("Quality",1)};
        static readonly string[] ofEdition={"Wins","Played","Past","Perk","Perks","Notes"};
        readonly List<Action> theirs=new();                             // puts back what the tester himself had there

        void OldFile()
        {
            void Aside(string key,int kind)
            {
                if(!PlayerPrefs.HasKey(key)) { theirs.Add(()=>PlayerPrefs.DeleteKey(key)); return; }
                if(kind==0) { int v=PlayerPrefs.GetInt(key); theirs.Add(()=>PlayerPrefs.SetInt(key,v)); }
                else if(kind==1) { float v=PlayerPrefs.GetFloat(key); theirs.Add(()=>PlayerPrefs.SetFloat(key,v)); }
                else { string v=PlayerPrefs.GetString(key); theirs.Add(()=>PlayerPrefs.SetString(key,v)); }
            }
            foreach(var (key,value) in oldNumbers) { Aside("DebtHunt."+key,0); PlayerPrefs.SetInt("DebtHunt."+key,value); }
            foreach(var (key,value) in oldSettings) { Aside("DebtHunt."+key,1); PlayerPrefs.SetFloat("DebtHunt."+key,value); }
            Aside("DebtHunt.Name",2);
            PlayerPrefs.SetString("DebtHunt.Name","Old Hand");
            foreach(string id in hints)
            {
                Aside("guide."+id,0);
                PlayerPrefs.SetInt("guide."+id,1);
                Aside(CampaignProfile.HintKey+id,0);
                PlayerPrefs.DeleteKey(CampaignProfile.HintKey+id);
            }
            foreach(string key in ofEdition) { Aside("DebtHunt.2."+key,key=="Past" ? 2 : 0); PlayerPrefs.DeleteKey("DebtHunt.2."+key); }
        }
        void Theirs()
        {
            foreach(var back in theirs) back();
            theirs.Clear();
            CampaignProfile.TestStart();
        }

        // The wins and the past of the tester are put aside by Winner, and stay aside until the end.
        IEnumerator OldProfile()
        {
            Winner(0);
            OldFile();
            CampaignProfile.TestStart();
            Same("no campaign, no win",(CampaignProfile.Played,CampaignProfile.Wins),(0,0));
            Same("no line, no trust",(CampaignProfile.Lines.Count,CampaignProfile.Trust),(0,0));
            Check("nothing to sign",!CampaignProfile.MaySign);
            Same("his name",CampaignProfile.Name,"Old Hand");
            Same("his settings",(CampaignProfile.Volume,CampaignProfile.Music,CampaignProfile.Sensitivity,CampaignProfile.Fov,CampaignProfile.HeadBob,CampaignProfile.Quality),(.35f,.2f,1.7f,85f,false,1));
            Same("no perk, and none chosen",(CampaignProfile.Chosen,Enum.GetValues(typeof(Perk)).Cast<Perk>().Count(CampaignProfile.Has)),(Perk.None,1));
            Same("his seven notes",(CampaignProfile.NotesRead,CampaignProfile.NotesGathered),(7,0));
            CampaignProfile.NoteRead(0);
            Check("one of them read once more earns nothing",!CampaignProfile.Has(Perk.RedFilter) && CampaignProfile.NotesGathered==1);
            for(int i=1;i<CampaignProfile.NotesForFilter;i++) CampaignProfile.NoteRead(i);
            Check("six of them do",CampaignProfile.Has(Perk.RedFilter) && CampaignProfile.NotesRead==7);
            CampaignProfile.Fresh.Clear();
            Same("the old perks still stand where they stood",PlayerPrefs.GetInt("DebtHunt.Perks"),1<<(int)Perk.QuietBoots|1<<(int)Perk.FirstAid);
            Same("the old number still stands where it stood",PlayerPrefs.GetInt("DebtHunt.Wins"),1);
            for(int i=1;i<=12;i++) CampaignProfile.Record(new CampaignProfile.Run {name="Test",seed=i,birth=i,day=5,end=(int)End.Defeated,place=1});
            Same("the last ten are kept",CampaignProfile.Lines.Count,CampaignProfile.Kept);
            Same("the newest first",CampaignProfile.Lines[0].seed,12);
            Check("the same one is not written twice",!CampaignProfile.Record(new CampaignProfile.Run {birth=12}) && CampaignProfile.Lines[0].seed==12);
            CampaignProfile.TestStart();
            Same("read back from the file",CampaignProfile.Lines[0].seed,12);
            // And now he begins, with nothing but his old file.
            foreach(string key in ofEdition) PlayerPrefs.DeleteKey("DebtHunt.2."+key);
            CampaignProfile.TestStart();
            Same("a newcomer again",(CampaignProfile.Played,CampaignProfile.Wins,CampaignProfile.Lines.Count,CampaignProfile.Chosen,CampaignProfile.Has(Perk.RedFilter)),(0,0,0,Perk.None,false));
            keepsPast=true;
            yield break;
        }

        IEnumerator Unseasoned()
        {
            Check("a first campaign",!State.Seasoned && State.Signed==Clause.None && State.Trust==0);
            Same("no board at the door",State.Scenery.Doorpost,null);
            Check("the pack is a stranger's",!State.OwnPack);
            Same("the debt of a first campaign",Bank.TargetDebt,CampaignRules.Debt(1,0));
            CampaignProfile.Signed=CampaignRules.AllClauses;
            Same("nobody signs before he has won",CampaignProfile.Signed,Clause.None);
            yield break;
        }

        IEnumerator HintsAgain()
        {
            var heard=hints.Where(id=>PlayerPrefs.GetInt(CampaignProfile.HintKey+id,0)>0).ToArray();
            Check("came once more",heard.Length>0,string.Join(" ",heard));
            Check("and the old marks are as they were",hints.All(id=>PlayerPrefs.GetInt("guide."+id,0)==1));
            var (lost,campaigns)=(CampaignProfile.TestPast,CampaignProfile.Played);
            Theirs();
            Winner(0);
            CampaignProfile.Played=campaigns;
            CampaignProfile.TestPast=lost;
            yield break;
        }

        // It has no number of its own. Whoever brings it to its end is still a newcomer.
        IEnumerator OldWorld()
        {
            var reward=typeof(CampaignMenu).GetMethod("Reward",BindingFlags.NonPublic|BindingFlags.Instance);
            var menu=UnityEngine.Object.FindFirstObjectByType<CampaignMenu>(FindObjectsInactive.Include);
            (int,int,int,int) Now() => (CampaignProfile.Played,CampaignProfile.Wins,CampaignProfile.Trust,CampaignProfile.Lines.Count);
            var was=Now();
            int number=State.Birth;
            State.TestLevel(CampaignState.BirthKey,0);
            reward.Invoke(menu,new object[]{End.Extracted});
            Same("it does not count",Now(),was);
            State.TestLevel(CampaignState.BirthKey,number);
            lastWin?.SetValue(null,-1e6f);
            reward.Invoke(menu,new object[]{End.Defeated});
            Same("one of this edition does",Now().Item1,was.Item1+1);
            yield break;
        }

        int birth;
        IEnumerator LosesIt()
        {
            guarded=false;
            birth=State.Birth;
            Check("the campaign has a number of its own",birth>0,birth);
            yield return ToDay(2);
            Money(0);
            Inside();
            State.TestTank(3);
            Use(State.Home.Socket("generator"));
            yield return Frames(3);
            Need("the generator runs",State.On(CampaignState.Power));
            Day.ForceStartNight();
            yield return Until("the tank is dry",40,()=>State.TestFuel<=0,()=>State.TestFuel);
            yield return Frames(3);
            yield return Dies();
            Day.ForceStartNextDay();
            yield return Soon("he is back",30,()=>!Body.IsDead);
            // They carry him in at noon, when the collector has been here and has gone.
            yield return Until("the visit is over",60,()=>State.Strikes>0 && State.Collector==Call.None,()=>$"{State.Collector}, {State.Strikes} strikes");
            Same("one strike",State.Strikes,1);
            // A file in the middle of it keeps what has happened so far.
            var kept=Snapshot().story.Select(h=>(Yarn)h.tale).ToArray();
            yield return Leave();
            yield return Enter(Home,false);
            guarded=false;
            Same("the story is in the file",string.Join(" ",State.TestData.story.Select(h=>(Yarn)h.tale)),string.Join(" ",kept));
            Same("so is the number",State.Birth,birth);
            yield return ToDay(5);
            Hold(Souvenir);
            Money(0);
            yield return Collector();
            yield return Until("it is over",CampaignRules.Wait(5)+20,()=>Bank.CurrentRunState==End.Defeated,()=>Bank.CurrentRunState);
            yield return Soon("the profile has it",30,()=>CampaignProfile.Lines.Count==1);
            var run=CampaignProfile.Lines[0];
            Same("the line is right",(run.seed,run.birth,run.day,run.end,run.clauses),(Home,birth,5,(int)End.Defeated,0));
            Same("one campaign more, and no win",(CampaignProfile.Played,CampaignProfile.Wins),(1,0));
            Same("lost, so nobody trusts him",CampaignProfile.Trust,0);
            Same("a thing of the last run",CampaignProfile.Lines[0].thing,Souvenir);
        }

        IEnumerator TellsStory(End end,params Yarn[] some)
        {
            yield return Soon("a card",20,()=>State.Summary!=null);
            var card=State.Summary;
            Same("it is about the right end",card.state,(int)end);
            Same("three lines",card.story.Length,CampaignRules.Told);
            foreach(string line in card.story) { Note(line); English("story",line); }
            var known=State.TestData.story.Select(h=>(Yarn)h.tale).ToList();
            foreach(var tale in some) Check("written down: "+tale,known.Contains(tale),string.Join(" ",known));
            // Each line has to be one of the things that happened, on the day on which it happened.
            foreach(string line in card.story)
                Check("it is true",State.TestData.story.Any(h=>line.StartsWith($"{(h.night ? "Night" : "Day")} {h.day}: ") &&
                    Enumerable.Range(0,2).Any(i=>line.EndsWith(CampaignRules.Tell((Yarn)h.tale,i,h.who.Length==0 ? "Somebody" : "You",h.what,h.whom)))),line);
        }

        IEnumerator Finds(int lines,bool paid)
        {
            Check("not the first one",State.Seasoned);
            Same("lines in the wood",State.Carved.Split('\n').Length,lines);
            foreach(string line in State.Carved.Split('\n')) { Note(line); English("doorpost",line); }
            var last=CampaignProfile.Lines[0];
            Check("the last line is the last run",State.Carved.Split('\n')[^1]==CampaignState.Notch(last) && State.Carved.Contains(last.seed.ToString()),State.Carved);
            Same("the slip is about it",State.PackSlip,CampaignState.SlipOf(last));
            Note(State.PackSlip);
            English("slip",State.PackSlip);
            Same("won or lost",last.Won,paid);
            Same("the debt",Bank.TargetDebt,CampaignRules.Debt(1,CampaignProfile.Wins));
            Need("a board at the door",State.Scenery.Doorpost);
            var post=Device(State.Home.Socket("doorpost"));
            Need("it can be used",post);
            float far=Flat(post.transform.position,Device(State.Home.Socket("door")).ClosedAt);
            Check("beside the door",far<2.6f,$"{far:0.0} m");
            Check("on the outside",!State.Indoors(post.transform.position-post.transform.forward*.3f) && Vector3.Dot(post.transform.forward,Device(State.Home.Socket("door")).Inward)>.7f,post.transform.position);
            Check("it says what E does",Ask(post).StartsWith("[E]"),Ask(post));
            Check("a hand reaches it",Reach(post,out _,3)>0,Why(post));
            Use(post.id);
            yield return Frames(3);
            Same("it opens",CampaignMenu.TestPage,CampaignMenu.Page.Doorpost);
            yield return Wait(1);
            CampaignMenu.Close();
            yield return Frames(3);
        }

        IEnumerator OwnPack()
        {
            Check("it is his",State.OwnPack);
            yield return ToDay(3);
            Same("the pack lies there",(int)State.Level(CampaignState.Pack),1);
            // A file in between must not turn it into somebody else's.
            yield return Leave();
            yield return Enter(777,false);
            Same("still there",(int)State.Level(CampaignState.Pack),1);
            Check("still his",State.OwnPack);
            EmptyPockets();
            var before=OnGround();
            int since=said.Count;
            Use(CampaignState.Pack);
            yield return Frames(3);
            var inside=State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key)).Select(p=>p.Value.Prefab).ToArray();
            Check("the thing of the last run",inside.Contains(Souvenir),string.Join(" ",inside));
            Spoke("the slip is read out",since,Home.ToString());
            Check("the empty one still shows it",Ask(Device(CampaignState.Pack)).Contains(Home.ToString()),Ask(Device(CampaignState.Pack)));
        }

        IEnumerator WinsIt()
        {
            int wins=CampaignProfile.Wins,played=CampaignProfile.Played,trust=CampaignProfile.Trust,lines=CampaignProfile.Lines.Count;
            var signed=State.Signed;
            Money(State.StillOwed+50);
            if(State.DueNow>0 && Day.CurrentDay<CampaignRules.AllFrom) yield return ToDay(CampaignRules.AllFrom);
            Money(State.StillOwed+50);
            // First what is due, then all the rest.
            for(int i=0;i<4 && Bank.CurrentRunState!=End.DebtPaidDecision;i++)
            {
                Use(State.Home.Socket("pay"));
                yield return Wait(1.5f);
            }
            yield return Soon("free",20,()=>Bank.CurrentRunState==End.DebtPaidDecision,()=>Bank.CurrentRunState);
            State.Decide(false);
            yield return Soon("home",20,()=>Bank.CurrentRunState==End.Extracted,()=>Bank.CurrentRunState);
            yield return Soon("the profile has it",30,()=>CampaignProfile.Lines.Count==lines+1);
            yield return Frames(5);
            Same("one win, one campaign",(CampaignProfile.Wins,CampaignProfile.Played),(wins+1,played+1));
            Same("trust by the points",CampaignProfile.Trust,trust+CampaignRules.Points(signed));
            Same("the line knows the terms",CampaignProfile.Lines[0].clauses,(int)signed);
            var card=State.Summary;
            Same("as many lines as things that happened, three at most",card==null ? -1 : card.story.Length,Mathf.Min(CampaignRules.Told,State.TestData.story.Select(h=>h.tale).Distinct().Count()));
        }

        // --- the clauses ---------------------------------------------------------------------------------------

        IEnumerator Signs()
        {
            CampaignProfile.Signed=CampaignRules.AllClauses;
            yield return Enter(Home);
            Same("everything is signed",State.Signed,CampaignRules.AllClauses);
            Same("the next one is asked anew",CampaignProfile.Signed,Clause.None);
        }

        // Everything a clause may move, as the game has it.
        Dictionary<string,string> Measured() => new()
        {
            ["fuel"]=$"{CampaignRules.FuelAtStart(State.Signed)}",
            ["can"]=State.Price(0).ToString(),
            ["due"]=string.Join(",",new[]{3,5,7}.Select(d=>CampaignRules.Due(Bank.TargetDebt,d,State.Signed)))+" now "+State.DueNow,
            ["shop"]=string.Concat(Enumerable.Range(0,CampaignRules.Shop.Length).Select(i=>State.Sold(i) ? "x" : "-")),
            ["forecast"]=State.Foretold.ToString(),
            ["rescues"]=State.Rescues.ToString()
        };

        static Thread Grab(string path,int ms)
        {
            var ready=new ManualResetEventSlim();
            var t=new Thread(()=> { using(new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) { ready.Set(); Thread.Sleep(ms); } }) {IsBackground=true};
            t.Start();
            ready.Wait(2000);
            return t;
        }

        IEnumerator SameLater()
        {
            var before=string.Join("; ",Measured().Select(p=>p.Key+" "+p.Value));
            var (trust,carved,slip)=(State.Trust,State.Carved,State.PackSlip);
            // Somebody else holds the file for a moment, first while the game writes, then while it reads.
            string path=session.SavePath;
            var hold=Grab(path,300);
            State.SaveNow();
            Check("the game does not wait for the file",hold.IsAlive);
            hold.Join();
            yield return Leave();
            Check("nothing half written is left",!File.Exists(path+".tmp"));
            hold=Grab(path,300);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            Same("held for a moment: the newest is read",WorldCampaign.ReadSlot(Home,session.Grid).birth,WorldCampaign.Load(File.ReadAllText(path)).birth);
            Check("after a short wait",clock.ElapsedMilliseconds is >200 and <1000,clock.ElapsedMilliseconds+" ms");
            hold.Join();
            Check("and nobody calls it damaged",!File.Exists(path+WorldCampaign.DamagedTail+1));
            // What is signed for the next one does not touch this one.
            CampaignProfile.Signed=Clause.Pack;
            hold=Grab(path,600);
            yield return Enter(Home,false);
            hold.Join();
            CampaignProfile.Signed=Clause.None;
            Same("signed as before",State.Signed,CampaignRules.AllClauses);
            Same("the same terms",string.Join("; ",Measured().Select(p=>p.Key+" "+p.Value)),before);
            Same("the same trust, board and slip",(State.Trust,State.Carved,State.PackSlip),(trust,carved,slip));
        }

        Dictionary<string,string> plain;
        static string Moves(Clause one) => one switch
        {
            Clause.Pack => "wolves", Clause.ShortFuel => "fuel can", Clause.Greedy => "due", Clause.FuelOnly => "shop", Clause.NoForecast => "forecast",
            Clause.LongNights => "night", Clause.NoSecondChance => "missed", Clause.NoRangers => "rescues", _ => ""
        };

        IEnumerator Alone(Clause one)
        {
            CampaignProfile.Signed=one;
            yield return Enter(Home);
            guarded=false;
            Same("signed",State.Signed,one);
            Around("the tank",State.TestFuel,CampaignRules.FuelAtStart(one),.6);
            var now=Measured();
            int needs=State.TonightNeeds;
            Money(500);
            var ware=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="Flare");
            if(ware>=0 && Device(State.Home.Socket("radio")))
            {
                var radio=Device(State.Home.Socket("radio"));
                Need("the radio can be reached",Reach(radio,out var spot)>0,Why(radio));
                Warp(spot.foot);
                yield return Frames(2);
                State.Buy(ware,Me.gameObject);
                yield return Frames(3);
                Same("the radio does as it says",Bank.CurrentMoney<500,State.Sold(ware));
            }
            int since=said.Count;
            Inside();
            Day.ForceStartNight();
            yield return Frames(3);
            now["wolves"]=Hunt.Out.Count().ToString();
            now["night"]=Mathf.RoundToInt(Day.PhaseTimeRemaining).ToString();
            Listen();
            string rule=CampaignRules.Title(CampaignRules.Rule(1));
            Same("somebody says what night it is",said.Skip(since).Any(s=>s.Contains(CampaignRules.Dusk(1))),!one.Has(Clause.NoForecast));
            Check("the tank for tonight counts it in",one.Has(Clause.LongNights) || one.Has(Clause.Pack) ? needs>CampaignRules.NightFuel(1) : needs==CampaignRules.NightFuel(1),needs);
            yield return ToDay(3);
            Money(0);
            EmptyPockets();
            yield return Collector();
            yield return Until("he has counted",CampaignRules.Wait(3)+20,()=>State.Collector!=Call.Waiting || !State.Live);
            yield return Frames(3);
            now["missed"]=Bank.CurrentRunState.ToString();
            if(one==Clause.None) { plain=now; foreach(var p in now) Note(p.Key+": "+p.Value); }
            else if(plain!=null)
                Same("it moves this and nothing else",string.Join(" ",now.Where(p=>plain[p.Key]!=p.Value).Select(p=>p.Key)),Moves(one));
            foreach(var p in now) if(plain!=null && plain[p.Key]!=p.Value) Note($"{p.Key}: {plain[p.Key]}, now {p.Value}");
        }

        IEnumerator Named()
        {
            CampaignProfile.TestPast=CampaignProfile.TestPast.Replace("\"trust\":"+CampaignProfile.Trust,"\"trust\":"+CampaignRules.TrustName);
            Same("trusted",CampaignProfile.Trust,CampaignRules.TrustName);
            // With the dealt nights: two sites out of order and a second card for night 6. Trust stays what it was when the campaign began.
            foreach(int trust in new[]{CampaignRules.TrustSites-1,CampaignRules.TrustSites,CampaignRules.TrustNight,CampaignRules.TrustName})
            {
                CampaignProfile.TestPast=CampaignProfile.TestPast.Replace("\"trust\":"+CampaignProfile.Trust,"\"trust\":"+trust);
                CampaignProfile.Signed=trust==CampaignRules.TrustNight ? Clause.NoForecast : Clause.None;
                Cards=true;
                try { yield return Enter(Home); } finally { Cards=false; }
                Same("the campaign knows the trust",State.Trust,trust);
                Check("the nights are dealt",CampaignRules.Dealt);
                Same($"trust {trust}: sites out of order",Enumerable.Range(1,4).Count(State.IsStrange),trust>=CampaignRules.TrustSites ? 2 : 1);
                Same($"trust {trust}: a second card on night 6",CampaignRules.Second(CampaignRules.Nights)!=null,trust>=CampaignRules.TrustNight);
                Same("the radio names two cards, or nothing for whoever signed that",State.TonightLine.Length>0,State.Foretold);
                Note(string.Join(" ",Enumerable.Range(1,6).Select(CampaignRules.Rule))+" and "+CampaignRules.Second(CampaignRules.Nights));
            }
            string name=State.NameOf(Me.gameObject);
            Check("the collector says his name",name.Length>0 && State.Speech().Any(s=>s.Contains(name)),name+": "+string.Join(" | ",State.Speech()));
        }

        // --- two games: the guest has the same terms and reads the same board ---------------------------------------

        // `net --with "-dhonly terms,cards -dhsigned 1 -dhdeck 1"`: everything signed, trusted, and the nights are dealt.
        static bool Signing => Argument("-dhsigned")!=null || Argument("-dhonly") is "terms";

        void SignForTwo()
        {
            if(!Signing) return;
            Winner(0);
            keepsPast=true;
            CampaignProfile.Wins=1;
            CampaignProfile.Record(new CampaignProfile.Run {name="Test",seed=777,birth=5,day=5,end=(int)End.Defeated,place=1,thing=Souvenir});
            CampaignProfile.TestPast=CampaignProfile.TestPast.Replace("\"trust\":"+CampaignProfile.Trust,"\"trust\":"+CampaignRules.TrustNight);
            CampaignProfile.Signed=CampaignRules.AllClauses;
        }

        IEnumerator SameTerms()
        {
            string mine=string.Join("; ",Measured().Select(p=>p.Key+" "+p.Value))+$"; {(int)State.Signed} number {State.Birth} trust {State.Trust} seasoned {State.Seasoned} tier {CampaignRules.Tier} "+
                $"night {Mathf.RoundToInt(Day.MoreNight)} needs {State.TonightNeeds} own {State.OwnPack} post {State.Scenery.Doorpost!=null} strange {string.Join(",",Enumerable.Range(1,4).Where(State.IsStrange))} second {CampaignRules.Second(CampaignRules.Nights)} "+State.Carved.Replace('\n','/')+" "+State.PackSlip;
            if(Signing) Check("signed on both sides",State.Signed==CampaignRules.AllClauses && State.Scenery.Doorpost,mine);
            Flag("terms"+visit,mine);
            string his="";
            yield return Meet("terms"+visit,120,t=>his=t);
            Same("the same terms for both",mine,his);
        }
    }
}
