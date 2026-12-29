using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Call=DebtHunt.World.CampaignState.Call;
using End=GameManager.RunState;
using Want=DebtHunt.World.CampaignRules.Want;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        internal void TestMeetingOver() => EndMeeting();
        internal void TestPromise(CampaignRules.Want want,int day)
        {
            SetLevel(SlipTable,0);
            SetLevel(SlipGot,0);
            SetLevel(SlipFilm,0);
            SetLevel(SlipDay,day);
            SetLevel(SlipTaken,(int)want);
            if(want is CampaignRules.Want.Proof or CampaignRules.Want.Bedding) MarkBed();
        }
        internal void TestLay(int visit) { SetLevel(SeasonedKey,1); LaySlips(visit); }
        // The way of a guest: his own machine has counted the seconds, now he says so.
        internal void TestSays(string id) => CmdLoosened(id);
        internal void TestBroken() => Say(SlipBroken(false,false),10);
        internal void TestLoosened(string id,GameObject actor) => Loosened(id,actor);
        internal void TestCartAt(Vector3 at,float turn) { cartPose=new Vector4(at.x,at.y,at.z,turn); scenery.CartAt(cartPose); }
        internal float TestRinging => ringing;
        internal bool TestFindable(CampaignRules.Want want,out float road) => Findable(want,out road);
    }

    // The slips on the table: every thing of every stage, brought and not brought, and nobody who leaves them lying is worse off.
    internal sealed partial class CampaignAutotest
    {
        static readonly Want[] AllWants=Enumerable.Range(1,3).SelectMany(s=>CampaignRules.Wants(s)).ToArray();

        IEnumerable<Step> Orders()
        {
            Quick();
            yield return Chapter("the deal");
            yield return Do("dealt from the seed",60,Dealt());
            yield return Chapter("the first campaign");
            yield return Must("first: start",900,Fresh(0));
            yield return Do("no slips in the first campaign",60,NoSlips());
            yield return Chapter("the table");
            yield return Must("table: start",900,Fresh(1));
            yield return Do("two slips",200,TwoSlips());
            yield return Do("nobody takes one",300,Ignored());
            yield return Chapter("every thing");
            yield return Must("things: start",900,Fresh(1));
            yield return Do("the screen leads there",60,Errand());
            foreach(var want in AllWants.Where(w=>w!=Want.Generator))
            {
                yield return Do($"{want}: not brought",30,NotBrought(want));
                yield return Do($"{want}: brought",300,Brought(want));
            }
            yield return Chapter("through the visits");
            yield return Must("visits: start",900,Fresh(1));
            yield return Must("kept, broken, and the generator",900,Visits());
            yield return Do("visits: leave",120,LeaveIfInside());
            yield return Chapter("broken on the last morning");
            yield return Must("last: start",900,Fresh(1));
            yield return Must("the box pays for it",900,BrokenLast());
            yield return Do("last: leave",120,LeaveIfInside());
            yield return Chapter("dead on the way home");
            yield return Must("dead: start",900,Fresh(1));
            yield return Do("what he carried is lost",120,LostOnTheWay());
            yield return Do("out",120,OutAgain());
        }

        IEnumerator Fresh(int times)
        {
            played=times;
            yield return Enter(report.seed);
        }
        IEnumerator OutAgain()
        {
            played=0;
            yield return LeaveIfInside();
        }

        IEnumerator Dealt()
        {
            for(int stage=1;stage<=3;stage++)
            {
                var all=CampaignRules.Wants(stage);
                var seen=new Dictionary<Want,int>();
                bool two=true,sides=true;
                for(int seed=0;seed<4000;seed++)
                {
                    var (near,far)=CampaignRules.DealSlips(seed*7919+stage,all);
                    two&=near!=far && near!=Want.None && far!=Want.None;
                    sides&=System.Array.IndexOf(all,near)<System.Array.IndexOf(all,far);
                    foreach(var w in new[]{near,far}) { seen.TryGetValue(w,out int n); seen[w]=n+1; }
                }
                Check($"stage {stage}: always two, the nearer one first",two && sides);
                Check($"stage {stage}: every thing is asked for",all.All(w=>seen.TryGetValue(w,out int n) && n>800),string.Join(", ",seen.Select(p=>p.Key+" "+p.Value)));
            }
            Check("no thing in two stages",AllWants.Distinct().Count()==AllWants.Length);
            var (one,none)=CampaignRules.DealSlips(1,new[]{Want.Bell});
            Check("one is left: one slip",one==Want.Bell && none==Want.None);
            Note("off $2700: "+string.Join(", ",AllWants.Select(w=>$"{w} ${CampaignRules.Struck(2700,w)}")));
            Same("a register out of 2700",CampaignRules.Struck(2700,Want.Register),380);
            Check("every thing has its share",AllWants.All(w=>CampaignRules.Slip(w).off is >=11 and <=20));
            yield break;
        }

        IEnumerator NoSlips()
        {
            State.TestMeetingOver();
            yield return Frames(3);
            Check("nothing on the table",!State.Seasoned && !State.On(CampaignState.SlipTable) && !State.Scenery.SlipPaper(0).gameObject.activeSelf);
            yield return ToDay(2);
            Check("nor later",!State.On(CampaignState.SlipTable));
        }

        IEnumerator TwoSlips()
        {
            Check("a campaign that knows him",State.Seasoned);
            foreach(var want in AllWants) Check($"{want} is there to be found",State.TestFindable(want,out float road),road);
            int since=said.Count,debt=Bank.TargetDebt;
            State.TestMeetingOver();
            yield return Frames(3);
            Same("stage one lies there",State.Level(CampaignState.SlipTable),1f);
            Same("for day 3",State.SlipBy,3);
            foreach(string id in new[]{CampaignState.SlipA,CampaignState.SlipB})
            {
                Check(id+" can be reached",Reach(Device(id),out _)>0,Why(Device(id)));
                string text=Ask(id);
                Note(text.Replace("\n"," / "));
                Check(id+" says what it costs",text.Contains("off the debt") && text.Contains("[E]"),text);
            }
            Check("the table can still be used",Reach(Device(State.Home.Socket("pay")),out _)>0);
            yield return Wait(7);
            Spoke("one line tells about them",since,"slip");

            var before=Snapshot();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("they lie there after loading",changed.Count==0 && State.On(CampaignState.SlipTable) && State.Scenery.SlipPaper(1).gameObject.activeSelf,string.Join("; ",changed));

            var other=State.Level(CampaignState.SlipB);
            Use(CampaignState.SlipA);
            State.Use(CampaignState.SlipB,Me.gameObject);
            yield return Frames(3);
            Check("two hands at once: one promise",(int)State.Promised==(int)State.Level(CampaignState.SlipA) && (int)State.Promised!=(int)other,State.Promised);
            Check("both papers are gone",!State.Scenery.SlipPaper(0).gameObject.activeSelf && !State.Scenery.SlipPaper(1).gameObject.activeSelf);
            Same("a promise costs nothing yet",Bank.TargetDebt,debt);
            yield return Leave();
        }

        // Whoever leaves them lying has the same week as always.
        IEnumerator Ignored()
        {
            yield return Enter(report.seed);
            int debt=Bank.TargetDebt;
            State.TestMeetingOver();
            yield return Frames(2);
            foreach(int day in new[]{3,5,7})
            {
                yield return ToDay(day);
                Check($"day {day}: none left from before",!State.On(CampaignState.SlipTable) && State.Promised==Want.None);
                Same($"day {day}: the same debt",Bank.TargetDebt,debt);
                Same($"day {day}: the ordinary sum",State.DueNow,CampaignRules.Due(debt,day,State.Signed)-State.PaidIn);
                Money(State.DueNow);
                yield return Collector();
                if(day==7) break;
                yield return HeLeaves();
                Same($"day {day}: the next two lie there",(int)State.Level(CampaignState.SlipTable),CampaignRules.StageFor(CampaignRules.NextVisit(day)));
            }
            yield return Leave();
        }

        // What is fetched on foot, seen by somebody at home who has learned to mend long ago.
        IEnumerator Errand()
        {
            State.TestLevel(CampaignState.FirstMend,1);
            EmptyPockets();
            InYard();
            foreach(var (want,id) in new[]{(Want.Proof,"slip/proof"),(Want.Bedding,"slip/bed"),(Want.Gold,"slip/code")})
            {
                State.TestPromise(want,Day.CurrentDay+1);
                yield return Rest(1.5f);
                Check($"{want}: a goal of its own",State.Aim.id==id,$"{State.Aim.id}: {State.Aim.text} / {State.Aim.more}");
            }
            State.TestPromise(Want.None,0);
            State.TestLevel(CampaignState.FirstMend,0);
        }

        // --- one after the other --------------------------------------------------------------------------------

        IEnumerator NotBrought(Want want)
        {
            EmptyPockets();
            InYard();
            State.TestPromise(want,Day.CurrentDay);
            yield return Frames(3);
            int debt=Bank.TargetDebt,since=said.Count;
            Check("nothing here, nothing kept",!State.SlipKept() && State.Promised==want);
            yield return Rest(1.5f);                                   // the goal looks round by the real clock
            string goal=State.Aim.id==null ? "" : State.Aim.id+": "+State.Aim.text+" / "+State.Aim.more;
            Note($"{want}: goal {goal}");
            State.TestBroken();
            yield return Frames(2);
            Same("five percent more",Bank.TargetDebt,debt+CampaignRules.SlipPenalty(debt));
            Same("and the promise is over",State.Promised,Want.None);
            Spoke("he says so",since,"A promise is a promise");
            Same("still playing",Bank.CurrentRunState,End.Playing);
        }

        Vector4 parked;
        IEnumerator Brought(Want want)
        {
            var slip=CampaignRules.Slip(want);
            // Whatever went wrong with the thing before: the cart stands at home.
            var cart=State.Scenery.Cart;
            if(State.CartHome) parked=new Vector4(cart.position.x,cart.position.y,cart.position.z,cart.eulerAngles.y);
            else State.TestCartAt(parked,parked.w);
            State.TestPromise(want,Day.CurrentDay);
            yield return Frames(3);
            if(slip.special) yield return Hauled(want);
            else if(want==Want.Proof) yield return Filmed();
            else if(want==Want.Bedding) yield return Pulled();
            else
            {
                InYard();
                if(slip.mended)
                {
                    var broken=State.TestGive(slip.word,Feet+Me.transform.forward*1.2f);
                    broken.mended=CampaignRules.Pack(57,0,0);
                    Check("a broken one does not count",!State.SlipKept());
                    broken.mended=CampaignRules.Pack(100,0,0);
                    Check("this one is not for sale",State.SlipWants(slip.word,broken.mended));
                }
                else if(want==Want.Gold) Hold(slip.word);
                else
                {
                    var box=State.TestGive(slip.word,Feet+Me.transform.forward*1.2f);
                    box.mended=CampaignRules.Pack(100,0,0);
                    Check("an opened one is an empty one",!State.SlipKept());
                    box.mended=0;
                }
                yield return Frames(3);
            }
            int debt=Bank.TargetDebt,things=State.TestItems.Values.Count(i=>i),since=said.Count;
            Check("he takes it",State.SlipKept());
            yield return Frames(3);
            Same("struck off",Bank.TargetDebt,debt-CampaignRules.Struck(debt,want));
            if(slip.word!=null && !slip.special) Same("the thing is gone",State.TestItems.Values.Count(i=>i),things-1);
            Check("only once",!State.SlipKept() && State.Promised==Want.None);
            Spoke("he says what it was worth",since,"off the debt");
            EmptyPockets();
        }

        bool CartTo(Vector3 at,float near)
        {
            for(int a=0;a<16;a++)
            {
                var p=at+Quaternion.Euler(0,a*22.5f,0)*Vector3.forward*near;
                if(!State.Ground(p,out var floor) || Mathf.Abs(floor.y-at.y)>3) continue;
                State.TestCartAt(floor,a*22.5f);
                return true;
            }
            return false;
        }

        void BesideOf(WorldDevice d)
        {
            if(Reach(d,out var spot)>0) Warp(spot.foot);
            else Need(d.id+" can be reached",false,Why(d));
        }

        IEnumerator Hauled(Want want)
        {
            var slip=CampaignRules.Slip(want);
            var cart=State.Scenery.Cart;
            Vector3 stood=cart.position;
            float turned=cart.eulerAngles.y;
            string old=want==Want.Blade ? State.Key(WorldPoi.Kind.Sawmill,"saw") : State.Key(WorldPoi.Kind.Settlement,want==Want.Stove ? "kitchen" : "bell");
            var d=Device(old);
            Need("it is in its place",d && !State.Missing(want));
            BesideOf(d);
            string text=Ask(d);
            Check("without the cart: too heavy",text.Contains("bring the cart"),text);
            State.TestLoosened(old,Me.gameObject);
            Check("and it stays",!State.Missing(want));
            var middle=d.GetComponent<Collider>() ? d.GetComponent<Collider>().bounds.center : d.transform.position;
            Need("the cart gets beside it",CartTo(middle,4));
            yield return Frames(3);
            BesideOf(d);
            text=Ask(d);
            Check("with the cart: hold E",text.StartsWith("[E] Hold"),text);
            int boards=State.CargoBoards;
            yield return ByHand(d,slip.work);
            State.TestLoosened(old,Me.gameObject);
            yield return Wait(.6f);
            Same("two at once: one piece on the cart",State.CargoBoards-boards,CampaignRules.Boards(slip.word));
            Check("a body on the boards",State.Scenery.Cart.Cast<Transform>().Any(t=>t.name=="Cargo"));
            Check("the old place says it is gone",!Ask(d).StartsWith("[E]") && State.Missing(want),Ask(d));
            Check("not at home yet",!State.SlipKept());
            State.Unload(Me.gameObject);
            Check("nobody lifts it down out here",State.CargoBoards>boards);
            if(want==Want.Bell) yield return Rings();

            var before=Snapshot();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("saved on the way",changed.Count==0 && State.Promised==want && State.Missing(want) && State.CargoBoards>boards,string.Join("; ",changed));

            State.TestCartAt(stood,turned);
            yield return Frames(3);
            InYard();
            Need("the cart is home",State.CartHome);
            State.Unload(Me.gameObject);
            yield return Frames(3);
            var body=State.Scenery.SlipBody(want);
            Check("it stands in the yard",State.CargoBoards==boards && body.gameObject.activeSelf && State.Fenced(body.position),body.position);
            Note($"measures {CampaignScenery.LocalBounds(State.Scenery.SlipLook(slip.word).transform).size:0.00}");
            Check("it has a size",Shape(Device(CampaignState.SpecialId(want))).size.magnitude is >.3f and <5,Shape(Device(CampaignState.SpecialId(want))).size);

            // The wolf takes it, and it can be fetched back.
            Check("the wolf wants it",State.Best(out var best,out var at,out _) && best==slip.word,best);
            Check("he gets it, once",State.Remove(slip.word,at) && !State.Remove(slip.word,at));
            Check("then it is not here",!State.SlipKept());
            State.Put(slip.word,State.TestHunt.Lair);
            yield return Frames(3);
            Check("it stands by its bed",body.gameObject.activeSelf && Flat(body.position,State.TestHunt.Lair)<6,Flat(body.position,State.TestHunt.Lair));
            Need("the cart gets there",CartTo(body.position,3.5f));
            yield return Frames(3);
            var again=Device(CampaignState.SpecialId(want));
            BesideOf(again);
            State.TestLoosened(again.id,Me.gameObject);
            yield return Frames(2);
            Check("and is on the cart again",State.CargoBoards>boards && !body.gameObject.activeSelf);
            State.TestCartAt(stood,turned);
            yield return Frames(3);
            InYard();
        }

        // E is held as long as it takes. Code without the keys of the test only gives the answer at the end.
        IEnumerator ByHand(WorldDevice d,float seconds)
        {
            if(!CampaignKeys.Listened) { State.TestLoosened(d.id,Me.gameObject); yield break; }
            Need("he looks at it",Reach(d,out var spot)>0,Why(d));
            Warp(spot.foot);
            Look(spot.aim);
            CampaignKeys.On=true;
            yield return Frames(3);
            Look(spot.aim);
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Frames(3);
            Check("he works on it",CampaignToil.On,CampaignToil.Words);
            float took=0;
            for(;took<seconds+4 && CampaignToil.On;took+=Time.deltaTime) yield return null;
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Around("as long as it takes",took,seconds,.6);
            yield return Frames(3);
        }

        // The bell rings while somebody pulls it.
        IEnumerator Rings()
        {
            var cart=State.Scenery.Cart;
            if(State.Ground(cart.TransformPoint(0,0,2.1f),out var floor)) Warp(floor);
            Look(cart.position+Vector3.up*.6f);
            State.Use(Barrow.id,Me.gameObject);
            yield return Frames(3);
            Need("he pulls it",State.CartTaken);
            bool rang=false;
            for(float t=0;t<4 && !rang;t+=Time.deltaTime)
            {
                Hull.Move((Me.transform.forward*2+Vector3.down*3)*Time.deltaTime);
                rang=State.TestRinging>4;
                yield return null;
            }
            Check("it rings",rang,State.TestRinging);
            // The strap around its clapper: the wolf has to be much nearer to hear it.
            float tied=State.Level(CampaignState.TiedId),heard=0;
            void Hears(Vector3 at,float radius,string tag) { if(tag=="Bell") heard=radius; }
            NoiseSystem.OnNoiseEmitted+=Hears;
            foreach(bool strapped in new[]{false,true})
            {
                State.TestLevel(CampaignState.TiedId,strapped ? State.TestCargo.ToList().IndexOf(CampaignRules.BellWord)+1 : 0);
                heard=0;
                for(float t=0;t<CampaignRules.BellEvery+3 && heard==0;t+=Time.deltaTime)
                {
                    Hull.Move((Me.transform.forward*(t%2<1 ? 2 : -2)+Vector3.down*3)*Time.deltaTime);
                    yield return null;
                }
                Same(strapped ? "the strapped bell is heard" : "the loose bell is heard",heard,strapped ? CampaignRules.BellTied : CampaignRules.BellReach);
            }
            NoiseSystem.OnNoiseEmitted-=Hears;
            State.TestLevel(CampaignState.TiedId,tied);
            State.Use(Barrow.id,Me.gameObject);
            yield return Frames(2);
        }

        IEnumerator Pulled()
        {
            var d=Device(CampaignState.SlipBed);
            Check("there is something to pull at",d && d.gameObject.activeInHierarchy && Flat(d.transform.position,State.TestHunt.Lair)<4,d.transform.position);
            guarded=true;
            BesideOf(d);
            Check("the text at the bed",Ask(d).StartsWith("[E] Hold"),Ask(d));
            yield return ByHand(d,CampaignRules.Slip(Want.Bedding).work);
            yield return Frames(2);
            Check("in his pocket, not at home",State.Level(CampaignState.SlipGot)==1 && !State.SlipKept());
            yield return Carried();
        }

        IEnumerator Filmed()
        {
            var wolf=WerewolfAI.All.FirstOrDefault(w=>w && w.IsActiveInWorld);
            Need("there is a wolf by day",wolf);
            guarded=true;
            Hold("Loot_Camera");
            bool placed=false;
            for(int a=0;a<24 && !placed;a++)
            {
                var p=wolf.transform.position+Quaternion.Euler(0,a*15,0)*Vector3.forward*(a%2==0 ? 15 : 9);
                if(!State.Ground(p,out var floor) || !CampaignState.Clear(floor,.42f)) continue;
                Warp(floor);
                Look(wolf.transform.position+Vector3.up*.6f);
                yield return Wait(1.2f);
                placed=State.Level(CampaignState.SlipFilm)>0;
            }
            Need("he has it in the picture",placed);
            float had=State.Level(CampaignState.SlipFilm);
            Me.transform.rotation*=Quaternion.Euler(0,180,0);
            yield return Wait(1);
            had=State.Level(CampaignState.SlipFilm);
            yield return Wait(2);
            Around("looking away does not count",State.Level(CampaignState.SlipFilm),had,.01);
            Look(wolf.transform.position+Vector3.up*.6f);
            yield return Until("twenty seconds",26,()=>State.Level(CampaignState.SlipGot)==1,()=>State.Level(CampaignState.SlipFilm));
            yield return Carried();
        }

        IEnumerator Carried()
        {
            var before=Snapshot();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("saved with it in the pocket",changed.Count==0 && State.Level(CampaignState.SlipGot)>=1,string.Join("; ",changed));
            InYard();
            yield return Until("home",5,()=>State.Level(CampaignState.SlipGot)==2);
            guarded=false;
        }

        // --- with the man himself ------------------------------------------------------------------------------------

        IEnumerator Visits()
        {
            InYard();
            State.TestPromise(Want.Television,3);
            var tv=State.TestGive(Tv,Feet+Me.transform.forward*1.2f);
            tv.mended=CampaignRules.Pack(100,0,0);
            yield return ToDay(3);
            if(!tv) { InYard(); tv=State.TestGive(Tv,Feet+Me.transform.forward*1.2f); tv.mended=CampaignRules.Pack(100,0,0); }
            int debt=Bank.TargetDebt;
            yield return Collector();
            yield return Wait(1);
            int less=debt-CampaignRules.Struck(debt,Want.Television);
            Same("he takes it before he counts",Bank.TargetDebt,less);
            Same("and wants less",State.DueNow,CampaignRules.Due(less,3,State.Signed));
            Money(State.DueNow);
            yield return HeLeaves();
            Same("no strike",State.Strikes,0);
            Same("stage two on the table",(int)State.Level(CampaignState.SlipTable),2);

            State.TestPromise(Want.Bust,5);
            yield return ToDay(5);
            Money(State.DueNow+100);
            yield return Collector();
            yield return HeLeaves();
            Same("broken: five percent on top",Bank.TargetDebt,less+CampaignRules.SlipPenalty(less));
            Same("no strike for it",State.Strikes,0);
            Same("the box keeps the rest",Bank.CurrentMoney,100);
            Same("stage three on the table",(int)State.Level(CampaignState.SlipTable),3);

            State.TestPromise(Want.Generator,7);
            yield return ToDay(6);
            State.TestTank(80);
            Use(State.Home.Socket("generator"));
            yield return Frames(3);
            Check("the fence runs on day 6",State.On(CampaignState.Power));
            Day.ForceStartNight();
            yield return Wait(1);
            Check("at dusk his men have it",State.On(CampaignState.Hostage) && !State.On(CampaignState.Power) && !State.Scenery.Generator.gameObject.activeInHierarchy);
            yield return Enter(report.seed,false);
            Check("still after loading",State.On(CampaignState.Hostage) && State.Promised==Want.Generator);
            debt=Bank.TargetDebt;
            Day.ForceStartNextDay();
            yield return Frames(5);
            Check("in the morning it is back",!State.On(CampaignState.Hostage) && State.Scenery.Generator.gameObject.activeInHierarchy);
            yield return Collector();
            yield return Wait(1);
            Same("the share of the generator off",Bank.TargetDebt,debt-CampaignRules.Struck(debt,Want.Generator));
            Money(State.DueNow);
            Use(State.Home.Socket("pay"));
            yield return Frames(3);
            Same("free",Bank.CurrentRunState,End.DebtPaidDecision);
            State.Decide(false);
        }

        IEnumerator BrokenLast()
        {
            yield return PayUpTo(3);
            yield return PayUpTo(5);
            State.TestPromise(Want.Gold,7);
            yield return ToDay(7);
            int debt=Bank.TargetDebt;
            Money(State.DueNow+40);
            yield return Collector();
            yield return Until("he counts",CampaignRules.Wait(7)+4,()=>Bank.CurrentRunState!=End.Playing,()=>State.Collector);
            Same("nobody loses by a promise",Bank.CurrentRunState,End.DebtPaidDecision);
            Same("only what was left is gone",Bank.CurrentMoney,Mathf.Max(0,40-CampaignRules.SlipPenalty(debt)));
            State.Decide(false);
        }

        IEnumerator LostOnTheWay()
        {
            State.TestPromise(Want.Bedding,3);
            yield return Frames(3);
            var d=Device(CampaignState.SlipBed);
            BesideOf(d);
            State.TestLoosened(d.id,Me.gameObject);
            yield return Frames(2);
            Same("he has it",State.Level(CampaignState.SlipGot),1f);
            yield return Dies();
            yield return Wait(1);
            Same("it is lost with him",State.Level(CampaignState.SlipGot),0f);
            Same("but not the promise",State.Promised,Want.Bedding);
        }

        // --- two of them ----------------------------------------------------------------------------------------------

        IEnumerator HostSlips()
        {
            EmptyPockets();
            State.TestLay(3);
            yield return Rest(1);
            Flag("slips-lie",(int)State.Level(CampaignState.SlipA)+" "+(int)State.Level(CampaignState.SlipB));
            yield return Meet("slips-taken",90);
            yield return Soon("the friend has promised it",10,()=>State.Promised!=Want.None);
            Check("the one he took",State.Promised==(Want)(int)State.Level(CampaignState.SlipB),State.Promised);
            // The bell, with the cart beside it, and two who work on it at once.
            var cart=State.Scenery.Cart;
            Vector3 stood=cart.position;
            float turned=cart.eulerAngles.y;
            int boards=State.CargoBoards;
            State.TestPromise(Want.Bell,3);
            var bell=Device(State.Key(WorldPoi.Kind.Settlement,"bell"));
            Need("the cart gets beside it",CartTo(bell.GetComponent<Collider>().bounds.center,4));
            BesideOf(bell);
            yield return Rest(1);
            Flag("slips-bell");
            yield return Meet("slips-beside",60);
            State.TestLoosened(bell.id,Me.gameObject);
            Flag("slips-now");
            yield return Meet("slips-loose",60);
            Same("one bell on the cart",State.CargoBoards-boards,4);
            State.TestCartAt(stood,turned);
            yield return Rest(.7f);
            int debt=Bank.TargetDebt;
            State.TestPromise(Want.Bell,Day.CurrentDay);
            Check("he takes it",State.SlipKept());
            Flag("slips-kept",Bank.TargetDebt.ToString());
            Check("less debt",Bank.TargetDebt<debt,Bank.TargetDebt);
            yield return Meet("slips-end",60);
            // The rest of the evening plays with the bell in its place and the ordinary sum.
            State.TestData.extra+=debt-Bank.TargetDebt;
            Bank.SetDebt(debt);
            foreach(string id in new[]{CampaignState.SpecialId(Want.Bell),CampaignState.SlipTable,CampaignState.SlipTaken,CampaignState.SeasonedKey}) State.TestLevel(id,0);
            State.SaveNow();
        }

        IEnumerator GuestSlips()
        {
            EmptyPockets();
            string told=null;
            yield return Meet("slips-lie",90,t=>told=t);
            yield return Soon("he sees both",10,()=>State.On(CampaignState.SlipTable) && State.Scenery.SlipPaper(0).gameObject.activeSelf && State.Scenery.SlipPaper(1).gameObject.activeSelf);
            Same("the same two",(int)State.Level(CampaignState.SlipA)+" "+(int)State.Level(CampaignState.SlipB),told);
            yield return Approach(Device(CampaignState.SlipB));
            yield return Soon("it is taken",10,()=>State.Promised!=Want.None && !State.Scenery.SlipPaper(0).gameObject.activeSelf);
            Flag("slips-taken");
            yield return Meet("slips-bell",90);
            yield return Soon("he knows about the bell",10,()=>State.Promised==Want.Bell);
            var bell=Device(State.Key(WorldPoi.Kind.Settlement,"bell"));
            BesideOf(bell);
            yield return Rest(1);
            Check("the text at the bell",Ask(bell).StartsWith("[E] Hold"),Ask(bell));
            Flag("slips-beside");
            yield return Meet("slips-now",60);
            State.TestSays(bell.id);
            yield return Soon("the bell is on the cart",10,()=>State.Missing(Want.Bell) && State.Word("cart").Contains(CampaignRules.BellWord));
            Check("and not on its post",!Ask(bell).StartsWith("[E]"),Ask(bell));
            Flag("slips-loose");
            yield return Meet("slips-kept",60,t=>told=t);
            yield return Soon("the same debt",10,()=>Bank.TargetDebt.ToString()==told,()=>Bank.TargetDebt);
            Same("no promise left",State.Promised,Want.None);
            Flag("slips-end");
        }
    }
}
