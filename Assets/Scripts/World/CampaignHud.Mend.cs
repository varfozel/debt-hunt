using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The words round the work at the bench: above it the piece, how well it goes and what it will bring, below it what is to be done now.
    // The work itself is on the bench and not on the screen.
    internal sealed partial class CampaignHud
    {
        Block bench,practice;
        TextMeshProUGUI mendTitle,mendGrade,mendPrice,mendWords,mendHow;
        RectTransform mendTop,mendLow,mendKeys;
        readonly Image[] mendDots=new Image[6];
        Image mendFlash;
        string mendPiece,mendStep,mendName;
        int mendSteps=-1,mendAt=-1,mendWorth=-1;
        float mendBad,mendMistakes,mendSlip=-9,mendGood=-9;
        GameObject[] mendWheel;
        RectTransform mendHand;
        Image mendRing,mendTip;
        const float MendTop=40,MendLow=100;

        void BuildMend()
        {
            if(CampaignState.Sandbox)
            {
                practice=Make("Sandbox",living.transform);
                Picture(Box(practice.rect,"Cloud",upperMiddle,0,44,900,120),HudArt.Glow,Of(HudLook.Shadow,.8f));
                Text(Box(practice.rect,"Title",upperMiddle,0,72,800,30),22,Of(HudLook.Amber),TextAlignmentOptions.Capline,"Repair sandbox",HudFace.Strong);
                Text(Box(practice.rect,"Keys",upperMiddle,0,102,900,28),HudLook.PromptSize,Of(HudLook.Light),TextAlignmentOptions.Capline,
                    "F2: next piece  /  F3: all broken again  /  F4: machines off",HudFace.Strong);
            }
            bench=Make("Bench",living.transform);
            mendFlash=Picture(Whole(bench.rect,"Flash"),HudArt.Glow,Color.white);
            mendFlash.canvasRenderer.SetAlpha(0);
            mendTop=Box(bench.rect,"Above",upperMiddle,0,MendTop,0,0);
            Picture(Box(mendTop,"Cloud",middle,0,-14,560,130),HudArt.Glow,Of(HudLook.Shadow,.85f));
            mendTitle=Text(Box(mendTop,"Title",middle,0,0,600,30),24,Of(HudLook.Light),TextAlignmentOptions.Capline,"",HudFace.Strong);
            mendGrade=Text(Box(mendTop,"Grade",middle,-10-150,-32,300,26),HudLook.PromptSize,Of(HudLook.Muted),TextAlignmentOptions.CaplineRight,"",HudFace.Strong);
            mendPrice=Text(Box(mendTop,"Price",middle,10+150,-32,300,26),HudLook.PromptSize+3,Of(HudLook.Price),TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);

            mendLow=Box(bench.rect,"Below",lowerMiddle,0,MendLow,0,0);
            Picture(Box(mendLow,"Cloud",middle,0,-14,1250,260),HudArt.Glow,Of(HudLook.Shadow,.95f));
            for(int i=0;i<mendDots.Length;i++) mendDots[i]=Icon(mendLow,middle,0,40,13,HudIcon.Dot,Of(HudLook.Light));
            mendWords=Text(Box(mendLow,"Words",middle,0,12,940,34),25,Of(HudLook.Light),TextAlignmentOptions.Capline,"",HudFace.Strong);
            mendHow=Text(Box(mendLow,"How",middle,0,-20,940,28),HudLook.PromptSize,Of(HudLook.Clear),TextAlignmentOptions.Capline,"",HudFace.Strong);
            mendKeys=Box(mendLow,"Keys",middle,0,-62,0,0);
            float x=0;
            foreach(var (key,words) in new[]{("E","Stop"),("RMB","Look up"),("R","Turn")})
            {
                var cap=Key(mendKeys,middle,HudLook.KeySize-5,HudLook.KeyText-2);
                var letters=cap.GetComponentInChildren<TextMeshProUGUI>();
                letters.text=key;
                float wide=Mathf.Max(HudLook.KeySize-5,letters.preferredWidth+14);
                cap.sizeDelta=new Vector2(wide,HudLook.KeySize-5);
                Move(cap,x+wide*.5f,0);
                x+=wide+8;
                var t=Text(Box(mendKeys,"Does",middle,0,0,200,HudLook.KeySize),15.5f,Of(HudLook.Muted),TextAlignmentOptions.CaplineLeft,words,HudFace.Strong);
                Move(t.rectTransform,x+100,0);
                x+=t.preferredWidth+26;
            }
            Move(mendKeys,-(x-26)*.5f,-62);
            mendWheel=new[]{mendKeys.GetChild(mendKeys.childCount-2).gameObject,mendKeys.GetChild(mendKeys.childCount-1).gameObject};

            // His hand, over everything else: some work has no tool that would show where it is.
            mendHand=Box(bench.rect,"Hand",middle,0,0,0,0);
            Picture(Box(mendHand,"Shade",middle,0,0,96,96),HudArt.Glow,Of(HudLook.Shadow,1));
            Picture(Box(mendHand,"Edge",middle,0,0,52,52),HudArt.Ring,Of(HudLook.Shadow,1));
            mendRing=Picture(Box(mendHand,"Ring",middle,0,0,46,46),HudArt.Ring,Of(HudLook.Light));
            Icon(mendHand,middle,0,0,20,HudIcon.Dot,Of(HudLook.Shadow));
            mendTip=Icon(mendHand,middle,0,0,14,HudIcon.Dot,Of(HudLook.Light));
            mendHand.gameObject.SetActive(false);
        }

        void Bench(bool on,float dt)
        {
            bench.Step(on ? 1 : 0,dt,.2f,.5f);
            practice?.Step(on ? 0 : 1,dt,.3f,.2f);
            if(bench.Shown<=0) { mendPiece=mendStep=null; return; }
            var stage=CampaignToil.Stage;
            var job=stage?.Job;
            if(on && job!=null)
            {
                Mending(stage,job);
                if(CampaignToil.FinishedAt>mendGood) { mendGood=CampaignToil.FinishedAt; mendFlash.color=Of(HudLook.Price); }
                if(job.mine && job.v[0]>mendMistakes) { mendSlip=Time.time; mendFlash.color=Of(HudLook.Alarm); }
                mendMistakes=job.v[0];
            }
            Pointing(stage,dt);
            float bad=Time.time-mendSlip,good=Time.time-mendGood;
            Dim(mendFlash,bad<1 ? .16f*Mathf.Exp(-bad*5) : good<1 ? .10f*Mathf.Exp(-good*4) : 0);
            float aside=bad<.5f ? 7*Mathf.Exp(-bad*8)*Mathf.Sin(bad*70) : 0,big=1+(good<.6f ? .10f*Mathf.Exp(-good*8) : 0);
            mendGrade.rectTransform.anchoredPosition=new Vector2(-160+aside,-32);
            mendWords.rectTransform.localScale=new Vector3(big,big,1);
        }

        void Pointing(MendStage stage,float dt)
        {
            var job=CampaignToil.Job;
            bool on=job!=null && CampaignToil.Close && eye;
            if(mendHand.gameObject.activeSelf!=on) mendHand.gameObject.SetActive(on);
            if(!on) return;
            var hand=CampaignToil.Hand;
            var v=eye.WorldToViewportPoint(stage.Board.TransformPoint(new Vector3(hand.x,hand.y,-.013f)));
            mendHand.anchoredPosition=new Vector2((v.x-.5f)*size.x,(v.y-.5f)*size.y);
            // It closes when it holds something.
            float s=Mathf.Lerp(mendRing.rectTransform.localScale.x,job.pressed ? .72f : 1,1-Mathf.Exp(-22*dt));
            mendRing.rectTransform.localScale=new Vector3(s,s,1);
            mendRing.color=mendTip.color=Of(job.pressed ? HudLook.Amber : HudLook.Light);
        }

        void Mending(MendStage stage,MendJob job)
        {
            bool machine=CampaignRules.MachineFor(stage.prefab)!=CampaignRules.Craft.None;
            int mended=0;
            if(!machine) CampaignState.Loaded(state.Word(CampaignState.OnBench),out mended);
            CampaignRules.Unpack(mended,out int done,out int quality,out int cracks);
            var recipe=CampaignRules.Recipe(stage.prefab,mended);
            bool whole=done>=CampaignRules.Whole;
            int steps=whole ? Mathf.Max(1,mendSteps) : recipe.Length,at=whole ? steps : stage.Index+(job.Done ? 1 : 0);
            if(mendPiece!=stage.prefab)
            {
                mendPiece=stage.prefab;
                mendTitle.text=HudWords.Short(mendPiece);
                mendSteps=mendAt=mendWorth=-1;
                mendBad=-1;
                mendMistakes=0;
                mendName=null;
                mendGrade.enabled=mendPrice.enabled=!machine;
            }
            if(steps!=mendSteps || at!=mendAt)
            {
                mendSteps=steps;
                mendAt=at;
                for(int i=0;i<mendDots.Length;i++)
                {
                    bool shown=i<steps && steps>1;
                    if(mendDots[i].enabled!=shown) mendDots[i].enabled=shown;
                    if(!shown) continue;
                    Move(mendDots[i].rectTransform,(i-(steps-1)*.5f)*22,40);
                    mendDots[i].color=i<at ? Of(HudLook.Price) : i==at ? Of(HudLook.Amber) : Of(HudLook.Light,.35f);
                }
            }
            string words=CampaignToil.Steadies ? HudWords.Steadies : job.step.words;
            bool turns=job.Turns && job.mine;
            if(mendWheel[0].activeSelf!=turns) foreach(var g in mendWheel) g.SetActive(turns);
            if(!ReferenceEquals(words,mendStep)) { mendStep=words; mendWords.text=words; mendHow.text=CampaignToil.Steadies ? "" : job.step.how; }
            if(machine) return;
            // What it would bring if nothing more went wrong.
            float now=whole ? -quality-2 : quality+(job.mine && !(job.Done && done>CampaignRules.DoneAfter(stage.Index,steps)) ? job.fault*CampaignRules.MostFaults/steps : 0);
            if(Mathf.Abs(now-mendBad)<.2f) return;
            mendBad=now;
            int code=whole ? quality : CampaignRules.Quality(CampaignRules.GradeOf(CampaignRules.Faulty(quality,job.mine ? job.fault : 0,steps)).price);
            string name=CampaignRules.GradeName(code);
            if(name!=mendName)
            {
                mendName=name;
                mendGrade.text=name+" work";
                int percent=CampaignRules.Percent("",code);
                mendGrade.color=Of(percent>100 ? HudLook.Price : percent==100 ? HudLook.Light : percent>=90 ? HudLook.Amber : HudLook.Alarm);
            }
            int worth=state.Price(stage.prefab,CampaignRules.Pack(CampaignRules.Whole,code,cracks));
            if(worth!=mendWorth) mendPrice.SetText(HudWords.Money,mendWorth=worth);
        }
    }
}
