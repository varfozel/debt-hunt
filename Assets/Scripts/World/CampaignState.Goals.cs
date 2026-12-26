using System;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        // Always exactly one thing to do next, with a place to go to. Every machine works it out for its own player from what everybody knows.
        internal readonly struct Goal
        {
            internal readonly string id,text,more;
            internal readonly HudIcon icon;
            internal readonly Vector3? at;
            internal readonly int have,need;
            internal readonly bool hurry;

            internal Goal(string id,string text,HudIcon icon,Vector3? at=null,string more="",int have=0,int need=0,bool hurry=false)
            {
                this.id=id; this.text=text; this.icon=icon; this.at=at; this.more=more; this.have=have; this.need=need; this.hurry=hurry;
            }
        }

        internal Goal Aim => aim;
        internal event Action<string> Reached;
        Goal aim=new("","",HudIcon.Mark);
        float aimAt,shownAt;
        int shownCash;              // in the cash box when this goal came, or less if something was bought since
        int target=-1,stuffed;      // stuffed: how often he came home with full pockets
        bool crammed,loading;
        int dusk;                   // the day on which it was too late at home to go out once more
        LootItem glowing;           // the relic he was sent to last
        PlayerHealth late;          // the friend for whom he holds the door
        float cartSince=-1,cartWay;
        LootItem found,mending;     // what "gather" and "mend" are about

        void TickGoals()
        {
            if(Time.unscaledTime<aimAt) return;
            aimAt=Time.unscaledTime+.25f;
            shownCash=Mathf.Min(shownCash,game.CurrentMoney);
            var me=PlayerHealth.LocalPlayer;
            var next=me && !me.IsDead && Live && session.Playing && !Dozing ? Choose(me) : new Goal("","",HudIcon.Mark);
            if(next.id!=aim.id)
            {
                if(aim.id!="" && me && !me.IsDead)
                {
                    if(Fulfilled(aim.id,me)) Reached?.Invoke(aim.text);
                    // Long enough to be read, unless something presses.
                    else if(!next.hurry && Time.unscaledTime-shownAt<2.4f) return;
                }
                shownAt=Time.unscaledTime;
                shownCash=game.CurrentMoney;
            }
            aim=next;
        }

        // Whether the last goal was done, or only something else has become more important.
        bool Fulfilled(string id,PlayerHealth me)
        {
            int slash=id.IndexOf('/');
            string what=slash<0 ? id : id.Substring(0,slash);
            Pockets(out int worth,out int free,out bool relic,out bool fuelCan);
            return what switch
            {
                "talk" => !Meeting,
                "take" => worth>0,
                "sell" => worth==0 && game.CurrentMoney>shownCash,
                "search" => int.TryParse(id.Substring(slash+1),out int i) && i<Spots.Count && Searched(i),
                "gather" => !found || found.IsInInventory,
                "mend" => mending && mending.mended!=0,
                "pay" => DueNow==0,
                "home" => AtHome(me.transform.position),
                "power" => On(Power),
                "fuel" => !fuelCan,
                "can" => fuelCan,
                "dry" => fuelCan || Can(),
                "door" => !Ajar && !Broken && Indoors(me.transform.position),
                "hold" => late && !late.IsDead && Indoors(late.transform.position),
                "inside" => Indoors(me.transform.position),
                "cart" => CartTaken,
                "load" => free>0 || CargoCount>=CartSize,
                "room" => free>0,
                "relic" => relic,
                "carry" => AtHome(me.transform.position),
                _ => false
            };
        }

        bool AtHome(Vector3 p)
        {
            p-=Home.transform.position;
            return p.x*p.x+p.z*p.z<13*13;
        }

        // Under the roof of the cabin and behind its door, not only in the yard.
        internal bool Indoors(Vector3 p)
        {
            if(!devices.TryGetValue(Home.Socket("door"),out var leaf)) return AtHome(p);
            var way=p-Home.transform.position;
            return way.x*way.x+way.z*way.z<4.8f*4.8f && Vector3.Dot(p-leaf.ClosedAt,leaf.Inward)>.1f;
        }
        bool Broken => devices.TryGetValue(Home.Socket("door"),out var leaf) && On(leaf.id+"/broken");
        bool Ajar => devices.TryGetValue(Home.Socket("door"),out var leaf) && leaf.opened && !On(leaf.id+"/broken");

        // What is for sale in the pockets of this player, and how many of them are empty.
        void Pockets(out int worth,out int free,out bool relic,out bool fuelCan)
        {
            worth=free=0;
            relic=fuelCan=false;
            var inv=PlayerInventory.LocalInventory;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(!item) { free++; continue; }
                relic|=Is(item,Relics);
                fuelCan|=item is CanisterItem;
                if(!Kept(item)) worth+=Worth(item);
            }
        }

        // The next pocket whose thing can lie on the cart, or -1. Tools go along only when somebody wants them to.
        int ToLoad(bool forSale)
        {
            var inv=PlayerInventory.LocalInventory;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(item && item.StackCount<2 && !Is(item,Relics) && (!forSale || !Kept(item) && Worth(item)>0)) return i;
            }
            return -1;
        }

        // He has just laid something on the cart and stands there with an empty hand: the next thing for it comes out of the pocket.
        internal bool NextToLoad()
        {
            var inv=PlayerInventory.LocalInventory;
            if(!inv || inv.SelectedItem) return false;
            int next=CargoCount<CartSize ? ToLoad(true) : -1;
            if(next>=0) inv.SelectSlot(next);
            return true;
        }

        Vector3 Device(string key,float up) =>
            devices.TryGetValue(Home.Socket(key),out var d) && d ? d.transform.position+Vector3.up*up : Home.transform.position+Vector3.up*1.2f;

        LootItem Nearest(Vector3 at,float range,bool relics)
        {
            LootItem best=null;
            float near=range*range;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled || (relics ? !Is(item,Relics) : Worth(item)<=0 || Kept(item))) continue;
                float d=(item.transform.position-at).sqrMagnitude;
                if(d<near) { near=d; best=item; }
            }
            return best;
        }

        // What lies at his feet and is worth money. Beside a place that was searched the useful things count, too: a fuel can, a flare.
        LootItem Fallen(Vector3 here)
        {
            LootItem best=null;
            float near=8*8;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled) continue;
                var at=item.transform.position;
                float d=(at-here).sqrMagnitude;
                if(d>=near || (Worth(item)<=0 || Kept(item)) && !FromPlace(at)) continue;
                near=d;
                best=item;
            }
            return best;
        }
        bool FromPlace(Vector3 at)
        {
            for(int i=0;i<Spots.Count;i++) if((Spots[i].at-at).sqrMagnitude<4*4 && Searched(i)) return true;
            return false;
        }

        // Whoever came home with full pockets hears of the cart: at home, before he sets out again, and only as long as he cares.
        Vector3? Barrow(Vector3 here,bool home,float left)
        {
            var t=scenery.Cart;
            if(stuffed<1 || !t || CartTaken) return null;
            var moved=t.position-(Vector3)cartHome;
            moved.y=0;
            float way=Vector3.Distance(here,t.position),back=Vector3.Distance(t.position,Home.transform.position);
            if(moved.sqrMagnitude>3*3 || left<way/4.6f+back/3.2f+90) return null;
            if(cartSince<0)
            {
                if(!home) return null;
                cartSince=Time.time;
                cartWay=way;
            }
            else if(way<cartWay-25)
            {
                cartSince=Time.time;
                cartWay=way;
            }
            else if(Time.time-cartSince>50) stuffed=-99;
            return t.position+Vector3.up;
        }

        // A fuel can that was ordered and waits outside.
        LootItem Can()
        {
            foreach(var item in LootItem.All)
                if(item is CanisterItem && !item.IsInInventory && item.isActiveAndEnabled && AtHome(item.transform.position)) return item;
            return null;
        }
        static readonly int canWare=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="Canister");

        // The fence eats this much in the coming night, or in what is left of this one.
        float NightFuel => (clock.IsNight ? clock.PhaseTimeRemaining : CampaignRules.NightLength(clock.CurrentDay))*CampaignRules.FuelPerSecond*(On(CampaignRules.Flood) ? CampaignRules.FloodFuel : 1);

        Goal Choose(PlayerHealth me)
        {
            var here=me.transform.position;
            int cash=game.CurrentMoney,due=game.IsDebtPaid ? 0 : DueNow,day=clock.CurrentDay;
            bool home=AtHome(here),night=clock.IsNight;
            Pockets(out int worth,out int free,out bool relic,out bool fuelCan);
            Vector3 bench=Device("sale",1),table=Device("pay",.9f),door=Device("door",1.1f);

            if(game.CurrentRunState==GameManager.RunState.EndlessHunt)
                return new("last","Blind the wolf with a flare, then use the shock spear",HudIcon.Wolf);
            // While he listens nothing else is asked of him. If he walks away he is called back.
            if(Meeting) return (here-scenery.MeetingStand).sqrMagnitude<Earshot*Earshot || MeetingTime>=CampaignTalk.Length(Speech()) ? new("","",HudIcon.Mark) :
                new("talk","Hear the collector out",HudIcon.Coin,scenery.MeetingStand+Vector3.up*2.05f);

            // The debt line below most goals.
            string when=VisitDay>=CampaignRules.LastMorning ? "by the last morning" : $"by dawn of day {VisitDay}";
            string debt=due>0 ? cash>=due ? $"${due} is in the cash box. He wants it {when}" : $"${cash} of ${due} for the collector, {when}" : "The next payment is covered";

            if(CollectorHere && due>0)
            {
                string leaves=Collector==Call.Waiting ? "He won't wait long" : "He is on his way";
                if(cash>0) return new("pay/now",$"Pay the collector ${Mathf.Min(cash,due)}",HudIcon.Coin,table,cash<due ? $"${due-cash} short. Sell what you have" : leaves,Mathf.Min(cash,due),due,true);
                if(worth>0) return new("sell/now",$"Sell what you carry: ${worth}",HudIcon.Coin,bench,$"The collector wants ${due}. {leaves}",0,0,true);
                return new("short",$"The collector wants ${due}, and the cash box is empty",HudIcon.Coin,bench,"Sell anything you can find",0,due,true);
            }

            if(night) return Dark(me,here,home,home ? worth+CartWorth(bench) : worth,free,cash,relic,fuelCan,bench,door,cash>=due && due>0,table,due);

            // --- day ---
            // The cart is slow: whoever pulls it has to set out for home much earlier.
            var barrow=scenery.Cart;
            bool mine=barrow && CartPuller==me.transform,beside=barrow && !AtHome(barrow.position) && (mine || !CartTaken && (barrow.position-here).sqrMagnitude<14*14);
            float left=clock.IsPaused ? 9999 : clock.PhaseTimeRemaining,walk=Vector3.Distance(here,door)/(mine ? 2.6f : 5.2f);
            if(!home && left<Mathf.Max(48,walk+34))
                return new("home","Get back to the cabin before dark",HudIcon.House,door,"The wolf comes out at night",0,0,left<walk+16);
            if(!On(FirstSale))
            {
                if(worth==0)
                {
                    var tools=Nearest(Home.transform.position,14,false);
                    if(tools) return new("take",$"Pick up the {tools.ItemName.ToLowerInvariant()} by the cabin",HudIcon.Tools,tools.transform.position+Vector3.up*.3f,"Everything here is worth money");
                }
                else return new("sell/first","Sell it at the workbench in the cabin",HudIcon.Coin,bench,$"${worth} for a start. You owe ${StillOwed}");
            }
            // What stands on the cart beside the cabin is sold with the rest.
            if(home) worth+=CartWorth(bench);
            if(!home) crammed=free==0 && worth>0;
            else if(crammed)
            {
                crammed=false;
                stuffed++;
            }
            if(home && worth>0) return new("sell",$"Sell what you carry: ${worth}",HudIcon.Coin,bench,debt);
            if(cash>=due && due>0) return new("pay",$"Put ${due} on the table in the cabin",HudIcon.Coin,table,$"The collector takes it {when.Replace("by ","at ")}",due,due);
            if(home && left<48) return On(Power) || On(Hostage) ? Evening(here,door) : Engine(fuelCan,free,cash,door,true);
            // While he is at home and has the money: power for the night is the first thing it is good for.
            if(home && !On(Hostage) && Level(Fuel)<NightFuel && (fuelCan || Can() || cash>=Price(canWare))) return Engine(fuelCan,free,cash,door,false);
            // Whoever has begun to load goes on until his pockets or the boards say no.
            loading=beside && CargoCount<CartSize && (free==0 && ToLoad(false)>=0 || loading && ToLoad(true)>=0);
            if(loading) return new("load",mine ? "Let go of the cart and load it" : "Put what you hold on the cart",HudIcon.Pack,
                barrow.position+Vector3.up,debt,CargoCount,CartSize);
            if(free==0)
            {
                // Four tools and no pocket for what he finds.
                if(worth==0) return new("room","Your pockets are full. Put something down",HudIcon.Pack,null,"G drops what you hold. What you find needs a free pocket");
                return new("home/full",beside && CargoCount>0 ? $"The cart is full, and so are your pockets: ${worth+CartWorth(barrow.position)}" :
                    $"Your pockets are full. Bring it home: ${worth}",HudIcon.Pack,bench,debt);
            }

            // What has just fallen out.
            var lost=free>0 ? Fallen(here) : null;
            if(lost && !home)
            {
                found=lost;
                return new("gather","Take what you found",HudIcon.Pack,lost.transform.position+Vector3.up*.3f,debt);
            }

            // At home it stays evening once it is. With the shafts in his hands every way takes longer, and the goal went to and fro with them.
            if(home && dusk==day) return Evening(here,door);

            if(free>0 && Barrow(here,home,left) is Vector3 stands)
                return new("cart","Take the handcart along. It carries six things",HudIcon.Pack,stands,"It is quick on the road and slow in the woods");

            int spot=NextSpot(here);
            if(spot>=0)
            {
                var s=Spots[spot];
                // Only if he can be there, search it and be back. A loaded cart beside him comes along, and it is slow.
                if(left<(Vector3.Distance(here,s.at)+Vector3.Distance(s.at,door))/(mine || beside && CargoCount>0 ? 2.6f : 4.6f)+30)
                {
                    if(!home) return new("home",worth>0 ? $"Bring it home: ${worth}" : "Get back to the cabin before dark",HudIcon.House,door,"The wolf comes out at night");
                    dusk=day;
                    return Evening(here,door);
                }
                return new("search/"+spot,"Search "+WorldSpots.The(s.kind),HudIcon.Search,s.at+Vector3.up*1.4f,debt);
            }
            return new("far","Look around the big places. The map in the cabin shows them",HudIcon.Mark,null,debt);
        }

        // A friend on his last metres, and not in the cabin yet. Whoever is in does not shut the door in his face.
        bool Late(Vector3 here,Vector3 door)
        {
            if(!Ajar || !Indoors(here)) return false;
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p!=PlayerHealth.LocalPlayer && !p.IsDead && !Indoors(p.transform.position) && (p.transform.position-door).sqrMagnitude<45*45) { late=p; return true; }
            return false;
        }
        Goal Holds(Vector3 door,bool hurry) =>
            new("hold",$"Hold the door for {NameOf(late.gameObject)}",HudIcon.House,door,"Shut it when everybody is in",0,0,hurry);

        // The last minute of the day, at home.
        Goal Evening(Vector3 here,Vector3 door) => Late(here,door) ? Holds(door,false) : Ajar ?
            new("door",Indoors(here) ? "Shut the door. It gets dark" : "Go in and shut the door. It gets dark",HudIcon.House,door,"The wolf comes out at night") :
            new("evening","Get ready for the night",HudIcon.Moon,null,"What you found can be fixed up at the workbench. That makes it worth more");

        Goal Engine(bool fuelCan,int free,int cash,Vector3 door,bool hurry)
        {
            var at=scenery.GeneratorPosition;
            float fuel=Level(Fuel);
            bool night=clock.IsNight,low=fuel<NightFuel;
            if(hurry && On(Choke)) return new("power","Clear the fuel line and start the generator",HudIcon.Can,at,"Without power the fence is dead",0,0,true);
            if(hurry && !On(Power) && fuel>0) return new("power","Start the generator",HudIcon.Can,at,"It puts current into the fence. The wolf can't get through",0,0,true);
            if(fuelCan) return new("fuel","Pour the fuel can into the generator",HudIcon.Can,at,"Without power the fence is dead",0,0,hurry);
            if(Can() is LootItem can && can) return new("can","Pick up the fuel can by the crate",HudIcon.Can,can.transform.position+Vector3.up*.4f,
                free==0 ? "Your pockets are full. Put something down first" : "The generator needs it. Without power the fence is dead",0,0,hurry);
            int price=Price(canWare);
            if(cash<price) return new("dry/poor","No fuel, and no money for more",HudIcon.House,door,"Stay behind the shut door tonight",0,0,true);
            return new("dry",fuel>0 && low ? $"The fuel won't last the night. Order a can for ${price}" : $"The tank is empty. Order a fuel can for ${price}",HudIcon.Can,Device("radio",.4f),
                night ? "The radio is in the cabin. The can lies by the crate then" : "The radio is in the cabin. Without power the fence is dead",0,0,hurry);
        }

        // The nearest relic that he can still bring home and sell before dawn: round the trees and the rocks he makes a good three metres
        // of the straight way in a second. Whoever is on his way is not called back because of a detour.
        LootItem Glow(Vector3 here,Vector3 door)
        {
            LootItem best=null;
            float left=clock.PhaseTimeRemaining,near=400;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled || !Is(item,Relics)) continue;
                var at=item.transform.position;
                float way=Vector3.Distance(here,at);
                if(way<near && way+Vector3.Distance(at,door)<(item==glowing && !AtHome(here) ? 5.2f*(left-2) : 3.2f*(left-12))) { near=way; best=item; }
            }
            return glowing=best;
        }

        Goal Dark(PlayerHealth me,Vector3 here,bool home,int worth,int free,int cash,bool relic,bool fuelCan,Vector3 bench,Vector3 door,bool canPay,Vector3 table,int due)
        {
            if(relic && !home) return new("carry","Bring the relic home. The wolf can smell it",HudIcon.Artifact,door,"Does it come? Step aside, crouch (Ctrl), light off, and let it pass",0,0,true);
            if(relic) return new("sell/relic","Sell the relic before dawn",HudIcon.Artifact,bench,"By dawn it is dust",0,0,true);
            bool power=On(Power) || On(Hostage);
            if(home && !power && (Level(Fuel)>0 || fuelCan || On(Choke) || Can() || cash>=Price(canWare) && clock.PhaseTimeRemaining>40)) return Engine(fuelCan,free,cash,door,true);
            var glow=Glow(here,door);
            if(home && worth>0)
            {
                var hand=PlayerInventory.LocalInventory ? PlayerInventory.LocalInventory.SelectedItem : null;
                if(!Mendable(hand)) return new("sell",$"Sell what you carry: ${worth}",HudIcon.Coin,bench);
                mending=hand;
                return new("mend","Fix it up at the workbench before you sell it",HudIcon.Hammer,bench,"R begins. Strike when the needle is in the bright field. A miss is heard outside");
            }
            if(canPay) return new("pay",$"Put ${due} on the table in the cabin",HudIcon.Coin,table,"",due,due);
            if(!home && !glow) return new("home","Get back to the cabin",HudIcon.House,door,"The wolf is out",0,0,true);
            if(glow) return new("relic",$"A relic glows in the forest: ${Worth(glow)}",HudIcon.Artifact,glow.transform.position+Vector3.up*.6f,
                home ? "Only at night, only for the brave. Or stay in and shut the door" : "The wolf hunts whoever carries it. Bring it home before dawn");
            if(home && Broken) return new("broken","The door is broken. Keep out of its sight until dawn",HudIcon.Wolf,null,"It will be fixed at dawn",0,0,true);
            if(home && Late(here,door)) return Holds(door,true);
            if(home && Ajar) return new("door",Indoors(here) ? "Shut the door" : "Go in and shut the door",HudIcon.House,door,"",0,0,true);
            if(home && !Indoors(here)) return new("inside","Go inside",HudIcon.House,door,"The wolf is out",0,0,true);
            return new("wait",Restless()==null ? "Wait for dawn, or lie down on the bunk" : "Wait for dawn",HudIcon.Moon,null,"What you find can be fixed up at the workbench");
        }

        // The nearest place nobody has searched, and preferably one that does not lead away from the cabin. He sticks to one until another
        // is much nearer. With the cart it is better one beside a road.
        int NextSpot(Vector3 here)
        {
            var home=Home.transform.position;
            var barrow=scenery.Cart;
            bool rolling=barrow && CargoCount<CartSize && (CartTaken || CargoCount>0) && (barrow.position-here).sqrMagnitude<20*20;
            float Way(int i) => Vector3.Distance(here,Spots[i].at)+.3f*Vector3.Distance(home,Spots[i].at)+(rolling && !Wayside(i) ? 70 : 0);
            int best=-1;
            float near=float.MaxValue;
            for(int i=0;i<Spots.Count;i++)
            {
                if(Searched(i)) continue;
                float d=Way(i);
                if(d<near) { near=d; best=i; }
            }
            if(target>=0 && target<Spots.Count && !Searched(target) && Way(target)<near+28) return target;
            return target=best;
        }

        // Near enough to a road that the cart can wait there.
        bool[] wayside;
        bool Wayside(int spot)
        {
            if(wayside==null || wayside.Length!=Spots.Count)
            {
                wayside=new bool[Spots.Count];
                for(int i=0;i<wayside.Length;i++)
                    foreach(var road in Grid.routes)
                        for(int k=1;k<road.points.Length && !wayside[i];k++)
                        {
                            Vector3 a=road.points[k-1],leg=road.points[k]-a,to=Spots[i].at-a;
                            leg.y=to.y=0;
                            float t=Mathf.Clamp01(Vector3.Dot(to,leg)/Mathf.Max(.01f,leg.sqrMagnitude));
                            wayside[i]=(to-leg*t).sqrMagnitude<16*16;
                        }
            }
            return wayside[spot];
        }
    }
}
