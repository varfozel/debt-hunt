using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // The first morning. The collector stands in the yard and says whose money it was, how it is earned and when he comes for it.
    // The clock of that day waits until something has been sold.
    public sealed partial class CampaignState
    {
        const string Met="first/met";
        internal const string FirstSale="first/sale";
        const float Stood=60;       // As if he had been standing there for a minute: no drive, no walk from the cab.
        const float Earshot=30;

        internal bool Meeting => clock && clock.CurrentDay==1 && !clock.IsNight && Collector==Call.Waiting;
        internal float MeetingTime => CallTime-Stood;

        bool holds;
        float grace;
        string[] speech;

        void RestoreMeeting()
        {
            if(clock.CurrentDay!=1 || clock.IsNight || data.Finished || game.CurrentRunState!=GameManager.RunState.Playing) return;
            if(!On(Met))
            {
                call=(int)Call.Waiting;
                callSince=Now-Stood;
                farewell=false;
            }
            if(On(FirstSale)) return;
            holds=true;
            clock.SetPaused(true);
        }

        // What he has to say depends on whether he knows you.
        internal string[] Speech()
        {
            if(speech!=null) return speech;
            int debt=game.TargetDebt,due=CampaignRules.Due(debt,3,World);
            bool many=crew>1;
            return speech=CampaignRules.Tier<=0 ? new[]
            {
                $"So you're the {(many ? "ones" : "one")} who borrowed ${debt} from my boss. And now you have nothing to pay with.",
                "People left this forest in a hurry, and they left everything behind. Find it, bring it to the workbench in the cabin, sell it.",
                $"That money is mine. At dawn of day 3 I come for the first ${due}. All of it by the last morning, and you walk free.",
                "Come up short once, and I take the generator. Twice, and you stay here for good.",
                "One more thing. When it gets dark, be behind that door. The last one didn't listen."
            } : new[]
            {
                $"You again. You paid the last time, so the boss trusts you with more: ${debt}.",
                $"Same rules. Find it, sell it at the workbench. At dawn of day 3 I come for the first ${due}, the rest by the last morning.",
                "And be behind that door when it gets dark. It remembers you, too."
            };
        }

        // On the machine of the owner.
        void TickMeeting()
        {
            // Nobody has opened his eyes yet.
            if(!session.Playing) { callSince=Now-Stood; speech=null; return; }
            if(MeetingTime>=CampaignTalk.Length(Speech())+.6f) EndMeeting();
        }

        void EndMeeting()
        {
            SetLevel(Met,1);
            SetCall(Call.Leaving);
            dirty=true;
        }

        void TickGrace(float dt)
        {
            if(!holds || !session.Playing) return;
            grace+=dt;
            if(!On(FirstSale) && grace<CampaignRules.Grace) return;
            holds=false;
            if(game.CurrentRunState==GameManager.RunState.Playing) clock.SetPaused(false);
        }

        void SoldSomething()
        {
            if(On(FirstSale)) return;
            SetLevel(FirstSale,1);
            if(clock.CurrentDay==1 && !clock.IsNight) OfferWork(26);
        }

        // On every machine: whoever is in the yard hears him.
        void Listen()
        {
            var me=PlayerHealth.LocalPlayer;
            if(!Meeting || !me || !session.Playing || CampaignMenu.Open || (me.transform.position-scenery.MeetingStand).sqrMagnitude>Earshot*Earshot) CampaignTalk.Quiet();
            else CampaignTalk.Hear("The collector",Speech(),MeetingTime);
        }

        // E on him: the next line.
        void ListenOn()
        {
            if(NetworkClient.active) CmdListenOn();
            else GoOn();
        }
        [Command(requiresAuthority=false)]
        void CmdListenOn(NetworkConnectionToClient sender=null) { if(sender!=null && !Hasty(sender)) GoOn(); }

        void GoOn()
        {
            if(!ownsCampaign || !Meeting || !session.Playing || MeetingTime<.4f) return;
            if(CampaignTalk.At(Speech(),MeetingTime,out float left)>=0) callSince-=left;
        }

        // For the self-tests that begin with the first day itself.
        internal void TestSkipMeeting()
        {
            if(!ownsCampaign) return;
            if(Collector!=Call.None && clock.CurrentDay==1) call=(int)Call.None;
            SetLevel(Met,1);
            holds=false;
            SetLevel(FirstSale,1);
            if(game.CurrentRunState==GameManager.RunState.Playing) clock.SetPaused(false);
        }
    }
}
