using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The work of his hands around the middle of the screen: a ring that fills while the key is held. The workbench is in CampaignHud.Mend.cs.
    internal sealed partial class CampaignHud
    {
        Block toil;
        RectTransform toilRow,toilKey,toilCloud;
        Image toilArc;
        TextMeshProUGUI toilHold,toilWhat;
        string toilSaid;
        float toilPart,toilWide,toilDone=-9;
        bool toils;

        // A ring that is filled from the top, clockwise.
        static Image Arc(Transform parent,string name,float edge,Sprite ring,Color color)
        {
            var arc=Picture(Box(parent,name,middle,0,0,edge,edge),ring,color);
            arc.type=Image.Type.Filled;
            arc.fillMethod=Image.FillMethod.Radial360;
            arc.fillOrigin=(int)Image.Origin360.Top;
            arc.fillClockwise=true;
            arc.fillAmount=0;
            return arc;
        }

        void BuildToil()
        {
            toil=Make("Toil",living.transform);
            toilRow=Box(toil.rect,"Ring",middle,0,0,0,0);
            Picture(Box(toilRow,"Halo",middle,0,0,HudLook.ToilRing*1.9f,HudLook.ToilRing*1.9f),HudArt.Glow,Of(HudLook.Shadow,.62f));
            Picture(Box(toilRow,"Back",middle,0,0,HudLook.ToilRing,HudLook.ToilRing),HudArt.Ring,Of(HudLook.Light,HudLook.SnareBack));
            toilArc=Arc(toilRow,"Arc",HudLook.ToilRing,HudArt.Ring,Of(HudLook.Amber));
            toilCloud=Box(toil.rect,"Cloud",middle,0,-HudLook.ToilWords,0,HudLook.KeySize+HudLook.SayPadY*2);
            Picture(toilCloud,HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
            toilHold=Text(Box(toil.rect,"Hold",middle,0,-HudLook.ToilWords,60,HudLook.KeySize),HudLook.PromptSize,Of(HudLook.Muted),
                TextAlignmentOptions.CaplineLeft,HudWords.Hold,HudFace.Strong);
            toilKey=Key(toil.rect,middle,HudLook.KeySize,HudLook.KeyText);
            toilWhat=Text(Box(toil.rect,"What",middle,0,-HudLook.ToilWords,HudLook.PromptWide,HudLook.KeySize),HudLook.PromptSize,Of(HudLook.Light),
                TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);

            BuildMend();
        }

        // True while his hands are at work: the words at the point have to wait.
        bool Toils(bool dead,float dt)
        {
            bool on=CampaignToil.On && !dead && !lies,fine=on && CampaignToil.Bench;
            on&=!fine;
            if(on)
            {
                if(CampaignToil.Words!=toilSaid) Task(CampaignToil.Words);
                float part=Mathf.Clamp01(CampaignToil.Part);
                if(part>=1 && toilPart<1) toilDone=Time.time;
                if(part!=toilPart) toilArc.fillAmount=toilPart=part;
            }
            // Whoever only taps the key has to read that he must hold it.
            else if(dead || lies || fine) toil.Rest();
            else if(toils && toilPart<1) toil.Wake(HudLook.ToilLinger);
            toils=on;
            // Done: the full ring opens like a breath and is gone.
            float open=1+.16f*Ease((Time.time-toilDone)/.3f)*(toilPart>=1 ? 1 : 0);
            if(toilRow.localScale.x!=open) toilRow.localScale=new Vector3(open,open,1);
            toil.Step(on ? 1 : 0,dt,.1f,.25f);
            Bench(fine,dt);
            return on || fine || toil.Woken;
        }

        void Task(string words)
        {
            toilSaid=words;
            toilWhat.text=words??"";
            float hold=toilHold.preferredWidth,what=Mathf.Min(HudLook.PromptWide,Mathf.Ceil(toilWhat.preferredWidth)+1),y=-HudLook.ToilWords;
            toilWide=hold+HudLook.KeyGap+HudLook.KeySize+HudLook.KeyGap+what;
            float x=-toilWide*.5f;
            toilHold.rectTransform.sizeDelta=new Vector2(hold,HudLook.KeySize);
            Move(toilHold.rectTransform,x+hold*.5f,y);
            x+=hold+HudLook.KeyGap;
            Move(toilKey,x+HudLook.KeySize*.5f,y);
            x+=HudLook.KeySize+HudLook.KeyGap;
            toilWhat.rectTransform.sizeDelta=new Vector2(what,HudLook.KeySize);
            Move(toilWhat.rectTransform,x+what*.5f,y);
            toilCloud.sizeDelta=new Vector2(toilWide+HudLook.SayPadX*2,toilCloud.sizeDelta.y);
        }
    }
}
