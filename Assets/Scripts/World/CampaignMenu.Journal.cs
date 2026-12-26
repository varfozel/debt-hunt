using System.Collections.Generic;
using Mirror;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // What the player carries in his head: the day, the debt, the notes, what was said, who is with him, which key does what.
    public sealed partial class CampaignMenu
    {
        static readonly string[] tabs={"Today","Debt","Notes","Log","People","Controls"};
        static readonly int[] visitDays={3,5,CampaignRules.LastMorning};
        int tab,sheet=-1;
        readonly Reel events=new(),leaf=new();
        string dayTitle="",strikeLine="",foundLine="",leafPencil;

        enum Mood { Later, Next, Done, Missed }
        readonly (string day,string sum,string word,Mood mood)[] visits=new (string,string,string,Mood)[3];
        readonly (string what,string sum)[] ledger=new (string,string)[4];
        float paidPart;
        readonly List<string> log=new();
        readonly List<(string name,string word,uint id,bool me,bool dead)> crew=new();

        void LearnJournal()
        {
            var game=state.Game;
            int debt=game.TargetDebt,paid=game.IsDebtPaid ? debt : state.PaidIn,before=0;
            paidPart=0;
            for(int i=0;i<3;i++)
            {
                int day=visitDays[i],sum=CampaignRules.Due(debt,day,state.Signed);
                var mood=paid>=sum ? Mood.Done : day<state.VisitDay ? Mood.Missed : day==state.VisitDay ? Mood.Next : Mood.Later;
                visits[i]=("Day "+day,Money(sum),mood switch
                {
                    Mood.Done => "covered", Mood.Missed => "missed", Mood.Next => Money(sum-paid)+" to go", _ => "in total by this dawn"
                },mood);
                if(sum>before) paidPart+=Mathf.Clamp01((paid-before)/(float)(sum-before))/3;
                before=sum;
            }
            ledger[0]=("The whole debt",Money(debt));
            ledger[1]=("Paid so far",Money(paid));
            ledger[2]=("Still owed",Money(debt-paid));
            ledger[3]=("Cash",moneyLine);
            strikeLine=state.On(CampaignState.Hostage) ? "You missed a payment. The collector has the generator until tomorrow. Miss another and he takes everything." :
                state.Strikes>0 ? "You have missed one payment. Miss another and the collector takes everything." : "";
            dayTitle=dayLine.ToUpperInvariant();
            LearnToday();

            int found=0;
            foreach(string id in noteIds) if(state.On(id)) found++;
            foundLine=$"{found} of {noteIds.Length} found";
            if(sheet<0) for(int i=CampaignNotes.All.Length-1;i>=0;i--) if(state.On(noteIds[i])) sheet=i;
            leafPencil=sheet<0 ? null : CampaignNotes.Pencil(state,sheet);

            log.Clear();
            var said=CampaignHud.Log;
            for(int i=said.Count-1;i>=0;i--) log.Add(said[i]);

            crew.Clear();
            // The last hunt has no dawn, there the rangers come by themselves. On the last morning nobody comes any more.
            bool hunt=game.CurrentRunState==GameManager.RunState.EndlessHunt,
                dawn=game.CurrentRunState==GameManager.RunState.Playing && state.Clock.CurrentDay<CampaignRules.LastMorning;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p) continue;
                uint id=p.TryGetComponent<NetworkIdentity>(out var net) ? net.netId : 0;
                int bite=state.Bite(p);
                string whom=p==health ? "you" : "them",word=!p.IsDead ?
                    (p.CurrentHearts>=p.MaxHearts ? "Unhurt." : p.CurrentHearts+" of "+p.MaxHearts+" hearts.")+
                    (bite>0 ? " Bleeding. A brew, a medkit or a ration stops it." : "") :
                    dawn && state.Rescues>0 ? $"Dead. The rangers will carry {whom} to the cabin at {(state.Clock.IsNight ? "dawn" : "dusk")}." :
                    hunt ? $"Dead. The rangers carry {whom} back to the cabin after about a minute, as long as somebody lives." :
                    $"Dead. Only a defibrillator can bring {whom} back.";
                crew.Add((state.NameOf(p.gameObject),word,id,p==health,p.IsDead));
            }
        }
        static readonly string[] noteIds=System.Array.ConvertAll(CampaignNotes.All,n=>"note/"+System.Array.IndexOf(CampaignNotes.All,n));

        void Journal()
        {
            Dim(.6f);
            float wide=Mathf.Min(1480,W-160),tall=Mathf.Min(980,H-100);
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f,wide,tall);
            Glass(r,18,.93f);
            float x=r.x+60,y=r.y+38,inner=wide-120;
            Write(new Rect(x,y,900,66),dayTitle,Face.Title,48,Pale);
            Write(new Rect(x+Wide(dayTitle,Face.Title,48)+26,y+20,500,34),timeLine,Face.Text,22,Muted);
            Write(new Rect(x+inner-500,y+8,500,50),moneyLine,Face.Strong,34,Pale,TextAnchor.UpperRight);
            y+=88;
            for(int i=0;i<tabs.Length;i++)
            {
                float room=Wide(tabs[i],Face.Strong,22)+44;
                var t=new Rect(x-22,y,room,50);
                if(Press(20+i,t,out float lit) && tab!=i) { tab=i; Cue("ui_click"); }
                Write(t,tabs[i],Face.Strong,22,tab==i ? Pale : Color.Lerp(Muted,Pale,lit),TextAnchor.MiddleCenter);
                if(tab==i) Round(new Rect(t.x+22,t.yMax-3,room-44,4),2,Amber);
                if(Reached(20+i)) Outline(t,10,Amber,2);
                x+=room;
            }
            x=r.x+60;
            Rule(x,y+50,inner);
            var area=new Rect(x,y+86,inner,r.yMax-y-86-44);
            switch(tab)
            {
                case 0: Today(area); break;
                case 1: Debt(area); break;
                case 2: Notes(area); break;
                case 3: Events(area); break;
                case 4: People(area); break;
                case 5:
                    // Nobody would try this by himself.
                    float end=area.y+Settings.Keys(area)+26;
                    Rule(area.x,end,area.width,.1f);
                    Para(area.x,end+22,area.width,"By day the bunk brings the dusk nearer. Everybody has to lie down. Nobody sleeps through a night here.",Face.Text,21,Muted);
                    break;
            }
        }

        // --- the debt -------------------------------------------------------------------------------

        void Debt(Rect a)
        {
            // Three mornings on one road. How far it is lit is how far the debt is paid.
            float x0=a.x+8,run=a.width-190,y=a.y+72;
            Round(new Rect(x0,y-3,run,6),3,Fade(Pale,.13f));
            if(paidPart>0) Round(new Rect(x0,y-3,Mathf.Max(6,run*paidPart),6),3,Amber);
            for(int i=0;i<3;i++)
            {
                var v=visits[i];
                float x=x0+run*(i+1)/3;
                var tone=v.mood switch { Mood.Done => Amber, Mood.Missed => Error, Mood.Next => Pale, _ => Muted };
                if(v.mood==Mood.Next) Glow(x,y,54,54,Fade(Amber,.35f));
                Round(new Rect(x-17,y-17,34,34),17,v.mood==Mood.Done ? Amber : Ink);
                Outline(new Rect(x-17,y-17,34,34),17,v.mood is Mood.Later ? Fade(Muted,.6f) : v.mood==Mood.Missed ? Error : Amber,2.5f);
                if(v.mood==Mood.Done) Sign(Icon.Check,new Rect(x-12,y-12,24,24),Ink);
                if(v.mood==Mood.Missed) Sign(Icon.Cross,new Rect(x-11,y-11,22,22),Error);
                Write(new Rect(x-150,y-62,300,32),v.day,Face.Strong,20,v.mood==Mood.Later ? Muted : Pale,TextAnchor.MiddleCenter);
                Write(new Rect(x-150,y+26,300,38),v.sum,Face.Strong,26,tone,TextAnchor.MiddleCenter);
                Write(new Rect(x-150,y+62,300,28),v.word,Face.Text,18,v.mood switch { Mood.Missed => Error, Mood.Next => Amber, _ => Muted },TextAnchor.MiddleCenter);
            }
            y=a.y+252;
            float gap=80,left=a.width*.42f;
            for(int i=0;i<ledger.Length;i++)
            {
                Write(new Rect(a.x,y,left,48),ledger[i].what,Face.Text,22,i==2 ? Pale : Muted,TextAnchor.MiddleLeft);
                Write(new Rect(a.x,y,left,48),ledger[i].sum,Face.Strong,i==2 ? 30 : 24,i==2 ? Amber : Pale,TextAnchor.MiddleRight);
                Rule(a.x,y+56,left,.1f);
                y+=68;
            }
            y+=16;
            y+=Para(a.x,y,left,payLine,Face.Strong,21,Pale)+12;
            if(strikeLine.Length>0) Para(a.x,y,left,strikeLine,Face.Text,20,Error);

            float x2=a.x+left+gap,room=a.width-left-gap;
            y=a.y+260;
            float took=Tonight(x2,y,room);
            if(took>0) y+=took+42;
            Sign(Of(state.World),new Rect(x2,y+4,46,46),Muted);
            Write(new Rect(x2+68,y-2,room-68,34),CampaignRules.Title(state.World),Face.Strong,22,Pale);
            y+=32+Para(x2+68,y+31,room-68,CampaignRules.Note(state.World),Face.Text,19,Muted)+42;
            if(state.Signed!=Clause.None)
            {
                Sign(Icon.Note,new Rect(x2,y+4,46,46),Muted);
                Write(new Rect(x2+68,y-2,room-68,34),"You signed",Face.Strong,22,Pale);
                y+=32+Para(x2+68,y+31,room-68,CampaignRules.Names(state.Signed)+".",Face.Text,19,Amber)+42;
            }
            Sign(Icon.Mast,new Rect(x2,y+4,46,46),Muted);
            Write(new Rect(x2+68,y-2,room-68,34),CampaignState.PlaceName(Kind.Radio),Face.Strong,22,Pale);
            y+=31;
            y+=Para(x2+68,y,room-68,marketLine,Face.Text,19,Muted);
            if(radioLine.Length>0) Para(x2+68,y+2,room-68,radioLine,Face.Text,19,Amber);
        }

        // --- notes ----------------------------------------------------------------------------------

        void Notes(Rect a)
        {
            const float left=470;
            int all=CampaignNotes.All.Length;
            float y=a.y,step=Mathf.Min(54,(a.height-40)/all);
            for(int i=0;i<all;i++,y+=step)
            {
                bool found=state.On(noteIds[i]),mine=sheet==i;
                var r=new Rect(a.x-14,y,left,step-4);
                if(Press(30+i,r,out float lit,found))
                {
                    sheet=i;
                    leafPencil=CampaignNotes.Pencil(state,i);
                    leaf.to=0;
                    CampaignProfile.NoteRead(i);
                    Cue("paper");
                }
                if(mine && found) Round(r,10,Fade(Amber,.14f));
                else if(lit>0) Round(r,10,Fade(Pale,.07f*lit));
                if(Reached(30+i)) Outline(r,10,Amber,2);
                var place=(Kind)(i<11 ? i : (int)Kind.Settlement);
                bool safe=i==CampaignState.SafeNote;
                Sign(found ? Icon.Note : safe ? Icon.Safe : Of(place),new Rect(r.x+14,r.center.y-14,28,28),found ? mine ? Amber : Muted : Fade(Muted,.35f));
                Write(new Rect(r.x+56,r.y,left-60,r.height),found ? CampaignNotes.All[i].title : safe ? "Stepan's safe, not opened" : CampaignState.PlaceName(place)+(i>=11 ? ", second note" : "")+", not found yet",
                    Face.Text,20,found ? mine ? Pale : Color.Lerp(Fade(Pale,.8f),Pale,lit) : Fade(Muted,.5f),TextAnchor.MiddleLeft);
            }
            Write(new Rect(a.x,y+10,left,30),foundLine,Face.Text,19,Muted);
            var view=new Rect(a.x+left+30,a.y-20,a.width-left-52,a.height+34);
            if(sheet<0)
            {
                Write(new Rect(view.x+20,view.y+30,view.width-40,120),"Notes lie where people used to live: in the houses, under the shelter, by the truck. Every one of them can keep you alive.",
                    Face.Text,21,Muted,TextAnchor.UpperLeft,true);
                return;
            }
            var one=CampaignNotes.All[sheet];
            float wide=view.width-28,tall=Mathf.Max(PaperTall(one,leafPencil,wide),view.height-46);
            float top=CampaignSkin.Open(leaf,view);
            Paper(new Rect(view.x+10,top+12,wide,tall),sheet,one,leafPencil);
            CampaignSkin.Shut(leaf,290,tall+40);
        }

        // --- what was said ----------------------------------------------------------------------------

        void Events(Rect a)
        {
            if(log.Count==0)
            {
                Write(new Rect(a.x,a.y,a.width,60),"Quiet so far. Whatever the radio, the collector and the forest have to say is kept here.",Face.Text,21,Muted);
                return;
            }
            var view=new Rect(a.x,a.y-10,a.width-30,a.height+20);
            float y=CampaignSkin.Open(events,view)+10,from=y,wide=Mathf.Min(1000,view.width-60);
            for(int i=0;i<log.Count;i++)
            {
                Round(new Rect(view.x+4,y+11,8,8),4,i==0 ? Amber : Fade(Muted,.45f));
                y+=Para(view.x+34,y,wide,log[i],Face.Text,21,i==0 ? Pale : Fade(Pale,Mathf.Max(.55f,.86f-.02f*i)))+18;
            }
            CampaignSkin.Shut(events,291,y-from+10);
        }

        // --- who is here --------------------------------------------------------------------------------

        void People(Rect a)
        {
            float y=a.y,wide=Mathf.Min(1000,a.width);
            foreach(var (name,word,id,me,dead) in crew)
            {
                bool talks=!me && CampaignVoice.Talking(id);
                Sign(dead ? Icon.Skull : Icon.Person,new Rect(a.x,y+8,48,48),dead ? Fade(Muted,.6f) : me ? Amber : Muted);
                Write(new Rect(a.x+76,y,wide-76,38),me ? name+" (you)" : name,Face.Strong,24,dead ? Muted : Pale,TextAnchor.MiddleLeft);
                Write(new Rect(a.x+76,y+36,wide-76,32),word,Face.Text,19,Muted);
                if(talks) Sign(Icon.Sound,new Rect(a.x+wide-40,y+14,36,36),Amber);
                y+=84;
                Rule(a.x,y-4,wide,.09f);
                y+=12;
            }
            string call=!Networked ? "You are alone out here. To play with friends, host a game from the main menu. This same world can be opened there." :
                session.Port!=0 ? "The code and the address for friends are on the pause screen." : "";
            if(call.Length>0) Para(a.x,y+10,Mathf.Min(760,wide),call,Face.Text,20,Muted);
        }
    }
}
