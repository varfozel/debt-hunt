using System.Linq;
using UnityEngine;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The radio has work: something for the day, something for the dark. Nobody has to do it, and both end at the next dawn.
    public sealed partial class CampaignState
    {
        const string DayWork="work/day",NightWork="work/night",Over="/done";
        static readonly bool[] bothWorks={false,true};
        static string WorkId(bool night) => night ? NightWork : DayWork;

        int offered=-1;
        CampaignRules.Work light,dark;

        internal CampaignRules.Work Work(bool night)
        {
            if(!clock) return default;
            if(offered!=clock.CurrentDay)
            {
                offered=clock.CurrentDay;
                light=CampaignRules.ByDay(Grid.recipe.Stream(WorldRecipe.Domain.Work),offered,FirstErrand());
                dark=NightWorkOf(offered);
            }
            return night ? dark : light;
        }

        // The camp, or the nearest of the quiet places where the camp lies far from the cabin or beside the den.
        WorldPoiKind FirstErrand()
        {
            float Far(WorldPoiKind kind,Vector3 from) => SiteOf((Kind)(int)kind) is WorldPoi site ? Vector3.Distance(site.transform.position,from) : 9999;
            Vector3 home=Home.transform.position,den=SiteOf(Kind.Danger).transform.position;
            if(Far(WorldPoiKind.Camp,home)<400 && Far(WorldPoiKind.Camp,den)>150) return WorldPoiKind.Camp;
            return CampaignRules.Quiet.OrderBy(k=>Far(k,den)<150).ThenBy(k=>Far(k,home)).First();
        }

        CampaignRules.Work NightWorkOf(int day) =>
            CampaignRules.ByNight(Grid.recipe.Stream(WorldRecipe.Domain.Work),day,World,scenery.Bell);

        internal int WorkHave(bool night) => (int)Level(WorkId(night));
        internal bool WorkDone(bool night) => Mathf.RoundToInt(Level(WorkId(night)+Over))==1;
        internal bool WorkFailed(bool night) => Mathf.RoundToInt(Level(WorkId(night)+Over))==2;
        bool Wanted(Job job,bool night=false) => game.CurrentRunState==GameManager.RunState.Playing && Work(night).job==job &&
            Level(WorkId(night)+Over)==0 && (!night || clock.IsNight);

        // "at the Depot", "in the Den"
        internal static string At(Kind kind) => (kind is Kind.Settlement or Kind.Danger or Kind.Shelter ? "in the " : "at the ")+PlaceName(kind);

        internal string WorkText(bool night)
        {
            var w=Work(night);
            string where=At((Kind)(int)w.place);
            return w.job switch
            {
                Job.Sell => w.prefab=="Loot_ScrapMetal" ? $"Sell {w.need} pieces of scrap metal" : $"Sell {w.need} {Goods(w.prefab)}",
                Job.Haul => $"Sell {w.need} things off the cart at once",
                Job.Read => $"Read the note {where}",
                Job.Trade => $"Take a swamp relic to the trader {where}",
                Job.Cook => $"Put {w.need} mushrooms in the pot {where}",
                Job.Mast => "Repair the radio mast",
                Job.Lamp => $"Light the lamp {where}",
                Job.Fire => $"Light the fire {where}",
                Job.Saw => "Run the sawmill",
                Job.Watch => $"Stay within 25 m of the wolf for {w.need} seconds",
                Job.Case => $"Sell the case that lies {where}",
                Job.Listen => "Listen in at the radio mast",
                Job.Bell => $"Ring the bell {where}",
                Job.Power => "Keep the generator running until dawn",
                _ => ""
            };
        }

        // Where to go for it. The wolf is nowhere in particular.
        internal Vector3? WorkPlace(bool night)
        {
            var w=Work(night);
            switch(w.job)
            {
                case Job.None or Job.Watch: return null;
                case Job.Sell or Job.Power: return Home.transform.position+Vector3.up*1.5f;
                case Job.Haul when cart: return cart.position+Vector3.up;
            }
            var site=SiteOf((Kind)(int)w.place);
            return site ? site.transform.position+Vector3.up*2 : null;
        }

        // Something has been done that the radio may have asked for.
        void Worked(Job job,int amount=1,string prefab=null,Kind? place=null)
        {
            foreach(bool night in bothWorks)
            {
                if(!Wanted(job,night)) continue;
                var w=Work(night);
                if((prefab!=null && w.prefab!=null && prefab!=w.prefab) || (place!=null && (int)w.place!=(int)place.Value)) continue;
                int have=job==Job.Haul ? amount : WorkHave(night)+amount;
                if(have>=w.need) PayWork(night,w);
                else if(job!=Job.Haul) SetLevel(WorkId(night),have);
            }
        }

        void PayWork(bool night,CampaignRules.Work w)
        {
            SetLevel(WorkId(night),w.need);
            SetLevel(WorkId(night)+Over,1);
            game.AddMoney(w.pay);
            data.earned+=w.pay;
            Soon(2.2f,$"That was the job from the radio: +${w.pay}.",6);
            dirty=true;
        }

        void WorkAtDawn(int day)
        {
            // The siege is paid in the morning, when it is over. The generator still hums, or it does not.
            var last=NightWorkOf(day-1);
            if(last.job==Job.Power && Level(NightWork+Over)==0 && On(Power)) PayWork(true,last);
            foreach(bool night in bothWorks)
            {
                SetLevel(WorkId(night),0);
                SetLevel(WorkId(night)+Over,0);
            }
            OfferWork(CampaignRules.IsVisit(day) ? HudLook.WorkPayday : HudLook.WorkDawn);
        }

        void OfferWork(float delay)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing) return;
            var day=Work(false);
            if(day.job==Job.None) return;
            static string Low(string s) => char.ToLowerInvariant(s[0])+s.Substring(1);
            var night=Work(true);
            Soon(delay,$"Work on the radio. Today: {Low(WorkText(false))}, +${day.pay}."+
                (night.job==Job.None ? "" : $" After dark: {Low(WorkText(true))}, +${night.pay}."),12);
        }

        void WorkAtDusk(int day)
        {
            watched=0;
            var w=Work(true);
            switch(w.job)
            {
                // What was used up by day is ready once more for those who come in the dark.
                case Job.Saw: SetLevel(Key(Kind.Sawmill,"done"),0); break;
                case Job.Fire: SetLevel(Key(Kind.Camp,"burnt"),0); break;
                // It rests for four minutes, longer than any of these nights.
                case Job.Bell: timers.Remove(Key(Kind.Settlement,"bell")); SetLevel(Key(Kind.Settlement,"bell"),0); break;
                case Job.Case:
                {
                    var site=SiteOf((Kind)(int)w.place);
                    if(!site || site.loot.Length==0) break;
                    int best=0;
                    float room=-1;
                    for(int i=0;i<site.loot.Length;i++)
                    {
                        var at=site.transform.TransformPoint(site.loot[i]);
                        float near=9;
                        foreach(var item in spawned.Values)
                            if(item && !item.IsInInventory) near=Mathf.Min(near,Vector3.Distance(item.transform.position,at));
                        if(near<=room) continue;
                        room=near;
                        best=i;
                    }
                    Place(Again("work/case",day),"Loot_MilitaryCase",site.transform.TransformPoint(site.loot[best]));
                    break;
                }
            }
        }

        float watched;
        void TickWork(float dt)
        {
            if(Wanted(Job.Power,true) && !On(Power) && clock.CurrentPhaseDuration-clock.PhaseTimeRemaining>25)
            {
                SetLevel(NightWork+Over,2);
                return;
            }
            if(!Wanted(Job.Watch,true)) return;
            foreach(var wolf in hunt.Out)
                foreach(var p in players.Values)
                {
                    if(!p || p.GetComponent<PlayerHealth>().IsDead || Vector3.Distance(p.transform.position,wolf.transform.position)>25 ||
                        hunt.Barred(p.transform.position)) continue; // Watching through the wire is no work.
                    if((watched+=dt)<1) return;
                    watched-=1;
                    Worked(Job.Watch);
                    return;
                }
        }
    }
}
