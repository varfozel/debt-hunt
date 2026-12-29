using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // Things that fit no pocket: lifted with both arms, set down on free ground.
    public sealed partial class CampaignState
    {
        static readonly Collider[] beside=new Collider[24];
        static readonly float[] around={0,-30,30,-60,60,-95,95,-140,140,180};

        // Free ground for it before him, else beside him, else behind him. False: there is none, and `at` is the ground under his feet.
        // Its front looks at him, so the side without a front stands against the wall he faces.
        internal static bool Room(Transform who,Vector3 ahead,LootItem item,out Vector3 at,out Quaternion turn)
        {
            var box=item.GetComponent<BoxCollider>();
            var size=box ? box.size : Vector3.one*.6f;
            var half=size*.5f;
            float rest=Rest(item);
            var feet=who.position;
            ahead=Vector3.ProjectOnPlane(ahead,Vector3.up).normalized;
            if(ahead==Vector3.zero) ahead=Vector3.forward;
            foreach(float angle in around)
            {
                var way=Quaternion.AngleAxis(angle,Vector3.up)*ahead;
                for(float reach=.5f+half.z;reach<1.4f+half.z;reach+=.35f)
                {
                    var chest=feet+Vector3.up;
                    if(Physics.Raycast(chest,way,reach+half.z,~0,QueryTriggerInteraction.Ignore)) break;
                    if(!Physics.Raycast(chest+way*reach,Vector3.down,out var under,2.2f,~0,QueryTriggerInteraction.Ignore) ||
                        under.normal.y<.8f || Mathf.Abs(under.point.y-feet.y)>.75f || under.collider.GetComponentInParent<LootItem>()) continue;
                    turn=Quaternion.FromToRotation(Vector3.up,under.normal)*Quaternion.LookRotation(way);
                    if(!Vacant(under.point,turn,half,who,item.transform) || Active && Active.InWay(under.point,turn,item)) continue;
                    at=under.point+Vector3.up*rest;
                    return true;
                }
            }
            turn=Quaternion.LookRotation(ahead);
            at=(Physics.Raycast(feet+Vector3.up*.3f,Vector3.down,out var floor,60,~0,QueryTriggerInteraction.Ignore) ? floor.point : feet)+Vector3.up*rest;
            return false;
        }

        // Nothing stands where a box of this size would stand.
        static bool Vacant(Vector3 floor,Quaternion turn,Vector3 half,Transform who=null,Transform self=null)
        {
            var body=new Vector3(half.x,Mathf.Max(.05f,half.y-.06f),half.z);
            int n=Physics.OverlapBoxNonAlloc(floor+turn*Vector3.up*(half.y+.07f),body,beside,turn,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(beside[i] is not TerrainCollider && !(who && beside[i].transform.IsChildOf(who)) && !(self && beside[i].transform.IsChildOf(self))) return false;
            return true;
        }

        internal void NoRoom(GameObject actor) => Tell(actor,"There is no room for it here.",3);

        // What it says to the one who looks at it. Null: an ordinary thing for a pocket.
        internal string DescribeHeavy(LootItem item)
        {
            string prefab=item.Prefab;
            if(CampaignRules.MachineFor(prefab)!=CampaignRules.Craft.None)
                return $"[E] {(item.Heavy ? "Lift" : "Take")} {Named(prefab)}. It belongs on your workbench";
            if(!item.Heavy) return null;
            if(CampaignRules.CraftOf(prefab)==CampaignRules.Craft.None) return $"[E] Lift {Named(prefab)}: ${Price(prefab,item.mended)}";
            CampaignRules.Unpack(item.mended,out int done,out _,out int cracks);
            if(cracks>1) return $"[E] Lift {Named(prefab)}. Only good for parts";
            return done>=CampaignRules.Whole ? $"[E] Lift {Named(prefab)}. {(prefab==CampaignRules.Strongbox ? "Open" : "Mended")}, ${Price(prefab,item.mended)}" :
                $"[E] Lift {Named(prefab)}. As found ${Price(prefab,item.mended)}, {(prefab==CampaignRules.Strongbox ? "opened" : "mended")} ${Price(prefab,CampaignRules.Pack(CampaignRules.Whole,0,cracks))}";
        }

        string DescribeCart(PlayerInventory inv,LootItem held)
        {
            if(CartTaken && CartPuller==inv.transform) return "[E] Let go of the cart"+DescribeNoise();
            int need=held ? CampaignRules.Boards(held.Prefab) : 0,taken=CargoBoards,room=CartBoards;
            if(held && taken+need<=room)
                return held.StackCount>1 ? "Mushrooms are better off in your pocket" :
                    $"[E] Put {Named(held.Prefab)} on the cart ({taken} of {room}){(need>1 ? $". It takes {need} boards" : "")}{(CampaignRules.Fragile(held.Prefab) ? ". Fragile" : "")}{(held.Heavy ? "" : $"\n[{inv.Pocket+1}] Empty your hand to pull it")}";
            if(held && held.Heavy) return $"No room on the cart. {taken} of {room} boards are taken";
            if(CartTaken) return "Somebody is pulling the cart. Walk behind it and push"+DescribeStrap();
            return CargoCount==0 ? "[E] Pull the cart" : $"[E] Pull the cart ({taken} of {room}). R takes {Named(Loaded(Word("cart").Split(';')[Mathf.Min(scenery.Aimed(),CargoCount-1)],out _))} off"+DescribeStrap();
        }

        // With both arms full a door can still be pushed open, and the thing can be laid where it belongs.
        static bool Armful(WorldDevice.Action action) => action is WorldDevice.Action.Door or WorldDevice.Action.Cart or WorldDevice.Action.Sale or
            WorldDevice.Action.Truck or WorldDevice.Action.Map or WorldDevice.Action.Note or WorldDevice.Action.Collector or WorldDevice.Action.Mast;
        internal bool Busy(GameObject actor,WorldDevice device)
        {
            if(Armful(device.action) || !actor.TryGetComponent<PlayerInventory>(out var inv) || !inv.Carried) return false;
            if(Owner) Tell(actor,"Your arms are full. G puts it down.",3);
            else CampaignHud.Say("Your arms are full. G puts it down.",3);
            return true;
        }
    }
}
