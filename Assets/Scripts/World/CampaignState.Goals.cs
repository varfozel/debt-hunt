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
            internal readonly Vector3? at,via;  // via: the bend of the road that comes first
            internal readonly float way;        // how far it is by road, 0: as the crow flies
            internal readonly int have,need;
            internal readonly bool hurry;

            internal Goal(string id,string text,HudIcon icon,Vector3? at=null,string more="",int have=0,int need=0,bool hurry=false,
                Vector3? via=null,float way=0)
            {
                this.via=via; this.way=way;
                this.id=id; this.text=text; this.icon=icon; this.at=at; this.more=more; this.have=have; this.need=need; this.hurry=hurry;
            }
        }

        internal Goal Aim => aim;
        internal event Action<string> Reached;
        Goal aim=new("","",HudIcon.Mark);
        float aimAt,shownAt;
        int shownCash;              // in the cash box when this goal came, or less if something was bought since
        int target=-1,shownParts;
        LootItem glowing;           // the relic he was sent to last
        PlayerHealth late;          // the friend for whom he holds the door
        LootItem found;             // what "gather" is about

        void TickGoals()
        {
            if(Time.unscaledTime<aimAt) return;
            aimAt=Time.unscaledTime+.25f;
            shownCash=Mathf.Min(shownCash,game.CurrentMoney);
            var me=PlayerHealth.LocalPlayer;
            Follow_();
            var next=me && !me.IsDead && Live && session.Playing && !Dozing ? Choose(me) : new Goal("","",HudIcon.Mark);
            // Hands that are at work are not called away, and the same way to the cart does not get two names.
            if(aim.id=="bolt" && CampaignToil.On && ActNow<2 && next.id is not ("" or "thief")) return;
            if((aim.id=="fetch" && next.id=="fetch/cart" || aim.id=="fetch/cart" && next.id=="fetch") && aim.at is Vector3 shown && next.at is Vector3 new_ &&
                (shown-cartAt).sqrMagnitude<9 && (new_-cartAt).sqrMagnitude<9 && Time.unscaledTime-shownAt<20) return;
            if(next.id!=aim.id)
            {
                if(aim.id!="" && me && !me.IsDead)
                {
                    if(Fulfilled(aim.id,me)) Reached?.Invoke(aim.text);
                    // Long enough to be read, unless something presses, or the wolf it speaks of is no longer there.
                    else if(!next.hurry && aim.id!="thief" && !(aim.id=="sleep" && !clock.IsNight) && !(ActNow==0 && aim.id is "sign" or "wire" or "lean") && Time.unscaledTime-shownAt<2.4f) return;
                }
                shownAt=Time.unscaledTime;
                shownCash=game.CurrentMoney;
                shownParts=Parts;
                slipShown=SlipStep;
            }
            if(next.id!=aim.id || next.text!=aim.text) Track(next);
            aim=next;
            if(me) Stuck(me.transform.position);
            Journal(me);
            Drinks_();
            if(aim.id=="power/off") offDay_=clock.CurrentDay;
            if(aim.id=="") return;
            Names_(aim.text);
            Names_(aim.more);
            if(!clock.IsNight) return;
            OtherOne_(me.transform.position);
            Robber_();
        }

        // His work at the bench has brought the tank under what the fence needs. Said while he stands there: the first time at any hour, then once in a night.
        int drankNight_=-1;
        void Drinks_()
        {
            if(!Working || !CampaignToil.On || !CampaignToil.Bench || !On(Power) || drankNight_>=0 && (!clock.IsNight || drankNight_==clock.CurrentDay)) return;
            int day=clock.CurrentDay,tank=Mathf.CeilToInt(Level(Fuel)),needs=TonightNeeds;
            bool next=clock.IsNight && tank>=needs && day<CampaignRules.Nights;
            if(next) needs=CampaignRules.NightFuel(day+1,Signed);
            if(tank>=needs) return;
            drankNight_=clock.IsNight ? day : 0;
            CampaignHud.Say($"The bench burns fuel, too. {(next ? "The next night needs" : clock.IsNight ? "Until dawn the fence needs" : "Tonight the fence needs")} {needs}, the tank holds {tank}.",8,()=>Working);
        }

        // Whether the last goal was done, or only something else has become more important.
        bool Fulfilled(string id,PlayerHealth me)
        {
            int slash=id.IndexOf('/');
            string what=slash<0 ? id : id.Substring(0,slash);
            Pockets(out int worth,out int free,out bool relic,out bool fuelCan);
            switch(id)
            {
                case "cart/home": return CartHome;
                case "park": return !CartTaken;
                case "power/off": return !On(Power);
                case "cart/back": return CartPuller==me.transform;
                case "sell/bench": return Word(OnBench)=="" && game.CurrentMoney>shownCash;
                case "fix/bench": return !On(Wrecked);
                case "home/full": return AtHome(me.transform.position);
            }
            return what switch
            {
                "talk" => !Meeting,
                "lamp" => On(LampDecision),
                "sell" => worth==0 && game.CurrentMoney>shownCash,
                "search" => int.TryParse(id.Substring(slash+1),out int i) && i<Spots.Count && Searched(i),
                "gather" => !found || found.IsInInventory,
                "pay" => DueNow==0,
                "home" or "carry" => AtHome(me.transform.position),
                "power" => Powered,
                "crate" => !crate || crate.opened,
                "fuel" => !fuelCan,
                "can" => fuelCan,
                "dry" => fuelCan || Can(),
                "door" => !Ajar && !Broken && Indoors(me.transform.position),
                "hold" => late && !late.IsDead && Indoors(late.transform.position),
                "inside" => Indoors(me.transform.position),
                "cart" => CartTaken,
                "strap" or "detour" or "clear" or "scout" => Troubled(what),
                "slip" => slipShown!=SlipStep,
                "site" => arrived || CartBoards-CargoBoards<1,
                "load" => arms || CartBoards-CargoBoards<1,
                "lay" => !arms,
                "bolt" => aimCraft!=CampaignRules.Craft.None && Machine(aimCraft),
                "fetch" => arms,
                "mend" => Mended(Word(OnBench)),
                "parts" => Parts>shownParts,
                "room" => free>0,
                "relic" => relic,
                "gate" => !AnyTorn,
                "thief" => Word(Took)==tookShown,
                "line" => !On(Line),
                "fix" => !Broken,
                "wound" => id=="wound" && !Bleeding(me),
                "surge" => On(Surged),
                "arm" => OnMe(id=="arm" ? SpearName : FlareName),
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
            // The ground beside the walls is as near to the middle as the corners of the room are.
            var room=Home.transform.InverseTransformPoint(p);
            return way.x*way.x+way.z*way.z<4.8f*4.8f && Mathf.Abs(room.x)<3.15f && Mathf.Abs(room.z)<3.1f && Vector3.Dot(p-leaf.ClosedAt,leaf.Inward)>.1f;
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
            if(!inv || inv.SelectedItem || inv.Stowed) return false; // After a heavy one the hands stay free for the shafts.
            int next=CargoBoards<CartBoards ? ToLoad(true) : -1;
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
                if(!item || item.IsInInventory || !item.isActiveAndEnabled || CampaignRules.Heavy(item.Prefab)) continue;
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

        // A fuel can that was ordered and waits outside.
        LootItem Can()
        {
            foreach(var item in LootItem.All)
                if(item is CanisterItem && !item.IsInInventory && item.isActiveAndEnabled && AtHome(item.transform.position)) return item;
            return null;
        }
        // A can in his pockets or somewhere at home. Asked by the screen, twice in a second at most.
        internal bool CanHere
        {
            get
            {
                if(Time.unscaledTime<canAsked) return canHere;
                canAsked=Time.unscaledTime+.5f;
                var inv=PlayerInventory.LocalInventory;
                canHere=Can();
                for(int i=0;inv && !canHere && i<PlayerInventory.SlotCount;i++) canHere=inv.GetSlot(i) is CanisterItem;
                return canHere;
            }
        }
        bool canHere;
        float canAsked;
        static readonly int kitWare=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="Medkit");
        static readonly int canWare=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="Canister");

        // Both of them at it: one lamp is not enough, the surge is. Only one goes there, and nobody past a wolf that is already in the yard.
        bool both_;
        Goal? Both_(Vector3 here)
        {
            int one=Mathf.RoundToInt(Level(Act)),two=Mathf.RoundToInt(Level(Act2)),first=Mathf.RoundToInt(Level(ActGate)),second=Mathf.RoundToInt(Level(Act2Gate));
            bool was=both_;
            both_=false;
            if(!SurgeReady || one is <1 or >8 || two is <1 or >8 || Mathf.Max(one,two)<2) return null;
            int late=one<two ? first : second;
            if(Mathf.Min(one,two)<2 && (late<0 || late>=named_.Length || !named_[late])) return null;
            float near=was ? 12 : 15;
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.IsActiveInWorld && !wolf.Beaten && Fenced(wolf.transform.position) && (wolf.transform.position-here).sqrMagnitude<near*near) return null;
            if(Theirs(scenery.GeneratorPosition,here)) return null;
            both_=true;
            return new("surge","Hold E at the generator: the surge throws both off",HudIcon.Can,scenery.GeneratorPosition,
                first==second ? $"Both are at the {GateName(first)}. Once a night" : $"One is at the {GateName(first)}, the other at the {GateName(second)}. Once a night",0,0,true);
        }

        // The last hunt. First what lies by the crate, then the wolf. Everybody goes by his own pockets, so it is the same at a guest.
        const string SpearName="HuntingWeapon",FlareName="Flare";
        float wolfSeen=-9;
        Goal LastGoal(Vector3 here)
        {
            bool spear=OnMe(SpearName),flare=OnMe(FlareName);
            if(!spear && Loose(SpearName,here) is LootItem one) return new("arm","Take the spear and the flares",HudIcon.Spear,one.transform.position+Vector3.up*.4f,AtHome(one.transform.position) ? "They lie by the crate" : "");
            if(!flare && Loose(FlareName,here) is LootItem light && AtHome(light.transform.position)) return new("arm/flare","Take a flare",HudIcon.Flare,light.transform.position+Vector3.up*.4f,"Without it the spear barely scratches the wolf");
            Vector3? at=null;
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf || !wolf.IsActiveInWorld || wolf.IsDead) continue;
                if(InView(here,wolf)) wolfSeen=Time.unscaledTime;
                // A trunk between the two does not take the mark away at once.
                if(Time.unscaledTime-wolfSeen<2.5f) at=wolf.transform.position+Vector3.up*1.75f;
                break;
            }
            return spear ? new("last","Blind the wolf with a flare, then use the shock spear",HudIcon.Wolf,at,at==null ? "It comes by itself. Stay where you can see far" : "") :
                new("last/flare",flare ? "Throw a flare when it comes close" : "Stay close to the one with the spear",HudIcon.Wolf,at,flare ? "Whoever holds the spear strikes while it is blind" : "");
        }
        static bool OnMe(string prefab)
        {
            var inv=PlayerInventory.LocalInventory;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++) if(Is(inv.GetSlot(i),prefab)) return true;
            return false;
        }
        static LootItem Loose(string prefab,Vector3 here)
        {
            LootItem best=null;
            float near=float.MaxValue;
            foreach(var item in LootItem.All)
            {
                if(!Is(item,prefab) || item.IsInInventory || !item.isActiveAndEnabled) continue;
                float d=(item.transform.position-here).sqrMagnitude;
                if(d<near) { near=d; best=item; }
            }
            return best;
        }
        static bool InView(Vector3 here,WerewolfAI wolf)
        {
            var eye=here+Vector3.up*1.6f;
            var way=wolf.transform.position+Vector3.up*1.3f-eye;
            float far=way.magnitude;
            if(far>60) return false;
            int n=Physics.RaycastNonAlloc(eye,way/far,between,Mathf.Max(.1f,far-1.2f),~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var t=between[i].transform;
                if(!t.IsChildOf(wolf.transform) && !t.GetComponentInParent<PlayerHealth>() && !t.GetComponentInParent<LootItem>()) return false;
            }
            return true;
        }

        Goal Choose(PlayerHealth me)
        {
            var here=me.transform.position;
            int cash=game.CurrentMoney,due=game.IsDebtPaid ? 0 : DueNow;
            Vector3 bench=Device("sale",1),table=Device("pay",.9f);

            if(game.CurrentRunState==GameManager.RunState.EndlessHunt)
                return LastGoal(here);
            // While he listens nothing else is asked of him. If he walks away he is called back.
            if(Meeting) return (here-scenery.MeetingStand).sqrMagnitude<Earshot*Earshot || MeetingTime>=CampaignTalk.Length(Speech()) ? new("","",HudIcon.Mark) :
                new("talk","Hear the collector out",HudIcon.Coin,scenery.MeetingStand+Vector3.up*2.05f);

            Look(here);
            if(LampOffered && worth==0 && !On(FirstSale) && !CollectorHere && !CartTaken && CartHome && !arms && !On(FirstMend) &&
                Fenced(here) && clock.PhaseProgress<.15f && !On(SkipLamp))
                return new("lamp",$"Sell the lamp for ${Price(LampGood,0)} or keep it",HudIcon.Coin,gateLamp.transform.position+Vector3.up*.8f,
                    "By the gate. Or take the cart to head straight out");
            if(CollectorHere && due>0)
            {
                string leaves=Collector==Call.Waiting ? "He won't wait long" : "He is on his way";
                if(cash>=due) return new("pay/now",$"Pay the collector ${due}",HudIcon.Coin,table,leaves,due,due,true);
                // Nobody sells with a stove in his arms.
                if(arms) return Fenced(here) && VanFits(arms.Prefab) && !Barred("lay") && (benchWord.Length==0 || Mended(arms.Prefab+"|"+arms.mended) && !Mended(benchWord) && !SlipOnBench) ? new("lay",$"Lay {Named(arms.Prefab)} on the bench and sell it",HudIcon.Hammer,bench,$"The collector wants ${due}. {leaves}",0,0,true) :
                    new("lay","Put it down. G",HudIcon.Pack,null,$"The collector wants ${due}. {leaves}",0,0,true);
                if(cash<due && Fenced(here) && Sells(bench) is {id: not null} sale) return sale;
                if(worth>0) return new("sell/now",$"Sell what you carry: ${worth}",HudIcon.Coin,bench,$"The collector wants ${due}. {leaves}",0,0,true);
                // He takes the rest in goods. Nobody has to wait for him.
                if(cash+mendedHome>=due) return Day(me,here);
                // A few dollars are missing, and the nearest place may have them.
                if(due-cash<=80 && free>0 && Small(here,CollectorLeft,Device("door",1.1f)) is {} quick) return new(quick.id,quick.text,quick.icon,quick.at,$"${due-cash} short. {leaves}",0,0,true);
                // He takes every dollar, but no fuel.
                if(cash<due && clock.CurrentDay<CampaignRules.LastMorning && fuelLack>0 && Orders()) return new("dry",$"Order a fuel can on the radio: ${Price(canWare)}",HudIcon.Can,Device("radio",.4f),$"${due-cash} short. What you buy now he cannot take");
                if(cash>0) return new("pay/now",$"Pay the collector ${Mathf.Min(cash,due)}",HudIcon.Coin,table,cash<due ? $"${due-cash} short. Sell what you have" : leaves,Mathf.Min(cash,due),due,true);
                if(PriceOnBench()>0 && VanFits(benchPrefab) && !SlipOnBench && pressed) return new("sell/bench",$"Sell {Named(benchPrefab)}: ${PriceOnBench()}",HudIcon.Coin,bench,$"The collector wants ${due}. {leaves}",0,0,true);
                // There is nothing to give him, and the day is too short to stand and wait for it.
            }
            return clock.IsNight ? Dark(me,here) : Day(me,here);
        }

        // The nearest relic that he can still bring home and sell before dawn: round the trees and the rocks he makes a good three metres
        // of the straight way in a second. Whoever is on his way is not called back because of a detour.
        const float Brave=70;
        LootItem Glow(Vector3 here,Vector3 door)
        {
            LootItem best=null;
            float left=clock.PhaseTimeRemaining,near=400;
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled || !Is(item,Relics)) continue;
                var at=item.transform.position;
                float way=Vector3.Distance(here,at);
                if(way<near && (item==glowing || Vector3.Distance(at,door)<(On(GoneTonight) && clock.CurrentDay==1 && FirstGame ? 130 : Brave)) && way+Vector3.Distance(at,door)<(item==glowing && !AtHome(here) ? 5.2f*(left-2) : 3.2f*(left-12))) { near=way; best=item; }
            }
            return glowing=best;
        }

        // The nearest place nobody has searched, and preferably one that does not lead away from the cabin. He sticks to one until another
        // is much nearer. With the cart it is better one beside a road.
        int NextSpot(Vector3 here,bool parts=false,bool drums=false)
        {
            var home=Home.transform.position;
            var barrow=scenery.Cart;
            bool rolling=barrow && CargoBoards<CartBoards && (CartTaken || CargoBoards>0) && (barrow.position-here).sqrMagnitude<20*20;
            float Way(int i) => Vector3.Distance(here,Spots[i].at)+.3f*Vector3.Distance(home,Spots[i].at)+(rolling && !drums && !Wayside(i) ? 70 : 0)+
                // Drums hold a can for certain, and nothing else.
                (Spots[i].kind==SpotKind.Fuel ? drums ? -130 : parts || LastHour ? 400 : fuelLack>0 ? -90 : 90 : 0);
            int best=-1;
            float near=float.MaxValue;
            for(int i=0;i<Spots.Count;i++)
            {
                if(Searched(i)) continue;
                float d=Way(i);
                if(d<near) { near=d; best=i; }
            }
            if(target>=0 && target<Spots.Count && !Searched(target) && !(parts && Spots[target].kind==SpotKind.Fuel) && !(drums && Spots[target].kind!=SpotKind.Fuel) && Way(target)<near+28) return target;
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
