using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The first page of the journal: what there is to earn, to find out and to swap today. The map marks the same work.
    public sealed partial class CampaignMenu
    {
        // --- work from the radio --------------------------------------------------------------------

        enum Stand { None, Open, Done, Failed }

        struct Errand
        {
            internal CampaignRules.Work work;
            internal Stand stand;
            internal int have;
            internal Vector3? at;
            internal string text,where,pay,count,line;
        }
        readonly Errand[] errands=new Errand[2];                        // the one for the day, the one for the dark

        void LearnWork()
        {
            for(int i=0;i<2;i++)
            {
                bool night=i==1;
                var w=state.Work(night);
                ref var e=ref errands[i];
                e.work=w;
                e.stand=w.job==Job.None ? Stand.None : state.WorkDone(night) ? Stand.Done : state.WorkFailed(night) ? Stand.Failed : Stand.Open;
                if(e.stand==Stand.None) continue;
                e.have=Mathf.Min(state.WorkHave(night),w.need);
                e.at=state.WorkPlace(night);
                e.text=state.WorkText(night);
                e.where=Where(w,e.at);
                e.pay="+"+Money(w.pay);
                // Only these two are done piece by piece.
                e.count=w.job switch { Job.Sell => $"{e.have} of {w.need}", Job.Watch => $"{e.have} of {w.need} seconds", _ => "" };
                e.line=(night ? "After dark: "+char.ToLowerInvariant(e.text[0])+e.text.Substring(1) : e.text)+", "+e.pay+".";
            }
        }

        string Where(CampaignRules.Work w,Vector3? at)
        {
            switch(w.job)
            {
                case Job.Sell: return "At the workbench. The trader doesn't count.";
                case Job.Power: return "If it stops once, the job is lost.";
                case Job.Watch: return "Wherever it walks tonight.";
            }
            string name=w.job==Job.Haul ? "The cart" : CampaignState.PlaceName((Kind)(int)w.place);
            if(at is not Vector3 there) return name+".";
            var way=there-player.transform.position;
            way.y=0;
            int far=Mathf.RoundToInt(way.magnitude/10)*10;
            return far<20 ? name+", right here." : $"{name}, {far}\u00a0m from here.";
        }

        void Offer(in Errand e,bool night,Rect r)
        {
            bool open=e.stand==Stand.Open,done=e.stand==Stand.Done;
            Round(r,14,Fade(Pale,open ? .05f : .022f));
            Outline(r,14,Fade(Pale,open ? .12f : .06f));
            float x=r.x+116,right=r.xMax-26,y=r.center.y,loud=open ? 1 : .55f;
            if(open) Glow(r.x+58,y,72,72,Fade(Amber,.17f));
            Round(new Rect(r.x+26,y-32,64,64),32,open ? Fade(Amber,.13f) : done ? Fade(Amber,.92f) : Fade(Error,.16f));
            var icon=new Rect(r.x+38,y-20,40,40);
            if(done) Sign(Icon.Check,icon,Ink);
            else if(!open) Sign(Icon.Cross,icon,Error);
            else if(e.work.job is Job.Sell or Job.Trade or Job.Case) CampaignSkin.Goods(e.work.prefab,new Rect(r.x+35,y-23,46,46),Amber);
            else Sign(Of(e.work.job),icon,Amber);
            Sign(night ? Icon.Moon : Icon.Sun,new Rect(x-2,r.y+22,22,22),Fade(Muted,loud));
            Write(new Rect(x+27,r.y+20,240,26),night ? "After dark" : "Today",Face.Text,18,Fade(Muted,loud));
            float size=24,room=right-150-x;
            while(size>17 && Wide(e.text,Face.Strong,size)>room) size--;
            Write(new Rect(x,r.y+49,room,38),e.text,Face.Strong,size,Fade(Pale,loud),TextAnchor.MiddleLeft);
            Write(new Rect(x,r.y+91,room,28),done ? "Done." : open ? e.where : "Failed.",Face.Text,19,done ? Amber : open ? Muted : Error);
            Write(new Rect(right-150,r.y+25,150,46),e.pay,Face.Strong,32,open ? Amber : Fade(Muted,done ? .8f : .4f),TextAnchor.MiddleRight);
            if(done) Write(new Rect(right-150,r.y+75,150,26),"paid",Face.Text,18,Muted,TextAnchor.UpperRight);
            if(!open || e.count.Length==0) return;
            Write(new Rect(right-200,r.y+74,200,26),e.count,Face.Text,17,Muted,TextAnchor.UpperRight);
            if(e.work.need>8) { Bar(new Rect(right-130,r.y+108,130,8),e.have/(float)e.work.need,Amber); return; }
            for(int i=0;i<e.work.need;i++)
            {
                var pip=new Rect(right-14-(e.work.need-1-i)*22,r.y+105,14,14);
                if(i<e.have) Round(pip,7,Amber);
                else Outline(pip,7,Fade(Pale,.35f),2);
            }
        }

        // --- what Stepan locked away -----------------------------------------------------------------

        readonly string[] number=new string[4],keeper=new string[4];
        string safeLine="",safeCount="";

        void LearnSafe()
        {
            int known=0;
            for(int k=0;k<4;k++)
            {
                int d=state.SafeDigit(k);
                number[k]=d<0 ? null : digits[(d+9)%10];
                keeper[k]=CampaignState.PlaceName(state.DigitAt(k));
                if(d>=0) known++;
            }
            safeCount=state.SafeOpen ? "open" : known+" of 4";
            safeLine=state.SafeOpen ? "The letter that lay in it is with your notes." : known==4 ? "That is the whole code. The safe stands in the cabin." :
                "Each of these places keeps one digit, in pencil on the note there.";
        }

        // Four small windows, and under each the place that knows what belongs in it.
        void Safe(float x,float y,float wide)
        {
            bool open=state.SafeOpen;
            Sign(Icon.Safe,new Rect(x-2,y,34,34),open ? Amber : Muted);
            Write(new Rect(x+44,y,300,34),"Stepan's safe",Face.Strong,22,Pale,TextAnchor.MiddleLeft);
            Write(new Rect(x+wide-200,y,200,34),safeCount,Face.Text,19,open ? Amber : Muted,TextAnchor.MiddleRight);
            y+=50;
            const float gap=14,tall=106;
            float w=(wide-3*gap)/4;
            for(int k=0;k<4;k++)
            {
                var box=new Rect(x+k*(w+gap),y,w,tall);
                bool known=number[k]!=null;
                Round(box,12,new Color(.02f,.04f,.044f,.96f));
                if(known) Glow(box.center.x,box.center.y,w*.5f,tall*.5f,Fade(Amber,open ? .3f : .16f));
                Outline(box,12,known ? Fade(Amber,.55f) : Fade(Pale,.13f),known ? 2 : 1);
                Write(box,known ? number[k] : "?",Face.Strong,known ? 54 : 40,known ? Amber : Fade(Muted,.35f),TextAnchor.MiddleCenter);
                Write(new Rect(box.x,box.yMax+8,w,28),keeper[k],known ? Face.Text : Face.Strong,18,known ? Fade(Muted,.75f) : Pale,TextAnchor.MiddleCenter);
            }
            Para(x,y+tall+46,wide,safeLine,Face.Text,19,Muted,true);
        }

        // --- what the trader wants today ----------------------------------------------------------------

        string swapLine="",swapNote="";
        bool swapped;

        void LearnSwap()
        {
            swapped=(int)state.Level(CampaignState.Swapped)==state.Clock.CurrentDay;
            if(!state.SwapKnown) { swapLine="Not asked yet"; swapNote="The trader swaps one thing a day. Go to the Shelter and see what he wants."; return; }
            string s=state.SwapText;
            swapLine=char.ToUpperInvariant(s[0])+s.Substring(1);
            swapNote=swapped ? "Done for today. Tomorrow he wants something else." : "Hold it in your hand when you talk to him. Once a day.";
        }

        void Swap(float x,float y,float wide)
        {
            Sign(Icon.Stall,new Rect(x-2,y,34,34),Muted);
            Write(new Rect(x+44,y,wide-44,34),"The trader's swap",Face.Strong,22,Pale,TextAnchor.MiddleLeft);
            y+=50;
            var deal=state.SwapToday;
            bool known=state.SwapKnown;
            float loud=swapped ? .5f : 1;
            for(int i=0;i<2;i++)
            {
                var box=new Rect(x+i*124,y,76,76);
                Round(box,12,new Color(.02f,.04f,.044f,.96f));
                Outline(box,12,known && !swapped ? Fade(Amber,.45f) : Fade(Pale,.13f));
                if(known) CampaignSkin.Goods(i==0 ? deal.want : deal.give,new Rect(box.x+12,box.y+12,52,52),Fade(i==0 ? Pale : Amber,loud));
                else Write(box,"?",Face.Strong,34,Fade(Muted,.35f),TextAnchor.MiddleCenter);
            }
            Sign(swapped ? Icon.Check : Icon.Swap,new Rect(x+85,y+23,30,30),known ? Fade(Amber,loud) : Fade(Muted,.4f));
            if(known && deal.count>1)
            {
                Round(new Rect(x+124+54,y+52,30,30),15,Fade(Amber,loud));
                Write(new Rect(x+124+54,y+52,30,30),digits[deal.count-1],Face.Strong,18,Ink,TextAnchor.MiddleCenter);
            }
            float at=x+124+76+24;
            y+=Para(at,y+1,x+wide-at,swapLine,Face.Strong,20,known && !swapped ? Pale : Muted,true)+4;
            Para(at,y,x+wide-at,swapNote,Face.Text,18,Muted);
        }

        // --- what the cabin has been given ----------------------------------------------------------------

        // Whoever was in the forest when it was bought sees it here.
        string cabinCount="";
        void Cabin(float x,float y,float wide)
        {
            Sign(Icon.House,new Rect(x-2,y,34,34),Muted);
            Write(new Rect(x+44,y,300,34),"For the cabin",Face.Strong,22,Pale,TextAnchor.MiddleLeft);
            Write(new Rect(x+wide-200,y,200,34),cabinCount,Face.Text,19,Muted,TextAnchor.MiddleRight);
            y+=50;
            var all=CampaignRules.Fittings;
            const float gap=14,tall=80;
            float w=(wide-gap*(all.Length-1))/all.Length,size=17;
            foreach(var one in all) size=Fits(one.name,size,w+gap-4);
            for(int i=0;i<all.Length;i++)
            {
                var box=new Rect(x+i*(w+gap),y,w,tall);
                bool done=state.On(all[i].id);
                Round(box,12,done ? Fade(Amber,.075f) : Fade(Pale,.022f));
                Outline(box,12,done ? Fade(Amber,.45f) : Fade(Pale,.08f));
                if(done) Glow(box.center.x,box.center.y,50,40,Fade(Amber,.2f));
                Sign(Of(all[i]),new Rect(box.center.x-23,box.center.y-23,46,46),done ? Amber : Fade(Muted,.4f));
                Write(new Rect(box.x-gap,box.yMax+6,w+2*gap,28),all[i].name,Face.Text,size,done ? Pale : Fade(Muted,.7f),TextAnchor.MiddleCenter);
            }
        }

        // --- the page ---------------------------------------------------------------------------------

        void LearnToday()
        {
            LearnSafe();
            LearnSwap();
            int have=0;
            foreach(var one in CampaignRules.Fittings) if(state.On(one.id)) have++;
            cabinCount=have==0 ? "nothing fitted yet" : $"{have} of {CampaignRules.Fittings.Length} fitted";
        }

        void Today(Rect a)
        {
            const float gap=72,tall=142;
            float left=Mathf.Round(a.width*.575f),y=a.y-4;
            bool day=errands[0].stand!=Stand.None,dark=errands[1].stand!=Stand.None;
            Write(new Rect(a.x,y,left,34),"Work on the radio",Face.Strong,22,Pale,TextAnchor.MiddleLeft);
            if(day || dark) Write(new Rect(a.x+300,y,left-300,34),dark ? "Both jobs end at dawn." : "It ends at dawn.",Face.Text,19,Muted,TextAnchor.MiddleRight);
            y+=50;
            for(int i=0;i<2;i++)
            {
                if(errands[i].stand==Stand.None) continue;
                Offer(errands[i],i==1,new Rect(a.x,y,left,tall));
                y+=tall+16;
            }
            if(!dark)
            {
                Outline(new Rect(a.x,y,left,58),14,Fade(Pale,.07f));
                Write(new Rect(a.x+26,y,left-52,58),day ? "From day 2 on there is a job for the dark, too." : "The radio has no more work for you.",Face.Text,19,Muted,TextAnchor.MiddleLeft);
                y+=72;
            }
            y+=24;
            y+=Notice(a.x,y,left,Icon.Coin,payLine,null);
            y+=Notice(a.x,y,left,Icon.Mast,marketLine,radioLine);
            Tonight(a.x,y+4,left);

            float x=a.x+left+gap,wide=a.width-left-gap;
            Fill(new Rect(x-gap*.5f,a.y,1,a.height-30),Fade(Pale,.08f));
            Safe(x,a.y-4,wide);
            Swap(x,a.y+274,wide);
            Cabin(x,a.y+466,wide);
        }

        static float Notice(float x,float y,float wide,Icon icon,string text,string more)
        {
            Sign(icon,new Rect(x+6,y-1,32,32),Muted);
            float tall=Para(x+68,y+2,wide-68,text,Face.Text,20,Pale,true);
            if(!string.IsNullOrEmpty(more)) tall+=Para(x+68,y+4+tall,wide-68,more,Face.Text,20,Amber);
            return Mathf.Max(30,tall)+24;
        }
    }
}
