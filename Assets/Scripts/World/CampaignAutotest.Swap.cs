using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        // Leads the guard round between two goals while nothing changes.
        internal bool TestCircle(int rounds)
        {
            int before=Loops;
            for(int i=0;i<rounds*2 && Loops==before;i++) Track(new Goal(i%2==0 ? "lay" : "mend",i%2==0 ? "one" : "other",HudIcon.Mark));
            bool caught=Loops>before && Barred("lay") && Barred("mend");
            for(int i=0;i<struck.Length;i++) struck[i]=null;
            tracked=lastTrack=0;
            Loops=before;
            return caught;
        }
    }

    // Something mended in his arms and something unfinished on the bench: the two once changed places for a whole day, because the line said so.
    // The newcomer does what it says, by day and by night, on an empty floor and between everything he owns, and it has to end well.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Swaps()
        {
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the third day",240,ToNight(3));
            yield return Do("the guard over the goals",5,Rounds_());
            foreach(bool night in new[]{false,true})
                foreach(bool full in new[]{false,true})
                    foreach(int done in new[]{0,45,100})
                        yield return Do($"{(night ? "by night" : "by day")}, {(full ? "the floor is full" : "room on the floor")}, on the bench: {(done==0 ? "raw" : done==100 ? "mended" : "half done")}",400,Swap(night,full,done));
        }

        IEnumerator Rounds_()
        {
            Check("four rounds are no circle yet",!State.TestCircle(4));
            Check("eight rounds are one, and its goals are struck off",State.TestCircle(8));
            yield break;
        }

        IEnumerator Swap(bool night,bool full,int done)
        {
            const string held="Loot_Projector";
            if(!night && Day.IsNight) { Day.SkipToDawn(); yield return Frames(8); }
            if(night && !Day.IsNight) { Day.ForceStartNight(); yield return Frames(8); }
            Need("the right hour",Day.IsNight==night,Day.CurrentDay);
            Day.SetPaused(true);
            if(night) State.TestQuiet();
            EmptyPockets();
            State.TestLoad();
            State.TestLevel("van",0);
            foreach(var old in State.TestItems.Values.Where(i=>i && !i.IsInInventory && Flat(i.transform.position,State.Home.transform.position)<20).ToArray()) old.OnSold();
            yield return Frames(4);
            Outfit();
            HaveCurrent();
            Money(0);
            Body.Heal(2);
            Warp(State.Home.transform.TransformPoint(0,.12f,-.6f));
            yield return Frames(6);
            // The arms hold the other end of the pair: beside something mended on the bench he carries something raw.
            int inArms=done==100 ? 0 : CampaignRules.Pack(CampaignRules.Whole,0,0);
            State.TestLay(Set+(done==0 ? "" : "|"+CampaignRules.Pack(done==100 ? CampaignRules.Whole : done,0,0)));
            if(full)
                for(int i=0;i<6;i++)
                    State.TestGive(i%2==0 ? "Loot_Stove" : Set,State.Home.transform.TransformPoint(-1.6f+i%3*1.5f,.15f,-1.4f+i/3*1.6f));
            var piece=State.TestGive(held,Feet+Vector3.up*.2f);
            piece.mended=inArms;
            Need("it is in his arms",Bag.ServerTryAddItem(piece,Bag.SelectedSlotIndex,out _) && Bag.Carried,Bag.SelectedItem);
            yield return Frames(4);
            int before=State.Loops,cash=Bank.CurrentMoney;
            // By day the sale is the end of it: what comes after that is another story.
            enough=()=>!night && Bank.CurrentMoney>cash && !Bag.Carried;
            try { yield return Obeys(night ? 70 : 110,fresh:false); }
            finally { enough=null; }
            int laid=story.Count(p=>p.id=="lay");
            Check("no two goals take turns",State.Loops==before,State.LoopNames);
            Check("he does not lay it down again and again",laid<=5,$"{laid} times: "+string.Join(" > ",story.Select(p=>p.id).Take(24)));
            Check("no goal holds him for ever",story.All(p=>p.lasted<60 || p.id is "mend" or "wait" or "sleep"),string.Join(", ",story.Where(p=>p.lasted>=60).Select(p=>$"{p.text} {p.lasted:0} s")));
            // By day the van pays for the mended one. By night it stands in the cabin or has its place on the bench.
            if(!night) Check("what is mended is sold",Bank.CurrentMoney>cash,$"${cash} to ${Bank.CurrentMoney}: "+string.Join(" > ",story.Select(p=>p.id).Take(24)));
            else Check("his arms are free",!Bag.Carried || story.Last().id!="lay",string.Join(" > ",story.Select(p=>p.id).Take(24)));
        }
    }
}
