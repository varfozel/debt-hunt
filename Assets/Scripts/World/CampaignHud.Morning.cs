using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // Below the money: the card of the morning. Above the generator: the tin with the spare parts, only where it matters.
    internal sealed partial class CampaignHud
    {
        sealed class Row
        {
            internal RectTransform rect;
            internal Image icon;
            internal TextMeshProUGUI text,more;
        }

        Block morning,tin;
        readonly Row[] card=new Row[7];
        TextMeshProUGUI tinText;
        Image morningPlate,tinPatch;
        float morningAt=-1,morningUntil=-1,morningTall;
        int parts=-1,van=-1;

        // From the dawn until the card is gone. What it says stands nowhere else meanwhile.
        bool CardStands => morningAt>0 || Time.time<morningUntil;

        void BuildMorning()
        {
            morning=Make("Morning",living.transform);
            float pad=HudLook.CardPad;
            morningPlate=Picture(Box(morning.rect,"Plate",upperRight,HudLook.Side-pad-14,HudLook.CardTop-pad,HudLook.CardWide+2*pad+14,100),HudArt.Soft,
                Of(HudLook.Shadow,HudLook.CardShade),true,.85f);
            Text(Box(morning.rect,"Caps",upperRight,HudLook.Side,HudLook.CardTop,HudLook.CardWide,18),HudLook.Caps,Of(HudLook.Amber),
                TextAlignmentOptions.TopLeft,HudWords.ThisMorning,HudFace.Strong).characterSpacing=HudLook.CapsSpacing;
            float wide=HudLook.CardWide-HudLook.CardIndent;
            for(int i=0;i<card.Length;i++)
            {
                var r=card[i]=new Row {rect=Box(morning.rect,"Row",upperRight,HudLook.Side,0,HudLook.CardWide,60)};
                r.icon=Icon(r.rect,upperLeft,0,0,HudLook.CardIcon,HudIcon.Dot,Of(HudLook.Light));
                r.text=Text(Box(r.rect,"Text",upperLeft,HudLook.CardIndent,0,wide,50),HudLook.CardSize,Of(HudLook.Light),TextAlignmentOptions.TopLeft,"",HudFace.Strong);
                r.more=Text(Box(r.rect,"More",upperLeft,HudLook.CardIndent,0,wide,50),HudLook.CardMore,Of(HudLook.Clear),TextAlignmentOptions.TopLeft);
                r.text.textWrappingMode=r.more.textWrappingMode=TextWrappingModes.Normal;
            }
            tin=Make("Parts",living.transform);
            tinPatch=Backing(tin.rect,lowerRight,HudLook.Side-HudLook.PatchSide,HudLook.TinRise-HudLook.PatchOver);
            tinText=Text(Box(tin.rect,"Words",lowerRight,HudLook.Side,HudLook.TinRise,320,48),HudLook.TitleSize,Of(HudLook.Light),TextAlignmentOptions.BottomRight,"",HudFace.Strong);
        }

        void Fill(System.Collections.Generic.List<CampaignState.MorningRow> news)
        {
            float y=HudLook.CardTop+18+HudLook.CardRow*.8f,wide=HudLook.CardWide-HudLook.CardIndent;
            for(int i=0;i<card.Length;i++)
            {
                var r=card[i];
                bool on=i<news.Count;
                r.rect.gameObject.SetActive(on);
                if(!on) continue;
                r.icon.sprite=HudArt.Icon(news[i].icon);
                r.icon.color=r.text.color=Of(news[i].alarm ? HudLook.Alarm : HudLook.Light);
                r.text.text=news[i].text;
                r.more.text=news[i].more;
                Move(r.rect,HudLook.Side,y);
                float tall=Lay(r.text,wide,0),more=news[i].more.Length>0 ? Lay(r.more,wide,tall+2)+2 : 0;
                y+=Mathf.Max(HudLook.CardIcon,tall+more)+HudLook.CardRow;
            }
            morningTall=y-HudLook.CardRow-HudLook.CardTop;
            morningPlate.rectTransform.sizeDelta=new Vector2(morningPlate.rectTransform.sizeDelta.x,morningTall+2*HudLook.CardPad);
        }

        // No word stands alone on its line: two lines are of about the same length.
        static float Lay(TextMeshProUGUI text,float most,float y)
        {
            float wide=Even(text,most,out float tall);
            text.rectTransform.sizeDelta=new Vector2(wide+1,tall);
            Move(text.rectTransform,HudLook.CardIndent,y);
            return tall;
        }

        // Called with every new day. What the night has done is known a moment later.
        void CardOfTheDay(bool first)
        {
            morning.Rest();
            morningAt=!night && !last && day>1 && day<=CampaignRules.LastMorning ? Time.time+(first ? 2.5f : 1.6f) : -1;
            // The state may have spoken of the sum a moment before the clock was read.
            if(morningAt>0) foreach(var l in lines) if(OnCard(l.said)) l.left=l.alpha=0;
        }
        bool OnCard(string text) => state.DueNow>0 && text.Contains("$"+state.DueNow,System.StringComparison.Ordinal);

        void Morning(float dt)
        {
            if(night || last) { morningAt=morningUntil=-1; morning.Rest(); }
            if(morningAt>0 && Time.time>=morningAt && hush<=0)
            {
                morningAt=-1;
                Fill(state.MorningRows());
                morning.Wake(HudLook.CardTime);
                morningUntil=Time.time+HudLook.CardTime;
            }
            // Whoever holds Tab reads it once more.
            else if(asking && !night && !last && day>1 && morningTall>0 && morningAt<0) morning.Wake(.3f);
            morning.Step(0,dt,.6f,1.2f);

            int now=state.Parts,room=state.VanRoom;
            if(now!=parts || room!=van)
            {
                if(parts>=0 && now!=parts) tin.Wake(HudLook.WakeLong);
                parts=now;
                van=room;
                tinText.text=HudWords.Parts(now)+HudWords.Van(room,night);
            }
            // At the bench, with something in the hand that is made of parts, and while something is torn.
            var held=inventory.SelectedItem;
            bool matters=atHome && (state.AtBench || held && CampaignRules.PartsIn(held.Prefab)>0 || night && state.ActNow>2);
            if(matters || asking) tin.Wake(.4f);
            tin.Step(0,dt,.25f,.9f);
            if(tin.Shown>0) Back(tinPatch,tinText.preferredWidth,room>90 ? 20 : 44,dt);
        }
    }
}
