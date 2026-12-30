using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        const string LampGood="Loot_Lamp",LampDecision="first/lamp",SkipLamp="first/departed",KeepLamp="first/keep";
        WorldDevice gateLamp;
        bool LampOffered => gateLamp && clock && clock.CurrentDay==1 && !clock.IsNight && !Meeting && !Seasoned && !On(LampDecision);

        // One handle on every peer. Only the host turns the display into money or an inventory item.
        void BindGateLamp()
        {
            var gate=scenery.Gates[0];
            var at=gate.position+gate.rotation*new Vector3(2.15f,0,-2.2f);
            if(Ground(at,out var floor)) at=floor;
            var stand=CampaignKit.Place("DH_CRATE_LOST_V01",session.transform,at,gate.rotation);
            float top=CampaignScenery.LocalBounds(stand).max.y;
            var lamp=CampaignKit.Place("DH_STORM_LAMP_V01",stand,at,gate.rotation,1.25f);
            lamp.localPosition=Vector3.up*(top-CampaignScenery.LocalBounds(lamp).min.y*lamp.localScale.y);
            gateLamp=Offer(stand.gameObject,Home,"firstLamp",WorldDevice.Action.GateLamp);
            stand.gameObject.SetActive(false);
        }

        void ShowGateLamp()
        {
            if(gateLamp && gateLamp.gameObject.activeSelf!=LampOffered) gateLamp.gameObject.SetActive(LampOffered);
        }

        void DecideLamp(GameObject actor,bool keep)
        {
            if(!LampOffered || !actor.TryGetComponent<PlayerInventory>(out var inv) || inv.Carried) return;
            int price=Price(LampGood,0);
            if(keep)
            {
                var item=Give(LampGood,gateLamp.transform.position);
                if(!inv.ServerTryAddItem(item,inv.SelectedSlotIndex,out _))
                {
                    item.OnSold();
                    Tell(actor,"Free a pocket to keep the lamp.");
                    return;
                }
            }
            else
            {
                Earn(price);
                SoldSomething();
                Track(actor,gold:price);
                Happens(Tale.Sold,actor,Named(LampGood),price);
            }
            SetLevel(LampDecision,keep ? 2 : 1);
            ShowGateLamp();
            Sound(keep ? "crate" : "coins",gateLamp.transform.position,1,12);
            Say(keep ? "Lamp kept. Take it to the bench for parts or sell it later." :
                $"Lamp sold for ${price}. ${game.CurrentMoney} in the cash box.",5);
        }

        const string Trial="first/raid",Tools="first/tools";
        bool Teaching => clock.CurrentDay==1 && On(Trial);

        void SetOutTools()
        {
            if(Seasoned || On(Trial) || clock.IsPermanentNight) return;
            var gate=scenery.Gates[0];
            var at=gate.position+gate.rotation*new Vector3(1.3f,0,-3.2f);
            if(!Ground(at,out var floor)) return;
            if(!Place(Tools,"Loot_OldTools",Clear(floor,prefabs["Loot_OldTools"]))) return;
            // Save the loose item under its unique ID even if nobody picks it up.
            data.Take(Tools);
            SetLevel(Trial,1);
            Soon(11,"Old tools by the gate. Watch what the wolf takes, or shine your light in its eyes at the wire.",8);
        }

        bool TrialTarget(out Vector3 at)
        {
            at=default;
            if(!spawned.TryGetValue(Tools,out var tools) || !tools || tools.IsInInventory) return false;
            at=tools.transform.position;
            return Fenced(at) && !Indoors(at);
        }

        internal static bool Inspectable(string id) => Rules.CraftOf(id)!=Rules.Craft.None ||
            Rules.MachineFor(id)!=Rules.Craft.None || Rules.PartsIn(id)>0;

        internal string Inspect(LootItem item)
        {
            string id=item.Prefab;
            int state=item.mended,price=Price(id,state),need=Rules.PartsFor(id);
            if(Diagnosis(id,state) is string report) return report;
            string name=Title(id);
            var craft=Rules.CraftOf(id);
            var machine=Rules.MachineFor(id);
            if(machine!=Rules.Craft.None)
            {
                string use=machine switch
                {
                    Rules.Craft.Metal => "Repairs metal goods and opens strongboxes",
                    Rules.Craft.Electric => "Repairs televisions, stoves and projectors",
                    _ => "Repairs registers, clocks and busts"
                };
                return $"{name}  /  Workshop equipment\n{use}\n"+(Machine(machine) ? "Already installed" : $"Bolt to the bench for {Counted(need)}");
            }
            if(id==Rules.RadioGoods && Rules.WorkState(state)%128>=Rules.Whole)
                return $"Radio  /  Clear signal  /  ${price}\n[Shift + X] At the bench, recover its power module";
            var spare=Rules.Salvage(id,state);
            if(craft==Rules.Craft.None && spare!=Rules.Spare.None && state==0)
                return $"{name}  /  ${price}\n[Shift + X] Dismantle at the bench for {Rules.PartName(spare)}";
            if(craft==Rules.Craft.None)
                return $"{name}  /  ${price} each\nAt the bench: sell or scrap for {Counted(Rules.PartsIn(id))} each.";
            Rules.Unpack(state,out int done,out int quality,out int cracks);
            if(cracks>1) return $"{name}  /  Ruined\nOnly useful for parts.";
            bool box=id==Rules.Strongbox;
            string wear=cracks>0 ? "  /  Cracked" : "";
            if(done>=Rules.Whole) return $"{name}  /  {(box ? "Open" : Rules.GradeName(quality)+" work")}{wear}\nReady to sell for ${price}.";
            int full=Price(id,Rules.Pack(Rules.Whole,0,cracks));
            string space=Rules.Boards(id)==1 ? "1 cart space" : $"{Rules.Boards(id)} cart spaces";
            if(Rules.Fragile(id)) space+=", fragile";
            string condition=done>0 ? $"{done}% complete" : box ? "Locked" : "Broken";
            string parts=done>0 ? "" : $"  /  {Counted(need)}";
            return $"{name}  /  {condition}{wear}  /  {space}\nSell now ${price}  /  {(box ? "Opened" : "Mended")} ${full}\n{Title(MachineOf(craft))} ({(Machine(craft) ? "installed" : "needed")}){parts}  /  power";
        }
    }
}
