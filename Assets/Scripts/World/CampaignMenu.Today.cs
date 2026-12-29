using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The first page of the journal: what the radio asks for, what the safe hides and what the cabin has. The map marks the same work.
    public sealed partial class CampaignMenu
    {
        // --- work from the radio --------------------------------------------------------------------

        enum Stand { None, Open, Done }

        struct Errand
        {
            internal CampaignRules.Work work;
            internal Stand stand;
            internal int have;
            internal Vector3? at;
            internal string text,where,pay,count,line;
        }
        readonly Errand[] errands=new Errand[1];

        void LearnWork()
        {
            var w=state.WorkToday;
            ref var e=ref errands[0];
            e.work=w;
            e.stand=w.job==Job.None ? Stand.None : state.WorkDone ? Stand.Done : Stand.Open;
            if(e.stand==Stand.None) return;
            e.have=Mathf.Min(state.WorkHave,w.need);
            e.at=state.WorkPlace;
            e.text=state.WorkText;
            e.where=Where(w,e.at);
            e.pay="+"+state.WorkPay;
            // Only this one is done piece by piece.
            e.count=w.job==Job.Sell ? $"{e.have} of {w.need}" : "";
            e.line=e.text+". It pays "+state.WorkPay+state.WorkGift+".";
            if(state.WorkGift.Length>0) e.where+=" It also pays a cargo strap.";
        }

        string Where(CampaignRules.Work w,Vector3? at)
        {
            if(w.job==Job.Sell) return "At the workbench. The trader doesn't count.";
            string name=CampaignState.PlaceName((Kind)(int)w.place);
            if(at is not Vector3 there) return name+".";
            var way=there-player.transform.position;
            way.y=0;
            int far=Mathf.RoundToInt(way.magnitude/10)*10;
            return far<20 ? name+", right here." : $"{name}, {far}\u00a0m from here.";
        }

        void Offer(in Errand e,Rect r)
        {
            bool open=e.stand==Stand.Open,done=e.stand==Stand.Done;
            Round(r,14,Fade(Pale,open ? .05f : .022f));
            Outline(r,14,Fade(Pale,open ? .12f : .06f));
            float x=r.x+116,right=r.xMax-26,y=r.center.y,loud=open ? 1 : .55f;
            if(open) Glow(r.x+58,y,72,72,Fade(Amber,.17f));
            Round(new Rect(r.x+26,y-32,64,64),32,open ? Fade(Amber,.13f) : Fade(Amber,.92f));
            var icon=new Rect(r.x+38,y-20,40,40);
            if(done) Sign(Icon.Check,icon,Ink);
            else if(e.work.job==Job.Sell) CampaignSkin.Goods(e.work.prefab,new Rect(r.x+35,y-23,46,46),Amber);
            else Sign(Of(e.work.job),icon,Amber);
            Sign(Icon.Sun,new Rect(x-2,r.y+22,22,22),Fade(Muted,loud));
            Write(new Rect(x+27,r.y+20,240,26),"Today",Face.Text,18,Fade(Muted,loud));
            float size=24,room=right-150-x;
            while(size>17 && Wide(e.text,Face.Strong,size)>room) size--;
            Write(new Rect(x,r.y+49,room,38),e.text,Face.Strong,size,Fade(Pale,loud),TextAnchor.MiddleLeft);
            Write(new Rect(x,r.y+91,room,28),done ? "Done." : e.where,Face.Text,19,done ? Amber : Muted);
            Write(new Rect(right-150,r.y+25,150,46),e.pay,Face.Strong,24,open ? Amber : Fade(Muted,.8f),TextAnchor.MiddleRight);
            if(done) Write(new Rect(right-150,r.y+75,150,26),"paid",Face.Text,18,Muted,TextAnchor.UpperRight);
            if(!open || e.count.Length==0) return;
            Write(new Rect(right-200,r.y+74,200,26),e.count,Face.Text,17,Muted,TextAnchor.UpperRight);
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

        // --- what the cabin has been given ----------------------------------------------------------------

        // Whoever was in the forest when it was bought sees it here.
        string cabinCount="";
        void Cabin(float x,float y,float wide)
        {
            Sign(Icon.House,new Rect(x-2,y,34,34),Muted);
            Write(new Rect(x+44,y,300,34),"For the cabin and the cart",Face.Strong,22,Pale,TextAnchor.MiddleLeft);
            Write(new Rect(x+wide-200,y,200,34),cabinCount,Face.Text,19,Muted,TextAnchor.MiddleRight);
            y+=50;
            var all=CampaignRules.Fittings;
            // Four in a row, or nobody could read their names.
            const int row=4;
            const float gap=14,tall=80;
            float w=(wide-gap*(row-1))/row,size=17;
            foreach(var one in all) size=Fits(one.name,size,w+gap-4);
            for(int i=0;i<all.Length;i++)
            {
                var box=new Rect(x+i%row*(w+gap),y+i/row*(tall+44),w,tall);
                bool done=state.Fitted(i);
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
            int have=0;
            for(int i=0;i<CampaignRules.Fittings.Length;i++) if(state.Fitted(i)) have++;
            cabinCount=have==0 ? "nothing fitted yet" : $"{have} of {CampaignRules.Fittings.Length} fitted";
        }

        void Today(Rect a)
        {
            const float gap=72,tall=142;
            float left=Mathf.Round(a.width*.575f),y=a.y-4;
            bool day=errands[0].stand!=Stand.None;
            Write(new Rect(a.x,y,left,34),"Work on the radio",Face.Strong,22,Pale,TextAnchor.MiddleLeft);
            if(day) Write(new Rect(a.x+300,y,left-300,34),"It ends at dawn.",Face.Text,19,Muted,TextAnchor.MiddleRight);
            y+=50;
            if(day)
            {
                Offer(errands[0],new Rect(a.x,y,left,tall));
                y+=tall+16;
            }
            else
            {
                Outline(new Rect(a.x,y,left,58),14,Fade(Pale,.07f));
                Write(new Rect(a.x+26,y,left-52,58),"The radio has no more work for you.",Face.Text,19,Muted,TextAnchor.MiddleLeft);
                y+=72;
            }
            y+=24;
            y+=Notice(a.x,y,left,Icon.Coin,payLine,null);
            y+=Notice(a.x,y,left,Icon.Mast,marketLine,radioLine);
            Tonight(a.x,y+4,left);

            float x=a.x+left+gap,wide=a.width-left-gap;
            Fill(new Rect(x-gap*.5f,a.y,1,a.height-30),Fade(Pale,.08f));
            Safe(x,a.y-4,wide);
            Cabin(x,a.y+300,wide);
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
