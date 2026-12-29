using UnityEngine;
using static DebtHunt.World.CampaignSkin;

namespace DebtHunt.World
{
    // The radio. On the left what is used up, on the right what stays, and above both the payment that needs the same money.
    public sealed partial class CampaignMenu
    {
        int order=-1,lack;
        Vector3 stood;                                                  // where the shop was opened
        float ordered;

        // One row of numbers for both groups: first the supplies, then what is fitted to the cabin.
        static int Goods => CampaignRules.Shop.Length+CampaignRules.Fittings.Length;
        static int Fitting(int i) => i-CampaignRules.Shop.Length;       // below zero for a supply
        int Cost(int i) => Fitting(i)<0 ? state.Price(i) : CampaignRules.Fittings[Fitting(i)].price;
        bool Fitted(int i) => Fitting(i)>=0 && state.Fitted(Fitting(i));
        bool OnSale(int i) => Fitting(i)<0 ? state.Sold(i) : !Fitted(i) && state.Offers(Fitting(i));
        static readonly string[] digits={"1","2","3","4","5","6","7","8","9","0"};

        void Dialled()
        {
            for(int i=0;i<Goods && i<digits.Length;i++)
                if(Input.GetKeyDown(i<9 ? KeyCode.Alpha1+i : KeyCode.Alpha0) || Input.GetKeyDown(i<9 ? KeyCode.Keypad1+i : KeyCode.Keypad0)) Buy(i);
        }

        void Buy(int i)
        {
            order=i;
            ordered=Time.unscaledTime;
            lack=Cost(i)-state.Game.CurrentMoney;
            bool can=OnSale(i) && lack<=0;
            Cue(can ? "ui_buy" : "ui_deny");
            if(!can) return;
            state.Buy(Fitting(i)<0 ? i : CampaignState.FirstFitting+Fitting(i),player.gameObject);
            Learn(true);
        }

        // How much of the last answer is still to be seen.
        float Told(int i) => order==i ? Mathf.Clamp01((3.2f-(Time.unscaledTime-ordered))/.5f) : 0;

        void Shop()
        {
            Dim(.58f);
            const float wide=1560,tall=932,pad=54,row=92,left=772,gap=30;
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f,wide,tall);
            Glass(r,20,.93f);
            float x=r.x+pad,y=r.y+38,inner=wide-2*pad;
            Write(new Rect(x,y,420,62),"RADIO",Face.Title,46,Pale);
            Write(new Rect(x,y+62,420,30),"Orders are left outside, by the crate.",Face.Text,19,Muted);
            Dial(new Rect(x+430,y+4,inner-430,84));
            y+=122;
            int eyed=-1;
            float pull=0;
            for(int i=0;i<Goods;i++)
                if(Lit(10+i)>pull && OnSale(i) && Cost(i)<=state.Game.CurrentMoney) { eyed=i; pull=Lit(10+i); }
            Purse(new Rect(x,y,inner,70),eyed,pull);
            y+=98;
            Rule(x,y-12,inner,.09f);
            float x2=x-16+left+gap,wide2=inner+32-left-gap;
            Write(new Rect(x,y,400,34),"Supplies",Face.Strong,21,Pale,TextAnchor.MiddleLeft);
            Write(new Rect(x2+22,y,300,34),"For the cabin and the cart",Face.Strong,21,Pale,TextAnchor.MiddleLeft);
            Write(new Rect(x2+290,y,wide2-312,34),"Machines come at dawn",Face.Text,18,Muted,TextAnchor.MiddleRight);
            y+=42;
            int wares=CampaignRules.Shop.Length;
            // The longest of the notes decides for all of them, so that no line is set smaller than its neighbours.
            float small=18;
            foreach(var ware in CampaignRules.Shop) small=Fits(ware.note,small,left-262);
            // What is only for teams is shown to everybody, what the radio does not have at all is not.
            int line=0;
            for(int i=0;i<wares;i++) if(CampaignRules.Shop[i].team || state.Signed.Has(Clause.FuelOnly) || CampaignRules.Shop[i].prefab=="Canister" || state.Sold(i)) Ware(i,new Rect(x-16,y+line++*row,left,row-8),small);
            float all=wares*row-8,w=(wide2-14)*.5f,rows=(CampaignRules.Fittings.Length+1)/2,h=(all-14*(rows-1))/rows;
            for(int i=wares;i<Goods;i++) Card(i,new Rect(x2+Fitting(i)%2*(w+14),y+Fitting(i)/2*(h+14),w,h));
            y+=all+22;
            Sign(HudIcon.Coin,new Rect(x-2,y-3,36,36),Fade(Muted,.9f));
            float at=r.xMax-pad-Wide("Close",Face.Text,19)-62;
            Write(new Rect(x+44,y-2,at-x-68,34),radioLine.Length>0 ? radioLine : marketLine,Face.Text,19,Muted,TextAnchor.MiddleLeft);
            Hint(at,y+15,"Esc","Close");
        }

        // A lit scale with a needle that cannot quite hold the station.
        static void Dial(Rect r)
        {
            Round(r,10,new Color(.02f,.04f,.044f,.96f));
            Outline(r,10,Fade(Pale,.1f));
            if(Event.current.type!=EventType.Repaint) return;
            float x0=r.x+34,run=r.width-68,t=Time.realtimeSinceStartup;
            float at=.632f+.0035f*Mathf.Sin(t*1.3f)+.006f*(Noise(t*3.1f,.5f,5)-.5f),x=x0+run*at;
            Glow(r.center.x,r.center.y+6,run*.55f,70,Fade(Amber,.09f));
            for(int i=0;i<=80;i++)
            {
                float near=Mathf.Clamp01(1-Mathf.Abs(i/80f-at)*9),tick=i%8==0 ? 24 : i%4==0 ? 16 : 9;
                Fill(new Rect(x0+run*i/80f,r.yMax-16-tick,1.6f,tick),Color.Lerp(Fade(Muted,.4f),Amber,near));
                if(i%8==0) Write(new Rect(x0+run*i/80f-40,r.y+10,80,26),scale[i/8],Face.Strong,17,Color.Lerp(Fade(Muted,.7f),Amber,near),TextAnchor.MiddleCenter);
            }
            Glow(x,r.center.y,46,52,Fade(Amber,.35f));
            Fill(new Rect(x-1.5f,r.y+7,3,r.height-14),Amber);
        }
        static readonly string[] scale={"88","90","92","94","96","98","100","102","104","106","108"};

        // --- the purse ----------------------------------------------------------------------------

        string dueWord="",dueLine="",needLine="";
        int weighed=-2;
        bool shortfall;

        void LearnPurse()
        {
            bool free=state.Game.IsDebtPaid;
            dueWord=free ? "" : state.CollectorHere && state.DueNow>0 ? "The collector wants" :
                state.VisitDay>=CampaignRules.LastMorning ? "Due by the last morning" : "Due by dawn of day "+state.VisitDay;
            dueLine=Money(free ? 0 : state.DueNow);
            weighed=-2;
        }

        // Words for the money at hand, or for what a purchase would leave of it.
        void Weigh(int i)
        {
            if(weighed==i) return;
            weighed=i;
            bool free=state.Game.IsDebtPaid || state.DueNow==0;
            int rest=state.Game.CurrentMoney-(i<0 ? 0 : Cost(i))-(free ? 0 : state.DueNow);
            shortfall=!free && rest<0;
            needLine=free ? i>=0 ? $"{Money(rest)} left after this" : state.Game.IsDebtPaid ? "The debt is paid" : $"The payment for day {state.VisitDay} is covered" :
                rest==0 && i<0 ? "Just enough for the payment" :
                Money(Mathf.Abs(rest))+(rest<0 ? " still to earn" : " to spare")+(i<0 ? "" : " after this");
        }

        // The collector is paid with the same money. What lies under the pointer is bitten out of the payment before it is bought.
        void Purse(Rect r,int eyed,float pull)
        {
            bool asks=pull>.3f;
            Weigh(asks ? eyed : -1);
            Write(new Rect(r.x,r.y,200,26),"Cash",Face.Text,18,Muted);
            Write(new Rect(r.x,r.y+20,200,50),moneyLine,Face.Strong,36,Pale);
            float x=r.x+200,wide=r.width-200-(dueWord.Length>0 ? 290 : 0);
            Write(new Rect(x,r.y+6,wide,30),needLine,Face.Strong,20,asks ? shortfall ? Error : Amber : Pale);
            if(dueWord.Length>0)
            {
                Write(new Rect(r.xMax-280,r.y,280,26),dueWord,Face.Text,18,Muted,TextAnchor.UpperRight);
                Write(new Rect(r.xMax-280,r.y+20,280,50),dueLine,Face.Strong,36,state.DueNow>state.Game.CurrentMoney ? Pale : Amber,TextAnchor.UpperRight);
            }
            if(Event.current.type!=EventType.Repaint) return;
            float due=state.Game.IsDebtPaid ? 0 : state.DueNow,cash=state.Game.CurrentMoney;
            float full=due>0 ? Mathf.Clamp01(cash/due) : 1,rest=due>0 && eyed>=0 ? Mathf.Clamp01((cash-Cost(eyed)*pull)/due) : full;
            var bar=new Rect(x,r.y+45,wide,10);
            Bar(bar,full,rest<full ? Fade(Error,.9f) : Fade(Amber,.92f));
            if(rest<full && rest>0) Round(new Rect(bar.x,bar.y,Mathf.Max(bar.height,wide*rest),bar.height),5,Amber);
        }

        // --- what can be ordered --------------------------------------------------------------------

        void Ware(int i,Rect r,float small)
        {
            var ware=CampaignRules.Shop[i];
            bool sold=OnSale(i);
            int price=Cost(i);
            bool can=sold && price<=state.Game.CurrentMoney;
            if(Press(10+i,r,out float lit,sold)) Buy(i);
            if(Event.current.type!=EventType.Repaint) return;
            float told=Told(i),y=r.center.y,quiet=sold ? 1 : .45f;
            Round(r,12,Fade(Pale,.03f+.06f*lit));
            if(told>0) Outline(r,12,Fade(lack>0 ? Error : Amber,.8f*told),2);
            if(Reached(10+i)) Outline(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),16,Amber,2);
            Cap(r.x+16,y,digits[i],19);
            CampaignSkin.Goods(ware.prefab,new Rect(r.x+70,y-28,56,56),Fade(can ? Color.Lerp(Pale,Amber,lit) : Muted,quiet));
            Write(new Rect(r.x+146,r.y+12,420,32),ware.name,Face.Strong,23,Fade(Pale,quiet));
            bool say=told>0;
            Write(new Rect(r.x+146,r.y+44,r.width-262,28),!sold ? state.Signed.Has(Clause.FuelOnly) && ware.prefab!="Canister" ? "Not for you. You signed for fuel only." : ware.team ? "Sold to teams only. It is no use to you alone." : "That was all for today. More tomorrow." :
                say ? lack>0 ? "Not enough money." : "Ordered. It lies outside, by the crate." : ware.note,
                Face.Text,small,say ? lack>0 ? Error : Amber : Fade(Muted,quiet));
            Price(i,r.xMax-22,y-(sold && !can ? 34 : 22),price,can,quiet);
        }

        // The sum, and below it what is missing for it.
        void Price(int i,float right,float y,int price,bool can,float quiet)
        {
            Write(new Rect(right-150,y,150,44),Money(price),Face.Strong,28,can ? Color.Lerp(Amber,Pale,.25f*Lit(10+i)) : Fade(Muted,quiet),TextAnchor.MiddleRight);
            if(!can && OnSale(i)) Write(new Rect(right-150,y+39,150,24),$"{Money(price-state.Game.CurrentMoney)} short",Face.Text,16,Fade(Error,.85f),TextAnchor.UpperRight);
        }

        // One thing for the cabin. It is there for good, so it gets more room than a can of fuel, and light once it is in place or on its way.
        void Card(int i,Rect r)
        {
            var thing=CampaignRules.Fittings[Fitting(i)];
            bool done=Fitted(i),can=OnSale(i) && thing.price<=state.Game.CurrentMoney;
            if(Press(10+i,r,out float lit,OnSale(i))) Buy(i);
            if(Event.current.type!=EventType.Repaint) return;
            float told=Told(i),right=r.xMax-22;
            bool poor=told>0 && lack>0 && !done;
            Round(r,14,done ? Fade(Amber,.075f+.12f*told) : Fade(Pale,.03f+.06f*lit));
            Outline(r,14,poor ? Fade(Error,.8f*told) : done ? Fade(Amber,.4f+.5f*told) : Fade(Pale,.08f+.12f*lit),poor || told>0 ? 2 : 1);
            if(Reached(10+i)) Outline(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),18,Amber,2);
            bool dial=i<digits.Length;
            var icon=new Rect(r.x+(dial ? 54 : 18),r.y+16,44,44);
            if(done || lit>0) Glow(icon.center.x,icon.center.y,58,58,Fade(Amber,done ? .2f+.2f*told : .14f*lit));
            Sign(Of(thing),icon,done ? Amber : can ? Color.Lerp(Pale,Amber,lit) : Fade(Muted,OnSale(i) ? 1 : .45f));
            if(done)
            {
                string where=state.Ordered(Fitting(i)) ? "At dawn" : "Yours";
                Sign(Icon.Check,new Rect(right-Wide(where,Face.Strong,18)-30,r.y+27,24,24),Amber);
                Write(new Rect(right-160,r.y+22,160,32),where,Face.Strong,18,Amber,TextAnchor.MiddleRight);
            }
            else
            {
                // There are ten keys for figures. What comes after them is clicked.
                if(dial) Cap(r.x+14,r.y+38,digits[i],19);
                Price(i,right,r.y+(can || !OnSale(i) ? 16 : 6),thing.price,can,1);
            }
            float from=dial ? 108 : 72,room=r.width-from-(done ? 122 : 104);
            Write(new Rect(r.x+from,r.y+22,room,32),thing.name,Face.Strong,Fits(thing.name,21,room),Pale,TextAnchor.MiddleLeft);
            Para(r.x+20,r.y+70,r.width-40,poor ? "Not enough money." : !done && !state.Offers(Fitting(i)) ? "Not for you. You signed for fuel only." : thing.note,Face.Text,17,poor ? Error : Muted,true);
        }
    }
}
