using System.Linq;
using UnityEngine;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The radio has work: one thing a day. Nobody has to do it, it ends at the next dawn, and it is paid in what the cabin needs.
    public sealed partial class CampaignState
    {
        const string DayWork="work/day",Over="/done";

        int offered=-1;
        CampaignRules.Work work;

        internal CampaignRules.Work WorkToday
        {
            get
            {
                if(!clock) return default;
                if(offered!=clock.CurrentDay)
                {
                    offered=clock.CurrentDay;
                    work=CampaignRules.ByDay(Grid.recipe.Stream(WorldRecipe.Domain.Work),offered,FirstErrand());
                }
                return work;
            }
        }

        // The camp, or the nearest of the quiet places where the camp lies far from the cabin or beside the den.
        WorldPoiKind FirstErrand()
        {
            float Far(WorldPoiKind kind,Vector3 from) => SiteOf((Kind)(int)kind) is WorldPoi site ? Vector3.Distance(site.transform.position,from) : 9999;
            Vector3 home=Home.transform.position,den=(DealtBed(1) is var bed and >0 ? Grid.locations[bed] : SiteOf(Kind.Danger)).transform.position;
            if(Far(WorldPoiKind.Camp,home)<400 && Far(WorldPoiKind.Camp,den)>150) return WorldPoiKind.Camp;
            return CampaignRules.Quiet.OrderBy(k=>Far(k,den)<150).ThenBy(k=>Far(k,home)).First();
        }

        internal int WorkHave => (int)Level(DayWork);
        internal bool WorkDone => On(DayWork+Over);
        bool Wanted(Job job) => game.CurrentRunState==GameManager.RunState.Playing && WorkToday.job==job && !WorkDone;

        // "at the Depot", "in the Den"
        internal static string At(Kind kind) => (kind is Kind.Settlement or Kind.Danger or Kind.Shelter ? "in the " : "at the ")+PlaceName(kind);

        internal string WorkText
        {
            get
            {
                var w=WorkToday;
                string where=At((Kind)(int)w.place);
                return w.job switch
                {
                    Job.Sell => w.prefab=="Loot_ScrapMetal" ? $"Sell {w.need} pieces of scrap metal" : $"Sell {w.need} {Goods(w.prefab)}",
                    Job.Read => $"Read the note {where}",
                    Job.Cook => $"Put {w.need} mushrooms in the pot {where}",
                    Job.Mast => "Repair the radio mast",
                    _ => ""
                };
            }
        }

        internal string WorkPay => WorkToday.can ? "a fuel can" : $"{WorkToday.parts} parts";

        // The job of the second day is worth more: with it he tries out the strap before he has to buy one.
        internal string WorkGift => clock && clock.CurrentDay==CampaignRules.StrapDay && !WorkDone && !On(CampaignRules.StrapId) ? " and a cargo strap" : "";

        // Where to go for it.
        internal Vector3? WorkPlace
        {
            get
            {
                if(WorkToday.job==Job.None) return null;
                if(WorkToday.job==Job.Sell) return Home.transform.position+Vector3.up*1.5f;
                var site=SiteOf((Kind)(int)WorkToday.place);
                return site ? site.transform.position+Vector3.up*2 : null;
            }
        }

        // Something has been done that the radio may have asked for.
        void Worked(Job job,int amount=1,string prefab=null,Kind? place=null)
        {
            if(!Wanted(job)) return;
            var w=WorkToday;
            if(prefab!=null && w.prefab!=null && prefab!=w.prefab || place!=null && (int)w.place!=(int)place.Value) return;
            int have=WorkHave+amount;
            SetLevel(DayWork,Mathf.Min(have,w.need));
            if(have<w.need) return;
            string gift=WorkGift;
            SetLevel(DayWork+Over,1);
            if(gift.Length>0) SetLevel(CampaignRules.StrapId,1);
            if(w.can) Deliver("Canister");
            else AddParts(w.parts);
            Soon(2.2f,w.can ? "That was the job from the radio. A fuel can is waiting by the crate outside the cabin." :
                $"That was the job from the radio. {w.parts} parts are in the tin on the workbench.",7);
            if(gift.Length>0) Soon(10,"And a cargo strap. Look at a thing on the cart and press X: it holds that one.",8);
            dirty=true;
        }

        void WorkAtDawn(int day)
        {
            SetLevel(DayWork,0);
            SetLevel(DayWork+Over,0);
            OfferWork(CampaignRules.IsVisit(day) ? HudLook.WorkPayday : HudLook.WorkDawn);
        }

        void OfferWork(float delay)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || WorkToday.job==Job.None) return;
            string text=WorkText;
            Soon(delay,$"Work on the radio today: {char.ToLowerInvariant(text[0])+text.Substring(1)}. It pays {WorkPay}{WorkGift}.",10);
        }
    }
}
