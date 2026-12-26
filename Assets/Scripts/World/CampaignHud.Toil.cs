using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The work of his hands around the middle of the screen: a ring that fills while the key is held, and at the workbench the tension:
    // three zones on an open ring, a needle that climbs through them, and inside it how far the work has come.
    internal sealed partial class CampaignHud
    {
        Block toil,bench;
        RectTransform toilRow,toilKey,toilCloud,benchRow,benchNeedle,benchKey,benchCloud;
        Image toilArc,benchArc,benchFlash,benchHand,benchWork,benchArrow;
        TextMeshProUGUI toilHold,toilWhat,benchTitle,benchSays,benchNumber,benchNow,benchThen;
        string toilSaid,benchPiece,benchAct;
        float toilPart,toilWide,toilDone=-9,benchCrack=-9,benchWhole=-9;
        bool toils;
        int benchDone=-1,benchZone=-1,benchWorth=-1,benchFull=-1;
        readonly Image[] benchZones=new Image[3],crackDots=new Image[2],crackMarks=new Image[2];
        readonly CanvasGroup[] benchSigns=new CanvasGroup[3];
        static readonly float[] zoneFrom={0,CampaignRules.Slack/100,CampaignRules.Taut/100,1};
        // Pale, warm, and the colour of danger. Price: the work, because it is money.
        static readonly float[][] zoneTone={HudLook.Muted,HudLook.Amber,HudLook.Alarm};
        static readonly float[] zoneRest={.30f,.36f,.50f};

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
            string[] signs={HudWords.Half,HudWords.Once,HudWords.Twice};
            for(int i=0;i<3;i++)
            {
                float from=zoneFrom[i]+(i>0 ? HudLook.BenchSeam : 0),to=zoneFrom[i+1]-(i<2 ? HudLook.BenchSeam : 0);
                var bed=Arc(benchRow,"Bed",ring+3,HudArt.Band,Of(HudLook.Shadow,.72f));
                var zone=benchZones[i]=Arc(benchRow,"Zone",ring,HudArt.Band,Of(zoneTone[i],zoneRest[i]));
                bed.fillAmount=zone.fillAmount=(to-from)*HudLook.BenchSweep;
                bed.rectTransform.localRotation=zone.rectTransform.localRotation=Turned(from);
                float at=Bearing((from+to)*.5f)*Mathf.Deg2Rad;
                // Outside the reach of the needle, on a dark ground of its own: the gloves are bright, and they are always there.
                var sign=Box(bench.rect,"Sign",middle,Mathf.Sin(at)*HudLook.BenchZones,Mathf.Cos(at)*HudLook.BenchZones,54,26);
                benchSigns[i]=sign.gameObject.AddComponent<CanvasGroup>();
                Picture(Box(sign,"Ground",middle,0,0,104,70),HudArt.Soft,Of(HudLook.Shadow,.92f),true,1.5f);
                Text(Whole(sign,"Words"),HudLook.BenchSign,Of(zoneTone[i]),TextAlignmentOptions.Capline,signs[i],HudFace.Strong);
            }
            benchArc=Arc(benchRow,"Tension",ring,HudArt.Band,Of(HudLook.Light));
            benchArc.rectTransform.localRotation=Turned(0);
            benchNeedle=Box(benchRow,"Needle",middle,0,0,0,0);
            float edge=(ring-thick)*.5f;
            Picture(Box(benchNeedle,"Shade",middle,0,edge,HudLook.BenchNeedle+5,thick+19),null,Of(HudLook.Shadow,.6f));
            benchHand=Picture(Box(benchNeedle,"Hand",middle,0,edge,HudLook.BenchNeedle,thick+15),null,Of(HudLook.Light));
            Picture(Box(benchRow,"Bed of the work",middle,0,0,HudLook.BenchInner,HudLook.BenchInner),HudArt.Ring,Of(HudLook.Light,.17f));
            benchWork=Arc(benchRow,"Work",HudLook.BenchInner,HudArt.Ring,Of(HudLook.Price));
            benchNumber=Text(Box(benchRow,"Done",middle,0,5,120,44),HudLook.BenchNumber,Of(HudLook.Light),TextAlignmentOptions.Capline,"",HudFace.Strong);
            // Two chances. The first crack costs a third of the price, the second one everything.
            for(int i=0;i<2;i++)
            {
                float x=(i-.5f)*HudLook.BenchPips;
                crackDots[i]=Icon(benchRow,middle,x,-HudLook.BenchPipDrop,HudLook.BenchPip*.6f,HudIcon.Dot,Of(HudLook.Light,.40f));
                crackMarks[i]=Picture(Box(benchRow,"Crack",middle,x,-HudLook.BenchPipDrop,HudLook.BenchPip*1.2f,3.4f),null,Of(HudLook.Alarm));
                crackMarks[i].rectTransform.localRotation=Quaternion.Euler(0,0,58);
            }
            benchTitle=Text(Box(bench.rect,"Title",middle,0,HudLook.BenchTitle,HudLook.PromptWide,24),HudLook.PromptSize,Of(HudLook.Light),
                TextAlignmentOptions.Capline,"",HudFace.Strong);
            benchCloud=Box(bench.rect,"Cloud",middle,0,-(HudLook.BenchPrices+HudLook.BenchWords)*.5f,0,HudLook.BenchWords-HudLook.BenchPrices+HudLook.KeySize+HudLook.SayPadY*2);
            Picture(benchCloud,HudArt.Soft,Of(HudLook.Shadow,HudLook.SayPlate),true,HudLook.CloudCorner);
            benchNow=Text(Box(bench.rect,"Now",middle,0,-HudLook.BenchPrices,100,24),HudLook.PromptSize,Of(HudLook.Muted),TextAlignmentOptions.CaplineRight,"",HudFace.Strong);
            benchArrow=Icon(bench.rect,middle,0,-HudLook.BenchPrices,13,HudIcon.Arrow,Of(HudLook.Muted));
            benchThen=Text(Box(bench.rect,"Then",middle,0,-HudLook.BenchPrices,120,26),HudLook.BenchPriceSize,Of(HudLook.Price),TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);
            benchKey=Key(bench.rect,middle,HudLook.KeySize,HudLook.KeyText);
            benchSays=Text(Box(bench.rect,"What",middle,0,-HudLook.BenchWords,200,HudLook.KeySize),HudLook.PromptSize,Of(HudLook.Light),
                TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);
        }

        // Degrees clockwise from the top of a point on the open ring: it begins at the lower left and ends at the lower right.
        static float Bearing(float part) => (part-.5f)*360*HudLook.BenchSweep;
        static Quaternion Turned(float part) => Quaternion.Euler(0,0,-Bearing(part));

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
            // Another piece, or the same one some other time.
            if(on && bench.Shown<=0) { benchPiece=null; benchCrack=CampaignToil.CrackedAt; benchWhole=CampaignToil.MendedAt; }
            bench.Step(on ? 1 : 0,dt,.12f,.6f);
            if(bench.Shown<=0) return;
            if(on && benchPiece!=CampaignToil.Piece)
            {
                benchPiece=CampaignToil.Piece;
                benchTitle.text=HudWords.Short(benchPiece);
                benchDone=benchWorth=benchFull=benchZone=-1;
                benchAct=null;
            }
            // A crack that ended it all is still shown while the ring goes out.
            if(CampaignToil.CrackedAt>benchCrack) { benchCrack=CampaignToil.CrackedAt; benchFlash.color=Of(HudLook.Blow); benchDone=-1; }
            if(CampaignToil.MendedAt>benchWhole) { benchWhole=CampaignToil.MendedAt; benchFlash.color=Of(HudLook.Price); }
            float tension=CampaignToil.Tension,cracked=Time.time-benchCrack,whole=Time.time-benchWhole;
            bool numb=CampaignToil.Numb>0;
            benchNeedle.localRotation=Turned(tension/100);
            benchArc.fillAmount=tension/100*HudLook.BenchSweep;
            int zone=tension<CampaignRules.Slack ? 0 : tension<CampaignRules.Taut ? 1 : 2;
            if(zone!=benchZone)
            {
                benchZone=zone;
                benchArc.color=Of(zoneTone[zone],.95f);
                for(int i=0;i<3;i++) benchSigns[i].alpha=i==zone ? 1 : .78f;
                for(int i=0;i<3;i++) benchZones[i].color=Of(zoneTone[i],zoneRest[i]*(i==zone ? 1.25f : 1));
            }
            int cracks=Mathf.Min(2,CampaignToil.Cracks);
            for(int i=0;i<2;i++)
            {
                crackDots[i].enabled=i>=cracks;
                crackMarks[i].enabled=i<cracks;
            }
            if(on) Counted(cracks,numb);
            // From the creak on it trembles, harder and harder. A crack throws it aside.
            float tremble=Mathf.InverseLerp(CampaignRules.Creaks-6,CampaignRules.Breaks,tension)*HudLook.BenchTremble,
                aside=cracked<1 ? HudLook.BenchShake*Mathf.Exp(-cracked*7)*Mathf.Sin(cracked*75) : 0,big=1+(whole<1 ? .07f*Mathf.Exp(-whole*7) : 0);
            benchRow.anchoredPosition=new Vector2(aside+tremble*Mathf.Sin(Time.time*83),tremble*Mathf.Sin(Time.time*97));
            benchRow.localScale=new Vector3(big,big,1);
            benchHand.canvasRenderer.SetColor(numb || cracked<.4f ? alarm : Color.white);
            Dim(benchFlash,cracked<1 ? .62f*Mathf.Exp(-cracked*4) : whole<1 ? .5f*Mathf.Exp(-whole*4) : 0);
        }

        // Percent, prices and the word at the key. Written again only when one of them has changed.
        void Counted(int cracks,bool numb)
        {
            bool polishes=CampaignToil.Done>=CampaignRules.Whole;
            int part=numb ? -2-cracks : polishes ? 1000+Mathf.FloorToInt(CampaignToil.Polish) : Mathf.FloorToInt(CampaignToil.Done);
            benchWork.fillAmount=polishes ? CampaignToil.Polish>0 ? CampaignToil.Polish/CampaignRules.MostPolish : 1 : CampaignToil.Done/100;
            if(part!=benchDone)
            {
                benchDone=part;
                benchNumber.color=Of(numb ? HudLook.Alarm : polishes ? HudLook.Price : HudLook.Light);
                benchNumber.fontSize=numb ? HudLook.PromptSize : HudLook.BenchNumber;
                benchWork.color=Of(polishes && part>1000 ? HudLook.Amber : HudLook.Price);
                if(numb) benchNumber.text=HudWords.Broken;
                else if(part>1000) benchNumber.SetText(HudWords.Shiny,part-1000);
                else benchNumber.SetText(HudWords.Percent,polishes ? 100 : part);
                int done=Mathf.Min(CampaignRules.Whole,Mathf.FloorToInt(CampaignToil.Done)),polish=Mathf.FloorToInt(CampaignToil.Polish);
                int now=state.Price(benchPiece,CampaignRules.Pack(done,polish,cracks)),
                    then=state.Price(benchPiece,CampaignRules.Pack(CampaignRules.Whole,polishes ? CampaignRules.PolishFor(benchPiece) : 0,cracks));
                if(now!=benchWorth || then!=benchFull) Prices(benchWorth=now,benchFull=then);
            }
            string act=CampaignToil.Steadies ? HudWords.Steady : CampaignToil.Pushes && CampaignToil.Tension>=CampaignRules.Creaks ? HudWords.Ease :
                polishes ? HudWords.Polish : HudWords.Mend;
            if(ReferenceEquals(act,benchAct)) return;
            benchAct=act;
            benchSays.text=act;
            benchSays.color=Of(ReferenceEquals(act,HudWords.Ease) ? HudLook.Alarm : HudLook.Light);
            float words=Mathf.Ceil(benchSays.preferredWidth)+1,wide=HudLook.KeySize+HudLook.KeyGap+words;
            Move(benchKey,-(wide-HudLook.KeySize)*.5f,-HudLook.BenchWords);
            benchSays.rectTransform.sizeDelta=new Vector2(words,HudLook.KeySize);
            Move(benchSays.rectTransform,(wide-words)*.5f,-HudLook.BenchWords);
            benchCloud.sizeDelta=new Vector2(Mathf.Max(wide,170)+HudLook.SayPadX*2,benchCloud.sizeDelta.y);
        }

        // What it brings now, and what it can still bring.
        void Prices(int now,int then)
        {
            benchNow.SetText(HudWords.Money,now);
            benchThen.SetText(HudWords.Money,then);
            Move(benchNow.rectTransform,-13-50,-HudLook.BenchPrices);
            Move(benchThen.rectTransform,13+60,-HudLook.BenchPrices);
        }
    }
}
