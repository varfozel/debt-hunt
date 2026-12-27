using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace DebtHunt.World
{
    // What a real player does, read from outside afterwards: every goal line and how long it stood, every dollar, every heart, and where he
    // stood still. It writes only when somebody has put a folder "journal" beside the game; a copy without that folder keeps nothing. It
    // writes no name, only the forest, the day and what happened. It stays on this computer.
    public sealed partial class CampaignState
    {
        StreamWriter journal_;
        bool journalAsked_;
        string journalGoal_="";
        float journalGoalAt_,journalStillAt_;
        int journalCash_,journalHearts_,journalParts_,journalDay_=-1;
        bool journalNight_,journalTold_;
        Vector3 journalSpot_,journalFrom_;

        // Four times a second, together with the goal line. Whatever goes wrong in it ends the journal and nothing else.
        void Journal(PlayerHealth me)
        {
            if(journalAsked_ && journal_==null) return;
            try { Note_(me); }
            catch(Exception) { CloseJournal(); }
        }
        void CloseJournal()
        {
            var old=journal_;
            journal_=null;
            try { old?.Dispose(); }
            catch(Exception) { }
        }

        void Note_(PlayerHealth me)
        {
            if(!journalAsked_)
            {
                journalAsked_=true;
                {
                    string folder=Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "","journal");
                    if(Application.isEditor || !Directory.Exists(folder)) return;
                    journal_=new StreamWriter(Path.Combine(folder,DateTime.Now.ToString("MMdd_HHmmss",CultureInfo.InvariantCulture)+(isServer || Owner ? "" : "_guest")+".txt"),false,new UTF8Encoding(false)) {AutoFlush=true};
                    journalCash_=game.CurrentMoney;
                    journalHearts_=me ? me.CurrentHearts : 0;
                    journalParts_=Parts;
                    if(me) journalSpot_=journalFrom_=me.transform.position;
                    journalGoalAt_=journalStillAt_=Time.unscaledTime;
                    Enter_($"begins, ${game.CurrentMoney}, parts {Parts}, fuel {Level(Fuel):0}, due ${DueNow} by day {VisitDay}, players {PlayerHealth.AllPlayers.Count}");
                }
            }
            if(journal_==null || !me) return;
            float now=Time.unscaledTime;
            var at=me.transform.position;
            if(clock.CurrentDay!=journalDay_ || clock.IsNight!=journalNight_)
            {
                journalDay_=clock.CurrentDay;
                journalNight_=clock.IsNight;
                Enter_($"PHASE ${game.CurrentMoney}, parts {Parts}, fuel {Level(Fuel):0}, due ${DueNow} by day {VisitDay}, on the cart {CargoBoards}, the bench '{Word(OnBench)}'");
            }
            if(game.CurrentMoney!=journalCash_)
            {
                Enter_($"MONEY {game.CurrentMoney-journalCash_:+0;-0} to ${game.CurrentMoney}, paid in {PaidIn}, goal {aim.id}");
                journalCash_=game.CurrentMoney;
            }
            if(me.CurrentHearts!=journalHearts_)
            {
                Enter_($"HEARTS {journalHearts_} to {me.CurrentHearts}{(me.IsDead ? ", dead" : "")}, goal {aim.id}, fuel {Level(Fuel):0}");
                journalHearts_=me.CurrentHearts;
            }
            if(Parts!=journalParts_) { Enter_($"PARTS {journalParts_} to {Parts}"); journalParts_=Parts; }
            if(aim.id!=journalGoal_)
            {
                Enter_($"GOAL after {now-journalGoalAt_:0} s and {Vector3.Distance(at,journalFrom_):0} m: {aim.id} | {aim.text}");
                journalGoal_=aim.id;
                journalGoalAt_=now;
                journalFrom_=at;
            }
            if((at-journalSpot_).sqrMagnitude>2*2)
            {
                if(journalTold_) Enter_($"MOVES after {now-journalStillAt_:0} s");
                journalSpot_=at;
                journalStillAt_=now;
                journalTold_=false;
            }
            else if(!journalTold_ && now-journalStillAt_>30)
            {
                journalTold_=true;
                Enter_($"STILL for 30 s, goal {aim.id} | {aim.text}{(Working ? ", somebody is at the bench" : "")}{(CampaignMenu.Open ? ", a page is open" : "")}");
            }
        }

        void Enter_(FormattableString what)
        {
            var at=PlayerHealth.LocalPlayer ? PlayerHealth.LocalPlayer.transform.position : Vector3.zero;
            journal_.WriteLine(FormattableString.Invariant($"{Time.unscaledTime:0.0} d{clock.CurrentDay}{(clock.IsNight ? "n" : "")} {clock.PhaseTimeRemaining:0} ({at.x:0} {at.z:0}, {Vector3.Distance(at,Home.transform.position):0} m) ")+FormattableString.Invariant(what));
        }
    }
}
