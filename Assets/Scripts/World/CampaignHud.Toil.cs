using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The work of his hands around the middle of the screen: a ring that fills while the key is held, and the ring with the needle over
    // the workbench.
    internal sealed partial class CampaignHud
    {
        Block toil,bench;
        RectTransform toilRow,toilKey,toilCloud,benchRow,benchNeedle,benchZone;
        Image toilArc,benchArc,benchFlash,benchHand;
        TextMeshProUGUI toilHold,toilWhat,benchTitle;
        string toilSaid;
        float toilPart,toilWide,toilDone=-9,benchFrom=-1,benchTo=-1,benchWide,struckAt=-9;
        bool toils,struckWell;
        int blows;
        // A blow that has come: a tick, or a dash.
        readonly Image[] blowDots=new Image[CampaignToil.Blows],blowTicks=new Image[CampaignToil.Blows],blowMisses=new Image[CampaignToil.Blows];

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

            bench=Make("Bench",living.transform);
            float ring=HudLook.BenchRing,thick=ring*HudLook.BenchShare;
            Picture(Box(bench.rect,"Halo",middle,0,0,ring*1.7f,ring*1.7f),HudArt.Glow,Of(HudLook.Shadow,.80f));
            benchFlash=Picture(Box(bench.rect,"Flash",middle,0,0,ring*1.9f,ring*1.9f),HudArt.Glow,Color.white);
            benchFlash.canvasRenderer.SetAlpha(0);
            benchRow=Box(bench.rect,"Ring",middle,0,0,0,0);
            Picture(Box(benchRow,"Bed",middle,0,0,ring+3,ring+3),HudArt.Band,Of(HudLook.Shadow,.72f));
            Picture(Box(benchRow,"Back",middle,0,0,ring,ring),HudArt.Band,Of(HudLook.Light,.13f));
            benchArc=Arc(benchRow,"Zone",ring,HudArt.Band,Of(HudLook.Amber));
            benchZone=benchArc.rectTransform;
            benchNeedle=Box(benchRow,"Needle",middle,0,0,0,0);
            float at=(ring-thick)*.5f;
            Picture(Box(benchNeedle,"Shade",middle,0,at,HudLook.BenchNeedle+5,thick+19),null,Of(HudLook.Shadow,.6f));
            benchHand=Picture(Box(benchNeedle,"Hand",middle,0,at,HudLook.BenchNeedle,thick+15),null,Of(HudLook.Light));
            for(int i=0;i<blowDots.Length;i++)
            {
                float x=(i-(blowDots.Length-1)*.5f)*HudLook.BenchPips;
                blowDots[i]=Icon(benchRow,middle,x,0,HudLook.BenchPip*.6f,HudIcon.Dot,Of(HudLook.Light,.34f));
                blowTicks[i]=Icon(benchRow,middle,x,0,HudLook.BenchPip*1.5f,HudIcon.Check,Of(HudLook.Amber));
                blowMisses[i]=Picture(Box(benchRow,"Miss",middle,x,0,HudLook.BenchPip*.8f,2.6f),null,Of(HudLook.Alarm));
            }
            benchTitle=Text(Box(bench.rect,"Title",middle,0,HudLook.BenchTitle,HudLook.PromptWide,24),HudLook.PromptSize,Of(HudLook.Light),
                TextAlignmentOptions.Capline,"",HudFace.Strong);
            var cloud=Box(bench.rect,"Cloud",middle,0,-HudLook.BenchWords,0,HudLook.KeySize+HudLook.SayPadY*2);
            Picture(cloud,HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
            var key=Key(bench.rect,middle,HudLook.KeySize,HudLook.KeyText);
            var strike=Text(Box(bench.rect,"What",middle,0,-HudLook.BenchWords,100,HudLook.KeySize),HudLook.PromptSize,Of(HudLook.Light),
                TextAlignmentOptions.CaplineLeft,HudWords.Strike,HudFace.Strong);
            float words=Mathf.Ceil(strike.preferredWidth)+1;
            benchWide=HudLook.KeySize+HudLook.KeyGap+words;
            Move(key,-(benchWide-HudLook.KeySize)*.5f,-HudLook.BenchWords);
            strike.rectTransform.sizeDelta=new Vector2(words,HudLook.KeySize);
            Move(strike.rectTransform,(benchWide-words)*.5f,-HudLook.BenchWords);
            cloud.sizeDelta=new Vector2(benchWide+HudLook.SayPadX*2,cloud.sizeDelta.y);
            Blows(0);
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

        void Bench(bool on,float dt)
        {
            // Another piece lies on the bench.
            if(on && (CampaignToil.Blow<blows || bench.Shown<=0))
            {
                struckAt=-9;
                Blows(0);
                benchTitle.text=CampaignToil.Words ?? "";
            }
            bench.Step(on ? 1 : 0,dt,.16f,.55f);
            if(bench.Shown<=0) return;
            if(on && CampaignToil.Blow>blows && blows<blowDots.Length)
            {
                struckAt=Time.time;
                struckWell=CampaignToil.Hit;
                benchFlash.color=Of(struckWell ? HudLook.Amber : HudLook.Blow);
                blowTicks[blows].enabled=struckWell;
                blowMisses[blows].enabled=!struckWell;
                blowDots[blows].enabled=false;
                blows++;
            }
            float age=Time.time-struckAt,since=age-HudLook.BenchStill;
            // The next zone is there at once, and the needle at the top again. The eye wants to see where the blow fell.
            if(on && since>=0)
            {
                benchNeedle.localRotation=Quaternion.Euler(0,0,-360*CampaignToil.Needle);
                float from=CampaignToil.From,to=CampaignToil.To;
                if(from!=benchFrom || to!=benchTo)
                {
                    benchFrom=from;
                    benchTo=to;
                    // The zone may lie across the top of the ring.
                    benchArc.fillAmount=Mathf.Repeat(to-from,1);
                    benchZone.localRotation=Quaternion.Euler(0,0,-360*from);
                }
            }
            Dim(benchArc,on && since>=0 && blows<blowDots.Length ? Ease(since/.14f) : 1);
            benchHand.canvasRenderer.SetColor(since<0 ? struckWell ? warmth : alarm : Color.white);
            // A good blow swells, a bad one shakes.
            float big=1+(struckWell ? HudLook.BenchPunch*Mathf.Exp(-age*9) : 0),aside=struckWell ? 0 : HudLook.BenchShake*Mathf.Exp(-age*10)*Mathf.Sin(age*75);
            benchRow.localScale=new Vector3(big,big,1);
            benchRow.anchoredPosition=new Vector2(age<1 ? aside : 0,0);
            Dim(benchFlash,age<1 ? (struckWell ? .62f : .42f)*Mathf.Exp(-age*5.5f)*Mathf.Clamp01(age/.03f) : 0);
        }

        void Blows(int come)
        {
            blows=come;
            for(int i=0;i<blowDots.Length;i++)
            {
                blowDots[i].enabled=i>=come;
                blowTicks[i].enabled=blowMisses[i].enabled=false;
            }
        }
    }
}
