using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // Somebody speaks to him: who, what, and which key goes on. Everything else on the screen steps back until the last word is said.
    internal sealed partial class CampaignHud
    {
        Block speech;
        RectTransform speechPlate,speechKey;
        TextMeshProUGUI speechName,speechText,speechNext;
        readonly Image[] speechDots=new Image[8];
        string speechSaid="",speechWho="";
        int speechIndex=-1,speechCount=-1,speechLong,speechShown;
        float hush,speechAt,speechTall;

        void BuildSpeech()
        {
            speech=Make("Speech",root);
            speechPlate=Box(speech.rect,"Plate",lowerMiddle,0,0,0,0);
            Picture(speechPlate,HudArt.Soft,Of(HudLook.Shadow,HudLook.SpeechPlate),true,HudLook.SpeechCorner);
            speechName=Text(Box(speech.rect,"Name",lowerMiddle,0,0,HudLook.SpeechWide,20),HudLook.SpeechName,Of(HudLook.Amber),
                TextAlignmentOptions.Capline,"",HudFace.Strong);
            speechName.characterSpacing=HudLook.CapsSpacing*2;
            speechText=Text(Box(speech.rect,"Words",lowerMiddle,0,0,HudLook.SpeechWide,40),HudLook.SpeechSize,Of(HudLook.Light),TextAlignmentOptions.Top);
            speechText.textWrappingMode=TextWrappingModes.Normal;
            for(int i=0;i<speechDots.Length;i++)
                speechDots[i]=Icon(speech.rect,lowerMiddle,0,HudLook.SpeechRise+(HudLook.KeySize-HudLook.SpeechDot)*.5f,HudLook.SpeechDot,HudIcon.Dot,Of(HudLook.Light));
            speechKey=Key(speech.rect,lowerMiddle,HudLook.KeySize,HudLook.KeyText-1);
            var cap=speechKey.GetComponentInChildren<TextMeshProUGUI>();
            cap.text=HudWords.Space;
            speechKey.sizeDelta=new Vector2(Mathf.Ceil(cap.preferredWidth)+20,HudLook.KeySize);
            speechNext=Text(Box(speech.rect,"Next",lowerMiddle,0,HudLook.SpeechRise,80,HudLook.KeySize),HudLook.LineSize,Of(HudLook.Light,.92f),
                TextAlignmentOptions.CaplineLeft,HudWords.Next,HudFace.Strong);
            speechNext.rectTransform.sizeDelta=new Vector2(Mathf.Ceil(speechNext.preferredWidth)+1,HudLook.KeySize);
        }

        void Speech(bool dead,float dt)
        {
            bool on=!dead && CampaignTalk.On && !string.IsNullOrEmpty(CampaignTalk.Line);
            if(on)
            {
                // The same words may come twice, so the number of the line counts, too.
                if(CampaignTalk.Index!=speechIndex || CampaignTalk.Line!=speechSaid) Utter(CampaignTalk.Line);
                if(CampaignTalk.Index!=speechIndex || CampaignTalk.Count!=speechCount) Beads(CampaignTalk.Index,CampaignTalk.Count);
                if(CampaignTalk.Who!=speechWho) speechName.text=(speechWho=CampaignTalk.Who??"").ToUpperInvariant();
            }
            hush=Mathf.MoveTowards(hush,on ? 1 : 0,dt/(on ? .3f : .5f));
            speech.Step(on ? 1 : 0,dt,.25f,.35f);
            if(speech.Shown<=0) { speechIndex=speechCount=-1; return; }
            int letters=Mathf.Min(speechLong,(int)((Time.time-speechAt)*HudLook.SpeechPace)+1);
            if(letters!=speechShown) speechText.maxVisibleCharacters=speechShown=letters;
        }

        // The words are laid out as a whole before the first letter is seen, so that none of them jumps to another line.
        void Utter(string line)
        {
            speechSaid=line;
            speechAt=Time.time;
            speechShown=0;
            speechText.text=line;
            speechText.maxVisibleCharacters=0;
            float wide=Mathf.Min(HudLook.SpeechWide,Mathf.Ceil(speechText.preferredWidth)+1);
            float tall=speechText.GetPreferredValues(wide,0).y;
            // Two lines of about the same length instead of a long one and a lonely word.
            if(wide>=HudLook.SpeechWide)
                for(float step=wide*.25f;step>4;step*=.5f)
                    if(speechText.GetPreferredValues(wide-step,0).y<tall+1) wide-=step;
            speechText.rectTransform.sizeDelta=new Vector2(wide,tall);
            speechText.ForceMeshUpdate();
            speechLong=speechText.textInfo.characterCount;
            // A short line leaves the same room as one of two rows: the name must not hop up and down between them.
            float room=Mathf.Max(tall,HudLook.SpeechSize*2.4f),low=HudLook.SpeechRise+HudLook.KeySize+HudLook.SpeechDrop*.5f;
            Move(speechText.rectTransform,0,low+room-tall);
            Move(speechName.rectTransform,0,low+room+HudLook.SpeechGap);
            speechTall=low+room+HudLook.SpeechGap+20;
            speechPlate.sizeDelta=new Vector2(HudLook.SpeechWide+HudLook.SpeechPadX*2,speechTall-HudLook.SpeechRise+HudLook.SpeechPadY*2);
            Move(speechPlate,0,HudLook.SpeechRise-HudLook.SpeechPadY);
        }

        // What has been said is dim, what is being said is amber, the rest is still to come.
        void Beads(int index,int count)
        {
            speechIndex=index;
            speechCount=count;
            int all=count>1 ? Mathf.Min(count,speechDots.Length) : 0;
            float dots=all>0 ? all*HudLook.SpeechDots-(HudLook.SpeechDots-HudLook.SpeechDot)+HudLook.SpeechGap*2 : 0,key=speechKey.sizeDelta.x,
                next=speechNext.rectTransform.sizeDelta.x,x=-(dots+key+HudLook.KeyGap+next)*.5f;
            for(int i=0;i<speechDots.Length;i++)
            {
                var dot=speechDots[i];
                if(dot.enabled!=i<all) dot.enabled=i<all;
                if(i>=all) continue;
                Move(dot.rectTransform,x+i*HudLook.SpeechDots+HudLook.SpeechDot*.5f,HudLook.SpeechRise+(HudLook.KeySize-HudLook.SpeechDot)*.5f);
                dot.color=i==index ? Of(HudLook.Amber) : Of(HudLook.Light,i<index ? .22f : .62f);
            }
            x+=dots;
            Move(speechKey,x+key*.5f,HudLook.SpeechRise);
            x+=key+HudLook.KeyGap;
            Move(speechNext.rectTransform,x+next*.5f,HudLook.SpeechRise);
        }
    }
}
