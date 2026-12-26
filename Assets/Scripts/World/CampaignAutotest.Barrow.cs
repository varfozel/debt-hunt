using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The handcart, as somebody uses it whom the line on the screen has sent for it. He pulls it from place to place, lays on it what the pockets
    // do not hold, and lets it stand in the yard when he goes in.
    internal sealed partial class CampaignAutotest
    {
        static readonly FieldInfo neverCart=typeof(CampaignState).GetField("stuffed",BindingFlags.NonPublic|BindingFlags.Instance);
        bool InTheShafts => State.CartTaken && State.CartPuller==Me.transform;
        bool hadShafts,carter,full_;
        float sent=-1,shafts,pulledFor,hauledAt;
        Vector3 hauledFrom;

        // What happens to the cart, into the log. It only looks.
        void Hauled()
        {
            if(told<1) { hadShafts=carter=full_=false; sent=-1; pulledFor=0; }
            if(page!=null && page.id=="cart" && page.lasted<.1f) { sent=told; Write($"cart  he is sent for it: {page.far:0} m, {page.clock} left of the day"); }
            bool now=InTheShafts;
            if(now) pulledFor+=Time.deltaTime;
            if(now==hadShafts) return;
            hadShafts=now;
            var cart=State.Scenery.Cart.position;
            if(now)
            {
                carter=true;
                shafts=pulledFor;
                hauledFrom=cart;
                hauledAt=told;
                Write($"cart  he takes the shafts{(sent>=0 ? $" {told-sent:0} s after he was sent" : "")}, {Flat(cart,State.Home.transform.position):0} m from the cabin, {State.CargoCount} on it");
                sent=-1;
            }
            else Write($"cart  he lets go after {told-hauledAt:0} s and {Flat(cart,hauledFrom):0} m, {Flat(cart,State.Home.transform.position):0} m from the cabin, {State.CargoCount} on it, {(Day.IsNight ? "night" : $"{Day.PhaseTimeRemaining:0} s left of the day")}");
        }

        WorldDevice Barrow_ => Device(State.Key(Kind.Settlement,"cart"));

        // The free hand for the shafts, or the thing that is to be put on the boards.
        void RightHand(bool thing)
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var item=Bag.GetSlot(i);
                if(thing ? item && item.StackCount<2 && ForSale(item) : !item) { Bag.SelectSlot(i); return; }
            }
        }
        bool Loose()
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(Bag.GetSlot(i) is LootItem item && item && item.StackCount<2 && ForSale(item) && State.Worth(item)>0) return true;
            return false;
        }

        // Nobody tells him this, but whoever has fetched a cart takes it along.
        IEnumerator Hauls(CampaignState.Goal goal)
        {
            var cart=State.Scenery.Cart;
            if(!cart || !self.cart || goal.id is "cart" or "load") return null;
            float home=Flat(Feet,State.Home.transform.position),stands=Flat(cart.position,State.Home.transform.position);
            if(InTheShafts) return home<16 && !goal.id.StartsWith("search/",StringComparison.Ordinal) ? Parks() : null;
            if(!carter || State.CartTaken || Day.IsNight) return null;
            float way=Flat(Feet,cart.position),left=Day.PhaseTimeRemaining;
            if(way<6 && State.CargoBoards<State.CartBoards && home>14 && Full && Loose()) return Shafts("puts it on the cart",true);
            bool onward=goal.id.StartsWith("search/",StringComparison.Ordinal) && goal.at is Vector3 there && Flat(there,cart.position)>18;
            if(onward && left<way/4+stands/2.4f+45) return null;
            if(Full)
            {
                if(way<16 && !full_ && goal.id.StartsWith("home",StringComparison.Ordinal)) { full_=true; Write($"cart  it stays behind, {stands:0} m from the cabin with {State.CargoCount} on it: he has no free hand for the shafts"); }
                return null;
            }
            if(way<16 && (onward || goal.id.StartsWith("home",StringComparison.Ordinal) && home>14)) return Shafts("takes the shafts",false);
            // It stands out there with a load on it, and there is time.
            if(onward && State.CargoCount>0 && stands>14 && left>way/4+stands/2.4f+70) return Shafts("goes back for the cart",false);
            return null;
        }

        // Back to where it stood when he came. With the shafts in his hands he would walk into the cabin, and the cart with him.
        IEnumerator Parks()
        {
            var stand=State.Scenery.CartStand().at;
            if(Flat(Feet,stand)>3) yield return March(stand,2.2f,null,40);
            yield return Shafts("lets it stand in the yard",false);
        }

        IEnumerator Shafts(string what,bool thing)
        {
            page.pressed+=what+"; ";
            yield return Touch(Barrow_,()=>RightHand(thing));
            if(halted is "" or "wolf" or "dead" or "over") yield break;
            Write($"      the cart: {halted}");
            carter=halted is not ("no way" or "too long" or "out of reach");
        }
    }
}
