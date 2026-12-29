using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // How much of the forest gets a sign on the screen. Chosen in the settings, kept on this machine.
    // Fewer: the goal and the cabin, and a job while Tab is held. None: not even these, the line with the goal stays.
    // What somebody has asked for is shown in any case: a place a friend points at, what the binoculars find, the fallen friend for
    // whoever brings the cure.
    internal static class HudMarks
    {
        internal const int All=0,Fewer=1,None=2;
        const string Key="DebtHunt.Marks";
        static int level=-1;

        internal static int Level
        {
            get => level<0 ? level=Mathf.Clamp(PlayerPrefs.GetInt(Key,All),All,None) : level;
            set
            {
                value=Mathf.Clamp(value,All,None);
                if(value==Level) return;
                level=value;
                PlayerPrefs.SetInt(Key,value);
            }
        }
    }

    // One glance tells what to do next and where the cabin is: a line under the clock that never goes out, its mark in the world and
    // the way home.
    internal sealed partial class CampaignHud
    {
        enum Goes { Nothing, Here, Done, Away }

        Block goal;
        RectTransform goalRow,goalStrike,goalBar;
        CanvasGroup goalGroup;
        Image goalIcon,goalGlow,goalFill;
        TextMeshProUGUI goalText,goalMore,goalCount;
        Image goalPatch;
        Goes goes;
        string goalId="",goalPast="",goalSaid="",goalNote="",heard;
        HudIcon goalPicture;
        int goalHave=-1,goalNeed=-1;
        bool goalHurry,goalHome;
        // What is done is gray and pale.
        static readonly Color spent=new(.70f,.78f,.80f,.72f);
        float goesSince=-9,goalPastAt=-99,goalNext,spokeAt=-99,goalWarm,goalHot,goalCut,goalTall=HudLook.GoalTall,goalRoom,goalPart,goalWide;
        Vector2 goalStands;
        Color goalTone=Color.clear;
        readonly Queue<string> reached=new();
        Sign goalSign,homeSign;

        void BuildGoal()
        {
            goal=Make("Goal",living.transform);
            goalRow=Box(goal.rect,"Row",upperLeft,HudLook.Side,0,HudLook.GoalWide,HudLook.GoalTall);
            goalGroup=goalRow.gameObject.AddComponent<CanvasGroup>();
            goalGroup.alpha=0;
            goalPatch=Backing(goalRow,upperLeft,HudLook.Ring+HudLook.RingGap-HudLook.PlateSide,-HudLook.PlateOver);
            goalPatch.pixelsPerUnitMultiplier=HudLook.PlateCorner;
            float left=(HudLook.Ring-HudLook.GoalIcon)*.5f,lift=(HudLook.GoalTall-HudLook.GoalIcon)*.5f,round=(HudLook.GoalIcon-HudLook.GoalGlow)*.5f;
            goalGlow=Picture(Box(goalRow,"Glow",upperLeft,left+round,lift+round,HudLook.GoalGlow,HudLook.GoalGlow),HudArt.Glow,Of(HudLook.Amber));
            Centre(goalGlow.rectTransform);
            goalGlow.canvasRenderer.SetAlpha(0);
            goalIcon=Icon(goalRow,upperLeft,left,lift,HudLook.GoalIcon,HudIcon.Mark,Of(HudLook.Amber));
            Centre(goalIcon.rectTransform);
            float x=HudLook.Ring+HudLook.RingGap;
            goalText=Text(Box(goalRow,"Words",upperLeft,x,0,HudLook.GoalWide,HudLook.GoalTall),HudLook.GoalSize,Of(HudLook.Light),
                TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);
            goalMore=Text(Box(goalRow,"More",upperLeft,x,HudLook.GoalTall,HudLook.GoalWide,HudLook.GoalMoreTall),HudLook.LineSize,Of(HudLook.Muted),
                TextAlignmentOptions.CaplineLeft);
            goalBar=Box(goalRow,"Bar",upperLeft,x,0,HudLook.GoalBarWide,HudLook.GoalBarTall);
            Picture(goalBar,null,Of(HudLook.Light,.20f));
            goalFill=Picture(Box(goalBar,"Part",lowerLeft,0,0,HudLook.GoalBarWide,HudLook.GoalBarTall),null,Of(HudLook.Amber));
            goalCount=Text(Box(goalRow,"Progress",upperLeft,x+HudLook.GoalBarWide+13,0,240,HudLook.GoalMoreTall),HudLook.LineSize,Of(HudLook.Light),
                TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);
            goalStrike=Box(goalRow,"Strike",upperLeft,x-5,HudLook.GoalTall*.5f,0,HudLook.GoalStrike);
            Picture(goalStrike,null,Of(HudLook.Amber,.9f));
            goalStrike.localScale=new Vector3(0,1,1);
            goalSign=NewSign(HudIcon.Mark,HudLook.Amber);
            homeSign=NewSign(HudIcon.House,HudLook.Light);
            homeSign.size=HudLook.HomeMark;
            goalSign.away.fontSize=HudLook.GoalAway;
            goalSign.name.fontSize=HudLook.GoalAway;
        }

        // The state says so in the moment in which it happens. The next goal may stand there already.
        void Fulfilled(string text)
        {
            // Whoever has just listened needs no tick for it.
            if(!string.IsNullOrEmpty(text) && reached.Count<4 && (text!=heard || goes==Goes.Here)) reached.Enqueue(text);
        }

        void Goal(float dt)
        {
            var next=state.Aim;
            bool has=!string.IsNullOrEmpty(next.id) && !string.IsNullOrEmpty(next.text);
            // The card of the morning speaks of the money. The goal says it again when the card is gone.
            if(CardStands && next.icon==HudIcon.Coin) has=false;
            float age=Time.time-goesSince;
            if(hush>0) spokeAt=Time.time;
            // Whoever stands before him has heard him out. The line is for those who have walked away.
            if(next.id=="talk" && Time.time<spokeAt+HudLook.GoalHeard)
            {
                heard=next.text;
                has=false;
            }
            switch(goes)
            {
                case Goes.Nothing:
                    // Somebody speaks. What he wants is written down after his last word.
                    if(hush>0) break;
                    if(reached.Count>0)
                    {
                        // Fulfilled before anybody could read it. Of several only the last one is worth the time.
                        while(reached.Count>1) reached.Dequeue();
                        Write(reached.Peek());
                        Remark("",0,0);
                        Now(Goes.Here);
                        Fulfil();
                    }
                    else if(has) Arrive(next);
                    break;
                case Goes.Here:
                    if(reached.Count>0) Fulfil();
                    else if(!has || next.id!=goalId) Now(Goes.Away);
                    else Follow(next);
                    break;
                case Goes.Done: if(age>=HudLook.GoalDone) Now(Goes.Away); break;
                case Goes.Away:
                    if(age<HudLook.GoalOut) break;
                    goalPast=goalPicture==HudIcon.Check ? "" : goalId;
                    goalPastAt=Time.time;
                    goalId="";
                    Now(Goes.Nothing);
                    break;
            }

            // The lines below make room for it, and keep it while one goal follows another.
            float room=!lies && (goes!=Goes.Nothing || has) ? HudLook.GoalDrop+goalTall+HudLook.GoalUnder-HudLook.NoteDrop : 0;
            goalRoom=Near(goalRoom,room,dt);
            goal.Step(goes==Goes.Nothing || lies ? 0 : 1,dt,.2f,.35f);
            if(goes==Goes.Nothing) return;

            age=Time.time-goesSince;
            bool comes=goes==Goes.Here,leaves=goes==Goes.Away;
            float here=comes ? Ease(age/HudLook.GoalIn) : 1,shows=leaves ? 1-Ease(age/HudLook.GoalOut) : comes ? Ease(age/(HudLook.GoalIn*.7f)) : 1;
            if(goalGroup.alpha!=shows) goalGroup.alpha=shows;
            var stands=new Vector2(HudLook.Side-HudLook.GoalSlide*(1-here),HudLook.Top+HudLook.Ring+HudLook.GoalDrop-(leaves ? 7*(1-shows) : 0));
            if(stands!=goalStands)
            {
                goalStands=stands;
                Move(goalRow,stands.x,stands.y);
            }

            Back(goalPatch,Mathf.Max(goalWide,Mathf.Max(goalNote is {Length: >0} ? goalMore.preferredWidth : 0,goalCount.enabled ? HudLook.GoalBarWide+90 : 0)),goalTall,dt,
                HudLook.PlateSide,HudLook.PlateOver,!night ? HudLook.PlateDay : Lamplit ? HudLook.PlateHome : HudLook.PlateNight);
            Bright(goalMore);

            // New or further than before: amber that cools down. In a hurry it does not cool, it breathes.
            goalWarm=Mathf.Max(0,goalWarm-dt/HudLook.GoalCool);
            goalHot=Mathf.MoveTowards(goalHot,goalHurry ? 1 : 0,dt/.6f);
            goalCut=Mathf.MoveTowards(goalCut,goes is Goes.Done or Goes.Away && goalPicture==HudIcon.Check ? 1 : 0,dt/.4f);
            float breath=Breath();
            var tone=Color.Lerp(Color.white,warmth,Mathf.Lerp(Ease(goalWarm*1.4f),1-.45f*breath,goalHot));
            tone=Color.Lerp(tone,spent,Ease(goalCut));
            if(tone!=goalTone)
            {
                goalTone=tone;
                goalText.canvasRenderer.SetColor(tone);
            }
            // The arrival is a wave that runs out, never further than to the edge of the screen. What stands there for minutes only has a
            // faint light behind it.
            Dim(goalGlow,Mathf.Max(HudLook.GoalShine*Ease(goalWarm),HudLook.GoalHeat*(goalHot-breath))*(night || last ? HudLook.GoalShineNight : 1)*Mathf.Max(0,2*here-1));
            float wide=1+Mathf.Lerp(HudLook.GoalWave,-.1f,goalHot)*(1-goalWarm),pop=1+.42f*Mathf.Exp(-age*7)*(goes is Goes.Here or Goes.Done ? 1 : 0);
            goalGlow.rectTransform.localScale=new Vector3(wide,wide,1);
            goalIcon.rectTransform.localScale=new Vector3(pop,pop,1);
            goalStrike.localScale=new Vector3(Ease(goalCut),1,1);
            float part=goalNeed>1 ? Mathf.Clamp01((float)goalHave/goalNeed) : 0;
            if(goalPart!=part)
            {
                goalPart=Mathf.Abs(part-goalPart)<.002f ? part : Mathf.Lerp(goalPart,part,1-Mathf.Exp(-6*dt));
                goalFill.rectTransform.localScale=new Vector3(goalPart,1,1);
            }
        }

        // 0 bright, 1 the faint end of a breath.
        float Breath() => goalHot*(.5f-.5f*Mathf.Cos(Time.time*2*Mathf.PI/HudLook.GoalBreath));

        void Now(Goes next)
        {
            goes=next;
            goesSince=Time.time;
        }

        void Arrive(in CampaignState.Goal next)
        {
            // Who walks to and fro on a border hears the same two again and again. What he had a moment ago comes back without a word.
            bool known=next.id==goalPast && Time.time<goalPastAt+HudLook.GoalKnown;
            goalId=next.id;
            goalSaid=goalNote=null;
            goalHave=goalNeed=-1;
            goalCut=goalPart=0;
            goalFill.rectTransform.localScale=new Vector3(0,1,1);
            Now(Goes.Here);
            Follow(next);
            goalWarm=known ? 0 : 1;
            goalSign.born=Time.time;
            if(known || Time.time<goalNext) return;
            goalNext=Time.time+HudLook.GoalQuiet;
            CampaignSound.Ui("goal_new",.6f);
        }

        // The words may change on the way: the price, the day, how much is left to do.
        void Follow(in CampaignState.Goal now)
        {
            if(now.text!=goalSaid) Write(now.text);
            if(now.have>goalHave && goalHave>=0) goalWarm=Mathf.Max(goalWarm,.8f);
            if((now.more??"")!=goalNote || now.have!=goalHave || now.need!=goalNeed || now.icon!=goalPicture) Paint(now.icon);
            Remark(now.more,now.have,now.need);
            goalHurry=now.hurry;
        }

        void Paint(HudIcon icon)
        {
            var shows=HudArt.Icon(icon==HudIcon.Pack && Carted(goalId) ? HudIcon.Cart : icon);
            if(goalPicture==icon && goalIcon.sprite==shows) return;
            goalPicture=icon;
            goalIcon.sprite=shows;
            if(icon!=HudIcon.Check) goalSign.icon.sprite=shows;
        }

        // Goals of the cart carry the picture of the cart, and only what goes into the pockets that of a backpack.
        static bool Carted(string id) => id is "cart" or "load" or "park" or "push" || id.StartsWith("cart/",System.StringComparison.Ordinal) ||
            id.StartsWith("site/",System.StringComparison.Ordinal) || id is "slip/cart" or "fetch/cart";

        void Fulfil()
        {
            string text=reached.Dequeue();
            if(text!=goalSaid) Write(text);
            goalHurry=false;
            // The debt is paid in one go. The cart has got one thing more.
            if(goalNeed>1) Remark(goalNote,goalPicture==HudIcon.Coin ? goalNeed : Mathf.Min(goalHave+1,goalNeed),goalNeed);
            Paint(HudIcon.Check);
            goalWarm=1;
            Now(Goes.Done);
            CampaignSound.Ui("goal_done",.6f);
        }

        // One line, always. What is too long for it is written smaller.
        void Write(string text)
        {
            goalSaid=text;
            goalText.fontSize=HudLook.GoalSize;
            goalText.text=text;
            goalWide=goalText.preferredWidth;
            if(goalWide>HudLook.GoalWide)
            {
                goalText.fontSize=HudLook.GoalSize*Mathf.Max(.7f,HudLook.GoalWide/goalWide);
                goalWide=goalText.preferredWidth;
            }
            goalStrike.sizeDelta=new Vector2(goalWide+10,HudLook.GoalStrike);
        }

        // The small line below it, and how much of it is done.
        void Remark(string more,int have,int need)
        {
            more??="";
            if(more==goalNote && have==goalHave && need==goalNeed) return;
            if(more!=goalNote) goalMore.text=more;
            goalNote=more;
            goalHave=have;
            goalNeed=need;
            float y=HudLook.GoalTall+(more.Length>0 ? HudLook.GoalMoreTall : 0);
            // Money for the collector, or things on the cart.
            bool money=goalPicture==HudIcon.Coin,counts=need>1 && (money || goalPicture==HudIcon.Pack);
            if(goalBar.gameObject.activeSelf!=counts) goalBar.gameObject.SetActive(counts);
            // How much money it is the small line usually says itself, together with what it means. About the cart it says nothing.
            goalCount.enabled=counts && (more.Length==0 || !money);
            if(counts)
            {
                if(goalCount.enabled) goalCount.SetText(CampaignWords.T(money ? HudWords.Sum : HudWords.Count),Mathf.Min(have,need),need);
                y+=HudLook.GoalBarDrop;
                Move(goalBar,goalBar.anchoredPosition.x,y);
                Move(goalCount.rectTransform,goalCount.rectTransform.anchoredPosition.x,y+(HudLook.GoalBarTall-HudLook.GoalMoreTall)*.5f);
                y+=HudLook.GoalBarTall+5;
            }
            goalTall=y;
        }

        // --- where that is, and where home is ----------------------------------------------------------

        static float Flat(Vector3 a,Vector3 b) => Mathf.Sqrt((a.x-b.x)*(a.x-b.x)+(a.z-b.z)*(a.z-b.z));

        // They choose their places first. Everything else goes out of their way.
        bool Guides(float dt)
        {
            Vector3 me=player.transform.position,home=state.Home ? state.Home.transform.position : me;
            var place=state.Aim.at;
            float away=Flat(home,me),shows=0;
            bool leads=goes==Goes.Here && place.HasValue && HudMarks.Level<HudMarks.None,same=leads && !state.Aim.via.HasValue && Flat(place.Value,home)<HudLook.HomeSame;
            if(leads)
            {
                // With the cart the mark stands at the next bend of the road, and the number tells how far the road still is.
                goalSign.at=state.Aim.via ?? place.Value;
                goalSign.way=state.Aim.via.HasValue ? state.Aim.way : 0;
                float far=Vector3.Distance(goalSign.at,me);
                // Near by it hovers above the thing. Far away the thing is smaller than the sign.
                goalSign.lift=Mathf.Lerp(HudLook.MarkLift,0,Mathf.InverseLerp(6,60,far));
                goalSign.size=HudLook.GoalMark*(1-.07f*Breath());
                // Within reach of the hand the prompt says the rest.
                goalSign.hasty=Told();
                shows=goalSign.hasty ? 0 : Mathf.Lerp(1,Mathf.InverseLerp(HudLook.GoalPrompt*.5f,HudLook.GoalPrompt,far),prompt.Shown)*(1-bench.Shown);
            }
            bool named=same && away>HudLook.HomeFrom;
            if(named!=goalHome)
            {
                goalHome=named;
                Label(goalSign,named ? HudWords.Cabin : "");
            }
            bool any=Show(goalSign,goalSign.at,shows,true,dt);
            homeSign.at=home+Vector3.up*HudLook.HomeTall;
            // By day it stands on bright grass.
            float house=same || HudMarks.Level==HudMarks.None ? 0 : (night || last ? HudLook.HomeTone : HudLook.HomeDay)*Mathf.InverseLerp(HudLook.HomeFrom,HudLook.HomeFrom+8,away);
            return Show(homeSign,homeSign.at,house,true,dt) | any;
        }
    }
}
