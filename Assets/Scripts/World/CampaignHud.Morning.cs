using TMPro;
using UnityEngine;

namespace DebtHunt.World
{
    // Below the money: the card of the morning. Above the generator: the tin with the spare parts, only where it matters.
    internal sealed partial class CampaignHud
    {
        Block morning,tin;
        TextMeshProUGUI morningText,morningCaps,tinText;
        UnityEngine.UI.Image morningPatch,tinPatch;
        float morningAt=-1,morningTall;
        int parts=-1;
        string partsWord="";

        void BuildMorning()
        {
            morning=Make("Morning",living.transform);
            morningPatch=Backing(morning.rect,upperRight,HudLook.Side-HudLook.PatchSide,HudLook.CardTop-HudLook.PatchOver);
            morningCaps=Text(Box(morning.rect,"Caps",upperRight,HudLook.Side,HudLook.CardTop,HudLook.CardWide,18),HudLook.Caps,Of(HudLook.Amber),
                TextAlignmentOptions.TopRight,HudWords.LastNight,HudFace.Strong);
            morningCaps.characterSpacing=HudLook.CapsSpacing;
            morningText=Text(Box(morning.rect,"Words",upperRight,HudLook.Side,HudLook.CardTop+24,HudLook.CardWide,220),HudLook.CardSize,Of(HudLook.Light),TextAlignmentOptions.TopRight);
            morningText.textWrappingMode=TextWrappingModes.Normal;
            morningText.paragraphSpacing=26;
            tin=Make("Parts",living.transform);
            tinPatch=Backing(tin.rect,lowerRight,HudLook.Side-HudLook.PatchSide,HudLook.TinRise-HudLook.PatchOver);
            tinText=Text(Box(tin.rect,"Words",lowerRight,HudLook.Side,HudLook.TinRise,320,24),HudLook.TitleSize,Of(HudLook.Light),TextAlignmentOptions.BottomRight,"",HudFace.Strong);
        }

        // Called with every new day. What the night has done is known a moment later.
        void CardOfTheDay(bool first) => morningAt=!night && !last && day>1 && day<=CampaignRules.LastMorning ? Time.time+(first ? 2.5f : 1.6f) : -1;

        void Morning(float dt)
        {
            if(night || last) { morningAt=-1; morning.Rest(); }
            if(morningAt>0 && Time.time>=morningAt && hush<=0)
            {
                morningAt=-1;
                morningText.text=state.MorningText();
                morningTall=24+morningText.GetPreferredValues(HudLook.CardWide,0).y;
                morning.Wake(HudLook.CardTime);
            }
            // Whoever holds Tab reads it once more.
            else if(asking && !night && !last && day>1 && morningTall>0) morning.Wake(.3f);
            morning.Step(0,dt,.6f,1.2f);
            if(morning.Shown>0) Back(morningPatch,HudLook.CardWide,morningTall,dt);

            int now=state.Parts;
            if(now!=parts)
            {
                if(parts>=0) tin.Wake(HudLook.WakeLong);
                parts=now;
                tinText.text=HudWords.Parts(now);
            }
            // At the bench, with something in the hand that is made of parts, and while something is torn.
            var held=inventory.SelectedItem;
            bool matters=atHome && (state.AtBench || held && CampaignRules.PartsIn(held.Prefab)>0 || night && state.ActNow>2);
            if(matters || asking) tin.Wake(.4f);
            tin.Step(0,dt,.25f,.9f);
            if(tin.Shown>0) Back(tinPatch,tinText.preferredWidth,20,dt);
        }
    }
}
