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
        internal float CollectorLeft => Mathf.Max(0,CampaignRules.CollectorWait-CallTime);
        internal bool CollectorHere => Collector is Call.Arriving or Call.Waiting;
        internal int VisitDay => CollectorHere ? clock.CurrentDay : CampaignRules.NextVisit(clock.CurrentDay);
        internal int DueNow => Mathf.Max(0,CampaignRules.Due(game.TargetDebt,VisitDay,World)-paidIn);
        internal int StillOwed => Mathf.Max(0,game.TargetDebt-paidIn);

        void RestoreDebt()
        {
            paidIn=data.paidIn;
            strikes=data.strikes;
            // A campaign that was paid in one piece under the first rules stays paid.
            if(game.IsDebtPaid) paidIn=game.TargetDebt;
            FixDebt();
            if(game.CurrentRunState==GameManager.RunState.DebtPaidDecision || data.Finished) clock.SetPaused(true);
            else if(CampaignRules.IsVisit(clock.CurrentDay) && !clock.IsNight && !data.called) SetCall(Call.Arriving);
        }

        // More people owe more. A friend who joins or leaves in the middle of a day changes nothing before dawn.
        public void Crew(int count)
        {
            if(count>data.crew) data.crew=Mathf.Min(4,count);
            hunt.Players(Mathf.Clamp(count,1,4));
            if(clock.CurrentDay==1 && !clock.IsNight) FixDebt();
        }

        void FixDebt()
        {
            if(game.IsDebtPaid) return;
            crew=data.crew;
            int total=CampaignRules.Debt(data.crew)+data.extra;
            if(total!=game.TargetDebt) game.SetDebt(total);
        }

        void DebtAtDawn(int day)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || !CampaignRules.IsVisit(day)) return;
            SetCall(Call.Arriving);
            Say(day==CampaignRules.LastMorning ? "Останній ранок. Колектор їде по решту боргу." :
                $"Їде колектор. Сьогодні треба {DueNow} $.",9);
        }

        void SetCall(Call next)
        {
            call=(int)next;
            callSince=Now;
            var at=scenery.TruckStop;
            if(next==Call.Arriving) Sound("horn",at,1,220);
            if(next==Call.Leaving) Sound("horn",at,.6f,120);
        }

        void TickDebt()
        {
            if(Collector==Call.None) return;
            float time=CallTime;
            if(Collector==Call.Arriving && time>=scenery.DriveTime)
            {
                SetCall(Call.Waiting);
                // The last morning ends with him, not with the clock.
                if(clock.CurrentDay>=CampaignRules.LastMorning) clock.SetPaused(true);
            }
            else if(Collector==Call.Waiting && time>=CampaignRules.CollectorWait) Settle();
            else if(Collector==Call.Leaving && time>=scenery.DriveTime) SetCall(Call.None);
        }

        void Settle()
        {
            SetCall(Call.Leaving);
            data.called=true;
            dirty=true;
            if(game.CurrentRunState!=GameManager.RunState.Playing) return;
            int day=clock.CurrentDay;
            var v=CampaignRules.Collect(game.TargetDebt,paidIn,game.CurrentMoney,day,strikes,World);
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
                Say($"Не вистачило {v.missing} $. Колектор забрав генератор до завтра. Удруге він забере все.",12);
            }
            else Say($"Колектор порахував гроші й поїхав. На світанку {CampaignRules.NextVisit(day)}-го дня чекатиме ще {DueNow} $.",10);
        }

        internal int PayAmount
        {
            get
            {
                int need=DueNow>0 ? DueNow : StillOwed;
                return Mathf.Min(need,game.CurrentMoney);
            }
        }

        void PayIn(GameObject actor)
        {
            int sum=PayAmount;
            if(sum<=0)
            {
                Tell(actor,"Каса порожня. Продай здобич на верстаку.");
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
            else if(DueNow==0) Say($"Виплата за {VisitDay}-й день закрита. Усього внесено {paidIn} з {game.TargetDebt} $.");
            else Say($"Внесено {sum} $. До ранку {VisitDay}-го дня бракує {DueNow} $.");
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
                Say($"Колектор зважив злиток на долоні й кивнув: {CampaignRules.GoldCredit} $.");
                Credit(CampaignRules.GoldCredit);
                return;
            }
            if(DueNow==0) { Tell(actor,"«Сьогодні ти мені нічого не винен.»"); return; }
            PayIn(actor);
        }

        void Clear()
        {
            paidIn=game.TargetDebt;
            if(Collector is Call.Arriving or Call.Waiting) SetCall(Call.Leaving);
            clock.SetPaused(true);
            hunt.Calm();
            game.SettleDebt();
            SaveNow();
        }

        // Only the owner of the campaign answers for everyone.
        internal void Decide(bool stay)
        {
            if(!ownsCampaign || game.CurrentRunState!=GameManager.RunState.DebtPaidDecision) return;
            if(!stay)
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
