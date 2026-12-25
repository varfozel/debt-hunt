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
            else if(Hunted(here)) Hint("chase","Lose it: light off, crouch behind a log or a rock. Space climbs over logs and low fences.",8);
            else if(night && Junk() && Near(here)) Hint("throw","It's close. Throw scrap or tools with the left button and it will go and look where they land.",8);
            else if(!night && Asleep(here)) Hint("asleep","It's asleep. Crouch and don't run.",7);
            else if(day==1 && !night && left<45) Hint("dusk","The light is going. The wolf comes out at night. Get back to the cabin and shut the door.");
            else if(day==1 && !night && !told.Contains("debt") && clock.PhaseProgress<.5f)
                Hint("debt",$"You owe ${state.Game.TargetDebt}. The collector comes at dawn of day 3 for the first ${state.DueNow}.");
            else if(day==1 && !night && clock.PhaseProgress<.6f)
                Hint("loot","Bring what you find in the forest to the workbench. The map in the cabin shows where people used to live.");
            else if(night && torch && torch.IsOn && Vector3.Distance(here,state.Home.transform.position)>25)
                Hint("light","Light carries far. The wolf sees yours, too.",7);
            else if(day==3 && !night && state.Collector!=CampaignState.Call.Arriving)
                Hint("short","The days are getting shorter. From now on you won't be back before dark.");
            else if(day>1 && !night && state.On(CampaignState.Power) && clock.PhaseProgress>.08f)
                Hint("fuel","It's light. Stop the generator and save the fuel for tonight.",7);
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

        static bool Near(Vector3 here)
        {
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf.IsActiveInWorld && !wolf.IsAsleep && !wolf.IsChasingPlayer && (wolf.transform.position-here).sqrMagnitude<45*45) return true;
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
