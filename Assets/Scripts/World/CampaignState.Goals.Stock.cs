using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // What the goals reckon with: what he can turn into money, how many parts that takes, how much fuel he has, and what lies where.
    public sealed partial class CampaignState
    {
        readonly bool[] owned=new bool[4];          // by craft: the machine is on the bench or on its way to it
        readonly int[,] stands=new int[8,4];         // heavy pieces by place and craft, as far as nobody has worked on them
        readonly bool[] brings=new bool[8];         // a machine he needs still stands there
        int lack;                                   // parts that are missing for what waits, for the machines and for what the night breaks
        bool starved;                               // what waits at home for the next night has no parts
        int waits;                                  // pieces at home that could be mended
        int hope;                                   // and what they would bring
        // The last morning before the debt is paid: only what still turns into money counts, no fuel and no parts.
        bool LastHour => clock.CurrentDay>=CampaignRules.LastMorning && !game.IsDebtPaid;
        int mendedHome;                             // what the collector gives for what is mended and stands at home
        int pocketParts;
        float fuelLack;                             // for tonight, with every can he has. Below zero: he has enough
        LootItem piece_;                            // the piece he was sent to last
        WorldDevice crate;

        int PocketParts => pocketParts;
        bool Has(Craft craft) => craft!=Craft.None && owned[(int)craft];

        void TakeStock(PlayerInventory inv)
        {
            int day=clock.CurrentDay;
            for(int c=1;c<4;c++) owned[c]=Machine((Craft)c);
            System.Array.Clear(stands,0,stands.Length);
            System.Array.Clear(brings,0,brings.Length);
            // What he brings home tomorrow needs parts, too: a machine and two pieces at least.
            int needs=day<CampaignRules.Nights ? 4 : 1,cans=0;
            pocketParts=0;
            void Own(string prefab)
            {
                int c=(int)CampaignRules.MachineFor(prefab);
                if(c==0 || owned[c]) return;
                owned[c]=true;
                needs+=CampaignRules.PartsFor(prefab);
            }
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(!item) continue;
                if(item is CanisterItem) cans++;
                Own(item.Prefab);
                if(Scraps(item)) pocketParts+=CampaignRules.PartsIn(item.Prefab)*item.StackCount;
            }
            string load=Word("cart");
            string[] words=load.Length==0 ? System.Array.Empty<string>() : load.Split(';');
            foreach(string word in words) Own(Loaded(word,out _));
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && CampaignRules.MachineFor(item.Prefab)!=Craft.None && Fenced(item.transform.position)) Own(item.Prefab);

            waits=hope=mendedHome=0;
            int soon=On(Line) && !On(Hostage) ? LineParts : 0;
            needs+=soon;
            if(Broken) { soon++; needs++; }
            int raw=0,rawest=0;
            void Count_(string prefab,int mended,bool home)
            {
                var craft=CampaignRules.CraftOf(prefab);
                if(craft==Craft.None) return;
                CampaignRules.Unpack(mended,out int done,out _,out int cracks);
                if(cracks>1) return;
                if(done>=CampaignRules.Whole) { if(home) mendedHome+=CampaignRules.Pledged(Price(prefab,mended)); return; }
                if(home) { int now=Price(prefab,mended); raw+=now; rawest=Mathf.Max(rawest,now); }
                if(!Has(craft)) return;
                if(done==0) needs+=CampaignRules.PartsFor(prefab);
                if(!home) return;
                waits++;
                if(done==0) soon+=CampaignRules.PartsFor(prefab);
                hope+=Price(prefab,CampaignRules.Whole);
            }
            foreach(string word in words) Count_(Loaded(word,out int mended),mended,CartHome);
            if(benchWord.Length>0) Count_(Loaded(benchWord,out int lies),lies,true);
            foreach(var item in LootItem.All)
            {
                if(!item || item.IsInInventory && item!=arms || !item.isActiveAndEnabled) continue;
                var at=item.transform.position;
                if(item is CanisterItem) { if(Fenced(at)) cans++; continue; }
                if(!CampaignRules.Heavy(item.Prefab) && CampaignRules.MachineFor(item.Prefab)==Craft.None) continue;
                if(Fenced(at)) { Count_(item.Prefab,item.mended,true); continue; }
                int site=SiteAt(at);
                if(site<1) continue;
                var craft=CampaignRules.CraftOf(item.Prefab);
                if(craft!=Craft.None) { if(CampaignRules.WorkState(item.mended)<8192*2) stands[site,(int)craft]++; }
                else if(Wanted(item.Prefab) && !Has(CampaignRules.MachineFor(item.Prefab))) brings[site]=true;
            }
            for(int c=1;c<4;c++) if(owned[c] && !Machine((Craft)c)) soon=Mathf.Min(soon,3)+CampaignRules.MachineParts;
            lack=LastHour ? 0 : needs-Parts-pocketParts;
            starved=!LastHour && soon>0 && Parts+pocketParts<Mathf.Min(soon,4);
            fuelLack=On(Hostage) || LastHour ? 0 : TonightNeeds-Level(Fuel)-cans*CampaignRules.CanisterFuel;
            // The payment is near and the box too empty for it: then even what is broken goes, but only if that is enough. Otherwise he
            // would give away for twenty dollars what is worth a hundred and thirty tomorrow.
            int cash=game.CurrentMoney,due=game.IsDebtPaid ? 0 : DueNow;
            bool near=CollectorHere || VisitDay==day+1 && !clock.IsNight && clock.PhaseTimeRemaining<150;
            pressed=near && cash+mendedHome<due && cash+mendedHome+Mathf.Min(raw,rawest*VanRoom)>=due;
        }

        // What is better taken apart than sold.
        static bool Scraps(LootItem item) => !CampaignRules.Heavy(item.Prefab) && CampaignRules.PartsIn(item.Prefab)>0 && CampaignRules.Raw(item.Prefab)<40;

        // The cheapest thing in his pockets that gives parts. Cheap: nothing that sells well.
        internal static LootItem ForParts(bool cheap)
        {
            var inv=PlayerInventory.LocalInventory;
            LootItem best=null;
            float least=float.MaxValue;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(!item || CampaignRules.Heavy(item.Prefab) || CampaignRules.PartsIn(item.Prefab)<1 || cheap && !Scraps(item)) continue;
                float price=CampaignRules.Raw(item.Prefab)/(float)CampaignRules.PartsIn(item.Prefab);
                if(price<least) { least=price; best=item; }
            }
            return best;
        }

        string Lacks() => waits>0 ? $"{(waits==1 ? "One piece waits" : waits+" pieces wait")} at home, and every one needs parts" : "The bench needs parts, and so does every gate";

        // What a piece from there is good for: the full price if he can mend it, less if he has to find the machine first.
        float Value(Craft craft,bool machineThere)
        {
            string prefab=craft switch {Craft.Metal => "Loot_Pump", Craft.Electric => "Loot_Stove", _ => "Loot_Clock"};
            float full=Price(prefab,CampaignRules.Whole)-(lack>0 ? 45 : 15)*CampaignRules.PartsFor(prefab),raw=Price(prefab,0);
            if(Has(craft)) return full;
            if(machineThere) return full*.85f;
            // Nothing that waits for a machine pays tomorrow's debt.
            bool tomorrow=!game.IsDebtPaid && VisitDay==clock.CurrentDay+1 && game.CurrentMoney+mendedHome+hope<DueNow;
            return tomorrow ? raw : raw+.3f*full;
        }

        // The best n of what lies there.
        float Load(int site,int n)
        {
            if(site==Den) return ValueLeft(site);
            float sum=brings[site] ? lack>0 ? 180 : 250 : 0;
            string machine=CampaignRules.MachineAt(Rank(site));
            for(int c=3;c>0;c--)
            {
                int take=Mathf.Min(n,stands[site,c]);
                sum+=take*Value((Craft)c,brings[site] && CampaignRules.MachineFor(machine)==(Craft)c);
                n-=take;
            }
            return sum;
        }

        // The piece to be loaded next: near the cart, and rather a good one. He keeps to it until it is on the boards or somebody else has it.
        LootItem Piece(int site,int room)
        {
            bool Fits(LootItem item,float range)
            {
                if(!item || item.IsInInventory || !item.isActiveAndEnabled || !CampaignRules.Heavy(item.Prefab) || CampaignRules.Boards(item.Prefab)>room) return false;
                var at=item.transform.position;
                if(Fenced(at) || !Wanted(item.Prefab) && CampaignRules.CraftOf(item.Prefab)==Craft.None || CampaignRules.WorkState(item.mended)>=8192*2) return false;
                return (at-cartAt).sqrMagnitude<range*range || site>0 && SiteAt(at)==site;
            }
            if(Fits(piece_,65)) return piece_;
            piece_=null;
            float least=float.MaxValue;
            foreach(var item in LootItem.All)
            {
                if(!Fits(item,50)) continue;
                float d=Vector3.Distance(item.transform.position,cartAt)-(Wanted(item.Prefab) ? 60 : .12f*Value(CampaignRules.CraftOf(item.Prefab),false));
                if(d<least) { least=d; piece_=item; }
            }
            return piece_;
        }

        // A crate of the big place that nobody has opened yet, near the cart. He keeps to it.
        WorldDevice Chest_(Vector3 here)
        {
            bool Shut(WorldDevice d) => d && !d.opened && d.action==WorldDevice.Action.Chest && (d.transform.position-cartAt).sqrMagnitude<48*48;
            if(Shut(crate)) return crate;
            crate=null;
            float least=float.MaxValue;
            foreach(var d in devices.Values)
            {
                if(!Shut(d)) continue;
                float way=(d.transform.position-here).sqrMagnitude;
                if(way<least) { least=way; crate=d; }
            }
            return crate;
        }

        // A small place nobody has searched, a few steps from the cart. -1: none.
        int Beside(Vector3 at)
        {
            int best=-1;
            float least=24*24;
            for(int i=0;i<Spots.Count;i++)
            {
                if(Searched(i) || (Spots[i].kind==SpotKind.Fuel ? fuelLack<=0 : lack<=0)) continue;
                float d=(Spots[i].at-at).sqrMagnitude*(i==target ? .6f : 1);
                if(d<least) { least=d; best=i; }
            }
            if(best>=0) target=best;
            return best;
        }

        // What he let fall or has just found lies at his feet. Null: nothing, or no pocket for it.
        Goal? Lost(Vector3 here)
        {
            if(free==0) return null;
            var lost=found && !found.IsInInventory && found.isActiveAndEnabled && !CampaignRules.Heavy(found.Prefab) && (found.transform.position-here).sqrMagnitude<14*14 ? found : Fallen(here);
            // Inside the ring of the cabin nothing asks for it: called back from outside he would go to and fro across the line.
            if(!lost || AtHome(lost.transform.position)) return null;
            found=lost;
            return new("gather","Take what you found",HudIcon.Pack,lost.transform.position+Vector3.up*.3f,lack>0 && Scraps(lost) ? "Taken apart at the bench it gives parts" : Debt());
        }
    }
}
