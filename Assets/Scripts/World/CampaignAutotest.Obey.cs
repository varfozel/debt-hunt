using System;
using System.Collections;
using System.Linq;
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
            if(InTheShafts && (id.StartsWith("site/",StringComparison.Ordinal) || id is "cart/home" or "detour")) return Rolls(goal);
            if(InTheShafts && id is not ("cart" or "cart/back" or "home" or "push")) return Shafts("lets go of the cart",false);
            return id switch
            {
                "load" or "lay" => Loaded_ ? Sets(goal) : Lifts(goal),
                "fetch" or "fetch/cart" => Lifts(goal),
                "bolt" => Bolts(goal),
                "mend" => Mends_(goal),
                "sell/bench" => Presses(goal,KeyCode.R,true),
                "parts" => Presses(goal,KeyCode.R,false),
                "sign" or "wire" => Shines(goal),
                "surge" => Surges_(),
                "lean" => Leans_(),
                "hide" or "quiet" => Indoors(Feet) ? Ducks_(goal) : null,
                _ => null
            };
        }

        // The lamp in its eyes, from inside the fence.
        IEnumerator Shines(CampaignState.Goal goal)
        {
            doing="holds it off with the lamp";
            page.pressed+="lamp on the gate; ";
            var home=State.Home.transform.position;
            var gate=goal.at ?? home;
            var stand=Vector3.MoveTowards(gate,home,7);
            if(Flat(Feet,stand)>4) yield return March(State.Ground(stand,out var floor) ? floor : stand,3,Heed,30);
            Me.GetComponent<PlayerFlashlight>().SetOn(true,true);
            // It is dark, and he is afraid: four times of ten he does not get the light into its eyes.
            bool blinds=UnityEngine.Random.value<.6f;
            for(float t=0;t<12 && State.Aim.id==goal.id && !Body.IsDead;t+=Time.deltaTime)
            {
                var at=gate;
                foreach(var wolf in WerewolfAI.All)
                    if(blinds && wolf && wolf.IsActiveInWorld && Flat(wolf.transform.position,Feet)<22) at=wolf.transform.position+Vector3.up*1.7f;
                Look(at);
                yield return null;
            }
        }

        // Into the corner farthest from the door, down, and the light off, as the line says.
        IEnumerator Ducks_(CampaignState.Goal goal)
        {
            doing="crouches in the dark";
            page.pressed+="crouches; ";
            Vector3 corner=Feet;
            float far=-1;
            var door=Device(State.Home.Socket("door")).ClosedAt;
            foreach(var p in new[]{new Vector3(1.3f,.12f,1.3f),new Vector3(-1.3f,.12f,1.3f),new Vector3(1.3f,.12f,-1.3f),new Vector3(-1.3f,.12f,-1.3f)})
            {
                var at=State.Home.transform.TransformPoint(p);
                if(Flat(at,door)>far) { far=Flat(at,door); corner=at; }
            }
            Lamp(false);
            if(goal.at is Vector3 shown) corner=State.Ground(shown,out var under) ? under : shown;
            if(Flat(Feet,corner)>.7f) yield return March(corner,.6f,Heed,6);
            CampaignKeys.Rest();
            CampaignKeys.Hold(KeyCode.LeftControl);
            for(float t=0;t<20 && State.Aim.id==goal.id && !Body.IsDead;t+=Time.deltaTime) yield return null;
            CampaignKeys.Rest();
        }

        IEnumerator Surges_()
        {
            doing="goes for the surge";
            page.pressed+="holds E at the generator; ";
            float began=told;
            yield return Touch(Device(State.Home.Socket("generator")),null,KeyCode.E,()=>State.Aim.id!="surge" || told>began+12,12);
        }

        IEnumerator Leans_()
        {
            page.pressed+="leans on the door; ";
            float began=told;
            yield return Touch(Device(State.Home.Socket("door")),null,KeyCode.E,()=>State.Aim.id!="lean" || told>began+30,30);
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
            // He takes the thing the line names, not the bed beside it.
            var thing=cart ? Barrow_ : goal.at is Vector3 there ? (Component)State.TestItems.Values.Where(i=>i && !i.IsInInventory && Vector3.Distance(i.transform.position,there)<1.2f).OrderBy(i=>Vector3.Distance(i.transform.position,there)).FirstOrDefault() ?? Marked(there,out _) : Marked(Feet,out _);
            if(!thing) { page.tries++; page.pressed+="nothing to lift there; "; yield return March(goal.at ?? Feet,2,Heed,120); yield break; }
            // The line names the thing. He looks at that one, and what he looks at comes off.
            if(cart && Named_(goal.text) is int nth and >=0)
            {
                yield return Touch(thing,null,KeyCode.None);
                if(halted=="") { State.Unload(Me.gameObject,nth); yield return Wait(.6f); }
            }
            else yield return Touch(thing,null,cart ? KeyCode.R : KeyCode.E);
            if(halted is "no way" or "too long" or "out of reach") Stuck(goal,halted);
            page.pressed+=(cart ? "R at the cart; " : $"lifts {thing.name.Replace("(Clone)","")}; ");
            yield return Wait(.7f);
            if(!Loaded_ && State.Aim.id==goal.id) page.tries++;
            if(!cart && thing && !Loaded_ && page.tries is 3 or 6 && State.Aim.id==goal.id && Reach(thing,out var free)>0)
            {
                Write("SQUEEZED he is put before the thing, the floor of the cabin is too full for his feet");
                Warp(free.foot);
                Look(free.aim);
                yield return Frames(4);
            }
        }

        // Which of the things on the cart the line speaks of. The best to mend when it names none.
        int Named_(string text)
        {
            var load=State.TestCargo;
            for(int i=0;i<load.Count;i++) if(text.Contains(CampaignState.Named(CampaignState.Loaded(load[i],out _)))) return i;
            int best=-1,most=0;
            for(int i=0;i<load.Count;i++)
            {
                string prefab=CampaignState.Loaded(load[i],out int mended);
                int value=CampaignRules.Worth(prefab,mended)*10+(State.Machine(CampaignRules.CraftOf(prefab)) ? CampaignRules.Full(prefab) : 0);
                if(value>most) { most=value; best=i; }
            }
            return best;
        }

        IEnumerator Sets(CampaignState.Goal goal)
        {
            bool cart=goal.id=="load",bench=goal.icon==HudIcon.Hammer && !goal.text.EndsWith("G",StringComparison.Ordinal);
            if(goal.at is Vector3 at && !cart && !bench) yield return March(State.Ground(at,out var floor) && floor.y>at.y-3 ? floor : at,2.2f,Heed,120);
            else if(cart || bench) yield return Touch(cart ? Barrow_ : Anvil);
            if((cart || bench) && halted is "no way" or "too long" or "out of reach") Stuck(goal,halted);
            if(!cart && !bench) CampaignKeys.Strike(KeyCode.G);
            page.pressed+=cart ? "E at the cart; " : bench ? "E at the bench; " : "G; ";
            yield return Wait(.7f);
            if(Loaded_) page.tries++;
            // The feet of the test do not find a way between what stands on the floor. Then it puts him before the bench, and says so.
            if(bench && Loaded_ && page.tries is 3 or 6 && State.Aim.id==goal.id && Reach(Anvil,out var free)>0)
            {
                Write("SQUEEZED he is put before the bench, the floor of the cabin is too full for his feet");
                Warp(free.foot);
                Look(free.aim);
                yield return Frames(4);
            }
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
            else if(CampaignState.ForParts(false) is LootItem junk && junk) for(int i=0;i<PlayerInventory.SlotCount;i++) if(Bag.GetSlot(i)==junk) Bag.SelectSlot(i);
            yield return Touch(Anvil,null,key);
            if(halted is "no way" or "too long" or "out of reach") Stuck(goal,halted);
            page.pressed+=key+" at the bench; ";
            yield return Wait(.9f);
            if(empty && Bank.CurrentMoney>money && soldBy==0 && mendedBy>0) { soldBy=(int)told; Write($"      the first mended piece is sold after {Clocked(told)}, day {Day.CurrentDay}: ${Bank.CurrentMoney-money}"); }
            if(Bank.CurrentMoney==money && State.Parts==parts) page.tries++;
            if(Bank.CurrentMoney==money && State.Parts==parts && page.tries is 3 or 6 && State.Aim.id==goal.id && Reach(Anvil,out var free)>0)
            {
                Write("SQUEEZED he is put before the bench, the floor of the cabin is too full for his feet");
                Warp(free.foot);
                Look(free.aim);
                yield return Frames(4);
            }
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
