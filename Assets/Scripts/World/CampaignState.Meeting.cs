using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // The first morning. The collector stands in the yard and says whose money it was, how it is earned and when he comes for it.
    // The clock of that day waits while everybody is still inside the fence.
    public sealed partial class CampaignState
    {
        const string Met="first/met",Waited="first/waited";
        internal const string FirstSale="first/sale";
        const float Stood=60;       // As if he had been standing there for a minute: no drive, no walk from the cab.
        const float Earshot=30;

        internal bool Meeting => clock && clock.CurrentDay==1 && !clock.IsNight && Collector==Call.Waiting;
        internal float MeetingTime => CallTime-Stood;

        float grace;
        string[] speech;
        (int,int,int,int,Clause,string) speechOf; // what those words were made of: a friend who comes in changes the debt

        void RestoreMeeting()
        {
            if(clock.CurrentDay!=1 || clock.IsNight || data.Finished || game.CurrentRunState!=GameManager.RunState.Playing) return;
            if(!On(Met))
            {
                call=(int)Call.Waiting;
                callSince=Now-Stood;
                farewell=false;
            }
            grace=Level(Waited);
            TickGrace(0);
        }

        // What he has to say depends on whether he knows you.
        internal string[] Speech()
        {
            var now=(game.TargetDebt,crew,CampaignRules.Tier,Trust,Signed,Word(HostKey));
            if(speech!=null && now.Equals(speechOf)) return speech;
            speechOf=now;
            int debt=game.TargetDebt,due=CampaignRules.Due(debt,3,Signed);
            bool many=crew>1;
            string rules=$"Same rules. Haul it, mend it, sell it. At dawn of day 3 I come for the first ${due}, the rest by the last morning."+
                (Signed.Has(Clause.NoSecondChance) ? " Come up short once, and you stay. You signed for that." : "");
            // Who has signed enough hard terms has a name.
            if(CampaignRules.Tier>0 && Trust>=CampaignRules.TrustName && Word(HostKey).Length>0) return speech=new[]
            {
                $"{Word(HostKey)}. I told the boss you would come back. ${debt}, and he didn't even ask what for.",
                rules,"You know what comes when it gets dark. So does it."
            };
            // He has been here and could not pay. The debt is still the small one.
            if(CampaignRules.Tier<=0 && Seasoned) return speech=new[]
            {
                $"You again. The last time I left with an empty bag. ${debt}, and this time I count twice.",
                rules,"What is heavy and broken pays, once it is mended. The farther out it stands, the better it is.",
                "Come up short once, and I take the generator. Twice, and you stay here for good.",
                "And keep the fence alive when it gets dark. It remembers you, too."
            };
            return speech=CampaignRules.Tier<=0 ? new[]
            {
                $"So you're the {(many ? "ones" : "one")} who borrowed ${debt} from my boss. And now you have nothing to pay with.",
                "People left this forest in a hurry. What fits a pocket is worth nothing. What is heavy and broken pays, once it is mended.",
                "Take the cart, bring it to the cabin, mend it at the bench. The farther out it stands, the better it is.",
                $"That money is mine. At dawn of day 3 I come for the first ${due}. All of it by the last morning, and you walk free.",
                "Come up short once, and I take the generator. Twice, and you stay here for good.",
                "One more thing. When it gets dark, something comes for the best you have. Keep the fence alive. The last one didn't."
            } : new[]
            {
                CampaignRules.Tier==1 ? $"You again. You paid the last time, so the boss trusts you with more: ${debt}." : $"You again. ${debt}, as always.",
                rules,
                "And keep the fence alive when it gets dark. It remembers you, too."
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
            DeckAtFirst();
            SetCall(Call.Leaving);
            LaySlips(CampaignRules.NextVisit(1));
            dirty=true;
        }

        void TickGrace(float dt)
        {
            if(TestStill || clock.CurrentDay!=1 || clock.IsNight || game.CurrentRunState!=GameManager.RunState.Playing || !clock.IsPaused && grace>=CampaignRules.Grace) return;
            bool all=grace<CampaignRules.Grace;
            foreach(var p in players.Values) all&=!p || InYard(p.transform.position);
            if(clock.IsPaused!=all) clock.SetPaused(all);
            if(!all || !session.Playing) return;
            grace+=dt;
            // Loading the game gives nobody more time.
            if(grace>=Level(Waited)+10) SetLevel(Waited,Mathf.Floor(grace));
        }

        // Only the one whose campaign it is decides for all.
        static bool Hosts(GameObject actor) => !Networked || actor && actor.GetComponent<NetworkIdentity>().isLocalPlayer;

        // Inside the fence, wherever its gates are.
        bool InYard(Vector3 p)
        {
            p-=Home.transform.position;
            return p.x*p.x+p.z*p.z<scenery.Ring*scenery.Ring;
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
            grace=CampaignRules.Grace;
            SetLevel(FirstSale,1);
            if(game.CurrentRunState==GameManager.RunState.Playing) clock.SetPaused(false);
        }
    }
}
