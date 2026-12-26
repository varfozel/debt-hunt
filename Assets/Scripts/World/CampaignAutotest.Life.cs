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
        // Careful: at home behind the wire before dark. Bold: takes the work of the night and searches on with the flashlight.
        bool bold;
        const float Wit=.7f;                                            // nobody decides at once

        IEnumerable<Step> Life()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            foreach(bool nerve in new[]{false,true})
            {
                string who=nerve ? "bold" : "careful";
                yield return Chapter(who);
                yield return Must(who+": start",900,Enter(report.seed));
                yield return Do(who+": from the first morning to the end",5400,Live(nerve));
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
            public float seconds,walked,indoors,idle,near,hunted,silence,circled,slept;
            public int shots;
            public string job="",silent="";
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
            leaf=new Leaf {day=Day.CurrentDay,night=Day.IsNight,money=Bank.CurrentMoney,earned=State.TestData.earned,paid=State.PaidIn,due=State.DueNow,hearts=Body.CurrentHearts};
            diary.Add(leaf);
            calm=0;
            foreach(var id in seen.Where(p=>!p.Value || p.Value.IsInInventory).Select(p=>p.Key).ToArray()) seen.Remove(id);
            if(!leaf.night) looked.Clear();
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
            Note("diary: "+Told(leaf));
            leaf=null;
        }

        void Silence()
        {
            if(calm>leaf.silence) { leaf.silence=calm; leaf.silent=doing; }
            calm=0;
        }

        static string Told(Leaf l) => FormattableString.Invariant($"day {l.day}{(l.night ? " night" : "")}, {l.seconds:0} s: ${l.money} to ${l.left}, earned {l.earned}, paid in {l.paid} (due {l.due}), ")+
            FormattableString.Invariant($"hearts {l.hearts} to {l.rest}, {l.hits} hits, {l.deaths} deaths, {l.walked:0} m on foot, {l.found} things found, {l.opened} crates, {l.sales} sales, ")+
            FormattableString.Invariant($"work {l.jobs} for {l.wages}, wolf near {l.near:0} s, circling {l.circled:0} s, hunting {l.hunted:0} s, {l.shots} shots and flares, asleep {l.slept:0} s, indoors {l.indoors:0} s, waiting {l.idle:0} s, nothing happened for {l.silence:0} s ({l.silent})")+(l.job=="" ? "" : ", "+l.job);

        // In every frame, beside everything he does. It only looks.
        void Diarist()
        {
            if(!session || !session.Playing || !State || !Me) return;
            if(leaf==null || leaf.day!=Day.CurrentDay || leaf.night!=Day.IsNight) NewLeaf();
            float dt=Time.deltaTime;
            leaf.seconds+=dt;
            var at=Feet;
            if(Flat(trod,at)<1.2f) leaf.walked+=Flat(trod,at);
            trod=at;
            int hearts=Body.CurrentHearts;
            if(hearts<hadHearts)
            {
                leaf.hits++;
                if(Body.IsDead) { leaf.deaths++; Note($"he dies {Where()}, {doing}"); }
            }
            hadHearts=hearts;
            float wolf=Hunt.Out.Any() ? Hunt.Out.Min(w=>Vector3.Distance(w.transform.position,at)) : 999;
            if(wolf<40) leaf.near+=dt;
            if(Hunt.Out.Any(w=>w.IsChasingPlayer)) leaf.hunted+=dt;
            if(Hunt.Out.Any(w=>w.CurrentState==WerewolfState.Stalking)) leaf.circled+=dt;
            if(State.Lies(Me)) leaf.slept+=dt;
            if(Flat(at,State.Home.transform.position)<4.2f) leaf.indoors+=dt;
            int have=0;
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(Bag.GetSlot(i)) have+=Bag.GetSlot(i).StackCount;
            if(have>hadThings) leaf.found+=have-hadThings;
            hadThings=have;
            for(int i=0;i<2;i++) if(!hadWork[i] && State.WorkDone(i==1)) { hadWork[i]=true; leaf.jobs++; leaf.wages+=State.Work(i==1).pay; }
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
            var text=new StringBuilder("day;night;seconds;money;left;earned;paid;due;hearts;rest;hits;deaths;walked;found;crates;sales;jobs;wages;near;circled;hunted;shots;slept;indoors;waiting;silence;stuck;job\n");
            foreach(var l in diary)
                text.Append(string.Join(";",new object[]{l.day,l.night ? 1 : 0,Mathf.Round(l.seconds),l.money,l.left,l.earned,l.paid,l.due,l.hearts,l.rest,l.hits,l.deaths,Mathf.Round(l.walked),l.found,l.opened,l.sales,
                    l.jobs,l.wages,Mathf.Round(l.near),Mathf.Round(l.circled),Mathf.Round(l.hunted),l.shots,Mathf.Round(l.slept),Mathf.Round(l.indoors),Mathf.Round(l.idle),Mathf.Round(l.silence),l.stuck,l.job}.Select(o=>Convert.ToString(o,CultureInfo.InvariantCulture)))).Append('\n');
            File.WriteAllText(Path.Combine(folder,$"life_{who}.csv"),text.ToString());
            Measure(who+": earned",diary.Sum(l=>l.earned),"$");
            Measure(who+": deaths",diary.Sum(l=>l.deaths));
            Measure(who+": hits",diary.Sum(l=>l.hits));
            Measure(who+": the wolf circled him for",diary.Sum(l=>l.circled),"s");
            Measure(who+": the wolf hunted him for",diary.Sum(l=>l.hunted),"s");
            Measure(who+": shots and flares",diary.Sum(l=>l.shots));
            Measure(who+": asleep",diary.Sum(l=>l.slept),"s");
            Measure(who+": work done",diary.Sum(l=>l.jobs));
            Measure(who+": paid by the radio",diary.Sum(l=>l.wages),"$");
            Measure(who+": on foot",diary.Sum(l=>l.walked),"m");
            Measure(who+": waiting for something",diary.Sum(l=>l.idle),"s");
            Measure(who+": longest time without anything new",diary.Count>0 ? diary.Max(l=>l.silence) : 0,"s");
            Measure(who+": the game lasted",diary.Sum(l=>l.seconds)/60,"min");
            Check(who+": nothing held him",diary.Sum(l=>l.stuck)==0,diary.Sum(l=>l.stuck));
            yield break;
        }

        // --- day after day --------------------------------------------------------------------------------------------

        IEnumerator Live(bool nerve)
        {
            bold=nerve;
            guarded=paused=false;
            diary.Clear();
            seen.Clear();
            looked.Clear();
            searched.Clear();
            refused.Clear();
            tried.Clear();
            orders.Clear();
            leaf=null;
            trod=Feet;
            hadHearts=Body.CurrentHearts;
            hadThings=0;
            living=true;
            Day.SetPaused(false);
            Cursor.lockState=CursorLockMode.Locked;
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            try
            {
                yield return null;
                int turns=0,idle=0;
                while(Bank.CurrentRunState==End.Playing && turns++<4000)
                {
                    var at=Feet;
                    float clock=Time.time;
                    yield return Deed();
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
                yield return Wait(3);
                var end=Bank.CurrentRunState;
                Note($"{(nerve ? "bold" : "careful")}: {end} on day {Day.CurrentDay}, {State.PaidIn} of {Bank.TargetDebt} paid, {Bank.CurrentMoney} left, earned {State.TestData.earned}");
                EndLeaf();
                living=false;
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
            yield return Wait(Wit);
            Glance();
            bool night=Day.IsNight,home=AtHome;
            int goods=Wares();
            if(home)
            {
                if(State.On(CampaignState.Choke)) { yield return Attend("clears the fuel line",State.Home.Socket("generator"),""); yield break; }
                if(HasGold() && State.Collector==CampaignState.Call.Waiting && State.DueNow>0) { yield return Attend("gives the collector gold",State.Home.Socket("collector"),"Loot_GoldBar"); yield break; }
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
            if(wanted || Late() || Full && goods>=120 || goods>=700) { yield return GoHome(wanted ? "brings the money" : Late() ? "before dark" : "with full pockets"); yield break; }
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
                if((at-Feet).sqrMagnitude<far*far && Visible(at+Vector3.up*.08f,far)) seen[pair.Key]=item;
            }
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
                float p=Bag.GetSlot(i) ? Price(Bag.GetSlot(i)) : 0;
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
                    d<14 && w.CurrentState is not (WerewolfState.Stalking or WerewolfState.Stunned or WerewolfState.RetreatAfterHit or WerewolfState.GoingHome or WerewolfState.Asleep);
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
            Lamp(true);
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
        const float Pace=5.3f;                                           // running as long as the breath lasts, then walking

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
            void Offer(string what,float worth,Vector3 at,float seconds,Func<IEnumerator> how)
            {
                float there=Far(Feet,at)/Pace,back=Far(at,State.Home.transform.position)/Pace;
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
                if((int)State.Level(id)==1 && !looked.Contains(id) && !Day.IsNight && Day.PhaseProgress>.1f) Offer("looks for "+id,240,State.PoseOf(id).position,8,()=>OpenFind(id));
            // Four numbers in the four quiet places open the safe. The first evening in the cabin has told him.
            if(!State.SafeOpen && (Day.CurrentDay>1 || Day.IsNight))
                for(int k=0;k<4;k++)
                    if(!State.DigitKnown(k) && Device(State.Home.Socket("note/"+(int)State.DigitAt(k))) is WorldDevice note && note && !looked.Contains(note.id))
                        Offer("looks for a number of the safe",170,note.transform.position,6,()=>Learns(note));
            foreach(var bag in FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None))
                if(bag.StoredItemCount>0) Offer("fetches his backpack",bag.StoredItemCount*90,bag.transform.position,4,()=>Empty(bag));
            why=text;
            return deed;
        }

        readonly HashSet<(int day,bool night)> tried=new();
        bool Asked(CampaignRules.Work w,bool night) => w.job!=Job.None && (!night || Day.IsNight) && !State.WorkDone(night) && !State.WorkFailed(night) && !tried.Contains((Day.CurrentDay,night));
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
                    yield return Wait(Wit);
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
            int had=Bank.CurrentMoney;
            yield return Touch(Device(State.Home.Socket("sale")),OfferUp);
            for(int i=0;i<5 && Wares()>0 && halted=="";i++)
            {
                OfferUp();
                yield return Wait(.5f);
                CampaignKeys.Strike(KeyCode.E);
                yield return Frames(3);
            }
            if(Bank.CurrentMoney>had && leaf!=null) leaf.sales++;
        }

        IEnumerator Heal() => Count("Medkit")>0 ? Bandage() : Bag.CountUnits("forest_mushroom")>=State.BrewNeeds(Me) ?
            Attend("brews mushrooms",State.Home.Socket("stove"),"ForestMushroom") : null;
        IEnumerator Bandage() { doing="uses a medkit"; if(Pick("Medkit")) { yield return null; Click(); } yield return Wait(1); }

        static float NightLength(int day) => new[]{60f,90,120,150,180,195,195}[Mathf.Clamp(day-1,0,6)];
        float NightNeeds => CampaignRules.FuelPerSecond*(State.On(CampaignRules.Flood) ? CampaignRules.FloodFuel : 1)*NightLength(Day.CurrentDay)+8;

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
            doing="picks up "+item.name;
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
        bool Handle(Component target,out Spot spot)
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
                foreach(float ring in rings)
                    for(int a=0;a<24;a++)
                    {
                        var way=Quaternion.Euler(0,a*15,0)*Vector3.forward;
                        float edge=1/Mathf.Max(Mathf.Abs(way.x)/Mathf.Max(box.extents.x,.01f),Mathf.Abs(way.z)/Mathf.Max(box.extents.z,.01f));
                        var p=box.center+way*(edge+ring);
                        float d=Flat(p,me)+(ring<.5f ? .4f : 0);
                        // In front of a door, not where the open leaf would shut him in. And nobody climbs on anything as long as there is a place beside it.
                        if(target is WorldDevice {action: UseType.Door} door && Mathf.Abs(Vector3.Dot(p-door.ClosedAt,Vector3.Cross(Vector3.up,door.Inward)))>.9f) d+=5;
                        if(d>=best || !Stand(p,box,out var foot)) continue;
                        if(foot.y>box.min.y+.35f && (d+=5)>=best) continue;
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
                            spot=new Spot {foot=foot,aim=aim};
                            break;
                        }
                    }
            }
            finally { hull.enabled=on; }
            return best<float.PositiveInfinity;
        }

        // Walks there, looks at it, presses E.
        IEnumerator Touch(Component target,Action hand=null)
        {
            halted="";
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
                yield return March(spot.foot,.4f,Broken,120);
                if(halted is "no way" or "too long") Note($"{target.name}: {halted}, {Flat(Feet,spot.foot):0.0} m short of it");
                if(halted!="") yield break;
                CampaignKeys.Rest();
                hand?.Invoke();
                bool hit=false;
                for(int i=0;i<10 && !hit && target;i++)
                {
                    Look(i==0 ? spot.aim : spot.aim+Quaternion.Euler(0,0,i*40)*Vector3.right*.05f);
                    yield return null;
                    hit=Focus()==thing;
                }
                // An arm too short by a hand: half a step more.
                for(float t=0;t<.5f && !hit && target;t+=Time.deltaTime)
                {
                    Look(spot.aim);
                    CampaignKeys.Stick=Vector2.up;
                    yield return null;
                    hit=Focus()==thing;
                }
                CampaignKeys.Rest();
                if(!hit) { yield return Wait(.2f); continue; }
                CampaignKeys.Strike(KeyCode.E);
                yield return Frames(3);
                yield break;
            }
            halted="not under the crosshair";
            Note($"{(target ? target.name : "it")}: he stands at {Spot3(Feet)} and cannot get it under the crosshair");
        }

        string halted="";                                                // why he stopped, empty when he has arrived
        bool opening;

        bool Inner(Vector3 p) => Flat(p,State.Home.transform.position)<State.Scenery.Ring;

        // W, Shift and the mouse. He looks where he goes, runs until he is out of breath and walks until he has it back.
        IEnumerator March(Vector3 goal,float within,Func<string> halt,float seconds=240)
        {
            halted="";
            if(State.SiteOf(Kind.Lookout) is WorldPoi tower && State.Scenery.OnTower(Feet) && goal.y<tower.transform.position.y+4) yield return DownTheLadder();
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
                    if(State.On(CampaignState.Power) && Inner(Feet)!=Inner(goal))
                    {
                        yield return ThroughGate(goal);
                        if(halted!="") break;
                        clock+=3;
                        mark=Feet;
                    }
                    if(!Route(Feet,goal,line)) line.Clear();
                    // A shut door ends the path. Then first to the door.
                    if(!opening && (line.Count==0 || Flat(line[^1],goal)>1.8f) && State.ShutDoorNear(goal,14) is WorldDevice door && door)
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
                CampaignKeys.Hold(KeyCode.LeftShift,run && !closely && Flat(Feet,goal)>within+1.2f && !State.Scenery.Climbing);
                CampaignKeys.Stick=Vector2.up;
                Lamp(Day.IsNight);
                yield return null;
                float dt=Time.deltaTime;
                clock+=dt;
                if((beat+=dt)<.5f) continue;
                beat=0;
                Glance();
                float moved=Flat(mark,Feet);
                mark=Feet;
                still=moved<.25f ? still+.5f : 0;
                if(still<1) continue;
                still=0;
                if(Me.Held || !Me.IsMovementEnabled) continue;                 // a trap, or a stumble
                hangs=Flat(hung,Feet)<2.5f ? hangs+1 : 1;
                hung=Feet;
                if(Detour(line,i,round)) yield return Round(round);
                else yield return GetOff(Me.transform.eulerAngles.y);
                fresh=true;
                if(hangs<4) continue;
                if(leaf!=null) leaf.stuck++;
                var thing=InTheWay(goal-Feet,out var touched);
                Check("nothing holds him on his way",false,$"at {Spot3(Feet)} on the way to {Spot3(goal)}, before him {(thing ? Whole(thing) : "nothing")} at {Spot3(touched)}, {doing}. {Amiss()}",false);
                for(float far=2;far<16;far+=1) if(Footing(Ahead(line,i,Feet,far),out var foot)) { Warp(foot); break; }
                hangs=0;
                mark=Feet;
            }
            CampaignKeys.Rest();
        }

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
            if(plots.All(p=>Flat(p,start)>1) && plots.Count<6)
            {
                plots.Add(start);
                // Seen from above, north is up. A dot is floor he can get to, a hash has no room for him.
                Note(FormattableString.Invariant($"no way out of {start:0.00}, {Across*Tread:0.0} m across, he wants to {Ahead(line,from,start,2):0.0}"));
                for(int z=Across-1;z>=0;z--)
                {
                    var row=new System.Text.StringBuilder(Across);
                    for(int x=0;x<Across;x++) { int c=z*Across+x; row.Append(c==middle ? '@' : before[c]>=0 ? '.' : before[c]==-3 ? '#' : ' '); }
                    if(row.ToString().Trim().Length>0) Note(row.ToString());
                }
            }
            return false;
        }
        readonly List<Vector3> plots=new();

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
            if(!hatch || !Handle(hatch,out var spot)) yield break;
            CampaignKeys.Rest();
            for(float t=0;t<4 && Flat(Feet,spot.foot)>.4f;t+=Time.deltaTime) { Head(spot.foot); CampaignKeys.Stick=Vector2.up; yield return null; }
            CampaignKeys.Rest();
            Look(spot.aim);
            yield return null;
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(4);
            for(float t=0;t<8 && State.Scenery.Climbing;t+=Time.deltaTime) yield return null;
        }

        IEnumerator ThroughGate(Vector3 goal)
        {
            var home=State.Home.transform.position;
            bool inward=Inner(goal);
            var gate=State.Scenery.Gates.OrderBy(g=>Flat(g.position,Feet)+Flat(g.position,goal)).First();
            var away=Vector3.ProjectOnPlane(gate.position-home,Vector3.up).normalized;
            Vector3 a=gate.position+away*(inward ? 3.2f : -3.2f),b=gate.position+away*(inward ? -3.2f : 3.2f);
            if(State.Ground(a,out var floor)) a=floor;
            if(State.Ground(b,out floor)) b=floor;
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
