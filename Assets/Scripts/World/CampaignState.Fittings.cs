using UnityEngine;

namespace DebtHunt.World
{
    // What the radio sends: supplies at once, a machine for the workbench with the next dawn. And the cans on the wire.
    public sealed partial class CampaignState
    {
        internal const int FirstFitting=100;
        const string CansToday="shop/cans",TraderSold="trader/can";

        // In place: nobody has to buy it any more. A machine that was ordered or stands in the yard counts as bought.
        internal bool Fitted(int i)
        {
            var f=CampaignRules.Fittings[i];
            if(f.own) return PlayerInventory.LocalInventory && PlayerInventory.LocalInventory.HasBackpack; // the screen asks for its own player
            return On(f.id) || f.prefab!=null && (Machine(CampaignRules.MachineFor(f.prefab)) || AtHand(f.prefab));
        }
        internal bool Ordered(int i) => CampaignRules.Fittings[i].prefab!=null && On(CampaignRules.Fittings[i].id);
        internal bool Offers(int i) => !Signed.Has(Clause.FuelOnly) && Sends(i);
        bool Sends(int i) => CampaignRules.Fittings[i].prefab is not string prefab || prefabs.ContainsKey(prefab);

        // Brought home already, but not bolted on yet.
        bool AtHand(string prefab)
        {
            foreach(var item in LootItem.All)
                if(Is(item,prefab) && (item.IsInInventory || Fenced(item.transform.position))) return true;
            return false;
        }

        void Fit(int i,GameObject actor)
        {
            if(!ownsCampaign || !Live || i<0 || i>=CampaignRules.Fittings.Length || !actor || actor.GetComponent<PlayerHealth>().IsDead ||
                !devices.TryGetValue(Home.Socket("radio"),out var radio) || !Near(actor,radio,4.5f)) return;
            var f=CampaignRules.Fittings[i];
            var inv=actor.GetComponent<PlayerInventory>();
            if(!Offers(i) || (f.own ? inv.HasBackpack : Fitted(i))) return;
            if(game.CurrentMoney<f.price) { Tell(actor,$"You are ${f.price-game.CurrentMoney} short."); return; }
            if(f.prefab!=null && clock.CurrentDay>=CampaignRules.Nights) { Tell(actor,"“Tomorrow? For you there is no tomorrow.” Nobody sends a machine that late."); return; }
            game.SpendMoney(f.price);
            if(f.own)
            {
                inv.ServerGiveBackpack();
                Sound(Cue("strap","repair"),actor.transform.position+Vector3.up,.9f,14);
                Tell(actor,$"{f.name}: it is on your back. Four more slots, keys 5 to 8.",6);
                dirty=true;
                return;
            }
            SetLevel(f.id,1);
            Sound(f.prefab==null ? "repair" : "coins",Home.transform.position+Vector3.up*1.5f,.9f,30);
            Say(f.prefab==null ? f.name+": in place." : f.name+": it comes at dawn and will stand by the crate outside.");
            dirty=true;
        }

        void OrdersAtDawn()
        {
            foreach(var f in CampaignRules.Fittings)
            {
                if(f.prefab==null || !On(f.id)) continue;
                SetLevel(f.id,0);
                Deliver(f.prefab);
                Soon(6,f.name+": it came with the dawn and stands by the crate outside.",8);
            }
        }

        // --- supplies ----------------------------------------------------------------------------------

        internal int Price(int ware)
        {
            var one=CampaignRules.Shop[ware];
            return one.prefab=="Canister" ? CampaignRules.CanPrice(one.price,Signed) : one.price;
        }

        // Kept as day and number, so nothing has to be wiped at dawn.
        int CansBought => (int)Level(CansToday)/10==clock.CurrentDay ? (int)Level(CansToday)%10 : 0;
        internal bool CanToday => CansBought<CampaignRules.CansADay(crew);

        internal bool Sold(int ware) => (!CampaignRules.Shop[ware].team || crew>1) && prefabs.ContainsKey(CampaignRules.Shop[ware].prefab) &&
            (CampaignRules.Shop[ware].prefab!="Canister" ? !Signed.Has(Clause.FuelOnly) : CanToday);

        internal void Buy(int ware,GameObject actor)
        {
            if(Mirror.NetworkClient.active) CmdBuy(ware);
            else ExecuteBuy(ware,actor);
        }

        [Mirror.Command(requiresAuthority=false)]
        void CmdBuy(int ware,Mirror.NetworkConnectionToClient sender=null)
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
            string prefab=CampaignRules.Shop[ware].prefab;
            if(prefab=="Canister") SetLevel(CansToday,clock.CurrentDay*10+CansBought+1);
            Deliver(prefab);
            Say($"{CampaignRules.Shop[ware].name}: it is by the crate outside.");
            Sound("coins",radio.transform.position,.8f,16);
            dirty=true;
        }

        // --- the trader ----------------------------------------------------------------------------------

        // He has one can, once. It is cheaper than the radio's, and a long way from here.
        internal bool TraderCan => !On(TraderSold);

        // True when the one before him wants the can and not to sell.
        bool SellsCan(GameObject actor)
        {
            var inv=actor.GetComponent<PlayerInventory>();
            if(!TraderCan || Offered(inv,true,out _)>0) return false;
            int price=CampaignRules.TraderCan;
            if(game.CurrentMoney<price) { Tell(actor,$"“A can is ${price}. Come back when you have it.”"); return true; }
            var can=Give("Canister",Boards(actor.transform.position+actor.transform.forward*.6f));
            game.SpendMoney(price);
            SetLevel(TraderSold,1);
            inv.ServerTryAddItem(can,inv.SelectedSlotIndex,out _);
            Sound("coins",actor.transform.position+Vector3.up,.6f,16);
            Tell(actor,"“That was my only one. Don't ask where I got it.”",6);
            return true;
        }

        // --- cans on a wire --------------------------------------------------------------------------------

        // They need no current, and they do not care who touches them.
        float tins,tinsRest;
        void Tins(float dt)
        {
            tinsRest-=dt;
            if((tins-=dt)>0 || !On(CampaignRules.Tins)) return;
            tins=.4f;
            if(tinsRest>0) return;
            foreach(var wolf in hunt.Out)
            {
                float away=Vector3.ProjectOnPlane(wolf.transform.position-Home.transform.position,Vector3.up).magnitude;
                if(away>scenery.Ring+9 || away<scenery.Ring-3) continue;
                tinsRest=13;
                Sound("tins",wolf.transform.position+Vector3.up,1,70);
                return;
            }
        }
    }
}
