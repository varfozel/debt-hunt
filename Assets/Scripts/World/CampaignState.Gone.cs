using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // After its last act there are two states, and everybody knows which one it is. Gone: every wolf keeps sixty meters from the fence and hears
    // nothing of what is done at home. Called back: something loud, or somebody who leaves the fence. Then the screen says what it was, it makes
    // one visit, and is gone again.
    public sealed partial class CampaignState
    {
        const float HotCalls=1.5f,TooLate=45;      // seconds of hot work that call it, and with less than this before dawn nothing does
        bool ebbs;                                 // the last act is over, and the wolves are on their way out or gone
        float heat;

        // The owner of the campaign knows it, and the wolves ask him.
        internal bool Ebbs => clock && clock.IsNight && !clock.IsPermanentNight && (ebbs || On(GoneTonight));
        // The rest of the very first night belongs to the walk to the relic.
        bool QuietWalk => clock.CurrentDay==1 && FirstGame;

        // Over: no act is left, and the last one some seconds ago.
        void Ebb(bool over,float dt)
        {
            heat=Mathf.Max(0,heat-dt*.1f);
            if(!over || Voiced || Tonight(NightRule.Hunger) || clock.CurrentDay>=Rules.Nights && hunt.Upright(null)) { ebbs=false; return; }
            if(!QuietWalk && Outdoors)
            {
                if(On(GoneTonight)) CallBack("You have left the fence. It is coming back.");
                ebbs=false;
                return;
            }
            if(atDoor>0) return;                   // It is not gone while it knocks.
            ebbs=true;
            if(hunt.Leave()) GoneForTonight();
        }

        void CallBack(string why)
        {
            if(!ownsCampaign || !Ebbs || clock.PhaseTimeRemaining<TooLate || !hunt.Upright(null)) return;
            SetLevel(GoneTonight,0);
            ebbs=false;
            heat=loud=0;
            planned=begun+1;
            extras=MostExtras;                     // One visit, whether somebody answers it or not.
            presses=true;
            breath=0;
            rest=2;
            Say(why,7);
        }

        // Hot work while it is gone. A slip of a moment is forgiven.
        bool HotCallsBack(float seconds)
        {
            if(!Ebbs) return false;
            if((heat+=seconds)>=HotCalls) CallBack("Your work has called it back.");
            return true;
        }

        // A wolf that is gone hears of a noise. True: it means nothing to him.
        internal bool Unheard(string tag,float radius)
        {
            if(!Ebbs) return false;
            string why=tag switch
            {
                "HuntingWeapon" => "Your shot has called it back.",
                "Engine" => "The engine has called it back.",
                "Bell" => "The bell has called it back.",
                "SignalFlare" => "Your flare has called it back.",
                "Sawmill" => "The saw has called it back.",
                "Fire" => "The fire has called it back.",
                "Lamp" => "The light has called it back.",
                "Container" => "The noise at the container has called it back.",
                "Search" when radius>=24 => "Breaking wood has called it back.",
                "Repair" when radius>=Rules.BenchCrack => "Your work has called it back.",
                _ => null
            };
            if(why!=null) CallBack(why);
            return Ebbs;
        }
    }
}
