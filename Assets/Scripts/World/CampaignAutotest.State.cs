using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // What CampaignAutotest may see and prepare. The game itself never calls these members.
    public sealed partial class CampaignState
    {
        internal WorldCampaign TestData => data;
        internal IReadOnlyDictionary<string,LootItem> TestItems => spawned;
        internal IReadOnlyDictionary<string,LootItem> TestPrefabs => prefabs;
        internal IReadOnlyDictionary<string,PlayerController> TestPlayers => players;
        internal IReadOnlyDictionary<string,float> TestTimers => timers;
        internal CampaignHunt TestHunt => hunt;
        internal IReadOnlyList<string> TestCargo => cargo;
        internal float TestFuel => fuel;
        internal List<Vector3> TestWay(int site) { Rank(site); return ways[site]; }   // the road itself, from the cabin on
        internal bool TestKnocked => atDoor>0;                           // somebody has just knocked and waits

        // The same check the owner of the campaign makes before anything happens.
        internal bool TestNear(GameObject actor,string id) => devices.TryGetValue(id,out var device) &&
            (Near(actor,device) || handles.Exists(d=>d && d.id==id && Near(actor,d)));
        internal bool TestInShop(GameObject actor) => devices.TryGetValue(Home.Socket("radio"),out var radio) && Near(actor,radio,4.5f);
        internal LootItem TestGive(string prefab,Vector3 floor,int count=1) => Give(prefab,floor,count);
        internal void TestTank(float amount) { fuel=amount; SetLevel(Fuel,Mathf.Ceil(fuel)); }
        internal void TestLevel(string id,float value) => SetLevel(id,value);
        internal bool TestDropsAgain(string id) => data.collected.Contains(id);
        internal string TestKey(PlayerController player)
        {
            foreach(var pair in players) if(pair.Value==player) return pair.Key;
            return null;
        }
        // Puts something straight into a pocket, also into the one of a guest.
        internal LootItem TestHand(PlayerController who,string prefab,int count=1)
        {
            var item=Give(prefab,who.transform.position,count);
            return who.GetComponent<PlayerInventory>().ServerTryAddItem(item,who.GetComponent<PlayerInventory>().SelectedSlotIndex,out _) ? item : null;
        }
    }
}
