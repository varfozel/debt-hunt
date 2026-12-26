using System.Collections;
using UnityEngine;

namespace DebtHunt.World
{
    // Two players: has each of them a goal, by day and in every night, before the wolf has been there and after it has gone? Only on request,
    // "-dhonly aims", for it runs through all the days.
    internal sealed partial class CampaignAutotest
    {
        IEnumerator BothAimed(bool host)
        {
            if(host) { friendGuarded=guarded=true; Day.SetPaused(false); }
            for(int day=1;day<=CampaignRules.Nights;day++)
                foreach(string part in new[]{"day","night","gone"})
                {
                    string now=$"aims-{day}-{part}";
                    if(host)
                    {
                        Day.SetPaused(false);
                        while(Day.CurrentDay<day)
                        {
                            // He comes at the next dawn, and he is paid: this is not about the debt.
                            if(CampaignRules.IsVisit(Day.CurrentDay+1) && Bank.CurrentMoney<State.DueNow) Bank.AddMoney(State.DueNow-Bank.CurrentMoney);
                            Day.ForceStartNextDay();
                            yield return Rest(CampaignRules.IsVisit(day) ? 14 : .5f);
                        }
                        if(part!="day" && !Day.IsNight) { Day.ForceStartNight(); yield return Rest(1); }
                        Day.SetPaused(true);
                        if(part=="gone") State.TestQuiet();
                        if(part!="day") HaveCurrent();
                        State.TestLevel(CampaignState.GoneTonight,part=="gone" ? 1 : 0);
                    }
                    Flag(now);
                    yield return Meet(now,90);
                    Inside();
                    yield return Rest(2);
                    int empty=0;
                    string last="";
                    for(int i=0;i<30;i++)
                    {
                        if(string.IsNullOrEmpty(State.Aim.id) || string.IsNullOrEmpty(State.Aim.text)) empty++;
                        else last=$"{State.Aim.id}: {State.Aim.text} | {State.Aim.more}";
                        yield return Rest(.1f);
                    }
                    Check($"day {day}, {part}: there is a goal",empty<8 && last.Length>0,$"empty {empty} of 30, {last}");
                    Write($"      day {Day.CurrentDay}, {part}: {last}");
                    Flag(now+"-read");
                    yield return Meet(now+"-read",60);
                }
            if(host) { State.TestLevel(CampaignState.GoneTonight,0); friendGuarded=guarded=false; }
        }
    }
}
