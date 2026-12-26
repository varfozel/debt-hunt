using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using End=GameManager.RunState;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // A whole campaign, played by somebody who wants to win it. He walks with the keys, knows what a player can see, carries what fits into four
    // pockets and takes the work from the radio. Nothing is given to him and nothing is set. What comes out is a diary: money, hearts, deaths, time.
    internal sealed partial class CampaignAutotest
    {
        // Who plays. Careful: at home behind the wire before dark, there he mends what he has found. Bold: takes the work of the night and
        // looks for the relics. Lazy: walks, stays near the cabin, takes his time and does nothing the radio asks for.
        sealed class Nature
        {
            public string name;
            public bool nights,jobs,bench,walks;
            public float wit=.7f,reach=9999,hand=.8f;                    // seconds before he decides, how far from the cabin, how many blows sit
            // No machine: crooked ways, only a part of them at a run, and seconds of looking before a search, before every thing, at bench and table.
            public float pace=1,runs=1,looks,picks,counts;
            public bool all;                                             // everything is fixed up before it is sold
            public int relics=-1;                                        // how many he fetches in a night, below zero as many as he can
            public bool cart=true,heals;                                 // follows the line to the handcart; buys a medkit after a bite
            public bool creeps,yields,distant;                           // ducks without a light while the wolf is near; leaves his line first; goes for the farthest relic
            public bool plans,greedy;                                    // does not follow the goal line but has a plan of his own; the one of somebody who knows the game and wants money
        }
        static readonly Nature[] natures=
        {
            new() {name="careful",jobs=true,bench=true,plans=true},
            new() {name="bold",nights=true,jobs=true,bench=true,plans=true},
            new() {name="lazy",walks=true,wit=3,reach=190,plans=true},
            new() {name="strong",nights=true,jobs=true,bench=true,plans=true,greedy=true,wit=.1f,hand=.95f},
            new() {name="newcomer",wit=1.2f,hand=.55f},
            new() {name="stays",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=0,heals=true},
            new() {name="carries",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=0,cart=false,heals=true},
            new() {name="mends",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=0,bench=true,all=true,heals=true},
            new() {name="fetches",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=1,heals=true},
            new() {name="both",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=1,bench=true,all=true,heals=true},
            new() {name="hunted",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=2,cart=false},
            new() {name="ducks",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=2,cart=false,creeps=true,yields=true},
            new() {name="crawls",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=2,cart=false,creeps=true},
            new() {name="distant",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=1,cart=false,distant=true},
            new() {name="creeper",wit=1.2f,hand=.667f,pace=.8f,runs=.5f,looks=6,picks=3,counts=10,relics=1,cart=false,distant=true,creeps=true,yields=true}
        };
        Nature self=natures[0];
        bool bold => self.nights;
        // "-dhwho careful,lazy" plays only these.
        static IEnumerable<string> Players(string all) => Argument("-dhwho",all).Split(',').Where(w=>natures.Any(n=>n.name==w));

        IEnumerable<Step> Life()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            foreach(string who in Players("careful,bold"))
            {
                yield return Chapter(who);
                yield return Must(who+": start",900,Enter(report.seed,welcome:true));
                yield return Do(who+": from the first morning to the end",7200,Live(who));
                yield return Do(who+": the diary",30,Written(who));
                yield return Do(who+": leave",120,LeaveIfInside());
            }
        }

        IEnumerator Fingers()
        {
            Need("the code listens to the keys of the test",CampaignKeys.Listened,"this scenario needs code made by tools/swap.sh");
            yield break;
        }

        // --- the diary -----------------------------------------------------------------------------------------------

        sealed class Leaf
        {
            public int day,money,left,earned,paid,due,hearts,rest,hits,deaths,found,opened,sales,jobs,wages,stuck;
            public bool night;
            public float seconds,walked,indoors,idle,near,hunted,silence,circled,slept,bench;
            public int shots,spots,relics,mended,gain,lent,fuel,tank,tankLeft;
            public float dark,choked;                                    // seconds of the night without current, and how many of them for the fuel line
            public string job="",silent="";
            public int doubled;                                          // what was sold on its day of double price, half of it because of that
            public readonly Dictionary<string,int> from=new();           // where the money of these hours came from
            public readonly Dictionary<string,float> spent=new();        // and what the seconds went into
            // The wolf at the house: how often he came, how long he stood there and what he did; how long he was behind the fence and in the
            // cabin; how long somebody inside had nothing between himself and him, and how long a shut door kept him off.
            public int came,broke,hurtIn,hurtYard,barsHome;
            public float stood,yard,within,danger,held,burnt;
            public readonly Dictionary<string,float> acts=new();
        }
        readonly List<Leaf> diary=new();
        Leaf leaf;
        bool living;
        float calm;
        string doing="";
        int pulse,hadHearts,hadThings;
        readonly bool[] hadWork=new bool[2];
        Vector3 trod;

        void NewLeaf()
        {
            EndLeaf();
            leaf=new Leaf {day=Day.CurrentDay,night=Day.IsNight,money=Bank.CurrentMoney,earned=State.TestData.earned,paid=State.PaidIn,due=State.DueNow,hearts=Body.CurrentHearts,tank=Mathf.RoundToInt(State.TestFuel)};
            diary.Add(leaf);
            calm=0;
            foreach(var id in seen.Where(p=>!p.Value || p.Value.IsInInventory).Select(p=>p.Key).ToArray()) seen.Remove(id);
            if(!leaf.night) looked.Clear();
            NewLight();
            hadWork[0]=State.WorkDone(false);
            hadWork[1]=State.WorkDone(true);
        }

        void EndLeaf()
        {
            if(leaf==null) return;
            Silence();
            leaf.left=Bank.CurrentMoney;
            leaf.earned=State.TestData.earned-leaf.earned;
            leaf.paid=State.PaidIn-leaf.paid;
            leaf.rest=Body.CurrentHearts;
            leaf.tankLeft=Mathf.RoundToInt(State.TestFuel);
            leaf.barsHome=goldAtHome.Count(b=>b && !b.IsInInventory)+Count("Loot_GoldBar");
            Note("diary: "+Told(leaf));
            PhaseLine(leaf);
            leaf=null;
        }

        void Silence()
        {
            if(calm>leaf.silence) { leaf.silence=calm; leaf.silent=doing; }
            calm=0;
        }

        static string Told(Leaf l) => FormattableString.Invariant($"day {l.day}{(l.night ? " night" : "")}, {l.seconds:0} s: ${l.money} to ${l.left}, earned {l.earned}, paid in {l.paid} (due {l.due}), ")+
            FormattableString.Invariant($"hearts {l.hearts} to {l.rest}, {l.hits} hits, {l.deaths} deaths, {l.walked:0} m on foot, {l.found} things found, {l.opened} crates, {l.sales} sales, ")+
            FormattableString.Invariant($"{l.spots} small places, {l.relics} relics, {l.mended} mended for {l.gain}, {(l.lent>0 ? $"SHORT BY {l.lent}, " : "")}")+
            FormattableString.Invariant($"work {l.jobs} for {l.wages}, wolf near {l.near:0} s, circling {l.circled:0} s, hunting {l.hunted:0} s, {l.shots} shots and flares, asleep {l.slept:0} s, indoors {l.indoors:0} s, waiting {l.idle:0} s, nothing happened for {l.silence:0} s ({l.silent}), ")+
            FormattableString.Invariant($"tank {l.tank} to {l.tankLeft}, {l.fuel} for fuel{(l.night ? $", without current {l.dark:0} s, {l.choked:0} of them for the fuel line" : "")}")+(l.job=="" ? "" : ", "+l.job);

        // In every frame, beside everything he does. It only looks.
        void Diarist()
        {
            if(!session || !session.Playing || !State || !Me) return;
            if(leaf==null || leaf.day!=Day.CurrentDay || leaf.night!=Day.IsNight) NewLeaf();
            Origins();
            float dt=Time.deltaTime;
            leaf.seconds+=dt;
            Hours(dt);
            AtTheHouse(dt);
            var at=Feet;
            if(Flat(trod,at)<1.2f) leaf.walked+=Flat(trod,at);
            trod=at;
            int hearts=Body.CurrentHearts;
            if(hearts<hadHearts)
            {
                leaf.hits++;
                if(Indoors(at)) leaf.hurtIn++;
                else if(Inner(at)) leaf.hurtYard++;
                if(Body.IsDead) { leaf.deaths++; Note($"he dies {Where()}, {doing}"); }
            }
            hadHearts=hearts;
            float wolf=Hunt.Out.Any() ? Hunt.Out.Min(w=>Vector3.Distance(w.transform.position,at)) : 999;
            if(wolf<40) leaf.near+=dt;
            if(Hunt.Out.Any(w=>w.IsChasingPlayer)) leaf.hunted+=dt;
            if(Hunt.Out.Any(w=>w.CurrentState==WerewolfState.Stalking)) leaf.circled+=dt;
            if(State.Lies(Me)) leaf.slept+=dt;
            if(leaf.night && !State.On(CampaignState.Power) && !State.On(CampaignState.Hostage)) { leaf.dark+=dt; if(State.On(CampaignState.Choke)) leaf.choked+=dt; }
            if(Flat(at,State.Home.transform.position)<4.2f) leaf.indoors+=dt;
            int have=0;
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(Bag.GetSlot(i)) have+=Bag.GetSlot(i).StackCount;
            if(have>hadThings) leaf.found+=have-hadThings;
            hadThings=have;
            for(int i=0;i<2;i++) if(!hadWork[i] && State.WorkDone(i==1)) { hadWork[i]=true; leaf.jobs++; leaf.wages+=State.Work(i==1).pay; }
            Lend();
            // Something new: money, a word on the screen, a blow, a thing in the pocket, or the wolf.
            int now=HashCode.Combine(Bank.CurrentMoney,said.Count,hearts,have);
            if(now!=pulse || wolf<25) { Silence(); pulse=now; }
            else calm+=dt;
        }

        string Where()
        {
            var at=Feet;
            var site=State.Grid.locations.Where(l=>l).OrderBy(l=>Flat(l.transform.position,at)-l.radius).First();
            return $"{Mathf.Max(0,Flat(site.transform.position,at)-site.radius):0} m from {CampaignState.PlaceName(site.kind)}";
        }

        IEnumerator Written(string who)
        {
            var text=new StringBuilder("day;night;seconds;money;left;earned;paid;due;hearts;rest;hits;deaths;walked;found;crates;sales;jobs;wages;near;circled;hunted;shots;slept;indoors;waiting;silence;stuck;job;spots;relics;mended;gain;bench;short;fuel;tank;dark\n");
            foreach(var l in diary)
                text.Append(string.Join(";",new object[]{l.day,l.night ? 1 : 0,Mathf.Round(l.seconds),l.money,l.left,l.earned,l.paid,l.due,l.hearts,l.rest,l.hits,l.deaths,Mathf.Round(l.walked),l.found,l.opened,l.sales,
                    l.jobs,l.wages,Mathf.Round(l.near),Mathf.Round(l.circled),Mathf.Round(l.hunted),l.shots,Mathf.Round(l.slept),Mathf.Round(l.indoors),Mathf.Round(l.idle),Mathf.Round(l.silence),l.stuck,l.job,l.spots,l.relics,l.mended,l.gain,Mathf.Round(l.bench),l.lent,l.fuel,l.tank,Mathf.Round(l.dark)}.Select(o=>Convert.ToString(o,CultureInfo.InvariantCulture)))).Append('\n');
            File.WriteAllText(Path.Combine(folder,$"life_{who}.csv"),text.ToString());
            Measure(who+": earned",diary.Sum(l=>l.earned),"$");
            Measure(who+": deaths",diary.Sum(l=>l.deaths));
            Measure(who+": hits",diary.Sum(l=>l.hits));
            Measure(who+": the wolf circled him for",diary.Sum(l=>l.circled),"s");
            Measure(who+": the wolf hunted him for",diary.Sum(l=>l.hunted),"s");
            Measure(who+": shots and flares",diary.Sum(l=>l.shots));
            Measure(who+": asleep",diary.Sum(l=>l.slept),"s");
            Measure(who+": work done",diary.Sum(l=>l.jobs));
            Measure(who+": small places searched",diary.Sum(l=>l.spots));
            Measure(who+": relics brought home",diary.Sum(l=>l.relics));
            Measure(who+": things mended",diary.Sum(l=>l.mended));
            Measure(who+": worth more by that",diary.Sum(l=>l.gain),"$");
            Measure(who+": paid by the radio",diary.Sum(l=>l.wages),"$");
            Measure(who+": on foot",diary.Sum(l=>l.walked),"m");
            Measure(who+": waiting for something",diary.Sum(l=>l.idle),"s");
            Measure(who+": longest time without anything new",diary.Count>0 ? diary.Max(l=>l.silence) : 0,"s");
            Measure(who+": the game lasted",diary.Sum(l=>l.seconds)/60,"min");
            Check(who+": nothing held him",diary.Sum(l=>l.stuck)==0,diary.Sum(l=>l.stuck));
            yield break;
        }

        // --- day after day --------------------------------------------------------------------------------------------

        // Kept: whatever is missing when the collector counts is put into the box, and written down. So every week has its seven mornings.
        IEnumerator Live(string who,bool kept=false,int dawn=99)
        {
            self=natures.First(n=>n.name==who);
            lender=kept;
            Forget();
            guarded=paused=false;
            diary.Clear();
            seen.Clear();
            looked.Clear();
            searched.Clear();
            refused.Clear();
            tried.Clear();
            orders.Clear();
            story.Clear();
            leaf=null;
            trod=Feet;
            hadHearts=Body.CurrentHearts;
            hadThings=0;
            Unpacked();
            living=true;
            Cursor.lockState=CursorLockMode.Locked;
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            try
            {
                yield return null;
                int turns=0,idle=0;
                while(Bank.CurrentRunState==End.Playing && Day.CurrentDay<dawn && turns++<9000)
                {
                    var at=Feet;
                    float clock=Time.time;
                    yield return self.greedy ? Strives() : Deed();
                    CampaignKeys.Stick=Vector2.zero;
                    yield return null;
                    string bad=Wrong();
                    if(bad!=null) { Check($"everything is in order after '{doing}'",false,bad); break; }
                    // Nobody decides forty times in a second.
                    idle=Time.time-clock<.1f && Flat(at,Feet)<.1f ? idle+1 : 0;
                    if(idle<25) continue;
                    idle=0;
                    Note($"nothing to do at {Spot3(Feet)}: {doing}");
                    yield return Pause(4,"without a plan");
                }
                if(Day.CurrentDay<dawn) yield return Wait(3);
                var end=Bank.CurrentRunState;
                Note($"{who}: {end} on day {Day.CurrentDay}, {State.PaidIn} of {Bank.TargetDebt} paid, {Bank.CurrentMoney} left, earned {State.TestData.earned}");
                EndLeaf();
                living=false;
                if(end==End.Playing && Day.CurrentDay>=dawn) yield break;
                if(end==End.DebtPaidDecision) { State.Decide(false); yield return Frames(5); }
                Check("the campaign has an end",Bank.CurrentRunState is End.Extracted or End.Escaped or End.Defeated,Bank.CurrentRunState);
                Check("and the end has its card",State.Summary!=null);
            }
            finally
            {
                living=false;
                leaf=null;
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                if(CampaignMenu.Open) CampaignMenu.Close();
            }
        }

        // One decision, and what follows from it.
        IEnumerator Deed()
        {
            if(CampaignMenu.Open) CampaignMenu.Close();
            if(Body.IsDead) { yield return Pause(1,"dead"); yield break; }
            if(Threat() is WerewolfAI wolf) { yield return Escape(wolf); yield break; }
            if(OnWatch && Circler()) { yield return StareDown(24); yield break; }
            if(CampaignTalk.On) { doing="listens to "+CampaignTalk.Who; CampaignKeys.Rest(); yield return Wait(.5f); yield break; }
            yield return Wait(self.wit);
            Glance();
            bool night=Day.IsNight,home=AtHome;
            int goods=Wares();
            if(home)
            {
                if(State.On(CampaignState.Choke)) { yield return Attend("clears the fuel line",State.Home.Socket("generator"),""); yield break; }
                if(HasGold() && State.Visit==CampaignState.Call.Waiting && State.DueNow>0) { yield return Attend("gives the collector gold",State.Home.Socket("collector"),"Loot_GoldBar"); yield break; }
                if(ToMend(out int broken)) { yield return Mend(broken); yield break; }
                if(goods>0) { yield return Sell(); yield break; }
                if(State.CodeKnown && !State.SafeOpen && !State.CollectorHere) { yield return Attend("opens the safe",State.Home.Socket("safe"),""); yield return Wait(1); yield break; }
                if(Body.CurrentHearts<2 && Heal() is IEnumerator cure) { yield return cure; yield break; }
                if(Engine() is IEnumerator fuel) { yield return fuel; yield break; }
                if(Parcel() is LootItem parcel) { yield return Fetch(parcel,"a parcel"); yield break; }
                if(Wanting(out int ware)) { yield return Order(ware); yield break; }
                if(night && (!bold || Body.CurrentHearts<2 || CampaignRules.Rule(Day.CurrentDay)==NightRule.Siege)) { yield return SitTight(); yield break; }
            }
            // The collector counts what is in the box, and the box is at home.
            bool wanted=State.CollectorHere && Bank.CurrentMoney<State.DueNow && goods>0;
            bool fading=Glowing()>0 && (Glowing()>=3 || Day.PhaseTimeRemaining<WayHome+25);
            if(wanted || fading || Late() || Full && goods>=120 || goods>=700)
            { yield return GoHome(wanted ? "brings the money" : fading ? "before the relics turn to dust" : Late() ? "before dark" : "with full pockets"); yield break; }
            var goal=Best(out string why);
            if(goal!=null) { Note(why); yield return goal; yield break; }
            if(!home) { yield return GoHome("nothing left to look for"); yield break; }
            if(night) { yield return SitTight(); yield break; }
            yield return Sleep("waits for dusk, nothing left to look for");
        }

        // Whoever has nothing to do lies down. Then the hours run, unless somebody or something is at the fence.
        IEnumerator Sleep(string why)
        {
            if(!State.CollectorHere && (!Day.IsNight || State.Sleepy && !State.On(CampaignState.Choke)))
            {
                yield return Attend("lies down",State.Home.Socket("bunk"),"");
                yield return Frames(4);
                doing="sleeps";
                while(State.Lies(Me) && !Body.IsDead) yield return null;
            }
            yield return Pause(5,why);
        }

        // --- what he knows ----------------------------------------------------------------------------------------------

        readonly Dictionary<string,LootItem> seen=new();                 // lies there, and he has seen it
        readonly HashSet<string> looked=new();                          // crates and marks he has looked at since dawn
        readonly HashSet<string> searched=new();                        // places he has been to at all

        bool AtHome => Flat(Feet,State.Home.transform.position)<State.Scenery.Ring-1;
        bool Full => !Enumerable.Range(0,PlayerInventory.SlotCount).Any(i=>!Bag.GetSlot(i));
        bool HasGold() => Count("Loot_GoldBar")>0;
        // What he would sell now. The gold waits for the collector, who gives more for it.
        bool ForSale(LootItem item) => item && !Named(item,"ForestMushroom") && !Named(item,"Loot_GoldBar") && State.Worth(item)>0;
        int Wares() => Enumerable.Range(0,PlayerInventory.SlotCount).Sum(i=>ForSale(Bag.GetSlot(i)) ? State.Worth(Bag.GetSlot(i)) : 0);
        // An empty hand sells everything but the gold at once. With four full pockets he starts with one thing.
        void OfferUp() { if(!FreeHand()) for(int k=0;k<PlayerInventory.SlotCount;k++) if(ForSale(Bag.GetSlot(k))) { Bag.SelectSlot(k); break; } }

        // How far he can make out a thing on the ground, and only where nothing stands before it.
        bool Visible(Vector3 at,float far)
        {
            var eye=Feet+Vector3.up*EyeHeight;
            var way=at-eye;
            if(way.magnitude>far) return false;
            int n=Physics.RaycastNonAlloc(new Ray(eye,way.normalized),floors,Mathf.Max(.1f,way.magnitude-.3f),~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(!Mine(floors[i].collider) && !floors[i].collider.GetComponentInParent<LootItem>() && !floors[i].collider.GetComponentInParent<WerewolfAI>()) return false;
            return true;
        }

        float Sight => Day.IsNight ? 11 : State.World==WorldCondition.Fog ? 16 : 22;

        void Glance()
        {
            float far=Sight;
            foreach(var pair in State.TestItems)
            {
                var item=pair.Value;
                if(!item || item.IsInInventory || seen.ContainsKey(pair.Key)) continue;
                var at=item.transform.position;
                float glow=Dust(pair.Key) ? 65 : far;
                if((at-Feet).sqrMagnitude<glow*glow && Visible(at+Vector3.up*.08f,glow)) seen[pair.Key]=item;
            }
            LookAround();
        }

        // What a thing is worth to him today: its price, and what the radio pays for it.
        float Price(LootItem item)
        {
            if(!item) return 0;
            if(Named(item,"ForestMushroom")) return Body.CurrentHearts<2 || State.Work(false).job==Job.Cook && !State.WorkDone(false) ? 45*item.StackCount : 0;
            if(Named(item,"Loot_GoldBar")) return CampaignRules.GoldCredit;
            float worth=State.Worth(item);
            foreach(bool night in new[]{false,true})
            {
                var w=State.Work(night);
                if(w.prefab!=null && Named(item,w.prefab) && !State.WorkDone(night) && !State.WorkFailed(night) && w.job is Job.Sell or Job.Trade or Job.Mast) worth+=w.pay/(float)w.need;
            }
            if(worth>0) return worth;
            return item is FlareItem ? 70 : item is MedkitItem ? 60 : item is CanisterItem ? 80 : item is HuntingWeaponItem ? 40 : item is AxeItem ? 90 : 0;
        }

        bool Fits(LootItem item)
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var have=Bag.GetSlot(i);
                if(!have || have.ItemTypeId==item.ItemTypeId && have.IsStackable && have.StackCount<have.MaxStackSize) return true;
            }
            return false;
        }

        int Cheapest(out float price)
        {
            int best=-1;
            price=float.PositiveInfinity;
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                float p=Bag.GetSlot(i) ? self.greedy ? NetOf(Bag.GetSlot(i)) : Price(Bag.GetSlot(i)) : 0;
                if(p<price) { price=p; best=i; }
            }
            return best;
        }

        readonly HashSet<LootItem> refused=new();
        bool Worthwhile(LootItem item) => item && !item.IsInInventory && Price(item)>0 && !refused.Contains(item) &&
            (Fits(item) || Cheapest(out float least)>=0 && Price(item)>least*1.5f+20);

        // --- the wolf ------------------------------------------------------------------------------------------------------

        // He hears the growl and the steps behind him, he sees the eyes. He does not know what the wolf thinks.
        WerewolfAI Threat()
        {
            WerewolfAI worst=null;
            float near=float.PositiveInfinity;
            foreach(var w in Hunt.Out)
            {
                if(Beyond(w)) continue;
                float d=Vector3.Distance(w.transform.position,Feet);
                bool hot=w.IsChasingPlayer && d<60 || w.CurrentState==WerewolfState.Breaking && d<12 ||
                    d<14 && !crept && w.CurrentState is not (WerewolfState.Stalking or WerewolfState.Stunned or WerewolfState.RetreatAfterHit or WerewolfState.GoingHome or WerewolfState.Asleep);
                if(!hot || d>=near) continue;
                near=d;
                worst=w;
            }
            return worst;
        }

        // The live wire is between them. There he waits instead of running out.
        bool Beyond(WerewolfAI w) => State.On(CampaignState.Power) && AtHome && !Inner(w.transform.position);

        // The edge of the screen tells him on which side something goes round him.
        WerewolfAI Circler()
        {
            foreach(var w in Hunt.Out)
                if(w.CurrentState==WerewolfState.Stalking && !Beyond(w) && Flat(w.transform.position,Feet)<26 && Visible(w.transform.position+Vector3.up*1.4f,28)) return w;
            return null;
        }

        // As he has been told: the lamp on him, never the back.
        void FaceHim(WerewolfAI him) { Look(him.transform.position+Vector3.up*1.3f); Lamp(true); }

        IEnumerator StareDown(float seconds)
        {
            doing="keeps the lamp on the wolf";
            CampaignKeys.Rest();
            for(float t=0;t<seconds && Circler() is WerewolfAI him && !Body.IsDead;t+=Time.deltaTime) { FaceHim(him); yield return null; }
        }

        bool OnWatch => bold && Day.IsNight && State.Work(true).job==Job.Watch && !State.WorkDone(true) && !State.WorkFailed(true);

        // Dazed by the light he is open. That is what the spear is for.
        WerewolfAI Dazed() => Count("HuntingWeapon")>0 ?
            Hunt.Out.FirstOrDefault(w=>w.IsExposed && Vector3.Distance(w.transform.position,Feet)<12 && Visible(w.transform.position+Vector3.up*1.2f,14)) : null;

        IEnumerator Escape(WerewolfAI wolf)
        {
            doing="flees from the wolf";
            Lamp(!self.creeps);
            float since=Time.time,quiet=0;
            int thrown=0;
            Note($"the wolf is {Vector3.Distance(wolf.transform.position,Feet):0} m away, {wolf.CurrentState}, {Where()}");
            bool Bay(float d) => Count("Flare")>0 && thrown<2 && Threat() is WerewolfAI t && Vector3.Distance(t.transform.position,Feet)<d;
            while(!Body.IsDead && Bank.CurrentRunState==End.Playing && Time.time-since<90)
            {
                if(Dazed() is WerewolfAI prey && Pick("HuntingWeapon"))
                {
                    CampaignKeys.Rest();
                    yield return Loaded();
                    if(prey && prey.IsExposed && Bag.SelectedItem is HuntingWeaponItem) { Aim(prey); yield return null; Click(); if(leaf!=null) leaf.shots++; }
                    yield return null;
                    continue;
                }
                var w=Threat();
                if(!w)
                {
                    if(self.creeps && Low()>0) break;
                    CampaignKeys.Rest();
                    if((quiet+=Time.deltaTime)>3) break;
                    yield return null;
                    continue;
                }
                quiet=0;
                float d=Vector3.Distance(w.transform.position,Feet);
                if(Bay(8) && Visible(w.transform.position+Vector3.up,10) && Pick("Flare"))
                {
                    CampaignKeys.Rest();
                    Look(w.transform.position+Vector3.up*1.1f);
                    yield return null;
                    if(Bag.SelectedItem) { Click(); if(leaf!=null) leaf.shots++; }
                    thrown++;
                    yield return Wait(.3f);
                    continue;
                }
                if(d<3.4f && Pick("Axe")) { Look(w.transform.position+Vector3.up*1.1f); yield return null; Click(); yield return null; continue; }
                // Home when the wire is live, otherwise a house with a door that shuts.
                bool live=State.On(CampaignState.Power);
                var house=live && Flat(Feet,State.Home.transform.position)<140 ? null : State.devices.Values
                    .Where(x=>x.action==UseType.Door && !State.On(x.id+"/broken") && Flat(x.ClosedAt,Feet)<45 && Flat(x.ClosedAt,Feet)<Flat(x.ClosedAt,w.transform.position)).OrderBy(x=>Flat(x.ClosedAt,Feet)).FirstOrDefault();
                if(house)
                {
                    yield return March(house.ClosedAt+house.Inward*2.4f,1,()=>Body.IsDead ? "dead" : Bay(5) ? "at bay" : "",20);
                    if(halted=="at bay") continue;
                    if(halted=="" && house.opened) yield return Touch(house);
                    CampaignKeys.Rest();
                    CampaignKeys.Hold(KeyCode.LeftControl);
                    Lamp(false);
                    doing="hides behind a door";
                    // Still as a mouse until he has lost interest.
                    for(float t=0;t<25 && !Body.IsDead && !house.opened;t+=Time.deltaTime) { if(leaf!=null) leaf.idle+=Time.deltaTime; yield return null; }
                    CampaignKeys.Rest();
                    yield break;
                }
                yield return March(Doorstep(),live ? 3 : 2,()=>Body.IsDead ? "dead" : live && AtHome ? "home" : Bay(6) ? "at bay" : "",45);
                if(halted is "" or "home") break;
                yield return null;
            }
            CampaignKeys.Rest();
        }

        // --- where to ------------------------------------------------------------------------------------------------------

        static readonly Kind[] outside={Kind.Sawmill,Kind.Radio,Kind.Settlement,Kind.Storage,Kind.Danger,Kind.Lookout,Kind.Camp,Kind.Shelter,Kind.Truck,Kind.Shed};
        // Running as long as the breath lasts, then walking until half of it is back.
        float Pace
        {
            get
            {
                if(self.walks) return WalkPace*.95f;
                float run=.51f*CampaignRules.Stamina/CampaignRules.StaminaDrain,rest=.51f*CampaignRules.Stamina/CampaignRules.StaminaGain+CampaignRules.StaminaPause;
                return (run*RunPace+rest*WalkPace)/(run+rest)*.95f;
            }
        }

        static float Far(Vector3 a,Vector3 b) => Flat(a,b)*1.25f;         // nobody walks as the crow flies
        float WayHome => Far(Feet,State.Home.transform.position)/Pace;
        // Careful is who can afford it. When the box is short, he stays out until the light goes and walks home in the dark.
        bool Short => Bank.CurrentMoney<State.DueNow;
        bool Late() => !AtHome && !bold && (Day.IsNight || !Short && Day.PhaseTimeRemaining<WayHome+14);

        IEnumerable<Vector3> Marks(WorldPoi site)
        {
            for(int i=0;i<site.loot.Length;i++) if(!looked.Contains(site.Socket("loot/"+i))) yield return site.transform.TransformPoint(site.loot[i]);
        }
        IEnumerable<WorldDevice> Unopened(WorldPoi site) => State.devices.Values.Where(d=>d.site==site && !d.opened && d.action==UseType.Chest && !looked.Contains(d.id));

        // What brings the most dollars for a second of his time.
        IEnumerator Best(out string why)
        {
            float best=.55f;                                              // less is not worth the way
            IEnumerator deed=null;
            string text="";
            float left=bold ? 9999 : Day.PhaseTimeRemaining-12;
            float pace=Pace;
            void Offer(string what,float worth,Vector3 at,float seconds,Func<IEnumerator> how)
            {
                if(Flat(at,State.Home.transform.position)>self.reach) return;
                float there=Far(Feet,at)/pace,back=Far(at,State.Home.transform.position)/pace;
                if(there+seconds+(Short ? 0 : back)>left) return;
                float rate=worth/(there+seconds+back*.45f);
                if(rate<=best) return;
                best=rate;
                text=FormattableString.Invariant($"{what} (${worth:0}, {there:0} s away)");
                deed=how();
            }
            foreach(var pair in seen.ToArray())
                if(Worthwhile(pair.Value)) Offer("picks up "+pair.Value.name,Price(pair.Value),pair.Value.transform.position,3,()=>Fetch(pair.Value,"what he has seen"));
            bool laden=Full && Cheapest(out float least)>=0 && least>=110;
            if(!laden) SmallPlaces(Offer);
            foreach(var kind in outside)
            {
                var site=State.SiteOf(kind);
                if(!site || laden || Day.IsNight && kind==Kind.Danger) continue; // nobody goes to the den at night
                // The first time a place is full, later a few things have come back.
                bool old=searched.Contains(site.Id);
                float marks=Marks(site).Count()*(old ? .16f : .85f)*(kind==Kind.Danger ? 190 : kind==Kind.Radio ? 150 : 75),crates=Unopened(site).Count()*(old ? 55 : 110);
                // What the radio pays for something at this place comes on top, the way is the same.
                float wages=0;
                foreach(bool night in new[]{false,true})
                    if(State.Work(night) is var w && (Kind)(int)w.place==kind && Asked(w,night) && Errand(w,night)!=null) wages+=w.pay;
                if(marks+crates>0) Offer("searches "+CampaignState.PlaceName(kind)+(wages>0 ? " and does the work there" : ""),marks+crates+wages,site.transform.position,8+Marks(site).Count()*3+Unopened(site).Count()*4,()=>Search(site));
            }
            foreach(bool night in new[]{false,true})
            {
                var w=State.Work(night);
                if(!Asked(w,night)) continue;
                if(Errand(w,night) is Func<IEnumerator> go && State.WorkPlace(night) is Vector3 at) Offer("does the work: "+State.WorkText(night),w.pay,at,w.job==Job.Listen ? 24 : 5,go);
            }
            // He has been told about it.
            foreach(string id in new[]{CampaignState.Crate,CampaignState.Pack})
                if(self.jobs && (int)State.Level(id)==1 && !looked.Contains(id) && !Day.IsNight && Day.PhaseProgress>.1f) Offer("looks for "+id,240,State.PoseOf(id).position,8,()=>OpenFind(id));
            // Four numbers in the four quiet places open the safe. The first evening in the cabin has told him.
            if(self.jobs && !State.SafeOpen && (Day.CurrentDay>1 || Day.IsNight))
                for(int k=0;k<4;k++)
                    if(!State.DigitKnown(k) && Device(State.Home.Socket("note/"+(int)State.DigitAt(k))) is WorldDevice note && note && !looked.Contains(note.id))
                        Offer("looks for a number of the safe",170,note.transform.position,6,()=>Learns(note));
            foreach(var bag in FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None))
                if(bag.StoredItemCount>0) Offer("fetches his backpack",bag.StoredItemCount*90,bag.transform.position,4,()=>Empty(bag));
            why=text;
            return deed;
        }

        readonly HashSet<(int day,bool night)> tried=new();
        bool Asked(CampaignRules.Work w,bool night) => self.jobs && w.job!=Job.None && (!night || Day.IsNight) && !State.WorkDone(night) && !State.WorkFailed(night) && !tried.Contains((Day.CurrentDay,night));
        // What the radio asks for and he can do now, with what he carries.
        Func<IEnumerator> Errand(CampaignRules.Work w,bool night)
        {
            Func<IEnumerator> By(string id,string prefab) => ()=>Labour(w,night,id,prefab);
            switch(w.job)
            {
                case Job.Read: return By(State.Home.Socket("note/"+(int)w.place),"");
                case Job.Trade when Count("Loot_SwampArtifact")>0: return By(State.Key(Kind.Shelter,"buyer"),"Loot_SwampArtifact");
                case Job.Cook when Bag.CountUnits("forest_mushroom")>=w.need: return By(State.Key(Kind.Settlement,"kitchen"),"ForestMushroom");
                case Job.Mast when Count("Loot_CopperCoil")>0: return By(State.Key(Kind.Radio,"mast"),"Loot_CopperCoil");
                case Job.Lamp: return By(State.Key(Kind.Lookout,"lamp"),"");
                case Job.Fire: return By(State.Key(Kind.Camp,"fire"),"");
                case Job.Bell: return By(State.Key(Kind.Settlement,"bell"),"");
                case Job.Saw when Count("Canister")>0: return By(State.Key(Kind.Sawmill,"saw"),"Canister");
                case Job.Listen: return By(State.Key(Kind.Radio,"mast"),"");
                case Job.Case: return ()=>Search(State.SiteOf((Kind)(int)w.place));
                default: return null;                                    // the wolf comes to whoever is out there, and nobody pulls the cart alone
            }
        }

        // It pays by the piece, and once a log gets stuck. He stays in earshot.
        IEnumerator Sawing()
        {
            string saw=State.Key(Kind.Sawmill,"saw");
            for(float t=0;t<130 && State.On(saw) && !Body.IsDead && !Threat();t+=Time.deltaTime)
            {
                doing="waits for the saw";
                if(State.On(State.Jam))
                {
                    yield return Wait(self.wit);
                    yield return Attend("frees the log",saw,"");
                    if(halted!="") yield break;
                    yield return Frames(3);
                    continue;
                }
                if(Circler() is WerewolfAI him) FaceHim(him);
                if(leaf!=null) leaf.idle+=Time.deltaTime;
                yield return null;
            }
        }

        // The number stands on a note, and a note is read like every other.
        IEnumerator Learns(WorldDevice note)
        {
            looked.Add(note.id);
            yield return Attend("looks for a number of the safe",note.id,"");
            yield return Wait(.5f);
            if(!CampaignMenu.Open) yield break;
            yield return Pause(4,"reads");
            CampaignMenu.Close();
        }

        IEnumerator Labour(CampaignRules.Work w,bool night,string id,string prefab)
        {
            tried.Add((Day.CurrentDay,night));
            yield return Attend("does the work of the "+(night ? "night" : "day"),id,prefab);
            if(w.job==Job.Listen && State.On(State.ListenId))
                for(float t=0;t<24 && State.On(State.ListenId) && !Threat();t+=Time.deltaTime) { doing="listens"; if(Circler() is WerewolfAI him) FaceHim(him); if(leaf!=null) leaf.idle+=Time.deltaTime; yield return null; }
            if(w.job==Job.Saw) yield return Sawing();
            yield return Wait(.5f);
            if(leaf!=null) leaf.job=w.job+(State.WorkDone(night) ? " done" : " not done, "+halted);
            if(w.job!=Job.Read || !CampaignMenu.Open) yield break;
            yield return Pause(4,"reads");
            CampaignMenu.Close();
        }

        // --- what he does --------------------------------------------------------------------------------------------------

        IEnumerator Pause(float seconds,string why)
        {
            CampaignKeys.Rest();
            doing=why;
            for(float t=0;t<seconds && (why=="dead" || !Threat() && !(AtHome && State.On(CampaignState.Choke)));t+=Time.deltaTime) { if(leaf!=null) leaf.idle+=Time.deltaTime; yield return null; }
        }

        string Broken() => Body.IsDead ? "dead" : Bank.CurrentRunState!=End.Playing ? "over" : Threat() ? "wolf" : "";
        string BrokenByDay() => Broken() is {Length: >0} why ? why : Late() ? "late" : "";

        IEnumerator GoHome(string why)
        {
            doing="goes home, "+why;
            yield return March(Doorstep(),2.4f,Broken);
        }

        IEnumerator Attend(string what,string id,string prefab)
        {
            doing=what;
            var d=Device(id);
            if(!d) { halted="there is no "+id; yield break; }
            // With this in the hand, or with nothing in it.
            yield return Touch(d,()=> { if(prefab!="") Pick(prefab); else FreeHand(); });
        }

        IEnumerator Sell()
        {
            doing="sells";
            int had=Bank.CurrentMoney,glow=Glowing();
            yield return Touch(Device(State.Home.Socket("sale")),OfferUp);
            for(int i=0;i<5 && Wares()>0 && halted=="";i++)
            {
                OfferUp();
                yield return Wait(.5f);
                CampaignKeys.Strike(KeyCode.E);
                yield return Frames(3);
            }
            if(Bank.CurrentMoney<=had || leaf==null) yield break;
            leaf.sales++;
            leaf.relics+=glow-Glowing();
        }

        IEnumerator Heal() => Count("Medkit")>0 ? Bandage() : Bag.CountUnits("forest_mushroom")>=State.BrewNeeds(Me) ?
            Attend("brews mushrooms",State.Home.Socket("stove"),"ForestMushroom") : null;
        IEnumerator Bandage() { doing="uses a medkit"; if(Pick("Medkit")) { yield return null; Click(); } yield return Wait(1); }

        // What is left of the night, and half of it with the better coil. Whoever fills up for a whole night at three in the morning pays the collector's money for it.
        float NightNeeds => CampaignRules.FuelPerSecond*(State.On(CampaignRules.Flood) ? CampaignRules.FloodFuel : 1)*(State.On(CampaignState.Coil) ? .5f : 1)*
            (Day.IsNight ? Day.PhaseTimeRemaining : CampaignRules.NightLength(Day.CurrentDay))+8;

        IEnumerator Engine()
        {
            string set=State.Home.Socket("generator");
            bool on=State.On(CampaignState.Power),saw=State.Work(true).job==Job.Saw && bold && !State.WorkDone(true);
            if(Count("Canister")>0 && !saw && State.TestFuel<=CampaignRules.TankSize-CampaignRules.CanisterFuel+1) return Attend("fills the tank",set,"Canister");
            bool dusk=!Day.IsNight && Day.PhaseTimeRemaining<10 && Day.CurrentDay<=CampaignRules.Nights;
            if((Day.IsNight || dusk) && !on && State.TestFuel>1 && State.Strikes==0) return Attend("starts the generator",set,"");
            return !Day.IsNight && !dusk && on ? Attend("stops the generator",set,"") : null;
        }

        LootItem Parcel()
        {
            var home=State.Home.transform.position;
            return State.TestItems.Where(p=>p.Key.StartsWith("made/") && p.Value && !p.Value.IsInInventory && Flat(p.Value.transform.position,home)<State.Scenery.Ring && Worthwhile(p.Value) && Fits(p.Value)).Select(p=>p.Value)
                .OrderBy(i=>Flat(i.transform.position,Feet)).FirstOrDefault();
        }

        // Fuel for the night first, then something against the wolf, and never the money of the collector.
        bool Wanting(out int ware)
        {
            ware=-1;
            if(Day.CurrentDay>CampaignRules.Nights) return false;
            int spare=Bank.CurrentMoney-(State.VisitDay-Day.CurrentDay<=1 ? State.DueNow : State.DueNow/2);
            if(State.Strikes==0 && State.TestFuel+Count("Canister")*CampaignRules.CanisterFuel<NightNeeds && Bank.CurrentMoney>=State.Price(0)) ware=0;
            else if(Body.CurrentHearts<2 && Count("Medkit")==0 && spare>=State.Price(1)) ware=1;
            else if(Count("Flare")==0 && spare>=State.Price(2)+(bold ? 0 : 120)) ware=2;
            else if(bold && Day.CurrentDay>1 && Count("HuntingWeapon")==0 && spare>=State.Price(3)+80) ware=3;
            // What stays. The careful one makes the cabin safer, the bold one wants to know where things lie.
            else if(Day.CurrentDay>2)
                foreach(int i in bold ? new[]{3,0} : new[]{0,2})
                    if(!State.On(CampaignRules.Fittings[i].id) && spare>=CampaignRules.Fittings[i].price+150) { ware=CampaignRules.Shop.Length+i; break; }
            return ware>=0 && (ware>=CampaignRules.Shop.Length || State.Sold(ware) && !Full) && (orders.TryGetValue((Day.CurrentDay,Day.IsNight,ware),out int before) ? before : 0)<(ware==0 ? 3 : 1);
        }
        readonly Dictionary<(int day,bool night,int ware),int> orders=new(); // fuel can run short more than once in a long night

        IEnumerator Order(int ware)
        {
            var now=(Day.CurrentDay,Day.IsNight,ware);
            orders[now]=(orders.TryGetValue(now,out int before) ? before : 0)+1;
            int money=Bank.CurrentMoney;
            int fitting=ware-CampaignRules.Shop.Length;
            string name=fitting<0 ? CampaignRules.Shop[ware].name : CampaignRules.Fittings[fitting].name;
            yield return Attend("orders: "+name,State.Home.Socket("radio"),"");
            if(halted!="") yield break;
            yield return Wait(.6f);
            if(!Check("the radio opens the shop",CampaignMenu.Open,halted)) yield break;
            CampaignKeys.Strike(ware<9 ? KeyCode.Alpha1+ware : KeyCode.Alpha0);
            yield return Wait(.8f);
            Check($"{name}: ordered with the key {ware+1}",Bank.CurrentMoney<money,$"${money} before, ${Bank.CurrentMoney} now");
            if(leaf!=null && fitting<0 && CampaignRules.Shop[ware].prefab=="Canister") leaf.fuel+=money-Bank.CurrentMoney;
            CampaignKeys.Strike(KeyCode.Escape);
            yield return Wait(.4f);
            Check("Escape closes the shop",!CampaignMenu.Open);
            if(CampaignMenu.Open) CampaignMenu.Close();
        }

        // The night behind the wire. He mends what breaks and listens.
        IEnumerator SitTight()
        {
            var door=Device(State.Home.Socket("door"));
            var bed=door.ClosedAt+door.Inward*3;
            doing="goes in for the night";
            if(Flat(Feet,bed)>1.6f)
            {
                yield return March(bed,1.2f,()=>Body.IsDead ? "dead" : "",30);
                if(halted!="") yield break;
            }
            if(door.opened && !State.On(door.id+"/broken")) yield return Touch(door);
            CampaignKeys.Rest();
            Lamp(false);
            yield return Sleep("sits in the cabin");
        }

        IEnumerator Search(WorldPoi site)
        {
            doing="searches "+CampaignState.PlaceName(site.kind);
            float since=Time.time;
            if(Flat(Feet,site.transform.position)>site.radius+4)
            {
                var edge=site.transform.position+(Feet-site.transform.position).normalized*site.radius;
                yield return March(State.Ground(edge,out var floor) ? floor : edge,3,BrokenByDay);
                if(Stop()) yield break;
            }
            searched.Add(site.Id);
            while(Time.time-since<150)
            {
                Glance();
                if(BrokenByDay()!="") yield break;
                var near=seen.Values.Where(i=>Worthwhile(i) && Flat(i.transform.position,site.transform.position)<site.radius+8).OrderBy(i=>Flat(i.transform.position,Feet)).FirstOrDefault();
                var crate=Unopened(site).OrderBy(d=>Flat(d.transform.position,Feet)).FirstOrDefault();
                int mark=-1;
                float least=float.PositiveInfinity;
                for(int i=0;i<site.loot.Length;i++)
                {
                    string id=site.Socket("loot/"+i);
                    if(looked.Contains(id)) continue;
                    var at=site.transform.TransformPoint(site.loot[i]);
                    // From here he sees that nothing lies there.
                    if(Visible(at+Vector3.up*.1f,Sight*.7f)) { looked.Add(id); continue; }
                    if(Flat(at,Feet)<least) { least=Flat(at,Feet); mark=i; }
                }
                float toItem=near ? Flat(near.transform.position,Feet) : 999,toCrate=crate ? Flat(crate.transform.position,Feet)+2 : 999;
                if(near && toItem<=Mathf.Min(toCrate,least+4)) yield return Fetch(near,"what he has seen");
                else if(crate && toCrate<=least+4)
                {
                    looked.Add(crate.id);
                    doing="opens a crate, "+CampaignState.PlaceName(site.kind);
                    yield return Touch(crate);
                    if(crate.opened && leaf!=null) leaf.opened++;
                    yield return Wait(.3f);
                }
                else if(mark>=0)
                {
                    var at=site.transform.TransformPoint(site.loot[mark]);
                    looked.Add(site.Socket("loot/"+mark));
                    yield return March(at,2.2f,()=>BrokenByDay() is {Length: >0} why ? why : Visible(at+Vector3.up*.1f,Sight*.7f) ? "seen" : "",40);
                }
                else yield break;
                if(Stop()) yield break;
            }
            bool Stop() => halted is "dead" or "over" or "wolf" or "late";
        }

        IEnumerator OpenFind(string id)
        {
            doing="opens the "+id;
            looked.Add(id);
            yield return Touch(Device(id));
            if((int)State.Level(id)==2 && leaf!=null) leaf.opened++;
            yield return Wait(.4f);
        }

        IEnumerator Empty(DeathBackpack bag)
        {
            doing="fetches his backpack";
            yield return Touch(bag);
            yield return Wait(.4f);
        }

        IEnumerator Fetch(LootItem item,string why)
        {
            doing="picks up "+Plain(item);
            reachFor=item;
            if(!Fits(item) && Cheapest(out _) is int slot and >=0)
            {
                // Something better lies there. The worst thing goes out of the pocket first.
                yield return March(item.transform.position,2.4f,Broken,30);
                if(halted!="" || !item) yield break;
                Bag.SelectSlot(slot);
                yield return null;
                if(Bag.SelectedItem) refused.Add(Bag.SelectedItem);
                Bag.DropSelectedItem(true);
                yield return Wait(.3f);
            }
            yield return Touch(item);
            yield return Frames(3);
            if(!item || item.IsInInventory || halted!="" && halted!="out of reach" && halted!="not under the crosshair") yield break;
            refused.Add(item);
            Note($"{item.name} stays where it lies, {why}: {Spot3(item.transform.position)}, {halted}");
        }

        // --- hands and feet -------------------------------------------------------------------------------------------------

        // The nearest place to stand and reach it from.
        bool Handle(Component target,out Stance spot)
        {
            spot=default;
            var thing=target.GetComponentInParent<IInteractable>();
            if(thing==null) return false;
            var box=Shape(thing);
            var hull=Hull;
            float arm=Arm,height=EyeHeight,best=float.PositiveInfinity;
            var me=Feet;
            bool on=hull.enabled;
            hull.enabled=false;
            Physics.SyncTransforms();
            try
            {
                float low=Lowest(box);
                foreach(float ring in rings)
                    for(int a=0;a<24;a++)
                    {
                        var p=Beside(box,a,ring);
                        float d=Flat(p,me)+(ring<.5f ? .4f : 0);
                        // In front of a door, not where the open leaf would shut him in. And nobody climbs on anything as long as there is a place beside it.
                        if(target is WorldDevice {action: UseType.Door} door && Mathf.Abs(Vector3.Dot(p-door.ClosedAt,Vector3.Cross(Vector3.up,door.Inward)))>.9f) d+=5;
                        if(d>=best || !Stand(p,box,out var foot)) continue;
                        if(foot.y>low+.35f && (d+=5)>=best) continue;
                        // What stands between him and the place makes the way longer: the open leaf of the cabin door shuts a corner off.
                        var there=Vector3.ProjectOnPlane(foot-me,Vector3.up);
                        if(there.magnitude is >.3f and <5 && Physics.CapsuleCast(me+Vector3.up*(hull.radius+.35f),me+Vector3.up*(hull.height-hull.radius),hull.radius*.7f,there.normalized,
                            out var wall,there.magnitude,~0,QueryTriggerInteraction.Ignore) && !wall.collider.GetComponentInParent<LootItem>() && (d+=1.6f)>=best) continue;
                        var eye=foot+Vector3.up*height;
                        for(int i=0;i<4;i++)
                        {
                            var aim=i==0 ? box.ClosestPoint(eye) : box.center+Vector3.up*(box.extents.y*(i==1 ? 0 : i==2 ? .6f : -.6f));
                            var ray=aim-eye;
                            if(ray.sqrMagnitude<.0001f || Seen(eye,ray.normalized,arm-.12f)!=thing) continue;
                            best=d;
                            spot=new Stance {foot=foot,aim=aim};
                            break;
                        }
                    }
            }
            finally { hull.enabled=on; }
            return best<float.PositiveInfinity;
        }

        // Walks there, looks at it, presses E. With an end to wait for he keeps the key down until then.
        IEnumerator Touch(Component target,Action hand=null,KeyCode key=KeyCode.E,Func<bool> until=null,float most=12)
        {
            halted="";
            float wait=ponder;                                           // not for the doors on the way
            ponder=0;
            if(!target) { halted="gone"; yield break; }
            var thing=target.GetComponentInParent<IInteractable>();
            // Up the tower for what is up there.
            var tower=State.SiteOf(Kind.Lookout);
            bool up=tower && target.transform.position.y>tower.transform.position.y+5 && Flat(target.transform.position,tower.transform.position)<6;
            if(up && !State.Scenery.OnTower(Feet) && !(target is WorldDevice {action: UseType.LadderUp or UseType.LadderDown}))
            {
                yield return Touch(Device(State.Key(Kind.Lookout,"ladder")));
                if(halted!="") yield break;
                for(float t=0;t<8 && (State.Scenery.Climbing || !State.Scenery.OnTower(Feet));t+=Time.deltaTime) yield return null;
                yield return Wait(.3f);
            }
            for(int round=0;round<3;round++)
            {
                if(!target || !Handle(target,out var spot))
                {
                    halted=target ? "out of reach" : "gone";
                    if(target) Note($"{target.name} at {Spot3(target.transform.position)}: {Why(target)}");
                    yield break;
                }
                yield return March(spot.foot,.4f,Heed,120,round<2);
                if(halted=="beside it") { halted=""; continue; }
                if(halted is "no way" or "too long") Note($"{target.name}: {halted}, {Flat(Feet,spot.foot):0.0} m short of it");
                if(halted!="") yield break;
                CampaignKeys.Rest();
                for(;wait>0;wait-=Time.deltaTime)
                {
                    if(Heed() is {Length: >0} other) { halted=other; yield break; }
                    yield return null;
                }
                hand?.Invoke();
                bool hit=false;
                var aim=spot.aim;                                       // the look that has met it is the one he keeps
                for(int i=0;i<9 && !hit && target;i++)
                {
                    if(i%3!=0 || !Middle(thing,out aim)) aim=i==0 ? spot.aim : spot.aim+Quaternion.Euler(0,0,i*40)*Vector3.right*.05f;
                    for(int k=0;k<3;k++) { Look(aim); yield return null; }
                    hit=target && Firm(thing);
                }
                // An arm too short by a hand: half a step more. Whoever stands at the end of his arm loses the thing with the next breath.
                for(float t=0;t<.5f && !hit && target;t+=Time.deltaTime)
                {
                    Look(aim=spot.aim);
                    CampaignKeys.Stick=Vector2.up;
                    yield return null;
                    hit=Firm(thing);
                }
                CampaignKeys.Rest();
                hit|=target && Focus()==thing;
                if(!hit) { yield return Wait(.2f); continue; }
                CampaignKeys.Strike(key);
                if(until!=null)
                {
                    CampaignKeys.Hold(key);
                    for(float t=0;t<most && target && !until() && Broken()=="";t+=Time.deltaTime) { Look(aim); yield return null; }
                    if(Broken() is {Length: >0} why) halted=why;
                    CampaignKeys.Rest();
                }
                yield return Frames(3);
                yield break;
            }
            halted="not under the crosshair";
            Note($"{(target ? target.name : "it")}: he stands at {Spot3(Feet)} and cannot get it under the crosshair");
        }

        // The middle of what he sees of a thing from where his eyes are now. The edge of a table is gone with the next breath.
        static readonly bool[,] lit=new bool[13,13];
        bool Middle(IInteractable thing,out Vector3 aim)
        {
            aim=default;
            var eye=Eye.transform.position;
            var box=Shape(thing);
            var to=box.center-eye;
            if(to.sqrMagnitude<.01f) return false;
            float half=Mathf.Min(55,Mathf.Atan2(box.extents.magnitude,Mathf.Max(.3f,to.magnitude))*Mathf.Rad2Deg),reach=Arm-.12f,best=0;
            var turn=Quaternion.LookRotation(to);
            for(int i=0;i<13;i++) for(int k=0;k<13;k++) lit[i,k]=Seen(eye,turn*Quaternion.Euler((k/6f-1)*half,(i/6f-1)*half,0)*Vector3.forward,reach)==thing;
            for(int i=0;i<13;i++) for(int k=0;k<13;k++)
            {
                if(!lit[i,k]) continue;
                int r=1;
                for(;r<7;r++)
                {
                    bool whole=true;
                    for(int a=-r;a<=r && whole;a++) for(int b=-r;b<=r && whole;b++) whole=i+a is >=0 and <13 && k+b is >=0 and <13 && lit[i+a,k+b];
                    if(!whole) break;
                }
                float worth=r+1-(Mathf.Abs(i-6)+Mathf.Abs(k-6))*.05f;
                if(worth<=best) continue;
                best=worth;
                aim=eye+turn*Quaternion.Euler((k/6f-1)*half,(i/6f-1)*half,0)*Vector3.forward*Mathf.Min(1.2f,to.magnitude);
            }
            return best>0;
        }

        bool Firm(IInteractable thing) => Focus()==thing && Seen(Eye.transform.position,Eye.transform.forward,Arm-.15f)==thing;

        string halted="";                                                // why he stopped, empty when he has arrived
        float ponder,strode;                                             // so long he looks before he touches the next thing; metres on foot
        bool AtARun => self.runs>=1 || Mathf.Repeat(strode,40)<40*self.runs || Threat();
        bool opening;

        bool Inner(Vector3 p) => Flat(p,State.Home.transform.position)<State.Scenery.Ring;
        // On the inner side of the cabin door.
        bool Indoors(Vector3 p) => Device(State.Home.Socket("door")) is WorldDevice d && d && Flat(p,State.Home.transform.position)<5 && Vector3.Dot(p-d.ClosedAt,d.Inward)>.05f;

        // W, Shift and the mouse. He looks where he goes, runs until he is out of breath and walks until he has it back.
        IEnumerator March(Vector3 goal,float within,Func<string> halt,float seconds=240,bool choosy=false)
        {
            halted="";
            if(State.SiteOf(Kind.Lookout) is WorldPoi tower && State.Scenery.OnTower(Feet) && (goal.y<tower.transform.position.y+4 || Flat(goal,tower.transform.position)>6)) yield return DownTheLadder();
            List<Vector3> line=new(),round=new();
            int i=0,hangs=0,plans=0;
            float clock=0,beat=0,still=0;
            var mark=Feet;
            Vector3 hung=default;
            bool run=true,fresh=true;
            while(true)
            {
                if(Flat(Feet,goal)<within && Mathf.Abs(Feet.y-goal.y)<2.4f) break;
                if(clock>seconds) { halted="too long"; break; }
                string why=halt?.Invoke();
                if(!string.IsNullOrEmpty(why)) { halted=why; break; }
                if(fresh)
                {
                    fresh=false;
                    if(plans++>14) { halted="no way"; break; }
                    // A live wire cuts the paths of the wolf, and these are his. Through the gate he goes by eye.
                    if(!opening && Device(State.Home.Socket("door")) is WorldDevice own && own && !own.opened && !State.On(own.id+"/broken") && Indoors(Feet) && !Indoors(goal))
                    {
                        opening=true;
                        yield return Touch(own);
                        opening=false;
                        if(halted!="") break;
                        yield return Wait(.35f);
                    }
                    if(State.On(CampaignState.Power) && Inner(Feet)!=Inner(goal))
                    {
                        yield return ThroughGate(goal,halt);
                        if(halted!="") break;
                        clock+=3;
                        mark=Feet;
                    }
                    if(!Route(Feet,goal,line)) line.Clear();
                    // A shut door ends the path. Then first to the door.
                    if(!opening && !(Indoors(Feet) && Indoors(goal)) && (line.Count==0 || Flat(line[^1],goal)>1.8f) && State.ShutDoorNear(goal,14) is WorldDevice door && door)
                    {
                        opening=true;
                        yield return Touch(door);
                        opening=false;
                        if(halted!="") break;
                        yield return Wait(.35f);
                        if(!Route(Feet,goal,line)) line.Clear();
                    }
                    if(line.Count==0 || Flat(line[^1],goal)>.3f && Flat(line[^1],goal)<6) line.Add(goal);
                    i=0;
                }
                // Where he has just hung he goes round the corner itself and does not cut it: between two posts there is no room for that.
                bool closely=hangs>0 && Flat(hung,Feet)<4;
                while(i<line.Count-1 && Flat(Feet,line[i])<(closely ? .35f : 1.05f)) i++;
                var him=Circler();
                if(him)
                {
                    // With his face to the wolf and slow steps. Toward him only as far as he gives way.
                    FaceHim(him);
                    var way=Vector3.ProjectOnPlane(Ahead(line,i,Feet,2.1f)-Feet,Vector3.up).normalized;
                    float ahead=Vector3.Dot(way,Me.transform.forward);
                    CampaignKeys.Hold(KeyCode.LeftShift,false);
                    CampaignKeys.Stick=ahead>.5f && Flat(him.transform.position,Feet)<9 ? Vector2.zero : new Vector2(Vector3.Dot(way,Me.transform.right),ahead);
                    yield return null;
                    clock+=Time.deltaTime;
                    mark=Feet;
                    still=beat=0;
                    continue;
                }
                Head(Ahead(line,i,Feet,closely ? .45f : 2.1f));
                float breath=Me.CurrentStamina/Mathf.Max(1,Me.MaxStamina);
                run=run ? breath>.04f : breath>.55f;
                int low=Low();
                if(low>0 && hideAt!=default)
                {
                    // Off the line on which he comes, and there he stays until it is quiet again.
                    CampaignKeys.Hold(KeyCode.LeftShift,false);
                    CampaignKeys.Hold(KeyCode.LeftControl);
                    Lamp(false);
                    if(Flat(Feet,hideAt)>.8f && low<2) { Head(hideAt); CampaignKeys.Stick=Vector2.up; } else CampaignKeys.Stick=Vector2.zero;
                    yield return null;
                    clock+=Time.deltaTime;
                    if(trip!=null) trip.ducked+=Time.deltaTime;
                    mark=Feet;
                    still=beat=0;
                    continue;
                }
                CampaignKeys.Hold(KeyCode.LeftControl,low>0);
                bool softly=Softly();
                CampaignKeys.Hold(KeyCode.LeftShift,low==0 && !softly && run && Hurries && AtARun && !closely && Flat(Feet,goal)>within+1.2f && !State.Scenery.Climbing);
                CampaignKeys.Stick=low>1 ? Vector2.zero : Vector2.up*self.pace;
                Lamp(Day.IsNight && low==0 && !softly);
                yield return null;
                float dt=Time.deltaTime;
                clock+=dt;
                if(trip!=null && low>0) trip.ducked+=dt;
                if(low>1) { mark=Feet; still=beat=0; continue; }
                if((beat+=dt)<.5f) continue;
                beat=0;
                Glance();
                float moved=Flat(mark,Feet);
                mark=Feet;
                strode+=moved;
                still=moved<.25f ? still+.5f : 0;
                if(still<1) continue;
                still=0;
                if(Me.Held || !Me.IsMovementEnabled) continue;                 // a trap, or a stumble
                if(choosy && Flat(Feet,goal)<2.6f) { halted="beside it"; break; }
                hangs=Flat(hung,Feet)<2.5f ? hangs+1 : 1;
                hung=Feet;
                if(Detour(line,i,round)) yield return Round(round);
                else yield return GetOff(Me.transform.eulerAngles.y);
                fresh=true;
                if(hangs<4) continue;
                if(leaf!=null) leaf.stuck++;
                var thing=InTheWay(goal-Feet,out var touched);
                Plot(line,i,Feet);
                Check("nothing holds him on his way",false,$"at {Spot3(Feet)} on the way to {Spot3(goal)}, before him {(thing ? Whole(thing) : "nothing")} at {Spot3(touched)}, {doing}. {Amiss()}",false);
                for(float far=2;far<16;far+=1) if(Footing(Ahead(line,i,Feet,far),out var foot)) { Warp(foot); break; }
                hangs=0;
                mark=Feet;
            }
            CampaignKeys.Rest();
            if(crept) CampaignKeys.Hold(KeyCode.LeftControl);
        }

        // A tool, no test: "-dhways -217.4,174.6:-180.2,226.7/x,z:x,z" sets him down on the first point and lets him go to the second one.
        IEnumerable<Step> Retrace()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("start",900,Enter(report.seed));
            foreach(string pair in (Argument("-dhways") ?? "").Split('/')) yield return Do(pair,400,Retraced(pair));
            yield return Do("leave",120,LeaveIfInside());
        }
        IEnumerator Retraced(string pair)
        {
            Vector3 Of(string s)
            {
                var v=s.Split(',').Select(n=>float.Parse(n,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                return State.Ground(new Vector3(v[0],0,v[1]),out var floor) ? floor : new Vector3(v[0],30,v[1]);
            }
            var ends=pair.Split(':');
            Vector3 from=Of(ends[0]),to=Of(ends[1]);
            guarded=true;
            Warp(from);
            yield return Wait(1);
            var line=new List<Vector3>();
            string Mesh(Vector3 p)
            {
                var path=new UnityEngine.AI.NavMeshPath();
                bool any=UnityEngine.AI.NavMesh.CalculatePath(p,to,UnityEngine.AI.NavMesh.AllAreas,path);
                return $"{Spot3(p)} {(any ? path.status.ToString() : "nothing")}{(any && path.corners.Length>0 ? $" as far as {Spot3(path.corners[^1])}" : "")}";
            }
            Note($"he stands at {Spot3(Feet)} and wants to {Spot3(to)}, {Flat(Feet,to):0.0} m; footholds: {string.Join("; ",Footholds(Feet).Select(Mesh))}; there: {string.Join(" ",Footholds(to).Select(Spot3))}");
            Note($"the way: {(Route(Feet,to,line) ? string.Join(" > ",line.Select(Spot3)) : "none")}");
            Note($"round him: {Closely(Feet,to)}");
            plots.Clear();
            Detour(new[]{Feet+(to-Feet).normalized*3},0,new List<Vector3>());
            Plot(line.Count>0 ? line : new List<Vector3> {to},0,Feet);
            CampaignKeys.On=true;
            yield return March(to,1.5f,null,120);
            CampaignKeys.On=false;
            Check(pair,halted=="",$"{halted}, he stands at {Spot3(Feet)}");
            // As somebody does it who only looks at the lamp of his cabin: W and nothing else, then Space wherever he hangs.
            foreach(bool jumps in new[]{false,true})
            {
                Warp(from);
                yield return Wait(.5f);
                CampaignKeys.On=true;
                float hung=0,walked=0,longest=0,sprung=0;
                var mark=Feet;
                var held=new HashSet<string>();
                for(float t=0;t<24 && Flat(Feet,to)>2;t+=Time.deltaTime)
                {
                    Head(to);
                    CampaignKeys.Stick=Vector2.up;
                    if(jumps && hung>.35f && t-sprung>.9f) { CampaignKeys.Strike(KeyCode.Space); sprung=t; }
                    yield return null;
                    float step=Flat(Feet,mark);
                    walked+=step;
                    mark=Feet;
                    hung=step<1.2f*Time.deltaTime ? hung+Time.deltaTime : 0;
                    longest=Mathf.Max(longest,hung);
                    if(hung>.3f && InTheWay(to-Feet,out _) is Collider c && c) held.Add(Whole(c));
                }
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                Physics.Raycast(Feet+Vector3.up,Vector3.down,out var under,3,~0,QueryTriggerInteraction.Ignore);
                int n=Physics.OverlapSphereNonAlloc(Feet+Vector3.up*.6f,2,crowd,~0,QueryTriggerInteraction.Ignore);
                string near=string.Join("; ",Enumerable.Range(0,n).Select(i=>crowd[i]).Where(c=>!Mine(c)).Select(Whole).Distinct());
                Note($"W only{(jumps ? ", with Space where he hangs" : "")}: {walked:0} m in 24 s, {Flat(Feet,to):0} m left, he hung for {longest:0.0} s at most, held by: {string.Join("; ",held)}. "+
                    $"He ends at {Spot3(Feet)}, slope {Vector3.Angle(under.normal,Vector3.up):0} degrees, within 2 m: {near}");
            }
        }

        // The careful way through the night. 0: upright. 1: close to the ground and without a light, for he is near. 2: still as a stone, for he
        // stands beside him. Once he is after him and has him in sight, only legs help.
        int Low()
        {
            if(!self.creeps || !Day.IsNight || AtHome) { crept=false; hideAt=default; return 0; }
            float near=999;
            WerewolfAI him=null;
            foreach(var w in Hunt.Out)
            {
                float d=Flat(w.transform.position,Feet);
                if(w.IsChasingPlayer && d<60 && Visible(w.transform.position+Vector3.up*1.4f,60)) { crept=false; hideAt=default; return 0; }
                if(d<near) { near=d; him=w; }
            }
            float now=told;
            // By ear: louder from second to second, or fading.
            if(now>=earAt) { nears=now-earAt<1 ? Mathf.Lerp(nears,(earNear-near)/Mathf.Max(.02f,now-earAt+.25f),.5f) : 0; earAt=now+.25f; earNear=near; }
            if(!crept)
            {
                if(near>60 || now<quietUntil || self.yields && nears<1 && near>12) return 0;
                crept=true;
                downAt=now;
                duckedAt=Feet;
                passed=0;
                hideAt=self.yields ? Aside(him.transform.position) : default;
            }
            // He has gone past and his steps fade. That is the moment for which he has lain there.
            passed=near>18 && nears<-.6f ? passed+Time.deltaTime : 0;
            if(self.yields && now-downAt>4 && passed>1.2f) { crept=false; hideAt=default; quietUntil=now+2; return 0; }
            // It is quiet when he is far again. After half a minute on the ground he creeps on, whatever stands there.
            if(near>70 || near>45 && now-downAt>12) { crept=false; hideAt=default; quietUntil=now+4; return 0; }
            if(now-downAt>32) hideAt=default;
            return near<9 && now-downAt<40 ? 2 : 1;
        }
        // He has just let him pass. Until he is out of earshot he does not run, and the lamp stays off.
        bool Softly() => self.yields && Day.IsNight && !AtHome && Hunt.Out.Any(w=>!w.IsChasingPlayer && w.CurrentState is not (WerewolfState.Asleep or WerewolfState.GoingHome or WerewolfState.Stunned) && Flat(w.transform.position,Feet)<(w.CurrentState==WerewolfState.Stalking ? 75 : Day.CurrentDay==4 ? 45 : 32));
        // Fifteen metres to the side of the line between him and the wolf, on the side of the way home.
        Vector3 Aside(Vector3 wolf)
        {
            var side=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(Feet-wolf,Vector3.up).normalized);
            var home=State.Home.transform.position;
            foreach(float far in new[]{16f,12,8})
                foreach(var way in new[]{side,-side}.OrderBy(v=>Flat(Feet+v*far,home)))
                    if(UnityEngine.AI.NavMesh.SamplePosition(Feet,out var from,1.5f,UnityEngine.AI.NavMesh.AllAreas) && UnityEngine.AI.NavMesh.SamplePosition(Feet+way*far,out var to,3,UnityEngine.AI.NavMesh.AllAreas) &&
                        !UnityEngine.AI.NavMesh.Raycast(from.position,to.position,out _,UnityEngine.AI.NavMesh.AllAreas)) return to.position;
            return default;
        }
        bool crept;
        float downAt,quietUntil,earAt,earNear,nears,passed;
        Vector3 hideAt,duckedAt;

        // The paths are the wolf's. They know nothing of an open door, and they pass a corner closer than shoulders allow. Where he hangs he
        // looks for room, as everybody does with his eyes: over the floor around him, step by step, as far along the path as he can get.
        const int Across=45;
        const float Tread=.2f;
        readonly float[] floor=new float[Across*Across];
        readonly int[] before=new int[Across*Across];
        readonly Queue<int> next=new();

        bool Detour(IReadOnlyList<Vector3> line,int from,List<Vector3> way)
        {
            way.Clear();
            if(line.Count==0) return false;
            var start=Feet;
            Vector3 Of(int c) => new Vector3(start.x+(c%Across-Across/2)*Tread,floor[c],start.z+(c/Across-Across/2)*Tread);
            for(int c=0;c<floor.Length;c++) { floor[c]=float.NaN; before[c]=-2; }
            int middle=Across*Across/2;
            floor[middle]=start.y;
            before[middle]=-1;
            next.Clear();
            next.Enqueue(middle);
            while(next.Count>0)
            {
                int c=next.Dequeue();
                for(int k=0;k<8;k++)
                {
                    int x=c%Across+(k is 0 or 4 or 5 ? 1 : k is 1 or 6 or 7 ? -1 : 0),z=c/Across+(k is 2 or 4 or 6 ? 1 : k is 3 or 5 or 7 ? -1 : 0);
                    if(x<0 || z<0 || x>=Across || z>=Across) continue;
                    int to=z*Across+x;
                    if(before[to]!=-2) continue;
                    before[to]=-3;
                    var p=new Vector3(start.x+(x-Across/2)*Tread,0,start.z+(z-Across/2)*Tread);
                    if(!Treads(p,floor[c],out float y)) continue;
                    floor[to]=y;
                    before[to]=c;
                    next.Enqueue(to);
                }
            }
            // First a point of the path itself, then whatever is close to it: the wolf walks over a log pile, he goes round it.
            for(int round=0;round<2;round++)
            for(float far=4.2f;far>(round==0 ? 1 : 2.6f);far-=.3f)
            {
                var goal=Ahead(line,from,start,far);
                int best=-1;
                float least=round==0 ? .45f : 1.8f;
                for(int c=0;c<floor.Length;c++)
                    if(before[c]>=0 && Mathf.Abs(floor[c]-goal.y)<1.2f && Flat(Of(c),goal)<least) { least=Flat(Of(c),goal); best=c; }
                if(best<0) continue;
                for(int c=best;c!=middle;c=before[c]) way.Add(Of(c));
                way.Reverse();
                return true;
            }
            Plot(line,from,start);
            return false;
        }
        // Seen from above, what he could see of the floor when he last looked for room.
        void Plot(IReadOnlyList<Vector3> line,int from,Vector3 start)
        {
            int middle=Across*Across/2;
            if(plots.All(p=>Flat(p,start)>1) && plots.Count<6)
            {
                plots.Add(start);
                Note($"his line: {string.Join(" > ",line.Skip(from).Take(5).Select(Spot3))}, power {(State.On(CampaignState.Power) ? "on" : "off")}, {(Inner(start) ? "inside" : "outside")} the wire");
                // Seen from above, north is up. A dot is floor he can get to, a hash has no room for him.
                Note(FormattableString.Invariant($"no way out of {start:0.00}, {Across*Tread:0.0} m across, he wants to {Ahead(line,from,start,2):0.0}. Round him: {Closely(start,Ahead(line,from,start,2))}. Cabin door {(Device(State.Home.Socket("door")) is WorldDevice leaf ? $"{(leaf.opened ? "open" : "shut")} at {Spot3(leaf.ClosedAt)}, inward {leaf.Inward}" : "none")}"));
                for(int z=Across-1;z>=0;z--)
                {
                    var row=new System.Text.StringBuilder(Across);
                    for(int x=0;x<Across;x++) { int c=z*Across+x; row.Append(c==middle ? '@' : before[c]>=0 ? '.' : before[c]==-3 ? '#' : ' '); }
                    if(row.ToString().Trim().Length>0) Note(row.ToString());
                }
            }
        }
        readonly List<Vector3> plots=new();
        // What stands around him, and what stands on the way he wants to go.
        string Closely(Vector3 at,Vector3 to)
        {
            var names=new HashSet<string>();
            var hull=Hull;
            float r=hull.radius;
            foreach(float far in new[]{0,.3f,.6f,.9f,1.2f})
            {
                var p=at+Vector3.ProjectOnPlane(to-at,Vector3.up).normalized*far;
                int m=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*(r+.1f),p+Vector3.up*(hull.height-r),r*.98f,around,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<m;i++) if(!Mine(around[i])) names.Add(FormattableString.Invariant($"{Whole(around[i])} ({far:0.0} m)"));
            }
            return names.Count==0 ? "nothing" : string.Join(", ",names);
        }

        // Room for a person who comes from a floor of this height.
        bool Treads(Vector3 p,float from,out float y)
        {
            y=float.NegativeInfinity;
            var hull=Hull;
            int n=Physics.RaycastNonAlloc(new Vector3(p.x,from+.6f,p.z),Vector3.down,floors,1.3f,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(floors[i].normal.y>.65f && floors[i].point.y>y && !floors[i].collider.transform.IsChildOf(Me.transform) && !floors[i].collider.GetComponentInParent<LootItem>()) y=floors[i].point.y;
            if(Mathf.Abs(y-from)>.4f) return false;
            float r=hull.radius;
            int m=Physics.OverlapCapsuleNonAlloc(new Vector3(p.x,y+r+.1f,p.z),new Vector3(p.x,y+hull.height-r,p.z),r*.98f,around,~0,QueryTriggerInteraction.Ignore);
            // A thing that lies about is as solid as a crate. Over a flat one he steps.
            for(int i=0;i<m;i++)
                if(!around[i].transform.IsChildOf(Me.transform) && (!around[i].GetComponentInParent<LootItem>() || around[i].bounds.max.y-y>hull.stepOffset)) return false;
            return true;
        }

        IEnumerator Round(List<Vector3> way)
        {
            int k=0;
            CampaignKeys.Rest();
            for(float t=0;t<way.Count*Tread/1.5f+2 && k<way.Count && !Body.IsDead;t+=Time.deltaTime)
            {
                while(k<way.Count && Flat(Feet,way[k])<.28f) k++;
                if(k==way.Count) break;
                Head(way[Mathf.Min(k+1,way.Count-1)]);
                CampaignKeys.Stick=Vector2.up;
                yield return null;
            }
            CampaignKeys.Rest();
        }

        void Head(Vector3 at)
        {
            var way=Vector3.ProjectOnPlane(at-Feet,Vector3.up);
            if(way.sqrMagnitude<.0004f) return;
            Me.transform.rotation=Quaternion.RotateTowards(Me.transform.rotation,Quaternion.LookRotation(way),520*Time.deltaTime);
            // Eyes ahead, a little down.
            if(Eye.TryGetComponent<PlayerCamera>(out var neck)) pitchField?.SetValue(neck,6f);
        }

        // Down the ladder of the tower.
        IEnumerator DownTheLadder()
        {
            var hatch=Device(State.Key(Kind.Lookout,"hatch"));
            if(!hatch) yield break;
            yield return Touch(hatch);
            string why=halted;
            halted="";
            yield return Frames(4);
            for(float t=0;t<8 && State.Scenery.Climbing;t+=Time.deltaTime) yield return null;
            if(State.Scenery.OnTower(Feet)) Note($"still on the tower at {Spot3(Feet)}, {why}: {Why(hatch)}");
        }

        IEnumerator ThroughGate(Vector3 goal,Func<string> halt=null)
        {
            var home=State.Home.transform.position;
            bool inward=Inner(goal);
            var gate=State.Scenery.Gates.OrderBy(g=>Flat(g.position,Feet)+Flat(g.position,goal)).First();
            var away=Vector3.ProjectOnPlane(gate.position-home,Vector3.up).normalized;
            Vector3 a=gate.position+away*(inward ? 3.2f : -3.2f),b=gate.position+away*(inward ? -3.2f : 3.2f);
            if(State.Ground(a,out var floor)) a=floor;
            if(State.Ground(b,out floor)) b=floor;
            if(Flat(Feet,a)>8)
            {
                // The way to it is a way like any other, with all he knows about trunks and banks.
                yield return March(a,1.2f,halt);
                if(halted!="") yield break;
            }
            var line=new List<Vector3>();
            if(Flat(Feet,a)>1.5f)
            {
                if(!Route(Feet,a,line)) line.Clear();
                line.Add(a);
            }
            line.Add(b);
            int i=0;
            float still=0,beat=0;
            var mark=Feet;
            float length=0,breath=1;
            for(int k=0;k<line.Count;k++) length+=Flat(k==0 ? Feet : line[k-1],line[k]);
            bool run=true;
            for(float t=0;t<30+length/3 && Flat(Feet,b)>1;t+=Time.deltaTime)
            {
                if(Body.IsDead) { halted="dead"; yield break; }
                while(i<line.Count-1 && Flat(Feet,line[i])<.9f) i++;
                Head(i==line.Count-1 ? b : Ahead(line,i,Feet,1.6f));
                CampaignKeys.Stick=Vector2.up;
                breath=Me.CurrentStamina/Mathf.Max(1,Me.MaxStamina);
                run=run ? breath>.04f : breath>.55f;
                CampaignKeys.Hold(KeyCode.LeftShift,run && (Threat() || Flat(Feet,a)>6));
                yield return null;
                if((beat+=Time.deltaTime)<.5f) continue;
                beat=0;
                still=Flat(mark,Feet)<.2f ? still+.5f : 0;
                mark=Feet;
                if(still<1.5f) continue;
                still=0;
                yield return GetOff(Me.transform.eulerAngles.y);
            }
            CampaignKeys.Rest();
            if(Flat(Feet,b)<=2) yield break;
            halted="no way";
            Check("he gets through the gate",false,$"{Spot3(Feet)}, {Flat(Feet,b):0.0} m short of {Spot3(b)}",false);
        }
    }
}
