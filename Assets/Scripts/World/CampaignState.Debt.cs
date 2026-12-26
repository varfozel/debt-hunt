using System;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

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
        internal int DueNow => Mathf.Max(0,CampaignRules.Due(game.TargetDebt,VisitDay,World)-paidIn);
        internal int StillOwed => Mathf.Max(0,game.TargetDebt-paidIn);

        void RestoreDebt()
        {
            paidIn=data.paidIn;
            strikes=data.strikes;
            // A campaign that was paid in one piece under the first rules stays paid.
            if(game.IsDebtPaid) paidIn=game.TargetDebt;
            // What a friend adds who came during the day is due from dawn, not from the next time the game is opened.
            crew=data.crew;
            CountRescues();
            if(clock.CurrentDay==1 && !clock.IsNight) FixDebt();
            if(data.Finished) Recall(data.state);
            if(game.CurrentRunState==GameManager.RunState.DebtPaidDecision || data.Finished) clock.SetPaused(true);
            else if(CampaignRules.IsVisit(clock.CurrentDay) && !clock.IsNight && !data.called)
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
                    Say($"One more debtor, and the debt grows. From dawn it is ${CampaignRules.Debt(data.crew)+data.extra}.",9);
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
            int total=CampaignRules.Debt(data.crew)+data.extra;
            if(total!=game.TargetDebt) game.SetDebt(total);
        }

        void DebtAtDawn(int day)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || !CampaignRules.IsVisit(day)) return;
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
            else if(Collector==Call.Waiting && time>=CollectorWaits) Settle();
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
            var v=CampaignRules.Collect(game.TargetDebt,paidIn,game.CurrentMoney,day,strikes,World);
            // Nobody loses for a few dollars while the goods lie in the yard.
            int goods=v.lost ? GoodsAtHome() : 0;
            if(goods>0)
            {
                int short_=v.missing;
                game.AddMoney(goods);
                data.earned+=goods;
                v=CampaignRules.Collect(game.TargetDebt,paidIn,game.CurrentMoney,day,strikes,World);
                if(!v.lost) Say($"You were ${short_} short. The collector took the rest in goods.",9);
            }
            if(v.taken>0)
            {
                game.SpendMoney(v.taken);
                paidIn+=v.taken;
            }
            if(v.cleared) Clear();
            else if(v.lost)
            {
                clock.SetPaused(true);
                hunt.Calm();
                Finish(GameManager.RunState.Defeated);
            }
            else if(v.strike)
            {
                strikes=1;
                TakeGenerator();
                Say($"${v.missing} short. The collector took the generator until tomorrow. Next time he takes everything.",12);
            }
            else Say(DueNow==0 ? "The collector counted the money and left. The next payment is already covered." :
                $"The collector counted the money and left. At dawn of day {CampaignRules.NextVisit(day)} he wants another ${DueNow}.",10);
        }

        // Only what is due. Whoever could pay everything at once would never see the later nights.
        internal int PayAmount => Mathf.Min(DueNow,game.CurrentMoney);

        void PayIn(GameObject actor)
        {
            if(game.IsDebtPaid) return;
            int sum=PayAmount;
            if(DueNow==0) { Tell(actor,"Nothing more is due before the next visit."); return; }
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
            else if(DueNow==0) Say($"The payment for day {VisitDay} is covered. ${paidIn} of ${game.TargetDebt} paid in so far.");
            else Say(CollectorHere ? $"${sum} paid in. The collector is waiting for another ${DueNow}." : $"${sum} paid in. ${DueNow} still due by dawn of day {VisitDay}.");
            dirty=true;
        }

        void PayCollector(GameObject actor)
        {
            if(Collector!=Call.Waiting) return;
            var inv=actor.GetComponent<PlayerInventory>();
            if(Is(inv.SelectedItem,"Loot_GoldBar"))
            {
                inv.ServerConsume(inv.SelectedSlotIndex);
                Track(actor,gold:CampaignRules.GoldCredit);
                data.earned+=CampaignRules.GoldCredit;
                Say($"The collector weighed the bar in his hand and nodded: ${CampaignRules.GoldCredit}.");
                Credit(CampaignRules.GoldCredit);
                return;
            }
            if(DueNow==0) { Tell(actor,"“You owe me nothing today.”"); return; }
            PayIn(actor);
        }

        void Clear()
        {
            paidIn=game.TargetDebt;
            if(Collector is Call.Arriving or Call.Waiting) SetCall(Call.Leaving);
            clock.SetPaused(true);
            hunt.Calm();
            SetWisp(Vector3.zero);
            game.SettleDebt();
            SaveNow();
        }

        // Only the owner of the campaign answers for everyone.
        internal void Decide(bool stay)
        {
            if(!ownsCampaign || game.CurrentRunState!=GameManager.RunState.DebtPaidDecision) return;
            // Without a way through the forest there is no wolf to hunt.
            if(!stay || !hunt.Ready)
            {
                Finish(GameManager.RunState.Extracted);
                SaveNow();
                return;
            }
            clock.SetPaused(false);
            Raise();
            LastHunt();
            SaveNow();
        }
    }
}
