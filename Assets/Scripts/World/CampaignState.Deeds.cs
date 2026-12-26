using System;
using System.Collections.Generic;
using DebtHunt.Art;
using UnityEngine;

namespace DebtHunt.World
{
    // The owner of the campaign writes down what happened, with day, name and place. The card at the end tells the three heaviest of it.
    public sealed partial class CampaignState
    {
        const int MostTales=40;

        // One more. The same kind on the same half day by the same one is told once, the heavier of them.
        internal void Happens(Tale tale,GameObject who=null,string what="",int worth=0,string whom="")
        {
            if(!ownsCampaign || data.Finished) return;
            var h=new WorldCampaign.Happened {tale=(int)tale,day=Mathf.Clamp(clock.CurrentDay,1,CampaignRules.LastMorning),night=clock.IsNight,who=who ? NameOf(who) : "",what=what,whom=whom,
                weight=CampaignRules.Weight(tale,worth,clock.CurrentDay)};
            int same=data.story.FindIndex(o=>o.tale==h.tale && o.day==h.day && o.night==h.night && o.who==h.who);
            if(same>=0)
            {
                if(data.story[same].weight>=h.weight) return;
                data.story.RemoveAt(same);
            }
            data.story.Add(h);
            if(data.story.Count>MostTales)
            {
                int least=0;
                for(int i=1;i<data.story.Count;i++) if(data.story[i].weight<data.story[least].weight) least=i;
                data.story.RemoveAt(least);
            }
            dirty=true;
        }

        string[] Story()
        {
            var all=new List<(Tale,int)>();
            foreach(var h in data.story) all.Add(((Tale)h.tale,h.weight));
            var lines=new List<string>();
            foreach(int i in CampaignRules.Heaviest(all))
            {
                var h=data.story[i];
                string who=h.who.Length==0 ? "Somebody" : data.deeds.Count<=1 ? "You" : h.who;
                int wording=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Tales,h.tale,h.day)).Next(2);
                string text=CampaignRules.Tell((Tale)h.tale,wording,who,h.what,h.whom);
                if(text.Length>0) lines.Add($"{(h.night ? "Night" : "Day")} {h.day}: {text}");
            }
            return lines.ToArray();
        }

        // --- what can be seen from the shared levels ---------------------------------------------------------

        void WatchDeeds()
        {
            LevelChanged+=Noted;
            wasHome=CartHome;
            deathsBefore=data.deaths;
            toldHalf=Half;
        }

        void Noted(string id,float value)
        {
            if(value<=0) { if(id==Fuel && clock.IsNight) Happens(Tale.Dry); return; }
            switch(id)
            {
                case Surged: Happens(Tale.Surged); break;
                case Wrecked: Happens(Tale.Wrecked); break;
                case Line: Happens(Tale.Line); break;
            }
        }

        bool wasHome;
        int deathsBefore,toldHalf;

        // Once a second.
        void WatchLoads()
        {
            if(!Live) return;
            bool home=CartHome;
            if(home && !wasHome && Dearest(Word("cart"),out string best,out int worth))
            {
                if(clock.IsNight) Happens(Tale.DarkRoad,null,best,worth);
                else if(clock.PhaseTimeRemaining<LastMinute) Happens(Tale.LastLight,null,best,worth);
            }
            wasHome=home;
            // What lies beside the bed was ours, or it is the strongbox. Either way it was a walk past its teeth.
            if(!clock.IsNight && hunt && hunt.Ready)
                foreach(var p in players.Values)
                    if(p && p.TryGetComponent<PlayerInventory>(out var inv) && inv.Carried is LootItem thing && thing &&
                        (p.transform.position-hunt.Lair).sqrMagnitude<7*7) Happens(Tale.FromItsBed,p.gameObject,Named(thing.Prefab),CampaignRules.Worth(thing.Prefab,thing.mended));
            if(toldHalf==Half) return;
            // A night is over. Nobody died and nothing is gone.
            if(!clock.IsNight && data.deaths==deathsBefore && Word(Took).Length==0 && visits>0) data.story.Add(new WorldCampaign.Happened
                {tale=(int)Tale.Quiet,day=clock.CurrentDay-1,night=true,weight=CampaignRules.Weight(Tale.Quiet,0,clock.CurrentDay-1)});
            deathsBefore=data.deaths;
            toldHalf=Half;
        }
        const float LastMinute=50;

        // The heavy piece that is worth most among the words of a load.
        static bool Dearest(string load,out string best,out int worth)
        {
            best="";
            worth=0;
            if(string.IsNullOrEmpty(load)) return false;
            foreach(string word in load.Split(';'))
            {
                string prefab=Loaded(word,out int mended);
                if(!CampaignRules.Heavy(prefab)) continue;
                int one=Math.Max(CampaignRules.Worth(prefab,mended),CampaignRules.Full(prefab));
                if(one>worth) { worth=one; best=Named(prefab); }
            }
            return best.Length>0;
        }

        static int WorthOf(string word)
        {
            string prefab=Loaded(word,out int mended);
            return Math.Max(CampaignRules.Worth(prefab,mended),CampaignRules.Raw(prefab));
        }

        // Where somebody is, in words.
        string PlaceOf(GameObject actor)
        {
            var site=Nearest(actor.transform.position);
            return site && Vector3.ProjectOnPlane(site.transform.position-actor.transform.position,Vector3.up).magnitude<site.radius+15 ? At(site.kind) : "alone in the forest";
        }
    }
}
