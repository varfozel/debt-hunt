using System;
using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The cabin: generator, fence, shop, stove, propped doors.
    public sealed partial class CampaignState
    {
        internal const string Fuel="base/fuel",Power="base/on",Hostage="base/hostage",Coil="base/coil";
        float fuel;
        int parcels;

        void RestoreBase()
        {
            fuel=data.fuel>=0 ? data.fuel : World==WorldCondition.ShortFuel ? 0 : CampaignRules.StartFuel;
            SetLevel(Fuel,Mathf.Ceil(fuel));
            hunt.Fence(On(Power));
        }

        void BaseAtDawn()
        {
            if(On(Hostage) && !CampaignRules.IsVisit(clock.CurrentDay))
            {
                SetLevel(Hostage,0);
                Say("The generator is back in its place.");
            }
            // Doors are mended and the props taken away.
            foreach(var id in levels.Keys.Where(k=>k.EndsWith("/prop") || k.EndsWith("/broken")).ToArray()) SetLevel(id,0);
        }

        void TakeGenerator()
        {
            Switch(false);
            SetLevel(Hostage,1);
        }

        void Switch(bool on,string cue=null)
        {
            if(on==On(Power)) return;
            SetLevel(Power,on ? 1 : 0);
            hunt.Fence(on);
            Sound(cue ?? (on ? "generator_start" : "generator_stop"),scenery.GeneratorPosition,cue==null ? .9f : 1,cue==null ? 45 : 60);
        }

        void TickBase(float dt)
        {
            if(!On(Power)) return;
            float use=CampaignRules.FuelPerSecond;
            if(On(Coil)) use*=.5f;
            if(clock.IsNight && On(CampaignRules.Flood)) use*=CampaignRules.FloodFuel;
            // Every wolf that leans on the wire costs fuel.
            use*=1+CampaignRules.FuelPerWolf*hunt.AtFence;
            fuel=Mathf.Max(0,fuel-use*dt);
            SetLevel(Fuel,Mathf.Ceil(fuel));
            if(fuel>0) return;
            Switch(false);
            Say("The generator has died. The fence is dead, too.",9);
        }

        internal static int CanSlot(PlayerInventory inv)
        {
            if(inv.SelectedItem is CanisterItem) return inv.SelectedSlotIndex;
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(inv.GetSlot(i) is CanisterItem) return i;
            return -1;
        }

        void UseGenerator(GameObject actor)
        {
            if(On(Hostage)) { Tell(actor,"The collector has the generator. He brings it back tomorrow."); return; }
            if(On(Choke))
            {
                SetLevel(Choke,0);
                Sound("repair",scenery.GeneratorPosition,.9f,24);
                NoiseSystem.EmitNoise(scenery.GeneratorPosition,16,"Repair");
                Tell(actor,"The fuel line is clear. Now start it again.",5);
                return;
            }
            var inv=actor.GetComponent<PlayerInventory>();
            // Whoever has a can in his pocket wants to fill up, he need not take it into his hand first. With a full tank it keeps nobody from the switch.
            if(inv.SelectedItem is CanisterItem && On(Power) && fuel>CampaignRules.TankSize-10) { Tell(actor,"The tank is already full."); return; }
            int can=CanSlot(inv);
            if(can>=0 && fuel<=CampaignRules.TankSize-10)
            {
                inv.ServerConsume(can);
                fuel=Mathf.Min(CampaignRules.TankSize,fuel+CampaignRules.CanisterFuel);
                SetLevel(Fuel,Mathf.Ceil(fuel));
                Sound("pour",scenery.GeneratorPosition,.8f,16);
                return;
            }
            if(Is(inv.SelectedItem,"Loot_CopperCoil") && !On(Coil))
            {
                inv.ServerConsume(inv.SelectedSlotIndex);
                SetLevel(Coil,1);
                Say("The coil is in. The generator now needs half the fuel.");
                Sound("repair",scenery.GeneratorPosition,.8f,16);
                return;
            }
            if(!On(Power) && fuel<=0) { Tell(actor,"The tank is empty. You need a fuel can."); return; }
            Switch(!On(Power));
        }

        // --- shop -----------------------------------------------------------------

        internal int Price(int ware)
        {
            int price=CampaignRules.Shop[ware].price;
            return World==WorldCondition.ShortFuel && CampaignRules.Shop[ware].prefab=="Canister" ? price*2 : price;
        }

        internal bool Sold(int ware) => (!CampaignRules.Shop[ware].team || crew>1) && prefabs.ContainsKey(CampaignRules.Shop[ware].prefab);

        internal void Buy(int ware,GameObject actor)
        {
            if(NetworkClient.active) CmdBuy(ware);
            else ExecuteBuy(ware,actor);
        }

        [Command(requiresAuthority=false)]
        void CmdBuy(int ware,NetworkConnectionToClient sender=null)
        {
            if(sender?.identity) ExecuteBuy(ware,sender.identity.gameObject);
        }

        void ExecuteBuy(int ware,GameObject actor)
        {
            if(ware>=FirstFitting) { Fit(ware-FirstFitting,actor); return; }
            if(!ownsCampaign || !Live || ware<0 || ware>=CampaignRules.Shop.Length || !Sold(ware) || !actor ||
                actor.GetComponent<PlayerHealth>().IsDead ||
                !devices.TryGetValue(Home.Socket("radio"),out var radio) || !Near(actor,radio,4.5f)) return;
            int price=Price(ware);
            if(game.CurrentMoney<price) { Tell(actor,$"You are ${price-game.CurrentMoney} short."); return; }
            game.SpendMoney(price);
            Deliver(CampaignRules.Shop[ware].prefab);
            Say($"{CampaignRules.Shop[ware].name}: it is by the crate outside.");
            Sound("coins",radio.transform.position,.8f,16);
            dirty=true;
        }

        // Parcels go around the crate beside the fire, never on top of one another and never into the fire.
        void Deliver(string prefab)
        {
            for(int i=0;i<24;i++)
            {
                int n=parcels++;
                float angle=(n%8)*45*Mathf.Deg2Rad,r=1.05f+(n/8%3)*.55f;
                var at=scenery.CratePosition+new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r);
                if(!Ground(at,out var floor)) continue;
                if(spawned.Values.Any(x=>x && !x.IsInInventory && (x.transform.position-floor).sqrMagnitude<.3f) || !Free(floor)) continue;
                Give(prefab,floor);
                return;
            }
            Give(prefab,scenery.CratePosition+Vector3.up);
        }

        // Nobody reaches what lies inside the stones of the fire or under a log.
        static readonly Collider[] solids=new Collider[16];
        static bool Free(Vector3 floor)
        {
            int n=Physics.OverlapSphereNonAlloc(floor+Vector3.up*.31f,.29f,solids,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(solids[i] is not TerrainCollider && !solids[i].GetComponentInParent<LootItem>() && !solids[i].GetComponentInParent<PlayerController>()) return false;
            return true;
        }

        internal bool Ground(Vector3 at,out Vector3 floor)
        {
            floor=at;
            var tile=Grid.At(at);
            if(!tile) return false;
            var ground=tile.GetComponent<TerrainCollider>();
            if(!ground.Raycast(new Ray(new Vector3(at.x,at.y+60,at.z),Vector3.down),out var hit,200)) return false;
            floor=hit.point;
            return true;
        }

        // --- stove ----------------------------------------------------------------

        static readonly Dictionary<uint,string> bites=new();
        internal static string BiteId(Component player)
        {
            uint id=player.GetComponent<NetworkIdentity>().netId;
            return bites.TryGetValue(id,out var name) ? name : bites[id]="bite/"+id;
        }
        internal int Bite(Component player) => (int)Level(BiteId(player));

        internal int BrewNeeds(PlayerController player) =>
            CampaignRules.MushroomsPerBrew-((ownsCampaign ? PerkOf(player) : CampaignProfile.Chosen)==Perk.Herbalist ? 1 : 0);

        void UseStove(GameObject actor)
        {
            var inv=actor.GetComponent<PlayerInventory>();
            var player=actor.GetComponent<PlayerController>();
            var health=actor.GetComponent<PlayerHealth>();
            if(Bite(player)==0 && health.CurrentHearts>=health.MaxHearts) { Tell(actor,"You are not hurt and not bitten. Save the mushrooms."); return; }
            int need=BrewNeeds(player);
            if(!inv.ServerConsumeUnits("forest_mushroom",need))
            {
                Tell(actor,$"A brew takes {need} mushrooms. They grow in the forest near the roads.");
                return;
            }
            Sound("brew",actor.transform.position,.8f,14);
            int bite=Bite(player);
            health.Heal(1);
            if(bite>0)
            {
                SetLevel(BiteId(player),0);
                data.cured++;
                TellAchievement(actor,Perk.Herbalist);
                Tell(actor,"The brew is bitter, but the wound no longer burns. The bite is healed.",7);
            }
            else Tell(actor,"A hot brew. That's better.");
        }

        // --- doors ----------------------------------------------------------------

        void UseDoor(WorldDevice device,GameObject actor)
        {
            string prop=device.id+"/prop";
            var inv=actor.GetComponent<PlayerInventory>();
            if(On(device.id+"/broken")) { Tell(actor,"The door is broken. It will be fixed at dawn."); return; }
            if(!device.opened && !On(prop) && Is(inv.SelectedItem,"Loot_ScrapMetal"))
            {
                inv.ServerConsume(inv.SelectedSlotIndex);
                SetLevel(prop,1);
                Sound("prop",device.transform.position,.9f,20);
                return;
            }
            if(On(prop)) SetLevel(prop,0);
            Set(device,device.opened);
            Sound("door",device.transform.position,.7f,18);
            NoiseSystem.EmitNoise(device.transform.position,7,"Door");
        }

        internal WorldDevice ShutDoorNear(Vector3 point,float within)
        {
            WorldDevice best=null;
            float limit=within*within;
            foreach(var d in devices.Values)
            {
                if(!d || d.action!=WorldDevice.Action.Door || d.opened) continue;
                float distance=(d.transform.position-point).sqrMagnitude;
                if(distance<limit) { limit=distance; best=d; }
            }
            return best;
        }

        internal bool Propped(WorldDevice door) => On(door.id+"/prop");

        internal void Bend(WorldDevice door)
        {
            SetLevel(door.id+"/prop",0);
            Sound("door_break",door.transform.position+Vector3.up,.55f,40);
            Say("The scrap metal is bent. The door won't take another attack.",7);
        }

        internal void BreakDoor(WorldDevice door)
        {
            Set(door,false);
            SetLevel(door.id+"/broken",1);
            Sound("door_break",door.transform.position,1,60);
        }
    }
}
