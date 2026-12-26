using System.Collections.Generic;
using DebtHunt.Art;
using UnityEngine;

namespace DebtHunt.World
{
    // Tells a newcomer the few things the forest would teach too late. Each hint comes in two campaigns, then never again.
    public sealed class CampaignGuide : MonoBehaviour
    {
        const int Campaigns=2;
        CampaignState state;
        PlayerHealth me;
        PlayerFlashlight torch;
        Transform truck;
        float rest=5,look;
        readonly HashSet<string> told=new();

        internal static void Attach(CampaignState campaign) => campaign.gameObject.AddComponent<CampaignGuide>().state=campaign;

        void Hint(string id,string text,float seconds=9)
        {
            if(!told.Add(id)) return;
            string key="guide."+id;
            int before=PlayerPrefs.GetInt(key,0);
            if(before>=Campaigns) return;
            PlayerPrefs.SetInt(key,before+1);
            CampaignHud.Say(text,seconds);
            rest=seconds+3;
        }

        void Update()
        {
            if((rest-=Time.deltaTime)>0 || (look-=Time.deltaTime)>0) return;
            look=.5f;
            if(!state || !state.Clock || CampaignMenu.Open) return;
            if(!me)
            {
                me=PlayerHealth.LocalPlayer;
                if(!me) return;
                torch=me.GetComponent<PlayerFlashlight>();
                truck=CampaignState.Find(state.SiteOf(WorldPoi.Kind.Truck),"KitTruck");
            }
            if(me.IsDead) return;
            var clock=state.Clock;
            int day=clock.CurrentDay;
            bool night=clock.IsNight;
            var here=me.transform.position;
            float left=clock.PhaseTimeRemaining;

            // The most urgent comes first.
            if(me.CurrentHearts==1 && me.MaxHearts>1)
                Hint("heart","One heart left. A medkit, a brew on the cabin stove or hot porridge in the Village gives one back.");
            else if(Stalked(here)) Hint("stalk","It's circling you. Keep your light on it and back away. Don't run, and don't turn your back.",8);
            else if(CampaignVoice.Fooled) Hint("echo","That was not your friend.",7);
            else if(Hunted(here)) Hint("chase","Lose it: light off, crouch behind a log or a rock. Space climbs over logs and low fences.",8);
            else if(Trap(here)) Hint("trap","A bear trap in the grass. It holds the wolf as well as it holds you. Pick it up with E, set it with the left button.",9);
            else if(night && Junk() && Near(here)) Hint("throw","It's close. Throw scrap or tools with the left button and it will go and look where they land.",8);
            else if(!night && Asleep(here)) Hint("asleep","It's asleep. Crouch and don't run.",7);
            // Everything below has time until nobody speaks and no sentence stands there.
            else if(CampaignHud.Speaks) return;
            else if(day==1 && !night && !clock.IsPaused && left<60) Hint("dusk","The light is going. The wolf comes out at night. Get back to the cabin and shut the door.");
            else if(day==1 && !night && state.On(CampaignState.FirstSale) && clock.PhaseProgress is >.25f and <.7f)
                Hint("tab","Hold Tab to see everything on the screen for a moment. Tap it for the journal and the map.");
            else if(state.On(CampaignState.FirstSale) && Carries("Flare"))
                Hint("flare","You have a flare. Take it in the hand and light it with the left button: the wolf sees nothing for a few seconds.",9);
            else if(night && torch && torch.IsOn && Vector3.Distance(here,state.Home.transform.position)>25)
                Hint("light","Light carries far. The wolf sees yours, too.",7);
            else if(day==3 && !night && state.Collector!=CampaignState.Call.Arriving)
                Hint("short","The days are getting shorter, and the nights longer.");
            else if(day>1 && !night && state.On(CampaignState.Power) && clock.PhaseProgress>.08f)
                Hint("fuel","It's light. Stop the generator and save the fuel for tonight.",7);
            else if(night && !state.Dozing && (here-state.Home.transform.position).sqrMagnitude<64 && state.Sleepy)
                Hint("bunk",CampaignState.Networked ? "It's past midnight. When all of you lie down on the bunk, the hours run." :
                    "It's past midnight. Lie down on the bunk, and the hours run.",8);
            else if(day>1 && !state.SafeOpen && state.NearSafe(here))
                Hint("safe","Stepan kept a safe here. Its numbers are written down in the four quiet places: Lookout, Camp, Shelter, Woodshed.",10);
            else if(CampaignState.Networked && Alone(here))
                Hint("whistle","Q is a whistle. Friends hear it from far away, and so does the wolf.",7);
            else if(truck && (truck.position-here).sqrMagnitude<81)
                Hint("truck","There's another way out. The truck needs a coil, tools and a fuel can.",8);
        }

        bool Junk()
        {
            var inv=PlayerInventory.LocalInventory;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++)
                if(CampaignState.Is(inv.GetSlot(i),"Loot_ScrapMetal") || CampaignState.Is(inv.GetSlot(i),"Loot_OldTools")) return true;
            return false;
        }

        static bool Carries(string prefab)
        {
            var inv=PlayerInventory.LocalInventory;
            for(int i=0;inv && i<PlayerInventory.SlotCount;i++) if(CampaignState.Is(inv.GetSlot(i),prefab)) return true;
            return false;
        }

        bool Trap(Vector3 here)
        {
            for(int i=0;i<CampaignState.TrapIds.Length;i++)
                if((int)state.Level(CampaignState.TrapIds[i])==CampaignState.Armed && (state.TrapAt(i)-here).sqrMagnitude<36) return true;
            return false;
        }

        // Somebody is out there with him, but not beside him.
        bool Alone(Vector3 here)
        {
            float near=float.PositiveInfinity;
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p!=me && !p.IsDead) near=Mathf.Min(near,Vector3.Distance(p.transform.position,here));
            return near is >45 and <400;
        }

        static bool Near(Vector3 here)
        {
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.IsActiveInWorld && !wolf.IsAsleep && !wolf.IsChasingPlayer && (wolf.transform.position-here).sqrMagnitude<45*45) return true;
            return false;
        }

        static bool Stalked(Vector3 here)
        {
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.CurrentState==WerewolfState.Stalking && (wolf.transform.position-here).sqrMagnitude<24*24) return true;
            return false;
        }

        static bool Hunted(Vector3 here)
        {
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.IsChasingPlayer && (wolf.transform.position-here).sqrMagnitude<35*35) return true;
            return false;
        }

        static bool Asleep(Vector3 here)
        {
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.IsAsleep && (wolf.transform.position-here).sqrMagnitude<30*30) return true;
            return false;
        }
    }
}
