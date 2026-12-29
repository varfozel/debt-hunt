using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // What a thing says to the one who looks at it, and small services for the scenery.
    public sealed partial class CampaignState
    {
        internal IEnumerable<string> LevelIds => levels.Keys;
        internal void PathsChanged() => DoorChangedFrame=Time.frameCount;

        // The mast carries the radios until the evening of the day it announced.
        internal bool RadioOnAir => MastRuns;

        // --- prompts --------------------------------------------------------------------------

        WorldDevice asked;
        float askedAt=-1;
        string answer="";

        // The look at a thing is asked every frame, the text is built eight times a second.
        internal string Prompt(WorldDevice device)
        {
            if(device==asked && Time.unscaledTime<askedAt+.12f) return answer;
            asked=device;
            askedAt=Time.unscaledTime;
            return answer=Describe(device) ?? "";
        }

        string Describe(WorldDevice device)
        {
            var inv=PlayerInventory.LocalInventory;
            if(!inv || !game || !clock || !Live) return ""; // Nothing answers any more once the game waits for a decision.
            var held=inv.SelectedItem;
            string id=device.id;
            int tank=Mathf.CeilToInt(Level(Fuel));
            if(DescribeSiege(device,inv) is string siege) return siege;
            if(DescribeSlip(device) is string slip) return slip;
            switch(device.action)
            {
                case UseType.GateLamp: return LampOffered ? $"[E] Sell storm lamp for ${Price(LampGood,0)}\n[Shift + E] Keep it for parts or sell it later" : "";
                case UseType.Payment:
                    if(game.IsDebtPaid) return "[E] Leave the forest. You owe nothing more";
                    if(DueNow==0) return $"Nothing is due before the next visit. ${StillOwed} of the debt left";
                    if(PayAmount<=0) return "The cash box is empty. Sell what you find at the workbench";
                    return CollectorHere ? $"[E] Pay in ${PayAmount}. The collector is waiting for ${DueNow}" :
                        $"[E] Pay in ${PayAmount}. ${DueNow} still due by day {VisitDay}";

                case UseType.Sale: return DescribeBench(inv);

                case UseType.Buyer:
                {
                    int sum=Offered(inv,true,out bool all);
                    if(sum<=0 && TraderCan) return $"[E] Buy his only fuel can: ${CampaignRules.TraderCan}. For what fits a pocket he pays half";
                    return sum<=0 ? "Trader. He pays half for what fits a pocket" : all ? $"[E] Sell everything{(HasGold(inv) ? " but the gold" : "")} for ${sum}" : $"[E] Sell {Named(Clean(held))} for ${sum}";
                }

                case UseType.Door:
                    return device.opened ? "[E] Close" : On(Knocking) && device==HomeDoor ? "[E] Open. Whistle with Q first: a friend whistles back" : "[E] Open";

                case UseType.Chest: return device.opened ? "Empty" : "[E] Open the crate";

                case UseType.Safe: return DescribeSafe();
                case UseType.Find: return DescribeFind(id);
                case UseType.Spot: return DescribeSpot(device);
                case UseType.Trap: return DescribeTrap(id);
                case UseType.Bell: return On(id) ? "The bell is still swinging" : clock.IsNight ? "[E] Ring the bell. The wolf will come to it" : "[E] Ring the bell";
                case UseType.Glass: return "[E] Look through the binoculars";
                case UseType.Bunk: return DescribeBunk();

                case UseType.Generator:
                    if(held is CanisterItem && On(Power) && fuelShown>CampaignRules.TankSize-10) return $"The tank is full: {tank}%";
                    if(fuelShown<=CampaignRules.TankSize-10 && CanSlot(inv)>=0)
                    {
                        // What does not fit is lost, and he hears of it before he pours.
                        int takes=Mathf.FloorToInt(CampaignRules.TankSize-fuelShown);
                        return takes<CampaignRules.CanisterFuel-5 ? $"[E] Pour the can. The tank takes {takes} of {CampaignRules.CanisterFuel:0}" : $"[E] Pour in the fuel can. Tank at {tank}%";
                    }
                    if(On(Power)) return $"[E] Stop the generator. Tank at {tank}%";
                    return tank<=0 ? "The tank is empty. You need a fuel can" : $"[E] Start the generator. Tank at {tank}%"+(TonightNeeds>0 ? $", tonight needs {TonightNeeds}" : "");

                case UseType.Shop: return "[E] Radio: order supplies";
                case UseType.Map: return "[E] Look at the map";
                case UseType.Doorpost: return "[E] Read what is cut into the wood";
                case UseType.Note: return On("note/"+Number(id)) ? "[E] Read the note again" : "[E] Read the note";

                case UseType.Stove:
                {
                    int need=CampaignRules.MushroomsPerBrew-(CampaignProfile.Chosen==Perk.Herbalist ? 1 : 0),have=inv.CountUnits("forest_mushroom");
                    if(have<need) return $"Stove. A brew takes {need} mushrooms, you have {have}";
                    if(Bite(inv)>0) return "[E] Make a brew. It stops the bleeding";
                    var body=inv.GetComponent<PlayerHealth>();
                    return body.CurrentHearts<body.MaxHearts ? "[E] Make a brew. Gives back a heart" : "Stove. A brew closes wounds";
                }

                case UseType.Collector:
                    if(Meeting) return "";
                    if(Collector!=Call.Waiting) return "";
                    if(DueNow<=0) return "The collector. You owe him nothing today";
                    return PayAmount>0 ? $"[E] Pay ${PayAmount}. He is waiting for ${DueNow}" : $"He is waiting for ${DueNow}. The cash box is empty";

                case UseType.Saw:
                    if(On(Jam)) return "[E] Free the log";
                    if(On(id)) return $"The saw is running. ${SawWage} every twenty seconds";
                    if(!clock.IsNight) return "Saw. It pays after dark only";
                    if(On(Key(Kind.Sawmill,"done"))) return "Everything is sawn for tonight";
                    return held is CanisterItem ? $"[E] Fill it up and start it. ${SawWage*CampaignRules.SawParts} for a minute, and the whole forest will hear" :
                        "Saw. It needs a fuel can";

                case UseType.Fire:
                    if(On(id)) return "The fire is burning";
                    if(World==WorldCondition.Downpour) return "The wood is soaked through";
                    return On(Key(Kind.Camp,"burnt")) ? "No more brushwood today" : "[E] Light the fire. It can be seen from far away";

                case UseType.Kitchen when Wanted(CampaignRules.Job.Cook) && Is(held,"ForestMushroom"):
                {
                    var w=WorkToday;
                    int units=inv.CountUnits("forest_mushroom");
                    return units<w.need ? $"The pot takes {w.need} mushrooms, you have {units}" : $"[E] Put {w.need} mushrooms in the pot. Pays {WorkPay}";
                }

                case UseType.Kitchen:
                    if(On(Key(Kind.Settlement,"cooked"))) return "No rations left today";
                    var health=inv.GetComponent<PlayerHealth>();
                    return health.CurrentHearts<health.MaxHearts || Bite(inv)>0 ? "[E] Eat. Gives back a heart and stops the bleeding" : "Rations. For the wounded only";

                case UseType.Cart: return DescribeCart(inv,held);

                case UseType.Fallen: return DescribeTree();
                case UseType.Axe: return "[E] Take the axe";

                case UseType.Freight:
                    if(On(id)) return "The container is empty";
                    if(Scratches(device))
                        return Is(held,"Loot_OldTools") || held is AxeItem ? "[E] Break the seal. Something scratches inside" : "Sealed. Something scratches inside";
                    return Is(held,"Loot_OldTools") ? "[E] Break the seal. The tools won't survive it" :
                        held is AxeItem ? "[E] Break the seal. The axe won't survive it" :
                        "Sealed. You need tools or an axe";

                case UseType.Mast:
                    if(On(ListenId)) return "Quiet. Somebody is listening";
                    if(DescribeMast(held) is string runs) return runs;
                    if(clock.IsNight && !Is(held,"Loot_CopperCoil")) return "[E] Listen in for 20 seconds. You will know where the wolf is";
                    if((int)Level(id)==clock.CurrentDay+1) return "The mast is working";
                    return Is(held,"Loot_CopperCoil") ? "[E] Replace the winding" : "The winding is burned out. It needs a copper coil";

                case UseType.Truck:
                {
                    if(On(id+"/run")) return "The engine is warming up. Stay close";
                    string part=PartOf(held);
                    if(part!=null && !On(id+"/"+part)) return $"[E] Use {Named(Clean(held))} on the truck";
                    string need=Missing(id);
                    if(need.Length>0) return "Truck. It still needs: "+need;
                    return clock.CurrentDay<CampaignRules.EscapeFrom ? $"The truck runs. The road is watched until the night of day {CampaignRules.EscapeFrom}" :
                        !clock.IsNight ? "The truck runs. By day they would see you. Leave after dark" : "[E] Start it and go. Everyone has to be close";
                }

                case UseType.LadderUp: return "[E] Climb the tower";
                case UseType.LadderDown: return "[E] Climb down";
                case UseType.Lamp: return On(id) ? "[E] Put out the lamp" : "[E] Light the lamp. It can be seen from everywhere";
                default: return "";
            }
        }

        float fuelShown => ownsCampaign ? fuel : Level(Fuel);
        internal static string Clean(LootItem item) => item.name.Replace("(Clone)","");

        static bool HasGold(PlayerInventory inv)
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(Is(inv.GetSlot(i),Gold)) return true;
            return false;
        }

        int CartWorth(Vector3 bench)
        {
            var t=scenery.Cart;
            if(!t || CargoCount==0 || Vector3.Distance(t.position,bench)>13) return 0;
            int sum=0;
            foreach(string word in Word("cart").Split(';'))
            {
                string name=Loaded(word,out int mended);
                if(name!=Gold && !SlipWants(name,mended) && CampaignRules.CraftOf(name)==CampaignRules.Craft.None && prefabs.TryGetValue(name,out var model) && model.CanBeSold) sum+=Price(name,mended);
            }
            return sum;
        }

        // --- services for the scenery -------------------------------------------------------------

        // Without a collider of its own a thing gets a box around what can be seen.
        internal static void Cover(GameObject target)
        {
            var box=target.AddComponent<BoxCollider>();
            box.isTrigger=true;
            var bounds=CampaignScenery.LocalBounds(target.transform);
            box.center=bounds.center;
            box.size=bounds.size+Vector3.one*.08f;
        }

        // What an item looks like, for the boards of the cart.
        internal GameObject Look(string prefab)
        {
            if(scenery.SlipLook(prefab) is GameObject likeness) return likeness;
            if(!prefabs.TryGetValue(prefab,out var model)) return null;
            var visual=model.transform.Find("Visual");
            return visual ? visual.gameObject : null;
        }

        // The wolf touched the live wire: everyone sees it, the generator pays for it.
        internal void Zapped(Vector3 at,float costs=0)
        {
            Sound(Cue("wire_touch","zap"),at+Vector3.up,1,90);
            Startle(AtWire);
            Burn(costs);
            if(isServer) RpcZap(at);
            else scenery.Zap(at);
        }
        [ClientRpc] void RpcZap(Vector3 at) { if(scenery) scenery.Zap(at); }

        // One piece out of a stack, with a number of its own so that a saved game remembers it.
        internal LootItem Split(LootItem source,Vector3 at)
        {
            var floor=Physics.Raycast(at+Vector3.up*.3f,Vector3.down,out var hit,30,~0,QueryTriggerInteraction.Ignore) ? hit.point : at;
            return Give(Clean(source),floor);
        }
    }
}
