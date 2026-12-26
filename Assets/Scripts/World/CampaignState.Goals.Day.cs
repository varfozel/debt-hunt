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
        const float LoadTime=13,Trot=5;     // seconds for a piece from the ground to the boards; meters a second with empty hands
        const int Den=5;

        // --- what he sees at a glance --------------------------------------------------------------

        LootItem arms;                      // the heavy thing in his hands
        LootItem yard_,open_,near_,machine_,can_; // at home: the best to mend, the best that stands outside the cabin; out there: beside the cart, a machine, a can
        string benchWord="",benchPrefab="",cargoWord="",cargoBest,cargoMachine;
        int benchDone,benchCracks,cargoFull;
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
            yard_=open_=near_=machine_=can_=null;
            int best=0,outside=0;
            float close=float.MaxValue,closest=float.MaxValue,cans=45*45;
            int room=CartBoards-CargoBoards;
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
                if(!heavy || CampaignRules.Raw(item.Prefab)==0) continue;
                if(home)
                {
                    int gain=Gain(item.Prefab,item.mended),price=CampaignRules.Worth(item.Prefab,item.mended);
                    if(gain>best) { best=gain; yard_=item; }
                    if(price>outside && !Indoors(at)) { outside=price; open_=item; }
                }
                else if(toCart<50*50 && CampaignRules.Boards(item.Prefab)<=room && toCart<close) { close=toCart; near_=item; }
            }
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

        void ReadCargo()
        {
            string word=Word("cart");
            if(word==cargoWord && cargoFull==machinesOn) return;
            cargoWord=word;
            cargoFull=machinesOn;
            cargoBest=cargoMachine=null;
            int best=0;
            foreach(string one in word.Split(';'))
            {
                string prefab=Loaded(one,out int mended);
                if(prefab.Length==0) continue;
                if(Wanted(prefab)) cargoMachine=prefab;
                int gain=Gain(prefab,mended);
                if(gain>best) { best=gain; cargoBest=prefab; }
            }
        }
        // What can be mended changes with every machine that is bolted on.
        int machinesOn => 1+(Machine(Craft.Metal) ? 1 : 0)+(Machine(Craft.Electric) ? 2 : 0)+(Machine(Craft.Fine) ? 4 : 0);

        // What the bench of today would add to this piece. 0: nothing to be done.
        int Gain(string prefab,int mended)
        {
            if(!Machine(CampaignRules.CraftOf(prefab))) return 0;
            CampaignRules.Unpack(mended,out int done,out _,out int cracks);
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

        static float Pace(int boards) => CampaignRules.CartPace(boards,true);

        // Seconds from here to the site with the cart, n pieces onto it, and home again.
        float Takes(Vector3 here,int site,int n)
        {
            bool rolls=!CartHome;
            float there=rolls ? Vector3.Distance(cartAt,Grid.locations[site].transform.position)*1.25f : Road(site);
            return Vector3.Distance(here,cartAt)/Trot+there/Pace(CargoBoards)+n*LoadTime+Road(site)/Pace(CargoBoards+n);
        }

        // The big place that is worth the most of what fits on the cart and into the light that is left. He sticks to it.
        int Trip(Vector3 here,float light,int room)
        {
            int day=clock.CurrentDay;
            if(tripDay!=day) { tripDay=day; trip=-1; }
            if(room<1) return -1;
            if(trip>0 && PiecesLeft(trip)>0 && (!CartHome || light>Takes(here,trip,1)+15)) return trip;
            int best=-1;
            float most=0;
            for(int i=1;i<=Den && i<Grid.locations.Length;i++)
            {
                int left=PiecesLeft(i),n=Mathf.Min(left,room);
                if(n<1 || i==Den && (day<2 || room<3)) continue;
                while(n>0 && light<Takes(here,i,n)+35) n--;
                if(n<1) continue;
                float value=ValueLeft(i)*n/(float)left;
                int rank=Rank(i);
                // The first way is the short one, and it brings the first machine.
                if(day==1 && rank==1) value+=9000;
                var craft=CampaignRules.MachineFor(CampaignRules.MachineAt(rank)??"");
                if(craft!=Craft.None && !Machine(craft)) value+=250;
                if(rank==4 && !Machine(Craft.Fine) || i==Den) value*=.4f;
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
            if(due<=0) return "The next payment is covered";
            bool soon=VisitDay==clock.CurrentDay+1;
            string when=soon ? "He comes at dawn" : VisitDay>=CampaignRules.LastMorning ? "He comes on the last morning" : $"He comes at dawn of day {VisitDay}";
            return cash>=due ? $"${due} is in the cash box. {when}" : $"${cash} of ${due} for the collector. {when}";
        }

        Goal Day(PlayerHealth me,Vector3 here)
        {
            bool home=Fenced(here),mine=CartPuller==me.transform,friend=CartTaken && !mine;
            float left=clock.IsPaused ? CampaignRules.DayLength(clock.CurrentDay) : clock.PhaseTimeRemaining;
            var door=Device("door",1.1f);
            if(arms) return Arms(here,home);
            if(Bleeding(me) && Cure(me,here,home) is {id: "wound"} cure) return cure;
            if(home && !mine) return Yard(here,left,door);

            float walk=Vector3.Distance(here,door)/Trot;
            float toCart=Vector3.Distance(here,cartAt);
            if(machine_ && !CampaignRules.Heavy(machine_.Prefab) && free>0 && left>walk+40)
            {
                found=machine_;
                return new("gather",$"Take {Named(machine_.Prefab)}. It fits a pocket",HudIcon.Tools,machine_.transform.position+Vector3.up*.3f,Teaches(machine_.Prefab));
            }
            if(can_ && free>0 && !canHeld && left>walk+40 && (can_.transform.position-here).sqrMagnitude<30*30)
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
            if(Fallen(here) is LootItem lost && free>0)
            {
                found=lost;
                return new("gather","Take what you found",HudIcon.Pack,lost.transform.position+Vector3.up*.3f,Debt());
            }
            if(CartHome && Trip(here,left,CartBoards-CargoBoards) is var site and >0) return Out(site);
            if(free==0) return new("home/full","Your pockets are full. Bring it home",HudIcon.Pack,Device("sale",1),Debt());
            return Small(here,left,door) ?? new("home","Get back to the cabin",HudIcon.House,door,"There is work at the bench");
        }

        Goal Out(int site) => new("cart",clock.CurrentDay==1 && !On(FirstMend) ? "Take the cart. What pays is heavy" : $"Take the cart to {The(site)}",HudIcon.Pack,cartAt+Vector3.up,
            clock.CurrentDay==1 && !On(FirstMend) ? $"It fits no pocket. {Capital(The(site))} is the nearest place that has it" : Why(site));

        string Why(int site) => site==SleepsAt ? "It sleeps where the most is left. Watch the ravens" : site==Den ? "It sleeps there. Crouch, and don't run" :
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
            int room=CartBoards-CargoBoards,day=clock.CurrentDay;
            Lane(cartAt,-1,true,out var bend,out float back);
            if(left<back/Pace(CargoBoards)+toCart/Trot+30) turned=day;
            var thing=machine_ && CampaignRules.Heavy(machine_.Prefab) && CampaignRules.Boards(machine_.Prefab)<=room ? machine_ : near_;
            bool late=turned==day;
            int site=late ? -1 : Trip(here,left,room);
            arrived=site>0 && thing;
            if(!late && thing)
            {
                bool first=CargoBoards==0 && day==1 && !On(FirstMend),machine=thing==machine_;
                string what=machine ? $"{Capital(Named(thing.Prefab))} goes home first" : first ? "Too heavy for a pocket. The cart takes six" : $"Load the cart with {Named(thing.Prefab)}";
                return new("load",first && machine ? "Load the drill press first" : what,HudIcon.Pack,thing.transform.position+Vector3.up*.5f,
                    machine ? Teaches(thing.Prefab) : first ? "Take it in both arms and lay it on the boards" : "",CargoBoards,CartBoards);
            }
            if(site>0 && site!=SiteAt(cartAt))
            {
                if(!mine) return new("cart/back","Take the cart again",HudIcon.Pack,cartAt+Vector3.up,$"It goes to {The(site)}");
                Lane(cartAt,site,false,out var via,out float way);
                return new("site/"+site,$"Bring the cart to {The(site)}",HudIcon.Pack,Grid.locations[site].transform.position+Vector3.up*1.4f,
                    "Stay on the road. Between the trees it crawls",CargoBoards,CartBoards,false,via+Vector3.up*1.2f,way);
            }
            if(!mine) return new("cart/back","Take the cart again",HudIcon.Pack,cartAt+Vector3.up,late ? "The light is going" : "It goes home now",0,0,late);
            if(Fenced(cartAt)) return new("park","Let go of the cart",HudIcon.Pack,cartAt+Vector3.up,"E. It stands well here");
            return new("cart/home","Bring the cart home",HudIcon.Pack,Device("door",1.1f),late ? "The light is going, and it is slow with a load" : room<1 ? "It is full" : "There is nothing left for it here",
                CargoBoards,CartBoards,left<back/Pace(CargoBoards)+12,bend+Vector3.up*1.2f,back);
        }

        // A friend pulls it.
        Goal Beside(Vector3 here,float toCart)
        {
            string who=CartPuller ? NameOf(CartPuller.gameObject) : "your friend";
            return new("push",$"Go with the cart. {who} pulls it",HudIcon.Pack,cartAt+Vector3.up,toCart>12 ? "Two load faster than one" : "Push from behind, and it rolls faster");
        }

        // Something heavy in both hands: only the next few steps count.
        Goal Arms(Vector3 here,bool home)
        {
            string prefab=arms.Prefab;
            var craft=CampaignRules.MachineFor(prefab);
            Vector3 bench=Device("sale",1);
            if(home && craft!=Craft.None && !Machine(craft))
            {
                aimCraft=craft;
                return Parts>=CampaignRules.MachineParts ? new("bolt",$"Bolt {Named(prefab)} to the bench",HudIcon.Hammer,bench,$"It takes {CampaignRules.MachineParts} parts. {Teaches(prefab)}") :
                    new("lay","Put it down beside the bench. G",HudIcon.Hammer,bench,$"It takes {CampaignRules.MachineParts} parts, and you have {Parts}");
            }
            if(home) return Word(OnBench).Length==0 ? new("lay",$"Lay {Named(prefab)} on the bench",HudIcon.Hammer,bench,$"${Price(prefab,arms.mended)} now, ${Price(prefab,CampaignRules.Whole)} mended") :
                new("lay",Indoors(here) ? "Put it down here. G" : "Bring it into the cabin and put it down",HudIcon.House,Device("bunk",.8f),"The bench is taken. What stands outside is the first thing it takes");
            float far=Vector3.Distance(here,cartAt);
            if(far<80 && !CartHome) return CampaignRules.Boards(prefab)<=CartBoards-CargoBoards ?
                new("load","Lay it on the cart",HudIcon.Pack,cartAt+Vector3.up,"",CargoBoards,CartBoards) :
                new("lay","The cart is full. Put it down, G",HudIcon.Pack,null,"It will still be here tomorrow");
            return Vector3.Distance(here,Home.transform.position)<90 ? new("lay","Carry it home",HudIcon.House,Device("door",1.1f),"The cart would be faster") :
                new("lay","Too far for your arms. Put it down, G",HudIcon.Pack,null,"Come back with the cart. Nobody else takes it by day");
        }

        // --- at home by day ------------------------------------------------------------------------------

        Goal Yard(Vector3 here,float left,Vector3 door)
        {
            int day=clock.CurrentDay,cash=game.CurrentMoney,due=game.IsDebtPaid ? 0 : DueNow;
            Vector3 bench=Device("sale",1),table=Device("pay",.9f);
            bool lesson=day==1 && !On(FirstMend);
            if(left<40) return Evening(here,door);
            if(Broke(bench,door) is {id: not null} mend) return mend;
            if(Bolts(bench) is {id: not null} bolt) return bolt;
            // The first piece is mended on the first day, the clock stands still for it. Later the light belongs to the forest.
            if((lesson || day==1 && benchDone>=CampaignRules.Whole) && Work(here,true) is {id: not null} first) return first;
            if(worth>0) return Pocketed(bench);
            if(due>0 && cash>=due && (VisitDay==day+1 || cash>=due+200))
                return new("pay",$"Put ${due} on the table in the cabin",HudIcon.Coin,table,VisitDay==day+1 ? "The collector takes it at dawn" : $"The collector takes it at dawn of day {VisitDay}",due,due);
            // Whoever is at home with a can or the money for one thinks of the night.
            bool dry=!On(Hostage) && Level(Fuel)<TonightNeeds;
            if(dry && (canHeld || Can() || Orders())) return Engine(here,false);
            int room=CartBoards-CargoBoards,site=dusk==day || !scenery.Cart || CartTaken ? -1 : Trip(here,left,Mathf.Max(room,1));
            if(site>0 && dusk!=day)
            {
                if(room<Mathf.Min(3,PiecesLeft(site))) return new("fetch/cart","Clear the cart for the next load",HudIcon.Pack,cartAt+Vector3.up,"R takes a thing off. Inside the cabin it is safest",CargoBoards,CartBoards);
                return Out(site);
            }
            if(CartTaken && !CartHome) return Beside(here,99);
            if(Work(here,false) is {id: not null} job) return job;
            if(Small(here,left,door) is {id: not null} spot && dusk!=day) return spot;
            dusk=day;
            return Evening(here,door);
        }

        // What the night has broken, as long as the tin has parts for it.
        Goal? Broke(Vector3 bench,Vector3 door)
        {
            if(On(Line) && Parts>0) return new("line","Mend the fuel line",HudIcon.Hammer,scenery.GeneratorPosition,"Hold E, one part. Without it the generator won't start");
            for(int i=0;i<scenery.Gates.Count && i<gateIds.Length;i++)
                if(On(gateIds[i]) && Parts>0) return new("gate",$"Mend the {GateName(i)}",HudIcon.Hammer,GateSpot(i),"Hold E, one part. An open gate is no fence");
            if(Broken && Parts>0) return new("fix","Mend the cabin door",HudIcon.Hammer,door,"Hold E, one part");
            if(On(Wrecked) && Parts>=CampaignRules.MendBench.parts) return new("fix/bench","Set the bench right",HudIcon.Hammer,bench,$"Hold E, {CampaignRules.MendBench.parts} parts. The machines are still in place");
            return null;
        }

        // A machine is worth more than anything else: it is what makes the pieces pay.
        Goal? Bolts(Vector3 bench)
        {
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
            var inv=PlayerInventory.LocalInventory;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(item && !CampaignRules.Heavy(item.Prefab) && CampaignRules.PartsIn(item.Prefab)>0)
                    return new("parts",$"Take {Named(item.Prefab)} apart for parts",HudIcon.Hammer,bench,$"Hold it and press R at the bench. {more}");
            }
            if(clock.IsNight) return null;
            int spot=NextSpot(Home.transform.position);
            if(spot<0 || clock.PhaseTimeRemaining<Vector3.Distance(Home.transform.position,Spots[spot].at)/2.3f+45) return null;
            return new("search/"+spot,"You need parts. Search "+WorldSpots.The(Spots[spot].kind),HudIcon.Search,Spots[spot].at+Vector3.up*1.4f,more);
        }

        Goal Pocketed(Vector3 bench)
        {
            // Old tools bring fifteen dollars, or two parts. The second is worth more as long as the tin is nearly empty.
            if(Parts<3 && Scarce(3,bench) is {id: "parts"} apart) return new("parts",apart.text,HudIcon.Hammer,bench,"Hold it and press R at the bench. Gates, doors and machines all need parts");
            return new("sell",$"Sell what you carry: ${worth}",HudIcon.Coin,bench,Debt());
        }

        // The bench. Null: there is nothing to do at it, or no way to do it.
        Goal? Work(Vector3 here,bool lesson)
        {
            Vector3 bench=Device("sale",1);
            ReadBench();
            if(On(Wrecked)) return null;
            if(benchWord.Length>0)
            {
                Loaded(benchWord,out int mended);
                if(Gain(benchPrefab,mended)==0)
                {
                    int price=PriceOnBench();
                    if(price<=0) return null;
                    bool whole=benchDone>=CampaignRules.Whole;
                    return new("sell/bench",$"Sell {Named(benchPrefab)}: ${price}",HudIcon.Coin,bench,whole ? "R at the bench. Or go on polishing, for a little more" :
                        CampaignRules.CraftOf(benchPrefab)!=Craft.None ? "R at the bench. Without the machine for it nobody can mend it" : "R at the bench");
                }
                int parts=CampaignRules.PartsFor(benchPrefab);
                if(benchDone==0 && Parts<parts) return Scarce(parts,bench);
                if(!Powered) return CanStart ? Engine(here,false) : null;
                return new("mend",$"Mend {Named(benchPrefab)}: ${Price(benchPrefab,mended)} now, ${Price(benchPrefab,CampaignRules.Whole)} mended",HudIcon.Hammer,bench,
                    clock.IsNight ? "Hold E, and let go before it cracks. It hears loud work" : "Hold E. Let go before it cracks");
            }
            if(!CanStart && !Powered) return null;
            string next=CartHome && cargoBest!=null ? cargoBest : yard_ ? yard_.Prefab : null;
            if(next==null) return null;
            if(Parts<CampaignRules.PartsFor(next)) return Scarce(CampaignRules.PartsFor(next),bench);
            if(yard_) return new("fetch",$"Carry {Named(yard_.Prefab)} to the bench",HudIcon.Hammer,yard_.transform.position+Vector3.up*.5f,Fixes(yard_.Prefab));
            return new("fetch",lesson ? $"Take {Named(next)} off the cart. R" : "Take the next piece off the cart. R",HudIcon.Hammer,cartAt+Vector3.up,Fixes(next));
        }
        string Fixes(string prefab) => $"${Price(prefab,0)} as it is, ${Price(prefab,CampaignRules.Whole)} mended";

        bool CanStart => !On(Hostage) && (Level(Fuel)>0 || canHeld || Can() || Orders());
        // The money for a can, and the radio still has one today.
        bool Orders() => canWare>=0 && Sold(canWare) && game.CurrentMoney>=Price(canWare);

        // The last minute of the day, and what he does when nothing is worth the way any more.
        Goal Evening(Vector3 here,Vector3 door)
        {
            float left=clock.PhaseTimeRemaining;
            bool low=!On(Hostage) && Level(Fuel)<TonightNeeds;
            if(low && (canHeld || Can())) return Engine(here,left<35);
            if(!On(Hostage) && !Powered && left<30 && CanStart) return Engine(here,true);
            if(low && Orders()) return Engine(here,false);
            if(Shelter(here,door) is {id: not null} save) return save;
            if(left>=30 && Work(here,false) is {id: not null} job) return job;
            if(Late(here,door)) return Holds(door,false);
            if(left<30 && Ajar) return new("door",Indoors(here) ? "Shut the door. It gets dark" : "Go in and shut the door. It gets dark",HudIcon.House,door,"The wolf comes out at night");
            return new("evening","Get ready for the night",HudIcon.Moon,null,On(Hostage) ? "No generator: no fence and no bench tonight" :
                low ? $"The fence needs {TonightNeeds} fuel tonight. The tank holds {Mathf.CeilToInt(Level(Fuel))}" : "The tank holds enough for tonight");
        }

        // What stands in the yard is taken without a sound. Behind the door it costs the wolf twenty seconds.
        Goal? Shelter(Vector3 here,Vector3 door)
        {
            if(open_) return new("fetch",$"Carry {Named(open_.Prefab)} into the cabin",HudIcon.House,open_.transform.position+Vector3.up*.5f,"What stands outside is the first thing it takes");
            if(CartHome && CargoBoards>0 && !CartTaken) return new("fetch/cart","Bring what is on the cart inside",HudIcon.House,cartAt+Vector3.up,"R takes a thing off. What stands outside is the first thing it takes",0,0);
            return null;
        }

        // --- small things -------------------------------------------------------------------------------

        // A place he can reach, search and come back from. Null: there is none.
        Goal? Small(Vector3 here,float left,Vector3 door)
        {
            int spot=NextSpot(here);
            if(spot<0) return null;
            var s=Spots[spot];
            if(left<(Vector3.Distance(here,s.at)+Vector3.Distance(s.at,door))/4.2f+35) return null;
            bool fuel=!On(Hostage) && Level(Fuel)<TonightNeeds && !canHeld;
            string more=Parts<3 ? "The bench needs parts, and so does every gate" : fuel ? $"Tonight the fence needs {TonightNeeds} fuel. The tank holds {Mathf.CeilToInt(Level(Fuel))}" : Debt();
            return new("search/"+spot,(fuel && s.kind==SpotKind.Fuel ? "You need fuel. Search " : Parts<3 ? "You need parts. Search " : "Search ")+WorldSpots.The(s.kind),HudIcon.Search,s.at+Vector3.up*1.4f,more);
        }

        // Only what he can do now is a goal. The rest stands in the line of the wound.
        Goal Cure(PlayerHealth me,Vector3 here,bool home)
        {
            var inv=PlayerInventory.LocalInventory;
            if(!inv) return default;
            for(int i=0;i<PlayerInventory.SlotCount;i++)
                if(Is(inv.GetSlot(i),"Medkit")) return new("wound","Use the medkit. You are bleeding",HudIcon.Medkit,null,"Take it in your hand and press the left button",0,0,clock.IsNight);
            int need=BrewNeeds(me.GetComponent<PlayerController>()),have=inv.CountUnits("forest_mushroom");
            if(home && have>=need) return new("wound","Make a brew on the stove. You are bleeding",HudIcon.Bite,Device("stove",.8f),"As long as you bleed it can smell you",0,0,clock.IsNight);
            return default;
        }

        // Fuel and the switch.
        Goal Engine(Vector3 here,bool hurry)
        {
            var at=scenery.GeneratorPosition;
            float tank=Level(Fuel);
            int need=TonightNeeds;
            bool night=clock.IsNight,low=tank<need;
            string holds=$"Tonight the fence needs {need} fuel. The tank holds {Mathf.CeilToInt(tank)}";
            if(night) holds=$"Until dawn the fence needs {need} fuel. The tank holds {Mathf.CeilToInt(tank)}";
            if(tank>0 && !On(Power) && (hurry || !low || !canHeld && !Can() && !Orders()))
                return new("power","Start the generator",HudIcon.Can,at,night || hurry ? "Without power there is no fence and no bench" : "The bench needs power",0,0,hurry);
            if(canHeld) return new("fuel","Pour the fuel can into the generator",HudIcon.Can,at,holds,0,0,hurry && tank<=0);
            if(Can() is LootItem can && can) return new("can","Pick up the fuel can by the crate",HudIcon.Can,can.transform.position+Vector3.up*.4f,
                free==0 ? "Your pockets are full. Put something down first" : holds,0,0,hurry && tank<=0);
            if(Orders()) return new("dry",$"Order a fuel can on the radio: ${Price(canWare)}",HudIcon.Can,Device("radio",.4f),holds,0,0,hurry && tank<=0);
            return new("dry/poor","No fuel, and no way to get more tonight",HudIcon.House,Device("door",1.1f),"Shut the door and stay in the dark",0,0,true);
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
