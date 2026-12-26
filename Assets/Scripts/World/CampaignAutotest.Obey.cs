using System;
using System.Collections;
using UnityEngine;

namespace DebtHunt.World
{
    // The newcomer with something heavy: he follows the mark with the cart, lifts, loads, bolts on, mends and sells, and all of it only because
    // the line under the clock says so.
    internal sealed partial class CampaignAutotest
    {
        bool Loaded_ => Bag.SelectedItem is LootItem one && one && CampaignRules.Heavy(one.Prefab);
        int mendedBy,soldBy;            // seconds after the start in which the first piece was mended and sold. 0: not yet

        // Null: an ordinary goal.
        IEnumerator Heaves(CampaignState.Goal goal)
        {
            if(mendedBy==0 && State.On(CampaignState.FirstMend)) { mendedBy=Mathf.Max(1,(int)told); Write($"      the first piece is mended after {Clocked(told)}, day {Day.CurrentDay}"); }
            string id=goal.id;
            if(InTheShafts && (id.StartsWith("site/",StringComparison.Ordinal) || id=="cart/home")) return Rolls(goal);
            if(InTheShafts && id is not ("cart" or "cart/back" or "home" or "push")) return Shafts("lets go of the cart",false);
            return id switch
            {
                "load" or "lay" => Loaded_ ? Sets(goal) : Lifts(goal),
                "fetch" or "fetch/cart" => Lifts(goal),
                "bolt" => Bolts(goal),
                "mend" => Mends_(goal),
                "sell/bench" => Presses(goal,KeyCode.R,true),
                "parts" => Presses(goal,KeyCode.R,false),
                _ => null
            };
        }

        IEnumerator Rolls(CampaignState.Goal goal)
        {
            doing="pulls the cart";
            page.pressed+="pulls the cart; ";
            for(int i=0;i<60 && State.Aim.id==goal.id && InTheShafts;i++)
            {
                var to=State.Aim.via ?? State.Aim.at ?? Feet;
                yield return March(State.Ground(to,out var floor) ? floor : to,4,Heed,60);
                if(halted=="") continue;
                if(halted is "no way" or "too long") { Stuck(goal,halted); yield return Wait(1); }
                yield break;
            }
        }

        IEnumerator Lifts(CampaignState.Goal goal)
        {
            OpenHand();
            // What stands on the cart is asked for with R, what stands on the ground with E.
            bool cart=State.Scenery.Cart && goal.at is Vector3 at && Flat(at,State.Scenery.Cart.position)<.6f;
            var thing=cart ? Barrow_ : Marked(goal.at ?? Feet,out _);
            if(!thing) { page.tries++; page.pressed+="nothing to lift there; "; yield return March(goal.at ?? Feet,2,Heed,120); yield break; }
            yield return Touch(thing,null,cart ? KeyCode.R : KeyCode.E);
            if(halted is "no way" or "too long" or "out of reach") Stuck(goal,halted);
            page.pressed+=(cart ? "R at the cart; " : $"lifts {thing.name.Replace("(Clone)","")}; ");
            yield return Wait(.7f);
            if(!Loaded_ && State.Aim.id==goal.id) page.tries++;
        }

        IEnumerator Sets(CampaignState.Goal goal)
        {
            bool cart=goal.id=="load",bench=goal.at is Vector3 b && Flat(b,Anvil.transform.position)<1 && State.Word(CampaignState.OnBench).Length==0;
            if(goal.at is Vector3 at && !cart && !bench) yield return March(State.Ground(at,out var floor) && floor.y>at.y-3 ? floor : at,2.2f,Heed,120);
            else if(cart || bench) yield return Touch(cart ? Barrow_ : Anvil);
            if((cart || bench) && halted is "no way" or "too long" or "out of reach") Stuck(goal,halted);
            if(!cart && !bench) CampaignKeys.Strike(KeyCode.G);
            page.pressed+=cart ? "E at the cart; " : bench ? "E at the bench; " : "G; ";
            yield return Wait(.7f);
            if(Loaded_) page.tries++;
        }

        IEnumerator Bolts(CampaignState.Goal goal)
        {
            for(int i=0;i<PlayerInventory.SlotCount && !Loaded_;i++)
                if(Bag.GetSlot(i) is LootItem item && item && CampaignRules.MachineFor(item.Prefab)!=CampaignRules.Craft.None) Bag.SelectSlot(i);
            float began=told;
            yield return Touch(Anvil,null,KeyCode.E,()=>told>began+90 || State.Aim.id!="bolt",90);
            page.pressed+="holds E at the bench; ";
            yield return Wait(.5f);
            if(State.Aim.id=="bolt") page.tries++;
        }

        IEnumerator Mends_(CampaignState.Goal goal)
        {
            OpenHand();
            yield return Touch(Anvil);
            if(halted is "no way" or "too long" or "out of reach") { Stuck(goal,halted); yield break; }
            page.pressed+="works at the bench; ";
            string was=State.Word(CampaignState.OnBench);
            yield return Mends("careful",40);
            CampaignKeys.Rest();
            if(State.Word(CampaignState.OnBench)==was) page.tries++;
        }

        IEnumerator Presses(CampaignState.Goal goal,KeyCode key,bool empty)
        {
            int money=Bank.CurrentMoney,parts=State.Parts;
            if(empty) OpenHand();
            else for(int i=0;i<PlayerInventory.SlotCount;i++)
                if(Bag.GetSlot(i) is LootItem item && item && CampaignRules.PartsIn(item.Prefab)>0) { Bag.SelectSlot(i); break; }
            yield return Touch(Anvil,null,key);
            if(halted is "no way" or "too long" or "out of reach") Stuck(goal,halted);
            page.pressed+=key+" at the bench; ";
            yield return Wait(.9f);
            if(empty && Bank.CurrentMoney>money && soldBy==0 && mendedBy>0) { soldBy=(int)told; Write($"      the first mended piece is sold after {Clocked(told)}, day {Day.CurrentDay}: ${Bank.CurrentMoney-money}"); }
            if(Bank.CurrentMoney==money && State.Parts==parts) page.tries++;
        }

        void OpenHand()
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(!Bag.GetSlot(i)) { Bag.SelectSlot(i); return; }
        }

        void Taught()
        {
            Check("the first piece is mended on day 1, within fifteen minutes",mendedBy is >0 and <900,mendedBy);
            Check("and sold",soldBy>0,soldBy);
        }
    }
}
