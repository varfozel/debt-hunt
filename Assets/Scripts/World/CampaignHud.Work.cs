using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // What the radio asks for: a line for the day and a line for the dark below the clock, and the way there among the signs.
    internal sealed partial class CampaignHud
    {
        enum Stage { None, Waiting, Open, Done, Failed }

        sealed class Errand
        {
            internal bool night;
            internal Block block;
            internal RectTransform row,strike;
            internal Image icon;
            internal TextMeshProUGUI what,count,pay;
            internal Sign sign;
            internal CampaignRules.Work work;
            internal Stage stage;
            internal bool clean;                // seen undone since the last dawn
            internal bool led;                  // the way is shown
            internal int day=-1,have=-1,told;
            internal float wait,born=-9,ended,glow,warm,cut,y=-1,wide,nextPlace;
            internal Vector2 stands;
            internal Vector3? place;
        }

        readonly Errand[] errands={new(),new() {night=true}};
        float nextWork,nextWorkSound,workTop,workShade,soldAt=float.MaxValue;
        bool workSeen,mapped,asking;
        // A line that is struck through is grey and pale.
        static readonly Color spent=new(.70f,.78f,.80f,.72f);

        void BuildWork()
        {
            foreach(var e in errands)
            {
                e.block=Make(e.night ? "Work after dark" : "Work of the day",living.transform);
                e.row=Box(e.block.rect,"Row",upperLeft,HudLook.Side,0,0,HudLook.WorkTall);
                var picture=e.night ? HudIcon.Moon : HudIcon.Sun;
                e.icon=Icon(e.row,upperLeft,-1,(HudLook.WorkTall-HudLook.WorkIcon)*.5f,HudLook.WorkIcon,picture,Of(HudLook.Light));
                Centre(e.icon.rectTransform);
                e.what=Text(Box(e.row,"Words",upperLeft,HudLook.WorkIndent,0,400,HudLook.WorkTall),HudLook.LineSize,Of(HudLook.Light,.92f),
                    TextAlignmentOptions.CaplineLeft);
                e.count=Text(Box(e.row,"Progress",upperLeft,0,0,80,HudLook.WorkTall),HudLook.LineSize,Of(HudLook.Light),
                    TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);
                e.pay=Text(Box(e.row,"Pay",upperLeft,0,0,100,HudLook.WorkTall),HudLook.LineSize,Of(HudLook.Amber),
                    TextAlignmentOptions.CaplineLeft,"",HudFace.Strong);
                e.strike=Box(e.row,"Strike",upperLeft,HudLook.WorkIndent-4,HudLook.WorkTall*.5f,0,HudLook.WorkStrike);
                Picture(e.strike,null,Of(HudLook.Alarm,.9f));
                e.sign=NewSign(picture,HudLook.Light);
                e.sign.lift=HudLook.MarkLift;
                // A job on the side. The goal is what counts.
                e.sign.size=HudLook.WorkMark;
            }
        }

        // The siege is paid at dawn, and in the same breath the slate is wiped for the new day. Only the event sees that.
        void Told(string id,float value)
        {
            stirred=true;
            if(value<.5f) return;
            if(id=="work/day/done") errands[0].told=Mathf.RoundToInt(value);
            else if(id=="work/night/done") errands[1].told=Mathf.RoundToInt(value);
        }

        // --- what the state says ------------------------------------------------------------------

        // Asked four times a second: the answers build their keys anew each time.
        void Read(Errand e)
        {
            var clock=state.Clock;
            // Nothing more to come today.
            if(e.stage==Stage.None && clock.CurrentDay==e.day) { e.told=0; return; }
            int over=e.told!=0 ? e.told : state.WorkDone(e.night) ? 1 : state.WorkFailed(e.night) ? 2 : 0;
            e.told=0;
            if(e.stage==Stage.Open && over!=0) { Finish(e,over==1); return; }
            if(clock.CurrentDay!=e.day && e.stage is not (Stage.Done or Stage.Failed))
            {
                // What still stands there belongs to yesterday. On the very first look a finished job is an old story.
                bool first=e.day<0;
                e.day=clock.CurrentDay;
                e.clean=over==0;
                e.stage=first && over!=0 ? Stage.None : Stage.Waiting;
                e.wait=Time.time+1.2f; // a guest is told about the day, the clock and the jobs one after another
                e.block.Rest();
            }
            if(e.stage==Stage.Open) Count(e);
            if(e.stage!=Stage.Waiting) return;
            e.clean|=over==0;
            // The radio speaks up a while after the dawn. Whoever comes later knows it at once.
            // On the first day it waits until something has been sold.
            float since=e.day==1 ? Time.time-soldAt : Since(),
                dawn=e.day==1 ? HudLook.WorkFirst : CampaignRules.IsVisit(e.day) ? HudLook.WorkPayday : HudLook.WorkDawn;
            bool offered=clock.IsNight || since>=dawn;
            if(!e.clean || Time.time<e.wait || e.block.Shown>0 || (!offered && over==0)) return;
            if(e.night && Time.time<errands[0].born+.3f) return; // one after the other
            e.work=state.Work(e.night);
            if(e.work.job==CampaignRules.Job.None) { e.stage=Stage.None; return; }
            Open(e);
            if(over!=0) { Finish(e,over==1); return; }
            // One sound for both lines, and none for a job that is old already.
            if(clock.IsNight || since>dawn+4 || Time.time<nextWorkSound) return;
            nextWorkSound=Time.time+3;
            CampaignSound.Ui("work_new",.6f);
        }

        // Seconds since the day or the night began. A guest knows how much of it is left and which part has passed, not how long it is.
        float Since()
        {
            float part=state.Clock.PhaseProgress;
            return part<.999f ? state.Clock.PhaseTimeRemaining*part/(1-part) : 0;
        }

        void Open(Errand e)
        {
            e.stage=Stage.Open;
            e.born=Time.time;
            e.glow=e.warm=e.cut=0;
            e.icon.sprite=HudArt.Icon(e.night ? HudIcon.Moon : HudIcon.Sun);
            e.icon.rectTransform.localScale=Vector3.one;
            e.strike.localScale=new Vector3(0,1,1);
            e.what.text=state.WorkText(e.night);
            e.pay.SetText(HudWords.Gain,e.work.pay);
            e.have=-1;
            Count(e);
            Tint(e);
            e.sign.born=Time.time;
            e.nextPlace=0;
            e.block.Wake(HudLook.WorkFresh);
        }

        void Count(Errand e)
        {
            int have=Mathf.Min(state.WorkHave(e.night),e.work.need);
            if(have==e.have) return;
            bool more=e.have>=0 && have>e.have;
            e.have=have;
            Arrange(e);
            if(!more) return;
            e.glow=1;
            e.block.Wake(HudLook.WakeLong);
        }

        void Finish(Errand e,bool good)
        {
            e.stage=good ? Stage.Done : Stage.Failed;
            e.ended=Time.time;
            if(good)
            {
                e.have=e.work.need;
                Arrange(e);
                e.icon.sprite=HudArt.Icon(HudIcon.Check);
            }
            e.block.Rest();
            e.block.Wake(good ? HudLook.WorkDone : HudLook.WorkFailed);
            CampaignSound.Ui(good ? "work_done" : "work_failed",.6f);
        }

        // Words, progress and pay stand one after another.
        static void Arrange(Errand e)
        {
            float x=HudLook.WorkIndent+e.what.preferredWidth;
            // "None yet" is what the words say already, and a cart counts at once or not at all.
            bool some=e.work.need>1 && e.have>0;
            e.count.enabled=some;
            if(some)
            {
                e.count.SetText(HudWords.Progress,e.have,e.work.need);
                x+=HudLook.WorkSpace;
                Move(e.count.rectTransform,x,0);
                x+=e.count.preferredWidth;
            }
            x+=HudLook.WorkSpace;
            Move(e.pay.rectTransform,x,0);
            e.wide=x+e.pay.preferredWidth;
            e.strike.sizeDelta=new Vector2(e.wide-HudLook.WorkIndent+8,HudLook.WorkStrike);
        }

        // --- the two lines ------------------------------------------------------------------------

        void Errands(float dt)
        {
            if(Time.time>=nextWork)
            {
                nextWork=Time.time+.25f;
                // Whoever comes later finds the first sale made long ago.
                if(soldAt==float.MaxValue && state.On(CampaignState.FirstSale)) soldAt=Time.time-(errands[0].day<0 ? HudLook.WorkFirst+5 : 0);
                foreach(var e in errands) Read(e);
            }
            // A tap opens the journal. Whoever holds the key down sees everything that has gone to rest.
            bool tab=!wasCovered && Input.GetKey(KeyCode.Tab);
            asking=tab || (mapped && !wasCovered);
            if(tab) WakeAll(.3f);

            // Over the bunk the clock is larger.
            float grown=(sun.block.rect.localScale.y-1)*(HudLook.Top+HudLook.Ring),room=HudLook.NoteDrop+goalRoom+Mathf.Max(Room(),grown),y=0,shade=0;
            workTop=workSeen ? Near(workTop,room,dt) : room;
            workSeen=false;
            foreach(var e in errands)
            {
                if(e.stage is Stage.Done or Stage.Failed && Time.time>e.ended+(e.stage==Stage.Done ? HudLook.WorkDone : HudLook.WorkFailed)) e.stage=Stage.None;
                // In the dark nobody wants to read what was wanted by day.
                bool open=e.stage==Stage.Open && !last && (e.night || !night);
                if(open && asking) e.block.Wake(.3f);
                if(!open && e.stage==Stage.Open) e.block.Rest();
                // What is wanted after dark is a thought for the cabin until then. The goal has the floor, a job on the side is said quietly.
                bool rests=open && (atHome || night==e.night);
                float quiet=goes==Goes.Nothing ? Quiet(HudLook.RestMoney) : night ? HudLook.WorkAsideNight : HudLook.WorkAside;
                e.block.Step(rests && !lies ? quiet : 0,dt,.45f,.9f);
                if(e.block.Shown<=0) { e.y=-1; continue; }
                workSeen=true;
                e.y=e.y<0 ? y : Near(e.y,y,dt);
                y+=HudLook.WorkStep;
                Colour(e,dt);
                var stands=new Vector2(HudLook.Side-HudLook.WorkSlide*(1-Ease((Time.time-e.born)/.6f)),HudLook.Top+HudLook.Ring+workTop+e.y);
                if(stands!=e.stands)
                {
                    e.stands=stands;
                    Move(e.row,stands.x,stands.y);
                }
                shade=Mathf.Max(shade,e.block.Shown*(e.block.Woken ? 1 : HudLook.WorkShade));
            }
            workShade=Mathf.MoveTowards(workShade,shade,dt*1.4f);
            // The goal is always there and must be readable against the sky.
            noteShade.Set(Mathf.Max(goal.Shown*(night ? HudLook.GoalShadeNight : HudLook.GoalShade),Mathf.Max(note.Shown*moreShown,workShade)));
        }

        void Colour(Errand e,float dt)
        {
            if(e.stage==Stage.Done && e.warm<1)
            {
                e.warm=Mathf.Min(1,e.warm+dt/.7f);
                float pop=1+.3f*(1-Ease(e.warm));
                e.icon.rectTransform.localScale=new Vector3(pop,pop,1);
                Tint(e);
            }
            if(e.stage==Stage.Failed && e.cut<1)
            {
                e.cut=Mathf.Min(1,e.cut+dt/.5f);
                e.strike.localScale=new Vector3(Ease(e.cut),1,1);
                Tint(e);
            }
            if(e.glow>0)
            {
                e.glow=Mathf.Max(0,e.glow-dt/1.8f);
                Tint(e);
            }
        }

        static void Tint(Errand e)
        {
            var c=e.cut>0 ? Color.Lerp(Color.white,spent,e.cut) : Color.Lerp(Color.white,warmth,Ease(e.warm));
            e.icon.canvasRenderer.SetColor(c);
            e.what.canvasRenderer.SetColor(c);
            e.count.canvasRenderer.SetColor(Color.Lerp(c,warmth,Ease(e.glow)));
            e.pay.canvasRenderer.SetColor(e.cut>0 ? c : Color.white);
        }

        static float Near(float now,float goal,float dt)
        {
            now=Mathf.Lerp(now,goal,1-Mathf.Exp(-9*dt));
            return Mathf.Abs(goal-now)<.1f ? goal : now;
        }

        // --- the way there --------------------------------------------------------------------------

        // Shown for a moment when the radio has spoken, while Tab is held, and while the player looks at the map.
        bool Ways(float dt)
        {
            foreach(var e in errands)
            {
                e.led=e.stage==Stage.Open && !last && (e.night || !night) && HudMarks.Level<HudMarks.None &&
                    (asking || HudMarks.Level==HudMarks.All && Time.time<e.born+HudLook.WorkFresh);
                if(!e.led || Time.time<e.nextPlace) continue;
                e.nextPlace=Time.time+.5f; // a cart is on the move
                e.place=state.WorkPlace(e.night);
            }
            Errand day=errands[0],dark=errands[1];
            // One place for both: the sign of the hour is enough.
            if(day.led && dark.led && day.place.HasValue && dark.place.HasValue && (day.place.Value-dark.place.Value).sqrMagnitude<100)
                (night ? day : dark).led=false;
            bool any=false;
            foreach(var e in errands)
            {
                float goal=0;
                if(e.led && e.place.HasValue)
                {
                    e.sign.at=e.place.Value;
                    goal=(asking ? 1 : HudLook.WorkTone)*
                        Mathf.InverseLerp(HudLook.WayNear,HudLook.WayClear,Vector3.Distance(e.sign.at,player.transform.position));
                }
                any|=Show(e.sign,e.sign.at,goal,true,dt);
            }
            return any;
        }

        // What the player looks at within the reach of his hand. The prompt itself is only words.
        bool Faces(WorldDevice.Action what)
        {
            if(!eye) return false;
            var from=eye.transform.position;
            var way=eye.transform.forward;
            float left=2.6f;
            // His own body may be in the way.
            for(int i=0;i<3 && left>0;i++)
            {
                if(!Physics.Raycast(from,way,out var hit,left)) return false;
                if(!hit.collider.transform.IsChildOf(player.transform))
                {
                    var device=hit.collider.GetComponentInParent<WorldDevice>();
                    return device && device.action==what;
                }
                left-=hit.distance+.02f;
                from=hit.point+way*.02f;
            }
            return false;
        }
    }
}
