using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;
using End=GameManager.RunState;

namespace DebtHunt.World
{
    // The yardstick: somebody who knows the rules plays a whole campaign with the keys. By day he hauls heavy things with the cart, he mends them on
    // fuel and parts, at night he stands at the gate with the lamp. Three hands (strong, average, careless; attentive is average with an eye on the tank), and with -dhrefuse fuel, cart, defence,
    // mending or far he does without one of them: each of these must lose the campaign. Every decision is a line "plan:" in the log.
    internal sealed partial class CampaignAutotest
    {
        readonly HashSet<string> refuses=new();
        bool Without(string what) => refuses.Contains(what);
        readonly Dictionary<LootItem,float> given=new();                 // could not be reached, until then
        string deed="";
        float triedAt=-99;
        string plan_="";
        int allowed=99;                                                  // so many pieces of this load leave time for a second one
        int destination=-1;                                              // the site he is on his way to or loads at
        bool homeward;
        float NetOf(LootItem item) => !item || Named(item,"ForestMushroom") ? 0 : item is CanisterItem ? Without("fuel") ? 0 : FuelShort ? 130 : 70 : item is MedkitItem ? 40 : item.Heavy ? 100 : Mathf.Max(CampaignRules.Raw(item.Prefab),CampaignRules.PartsIn(item.Prefab)*PartWorth);
        float PartWorth => PartsWanted-State.Parts is >0 and var lack ? Mathf.Min(90,35+15*lack) : 6;
        // Cans at home and in the tank do not reach through the night that comes.
        int CansHere => (int)LootItem.All.Count(i=>i is CanisterItem && (i.IsInInventory || Inner(i.transform.position)))+State.TestCargo.Count(w=>w=="Canister");
        bool FuelShort => State.TestFuel+CansHere*CampaignRules.CanisterFuel<80;
        int PartsWanted
        {
            get
            {
                int n=3;
                if(!Without("mending"))
                {
                    if(!new[]{Craft.Metal,Craft.Electric,Craft.Fine}.Any(State.Machine)) n+=2;
                    foreach(var item in LootItem.All) if(item && item.Heavy && !item.IsInInventory && Inner(item.transform.position)) n+=Begun(item.mended==0 ? item.Prefab : item.Prefab+"|"+item.mended) ? 0 : CampaignRules.PartsFor(item.Prefab);
                    n+=State.TestCargo.Sum(w=>Begun(w) ? 0 : CampaignRules.PartsFor(CampaignState.Loaded(w,out _)));
                }
                return n;
            }
        }
        void Plans(string text) { if(plan_==text) return; plan_=text; Write("plan: "+text); }
        bool Sleeps(int site) => State.SleepsAt==site;
        static bool Whole_(string word) { CampaignState.Loaded(word,out int m); CampaignRules.Unpack(m,out int done,out _,out _); return done>=CampaignRules.Whole; }
        bool Mendable_(string word)
        {
            string prefab=CampaignState.Loaded(word,out _);
            return !Without("mending") && !Whole_(word) && State.Machine(CampaignRules.CraftOf(prefab)) && (Begun(word) || State.Parts>=CampaignRules.PartsFor(prefab)) && !State.On(CampaignState.Wrecked);
        }
        // A machine that lies in the yard: before it is bolted on, nothing of its kind can be mended.
        bool Bolts_(string word)
        {
            var craft=CampaignRules.MachineFor(CampaignState.Loaded(word,out _));
            return craft!=Craft.None && !State.Machine(craft) && State.Parts>=CampaignRules.MachineParts;
        }
        static bool Begun(string word) { CampaignState.Loaded(word,out int m); CampaignRules.Unpack(m,out int done,out _,out _); return done>0; }
        static float WorthOf(string word)
        {
            string prefab=CampaignState.Loaded(word,out int m);
            return CampaignRules.Worth(prefab,m);
        }
        string OnTheBench => State.Word(CampaignState.OnBench);
        bool Buys => State.VanRoom>0;
        bool Fits_(string word) => State.VanFits(CampaignState.Loaded(word,out _));
        // Late in the day or in the campaign the van also gets what nobody will mend any more.
        // What the collector would take instead of money.
        int Ready_() => (int)(Pieces_().Where(p=>Whole_(p.word)).Sum(p=>WorthOf(p.word))+(Whole_(OnTheBench) ? WorthOf(OnTheBench) : 0));
        bool RawToo
        {
            get
            {
                if(!Buys || Any(Whole_) || Whole_(OnTheBench)) return Without("mending") && Buys;
                if(Without("mending") || State.CollectorHere && Bank.CurrentMoney+Ready_()<State.DueNow) return true;
                int day=Day.CurrentDay,room=State.VanRoom;
                float left=Day.PhaseTimeRemaining;
                for(int d=day+1;d<=6;d++) room+=CampaignRules.VanHolds(d,1);
                if(day>=6) return left<200;
                return left<80 && Pieces_().Count()+(OnTheBench.Length>0 ? 1 : 0)>room;
            }
        }

        // The act that goes on now, of the first wolf or of the second one. 0: none.
        bool Second_ => State.ActNow is not (>0 and <9) && Mathf.RoundToInt(State.Level(CampaignState.Act2)) is >0 and <9;
        int Raid_ => Second_ ? Mathf.RoundToInt(State.Level(CampaignState.Act2)) : State.ActNow is >0 and <9 ? State.ActNow : 0;
        int RaidGate => (int)State.Level(Second_ ? CampaignState.Act2Gate : CampaignState.ActGate);

        // --- one decision ------------------------------------------------------------------------------------------------

        IEnumerator Strives()
        {
            if(CampaignMenu.Open) CampaignMenu.Close();
            if(Body.IsDead) { homeward=false; destination=-1; yield return Pause(1,"dead"); yield break; }
            if(CampaignTalk.On) { doing="listens to "+CampaignTalk.Who; CampaignKeys.Rest(); yield return Wait(.5f); yield break; }
            CampaignDark.Close();
            for(float t=0;t<60 && !Me.IsMovementEnabled && !Body.IsDead && Bank.CurrentRunState==End.Playing;t+=Time.deltaTime) yield return null;  // the dark card
            bool home=AtHome,act=Raid_>0;
            if(home && (act && !Without("defence") || Threat())) { yield return Defends(); yield break; }
            if(Threat() is WerewolfAI wolf)
            {
                if(InTheShafts) { CampaignKeys.Strike(KeyCode.E); yield return Wait(.3f); }
                if(Bag.Carried) { CampaignKeys.Strike(KeyCode.G); yield return Wait(.3f); }
                yield return Escape(wolf);
                yield break;
            }
            yield return Wait(self.wit);
            Glance();
            if(InTheShafts) { yield return Pulls(); yield break; }
            if(Bag.Carried) { yield return Stows(); yield break; }
            if(home)
            {
                var chore=Chore();
                if(chore!=null) { yield return chore; yield break; }
                destination=-1;
                homeward=false;
            }
            else if(!Day.IsNight && Day.PhaseTimeRemaining>1 && destination>0) { yield return LoadsUp_(); yield break; }
            if(Day.IsNight)
            {
                if(!home && destination>0 && CartAway) { yield return LoadsUp_(true); yield break; }
                if(home) { yield return Vigil(); yield break; }
                if(Glowing()==0 && Relic() is LootItem glow && Day.PhaseTimeRemaining>WayHome+30 && deed=="relic") { yield return Fetch(glow,"it glows"); if(refused.Contains(glow)) deed=""; yield break; }
                deed="";
                yield return GoHome("it is night");
                yield break;
            }
            if(!home && (Full || Day.PhaseTimeRemaining<WayHome+15)) { yield return GoHome(Full ? "with full pockets" : "before dark"); yield break; }
            var trip=Errand_();
            if(trip!=null) { yield return trip; yield break; }
            if(!home) { yield return GoHome("nothing left out here for today"); yield break; }
            yield return Vigil();
        }

        // --- at home -------------------------------------------------------------------------------------------------------

        IEnumerator Chore()
        {
            string set=State.Home.Socket("generator");
            var door=Device(State.Home.Socket("door"));
            if((Body.CurrentHearts<2 || State.Bleeding(Body)) && told>triedAt+20)
            {
                if(Count("Medkit")>0) return Bandage();
                if(Heal() is IEnumerator cure) { triedAt=told; return cure; }
                if(Bank.CurrentMoney>=State.Price(1)+(Day.CurrentDay<3 ? 0 : 60)+(State.VisitDay==Day.CurrentDay ? State.DueNow : 0) && State.Sold(1) && !Full && Single_("medkit")) return Order(1);
                if(Parcel() is LootItem kit && Named(kit,"Medkit")) return Fetch(kit,"his medkit");
            }
            if(!Without("fuel"))
            {
                if(Count("Canister")>0 && !State.On(CampaignState.Hostage) && Able("fill") && State.TestFuel<=((Day.IsNight || Day.PhaseTimeRemaining<60) && State.TestFuel<Mathf.Min(State.TonightNeeds,70) ? 70 : 40)) return Attend("fills the tank",set,"Canister");
                if(State.TestFuel<45 && !Full && LootItem.All.FirstOrDefault(i=>i is CanisterItem && !i.IsInInventory && Inner(i.transform.position) && !refused.Contains(i)) is LootItem can) return Fetch(can,"fuel");
                if(!Day.IsNight && FuelShort && !Full && Bank.CurrentMoney>=State.Price(0)+(State.CollectorHere ? State.DueNow : 0) && State.Sold(0) && Single_("can")) return Order(0);
                if(Day.IsNight || Day.PhaseTimeRemaining<60)
                    if(State.TestFuel+Count("Canister")*CampaignRules.CanisterFuel<Mathf.Min(State.TonightNeeds,95)-10 && !Full && Bank.CurrentMoney>=State.Price(0) && State.Sold(0) && Single_("can")) return Order(0);
            }
            if(!Without("defence"))
            {
                if(State.On(CampaignState.Line) && State.Parts>0 && Able("line")) return Holds("splices the fuel line",Device(set),()=>!State.On(CampaignState.Line));
                for(int i=0;i<State.Scenery.Gates.Count;i++)
                {
                    int g=i;
                    if(State.On(CampaignState.GateId(i)) && State.Parts>0 && Able("gate"+i)) return Holds("mends the gate",Device(CampaignState.GateId(i)),()=>!State.On(CampaignState.GateId(g)));
                }
                if(door && State.On(door.id+"/broken") && State.Parts>0 && Able("door")) return Holds("hangs the door",door,()=>!State.On(door.id+"/broken"));
            }
            if(!Without("mending") && State.On(CampaignState.Wrecked) && State.Parts>=3 && Able("bench")) return Holds("sets the bench right",Anvil,()=>!State.On(CampaignState.Wrecked),30);
            // Pockets: machines are bolted on, stuff goes into the tin or is sold.
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var item=Bag.GetSlot(i);
                if(!item) continue;
                int slot=i;
                var craft=CampaignRules.MachineFor(item.Prefab);
                if(craft!=Craft.None)
                {
                    if(!Without("mending") && !State.Machine(craft) && State.Parts>=2 && Able("bolt"+craft)) return Holds("bolts it to the bench",Anvil,()=>State.Machine(craft),15,()=>Bag.SelectSlot(slot));
                    continue;
                }
                if(Named(item,"Loot_GoldBar") || item.Prefab==CampaignState.Relics && item.StackCount==0 || CampaignRules.Raw(item.Prefab)<=0 || Named(item,"ForestMushroom") || !Able("sale"+item.GetInstanceID())) continue;
                bool apart=CampaignRules.PartsIn(item.Prefab)>0 && CampaignRules.PartsIn(item.Prefab)*PartWorth>CampaignRules.Raw(item.Prefab);
                return Trades(slot,apart);
            }
            // The bench.
            string lies=OnTheBench;
            if(lies.Length>0)
            {
                // The bench says it: after this one the van has no room for the strongbox. So the strongbox goes first.
                if(Buys && State.ShutsOut(CampaignState.Loaded(lies,out _)) && Pieces_().FirstOrDefault(p=>p.word!=lies && CampaignState.Loaded(p.word,out _)==CampaignRules.Strongbox && Whole_(p.word)) is var box &&
                    box.word!=null && Able("box")) return Brings(box);
                if(RawToo && Fits_(lies)) return SellsPiece();
                if(Whole_(lies) && Fits_(lies)) return SellsPiece();
                if(Buys && Any(Whole_) && Next_(out var sold)) return Brings(sold);
                if(Mendable_(lies)) { if(Haul_() is IEnumerator cart) return Saves_() ?? cart; if(Current(out var start)) return start ?? Works(); if(!RawToo) return Saves_(); }
                if((Whole_(lies) || RawToo) && Fits_(lies)) return SellsPiece();
                // It makes room for the next one: off the bench without a sale.
                if(Next_(out var better)) return Whole_(lies) && Able("off"+lies) ? TakesOff() : Brings(better);
                return Saves_();
            }
            if(!(Buys && (RawToo || Any(Whole_))) && Haul_() is IEnumerator road) return Saves_() ?? road;
            if(Buys && RawToo || Buys && Any(Whole_) || !Without("mending") && (Any(Mendable_) || Any(Bolts_)))
                if(Next_(out var next)) return Brings(next);
            return Saves_();
        }

        // The light is for the road, the bench can wait for the night.
        IEnumerator Haul_() => Day.IsNight || State.CollectorHere && Bank.CurrentMoney+Ready_()<State.DueNow || Day.PhaseTimeRemaining<130 || Sells_ ? null : Errand_(1.8f);
        // Been out once, and the van still has room today: first what lies at home, then the road again.
        int outOn=-1;
        bool Sells_ => outOn==Day.CurrentDay && Buys && !Without("mending") && State.Parts>0 && (Any(Whole_) || Any(Mendable_));

        // By day the engine only runs for the bench.
        IEnumerator Saves_() => !Day.IsNight && Day.PhaseTimeRemaining>30 && State.On(CampaignState.Power) && Able("stop") ? Attend("stops the generator",State.Home.Socket("generator"),"") : null;

        // How often he tries the same thing that does not work.
        readonly Dictionary<string,int> tries_=new();
        bool Able(string what) { string key=Day.CurrentDay+(Day.IsNight ? "n" : "d")+what; tries_.TryGetValue(key,out int n); tries_[key]=n+1; return n<3; }
        bool Single_(string what) { string key=Day.CurrentDay+(Day.IsNight ? "n" : "d")+what; tries_.TryGetValue(key,out int n); tries_[key]=n+1; return n<1; }

        // What stays in the tank by day. Whoever knows the game works for the van until it is full, everything else can wait for the night: the engine runs then anyway.
        // Average reads what stands under the generator and keeps that; the other one, called average, has never looked.
        bool Average_ => self.name=="average" || Reads_;
        bool Reads_ => self.name=="attentive";
        // The tank and the cans at hand must last for the night. One can counts as well as long as the shop still has it and the cash box can pay for it.
        float HoldsBack_ => Mathf.Clamp(State.TonightNeeds-CampaignRules.CanisterFuel*(CansHere+(State.Sold(0) && Bank.CurrentMoney>=State.Price(0)+(State.CollectorHere ? State.DueNow : 0) ? 1 : 0)),0,95);
        float Reserve_ => Reads_ ? HoldsBack_ : self.name!="strong" || CansHere>0 || !Any(Whole_) && !Whole_(OnTheBench) && Buys ? 25 : Mathf.Min(State.TonightNeeds,70);
        bool Spares_ => (self.name=="strong" || Reads_) && !Day.IsNight && State.TestFuel<Reserve_-(Reads_ ? 0 : 3);
        // Power for the bench. False: there is none to be had. Start: what has to be done first.
        bool Current(out IEnumerator start)
        {
            start=null;
            // The engine runs, but what is left is for the night: hands off, or he only touches the bench until the tank is empty.
            if(State.Powered) return !Spares_;
            if(State.On(CampaignState.Line) || State.On(CampaignState.Hostage) || State.TestFuel<3 || Without("fuel") && State.TestFuel<3) return false;
            // By day the last fuel is for the night.
            if(!Day.IsNight && State.TestFuel<Reserve_ && Count("Canister")==0) return false;
            if(!Able("engine")) return false;
            start=Attend("starts the generator",State.Home.Socket("generator"),"");
            return true;
        }

        // A piece in the yard, in the cabin or on the cart: a thing or a word.
        struct Piece_ { public LootItem item; public string word; public int index; }
        IEnumerable<Piece_> Pieces_()
        {
            foreach(var item in LootItem.All)
                if(item && item.Heavy && !item.IsInInventory && Inner(item.transform.position) && !(given.TryGetValue(item,out float until) && told<until))
                    yield return new Piece_ {item=item,word=item.mended==0 ? item.Prefab : item.Prefab+"|"+item.mended};
            if(State.CartHome) for(int i=0;i<State.TestCargo.Count;i++) yield return new Piece_ {word=State.TestCargo[i],index=i};
        }
        bool Any(Func<string,bool> fits) => Pieces_().Any(p=>fits(p.word));
        // What goes onto the bench next: first what can be sold now, else what can be mended, the dearest first. A machine goes first of all.
        bool Next_(out Piece_ next)
        {
            next=default;
            float best=0;
            foreach(var p in Pieces_())
            {
                string prefab=CampaignState.Loaded(p.word,out _);
                var craft=CampaignRules.MachineFor(prefab);
                float worth=craft!=Craft.None ? !State.Machine(craft) && State.Parts>=2 && !Without("mending") ? 9999 : 0 :
                    Whole_(p.word) || RawToo || prefab==CampaignRules.Strongbox && CampaignRules.CraftOf(prefab)==Craft.None ? Fits_(p.word) ? 1000+WorthOf(p.word)-(Whole_(p.word) ? 0 : CampaignRules.Full(prefab)*.3f) : 0 :
                    Mendable_(p.word) && (State.Powered || State.TestFuel>=3 && !State.On(CampaignState.Line) && !State.On(CampaignState.Hostage) && (Day.IsNight || State.TestFuel>=Reserve_)) ? CampaignRules.Full(prefab)/CampaignRules.WorkFor(prefab)*10+(Begun(p.word) ? 300 : 0) : 0;
                if(worth>best) { best=worth; next=p; }
            }
            return best>0;
        }

        IEnumerator Brings(Piece_ piece)
        {
            Plans("to the bench: "+piece.word);
            doing="mends: fetches a piece";
            yield return LiftPiece(piece);
            if(!Bag.Carried) { if(piece.item) given[piece.item]=told+90; yield break; }
            yield return ToBench();
        }
        IEnumerator LiftPiece(Piece_ piece)
        {
            FreeHand();
            if(piece.item) yield return Touch(piece.item);
            else
            {
                yield return Touch(Barrow_,()=>FreeHand(),KeyCode.None);
                if(halted=="") State.Unload(Me.gameObject,Mathf.Min(piece.index,State.CargoCount-1));  // the wheel over the list, without a menu
            }
            yield return Wait(.35f);
        }
        IEnumerator ToBench()
        {
            var item=Bag.Carried;
            var craft=item ? CampaignRules.MachineFor(item.Prefab) : Craft.None;
            if(craft!=Craft.None) { yield return Holds("bolts it to the bench",Anvil,()=>State.Machine(craft),15,()=> { }); if(Bag.Carried) yield return Drops_(); yield break; }
            yield return Touch(Anvil,()=> { });
            yield return Wait(.3f);
            // What lay there is in the arms now.
            if(Bag.Carried) yield return Drops_();
        }
        // To a free place in the yard, or he builds himself in.
        IEnumerator Drops_()
        {
            if(AtHome)
            {
                var home=State.Home.transform.position;
                var best=Vector3.zero;
                float near=float.MaxValue;
                for(int ring=0;ring<3;ring++)
                    for(int i=0;i<24;i++)
                    {
                        var p=home+Quaternion.Euler(0,i*15,0)*Vector3.forward*(State.Scenery.Ring-3-ring*1.7f);
                        if(!State.Ground(p,out var floor) || Mathf.Abs(floor.y-p.y)>1.5f || Indoors(floor) || Flat(floor,Doorstep())<3.5f || Flat(floor,State.Scenery.CartStand().at)<3) continue;
                        if(LootItem.All.Any(o=>o && !o.IsInInventory && Flat(o.transform.position,floor)<1.5f) || Physics.CheckSphere(floor+Vector3.up*1.1f,.7f,~0,QueryTriggerInteraction.Ignore)) continue;
                        if(State.Scenery.Gates.Any(g=>Flat(g.position,floor)<4) || Flat(floor,Feet) is var far && far>=near) continue;
                        near=Flat(floor,Feet);
                        best=floor;
                    }
                if(near<30) yield return March(best,1,Broken,20);
            }
            CampaignKeys.Rest();
            CampaignKeys.Strike(KeyCode.G);
            yield return Wait(.4f);
        }

        IEnumerator Works()
        {
            doing="mends "+OnTheBench;
            Plans(FormattableString.Invariant($"mends {OnTheBench}, {State.Parts} parts, {State.TestFuel:0} fuel"));
            yield return Touch(Anvil,()=>FreeHand(),KeyCode.None);
            if(halted!="") yield break;
            string was=OnTheBench;
            yield return Labours_(()=>OnTheBench.Length==0 || Whole_(OnTheBench) || !State.Powered || Spares_,60);
            // The van takes only so many: what is dear is worth the polish, too.
            if(self.name=="strong" && Whole_(OnTheBench) && CampaignRules.PolishFor(CampaignState.Loaded(OnTheBench,out _))>0 && Polished(OnTheBench)<20 && State.Powered && State.TestFuel>30 && Raid_==0 && !Threat() &&
                CampaignRules.Full(CampaignState.Loaded(OnTheBench,out int all))>=200 && all<8192)
            {
                yield return Touch(Anvil,()=>FreeHand(),KeyCode.None);
                if(halted=="") yield return Labours_(()=>OnTheBench.Length==0 || Polished(OnTheBench)>=CampaignRules.MostPolish-1 || !State.Powered || Spares_,45);
            }
            CampaignState.Loaded(OnTheBench,out int m);
            CampaignRules.Unpack(m,out int done,out _,out int cracks);
            CampaignState.Loaded(was,out int before);
            CampaignRules.Unpack(before,out _,out _,out int had);
            if(day_!=null) { if(done>=CampaignRules.Whole || Bag.Carried) day_.mended++; if(!Bag.Carried) day_.cracks+=OnTheBench.Length==0 ? 2-had : cracks-had; }
            if(OnTheBench==was && !Able("work"+was)) { yield return Pause(3,"cannot work"); }
        }

        // The hands: E down and up by the eye on the ring, and a little too late.
        float handDelay_;
        IEnumerator Labours_(Func<bool> until,float most)
        {
            bool push=true;
            float acts=-1,was=0,slope=1,t=0;
            for(;t<most && !until() && !Body.IsDead && Bank.CurrentRunState==End.Playing;t+=Time.deltaTime)
            {
                if(Raid_>0 && !Without("defence") && t>.5f) break;
                if(Threat()) break;
                float now=CampaignToil.Tension;
                if(push && now>was && Time.deltaTime>0) slope=Mathf.Lerp(slope,(now-was)/Time.deltaTime*CampaignRules.ClimbTime/100,.4f);
                was=now;
                var (up,low)=self.name=="strong" ? slope>1.15f ? (74f,62f) : (86f,74f) : Average_ ? (68f,45f) : (76f,35f);
                handDelay_=self.name=="strong" ? .15f : Average_ ? .3f : .45f;
                if(CampaignToil.Numb>0) { push=true; acts=-1; }
                else if(acts<0 && (push ? now>=up : now<=low)) acts=t+handDelay_*UnityEngine.Random.Range(.7f,1.35f);
                else if(acts>=0 && t>=acts) { push=!push; acts=-1; }
                CampaignKeys.Hold(KeyCode.E,push);
                if(push && !CampaignToil.On) CampaignKeys.Strike(KeyCode.E);
                yield return null;
            }
            CampaignKeys.Hold(KeyCode.E,false);
            for(float r=0;r<2.5f && CampaignToil.On;r+=Time.deltaTime) yield return null;
        }

        IEnumerator SellsPiece()
        {
            doing="sells a piece";
            int money=Bank.CurrentMoney;
            string what=OnTheBench;
            yield return Touch(Anvil,()=>FreeHand(),KeyCode.R);
            yield return Wait(.6f);
            if(Bank.CurrentMoney>money) { Plans($"sold {what} for {Bank.CurrentMoney-money}, {Bank.CurrentMoney} in the box"); if(leaf!=null) leaf.sales++; if(day_!=null) { day_.pieces+=Bank.CurrentMoney-money; day_.sold++; } }
            else if(halted=="") Plans("nobody buys it: "+State.VanShut);
        }
        IEnumerator TakesOff()
        {
            doing="mends: takes it off the bench";
            yield return Touch(Anvil,()=>FreeHand());
            yield return Wait(.4f);
            if(Bag.Carried) yield return Drops_();
        }
        IEnumerator Trades(int slot,bool apart)
        {
            doing=apart ? "mends: takes a thing apart" : "sells";
            int money=Bank.CurrentMoney;
            bool glow=Named(Bag.GetSlot(slot),CampaignState.Relics);
            yield return Touch(Anvil,()=>Bag.SelectSlot(slot),apart ? KeyCode.R : KeyCode.E);
            yield return Wait(.5f);
            if(leaf!=null && Bank.CurrentMoney>money) { leaf.sales++; if(glow) leaf.relics++; }
            if(day_!=null) { if(glow) day_.relics+=Bank.CurrentMoney-money; else day_.small+=Bank.CurrentMoney-money; }
        }
        IEnumerator Holds(string what,Component at,Func<bool> until,float most=12,Action hand=null)
        {
            doing=what;
            Plans(what);
            yield return Touch(at,hand ?? (()=>FreeHand()),KeyCode.E,until,most);
            yield return Wait(.2f);
        }

        // --- the night --------------------------------------------------------------------------------------------------------

        LootItem Relic()
        {
            var home=State.Home.transform.position;
            return LootItem.All.Where(i=>i && !i.IsInInventory && Named(i,CampaignState.Relics) && !refused.Contains(i) && Flat(i.transform.position,home)>State.Scenery.Ring).OrderBy(i=>Flat(i.transform.position,Feet)).FirstOrDefault();
        }

        IEnumerator Vigil()
        {
            if(!Day.IsNight)
            {
                if(Day.PhaseTimeRemaining<12 && !State.On(CampaignState.Power) && State.TestFuel>1 && State.Strikes==0 && Able("dusk")) { yield return Attend("starts the generator",State.Home.Socket("generator"),""); yield break; }
                yield return Pause(3,"waits for dusk");
                yield break;
            }
            // Is it worth his while to run the engine only while something is at the wire?
            bool thrift=Argument("-dhthrift",0)==1;
            if(thrift && Raid_==0 && State.On(CampaignState.Power) && Single_("off"+Mathf.Floor(told/8))) { yield return Attend("stops the generator",State.Home.Socket("generator"),""); yield break; }
            if(!thrift && !State.On(CampaignState.Power) && !State.On(CampaignState.Hostage) && !State.On(CampaignState.Line) && State.TestFuel>1 && Able("night")) { yield return Attend("starts the generator",State.Home.Socket("generator"),""); yield break; }
            float left=Day.PhaseTimeRemaining;
            float atStake=Pieces_().Sum(p=>(float)CampaignRules.Full(CampaignState.Loaded(p.word,out _)))+(OnTheBench.Length>0 ? 150 : 0);
            if(self.relics!=0 && (atStake<300 || self.name!="strong") && Body.CurrentHearts>1 && !State.Bleeding(Body) && left>70 && !Full && Relic() is LootItem glow && Far(Feet,glow.transform.position)*2/Pace+15<left && Able("relics"))
            {
                Plans(FormattableString.Invariant($"goes for a relic, {Flat(glow.transform.position,Feet):0} m"));
                deed="relic";
                yield return Fetch(glow,"it glows");
                yield break;
            }
            // Polish what lies on the bench until the buyer comes.
            string lies=OnTheBench;
            CampaignState.Loaded(lies,out int m);
            CampaignRules.Unpack(m,out _,out int polish,out int cracks);
            if(self.name=="strong" && lies.Length>0 && Whole_(lies) && CampaignRules.PolishFor(CampaignState.Loaded(lies,out _))>0 && cracks==0 && polish<CampaignRules.MostPolish-2 && State.Powered && State.TestFuel>30 && CampaignRules.CraftOf(CampaignState.Loaded(lies,out _))!=Craft.None && Able("polish"))
            {
                doing="mends: polishes";
                yield return Touch(Anvil,()=>FreeHand(),KeyCode.None);
                if(halted=="") yield return Labours_(()=>OnTheBench.Length==0 || Polished(OnTheBench)>=CampaignRules.MostPolish-1 || !State.Powered,40);
                yield break;
            }
            var door=Device(State.Home.Socket("door"));
            if(door && Flat(Feet,door.ClosedAt+door.Inward*2)>1.8f) { yield return March(door.ClosedAt+door.Inward*2,1.2f,()=>Raid_>0 ? "an act" : Body.IsDead ? "dead" : "",30); yield break; }
            yield return Pause(1.5f,"listens in the cabin");
        }
        static int Polished(string word) { CampaignState.Loaded(word,out int m); CampaignRules.Unpack(m,out _,out int polish,out _); return polish; }

        float LampAfter => self.name=="strong" ? .5f : Average_ ? 1.8f : 3.5f;
        // An act: to its gate, the lamp in its eyes, the surge when that takes too long, the door when the gate is down.
        IEnumerator Defends()
        {
            if(Bag.Carried) { CampaignKeys.Strike(KeyCode.G); yield return Wait(.3f); }
            bool answers=!Without("defence");
            int gate=Mathf.Clamp(RaidGate,0,State.Scenery.Gates.Count-1),phase=Raid_>0 ? Raid_ : 5;
            var engine=Device(State.Home.Socket("generator"));
            var door=Device(State.Home.Socket("door"));
            doing="keeps the lamp on the wolf";
            if(answers && !State.On(CampaignState.Power) && phase==1 && !State.On(CampaignState.Line) && State.TestFuel>1 && Able("act"+Mathf.Floor(told/12))) { yield return Attend("starts the generator",State.Home.Socket("generator"),""); yield break; }
            if(answers && phase<=2 && State.Powered)
            {
                Plans($"act at {State.GateName(gate)}, {State.TestFuel:0} fuel");
                var home=State.Home.transform.position;
                var post=State.Scenery.Gates[gate].position;
                var stand=post-Vector3.ProjectOnPlane(post-home,Vector3.up).normalized*3;
                if(State.Ground(stand,out var floor)) stand=floor;
                bool Same_() => Raid_ is 1 or 2 && RaidGate==gate && State.Powered;
                if(Flat(Feet,stand)>2.5f) yield return March(stand,1.5f,()=>Body.IsDead ? "dead" : Same_() ? "" : "over",20);
                CampaignKeys.Rest();
                float wire=0,shone=0;
                while(Same_() && !Body.IsDead && Bank.CurrentRunState==End.Playing)
                {
                    float dt=Time.deltaTime;
                    if(Raid_==2) wire+=dt;
                    var wolf=Prowling_.Where(w=>w.CurrentState!=WerewolfState.Asleep).OrderBy(w=>Flat(w.transform.position,post)).FirstOrDefault();
                    bool there=wolf && Flat(wolf.transform.position,Feet)<19 && Raid_==2;
                    shone=there ? shone+dt : 0;
                    if(there && shone>LampAfter) { Look(wolf.transform.position+Vector3.up*1.75f); Lamp(true); }
                    else { Look(post+Vector3.up*1.4f); Lamp(self.name!="strong" || Raid_==2); }
                    // Too long: into the wire with everything.
                    if(wire>(self.name=="strong" ? 17 : 24) && State.SurgeReady && self.name!="careless") { yield return Surges(engine); yield break; }
                    yield return null;
                }
                yield break;
            }
            // Through. The surge still throws it out, as long as the engine can be reached.
            if(answers && State.SurgeReady && self.name!="careless" && Prowling_.All(w=>Flat(w.transform.position,engine.transform.position)>7) && Able("surge")) { yield return Surges(engine); yield break; }
            if(Count("Flare")>0 && Prowling_.FirstOrDefault(w=>Vector3.Distance(w.transform.position,Feet)<9 && Visible(w.transform.position+Vector3.up,10)) is WerewolfAI near && Pick("Flare"))
            {
                Look(near.transform.position+Vector3.up*1.1f);
                yield return null;
                Click();
                yield return Wait(.6f);
                yield break;
            }
            if(door && !Indoors(Feet) && phase<=4 && !State.On(door.id+"/broken"))
            {
                doing="goes in for the night";
                yield return March(door.ClosedAt+door.Inward*1.7f,.9f,()=>Body.IsDead ? "dead" : "",12);
                if(door.opened) yield return Touch(door);
            }
            if(answers && door && State.DoorUnderAttack && !door.opened && Indoors(Feet) && Able("lean"+State.TestData.hits+Mathf.Floor(told/30)))
            {
                doing="hides: leans on the door";
                Plans("leans on the door");
                yield return Touch(door,()=>FreeHand(),KeyCode.E,()=>!State.DoorUnderAttack || Me.CurrentStamina<1,34);
                yield break;
            }
            // Down and dark, away from the door.
            CampaignKeys.Rest();
            Lamp(false);
            CampaignKeys.Hold(KeyCode.LeftControl);
            doing="hides in the cabin";
            for(float t=0;t<1.2f && !Body.IsDead;t+=Time.deltaTime) yield return null;
            if(Raid_==0) CampaignKeys.Rest();
        }
        IEnumerator Surges(WorldDevice engine)
        {
            doing="flees: the surge";
            Plans("surge");
            yield return Touch(engine,()=>FreeHand(),KeyCode.E,()=>State.On(CampaignState.Surged) || !State.UnderSiege,6);
        }

        // --- with the cart -------------------------------------------------------------------------------------------------------

        bool CartAway => State.Scenery.Cart && !State.CartHome;
        IEnumerable<LootItem> Stock_(int site) => LootItem.All.Where(i=>i && !(Sleeps(site) && Flat(i.transform.position,Lair_)<16) && !i.IsInInventory && !refused.Contains(i) && State.SiteAt(i.transform.position)==site &&
            (i.Heavy && !(CampaignRules.MachineFor(i.Prefab)!=Craft.None && (Without("mending") || State.Machine(CampaignRules.MachineFor(i.Prefab)))) || CampaignRules.MachineFor(i.Prefab)!=Craft.None && !Without("mending") && !State.Machine(CampaignRules.MachineFor(i.Prefab)) ||
             i is CanisterItem && !Without("fuel") || i is MedkitItem));
        // What a piece will bring when it is home and mended, as far as he can say.
        float Hopes(LootItem i)
        {
            if(CampaignRules.MachineFor(i.Prefab)!=Craft.None) return Enumerable.Range(1,3).Any(c=>State.Machine((Craft)c)) ? 230 : 500;
            if(i is CanisterItem) return NetOf(i);
            if(i is MedkitItem) return 50;
            CampaignRules.Unpack(i.mended,out int done,out _,out _);
            float raw=CampaignRules.Raw(i.Prefab),full=CampaignRules.Full(i.Prefab);
            // More waits at home than the van can take until the end: only something better counts.
            int room=State.VanRoom,home_=Pieces_().Count()+(OnTheBench.Length>0 ? 1 : 0);
            for(int d=Day.CurrentDay+1;d<=6;d++) room+=CampaignRules.VanHolds(d,1);
            if(home_>=room) { float least=Pieces_().Select(p=>(float)CampaignRules.Full(CampaignState.Loaded(p.word,out _))).DefaultIfEmpty(0).Min(); raw=0; full=Mathf.Max(0,full-least); }
            // The strongbox pushes two others out of the van when there are enough for it.
            if(i.Prefab==CampaignRules.Strongbox) { full-=150*Mathf.Clamp(home_+3-room,0,2); raw=Mathf.Min(raw,full); }
            if(done>=CampaignRules.Whole) return full;
            if(Without("mending")) return raw;
            var craft=CampaignRules.CraftOf(i.Prefab);
            int waits=Pieces_().Count(p=>!Whole_(p.word));
            return raw+(full-raw)*(State.Machine(craft) ? .9f : LootItem.All.Any(m=>m && CampaignRules.MachineFor(m.Prefab)==craft && (m.IsInInventory || Inner(m.transform.position) || State.SiteAt(m.transform.position)==State.SiteAt(i.transform.position))) ? .8f : .3f)*(waits>6 ? .6f : waits>3 ? .8f : 1);
        }

        IEnumerator Errand_(float least=0)
        {
            float left=Day.PhaseTimeRemaining,best=0;
            IEnumerator deed_=null;
            string why="";
            if(AtHome) allowed=99;
            var ways=new List<(int site,int pieces,float worth,float time,string why)>();
            float late=self.name=="careless" ? -15 : -35;               // whoever cuts it finer turns back with an empty cart
            bool carts=!Without("cart") && State.Scenery.Cart;
            // Left behind on the road: from there it goes on, not from the cabin once more.
            bool parted=carts && CartAway;
            float toCart=carts ? Flat(Feet,State.Scenery.Cart.position)/Pace : 0;
            for(int site=1;site<=5;site++)
            {
                if(site>=State.Grid.locations.Length || Without("far") && (site>4 || State.Rank(site)>2)) continue;
                var things=Stock_(site).OrderByDescending(Hopes).ToList();
                if(things.Count==0) continue;
                float road=site<=4 || State.Road(site)>0 ? State.Road(site) : 9999;
                for(int n=1;n<=(carts ? 7 : 1);n++)
                {
                    int boards=0;
                    float worth=0;
                    int taken=0;
                    float handling=0;
                    int parts=State.Parts-(PartsWanted-5);
                    var road_=State.TestWay(site);
                    var stands=road_.Count>0 ? road_.OrderBy(q=>things.Where(i=>i.Heavy).Sum(i=>Flat(i.transform.position,q))).First() : State.Grid.locations[site].transform.position;
                    foreach(var i in things) { int b=i.Heavy ? CampaignRules.Boards(i.Prefab) : 0; if(boards+b>State.CartBoards || i.Heavy && taken>=n) continue; if(i.Heavy) taken++; boards+=b;
                        int need=CampaignRules.PartsFor(i.Prefab);
                        bool can=!i.Heavy || parts>=need;
                        if(can && i.Heavy) parts-=need;
                        worth+=Hopes(i)*(can ? 1 : .5f); handling+=Mathf.Min(25,Flat(i.transform.position,stands))*(i.Heavy ? .8f : .3f)+(self.name=="strong" ? 5 : 8); }
                    if(taken<n && n>1) break;
                    if(!carts && things.All(i=>i.Heavy && CampaignRules.Boards(i.Prefab)>1)) break;
                    float back=carts ? CampaignRules.CartPace(boards,true) : taken>0 ? 2 : Pace,outward=parted ? Mathf.Min(road,Flat(State.Scenery.Cart.position,stands)*1.25f) : road,
                        time=toCart+outward*1.2f/(carts ? CampaignRules.CartPace(0,true) : Pace)+road/back+handling*1.1f+25;
                    if(Sleeps(site)) worth*=self.name=="strong" ? .6f : .4f;
                    if(time>left+late) break;
                    ways.Add((site,taken,worth,time,FormattableString.Invariant($"to {State.SiteName(site)} (rank {State.Rank(site)}, {road:0} m) for {taken} pieces, ${worth:0}, {time:0} s of {left:0}")));
                    float rate=worth/time;
                    if(rate<=best) continue;
                    best=rate;
                    int to=site;
                    why=FormattableString.Invariant($"to {State.SiteName(site)} (rank {State.Rank(site)}, {road:0} m) for {taken} pieces, ${worth:0}, {time:0} s of {left:0}");
                    deed_=Sets_(to);
                }
            }
            if(parted && ways.Count==0 && !Without("far"))
            {
                float home_=Flat(State.Scenery.Cart.position,State.Home.transform.position)*1.25f/CampaignRules.CartPace(State.CargoBoards,true);
                if(toCart+home_+15<left)
                {
                    best=(120+State.TestCargo.Sum(w=>CampaignRules.Full(CampaignState.Loaded(w,out _))*.8f))/(toCart+home_);
                    why=FormattableString.Invariant($"fetches the cart, {toCart:0} s away, {State.CargoCount} things on it");
                    deed_=Recovers_();
                }
            }
            // Two carts in one day: the nearer one first, so that the bench has work for the nights. No small place comes before the second one.
            if(Argument("-dhsecond",0)==1 && self.name=="strong" && Day.CurrentDay==1 && State.CartHome && AtHome)
            {
                float most=0;
                allowed=99;
                foreach(var a in ways) if(a.worth>most) { most=a.worth; best=999; int to=a.site; why=a.why; deed_=Sets_(to); }
                foreach(var a in ways) foreach(var b in ways)
                    if(a.site!=b.site && a.time<=b.time && a.time+b.time+20<left && a.worth+b.worth>most)
                    {
                        most=a.worth+b.worth;
                        best=999;
                        allowed=a.pieces;
                        int to=a.site;
                        why=a.why+", then "+b.why;
                        deed_=Sets_(to);
                    }
            }
            // Small places on foot, those he can know of: the near ones, and what he has seen.
            // The daylight goes for the heavy things first. A pocketful always looks better by the minute, until no minute is left for the cart.
            if(self.name!="careless" && ways.Any(w=>w.worth>=200)) best*=3;
            float pocket=(PartWorth*1.1f+13)*1.3f;
            if(!Full)
                for(int i=0;i<State.Spots.Count;i++)
                {
                    if(State.Searched(i) || hopeless.Contains(i)) continue;
                    var at=State.Spots[i].at;
                    if(Flat(at,State.Home.transform.position)>(Without("far") ? 260 : FuelShort && State.Spots[i].kind==SpotKind.Fuel && self.name=="strong" ? 650 : 330)) continue;
                    float there=Far(Feet,at)/Pace,back=Far(at,State.Home.transform.position)/Pace,time=there+back*.45f+4;
                    if(there+back+8>left) continue;
                    float worth=State.Spots[i].kind==SpotKind.Fuel && !Without("fuel") ? FuelShort ? 130 : 80 : pocket,rate=worth/time;
                    if(rate<=best) continue;
                    best=rate;
                    int one=i;
                    why=FormattableString.Invariant($"searches {WorldSpots.Name(State.Spots[i].kind)}, {there:0} s away");
                    deed_=Finds_(one);
                }
            foreach(var item in seen.Values)
                if(item && !item.IsInInventory && !item.Heavy && !refused.Contains(item) && NetOf(item)>8 && Fits(item) && !Named(item,CampaignState.Relics))
                {
                    float there=Far(Feet,item.transform.position)/Pace,back=Far(item.transform.position,State.Home.transform.position)/Pace;
                    if(there+back+6>left) continue;
                    float rate=NetOf(item)/(there+back*.3f+2);
                    if(rate<=best) continue;
                    best=rate;
                    var one=item;
                    why="picks up "+Plain(item);
                    deed_=Fetch(one,"seen");
                }
            if(best<least) return null;                                      // hardly worth the road
            if(deed_!=null) Plans(why);
            return deed_;
        }
        IEnumerator Finds_(int i) { yield return Rummage(i); foreach(var item in LootItem.All) if(item && !item.IsInInventory && Flat(item.transform.position,Feet)<4 && !item.Heavy && NetOf(item)>4 && !refused.Contains(item) && Fits(item)) { yield return Fetch(item,"found"); if(halted!="" || Threat()) yield break; } }

        IEnumerator Sets_(int site)
        {
            destination=site;
            homeward=false;
            outOn=Day.CurrentDay;
            if(Without("cart")) { yield return ByHand_(site); yield break; }
            // The boards must be free: what waits at home goes to the ground beside the bench.
            for(int guard=0;guard<8 && State.CartHome && State.CargoCount>0 && !Body.IsDead;guard++)
            {
                doing="unloads the cart";
                yield return LiftPiece(new Piece_ {word=State.TestCargo[^1],index=State.CargoCount-1});
                if(!Bag.Carried) break;
                yield return Drops_();
            }
            yield return Harness();
        }
        IEnumerator Recovers_()
        {
            destination=-1;
            homeward=true;
            yield return Harness();
        }
        IEnumerator Harness()
        {
            doing="takes the cart";
            for(int i=0;i<3 && !InTheShafts;i++)
            {
                yield return Touch(Barrow_,()=> { if(!FreeHand()) Bag.SelectSlot(0); });
                yield return Wait(.3f);
                if(halted!="") break;
            }
            if(!InTheShafts) { Plans("cannot take the cart: "+halted); if(!Able("harness")) destination=-1; }
        }

        // Along the road with the shafts in the hands.
        IEnumerator Pulls()
        {
            var cart=State.Scenery.Cart.position;
            int site=destination>0 ? destination : State.SiteAt(cart);
            bool back=homeward || destination<=0;
            doing=back ? "goes home with the cart" : "goes out with the cart";
            var road=site>0 ? State.TestWay(site) : null;
            var goal=back ? State.Scenery.CartStand().at : road!=null && road.Count>0 ? road[^1] : State.Grid.locations[site].transform.position;
            if(road!=null && road.Count>1)
            {
                // The cart waits where the road comes nearest to the things.
                int last=road.Count-1;
                var wanted=back ? new() : Stock_(site).Where(i=>i.Heavy).Select(i=>i.transform.position).ToList();
                if(wanted.Count>0) last=Enumerable.Range(0,road.Count).OrderBy(i=>wanted.Sum(w=>Flat(w,road[i]))).First();
                int at=0;
                float near=float.MaxValue;
                for(int i=0;i<road.Count;i++) if(Flat(road[i],Feet)<near) { near=Flat(road[i],Feet); at=i; }
                float gone=0;
                var from=Feet;
                while(back ? at>0 : at<last)
                {
                    at+=back ? -1 : 1;
                    gone+=Flat(from,road[at]);
                    from=road[at];
                    if(back && Flat(road[at],State.Home.transform.position)<State.Scenery.Ring+6) break;
                    if(!back && Sleeps(site) && Flat(road[at],Lair_)<34) break;           // the wheels squeak
                    if(gone<18 && (back ? at>0 : at<last)) continue;
                    gone=0;
                    yield return March(State.Ground(road[at],out var floor) ? floor : road[at],3.5f,()=>Broken() is {Length:>0} b ? b : InTheShafts ? "" : "lost the cart",40);
                    if(halted is "no way" or "too long") { halted=""; continue; }
                    if(halted!="") { Plans("the cart stands: "+halted); yield break; }
                }
            }
            if(back)
            {
                yield return March(goal,2.2f,()=>Broken() is {Length:>0} b ? b : InTheShafts ? "" : "lost the cart",60);
                if(!State.CartHome) { if(!Able("home")) { Plans("the cart stays outside: "+halted); } else yield break; }
                yield return LetGo_();
                Plans(FormattableString.Invariant($"home with {State.CargoCount} things, {Day.PhaseTimeRemaining:0} s left"));
                destination=-1;
                homeward=false;
                yield break;
            }
            // Between the trees the wheels are as slow as he is with a thing in the arms, but they go there only once.
            var near_=Stock_(site).Where(i=>i.Heavy).Select(i=>i.transform.position).OrderBy(p=>Flat(p,Feet)).Take(4).ToList();
            if(self.name!="careless" && near_.Count>1 && near_.Average(p=>Flat(p,Feet))>16 && !Sleeps(site))
            {
                var middle=near_.Aggregate(Vector3.zero,(a,b)=>a+b)/near_.Count;
                yield return March(State.Ground(middle,out var spot) ? spot : near_[0],6,()=>Broken() is {Length:>0} b ? b : InTheShafts ? "" : "lost the cart",30);
                Write(FormattableString.Invariant($"load  the cart stands {near_.Average(p=>Flat(p,Feet)):0} m from the nearest things {halted}"));
            }
            yield return LetGo_();
        }
        IEnumerator LetGo_()
        {
            if(!InTheShafts) yield break;
            CampaignKeys.Rest();
            CampaignKeys.Strike(KeyCode.E);
            yield return Wait(.4f);
            if(InTheShafts) State.Use(Barrow_.id,Me.gameObject);
            yield return Wait(.2f);
        }

        // At the site: one after the other to the cart, until it is full or the way home begins to eat the light.
        IEnumerator LoadsUp_(bool dark=false)
        {
            if(Without("cart")) { yield return ByHand_(destination); yield break; }
            var cart=State.Scenery.Cart.position;
            float road=State.Road(destination),way=road/CampaignRules.CartPace(Mathf.Min(State.CartBoards,State.CargoBoards+1),true)+15,left=Day.IsNight ? 0 : Day.PhaseTimeRemaining+(self.name=="strong" ? 10 : -10);
            var next=homeward || dark ? null : Stock_(destination).Where(i=>i.Heavy ? State.CargoCount<allowed && CampaignRules.Boards(i.Prefab)<=State.CartBoards-State.CargoBoards : !Full)
                .OrderByDescending(i=>Hopes(i)/(Flat(i.transform.position,cart)*.75f+(i.Heavy ? 6 : 2))).FirstOrDefault();
            if(next && left>way+Flat(next.transform.position,cart)*.75f+8)
            {
                doing="picks up "+Plain(next);
                reachFor=next;
                float far=Flat(next.transform.position,cart),since=Time.time;
                string name=Plain(next);
                yield return Touch(next,next.Heavy ? ()=>FreeHand() : null);
                yield return Wait(.3f);
                if(next && !next.IsInInventory) { if(!Able("lift"+next.GetInstanceID())) refused.Add(next); }
                Write(FormattableString.Invariant($"load  {name}, {far:0} m from the cart, in the arms after {Time.time-since:0} s {halted}"));
                yield break;
            }
            homeward=true;
            Write("load  the site is done");
            Plans(FormattableString.Invariant($"home from {State.SiteName(destination)} with {State.CargoCount} things on {State.CargoBoards} boards, {(Day.IsNight ? 0 : Day.PhaseTimeRemaining):0} s left"));
            if(State.CargoCount==0 && !next && Flat(Feet,cart)>60) { destination=-1; yield break; }
            yield return Harness();
            if(!InTheShafts && !State.CartHome) { destination=-1; }
        }

        // Without a cart: whatever two arms carry.
        IEnumerator ByHand_(int site)
        {
            doing="goes out on foot";
            var next=Stock_(site).Where(i=>i.Heavy ? CampaignRules.Boards(i.Prefab)<=2 : !Full).OrderBy(i=>i.Heavy).ThenByDescending(Hopes).FirstOrDefault();
            if(!next) { destination=-1; yield break; }
            yield return Touch(next,()=>FreeHand());
            yield return Wait(.3f);
            if(!next.IsInInventory && halted!="wolf" && !Able("lift"+next.GetInstanceID())) refused.Add(next);
        }

        // Something heavy in the arms: to the cart, to the bench, or home.
        IEnumerator Stows()
        {
            if(AtHome)
            {
                doing="mends: carries a piece";
                if(CampaignRules.MachineFor(Bag.Carried.Prefab)!=Craft.None && State.Parts>=2 || OnTheBench.Length==0) yield return ToBench();
                else yield return Drops_();
                destination=-1;
                yield break;
            }
            var cart=State.Scenery.Cart;
            if((!Without("cart") || seat>0) && cart && !State.CartHome && Flat(cart.position,Feet)<90 && State.CartBoards-State.CargoBoards>=CampaignRules.Boards(Bag.Carried.Prefab))
            {
                doing="loads the cart";
                float since=Time.time,far=Flat(cart.position,Feet);
                yield return Touch(Barrow_,()=> { });
                yield return Wait(.3f);
                Write(FormattableString.Invariant($"load  on the boards after {Time.time-since:0} s for {far:0} m {halted}"));
                if(Bag.Carried && !Able("stow")) { CampaignKeys.Strike(KeyCode.G); yield return Wait(.3f); }
                yield break;
            }
            yield return GoHome("with a piece in the arms");
        }

        // --- the book --------------------------------------------------------------------------------------------------------------

        sealed class DayBook_ { public int day,cash,paid,earned,pieces,relics,small,mended,sold,cracks,hearts,deaths,parts,fuel,atHome,duskCash; public string took="",trips=""; public float idle,work,touch,surge,gone,filled; public int dusk=-1,yard,out_,drums; public float clear=-1,byDay; }
        DayBook_ day_;
        readonly List<DayBook_> pages_=new();
        float cleared_;
        int foughtDay;
        float tankSeen=-1;
        bool surgeSeen;
        // Every way with the shafts in the hands: what the chart says, what he walked, how fast on the road and beside it, and where he stood.
        sealed class Trip_ { public string to="",stops=""; public float chart,metres,seconds,road,roadS,mudS,stood,standing; public Vector3 at,from; public int boards; }
        Trip_ trip_;
        void Hauls_()
        {
            bool pulls=InTheShafts,back=homeward || destination<=0;
            string to=(back ? "home" : "to "+State.SiteName(destination))+(doing.StartsWith("goes") ? "" : ", to the things");
            if(trip_!=null && (!pulls || trip_.to!=to || trip_.boards!=State.CargoBoards))
            {
                var t=trip_;
                trip_=null;
                if(t.standing>2) t.stops+=FormattableString.Invariant($" {t.standing:0.0} s at the end;");
                if(t.seconds>4)
                    Write(FormattableString.Invariant($"haul  day {Day.CurrentDay} {t.to}, {t.boards} boards: {t.metres:0} m in {t.seconds:0} s, {Flat(t.from,Feet):0} m as the crow flies, chart {t.chart:0} m; on the road {(t.metres>0 ? 100*t.road/t.metres : 0):0}% of it at {t.road/Mathf.Max(.1f,t.roadS):0.00} m/s, beside it {(t.metres-t.road)/Mathf.Max(.1f,t.seconds-t.roadS-t.stood):0.00} m/s; by the rule {CampaignRules.CartPace(t.boards,true):0.00} and {CampaignRules.CartPace(t.boards,false):0.00}; mud {t.mudS:0} s; stood {t.stood:0} s:{t.stops}"));
            }
            if(!pulls) return;
            trip_??=new Trip_ {to=to,at=Feet,from=Feet,boards=State.CargoBoards,chart=State.Road(destination>0 ? destination : 1)};
            float step=Flat(trip_.at,Feet),dt=Time.deltaTime;
            if(step>8) { trip_.at=Feet; return; }                       // carried off, not walked
            trip_.at=Feet;
            trip_.metres+=step;
            trip_.seconds+=dt;
            bool stands=dt>0 && step/dt<.4f;
            if(stands)
            {
                trip_.stood+=dt;
                trip_.standing+=dt;
            }
            else
            {
                if(trip_.standing>2) trip_.stops+=FormattableString.Invariant($" {trip_.standing:0.0} s ({(Threat() ? "wolf" : Circler() ? "circled" : halted!="" ? halted : doing)});");
                trip_.standing=0;
                if(State.Scenery.OnRoad(Feet)) { trip_.road+=step; trip_.roadS+=dt; }
                if(State.Scenery.Ears.Mud(Feet)) trip_.mudS+=dt;
            }
        }

        void Keeps_()
        {
            if(!Day || !State) return;
            Hauls_();
            if(day_==null || day_.day!=Day.CurrentDay) { Shut_(); day_=new DayBook_ {day=Day.CurrentDay,cash=Bank.CurrentMoney,paid=State.PaidIn,hearts=Body.CurrentHearts}; pages_.Add(day_); }
            if(!Day.IsNight) day_.duskCash=Bank.CurrentMoney;
            // Where the fuel goes. Engine and bench take a little in every frame, the wire and the surge take their bites at once.
            float tank=State.TestFuel,drop=tankSeen-tank;
            bool surged=State.On(CampaignState.Surged),night=Day.IsNight;
            if(tankSeen<0) drop=0;                                      // the first look at it
            if(drop<0) day_.filled-=drop;
            else if(drop>1 && (Body.IsDead || Time.deltaTime>1)) day_.gone+=drop;
            else if(drop>1)
            {
                if(surged && !surgeSeen) { day_.surge+=Mathf.Min(drop,CampaignRules.SurgeFuel); drop-=CampaignRules.SurgeFuel; }
                day_.touch+=Mathf.Max(0,drop);
            }
            else if(night || drop>0)
            {
                float work=State.Working ? drop*CampaignRules.WorkFuel/(CampaignRules.WorkFuel+CampaignRules.FuelPerSecond) : 0;
                day_.work+=work;
                day_.idle+=drop-work;
                if(!night) day_.byDay+=drop;
            }
            tankSeen=tank; surgeSeen=surged;
            Raids_(night);
            if(night && day_.dusk<0)
            {
                day_.dusk=Mathf.RoundToInt(tank);
                foreach(var item in LootItem.All) if(item is CanisterItem) { if(item.IsInInventory || Inner(item.transform.position)) day_.yard++; else day_.out_++; }
                day_.yard+=State.CartHome ? State.TestCargo.Count(w=>w=="Canister") : 0;
                day_.drums=Enumerable.Range(0,State.Spots.Count).Count(i=>State.Spots[i].kind==SpotKind.Fuel && !State.Searched(i));
            }
            if(cleared_<0 && Bank.CurrentMoney+State.PaidIn>=Bank.TargetDebt) { cleared_=Day.CurrentDay+(Day.IsNight ? .5f : 0)+Day.PhaseProgress*.5f; Write(FormattableString.Invariant($"plan: the whole debt could be paid at {cleared_:0.00}")); }
            if(Day.IsNight) day_.took=State.Word(CampaignState.Took);
            if(Body.IsDead && foughtDay!=Day.CurrentDay*2+(Day.IsNight ? 1 : 0)) { foughtDay=Day.CurrentDay*2+(Day.IsNight ? 1 : 0); day_.deaths++; }
        }
        // Every step of both wolves with the second of the night, and where he is meanwhile: from the sign to the piece in its mouth.
        readonly int[] steps_=new int[2];
        readonly float[] signs_=new float[2];
        void Raids_(bool night)
        {
            for(int k=0;k<2;k++)
            {
                int step=night ? Mathf.RoundToInt(State.Level(k==0 ? CampaignState.Act : CampaignState.Act2)) : 0;
                if(step==steps_[k]) continue;
                if(steps_[k]==0) signs_[k]=Time.time;
                int gate=Mathf.Clamp((int)State.Level(k==0 ? CampaignState.ActGate : CampaignState.Act2Gate),0,State.Scenery.Gates.Count-1);
                Write(FormattableString.Invariant($"raid  {(k==0 ? "loud" : "quiet")} {steps_[k]}>{step}, {Time.time-signs_[k]:0.0} s after its sign, {State.GateName(gate)}, he {Flat(Feet,State.Scenery.Gates[gate].position):0} m from it, {(Indoors(Feet) ? "inside" : "outside")}, tank {State.TestFuel:0}, {doing}"));
                steps_[k]=step;
            }
        }
        void Shut_()
        {
            if(day_==null) return;
            day_.earned=Bank.CurrentMoney+State.PaidIn-day_.cash-day_.paid;
            day_.parts=State.Parts;
            day_.fuel=Mathf.RoundToInt(State.TestFuel);
            day_.atHome=(int)Pieces_().Sum(p=>WorthOf(p.word));
            Write(FormattableString.Invariant($"book  day {day_.day}: ${day_.cash} and {day_.paid} paid at dawn, ${day_.duskCash} at dusk, net {day_.earned}: pieces {day_.pieces} ({day_.sold}), relics {day_.relics}, small {day_.small}; mended {day_.mended}, cracks {day_.cracks}, wolf took '{day_.took}', deaths {day_.deaths}, hearts {Body.CurrentHearts}, left {day_.parts} parts, {day_.fuel} fuel, {day_.atHome} at home"));
            Write(FormattableString.Invariant($"fuel  day {day_.day}: tank {day_.dusk} at dusk, {day_.fuel} at dawn, filled {day_.filled:0}; burnt: engine {day_.idle:0} ({day_.byDay:0} of engine and bench by day), bench {day_.work:0}, touches {day_.touch:0}, surge {day_.surge:0}, while dead {day_.gone:0}; unused at dusk: {day_.yard} cans at home, {day_.out_} cans lie outside, {day_.drums} drums not searched"));
        }

        readonly List<string> table_=new();
        IEnumerable<Step> Campaigns()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            foreach(string no in (Argument("-dhrefuse") ?? "none").Split(','))
                foreach(int code in Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : new[]{8651,24489,111})
                    foreach(string who in Players("strong"))
                    {
                        string name=$"{code} {who}{(no=="none" ? "" : " without "+no)}";
                        yield return Chapter(name);
                        wins=Argument("-dhwins",0); // 1: his second campaign, with the debt of it
                        yield return Must(name+": start",900,Enter(code,welcome:true));
                        yield return Do(name+": the campaign",7200,Plays(who,no,code));
                        yield return Do(name+": leave",120,LeaveIfInside());
                    }
            yield return Do("the table",20,Table_());
        }
        IEnumerator Plays(string who,string no,int code)
        {
            refuses.Clear();
            if(no!="none") refuses.Add(no);
            tankSeen=-1; surgeSeen=false;
            allowed=99;
            given.Clear(); tries_.Clear(); hopeless.Clear(); pages_.Clear();
            day_=null; cleared_=-1; triedAt=-99; plan_=""; destination=-1; homeward=false; outOn=-1; deed=""; foughtDay=-1;
            Winner(wins);
            tripCode=code;
            keeps_=true;
            yield return Live(who,false,Argument("-dhdawn",99));
            keeps_=false;
            Shut_();
            var end=Bank.CurrentRunState;
            string line=FormattableString.Invariant($"{who};{no};{code};{end};{Day.CurrentDay};{Bank.TargetDebt};{State.PaidIn};{cleared_:0.00};{pages_.Sum(p=>p.mended)};{pages_.Sum(p=>p.cracks)};{pages_.Sum(p=>p.took.Length==0 ? 0 : p.took.Split(';').Length)};{pages_.Sum(p=>p.deaths)};{pages_.FirstOrDefault()?.duskCash};")+
                string.Join(";",Enumerable.Range(2,6).Select(d=>pages_.FirstOrDefault(p=>p.day==d) is DayBook_ p ? (p.cash+p.paid).ToString() : ""));
            table_.Add(line);
            Write("result "+line);
            File.AppendAllText(Path.Combine(folder,"campaigns.csv"),line+"\n");
        }
        bool keeps_;
        IEnumerator Table_()
        {
            Note("who;without;forest;end;day;debt;paid;whole sum at;mended;cracks;stolen;deaths;dusk 1;dawn 2;3;4;5;6;7");
            foreach(string line in table_) Note(line);
            yield break;
        }
    }
}
