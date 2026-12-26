using Mirror;
using UnityEngine;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // A night indoors is not wasted: what was found by day can be fixed up at the workbench. Three blows, each good one adds a fifth of
    // the price, and every bad one rings through the forest.
    public sealed partial class CampaignState
    {
        // The hammer lies ready, so R means the bench and not the cart beside it.
        internal bool AtBench => CampaignToil.Bench || asked && asked.action==UseType.Sale && Time.unscaledTime<askedAt+.25f;
        internal int Fixed(LootItem item) => item ? Mathf.Clamp(item.mended,0,CampaignRules.Blows) : 0;
        static bool Mendable(LootItem item) => item && item.mended==0 && item.CanBeSold && CampaignRules.Mendable(Clean(item));
        static bool Many(string prefab) => prefab is "Loot_OldTools" or "Loot_Boots" or "Loot_Antlers" or "Loot_Glasses";

        // The second line of the prompt.
        string DescribeMending(LootItem held,int now)
        {
            if(!Mendable(held)) return "";
            int best=CampaignRules.Mended(held.TotalValue,CampaignRules.Blows)*(Is(held,DoubleToday) ? 2 : 1);
            return best>now ? $"\n[R] Fix {(Many(Clean(held)) ? "them" : "it")} up first: worth up to ${best}" : "";
        }

        LootItem onBench;
        void TryMend()
        {
            var inv=PlayerInventory.LocalInventory;
            if(!inv || !Live || CampaignToil.On || !Mendable(inv.SelectedItem)) return;
            onBench=inv.SelectedItem;
            CampaignToil.BeginBench("Fix up "+Named(Clean(onBench)),asked.transform.position+Vector3.up);
        }

        // Three blows are done, or he has gone away in the middle.
        internal void Mended(int good)
        {
            var inv=PlayerInventory.LocalInventory;
            int slot=PlayerInventory.SlotCount;
            while(--slot>=0) if(inv && onBench && inv.GetSlot(slot)==onBench) break;
            if(slot<0) return;
            if(NetworkClient.active) CmdMend((byte)slot,onBench.netId,(byte)good);
            else Mend(inv,slot,good);
        }

        [Command(requiresAuthority=false)]
        void CmdMend(byte slot,uint expected,byte good,NetworkConnectionToClient sender=null)
        {
            if(!sender?.identity || !sender.identity.TryGetComponent<PlayerInventory>(out var inv) || slot>=PlayerInventory.SlotCount) return;
            var item=inv.GetSlot(slot);
            if(item && item.netId==expected) Mend(inv,slot,good);
        }

        void Mend(PlayerInventory inv,int slot,int good)
        {
            var item=inv.GetSlot(slot);
            if(!ownsCampaign || !Live || !Mendable(item) || inv.GetComponent<PlayerHealth>().IsDead ||
                !devices.TryGetValue(Home.Socket("sale"),out var bench) || !Near(inv.gameObject,bench,5)) return;
            good=Mathf.Clamp(good,0,CampaignRules.Blows);
            item.mended=good>0 ? good : -1;
            if(good>0) Sound("bench_done",bench.transform.position+Vector3.up,.8f,18);
            Tell(inv.gameObject,good switch
            {
                0 => "It looks no better than before.",
                CampaignRules.Blows => $"Good as new. Now worth ${Worth(item)}.",
                _ => $"Better than before. Now worth ${Worth(item)}."
            },5);
            dirty=true;
        }

        internal void Clang(bool good)
        {
            if(NetworkClient.active) CmdClang(good);
            else Hammered(PlayerHealth.LocalPlayer ? PlayerHealth.LocalPlayer.gameObject : null,good);
        }
        [Command(requiresAuthority=false)]
        void CmdClang(bool good,NetworkConnectionToClient sender=null) { if(sender?.identity) Hammered(sender.identity.gameObject,good); }

        void Hammered(GameObject actor,bool good)
        {
            if(!ownsCampaign || !Live || !actor || !devices.TryGetValue(Home.Socket("sale"),out var bench) || !Near(actor,bench,5)) return;
            var at=bench.transform.position+Vector3.up;
            Sound(good ? "bench_hit" : "bench_miss",at,good ? .8f : 1,good ? 26 : 70);
            NoiseSystem.EmitNoise(at,good ? 12 : 45,"Repair");
        }
    }
}
