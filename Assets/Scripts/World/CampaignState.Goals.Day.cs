using System.Collections.Generic;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The goal by day: out with the cart to where the money is heavy, home before the light is gone, and what the bench asks for.
    public sealed partial class CampaignState
    {
        // The first piece that anybody mended. Until then the first day teaches the bench.
        internal const string FirstMend="first/mend";
        const float LoadTime=26,Trot=5;     // seconds for a piece from the ground to the boards; meters a second with empty hands
        const float Dear_=250;              // dollars of a single piece that are worth a day
        const float Margin=32;              // what he should have left of the light when he comes home with the cart
        const int Den=5;

        // --- what he sees at a glance --------------------------------------------------------------

        LootItem arms;                      // the heavy thing in his hands
        LootItem ready_,yard_,open_,machine_,can_; // at home: the best to sell, to mend, the best that stands outside the cabin; out there: a machine, a can
        int cargoBestState;
        string benchWord="",benchPrefab="",cargoWord="",cargoBest,cargoMachine;
        int benchDone,benchCracks,cargoFull,cargoDear;
        int onFoot;                         // the day on which he was sent from home to search, and not with the cart
        bool pressed;                       // what is broken has to go, too, and with it the payment is covered
        int worth,free,tools;               // of his pockets: what they sell for, how many are empty, which one holds a machine
        bool relicHeld,canHeld,arrived;
        Craft aimCraft;                     // the machine the goal speaks of
        int trip=-1,tripDay,turned;         // the big place of today; the day on which the light sent him home
        Vector3 cartAt;

        void Look(Vector3 here)
        {
            var inv=PlayerInventory.LocalInventory;
            Pockets(out worth,out free,out relicHeld,out canHeld);
            var held=inv ? inv.SelectedItem : null;
            arms=held && CampaignRules.Heavy(held.Prefab) ? held : null;
            tools=-1;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(item && !CampaignRules.Heavy(item.Prefab) && Wanted(item.Prefab)) tools=i;
            }
            cartAt=scenery.Cart ? scenery.Cart.position : Home.transform.position;
            ReadBench();
            ReadCargo();
            TakeStock(inv);
            ready_=yard_=open_=machine_=can_=null;
            int best=0,outside=0,dear=0;
            float closest=float.MaxValue,cans=45*45;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled) continue;
                var at=item.transform.position;
                bool home=Fenced(at),heavy=CampaignRules.Heavy(item.Prefab);
                float toCart=(at-cartAt).sqrMagnitude,toMe=(at-here).sqrMagnitude;
                if(!home && item is CanisterItem && toMe<cans) { cans=toMe; can_=item; }
                if(Wanted(item.Prefab))
                {
                    // One that fits a pocket needs no cart.
                    float d=heavy ? Mathf.Min(toCart,toMe) : toMe;
                    if((home || d<55*55) && d<closest) { closest=d; machine_=item; }
                    continue;
                }
                if(!heavy || !home || CampaignRules.Raw(item.Prefab)==0) continue;
                int gain=Gain(item.Prefab,item.mended),price=CampaignRules.Worth(item.Prefab,item.mended);
                // What he has begun comes first.
                if(gain>0 && CampaignRules.WorkState(item.mended)>0) gain+=1000;
                if(gain>best) { best=gain; yard_=item; }
                if(price>dear && VanFits(item.Prefab) && !SlipWants(item.Prefab,item.mended) && (pressed || CampaignRules.CraftOf(item.Prefab)!=Craft.None && Mended(item.Prefab+"|"+item.mended))) { dear=price; ready_=item; }
                if(price>outside && !Indoors(at) && !OnPorch(Home.transform.InverseTransformPoint(at)) && !Theirs(at,here) && !(item==setDown_ && Time.time-setAt<90 && (at-Home.transform.position).sqrMagnitude<5*5)) { outside=price; open_=item; }
            }
            // The cabin has no place left for it: on the porch it stands as well as it can.
            if(open_ && !FreePlace(open_,Home.transform.position,out _,false)) open_=null;
        }

        // A machine that is not on the bench yet.
        bool Wanted(string prefab)
        {
            var craft=CampaignRules.MachineFor(prefab);
            return craft!=Craft.None && !Machine(craft);
        }

        void ReadBench()
        {
            string word=Word(OnBench);
            if(word==benchWord) return;
            benchWord=word;
            benchPrefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out benchDone,out _,out benchCracks);
        }

        int cargoMends;                 // pieces on the cart that the bench can mend
        void ReadCargo()
        {
            string word=Word("cart");
            if(word==cargoWord && cargoFull==machinesOn) return;
            cargoWord=word;
            cargoFull=machinesOn;
            cargoBest=cargoMachine=null;
            int best=0;
            cargoDear=cargoMends=0;
            foreach(string one in word.Split(';'))
            {
                string prefab=Loaded(one,out int mended);
                if(prefab.Length==0) continue;
                if(Wanted(prefab)) cargoMachine=prefab;
                if(CampaignRules.Heavy(prefab)) cargoDear=Mathf.Max(cargoDear,CampaignRules.Worth(prefab,mended));
                int gain=Gain(prefab,mended);
                if(gain>0) cargoMends++;
                if(gain>best) { best=gain; cargoBest=prefab; cargoBestState=mended; }
            }
        }
        // What can be mended changes with every machine that is bolted on.
        int machinesOn => 1+(Machine(Craft.Metal) ? 1 : 0)+(Machine(Craft.Electric) ? 2 : 0)+(Machine(Craft.Fine) ? 4 : 0);

        // What the bench of today would add to this piece. 0: nothing to be done.
        int Gain(string prefab,int mended)
        {
            if(!Machine(CampaignRules.BenchCraft(prefab))) return 0;
            CampaignRules.Unpack(mended,out int done,out _,out int cracks);
            if(prefab==CampaignRules.RadioGoods) return done is >0 and <CampaignRules.Whole ? CampaignRules.RadioPrice-CampaignRules.Raw(prefab) : 0;
            return done>=CampaignRules.Whole || cracks>1 ? 0 : CampaignRules.Full(prefab)-CampaignRules.Raw(prefab);
        }
        static bool Mended(string word)
        {
            Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out _,out _);
            return done>=CampaignRules.Whole;
        }
        int PriceOnBench()
        {
            ReadBench();
            Loaded(benchWord,out int mended);
            return benchWord.Length==0 ? 0 : Price(benchPrefab,mended);
        }

        // --- the road -------------------------------------------------------------------------------

        // Where the cart has to go next, and how far it still is. A straight line would lead him into the trees, where it crawls.
        void Lane(Vector3 at,int site,bool homeward,out Vector3 via,out float way)
        {
            Road(0);
            int lane=site;
            if(homeward || site<1 || site>=ways.Length || ways[site].Count<2)
            {
                float least=float.MaxValue;
                for(int i=1;i<ways.Length;i++)
                {
                    if(ways[i].Count<2) continue;
                    float off=Off(ways[i],at,out _,out _);
                    if(off<least-1) { least=off; lane=i; }
                }
            }
            var goal=homeward ? Home.transform.position : site>=0 && site<Grid.locations.Length ? Grid.locations[site].transform.position : at;
            via=goal;
            way=Vector3.Distance(at,goal);
            if(lane<1 || lane>=ways.Length || ways[lane].Count<2) return;
            var road=ways[lane];
            float aside=Off(road,at,out int leg,out var foot);
            // Beside the road he first goes to it.
            float ahead=aside>9 ? 0 : 38,sum=aside;
            var from=foot;
            bool found=false;
            for(int i=homeward ? leg-1 : leg;homeward ? i>=0 : i<road.Count;i+=homeward ? -1 : 1)
            {
                float step=Vector3.Distance(from,road[i]);
                if(!found && ahead<=step)
                {
                    via=Vector3.Lerp(from,road[i],step>.01f ? ahead/step : 0);
                    found=true;
                }
                ahead-=step;
                sum+=step;
                from=road[i];
            }
            way=sum+Vector3.Distance(from,goal);
            if(!found) via=goal;
        }

        // How far this point is from the road, which leg is the nearest (its end), and where on it.
        static float Off(List<Vector3> road,Vector3 at,out int leg,out Vector3 foot)
        {
            float least=float.MaxValue;
            leg=1;
            foot=road[0];
            for(int i=1;i<road.Count;i++)
            {
                Vector3 a=road[i-1],line=road[i]-a,to=at-a;
                line.y=to.y=0;
                float t=Mathf.Clamp01(Vector3.Dot(to,line)/Mathf.Max(.01f,line.sqrMagnitude)),d=(to-line*t).magnitude;
                if(d>=least) continue;
                least=d;
                leg=i;
                foot=Vector3.Lerp(a,road[i],t);
            }
            return least;
        }

        static float Pace(int boards) => Mathf.Min(3.2f,.72f*CampaignRules.CartPace(boards,true)); // nobody keeps it on the road and at full speed all the way

        // Seconds from here to the site with the cart, n pieces onto it, and home again.
        float Takes(Vector3 here,int site,int n)
        {
            bool rolls=!CartHome;
            float there=rolls ? Vector3.Distance(cartAt,Grid.locations[site].transform.position)*1.25f : Road(site);
            return Vector3.Distance(here,cartAt)/Trot+there/Pace(CargoBoards)+n*LoadTime+Road(site)/Pace(CargoBoards+n);
        }

        // The big place where he can load the most of what he can turn into money, in the light that is left. He sticks to it.
        int Trip(Vector3 here,float light,int room)
        {
            int day=clock.CurrentDay;
            if(tripDay!=day) { tripDay=day; trip=-1; }
            // On the last morning no way is short enough any more: what stands at home counts.
            if(room<1 || day>=CampaignRules.LastMorning && !game.IsDebtPaid && CartHome || CartHome && (Barred("cart") || Barred("site"))) return -1;
            if(SlipTrip(here,light,room) is var wish and >0) return trip=wish;
            bool bare=waits==0 && mendedHome==0 && CartHome;
            if(trip>0 && PiecesLeft(trip)>0 && (!CartHome || light>Takes(here,trip,CartTaken || bare || Load(trip,1)>=Dear_ ? 1 : Mathf.Min(2,PiecesLeft(trip)))+(CartTaken ? 0 : bare ? 10 : Margin))) return trip;
            int best=-1;
            float most=0;
            // With nothing at home to mend or to sell even a single piece is worth the day, and he may come home in the last light.
            float margin=bare ? 14 : Margin;
            for(int i=1;i<=Den && i<Grid.locations.Length;i++)
            {
                int left=PiecesLeft(i),n=Mathf.Min(left,room);
                if(n<1 || i==Den && (day<2 || room<3 || !Has(Craft.Metal))) continue; // nobody opens the strongbox without the drill
                while(n>0 && light<Takes(here,i,n)+margin) n--;
                // For a single piece nobody gives away half a day, unless it is a dear one.
                if(n<1 || n<Mathf.Min(bare ? 1 : 2,left) && Load(i,1)<Dear_) continue;
                // The light that is left over is good for a second way.
                float value=Load(i,n)+.6f*Mathf.Max(0,light-Takes(here,i,n)-Margin);
                // The first way is the short one, and it brings the first machine.
                if(day==1 && Rank(i)==1) value+=9000;
                if(i==Den) value*=.4f;
                if(i==SleepsAt) value*=.8f;
                if(value>most) { most=value; best=i; }
            }
            return trip=best;
        }

        // The big place at which it sleeps by day, 0: in its den or nowhere he would know of.
        internal int SleepsAt => clock.IsNight ? 0 : (int)Level(BedChoice);
        internal string SiteName(int site) => PlaceName(Grid.locations[site].kind);

        // --- the day ----------------------------------------------------------------------------------

        // The debt below most goals.
        string Debt()
        {
            int due=game.IsDebtPaid ? 0 : DueNow,cash=game.CurrentMoney;
            if(game.IsDebtPaid) return "The debt is paid. What you earn now is your own";
            if(due<=0) return Ahead;
            bool soon=VisitDay==clock.CurrentDay+1;
            // He takes what is mended for what is missing.
            if(cash<due && cash+mendedHome>=due) return soon || CollectorHere ? "What is mended covers the payment. The collector takes it" : "What is mended covers the next payment";
            string when=soon ? "He comes at dawn" : VisitDay>=CampaignRules.LastMorning ? "He comes on the last morning" : $"He comes at dawn of day {VisitDay}";
            return cash>=due ? $"${due} is in the cash box. {when}" : $"${cash} of ${due} for the collector. {when}";
        }

        Goal Day(PlayerHealth me,Vector3 here)
        {
            bool home=Fenced(here),mine=CartPuller==me.transform,friend=CartTaken && !mine;
            float left=clock.PhaseTimeRemaining; // also while the first morning stands still
            var door=Device("door",1.1f);
            if(arms) return Arms(here,home);
            if(me.CurrentHearts<me.MaxHearts && Cure(me,here,home) is {id: not null} cure) return cure;
            if(home && !mine)
            {
                var next=Yard(here,left,door);
                onFoot=next.id.StartsWith("search",System.StringComparison.Ordinal) ? clock.CurrentDay : 0;
                return next;
            }

            float walk=Vector3.Distance(here,door)/Trot;
            float toCart=Vector3.Distance(here,cartAt);
            // On the way to a place nothing makes him leave the cart behind. Once it stands there, everything may be picked up.
            if(CartHome) stood_=default;
            bool rolls=!CartHome && !friend && toCart<70 && trip>0 && (stood_-cartAt).sqrMagnitude>45*45;
            if(!rolls && machine_ && !Fenced(machine_.transform.position) && !CampaignRules.Heavy(machine_.Prefab) && free>0 && left>walk+40)
            {
                found=machine_;
                return new("gather",$"Take {Named(machine_.Prefab)}. It fits a pocket",HudIcon.Tools,machine_.transform.position+Vector3.up*.3f,Teaches(machine_.Prefab));
            }
            if(!rolls && can_ && free>0 && !canHeld && left>walk+40 && (can_.transform.position-here).sqrMagnitude<30*30)
            {
                found=can_;
                return new("gather","Take the fuel can",HudIcon.Can,can_.transform.position+Vector3.up*.3f,"The fence drinks fuel every night");
            }
            if(mine || !CartHome && !friend && toCart<70) return Rolling(here,left,mine,toCart);
            if(left<Mathf.Max(45,walk+30)) return new("home","Get back to the cabin before dark",HudIcon.House,door,"The wolf comes out at night",0,0,left<walk+14);
            if(friend) return Beside(here,toCart);
            if(!CartHome)
            {
                // It stands somewhere in the forest, and only he can bring it back.
                Lane(cartAt,-1,true,out _,out float back);
                if(left>toCart/Trot+back/Pace(CargoBoards)+30)
                    return new("cart/back","The cart is still out there. Fetch it",HudIcon.Pack,cartAt+Vector3.up,CargoBoards>0 ? "What stands on it is gone by morning" : "Without it nothing heavy comes home");
            }
            if(Lost(here) is {id: not null} lost) return lost;
            if(SlipErrand(here,left) is {id: not null} errand) return errand;
            // Sent out on foot he goes on until he has what he was sent for.
            if(CartHome && !(onFoot==clock.CurrentDay && (starved && left>Forenoon || fuelLack>Spare) && free>0) && Trip(here,left,CartBoards-CargoBoards) is var site and >0) return Out(site);
            if(free==0) return new("home/full","Your pockets are full. Bring it home",HudIcon.Pack,Device("sale",1),Debt());
            return Small(here,left,door) ?? new("home","Get back to the cabin",HudIcon.House,door,"There is work at the bench");
        }

        Goal Out(int site) => new("cart",clock.CurrentDay==1 && !On(FirstMend) && site!=slipSite ? "Take the cart. What pays is heavy" : $"Take the cart to {The(site)}",HudIcon.Pack,cartAt+Vector3.up,
            clock.CurrentDay==1 && !On(FirstMend) && site!=slipSite ? $"{Capital(The(site))} has heavy cargo. Hold RMB over it to inspect" : Why(site));

        string Why(int site) => site==slipSite && Promised!=CampaignRules.Want.None ? SlipWhy : site==SleepsAt && clock.CurrentDay<3 ? "It sleeps there today. Crouch, and don't run" : site==SleepsAt ? "It sleeps where the most is left. Watch the ravens" : site==Den ? SleepsAt>0 ? "It sleeps elsewhere. Mind the traps in the grass" : "It sleeps there. Crouch, and don't run" :
            PiecesLeft(site) is var n && n==1 ? "One heavy piece is still there" : $"{n} heavy pieces are still there";
        string The(int site) => "the "+(Grid.locations[site].kind==Kind.Danger ? "den" : SiteName(site));
        static string Capital(string s) => s.Length==0 ? s : char.ToUpperInvariant(s[0])+s.Substring(1);
        static string Teaches(string machine) => CampaignRules.MachineFor(machine) switch
        {
            Craft.Metal => "On the bench it mends generators, pumps and tool chests",
            Craft.Electric => "On the bench it mends televisions, stoves and projectors",
            _ => "On the bench it mends clocks, cash registers and busts"
        };

        // He holds it, or it stands beside him.
        Goal Rolling(Vector3 here,float left,bool mine,float toCart)
        {
            if(Trouble(mine) is {id: not null} risk) return risk;
            int room=CartBoards-CargoBoards,day=clock.CurrentDay;
            Lane(cartAt,-1,true,out var bend,out float back);
            float way_=back/Pace(CargoBoards)+toCart/Trot;
            if(left<way_+Margin) turned=day;
            bool late=turned==day;
            int site=late ? -1 : Trip(here,left,room);
            var thing=late ? null : site>0 && SiteAt(cartAt)!=site && Roadside() is LootItem beside && beside ? beside : Piece(site,room);
            // What is left there does not fit on the boards any more.
            if(site>0 && !thing && SiteAt(cartAt)==site) site=-1;
            // As long as he holds the shafts he brings it closer: arms are slower than wheels.
            // Ten metres are near enough, more when something is in the way and the wheels come no closer.
            if(thing)
            {
                float gap=Vector3.Distance(thing.transform.position,cartAt);
                bool there=SiteAt(cartAt)==site || site<=0;
                if(thing!=nearing) { nearing=thing; closest_=gap; closerAt=Time.time; }
                if(gap<closest_-.5f) { closest_=gap; closerAt=Time.time; }
                bool near=thing==toLoad_ ? gap<50 : gap<10 || !there && gap<18 || gap<(mine ? 24 : 50) && (Time.time-closerAt>4 || !mine && (stood_-cartAt).sqrMagnitude<25*25);
                if(near) { toLoad_=thing; stood_=cartAt; }
                else thing=null;
            }
            arrived=site>0 && thing;
            if(!late && SlipHere(here) is {id: not null} slip) return slip;
            if(!mine && !late && Lost(here) is {id: not null} lost) return lost;
            // Three pieces and no parts for them: what the place has in its crates is worth more than a fourth.
            if(thing && !late && lack>0 && free>0 && waits+cargoMends>=(Parts+pocketParts<2 ? 1 : 3) && Parts+pocketParts<2*(waits+cargoMends) && SiteAt(cartAt)==site && left>way_+Margin+40 && Chest_(here) is WorldDevice chest && chest)
                return new("crate","You need parts. Open the crate",HudIcon.Search,chest.transform.position+Vector3.up*.7f,Lacks());
            if(thing)
            {
                bool first=CargoBoards==0 && day==1 && !On(FirstMend),machine=Wanted(thing.Prefab);
                string what=machine ? $"{Capital(Named(thing.Prefab))} goes home first" : first ? "Too heavy for a pocket. The cart takes six" : $"Load {Named(thing.Prefab)}";
                return new("load",first && machine ? "Load the drill press first" : what,HudIcon.Pack,thing.transform.position+Vector3.up*.5f,
                    machine ? Teaches(thing.Prefab) : Fixes(thing.Prefab),CargoBoards,CartBoards);
            }
            // Without parts all this stays scrap. The crates of the place hold them, and so does what stands beside the road. But on the way
            // out every stop costs the time for a piece, and the piece is worth more.
            float spare=site>0 ? left-Takes(here,site,Mathf.Min(room,PiecesLeft(site)))-Margin-40 : left-way_-Margin-25;
            if(!late && (lack>0 || fuelLack>0) && free>0 && spare>(stops_ ? 0 : 20))
            {
                if(lack>0 && Chest_(here) is WorldDevice crate && crate) return new("crate","You need parts. Open the crate",HudIcon.Search,crate.transform.position+Vector3.up*.7f,Lacks());
                int spot=Beside(cartAt);
                stops_=spot>=0;
                if(spot>=0) return new("search/"+spot,(Spots[spot].kind==SpotKind.Fuel ? "You need fuel. Search " : "You need parts. Search ")+WorldSpots.The(Spots[spot].kind),HudIcon.Search,Spots[spot].at+Vector3.up*1.4f,
                    Spots[spot].kind==SpotKind.Fuel ? "The fence drinks fuel every night" : Lacks());
            }
            else stops_=false;
            if(site>0)
            {
                // With a thing in the hand E lays it on the boards, and these are for what is heavy.
                bool small=CargoBoards<CartBoards && PlayerInventory.LocalInventory is var bag && bag && bag.SelectedItem;
                if(!mine) return new("cart/back","Take the cart again",HudIcon.Pack,cartAt+Vector3.up,small ? "Empty your hand first. The boards are for what is heavy" : $"It goes to {The(site)}");
                Lane(cartAt,site,false,out var bow,out float way);
                // On the grounds of the place the mark leads to the next piece itself.
                var piece=SiteAt(cartAt)==site ? Piece(site,room) : null;
                Vector3? via=bow+Vector3.up*1.2f;
                if(piece) { via=null; way=0; }
                return new("site/"+site,$"Bring the cart to {The(site)}",HudIcon.Pack,(piece ? piece.transform.position : Grid.locations[site].transform.position)+Vector3.up*1.4f,
                    "Stay on the road. Between the trees it crawls",CargoBoards,CartBoards,false,via,way);
            }
            if(!mine) return new("cart/back","Take the cart again",HudIcon.Pack,cartAt+Vector3.up,late ? "The light is going" : "It goes home now",0,0,late);
            if(Fenced(cartAt)) return new("park","Let go of the cart",HudIcon.Pack,cartAt+Vector3.up,"E. It stands well here");
            return new("cart/home","Bring the cart home",HudIcon.Pack,Device("door",1.1f),late ? "The light is going, and it is slow with a load" : room<1 ? "It is full" : "There is nothing left for it here",
                CargoBoards,CartBoards,left<back/Pace(CargoBoards)+12,bend+Vector3.up*1.2f,back);
        }

        LootItem setDown_;              // what he has put down in the cabin as well as the room allowed
        float setAt;
        LootItem nearing,toLoad_;       // the piece the cart is on its way to, and the last one he was told to load
        float closest_,closerAt;
        Vector3 stood_;                // where the cart stood when he was told to load

        // A heavy piece beside the road, on the way to somewhere else.
        LootItem Roadside()
        {
            LootItem best=null;
            float least=18*18;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled || !CampaignRules.Heavy(item.Prefab) || CampaignRules.Boards(item.Prefab)>CartBoards-CargoBoards) continue;
                if(CampaignRules.CraftOf(item.Prefab)==Craft.None || CampaignRules.WorkState(item.mended)>=8192*2) continue;
                var at=item.transform.position;
                float d=(at-cartAt).sqrMagnitude;
                if(d<least && !Fenced(at)) { least=d; best=item; }
            }
            return best;
        }

        // A friend pulls it.
        Goal Beside(Vector3 here,float toCart)
        {
            if(Trouble(false) is {id: not null} risk) return risk;
            string who=CartPuller ? NameOf(CartPuller.gameObject) : "your friend";
            return new("push",$"Go with the cart. {who} pulls it",HudIcon.Pack,cartAt+Vector3.up,toCart>12 ? "Two load faster than one" : "Push from behind, and it rolls faster");
        }

        // Something heavy in both hands: only the next few steps count.
        Goal Arms(Vector3 here,bool home)
        {
            string prefab=arms.Prefab;
            if(home && Indoors(here)) { setDown_=arms; setAt=Time.time; }
            var craft=CampaignRules.MachineFor(prefab);
            Vector3 bench=Device("sale",1);
            if(home && craft!=Craft.None && !Machine(craft))
            {
                aimCraft=craft;
                return Parts>=CampaignRules.MachineParts ? new("bolt",$"Bolt {Named(prefab)} to the bench",HudIcon.Hammer,bench,$"It takes {CampaignRules.MachineParts} parts. {Teaches(prefab)}") :
                    new("lay","Put it down beside the bench. G",HudIcon.Hammer,bench,$"It takes {CampaignRules.MachineParts} parts, and you have {Parts}");
            }
            if(home && SlipWants(prefab,arms.mended)) return new("lay",Indoors(here) ? "Put it down here. G" : "Bring it into the cabin and put it down",HudIcon.House,Floor_,SlipWhy);
            ReadBench();
            Loaded(benchWord,out int lies);
            bool opens=Gain(prefab,arms.mended)>0,empty=benchWord.Length==0;
            // Only what is mended goes into the van, unless the payment asks for more.
            bool sells=VanFits(prefab) && (pressed || Mended(prefab+"|"+arms.mended) || CampaignRules.CraftOf(prefab)==Craft.None);
            // The goal says what the prompt at the bench offers. What nobody can work on makes room for the next piece.
            // What is mended on the bench is sold from there first. Otherwise the two would change places for ever.
            bool waits_=VanFits(benchPrefab ?? "") && Mended(benchWord);
            bool swaps=sells && Mended(prefab+"|"+arms.mended) && !SlipOnBench && !clock.IsNight;
            if(home && !Barred("lay") && (empty || swaps || opens && !waits_ && Gain(benchPrefab,lies)==0 && !SlipOnBench)) return new("lay",$"Lay {Named(prefab)} on the bench",HudIcon.Hammer,bench,
                opens ? Fixes(prefab) : sells ? $"The van takes it today: ${Price(prefab,arms.mended)}" : Mended(prefab+"|"+arms.mended) ? VanRoom>0 ? VanWhy(prefab).TrimEnd('.') : "The van takes no more today" :
                    Has(CampaignRules.CraftOf(prefab)) ? "The machine for it has to be bolted on first" : "Without the machine for it nobody can mend it");
            // By day the yard is as good as the cabin, and the cart waits for its next load.
            if(home) return
                new("lay",Indoors(here) || !clock.IsNight && clock.PhaseTimeRemaining>60 ? "Put it down here. G" : "Bring it into the cabin and put it down",HudIcon.House,Floor_,!clock.IsNight && clock.PhaseTimeRemaining>60 ? "The bench is taken. Its turn comes later" : "What stands outside is the first thing it takes");
            float far=Vector3.Distance(here,cartAt);
            if(far<80 && !CartHome) return CampaignRules.Boards(prefab)<=CartBoards-CargoBoards ?
                new("load","Lay it on the cart",HudIcon.Pack,cartAt+Vector3.up,"",CargoBoards,CartBoards) :
                new("lay","The cart is full. Put it down, G",HudIcon.Pack,null,"It will still be here tomorrow");
            return Vector3.Distance(here,Home.transform.position)<90 ? new("lay","Carry it home",HudIcon.House,Device("door",1.1f),"The cart would be faster") :
                new("lay","Too far for your arms. Put it down, G",HudIcon.Pack,null,"Come back with the cart. Nobody else takes it by day");
        }

        // --- at home by day ------------------------------------------------------------------------------

        // "I bring something, I get money": the first thing that is sold comes before the machine and before the first piece.
        // Who found nothing small on the way has the tools beside the porch.
        Goal? FirstMoney(Vector3 bench)
        {
            if(On(FirstSale) || Barred("sell")) return null;
            if(clock.CurrentDay==1 && Level(LampDecision)==2 && !Barred("parts") &&
                PlayerInventory.LocalInventory is PlayerInventory bag && bag && Is(bag.SelectedItem,LampGood))
                return new("parts","Take the lamp to the workbench",HudIcon.Hammer,bench,
                    "Press R for a part, or E to sell it");
            // Two parts make a hundred dollars out of twenty. So only the last of his things is sold, and what is metal on top of that becomes parts.
            if(worth>0 && !Barred("parts") && ForParts(true) is LootItem junk && junk && Worth(junk)<worth)
                return new("parts",$"Take {Named(junk.Prefab)} apart for parts",HudIcon.Hammer,bench,"Hold it and press R at the bench. The rest is sold");
            if(worth>0) return new("sell/first",$"Sell what you carry: ${worth}",HudIcon.Coin,bench,benchWord.Length>0 ? "Take it in your hand and press E at the bench" : Debt());
            if(free<1 || Barred("gather") || CargoBoards==0 && waits==0 && !machine_ || Fallen(Home.transform.position) is not {} thing || Worth(thing)<=0 || Kept(thing)) return null;
            found=thing;
            return new("gather",$"Take {Named(thing.Prefab)}. The bench pays ${Worth(thing)}",HudIcon.Coin,thing.transform.position+Vector3.up*.3f,Debt());
        }

        // He is asked once a day to stop the generator, and again whenever he leaves with the cart while pieces wait: a whole way burns most of a tank.
        int offDay_;
        Goal Off() => new("power/off","Stop the generator",HudIcon.Can,scenery.GeneratorPosition,"By day it burns fuel for nothing");
        bool Stops_ => On(Power) && (offDay_!=clock.CurrentDay || aim.id=="power/off");

        Goal Yard(Vector3 here,float left,Vector3 door)
        {
            int day=clock.CurrentDay,cash=game.CurrentMoney,due=game.IsDebtPaid ? 0 : DueNow;
            Vector3 bench=Device("sale",1),table=Device("pay",.9f);
            bool lesson=day==1 && !On(FirstMend),taken=BenchTaken(here);
            if(left<40) return Evening(here,door);
            // The dark must never find the tank empty.
            if(left<Late_ && !lesson && Whole_ && (Low_ && (canHeld || Can()) || Level(Fuel)<TonightNeeds+Eve && Buys)) return Engine(here,false);
            if(FirstMoney(bench) is {} coins) return coins;
            if(Broke(bench,door) is {id: not null} mend) return mend;
            // With the parts for it at once. To look for them he goes later, when what is mended has been sold.
            var bolts=Bolts(bench);
            bool parted=bolts is {} b && !b.id.StartsWith("search",System.StringComparison.Ordinal);
            if(parted) return bolts.Value;
            if(day==1 && !lesson && Whole_ && Buys) return Engine(here,false);
            // The first piece is mended on the first day, the clock stands still for it. Later the light belongs to the forest.
            if((lesson || day==1 && benchDone>=CampaignRules.Whole) && Work(here,true) is {id: not null} first) return first;
            // What has been begun is finished first, and what is finished leaves the bench. Then come the small things out of his pockets.
            if(!lesson && !pressed && benchDone is >0 and <CampaignRules.Whole && Work(here,false) is {id: "mend" or "power"} begun) return begun;
            if(!taken && benchDone>=CampaignRules.Whole && Sells(bench) is {id: "sell/bench"} done) return done;
            if(worth>0 && !Barred("sell") && !Barred("parts")) return Pocketed(bench);
            if(!taken && Sells(bench) is {id: not null} sale) return sale;
            // First the can, when what is mended at home covers the rest of the payment. Else he has paid and sits in the dark.
            if(due>0 && VisitDay==day+1 && Whole_ && fuelLack>Spare && cash>=due && cash<due+Price(canWare) && Orders() && cash+mendedHome-Price(canWare)>=due) return Engine(here,false);
            // Paid too early he has not even the seventy dollars left. Until the evening there is time to earn them.
            bool keeps=Whole_ && fuelLack>Spare && left>Late_ && canWare>=0 && Sold(canWare) && cash<due+Price(canWare);
            if(due>0 && cash>=due && !keeps && (VisitDay==day+1 || cash>=due+200))
                return new("pay",$"Put ${due} on the table in the cabin",HudIcon.Coin,table,VisitDay==day+1 ? "The collector takes it at dawn" : $"The collector takes it at dawn of day {VisitDay}",due,due);
            if(SlipErrand(here,left) is {id: not null} errand) return errand;
            // Only whoever is about to go stops it.
            Goal Leaves(Goal next) => Stops_ && left>90 && !taken && !LastHour ? Off() : next;
            // A can he has goes into the tank. He buys one only when the light is nearly gone and nothing else has turned up.
            if(Whole_ && Level(Fuel)<Mathf.Min(TonightNeeds,Pours) && (canHeld || Can())) return Engine(here,false);
            if(taken && CartHome && !CartTaken && CargoBoards>0) return new("fetch/cart",cargoBest!=null ? $"Carry {Named(cargoBest)} in" : "Carry in what is on the cart",HudIcon.House,cartAt+Vector3.up,"R takes a thing off the cart");
            int room=CartBoards-CargoBoards,site=!scenery.Cart || CartTaken ? -1 : Trip(here,left,Mathf.Max(room,1));
            // The radio has one can a day. On foot he looks for more only when no way with the cart is left: with it he finds fuel on the road.
            if(site<=0 && Whole_ && Dry && Small(here,left,door) is {} drums && target>=0 && Spots[target].kind==SpotKind.Fuel) return Leaves(drums);
            // Enough waits at home to be mended. More of it brings nothing without parts.
            bool full=starved && waits>=4,rather=starved && (left>Forenoon || full);
            var small=rather || site<=0 ? Small(here,left,door) : null;
            // Farther away he looks on the road, with the cart.
            if(rather && small is {} parts && (site<=0 || full || target>=0 && (Spots[target].at-here).sqrMagnitude<140*140)) return Leaves(parts);
            // Two at home: one stays with the bench as long as there is work for it, the other one takes the cart. There is only one of those, too.
            bool two=PlayerHealth.AllPlayers.Count>1;
            if(site>0 && two && !taken && AnyMate() && Work(here,false) is {id: not null} stays) return stays;
            if(site>0 && two && Theirs(cartAt,here)) return Small(here,left,door) is {} near_ ? Leaves(near_) :
                new("push",$"Go with the cart to {The(site)}",HudIcon.Pack,cartAt+Vector3.up,"Two load faster than one");
            if(site>0)
            {
                if(room<Mathf.Min(3,PiecesLeft(site))) return new("fetch/cart","Clear the cart for the next load",HudIcon.Pack,cartAt+Vector3.up,"R takes a thing off",CargoBoards,CartBoards);
                return waits>0 && On(Power) && left>90 && !taken && !LastHour ? Off() : Leaves(Out(site));
            }
            if(CartTaken && !CartHome) return Beside(here,99);
            if(lack>0 && (starved || waits==0) && small is {} more) return Leaves(more);
            if(Whole_ && Buys) return Engine(here,false);
            if(Work(here,false) is {id: not null} job) return job;
            if(taken && Working) return new("steady","Help at the bench. E",HudIcon.Hammer,bench,"Hold the piece still, and his hand is surer");
            return small is {} last ? Leaves(last) : Evening(here,door);
        }
        const float Pours=40;       // above that a can loses too much of itself, and the evening is time enough
        const float Forenoon=300;   // later in the day the cart comes before the parts
        const float Late_=130;       // seconds before dark: from here on the fuel comes before everything else
        const float Spare=12;       // so much may be missing for the night without costing him seventy dollars

        // What the night has broken, as long as the tin has parts for it.
        Goal? Broke(Vector3 bench,Vector3 door)
        {
            if(On(Line) && !On(Hostage) && Parts>=LineParts) return new("line","Mend the fuel line",HudIcon.Hammer,scenery.GeneratorPosition,(LineParts==1 ? "Hold E, one part." : $"Hold E, {LineParts} parts.")+" Without it the generator won't start");
            for(int i=0;i<scenery.Gates.Count && i<gateIds.Length;i++)
                if(On(gateIds[i]) && Parts>0) return new("gate",$"Mend the {GateName(i)}",HudIcon.Hammer,GateSpot(i),"Hold E, one part. An open gate is no fence");
            if(Broken && Parts>0) return new("fix","Mend the cabin door",HudIcon.Hammer,door,"Hold E, one part");
            if(On(Wrecked) && Parts>=CampaignRules.MendBench.parts) return new("fix/bench","Set the bench right",HudIcon.Hammer,bench,$"Hold E, {CampaignRules.MendBench.parts} parts. The machines are still in place");
            return null;
        }

        // Only by daylight, and only as long as the van has room.
        Goal? Sells(Vector3 bench)
        {
            if(VanRoom<1 || Barred("sell")) return null;
            ReadBench();
            Loaded(benchWord,out int mended);
            int price=PriceOnBench();
            if(price>0 && VanFits(benchPrefab) && !SlipOnBench && (pressed || Gain(benchPrefab,mended)==0 && (benchDone>=CampaignRules.Whole || CampaignRules.CraftOf(benchPrefab)==Craft.None)))
                return new("sell/bench",$"Sell {Named(benchPrefab)}: ${price}",HudIcon.Coin,bench,benchDone>=CampaignRules.Whole ? "R at the bench" :
                    Gain(benchPrefab,mended)>0 ? $"R at the bench. The collector wants ${DueNow} at dawn" : CampaignRules.CraftOf(benchPrefab)!=Craft.None ? "R at the bench. Without the machine for it nobody can mend it" : "R at the bench");
            // What is unfinished on the bench changes places with it: the van comes by day, and the night is long enough for the rest.
            if(ready_ && !On(Wrecked) && !SlipOnBench && !Barred("fetch") && !Barred("lay")) return new("fetch",$"Carry {Named(ready_.Prefab)} to the bench and sell it",HudIcon.Coin,ready_.transform.position+Vector3.up*.5f,"The van is here by day only, and it has room");
            return null;
        }

        // A machine is worth more than anything else: it is what makes the pieces pay.
        Goal? Bolts(Vector3 bench)
        {
            if(Barred("bolt") || Barred("fetch")) return null;
            string prefab=null;
            bool pocket=tools>=0;
            if(pocket) prefab=PlayerInventory.LocalInventory.GetSlot(tools).Prefab;
            else if(cargoMachine!=null && CartHome) prefab=cargoMachine;
            else if(machine_ && Fenced(machine_.transform.position)) prefab=machine_.Prefab;
            if(prefab==null) return null;
            if(Parts<CampaignRules.MachineParts) return Scarce(CampaignRules.MachineParts,bench);
            aimCraft=CampaignRules.MachineFor(prefab);
            if(pocket) return new("bolt",$"Bolt {Named(prefab)} to the bench",HudIcon.Hammer,bench,$"Take it in your hand. It takes {CampaignRules.MachineParts} parts");
            if(cargoMachine!=null && CartHome) return new("fetch",$"Take {Named(prefab)} off the cart. R",HudIcon.Tools,cartAt+Vector3.up,"It belongs on the bench");
            return new("fetch",$"Carry {Named(prefab)} to the bench",HudIcon.Tools,machine_.transform.position+Vector3.up*.4f,Teaches(prefab));
        }

        // Parts are missing: what he has in his pockets is taken apart, or the nearest place is searched. Null: neither is possible.
        Goal? Scarce(int need,Vector3 bench)
        {
            string more=Parts==1 ? $"This takes {need}, and you have one" : $"This takes {need}, and you have {(Parts==0 ? "none" : Parts.ToString())}";
            if(ForParts(false) is LootItem junk && junk)
                return new("parts",$"Take {Named(junk.Prefab)} apart for parts",HudIcon.Hammer,bench,$"Hold it and press R at the bench. {more}");
            if(clock.IsNight || Barred("search")) return null;
            int spot=NextSpot(Home.transform.position,true);
            if(spot<0 || Spots[spot].kind==SpotKind.Fuel || clock.PhaseTimeRemaining<Vector3.Distance(Home.transform.position,Spots[spot].at)/2.3f+45) return null;
            return new("search/"+spot,"You need parts. Search "+WorldSpots.The(Spots[spot].kind),HudIcon.Search,Spots[spot].at+Vector3.up*1.4f,more);
        }

        Goal Pocketed(Vector3 bench)
        {
            // Old tools bring fifteen dollars, or two parts, and a part turns twenty dollars into a hundred and more.
            if((lack+PocketParts>0 || clock.CurrentDay<CampaignRules.Nights) && ForParts(true) is LootItem junk && junk)
                return new("parts",$"Take {Named(junk.Prefab)} apart for parts",HudIcon.Hammer,bench,"Hold it and press R at the bench. Gates, doors and machines all need parts");
            return new("sell",$"Sell what you carry: ${worth}",HudIcon.Coin,bench,benchWord.Length>0 ? "Take it in your hand and press E at the bench" : Debt());
        }

        // The bench. Null: there is nothing to do at it, or no way to do it.
        Goal? Work(Vector3 here,bool lesson)
        {
            Vector3 bench=Device("sale",1);
            if(BenchTaken(here)) return null;
            ReadBench();
            if(On(Wrecked) || Barred("mend") || Barred("fetch") || Barred("lay") || !lesson && Thirsty(benchDone is >0 and <CampaignRules.Whole)) return null;
            // What was promised lies there until he comes, or until the next piece needs the bench.
            if(benchWord.Length>0 && !SlipOnBench)
            {
                Loaded(benchWord,out int mended);
                bool idle=Gain(benchPrefab,mended)==0;
                if(idle && Sells(bench) is {id: not null} sale) return sale;
                if(!idle)
                {
                int parts=CampaignRules.PartsFor(benchPrefab);
                var fault=CampaignRules.Fault(mended);
                bool fits=benchDone==0 && fault!=CampaignRules.Spare.None && StockOf(fault)>0;
                if(benchDone==0 && Parts<parts && !fits) return Scarce(parts,bench);
                if(!Powered) return CanStart ? Engine(here,false) : null;
                bool box=benchPrefab==CampaignRules.Strongbox;
                return new("mend",box ? $"Drill the strongbox open: ${Price(benchPrefab,mended)} now, ${Price(benchPrefab,CampaignRules.Whole)} open" :
                    $"Mend {Named(benchPrefab)}: ${Price(benchPrefab,mended)} now, ${Price(benchPrefab,CampaignRules.Whole)} mended",HudIcon.Hammer,bench,
                    fits ? $"Empty your hands. X fits the {CampaignRules.PartName(fault)} and saves you the longest steps" :
                    clock.IsNight ? "E at the bench. It hears loud work and every slip" : "E at the bench. Clean work brings more");
                }
            }
            if(!CanStart && !Powered) return null;
            string next=yard_ ? yard_.Prefab : CartHome ? cargoBest : null;
            if(next==null) return null;
            int condition=yard_ ? yard_.mended : cargoBestState;
            CampaignRules.Unpack(condition,out int progress,out _,out _);
            var needed=CampaignRules.Fault(condition);
            if(progress==0 && Parts<CampaignRules.PartsFor(next) && (needed==CampaignRules.Spare.None || StockOf(needed)==0))
                return Scarce(CampaignRules.PartsFor(next),bench);
            if(yard_) return new("fetch",$"Carry {Named(yard_.Prefab)} to the bench",HudIcon.Hammer,yard_.transform.position+Vector3.up*.5f,Fixes(yard_.Prefab));
            return new("fetch",lesson ? $"Take {Named(next)} off the cart. R" : "Take the next piece off the cart. R",HudIcon.Hammer,cartAt+Vector3.up,Fixes(next));
        }
        string Fixes(string prefab) => $"${Price(prefab,0)} as it is, ${Price(prefab,CampaignRules.Whole)} mended";

        bool Whole_ => !On(Hostage) && !On(Line);      // the generator is there, and nothing is cut
        bool CanStart => Whole_ && (Level(Fuel)>0 || canHeld || Can() || Orders());
        // The money for a can, and the radio still has one today.
        // Fuel for tonight comes before the next piece of work. Only a payment that it would break comes before the fuel.
        // What the evening and the bench still take out of the tank before the night is over. Else it is short from dusk on, when the way out is dark.
        float Eve => clock.IsNight || clock.PhaseTimeRemaining>Late_ ? 0 : (On(Power) ? clock.PhaseTimeRemaining*CampaignRules.FuelPerSecond : 0)+(waits>0 || benchWord.Length>0 ? 14 : 0);
        // More than the radio can bring him today. Somebody without the seventy dollars has only the drums.
        bool stops_;  // he is stopping at something beside the road: the seconds that run meanwhile do not call him back
        bool Dry => fuelLack>(Orders() ? CampaignRules.CanisterFuel+30 : Spare); // no night drinks all it is said to need, and the drums cost him the way with the cart
        // A can fills three quarters of the tank. When it is nearly full it takes nothing, and the can waits until there is room.
        bool Low_ => Level(Fuel)<Mathf.Min(TonightNeeds+Eve,CampaignRules.TankSize-(clock.IsNight ? 55 : 30));
        bool short_;
        bool Buys
        {
            get
            {
                // Once said it stays said: the need of the night runs down while he is about it.
                short_=fuelLack+Eve>(short_ ? -6 : 3);
                if(!short_ || !Orders() || clock.IsNight && clock.PhaseTimeRemaining<60) return false;
                int due=game.IsDebtPaid || VisitDay!=clock.CurrentDay+1 ? 0 : DueNow,have=game.CurrentMoney+mendedHome;
                return due==0 || have<due || have-Price(canWare)>=due;
            }
        }
        // Before dawn a can would come too late to be poured.
        bool Orders() => !(clock.IsNight && clock.PhaseTimeRemaining<30) && canWare>=0 && Sold(canWare) && game.CurrentMoney>=Price(canWare);

        // The bench would drink what the fence needs. By day the work can wait for the night, by night it stops before the tank is empty.
        bool Thirsty(bool begun)
        {
            if(!Whole_ || pressed) return false;
            float left=clock.PhaseTimeRemaining,spare=Level(Fuel)+(canHeld || Can() ? CampaignRules.CanisterFuel : 0);
            if(clock.IsNight)
            {
                // What the wolf takes from the fence comes on top of the hours. A piece that saves the payment of this dawn is worth the dark.
                if(!game.IsDebtPaid && VisitDay==clock.CurrentDay+1)
                {
                    int have=game.CurrentMoney+mendedHome,brings=benchWord.Length>0 ? CampaignRules.Full(benchPrefab) : yard_ ? CampaignRules.Full(yard_.Prefab) : 0;
                    if(have<DueNow && have+CampaignRules.Pledged(brings)>=DueNow) return false;
                }
                float hours=left*CampaignRules.FuelPerSecond,wolf=On(GoneTonight) ? 0 : .6f*Mathf.Max(0,TonightNeeds-hours);
                return spare<hours+wolf+(begun ? 4 : 14) && spare>0;
            }
            if(left<30 || VisitDay==clock.CurrentDay+1 && !game.IsDebtPaid && game.CurrentMoney+mendedHome<DueNow && fuelLack+14<(Orders() ? CampaignRules.CanisterFuel : 0)+.4f*TonightNeeds) return false;
            return fuelLack+(begun ? 0 : 14)>(Orders() ? CampaignRules.CanisterFuel : 0)+Spare;
        }

        // The last minute of the day, and what he does when nothing is worth the way any more.
        Goal Evening(Vector3 here,Vector3 door)
        {
            float left=clock.PhaseTimeRemaining;
            bool low=Whole_ && Low_;
            if(low && (canHeld || Can())) return Engine(here,left<35);
            if(Whole_ && !Powered && left<30 && CanStart) return Engine(here,true);
            if(Whole_ && Buys) return Engine(here,false);
            if(Stops_ && left>60 && (waits==0 || Thirsty(true))) return new("power/off","Stop the generator",HudIcon.Can,scenery.GeneratorPosition,"By day it burns fuel for nothing");
            // What he has begun he finishes. The wolf takes the best thing, and that is no broken one.
            if(benchWord.Length>0 && (left>=12 || benchDone>0) && Work(here,false) is {id: "mend"} begun) return begun;
            if(left>=12 && Parts>=CampaignRules.MachineParts && Bolts(Device("sale",1)) is {id: "bolt" or "fetch"} bolt) return bolt;
            if(Shelter(here,door,true) is {id: not null} dear) return dear;
            if(left>=12 && Work(here,false) is {id: not null} job) return job;
            if(Shelter(here,door,false) is {id: not null} save) return save;
            if(Late(here,door)) return Holds(door,false);
            if(left<30 && Ajar) return new("door",Indoors(here) ? "Shut the door. It gets dark" : "Go in and shut the door. It gets dark",HudIcon.House,door,"The wolf comes out at night");
            return new("evening","Get ready for the night",HudIcon.Moon,null,On(Hostage) ? "No generator: no fence and no bench tonight" :
                Whole_ && Level(Fuel)<TonightNeeds ? $"The fence needs {TonightNeeds} fuel tonight. The tank holds {Mathf.CeilToInt(Level(Fuel))}"+(canHeld || Can() ? ". Keep the can for the night" : "") : "The tank holds enough for tonight");
        }

        // What stands in the yard is taken without a sound. Behind the door it costs the wolf twenty seconds. Dear: only what is mended.
        Goal? Shelter(Vector3 here,Vector3 door,bool dear)
        {
            const int much=100;
            if(Barred("fetch") || Barred("lay")) return null;
            if(open_ && (!dear || CampaignRules.Worth(open_.Prefab,open_.mended)>=much))
                return new("fetch",$"Carry {Named(open_.Prefab)} into the cabin",HudIcon.House,open_.transform.position+Vector3.up*.5f,"What stands outside is the first thing it takes");
            if(CartHome && cargoDear>=(dear ? much : 1) && !CartTaken) return new("fetch/cart","Bring what is on the cart inside",HudIcon.House,cartAt+Vector3.up,"R takes a thing off. What stands outside is the first thing it takes",0,0);
            return null;
        }

        // --- small things -------------------------------------------------------------------------------

        // A place he can reach, search and come back from. Null: there is none.
        Goal? Small(Vector3 here,float left,Vector3 door)
        {
            // Too little fuel for the fence costs more than a piece that waits another day.
            if(Barred("search")) return null;
            int spot=NextSpot(here,lack>0 && !Dry,Dry && Whole_ && !clock.IsNight);
            if(spot<0) return null;
            var s=Spots[spot];
            if(left<(Vector3.Distance(here,s.at)+Vector3.Distance(s.at,door))/4.2f+35) return null;
            bool fuel=fuelLack>0;
            string more=lack>0 && s.kind!=SpotKind.Fuel ? Lacks() : fuel ? $"Tonight the fence needs {TonightNeeds} fuel. The tank holds {Mathf.CeilToInt(Level(Fuel))}" : Debt();
            return new("search/"+spot,(fuel && s.kind==SpotKind.Fuel ? "You need fuel. Search " : lack>0 && s.kind!=SpotKind.Fuel ? "You need parts. Search " : "Search ")+WorldSpots.The(s.kind),HudIcon.Search,s.at+Vector3.up*1.4f,more);
        }

        // Only what he can do now is a goal. The rest stands in the line of the wound.
        Goal Cure(PlayerHealth me,Vector3 here,bool home)
        {
            var inv=PlayerInventory.LocalInventory;
            if(!inv) return default;
            bool bleeds=Bleeding(me);
            string hurt=bleeds ? "Use the medkit. You are bleeding" : "Use the medkit. You have one heart left";
            for(int i=0;i<PlayerInventory.SlotCount;i++)
                if(Is(inv.GetSlot(i),"Medkit")) return new("wound",hurt,HudIcon.Medkit,null,"Take it in your hand and press the left button",0,0,clock.IsNight);
            int need=BrewNeeds(me.GetComponent<PlayerController>()),have=inv.CountUnits("forest_mushroom");
            if((home || !clock.IsNight && !CartTaken && (here-Home.transform.position).sqrMagnitude<75*75) && have>=need) return new("wound",bleeds ? "Make a brew on the stove. You are bleeding" : "Make a brew on the stove. You have one heart left",HudIcon.Bite,Device("stove",.8f),bleeds ? "As long as you bleed it can smell you" : "It gives back a heart",0,0,clock.IsNight);
            if(!clock.IsNight && !On(Key(Kind.Settlement,"cooked")) && devices.TryGetValue(Key(Kind.Settlement,"kitchen"),out var pot) && (pot.transform.position-here).sqrMagnitude<60*60)
                return new("wound/eat","Eat something here. It gives back a heart",HudIcon.Bite,pot.transform.position+Vector3.up*.8f,bleeds ? "It stops the bleeding, too" : "You have one heart left");
            // What costs nothing comes first, as long as nobody bleeds: a place where he can eat lies on his way, or mushrooms stand around the cabin.
            if(!clock.IsNight && clock.PhaseTimeRemaining>90 && !CartTaken && (home || (here-Home.transform.position).sqrMagnitude<75*75))
            {
                LootItem cap=null;
                int caps=0;
                float close=float.MaxValue;
                foreach(var item in LootItem.All)
                {
                    if(!item || item.IsInInventory || !item.isActiveAndEnabled || !Is(item,"ForestMushroom") || (item.transform.position-Home.transform.position).sqrMagnitude>60*60) continue;
                    caps+=item.StackCount;
                    float d=(item.transform.position-here).sqrMagnitude;
                    if(d<close) { close=d; cap=item; }
                }
                if(cap && have+caps>=need && (free>0 || have>0)) return new("wound/pick","Pick mushrooms for a brew",HudIcon.Bite,cap.transform.position+Vector3.up*.3f,$"{have} of {need}. A brew gives back a heart");
            }
            if(!home) return default;
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && item.isActiveAndEnabled && Is(item,"Medkit") && Fenced(item.transform.position) && free>0)
                    return new("wound/box","Pick up the medkit by the crate",HudIcon.Medkit,item.transform.position+Vector3.up*.3f,bleeds ? "You are bleeding" : "You have one heart left");
            if(!clock.IsNight && !bleeds && trip>0 && trip<Grid.locations.Length && Grid.locations[trip].kind==Kind.Settlement && !On(Key(Kind.Settlement,"cooked"))) return default;
            // Dying costs more than a medkit. But the fence comes first, and the payment of tomorrow.
            int spare=game.CurrentMoney-(fuelLack>Spare ? Price(canWare) : 0)-(!game.IsDebtPaid && VisitDay==clock.CurrentDay+1 ? Mathf.Max(0,DueNow-mendedHome) : 0);
            if(kitWare>=0 && Sold(kitWare) && free>0 && spare>=Price(kitWare))
                return new("wound/buy",$"Order a medkit on the radio: ${Price(kitWare)}",HudIcon.Medkit,Device("radio",.4f),bleeds ? "You are bleeding, and it can smell you" : "You have one heart left. The next bite is the last");
            return default;
        }

        // Fuel and the switch.
        Goal Engine(Vector3 here,bool hurry)
        {
            var at=scenery.GeneratorPosition;
            float tank=Level(Fuel);
            int need=TonightNeeds;
            bool night=clock.IsNight,low=Low_;
            string holds=$"Tonight the fence needs {need} fuel. The tank holds {Mathf.CeilToInt(tank)}";
            if(!night && tank>=need) holds="It is enough for the fence. The bench burns more";
            if(!night && need>CampaignRules.TankSize && canHeld && Can()) holds="Tonight needs more than a full tank. Keep the other can for the night";
            if(night) holds=$"Until dawn the fence needs {need} fuel. The tank holds {Mathf.CeilToInt(tank)}";
            if(tank>0 && !On(Power) && (hurry && (night || clock.PhaseTimeRemaining<15 || !canHeld && !Can()) || !low || !night && tank>Pours && clock.PhaseTimeRemaining>Late_ || !canHeld && !Can() && !Orders()))
                return new("power","Start the generator",HudIcon.Can,at,night || hurry ? "Without power there is no fence and no bench" : "The bench needs power",0,0,hurry);
            // Into a full tank nothing goes. What the night wants beyond it is the can that waits.
            bool room=CampaignRules.TankSize-tank>=25;
            if(canHeld && room) return new("fuel","Pour the fuel can into the generator",HudIcon.Can,at,holds,0,0,hurry && tank<=0);
            if(room && Can() is LootItem can && can) return new("can","Pick up the fuel can by the crate",HudIcon.Can,can.transform.position+Vector3.up*.4f,
                free==0 ? "Your pockets are full. Put something down first" : holds,0,0,hurry && tank<=0);
            if(Orders()) return new("dry",$"Order a fuel can on the radio: ${Price(canWare)}",HudIcon.Can,Device("radio",.4f),holds,0,0,hurry && tank<=0);
            if(!room) return new("evening","Get ready for the night",HudIcon.Moon,null,canHeld || Can() ? "The tank is full. Keep the can for the night" : "The tank is full");
            return new("dry/poor","No fuel, and no way to get more tonight",HudIcon.House,Device("door",1.1f),"Shut the door and stay in the dark",0,0,true);
        }

        // One bench, one worker: whoever works at it, else the one at home who is nearer to it. The others are sent to something else. The one
        // who has had it keeps it for a step and a half, so that the two do not change places all the time.
        bool BenchTaken(Vector3 here)
        {
            var me=PlayerHealth.LocalPlayer;
            if(PlayerHealth.AllPlayers.Count<2 || !me) return false;
            var bench=Device("sale",1);
            float mine=Vector3.Distance(here,bench);
            PlayerHealth other=null;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p==me || p.IsDead) continue;
                if(Working) { if(Worker!=Number(p)) continue; other=p; break; }
                var at=p.transform.position;
                if(Fenced(at) && Vector3.Distance(at,bench)<mine+(benchMine ?? me.netId<p.netId ? -1.5f : 1.5f)) other=p;
            }
            benchMine=!other;
            if(other) mate_=other;
            return other;
        }
        bool? benchMine;
        PlayerHealth mate_;             // the one at the bench
        bool AnyMate()
        {
            foreach(var p in PlayerHealth.AllPlayers) if(p && p!=PlayerHealth.LocalPlayer && !p.IsDead && Fenced(p.transform.position)) return true;
            return false;
        }
        // Somebody else at home with empty arms is nearer to it, and carries it in.
        bool Theirs(Vector3 at,Vector3 here)
        {
            var me=PlayerHealth.LocalPlayer;
            if(PlayerHealth.AllPlayers.Count<2 || !me) return false;
            float mine=Vector3.Distance(here,at);
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p==me || p.IsDead || Working && Worker==Number(p) || !Fenced(p.transform.position)) continue;
                if(p.TryGetComponent(out PlayerController legs) && legs.Carrying) continue;
                float his=Vector3.Distance(p.transform.position,at);
                if(his<mine-.5f || his<mine+.5f && p.netId<me.netId) return true;
            }
            return false;
        }

        Goal Holds(Vector3 door,bool hurry) =>
            new("hold",$"Hold the door for {NameOf(late.gameObject)}",HudIcon.House,door,"Shut it when everybody is in",0,0,hurry);
        // A friend on his last metres, and not in the cabin yet. Whoever is in does not shut the door in his face.
        bool Late(Vector3 here,Vector3 door)
        {
            if(!Ajar || !Indoors(here)) return false;
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p!=PlayerHealth.LocalPlayer && !p.IsDead && !Indoors(p.transform.position) && (p.transform.position-door).sqrMagnitude<45*45) { late=p; return true; }
            return false;
        }
    }
}
