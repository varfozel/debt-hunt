using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Stepan's safe. It stands in the cabin from the first minute; its numbers are written down where nobody goes.
    public sealed partial class CampaignState
    {
        const string SafeLevel="base/safe";
        internal const int SafeNote=12;
        internal bool SafeOpen => On(SafeLevel);

        int[] code;
        int[] Code => code ??= CampaignRules.Code(Grid.recipe.Stream(WorldRecipe.Domain.Safe));

        // Which of the quiet places keeps the k-th number.
        internal Kind DigitAt(int k) =>
            (Kind)(int)CampaignRules.Quiet[(k+Grid.recipe.Stream(WorldRecipe.Domain.Safe,1)%4)%4];
        internal bool DigitKnown(int k) => On("note/"+(int)DigitAt(k));
        internal int SafeDigit(int k) => DigitKnown(k) || SafeOpen ? Code[k] : -1;

        // The number pencilled on a note, or -1.
        internal int Pencilled(int note,out int which)
        {
            for(which=0;which<4;which++) if((int)DigitAt(which)==note) return Code[which];
            return -1;
        }

        internal bool CodeKnown => DigitKnown(0) && DigitKnown(1) && DigitKnown(2) && DigitKnown(3);
        string CodeSoFar
        {
            get
            {
                string s="";
                for(int k=0;k<4;k++) s+=(k>0 ? " " : "")+(SafeDigit(k)<0 ? "?" : SafeDigit(k).ToString());
                return s;
            }
        }

        internal bool NearSafe(Vector3 p) => (scenery.Safe.position-p).sqrMagnitude<9;
        string DescribeSafe() => SafeOpen ? "[E] Read the letter from the safe" :
            CodeKnown ? $"[E] Dial {CodeSoFar} and open the safe" : $"Stepan's safe. The code: {CodeSoFar}";

        void UseSafe(WorldDevice device,GameObject actor)
        {
            if(SafeOpen) return;
            var at=device.transform.position;
            if(!CodeKnown)
            {
                Sound("safe_locked",at,.8f,12);
                Tell(actor,"It won't open without the code. Somebody will have written it down, one number at a time.",7);
                return;
            }
            SetLevel(SafeLevel,1);
            Happens(Tale.Safe,actor);
            SetLevel("note/"+SafeNote,1);
            Sound("safe_open",at,1,24);
            var front=-device.transform.forward;
            var side=device.transform.right;
            var middle=at+front*.72f;
            Give("Loot_GoldBar",Boards(middle-side*.42f));
            Give("HuntingWeapon",Boards(middle+front*.38f));
            Give("Flare",Boards(middle+side*.3f));
            Give("Flare",Boards(middle+side*.55f));
            Say("The safe is open. Stepan left something for whoever comes after him.",9);
        }

        // The floor of a house, not the soil below it, and there the nearest place where nothing stands.
        static Vector3 Boards(Vector3 at)
        {
            var floor=at;
            bool any=false;
            for(int i=0;i<30;i++)
            {
                var p=at+Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(.17f*Mathf.Sqrt(i));
                if(!Physics.Raycast(p+Vector3.up*.6f,Vector3.down,out var hit,2.5f,~0,QueryTriggerInteraction.Ignore) || hit.normal.y<.9f) continue;
                // Not on what is carried away again, or it hangs in the air afterwards.
                if(hit.collider.GetComponentInParent<LootItem>() || hit.collider.GetComponentInParent<PlayerHealth>()) continue;
                if(!any) { floor=hit.point; any=true; }
                if(hit.point.y>floor.y+.12f || Physics.CheckSphere(hit.point+Vector3.up*.23f,.2f,~0,QueryTriggerInteraction.Ignore)) continue;
                return hit.point;
            }
            return floor;
        }
    }
}
