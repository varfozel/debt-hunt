using System;
using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The cabin: generator, fence, shop, stove, doors.
    public sealed partial class CampaignState
    {
        internal const string Fuel="base/fuel",Power="base/on",Hostage="base/hostage";
        float fuel;
        int parcels;

        void RestoreBase()
        {
            fuel=data.fuel>=0 ? data.fuel : CampaignRules.FuelAtStart(Signed);
            SetLevel(Fuel,Mathf.Ceil(fuel));
            hunt.Fence();
        }

        void BaseAtDawn()
        {
            if(On(Hostage) && !CampaignRules.IsVisit(clock.CurrentDay))
            {
                SetLevel(Hostage,0);
                Say("The generator is back in its place.");
            }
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
            hunt.Fence();
            Sound(cue ?? (on ? "generator_start" : "generator_stop"),scenery.GeneratorPosition,cue==null ? .9f : 1,cue==null ? 45 : 60);
        }

        void TickBase(float dt)
        {
            if(!On(Power)) return;
            Burn((CampaignRules.FuelPerSecond+(Working ? CampaignRules.WorkFuel : 0))*dt);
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
            var inv=actor.GetComponent<PlayerInventory>();
            // Whoever has a can in his pocket wants to fill up, he need not take it into his hand first. With a full tank it keeps nobody from the switch.
            if(inv.SelectedItem is CanisterItem && On(Power) && fuel>CampaignRules.TankSize-10) { Tell(actor,"The tank is full."); return; }
            int can=CanSlot(inv);
            if(can>=0 && fuel<=CampaignRules.TankSize-10)
            {
                inv.ServerConsume(can);
                fuel=Mathf.Min(CampaignRules.TankSize,fuel+CampaignRules.CanisterFuel);
                SetLevel(Fuel,Mathf.Ceil(fuel));
                Sound("pour",scenery.GeneratorPosition,.8f,16);
                return;
            }
            if(On(Line)) { Tell(actor,"The fuel line is bitten through. Mend it first."); return; }
            if(!On(Power) && fuel<=0) { Tell(actor,"The tank is empty. You need a fuel can."); return; }
            Switch(!On(Power));
        }

        // --- parcels ----------------------------------------------------------------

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
            if(bite>0) TellAchievement(actor,Perk.Herbalist);
            else Tell(actor,"A hot brew. That's better.");
        }

        // --- doors ----------------------------------------------------------------

        void UseDoor(WorldDevice device,GameObject actor)
        {
            if(On(device.id+"/broken")) { Tell(actor,"The door is off its hinges. Mending it takes a spare part."); return; }
            Set(device,device.opened);
            if(device.opened && device==HomeDoor) opener=actor;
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

        internal void BreakDoor(WorldDevice door)
        {
            Set(door,false);
            SetLevel(door.id+"/broken",1);
            Sound("door_break",door.transform.position,1,60);
        }
    }
}
