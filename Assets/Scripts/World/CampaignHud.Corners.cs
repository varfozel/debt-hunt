using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The four corners: time and the rule of the night, money and the debt, the body, the generator.
    internal sealed partial class CampaignHud
    {
        Gauge sun,cash,machine;

        void BuildCorners()
        {
            // The words below the clock reach further into the sky than its shade. Both shades lie under both texts.
            noteShade=Make("Note shade",living.transform);
            var shade=Box(noteShade.rect,"Shade",upperLeft,0,0,HudLook.NoteShadeWide,HudLook.NoteShadeTall);
            shade.pivot=Vector2.zero;
            shade.localScale=new Vector3(1,-1,1);
            Picture(shade,HudArt.Corner,Of(HudLook.Shadow,HudLook.NoteShade));
            sun=new Gauge(Make("Clock",living.transform),upperLeft,HudIcon.Sun,false);
            sun.block.rect.pivot=upperLeft; // it grows out of its corner
            sun.number.richText=true;       // for the words behind the time
            clockPatch=Backing(sun.block.rect,upperLeft,HudLook.Side+HudLook.Ring+HudLook.RingGap-HudLook.PatchSide,HudLook.Top+HudLook.CapsDrop-HudLook.PatchOver);
            clockPatch.transform.SetAsFirstSibling();
            BuildGoal();
            BuildNote();
            BuildWork();
            cash=new Gauge(Make("Money",living.transform),upperRight,HudIcon.Coin,true);
            BuildMoney();
            machine=new Gauge(Make("Generator",living.transform),lowerRight,HudIcon.Can,true);
            BuildMachine();
            BuildBody();
            BuildMorning();
            BuildTitle();
        }

        void WakeAll(float time)
        {
            sun.block.Wake(time);
            cash.block.Wake(time);
            hearts.Wake(time);
            torch.Wake(time);
            slots.Wake(time);
            foreach(var e in errands) if(e.stage==Stage.Open) e.block.Wake(time);
        }

        void Corners(float dt)
        {
            Clock(dt);
            Title(dt);
            Goal(dt);
            Note(dt);
            Money(dt);
            Machine(dt);
            Errands(dt);
            Body(dt);
            Morning(dt);
        }

        // By day a weak letter drowns in the sky, by night a strong one costs the eyes their dark. Before shut eyes nothing rests.
        float Quiet(float rest) => lies ? 0 : state.Clock.IsNight && !Lamplit ? rest : Mathf.Lerp(rest,1,HudLook.DayLift);
        // In the cabin with the lamps on the walls are as bright as by day.
        bool Lamplit => housed && state.Powered;

        // --- clock ------------------------------------------------------------------------

        int day=-1,seconds=-1;
        bool night,last,timed,stands;
        string until=HudWords.Time;
        Image clockPatch;

        float ClockWide => Mathf.Max(sun.caps.preferredWidth,timed ? sun.number.preferredWidth : 0);

        // The words share the line of the number, small as the label above it, and at a fixed place: they must not move with its digits.
        // By day they reach into the bright sky.
        string Until(string words)
        {
            float from=sun.number.GetPreferredValues("0:00").x+HudLook.UntilGap;
            string tint=ColorUtility.ToHtmlStringRGB(Of(night ? HudLook.Muted : HudLook.Clear));
            return FormattableString.Invariant($"{HudWords.Time} <pos={from:0}><size={HudLook.LineSize}><color=#{tint}>{words}");
        }

        void Clock(float dt)
        {
            var clock=state.Clock;
            bool hunt=clock.IsPermanentNight || state.Game.CurrentRunState==GameManager.RunState.EndlessHunt;
            // On the first morning it stands while everybody is inside the fence. Only the host knows that, a guest sees that it has not moved.
            bool waits=clock.CurrentDay==1 && !clock.IsNight && !hunt && (clock.IsPaused || clock.PhaseProgress<.004f),
                turns=clock.CurrentDay!=day || clock.IsNight!=night || hunt!=last;
            if(turns)
            {
                bool first=day<0;
                day=clock.CurrentDay;
                night=clock.IsNight;
                last=hunt;
                // The last morning waits for the collector and the last night for the wolf. Neither runs by the clock.
                timed=!last && day<=CampaignRules.Nights;
                sun.caps.text=HudWords.Phase(day,night,last);
                Move(sun.caps.rectTransform,sun.caps.rectTransform.anchoredPosition.x,
                    Gauge.Row(upperLeft,timed ? HudLook.CapsDrop : (HudLook.Ring-HudLook.Caps)*.5f-1,18));
                sun.icon.sprite=HudArt.Icon(night || last ? HudIcon.Moon : HudIcon.Sun);
                sun.number.enabled=timed;
                seconds=-1;
                sun.block.Wake(HudLook.WakeStart);
                // An ordinary forest has nothing to tell about itself.
                Tell(first && state.World!=default ? Topic.World : night && !last && state.Foretold ? Topic.Rule : Topic.None);
                Herald();
                CardOfTheDay(first);
            }
            if(turns || waits!=stands)
            {
                stands=waits;
                until=Until(stands ? HudWords.UntilSale : night ? HudWords.UntilDawn : HudWords.UntilDark);
                seconds=-1;
            }
            float left=clock.PhaseTimeRemaining;
            int now=timed ? Mathf.CeilToInt(left) : 0;
            if(now!=seconds)
            {
                seconds=now;
                if(timed) sun.number.SetText(CampaignWords.T(until),now/60,now%60);
                // Dusk is a threat, dawn is a promise.
                sun.arc.color=Of(!night && timed && now<=10 ? HudLook.Alarm : night && now>HudLook.LastSeconds ? HudLook.Light : HudLook.Amber);
            }
            if(timed && now<=HudLook.LastSeconds) sun.block.Wake(.5f);
            sun.Fill(timed ? 1-clock.PhaseProgress : 1);
            Back(clockPatch,ClockWide,HudLook.Ring-HudLook.CapsDrop,dt);
            sun.block.Step(Quiet(HudLook.RestClock),dt);
        }

        // --- title of a day or a night --------------------------------------------------------

        Block title;
        RectTransform titleRow;
        TextMeshProUGUI titleBig,titleSmall;
        float titleSince=-99,heralded=-99;

        void BuildTitle()
        {
            title=Make("Title",living.transform);
            titleRow=Box(title.rect,"Row",middle,0,HudLook.StampRise,1000,120);
            Picture(Box(titleRow,"Cloud",middle,0,-12,1000,300),HudArt.Glow,Of(HudLook.Shadow,.5f));
            titleBig=Text(Box(titleRow,"Stamp",middle,0,0,1000,120),HudLook.StampSize,Of(HudLook.Light),TextAlignmentOptions.Capline,"",HudFace.Stamp);
            titleBig.characterSpacing=HudLook.StampSpacing;
            titleSmall=Text(Box(titleRow,"Word",middle,0,-HudLook.StampWordDrop,1000,24),HudLook.StampWord,Of(HudLook.Muted),
                TextAlignmentOptions.Capline,"",HudFace.Strong);
            titleSmall.characterSpacing=HudLook.CapsSpacing*2;
        }

        void Herald()
        {
            titleBig.text=HudWords.Title(day,night,last);
            titleBig.fontSize=HudLook.StampSize;
            titleBig.fontSize=HudLook.StampSize*Mathf.Min(1,HudLook.StampWide/Mathf.Max(1,titleBig.preferredWidth));
            titleBig.color=Of(last ? HudLook.Blow : HudLook.Light);
            titleSmall.text=last ? "" : night ? state.Foretold ? CampaignRules.Title(CampaignRules.Rule(day)).ToUpperInvariant() : "" :
                CampaignRules.IsVisit(day) ? HudWords.Payday : "";
            titleSince=heralded=Time.time;
        }

        void Title(float dt)
        {
            // Nobody writes a title over somebody who speaks.
            if(hush>0 && title.Shown<=0) titleSince=Time.time;
            float t=Time.time-titleSince-HudLook.StampWait;
            // Nor over the ring his hands are working in. When they rest it is still news, or it is not and nobody misses it.
            if(CampaignToil.On && t<HudLook.StampTime)
            {
                if(title.Shown<=0 && Time.time<heralded+HudLook.StampLate) titleSince=Time.time;
                t=-1;
            }
            bool on=t>0 && t<HudLook.StampTime;
            if(!on && title.Shown<=0) return;
            title.Step(on ? 1 : 0,dt,1.1f,1.5f);
            // It comes slowly closer, as if somebody leaned over the paper.
            float near=1+HudLook.StampGrow*Mathf.Clamp01(t/(HudLook.StampTime+1.5f));
            titleRow.localScale=new Vector3(near,near,1);
        }

        // --- rule of the night, condition of the forest -------------------------------------

        enum Topic { None, World, Rule }
        Block note,noteShade;
        TextMeshProUGUI noteTitle,noteText;
        RectTransform noteBar;
        CanvasGroup noteMore;
        Topic topic,wanted;
        float noteSince,moreShown;

        void BuildNote()
        {
            note=Make("Note",living.transform);
            float y=HudLook.Top+HudLook.Ring+HudLook.NoteDrop,x=HudLook.Side+HudLook.NoteIn+HudLook.NoteBar+HudLook.NoteIndent;
            noteTitle=Text(Box(note.rect,"Title",upperLeft,x,y,HudLook.NoteWide,26),HudLook.TitleSize,Of(HudLook.Light),TextAlignmentOptions.TopLeft,"",HudFace.Strong);
            var more=Box(note.rect,"More",upperLeft,x,y+24+HudLook.NoteGap,HudLook.NoteWide,60);
            noteMore=more.gameObject.AddComponent<CanvasGroup>();
            noteText=Text(more,HudLook.LineSize,Of(HudLook.Light,.88f),TextAlignmentOptions.TopLeft);
            noteText.textWrappingMode=TextWrappingModes.Normal;
            noteBar=Box(note.rect,"Bar",upperLeft,HudLook.Side+HudLook.NoteIn,y+2,HudLook.NoteBar,20);
            Picture(noteBar,null,Of(HudLook.Amber));
        }

        void Tell(Topic next) => wanted=next;

        void Note(float dt)
        {
            float age=Time.time-noteSince;
            if(topic==Topic.World && age>HudLook.WorldTime && wanted==Topic.World) Tell(night && !last && state.Foretold ? Topic.Rule : Topic.None);
            // The old words go out before the new ones come, and those do not say the same while the title still says it.
            bool stamped=title.Shown>0 || Time.time<titleSince+HudLook.StampWait+HudLook.StampTime;
            // As long as the first morning stands there is one thing to learn at a time, and it is not what the moon does. After that
            // it waits for a quiet moment: what kind of forest this is will be true all week.
            bool busy=stands || wanted==Topic.World && (lines.Count>0 || Time.time<spoken+HudLook.NoteQuiet);
            if(wanted!=topic && note.Shown<=0 && (wanted==Topic.None || !stamped && !busy))
            {
                topic=wanted;
                noteSince=Time.time;
                age=0;
                moreShown=1;
                if(topic==Topic.World) Words(CampaignRules.Title(state.World),CampaignRules.Note(state.World));
                if(topic==Topic.Rule) Words(CampaignRules.Title(CampaignRules.Rule(day)),CampaignRules.Warning(CampaignRules.Rule(day)));
            }
            bool full=topic!=Topic.None && age<(topic==Topic.Rule ? HudLook.RuleTime : HudLook.WorldTime);
            moreShown=Mathf.MoveTowards(moreShown,full ? 1 : 0,dt/.9f);
            if(noteMore.alpha!=moreShown) noteMore.alpha=moreShown;
            if(moreShown<=0 && topic==Topic.Rule && !reminded)
            {
                reminded=true;
                noteTitle.text=HudWords.Reminder(CampaignRules.Rule(day));
            }
            float tall=Mathf.Lerp(19,noteTall,Ease(moreShown));
            if(!Mathf.Approximately(noteBar.sizeDelta.y,tall)) noteBar.sizeDelta=new Vector2(HudLook.NoteBar,tall);
            // It stands below the goal, however tall that is.
            if(note.rect.anchoredPosition.y!=-goalRoom) note.rect.anchoredPosition=new Vector2(0,-goalRoom);
            // The lines about the work stand in its place. They step aside first.
            bool crowded=workSeen && workTop<HudLook.NoteDrop+goalRoom+Room()-5;
            note.Step(lies || wanted!=topic || topic==Topic.None || (crowded && note.Shown<=0) ? 0 : full ? 1 :
                // The first night has no rule to remember, only a name. When it is gone for tonight, its habits matter no more.
                topic==Topic.Rule && (CampaignRules.Rule(day)==NightRule.First || state.On(CampaignState.GoneTonight)) ? 0 : Quiet(HudLook.RestClock),dt,.5f,.7f);
        }

        float noteTall;
        bool reminded;

        // What the note takes away from the lines below it. They follow when its words are gone, not while they fade.
        float Room() => topic==Topic.None || (wanted!=topic && note.Shown<=0) ? 0 : (moreShown>0 ? noteTall : 19)+HudLook.WorkDrop;

        void Words(string title,string more)
        {
            reminded=false;
            noteTitle.text=title;
            noteText.text=more;
            noteTall=24+HudLook.NoteGap+noteText.GetPreferredValues(HudLook.NoteWide,0).y-4;
        }

        // --- money ------------------------------------------------------------------------

        TextMeshProUGUI gain,payment,countdown;
        Image paymentPatch;
        CanvasGroup gainGroup,paymentGroup;
        int money=int.MinValue,due=-1,owed=-1,visit=-1,waits=-1;
        CampaignState.Call collector;
        bool paid,warned,gained;
        string wants;
        float gainUntil;
        // What turns Light into the other colours when it is multiplied.
        static readonly Color warmth=new(1,.74f,.39f),alarm=new(1,.62f,.51f);

        void BuildMoney()
        {
            var b=cash.block.rect;
            cash.caps.text=HudWords.Cash;
            float beside=HudLook.Side+HudLook.Ring+HudLook.RingGap;
            var g=Box(b,"Gain",upperRight,beside,HudLook.Top+HudLook.CapsDrop-3,300,20);
            gainGroup=g.gameObject.AddComponent<CanvasGroup>();
            gainGroup.alpha=0;
            gain=Text(g,HudLook.LineSize,Of(HudLook.Amber),TextAlignmentOptions.TopRight,"",HudFace.Strong);
            var next=Box(b,"Payment",upperRight,HudLook.Side,HudLook.Top+HudLook.Ring+HudLook.PayDrop,460,22);
            paymentGroup=next.gameObject.AddComponent<CanvasGroup>();
            paymentPatch=Backing(next,upperRight,-HudLook.PatchSide,-HudLook.PatchOver);
            payment=Text(Box(next,"Words",upperRight,0,0,460,22),HudLook.LineSize,Of(HudLook.Muted),TextAlignmentOptions.TopRight);
            countdown=Text(Box(b,"Countdown",upperRight,HudLook.Side,HudLook.Top,HudLook.Ring,HudLook.Ring),
                HudLook.TitleSize,Of(HudLook.Amber),TextAlignmentOptions.Capline,"",HudFace.Strong);
            countdown.enabled=false;
        }

        void Money(float dt)
        {
            var game=state.Game;
            int now=game.CurrentMoney;
            if(now!=money)
            {
                if(money!=int.MinValue)
                {
                    gained=now>money;
                    gain.SetText(gained ? HudWords.Gain : HudWords.Loss,Mathf.Abs(now-money));
                    gain.color=Of(gained ? HudLook.Amber : HudLook.Alarm);
                    gainUntil=Time.time+HudLook.GainTime;
                    cash.block.Wake(HudLook.WakeLong);
                }
                money=now;
                cash.number.SetText(HudWords.Money,now);
            }
            float g=Mathf.MoveTowards(gainGroup.alpha,Time.time<gainUntil ? 1 : 0,dt*3);
            if(g!=gainGroup.alpha)
            {
                gainGroup.alpha=g;
                cash.caps.alpha=1-g;
                // The sum itself glows in the same colour and cools down.
                cash.number.canvasRenderer.SetColor(Color.Lerp(Color.white,gained ? warmth : alarm,g));
            }

            var call=state.Visit;
            bool clear=game.IsDebtPaid || (game.TargetDebt>0 && state.StillOwed<=0),late=state.Strikes>0;
            string awaiting=state.Awaiting;
            if(awaiting!=wants || call!=collector || clear!=paid || state.DueNow!=due || state.StillOwed!=owed || state.VisitDay!=visit || late!=warned)
            {
                if(visit>=0) cash.block.Wake(HudLook.WakeLong);
                collector=call;
                paid=clear;
                warned=late;
                due=state.DueNow;
                owed=state.StillOwed;
                visit=state.VisitDay;
                payment.text=paid ? HudWords.Paid : HudWords.Payment((int)call,visit,due,owed,wants=awaiting);
                // After one empty hand the next one is the end.
                payment.color=Of(paid || collector is CampaignState.Call.Arriving or CampaignState.Call.Waiting ? HudLook.Amber :
                    warned && due>0 ? HudLook.Alarm : HudLook.Muted);
            }
            bool waiting=!paid && collector==CampaignState.Call.Waiting && state.Awaited;
            if(countdown.enabled!=waiting)
            {
                countdown.enabled=waiting;
                cash.icon.enabled=!waiting;
                cash.arc.color=Of(HudLook.Amber);
                waits=-1;
            }
            if(waiting)
            {
                float left=state.CollectorLeft;
                int whole=Mathf.CeilToInt(left);
                if(whole!=waits)
                {
                    waits=whole;
                    countdown.SetText("{0}",whole);
                    cash.arc.color=countdown.color=Of(whole<=20 ? HudLook.Alarm : HudLook.Amber);
                }
                cash.Fill(left/state.CollectorWaits);
            }
            else cash.Fill(paid ? 1 : state.PaidIn/Mathf.Max(1f,game.TargetDebt));
            if(!paid && state.CollectorHere) cash.block.Wake(.5f);
            // Nobody counts money in the forest at night. In the last hunt it means nothing at all.
            bool matters=!last && (!night || atHome);
            cash.block.Step(matters ? Quiet(HudLook.RestMoney) : 0,dt);
            // The next payment is a thought for the cabin. On the road the sum is enough.
            float line=Mathf.MoveTowards(paymentGroup.alpha,!CardStands && (atHome || paid || cash.block.Woken) ? 1 : 0,dt*(CardStands ? 5 : 1.2f));
            if(line!=paymentGroup.alpha) paymentGroup.alpha=line;
            if(line<=0) return;
            Back(paymentPatch,payment.preferredWidth,HudLook.LineSize*1.3f,dt);
            // Small words at night need the light more than the large sum does.
            if(!paid && !(warned && due>0) && collector is not (CampaignState.Call.Arriving or CampaignState.Call.Waiting)) payment.color=Of(HudLook.Light);
        }

        // --- generator ----------------------------------------------------------------------

        TextMeshProUGUI duty;
        bool atHome,working,taken,scarce,dry,warns,pours;
        int tank=-1,minutes=-1,tonight=-1;

        void BuildMachine()
        {
            machine.caps.text=HudWords.Machine;
            duty=Text(Box(machine.block.rect,"Duty",lowerRight,HudLook.Side,HudLook.Bottom+HudLook.Ring+HudLook.PayDrop-3,460,22),
                HudLook.LineSize,Of(HudLook.Muted),TextAlignmentOptions.TopRight);
        }

        void Machine(float dt)
        {
            var home=state.Home;
            bool near=home && Vector3.Distance(home.transform.position,player.transform.position)<(atHome ? HudLook.BaseNear+4 : HudLook.BaseNear);
            if(near && !atHome) machine.block.Wake(HudLook.WakeLong);
            atHome=near;
            if(near)
            {
                int now=(int)state.Level(CampaignState.Fuel);
                bool on=state.On(CampaignState.Power),gone=state.On(CampaignState.Hostage);
                float lasts=now/CampaignRules.FuelPerSecond;
                int needs=state.TonightNeeds;
                // Not while the last hunt goes on: there is no dawn to reach. The tank is counted in whole percents, four seconds
                // each, so near the border the answer waits for a clear difference.
                bool low=!last && !gone && now+(scarce ? -1 : 1)<needs,empty=!gone && now<=0,can=low && state.CanHere;
                int whole=on ? (int)(lasts/60) : -1;
                // By day a cold machine is nothing to be afraid of. What it means is said when the dark is near.
                // What the coming night needs is worth knowing all day, as long as the tank does not hold it.
                bool soon=night || last || low && state.On(CampaignState.FirstMend) || timed && state.Clock.PhaseTimeRemaining<HudLook.TankWarns;
                if(now!=tank || on!=working || gone!=taken || low!=scarce || empty!=dry || whole!=minutes || soon!=warns || can!=pours || soon && needs!=tonight)
                {
                    if(tank>=0 && (on!=working || gone!=taken || now>tank || low!=scarce || soon && !warns && !on)) machine.block.Wake(HudLook.WakeLong);
                    tank=now; working=on; taken=gone; scarce=low; dry=empty; minutes=whole; warns=soon; pours=can; tonight=needs;
                    machine.number.SetText(HudWords.Percent,gone ? 0 : now);
                    // The last night has no dawn the tank could last for.
                    duty.text=(soon || gone) && !(on && last && !state.On(CampaignState.Line)) ? HudWords.Generator(gone,on,now,low,needs,night,state.On(CampaignState.Line),can) : "";
                    bool danger=night && (!on || low && now<=HudLook.TankAlarm);
                    var tone=danger ? HudLook.Alarm : low || !on ? HudLook.Amber : HudLook.Muted;
                    duty.color=Of(tone);
                    machine.arc.color=Of(danger ? HudLook.Alarm : on ? HudLook.Amber : HudLook.Muted);
                    machine.icon.color=Of(on ? HudLook.Light : HudLook.Muted);
                }
                machine.Fill(gone ? 0 : now/CampaignRules.TankSize);
                // The fence is all that stands between the cabin and the forest.
                if(night && (scarce || !working)) machine.block.Wake(.5f);
            }
            machine.block.Step(near ? Quiet(HudLook.RestMachine) : 0,dt);
        }

        // --- body ---------------------------------------------------------------------------

        Block hearts,torch,noise,breath,bite,talk;
        Image[] heart;
        RectTransform heartRow,noiseRow,breathBar;
        float heartRoom=1,lampRoom=1;
        Image lampIcon,breathFill;
        readonly Image[] waves=new Image[4];
        readonly Image[] pips=new Image[3];
        TextMeshProUGUI biteText;
        CanvasGroup biteWords;
        int beats=-1,lampOn=-1,bitten=-1;
        uint biteOwner=uint.MaxValue;
        string biteId;
        float loud,breathShown=1,biteTextUntil,biteTextShown;
        int tired=-1;
        bool placed;

        void BuildBody()
        {
            hearts=Make("Hearts",living.transform);
            var shade=Box(hearts.rect,"Shade",lowerLeft,0,0,HudLook.ShadeWide*.62f,HudLook.ShadeTall*.62f);
            Picture(shade,HudArt.Corner,Of(HudLook.Shadow,HudLook.Shade));
            float y=HudLook.Bottom+HudLook.BodyRise;
            heart=new Image[Mathf.Clamp(health.MaxHearts,1,5)];
            heartRow=Box(hearts.rect,"Row",lowerLeft,HudLook.Side,y,HudLook.HeartStep*heart.Length,HudLook.HeartSize);
            for(int i=0;i<heart.Length;i++)
                Centre((heart[i]=Icon(heartRow,lowerLeft,i*HudLook.HeartStep-2,0,HudLook.HeartSize,HudIcon.Heart,Of(HudLook.Alarm))).rectTransform);

            torch=Make("Flashlight",living.transform);
            lampIcon=Icon(torch.rect,lowerLeft,HudLook.Side,y,HudLook.LampSize,HudIcon.LampOff,Of(HudLook.Muted));

            noise=Make("Noise",living.transform);
            noiseRow=Box(noise.rect,"Row",lowerLeft,HudLook.Side,y+(HudLook.HeartSize-HudLook.NoiseSize)*.5f,HudLook.NoiseSize,HudLook.NoiseSize);
            Icon(noiseRow,lowerLeft,0,0,HudLook.NoiseSize,HudIcon.NoiseSource,Of(HudLook.Light));
            for(int i=0;i<waves.Length;i++)
                waves[i]=Icon(noiseRow,lowerLeft,0,0,HudLook.NoiseSize,HudIcon.Noise1+i,Of(i<2 ? HudLook.Light : i==2 ? HudLook.Amber : HudLook.Alarm));

            breath=Make("Breath",living.transform);
            var back=Box(breath.rect,"Back",lowerLeft,HudLook.Side,HudLook.Bottom,HudLook.StaminaWide,HudLook.StaminaTall);
            Picture(back,null,Of(HudLook.Light,.18f));
            breathBar=Box(back,"Left",lowerLeft,0,0,HudLook.StaminaWide,HudLook.StaminaTall);
            breathFill=Picture(breathBar,null,Of(HudLook.Light));

            bite=Make("Bite",living.transform);
            float up=HudLook.Bottom+HudLook.BiteRise;
            Icon(bite.rect,lowerLeft,HudLook.Side+1,up,HudLook.BiteIcon,HudIcon.Bite,Of(HudLook.Alarm));
            for(int i=0;i<pips.Length;i++)
                pips[i]=Icon(bite.rect,lowerLeft,HudLook.Side+HudLook.BiteIcon+9+i*11,up+HudLook.BiteIcon*.5f-3.5f,7,HudIcon.Dot,Of(HudLook.Alarm));
            var words=Box(bite.rect,"Words",lowerLeft,HudLook.Side+HudLook.BiteIcon+48,up,420,HudLook.BiteIcon);
            biteWords=words.gameObject.AddComponent<CanvasGroup>();
            biteText=Text(words,HudLook.LineSize,Of(HudLook.Alarm),TextAlignmentOptions.CaplineLeft);

            talk=Make("Talk",living.transform);
        }

        void Body(float dt)
        {
            int now=health.CurrentHearts;
            if(now!=beats)
            {
                beats=now;
                for(int i=0;i<heart.Length;i++)
                {
                    bool alive=i<now;
                    heart[i].sprite=HudArt.Icon(alive ? HudIcon.Heart : HudIcon.HeartLost);
                    heart[i].color=Of(alive ? HudLook.Alarm : HudLook.Muted);
                }
                hearts.Wake(HudLook.WakeLong);
            }
            // The last heart is never dim, and it beats.
            bool weak=now<=1 && heart.Length>1;
            float swell=weak && now>0 ? 1+.07f*Pulse(Mathf.Repeat(Time.time,1.05f)) : 1;
            if(heart[0].rectTransform.localScale.x!=swell) heart[0].rectTransform.localScale=new Vector3(swell,swell,1);
            // Whole and in daylight nobody thinks of his heart.
            hearts.Step(weak && !lies ? 1 : now>=heart.Length && !night ? 0 : Quiet(HudLook.RestHearts),dt);

            int lit=lamp && lamp.IsOn ? 1 : 0;
            if(lit!=lampOn)
            {
                if(lampOn>=0) torch.Wake(HudLook.WakeShort);
                lampOn=lit;
                lampIcon.sprite=HudArt.Icon(lit>0 ? HudIcon.LampOn : HudIcon.LampOff);
                lampIcon.color=Of(lit>0 ? HudLook.Amber : HudLook.Muted);
            }
            torch.Step(lit>0 || night ? Quiet(HudLook.RestLamp) : 0,dt);

            // What is not shown leaves no gap: the row closes up to the edge.
            // Room is made faster than anything can appear in it.
            float hearted=hearts.Shown>.02f ? Mathf.Min(1,heartRoom+dt*8) : Mathf.Max(0,heartRoom-dt*2.2f),
                lamped=torch.Shown>.02f ? Mathf.Min(1,lampRoom+dt*8) : Mathf.Max(0,lampRoom-dt*2.2f);
            if(!placed || hearted!=heartRoom || lamped!=lampRoom)
            {
                placed=true;
                heartRoom=hearted;
                lampRoom=lamped;
                float left=HudLook.Side+(HudLook.LampLeft+(heart.Length-2)*HudLook.HeartStep)*Ease(heartRoom);
                Move(lampIcon.rectTransform,left,HudLook.Bottom+HudLook.BodyRise);
                Move(noiseRow,left+HudLook.NoiseLeft*Ease(lampRoom),HudLook.Bottom+HudLook.BodyRise+(HudLook.HeartSize-HudLook.NoiseSize)*.5f);
            }

            // Steps come one by one. Between them the ear still hears a runner.
            loud=Mathf.Max(loud*Mathf.Exp(-2.1f*dt)-dt*.4f,player.CurrentContinuousNoiseRadius*.8f);
            for(int i=0;i<waves.Length;i++)
                Dim(waves[i],Mathf.Lerp(.16f,1,Ease(Mathf.InverseLerp(HudLook.NoiseSteps[i*2],HudLook.NoiseSteps[i*2+1],loud))));
            if(loud>.5f) noise.Wake(.8f);
            noise.Step(0,dt,.2f,1.4f);

            float air=player.StaminaNormalized;
            int effort=player.IsExhausted ? 2 : air<.3f ? 1 : 0;
            if(effort!=tired)
            {
                tired=effort;
                breathFill.color=Of(tired==2 ? HudLook.Alarm : tired==1 ? HudLook.Amber : HudLook.Light);
            }
            if(Mathf.Abs(air-breathShown)>.004f || (air!=breathShown && (air<=0 || air>=1)))
            {
                breathShown=air;
                breathBar.localScale=new Vector3(air,1,1);
            }
            breath.Step(air<.995f ? .9f : 0,dt,.2f,.9f);

            // Building the key is an allocation, so it is kept until the object gets another number.
            if(player.netId!=biteOwner)
            {
                biteOwner=player.netId;
                biteId=CampaignState.BiteId(player);
            }
            int depth=Mathf.Clamp((int)state.Level(biteId),0,3);
            if(depth!=bitten)
            {
                bitten=depth;
                for(int i=0;i<pips.Length;i++) Dim(pips[i],i<depth ? 1 : .25f);
                if(depth>0)
                {
                    biteText.text=HudWords.Bite(depth);
                    biteTextUntil=Time.time+HudLook.WakeStart;
                    bite.Wake(HudLook.WakeStart);
                }
            }
            // The first bite is told in a whole sentence. The same words need not stand twice.
            biteTextShown=Mathf.MoveTowards(biteTextShown,Time.time<biteTextUntil && !(depth==1 && Speaks) ? 1 : 0,dt*1.2f);
            if(biteWords.alpha!=biteTextShown) biteWords.alpha=biteTextShown;
            bite.Step(depth>0 ? HudLook.RestBite : 0,dt);
        }

        // One beat with its softer second half, a third of a second long.
        static float Pulse(float t)
        {
            float a=t/.07f,b=(t-.19f)/.07f;
            return (a>0 ? a*Mathf.Exp(1-a) : 0)+(b>0 ? .55f*b*Mathf.Exp(1-b) : 0);
        }

        // Only what the player does himself. Machines, fires and the generator tell the wolf about themselves.
        void Heard(Vector3 at,float radius,string tag)
        {
            if(!player || tag==null) return;
            float reach=tag.StartsWith("Player",StringComparison.Ordinal) ? .8f : tag switch
            {
                "FlashlightClick" or "MedkitUse" or "HuntingWeapon" or "SignalFlare" or "Case" or "Bite" or "Cart" or "Door" or "Swamp" or
                    "BerryBush" or "Container" or "Repair" or "Defibrillator" or "Voice" or "Whistle" or "Trap" or "Crate" or "Radio" or
                    "Bell" or "Thrown" => 3.2f,
                // He ran under them or came too close. Now they tell everybody where he is.
                "Crows" => 14,
                _ => 0
            };
            if((at-player.transform.position).sqrMagnitude<reach*reach) loud=Mathf.Max(loud,Mathf.Min(radius,30));
        }
    }
}
