using System;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using Want=DebtHunt.World.CampaignRules.Want;

namespace DebtHunt.World
{
    // The debt in three payments and the man who comes for it.
    public sealed partial class CampaignState
    {
        internal enum Call { None, Arriving, Waiting, Leaving }

        [SyncVar] int paidIn;
        [SyncVar] int strikes;
        [SyncVar] int call;
        [SyncVar] double callSince;
        [SyncVar] int crew=1;

        internal int PaidIn => paidIn;
        internal int Strikes => strikes;
        internal Call Collector => (Call)call;
        internal float CallTime => (float)(Now-callSince);
        internal float CollectorWaits => CampaignRules.Wait(clock.CurrentDay);
        internal float CollectorLeft => Mathf.Max(0,CollectorWaits-CallTime);
        // He is here for money. The talk of the first morning does not count.
        internal bool CollectorHere => Visit is Call.Arriving or Call.Waiting;
        internal Call Visit => Meeting ? Call.None : Collector;
        internal int VisitDay => CollectorHere ? clock.CurrentDay : CampaignRules.NextVisit(clock.CurrentDay);
        // He still expects something: money, or what was promised for today. Without it nobody has to stand there and wonder.
        internal bool Awaited => DueNow>0 || Awaiting!=null;
        internal string Awaiting => !Meeting && Promised!=Want.None && SlipBy==clock.CurrentDay ? CampaignRules.Slip(Promised).the : null;
        internal int DueNow => Mathf.Max(0,CampaignRules.Due(game.TargetDebt-Fines,VisitDay,Signed)+Fines-paidIn);
        // Whoever has paid early reads about the one after it.
        internal string Ahead
        {
            get
            {
                for(int day=VisitDay+1;day<=CampaignRules.LastMorning;day++)
                {
                    if(!CampaignRules.IsVisit(day)) continue;
                    int due=CampaignRules.Due(game.TargetDebt-Fines,day,Signed)+Fines-paidIn;
                    if(due>0) return $"${due} due by dawn of day {day}";
                }
                return "The next payment is covered";
            }
        }
        internal int StillOwed => Mathf.Max(0,game.TargetDebt-paidIn);

        // --- what things bring ----------------------------------------------------------------------

        // Levels: a payment that was made in time, and what was earned after the debt.
        const string InTime="paid/",OwnMoney="own";
        internal float BuyerRate => CampaignRules.Rate((On(InTime+3) ? 1 : 0)+(On(InTime+5) ? 1 : 0));
        internal int Price(string prefab,int mended) => CampaignRules.Paid(CampaignRules.Worth(prefab,mended),BuyerRate);

        // What whoever stayed after paying has earned for himself.
        internal int Own => (int)Level(OwnMoney);

        // All money that comes in goes this way.
        void Earn(int sum)
        {
            game.AddMoney(sum);
            data.earned+=sum;
            if(game.IsDebtPaid) SetLevel(OwnMoney,Own+sum);
            dirty=true;
        }

        void RestoreDebt()
        {
            paidIn=data.paidIn;
            strikes=data.strikes;
            if(game.IsDebtPaid) paidIn=game.TargetDebt;
            // What a friend adds who came during the day is due from dawn, not from the next time the game is opened.
            crew=data.crew;
            CountRescues();
            if(clock.CurrentDay==1 && !clock.IsNight) FixDebt();
            if(data.Finished) Recall(data.state);
            if(game.CurrentRunState==GameManager.RunState.DebtPaidDecision || data.Finished) clock.SetPaused(true);
            else if(!game.IsDebtPaid && CampaignRules.IsVisit(clock.CurrentDay) && !clock.IsNight && !data.called)
            {
                // He waits on from where he was. Loading a game gives nobody more time.
                SetCall(data.waited>0 ? Call.Waiting : Call.Arriving);
                callSince=Now-data.waited;
                if(data.waited>0 && clock.CurrentDay>=CampaignRules.LastMorning) clock.SetPaused(true);
            }
        }

        // More people owe more. A friend who joins or leaves in the middle of a day changes nothing before dawn.
        public void Crew(int count)
        {
            count=Mathf.Clamp(count,1,4);
            hunt.Players(count);
            bool fresh=clock.CurrentDay==1 && !clock.IsNight;
            if(count>data.crew)
            {
                int more=CampaignRules.Joined(data.crew,count,clock.CurrentDay,clock.IsNight);
                data.extra+=more-(CampaignRules.Debt(count)-CampaignRules.Debt(data.crew));
                data.crew=count;
                if(!fresh && more>0 && game.CurrentRunState==GameManager.RunState.Playing)
                    Say($"One more debtor, and the debt grows. From dawn it is ${CampaignRules.Debt(data.crew)+data.extra+Fines}.",9);
            }
            CountRescues();
            crew=data.crew; // For the shop. The debt itself waits for dawn.
            if(fresh) FixDebt();
        }

        void FixDebt()
        {
            // The radio sells the defibrillator in the last hunt, too.
            crew=data.crew;
            if(game.IsDebtPaid) return;
            int total=CampaignRules.Debt(data.crew)+data.extra+Fines;
            if(total!=game.TargetDebt) game.SetDebt(total);
        }

        void DebtAtDawn(int day)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || !CampaignRules.IsVisit(day)) return;
            if(game.IsDebtPaid)
            {
                // Nobody comes any more. The days are over, and whoever stayed is asked once more: home, or the wolf.
                if(day>=CampaignRules.LastMorning) Ask();
                return;
            }
            SetCall(Call.Arriving);
            Say(day==CampaignRules.LastMorning ? "The last morning. The collector is coming for the rest of the debt." :
                DueNow==0 ? "The collector is coming. You owe him nothing today." : $"The collector is coming. Today he wants ${DueNow}.",9);
        }

        void SetCall(Call next)
        {
            call=(int)next;
            callSince=Now;
            var at=scenery.TruckStop;
            if(next==Call.Arriving) Sound("horn",at,1,220);
            farewell=next==Call.Leaving;
        }
        bool farewell; // One more touch of the horn when the truck moves off.

        void TickDebt()
        {
            if(Collector==Call.None) return;
            if(Meeting) { TickMeeting(); return; }
            float time=CallTime;
            if(Collector==Call.Arriving && time>=scenery.DriveTime)
            {
                SetCall(Call.Waiting);
                // The last morning ends with him, not with the clock.
                if(clock.CurrentDay>=CampaignRules.LastMorning) clock.SetPaused(true);
            }
            else if(Collector==Call.Waiting)
            {
                // Nothing is missing any more: he counts and drives off. His time is only cut short, so loading the game gives nobody more of it.
                float early=CollectorLeft-CampaignRules.CollectorCounts;
                if(early>0 && time>=scenery.WalkTime+.5f && !Awaited && session.Playing) callSince-=early;
                else if(time>=CollectorWaits) Settle();
            }
            else if(Collector==Call.Leaving)
            {
                // He walks back to his truck first.
                if(farewell && time>=scenery.WalkTime+.5f)
                {
                    farewell=false;
                    Sound("horn",scenery.TruckStop,.6f,120);
                }
                if(time>=scenery.WalkTime+scenery.DriveTime) SetCall(Call.None);
            }
        }

        void Settle()
        {
            SetCall(Call.Leaving);
            data.called=true;
            dirty=true;
            if(game.CurrentRunState!=GameManager.RunState.Playing) return;
            int day=clock.CurrentDay;
            SlipKept();
            if(game.CurrentRunState!=GameManager.RunState.Playing) return; // what was struck off was the rest of it
            var v=CampaignRules.Collect(game.TargetDebt-Fines,paidIn-Fines,game.CurrentMoney,day,strikes,Signed);
            // Nobody comes up short because something was finished in the night.
            if(v.missing>0 && TakeMended(v.missing) is >0 and var given) v=InGoods(v,given,day,Things(Word(GaveKey)));
            // Nobody loses for a few dollars while the goods lie in the yard.
            if(v.lost && CampaignRules.Pledged(GoodsAtHome()) is >0 and var goods) v=InGoods(v,goods,day,"");
            if(v.taken>0)
            {
                game.SpendMoney(v.taken);
                paidIn+=v.taken;
            }
            // One sentence after the other: what was paid and what comes next, the promise, the prices, the new slips.
            string better=v.lost || v.strike ? "" : PaidInTime(day),next=v.lost || v.cleared || v.strike ? "" : DueNow==0 ? "The collector counted the money and left. The next payment is already covered." :
                $"The collector counted the money and left. {(VisitDay>=CampaignRules.LastMorning ? "On the last morning" : $"At dawn of day {VisitDay}")} he wants another ${DueNow}.";
            string broken=SlipBroken(v.lost,v.cleared);
            if(v.cleared) { Then(broken); Clear(); }
            else if(v.lost)
            {
                clock.SetPaused(true);
                hunt.Calm();
                Finish(GameManager.RunState.Defeated);
            }
            else if(v.strike)
            {
                strikes=1;
                Happens(Tale.Missed,null,"$"+v.missing);
                TakeGenerator();
                Then($"${v.missing} short. The collector took the generator until tomorrow. Next time he takes everything.");
                Then(broken);
                if(day==CampaignRules.VanGrows) Then($"From today the buyer's van takes {CampaignRules.VanHolds(day,crew)} heavy pieces a day.");
            }
            else
            {
                Then(next);
                Then(broken);
                Then(better);
            }
            if(day<CampaignRules.LastMorning) LaySlips(CampaignRules.NextVisit(day));
        }

        // Cash first, then what he has taken. Nothing of it comes back as money: what is over counts for the next payment, and when the whole debt
        // is paid it is their own.
        CampaignRules.Visit InGoods(CampaignRules.Visit v,int worth,int day,string things)
        {
            game.SpendMoney(v.taken);
            paidIn+=v.taken;
            data.earned+=worth;
            int counts=Mathf.Min(worth,game.TargetDebt-paidIn),own=worth-counts,ahead=counts-v.missing;
            paidIn+=counts;
            if(own>0)
            {
                game.AddMoney(own);
                SetLevel(OwnMoney,Own+own);
            }
            dirty=true;
            if(ahead>=0)
                Then($"You were ${v.missing} short. The collector took {(things.Length>0 ? $"{things} for ${worth}" : $"the rest in goods, ${worth} for all of it")}."+
                    (ahead>0 && own==0 && paidIn<game.TargetDebt ? $" ${ahead} of it counts for {(CampaignRules.NextVisit(day)>=CampaignRules.LastMorning ? "the last morning" : $"day {CampaignRules.NextVisit(day)}")}." : "")+
                    (own>0 ? $" ${own} of it is your own." : ""));
            return CampaignRules.Collect(game.TargetDebt-Fines,paidIn-Fines,game.CurrentMoney-own,day,strikes,Signed);
        }

        // When the next money is due, as a part of a sentence.
        string ByVisit => VisitDay>=CampaignRules.LastMorning ? "by the last morning" : $"by dawn of day {VisitDay}";

        // A payment in time. The buyer hears of it, and what he says to it comes back.
        string PaidInTime(int day)
        {
            if(day>=CampaignRules.LastMorning || On(InTime+day)) return "";
            SetLevel(InTime+day,1);
            if(game.CurrentMoney<=CampaignRules.Tight) Happens(Tale.Narrow,null,"$"+game.CurrentMoney);
            return paidIn>=game.TargetDebt ? "" : "Paid in time. From today the buyer gives you a little more for everything"+
                (day==CampaignRules.VanGrows ? $", and his van takes {CampaignRules.VanHolds(day,crew)} heavy pieces a day." : ".");
        }

        // Only what is due. Whoever could pay everything at once would never see the later nights. From the second visit on he takes the rest, too,
        // but never by the same press.
        internal int PayAmount => Mathf.Min(DueNow>0 ? DueNow : clock.CurrentDay>=CampaignRules.AllFrom ? StillOwed : 0,game.CurrentMoney);

        void PayIn(GameObject actor)
        {
            if(game.IsDebtPaid) { Leave(actor); return; }
            if(CollectorHere && SlipKept() && game.CurrentRunState!=GameManager.RunState.Playing) return;
            int sum=PayAmount;
            if(DueNow==0 && (sum<=0 || clock.CurrentDay<CampaignRules.AllFrom)) { Tell(actor,"Nothing more is due before the next visit."); return; }
            if(sum<=0)
            {
                Tell(actor,"The cash box is empty. Sell what you find at the workbench.");
                return;
            }
            game.SpendMoney(sum);
            Credit(sum);
        }

        void Credit(int sum)
        {
            paidIn=Mathf.Min(game.TargetDebt,paidIn+sum);
            Sound("coins",Home.transform.position+Vector3.up,.9f,30);
            if(paidIn>=game.TargetDebt) Clear();
            else if(CollectorHere) Then(DueNow==0 ? $"The payment for day {VisitDay} is covered. ${paidIn} of ${game.TargetDebt} paid in so far." :
                $"${sum} paid in. The collector is waiting for another ${DueNow}.");
            else if(DueNow==0) Say($"The payment for day {VisitDay} is covered. ${paidIn} of ${game.TargetDebt} paid in so far.");
            else Say($"${sum} paid in. ${DueNow} still due by dawn of day {VisitDay}.");
            dirty=true;
        }

        void PayCollector(GameObject actor)
        {
            if(Collector!=Call.Waiting) return;
            if(PayAmount<=0 && DueNow==0) { Tell(actor,"“You owe me nothing today.”"); return; }
            PayIn(actor);
        }

        void Clear()
        {
            paidIn=game.TargetDebt;
            if(CollectorHere) { PaidInTime(clock.CurrentDay); Then(SlipBroken(false,true)); }
            if(Collector is Call.Arriving or Call.Waiting) SetCall(Call.Leaving);
            SlipsVoid();
            game.SettleDebt();
            Ask();
        }

        // Home or stay. The forest holds its breath while they talk about it.
        void Ask()
        {
            clock.SetPaused(true);
            hunt.Calm();
            SetWisp(Vector3.zero);
            game.Ask(true);
            SaveNow();
        }

        // Whoever stayed for the money may still change his mind, at the table where he paid.
        void Leave(GameObject actor)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing) return;
            if(!Hosts(actor)) { Tell(actor,"The one who opened this campaign decides when you leave."); return; }
            Ask();
        }

        // Only the owner of the campaign answers for everyone.
        internal void Decide(bool stay)
        {
            if(!ownsCampaign || game.CurrentRunState!=GameManager.RunState.DebtPaidDecision) return;
            bool last=clock.CurrentDay>=CampaignRules.LastMorning;
            // Without a way through the forest there is no wolf to hunt.
            if(!stay || last && !hunt.Ready)
            {
                Finish(GameManager.RunState.Extracted);
                SaveNow();
                return;
            }
            clock.SetPaused(false);
            if(last)
            {
                Raise();
                LastHunt();
            }
            else
            {
                // The day goes on where it stood, or the night. What they earn now is their own.
                game.Ask(false);
                RestoreNight();
                Say("The debt is paid, and you stay. What you earn from now on is yours. On the last morning you choose again.",10);
            }
            SaveNow();
        }
    }
}
