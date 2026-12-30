using System.Collections.Generic;
using System.Globalization;
using Mirror;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Run=GameManager.RunState;

namespace DebtHunt.World
{
    // Pause, notes, the choice after the debt and the last page.
    public sealed partial class CampaignMenu
    {
        // --- words that change while a page is open -----------------------------------------------

        // Made four times a second. An event of the window only draws them.
        float nextLearn;
        string dayLine="",timeLine="",moneyLine="",payLine="",marketLine="",radioLine="";
        NightRule rule;
        bool ruled;

        void Learn(bool now)
        {
            if(!now && Time.unscaledTime<nextLearn) return;
            nextLearn=Time.unscaledTime+.25f;
            var clock=state.Clock;
            var game=state.Game;
            int day=clock.CurrentDay;
            bool last=day>=CampaignRules.LastMorning,hunt=game.CurrentRunState==Run.EndlessHunt;
            rule=CampaignRules.Rule(day);
            ruled=!last && !hunt && !Over(game.CurrentRunState);
            dayLine=hunt ? "The last night" : last ? "The last morning" : clock.IsNight ? "Night "+day : "Day "+day;
            int minutes=(int)(clock.PhaseTimeRemaining/60);
            timeLine=hunt || last || clock.IsPaused ? "" :
                (clock.IsNight ? "dawn in " : "dark in ")+(minutes<1 ? "less than a minute" : minutes+"\u00a0min");
            moneyLine=Money(game.CurrentMoney);
            payLine=game.IsDebtPaid ? "The debt is paid." :
                state.CollectorHere && state.DueNow>0 ? $"The collector is at the cabin. He wants {Money(state.DueNow)}." :
                state.DueNow==0 ? $"The payment for day {state.VisitDay} is covered." :
                state.VisitDay>=CampaignRules.LastMorning ? $"{Money(state.DueNow)} due by the last morning." :
                $"{Money(state.DueNow)} due by dawn of day {state.VisitDay}, {Money(game.TargetDebt-state.PaidIn)} in all.";
            marketLine=state.BuyerRate<=1 ? "The buyer pays the plain price. Pay the collector in time, and he pays more." :
                $"You paid in time, so the buyer pays {Mathf.RoundToInt(state.BuyerRate*100)-100}% more for everything.";
            radioLine=state.Word("radio");
            if(page is Page.Board or Page.Journal) LearnWork();
            if(page==Page.Shop) LearnPurse();
            if(page==Page.Board) LearnPlaces();
            if(page==Page.Journal) LearnJournal();
            if(page==Page.Note) pencil=CampaignNotes.Pencil(state,note);
        }

        // What waits for the players tonight, or hunts them already.
        float Tonight(float x,float y,float wide)
        {
            if(!ruled) return 0;
            if(!state.Foretold)
            {
                Sign(Icon.Ear,new Rect(x,y+4,46,46),Muted);
                Write(new Rect(x+68,y-2,wide-68,34),"No forecast",Face.Strong,22,Pale);
                return 32+Mathf.Max(24,Para(x+68,y+31,wide-68,"You signed for it: nobody says what kind of night it will be.",Face.Text,19,Muted));
            }
            if(!state.TonightKnown)
            {
                // Two cards, one of them true.
                var (one,other)=CampaignRules.Named(state.Clock.CurrentDay);
                Sign(Of(one),new Rect(x+4,y+4,34,34),Amber);
                Sign(Of(other),new Rect(x+4,y+44,34,34),Amber);
                Write(new Rect(x+68,y-2,wide-68,34),state.TonightLine,Face.Strong,22,Pale);
                float first=Para(x+68,y+31,wide-68,CampaignRules.Warning(one),Face.Text,19,Muted);
                return 32+Mathf.Max(52,first+Para(x+68,y+31+first,wide-68,CampaignRules.Warning(other),Face.Text,19,Muted));
            }
            Sign(Of(rule),new Rect(x,y+4,46,46),Amber);
            Write(new Rect(x+68,y-2,wide-68,34),CampaignRules.Title(rule),Face.Strong,22,Pale);
            float tall=32+Mathf.Max(24,Para(x+68,y+31,wide-68,CampaignRules.Warning(rule),Face.Text,19,Muted));
            if(CampaignRules.Second(state.Clock.CurrentDay) is not NightRule also) return tall;
            Sign(Of(also),new Rect(x,y+tall+12,46,46),Amber);
            Write(new Rect(x+68,y+tall+6,wide-68,34),CampaignRules.Title(also),Face.Strong,22,Pale);
            return tall+40+Mathf.Max(24,Para(x+68,y+tall+39,wide-68,CampaignRules.Warning(also),Face.Text,19,Muted));
        }

        // --- pause --------------------------------------------------------------------------------

        string house;
        float copied=-9;

        void Pause()
        {
            Dim(.5f);
            Glow(330,H*.46f,1150,900,new Color(0,0,0,.55f));
            float x=132,y=H*.17f;
            Write(new Rect(x-3,y,900,120),"PAUSED",Face.Title,92,Pale);
            y+=132;
            bool over=Over(state.Game.CurrentRunState);
            Write(new Rect(x,y,760,34),over ? "This game is over." : CampaignState.Sandbox ? "Repair sandbox. Nothing is saved here." : !Networked ? "The forest stands still. The game saves itself." :
                guest ? "Your friend's world goes on while you are here." : "The world goes on: your friends are in it.",Face.Text,23,Muted);
            y+=84;
            if(leaving) Farewell(x,y,over);
            else
            {
                const float pitch=66;
                if(Nav(1,new Rect(x,y,460,pitch),"Continue")) { Go(standing); return; }
                if(Nav(2,new Rect(x,y+pitch,460,pitch),"Journal")) { Go(Page.Journal,Page.Pause,"paper"); return; }
                if(Nav(3,new Rect(x,y+pitch*2,460,pitch),"Settings")) { Go(Page.Settings,Page.Pause,"ui_open"); return; }
                if(Nav(4,new Rect(x,y+pitch*3,460,pitch),"Quit to menu"))
                {
                    if(over) Leave();
                    else leaving=true;
                }
            }
            if(session.Port!=0 && !over) Invite(new Rect(W-132-620,H*.17f+4,620,0));
        }

        void Farewell(float x,float y,bool over)
        {
            y+=8;
            Write(new Rect(x,y,700,40),"Quit to menu?",Face.Strong,28,Pale);
            y+=50;
            y+=Para(x,y,600,CampaignState.Sandbox ? "Nothing is saved here. Your campaigns are untouched." : !Networked ? "The game saves itself. Next time you start where you stand." :
                guest ? "Your friend's game goes on without you. Your things will wait until you come back." :
                "The game saves itself, but it ends for your friends too. The world lives on your computer.",Face.Text,22,Muted)+34;
            if(Button(5,new Rect(x,y,250,62),"Quit",Look.Main)) Leave();
            if(Button(6,new Rect(x+268,y,250,62),"Stay")) leaving=false;
        }

        const string secret="It holds your internet address, so give it only to friends.",
            offer="While you play, your router opens one port and the game gives you a code. "+secret;

        // Friends come in while the game runs, so the way to call them is here and not only in the lobby.
        void Invite(Rect r)
        {
            var door=CampaignOnline.State;
            const float pad=40;
            float wide=r.width-2*pad;
            string why=door==CampaignOnline.Door.Refused ? CampaignOnline.Why : "";
            r.height=194+pad+door switch
            {
                CampaignOnline.Door.Open => 184+Tall(secret,Face.Text,18,wide), CampaignOnline.Door.Asking => 58,
                CampaignOnline.Door.Refused => 82+Tall(why,Face.Text,20,wide), _ => 74+Tall(offer,Face.Text,18,wide)
            };
            Glass(r,18,.86f);
            float x=r.x+pad,y=r.y+32;
            Sign(Icon.Friends,new Rect(x,y+1,38,38),Amber);
            Write(new Rect(x+54,y,wide-54,40),"Invite friends",Face.Strong,27,Pale,TextAnchor.MiddleLeft);
            y+=56;
            Write(new Rect(x,y,wide,30),"At home they find the game by themselves. Address:",Face.Text,20,Muted);
            y+=30;
            Write(new Rect(x,y,wide,32),house,Face.Strong,22,Pale);
            y+=52;
            Rule(x,y,wide);
            y+=24;
            switch(door)
            {
                case CampaignOnline.Door.Open:
                {
                    Write(new Rect(x,y,wide,30),"Code for friends on the internet",Face.Text,20,Muted);
                    y+=36;
                    Write(new Rect(x,y,wide,64),CampaignOnline.Code,Face.Strong,44,Amber,TextAnchor.MiddleLeft);
                    y+=76;
                    bool done=Time.unscaledTime<copied+2.2f;
                    if(Button(7,new Rect(x,y,wide,58),done ? "Copied" : "Copy the code",icon:done ? Icon.Check : Icon.None))
                    {
                        GUIUtility.systemCopyBuffer=CampaignOnline.Code;
                        copied=Time.unscaledTime;
                    }
                    y+=72;
                    Para(x,y,wide,secret,Face.Text,18,Muted);
                    break;
                }
                case CampaignOnline.Door.Asking:
                    Write(new Rect(x,y+12,wide,36),"Asking the router…",Face.Text,23,Pale,TextAnchor.MiddleLeft);
                    Dots(x+wide-60,y+30);
                    break;
                case CampaignOnline.Door.Refused:
                    y+=Para(x,y,wide,why,Face.Text,20,Error)+24;
                    if(Button(7,new Rect(x,y,wide,58),"Try again")) CampaignOnline.Open(session.Port);
                    break;
                default:
                    if(Button(7,new Rect(x,y,wide,58),"Let friends in from the internet")) CampaignOnline.Open(session.Port);
                    y+=74;
                    Para(x,y,wide,offer,Face.Text,18,Muted);
                    break;
            }
        }

        internal static void Dots(float x,float y)
        {
            for(int i=0;i<3;i++)
                Round(new Rect(x+i*18,y-4,8,8),4,Fade(Amber,.2f+.7f*Mathf.Clamp01(Mathf.Sin(Time.realtimeSinceStartup*3-i*.8f))));
        }

        void Options()
        {
            Dim(.62f);
            float wide=Mathf.Min(1320,W-192),tall=Mathf.Min(830,H-120);
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f,wide,tall);
            Glass(r,18,.9f);
            Write(new Rect(r.x+60,r.y+42,700,64),"SETTINGS",Face.Title,46,Pale);
            if(Button(39,new Rect(r.xMax-60-170,r.y+46,170,50),"Back",Look.Quiet,Icon.Back,size:21)) { Back(); return; }
            Settings.Draw(new Rect(r.x+60,r.y+138,r.width-120,r.height-180));
        }

        // --- a found note ---------------------------------------------------------------------------

        int note;
        string pencil;                                                  // what somebody added to it later, or null
        // Torn from school books: these have squares, the others are bare.
        const int Squared=1<<0|1<<1|1<<7|1<<11;

        void Letter()
        {
            Dim(.7f);
            float wide=840,most=H-190;
            var one=CampaignNotes.All[note];
            float tall=PaperTall(one,pencil,wide);
            for(;tall>most && wide<1160;wide+=60) tall=PaperTall(one,pencil,wide+60);
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f-30,wide,tall);
            Shift=new Vector2(0,34*(1-Ease(came)));
            Paper(r,note,one,pencil);
            Shift=Vector2.zero;
            float x=r.x,y=Mathf.Min(H-46,r.yMax+48);
            if(!CampaignProfile.Has(Perk.RedFilter))
                Write(new Rect(x,y-16,wide-180,32),$"{CampaignProfile.NotesGathered} of {CampaignProfile.NotesForFilter} notes read. At {CampaignProfile.NotesForFilter} you get a red filter for the flashlight.",
                    Face.Text,19,Muted,TextAnchor.MiddleLeft);
            Hint(r.xMax-Wide("Close",Face.Text,19)-56,y,"E","Close");
        }

        const float written=23,pencilled=31;

        static float PaperTall(CampaignNotes.Note one,string pencil,float wide) => 176+Tall(one.text,Face.Hand,written,wide-168)+
            (string.IsNullOrEmpty(pencil) ? 0 : Scribble(0,0,wide-228,pencil,pencilled,default,false)-8);

        static void Paper(Rect r,int index,CampaignNotes.Note one,string pencil)
        {
            CampaignSkin.Sheet(r,index,1,7);
            if((Squared>>index&1)!=0 && Event.current.type==EventType.Repaint)
            {
                var line=new Color(.2f,.34f,.46f,.17f);
                for(float x=r.x+22;x<r.xMax-4;x+=29) Fill(new Rect(x,r.y,1.2f,r.height),line);
                for(float y=r.y+22;y<r.yMax-4;y+=29) Fill(new Rect(r.x,y,r.width,1.2f),line);
                Fill(new Rect(r.xMax-66,r.y,1.6f,r.height),new Color(.62f,.16f,.12f,.3f));
            }
            Write(new Rect(r.x+84,r.y+44,r.width-150,56),one.title,Face.Hand,28,Fade(Pencil,.95f));
            float end=r.y+118+Para(r.x+84,r.y+118,r.width-168,one.text,Face.Hand,written,Fade(Pencil,.9f));
            if(!string.IsNullOrEmpty(pencil)) Scribble(r.x+116,end+6,r.width-228,pencil,pencilled,Fade(Lead,.94f));
        }

        // --- the debt is paid -----------------------------------------------------------------------

        int picked;
        const string night="One last night, without a dawn. ",blind="Blind the wolf with a flare first. Otherwise the spear barely scratches it. ",
            own="Everything you earn until the morning of day 7 is your own. The nights go on as before. The table in the cabin lets you leave earlier, "+
                "and on the last morning the wolf waits for whoever still wants it.",
            alone=night+"A spear and two flares will lie outside, by the crate. "+blind+"If you die, there is no morning.",
            together=night+"A spear and two flares for each of you will lie outside, by the crate. "+blind+
                "Whoever dies is back at the cabin after about a minute, as long as somebody lives. If you are all dead, there is no morning.";

        void Crossroads()
        {
            Dim(.76f);
            float wide=600,gap=40,x=W*.5f-wide-gap*.5f,y=H*.5f-420,all=wide*2+gap;
            Write(new Rect(x,y,all,120),"DEBT PAID",Face.Title,88,Pale);
            y+=128;
            bool mine=state.Owner;
            Write(new Rect(x,y,all,34),"You owe nothing more, and the gate is open. What comes next is up to you.",Face.Text,23,Fade(Pale,.78f));
            y+=70;
            // Both cards are as tall as the longer text needs.
            bool final=state.Clock.CurrentDay>=CampaignRules.LastMorning;
            string stay=!final ? own : Networked ? together : alone;
            float tall=Mathf.Max(390,174+Tall(stay,Face.Text,21,wide-80)+(CampaignProfile.Has(Perk.WolfFur) ? 44 : 96));
            if(Choose(1,new Rect(x,y,wide,tall),mine,Icon.Road,"Go home",
                "You win and the game ends. The wolf stays in the forest, and the cabin waits for the next debtor.",Perk.QuietBoots)) picked=1;
            if(Choose(2,new Rect(x+wide+gap,y,wide,tall),mine,final ? Icon.Wolf : Icon.Coin,final ? "Stay and kill the wolf" : "Stay in the forest",stay,Perk.WolfFur)) picked=2;
            y+=tall+42;
            if(!mine)
            {
                string who=OwnerName();
                Sign(Icon.Person,new Rect(x,y+10,40,40),Amber);
                Write(new Rect(x+58,y,all-58,60),$"{who} decides. Talk it over while it is quiet.",Face.Text,24,Pale,TextAnchor.MiddleLeft);
                return;
            }
            if(!Button(3,new Rect(x,y,all,70),picked==0 ? "Choose one of the two" : picked==1 ? "Go home" : final ? "Stay for the night" : "Stay in the forest",Look.Main,live:picked!=0,size:25)) return;
            state.Decide(picked==2);
        }

        static bool Choose(int id,Rect r,bool live,Icon icon,string title,string text,Perk perk)
        {
            bool done=Press(id,r,out float lit,live),mine=active.picked==id;
            if(done) Cue("ui_click");
            if(Event.current.type!=EventType.Repaint) return done;
            Glass(r,18,.8f);
            if(mine || lit>0) Round(r,18,Fade(Amber,mine ? .1f : .05f*lit));
            Outline(r,18,mine ? Amber : Fade(Pale,.12f+.3f*lit),mine ? 3 : 1);
            if(Reached(id)) Outline(new Rect(r.x-6,r.y-6,r.width+12,r.height+12),23,Amber,2);
            Sign(icon,new Rect(r.x+40,r.y+36,66,66),mine ? Amber : Color.Lerp(Muted,Amber,lit));
            Write(new Rect(r.x+40,r.y+122,r.width-80,44),title,Face.Strong,30,Pale);
            Para(r.x+40,r.y+174,r.width-80,text,Face.Text,21,Fade(Pale,.78f));
            if(CampaignProfile.Has(perk)) return done;
            Sign(Of(perk),new Rect(r.x+40,r.yMax-62,28,28),Fade(Amber,.9f));
            Write(new Rect(r.x+80,r.yMax-64,r.width-120,32),Prize(perk),Face.Text,19,Fade(Amber,.9f),TextAnchor.MiddleLeft);
            return done;
        }

        static readonly Dictionary<Perk,string> prizes=new();
        static string Prize(Perk perk) => prizes.TryGetValue(perk,out var s) ? s : prizes[perk]="Unlocks a perk: "+CampaignRules.Title(perk);

        // The machine that owns the campaign brought its player into the world first.
        string OwnerName()
        {
            PlayerHealth first=null;
            uint least=uint.MaxValue;
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p.TryGetComponent<NetworkIdentity>(out var id) && id.netId<least) { least=id.netId; first=p; }
            return first ? state.NameOf(first.gameObject) : "The host";
        }

        // --- the end ----------------------------------------------------------------------------------

        float ended;
        string endTitle,endText,endStamp,endNext,worldLine="",signedLine="";
        readonly List<(string what,string value)> facts=new(),honours=new();

        // What was missing in the end, when that is why it ended.
        int Owes => state.Game.CurrentRunState==Run.Defeated && !Hunted && !Perished && !state.Game.IsDebtPaid ? Mathf.Max(0,state.StillOwed) : 0;

        void Tally()
        {
            var run=state.Game.CurrentRunState;
            bool many=card!=null ? card.crew.Length>1 : Networked && PlayerHealth.AllPlayers.Count>1;
            (endTitle,endStamp,endText)=run switch
            {
                Run.Extracted => ("DEBT PAID","PAID","The collector counts the money, nods and opens the gate. You walk to the highway and don't look back. "+
                    "Behind you the light in the cabin is on already: they are expecting the next one."),
                Run.CompleteVictory => ("THE FOREST IS SILENT","WOLF KILLED","The wolf doesn't get up again, and at dawn it looks like a man. Stepan is buried behind the cabin. "+
                    "The collector won't come back. He has nothing left to scare people with."),
                Run.Escaped => ("ESCAPED","ESCAPED","The whole forest hears the engine, but nothing in it can keep up. The debt stays on the table in the cabin. "+
                    "The collector knows the license plate. Keep moving."),
                _ when Hunted => ("THE LAST NIGHT",many ? "NEVER CAME BACK" : "LOST","The debt is paid, but the forest didn't let you go. The wolf was more patient than anyone. "+
                    "In the morning the collector will find the cabin empty and hang a new lock on the door."),
                _ when Perished => (many ? "NOBODY LEFT" : "NOBODY CAME",many ? "NEVER CAME BACK" : "LOST","The rangers had come often enough. This time nobody carried you home. "+
                    "The collector finds an empty cabin, takes what can be sold and looks for the next one to owe him."),
                _ => ("THE DEBT REMAINS","LOST",(Owes>0 ? $"{Money(Owes)} was still missing. The collector" : "The collector counts the money twice,")+" closes his notebook, takes the generator with him and leaves the gate open. "+
                    "Tonight something will come to the cabin, and it won't knock.")
            };
            // Every player counts his own wins, and this one is counted already. At the top the debt stops growing.
            int next=CampaignRules.Debt(1,CampaignProfile.Wins),last=CampaignRules.Debt(1,CampaignProfile.Wins-1);
            endNext=run==Run.Defeated || CampaignProfile.Wins==0 ? "" : next<=last ? $"The next debt starts at {Money(next)} again."+
                (trusted>0 ? $" The terms you signed earned {trusted} trust. You have {CampaignProfile.Trust}." : " Before the next one you can sign harder terms.") :
                (run==Run.Escaped ? "Next time you will owe more." : "Next time they will lend you more.")+$" The debt starts at {Money(next)}.";
            worldLine=$"World {state.Grid.seed}. {CampaignRules.Title(state.World)}";
            signedLine=state.Signed==Clause.None ? "" : "Signed: "+CampaignRules.Names(state.Signed)+".";
            facts.Clear();
            honours.Clear();
            if(card==null) return;
            facts.Add(("Days in the forest",card.day.ToString()));
            facts.Add(("Earned",Money(card.earned)));
            facts.Add(("Left in the cash box",Money(card.balance)));
            if(Owes>0) facts.Add(("Still owed",Money(Owes)));
            if(state.Own>0) facts.Add((many ? "Earned for yourselves" : "Earned for yourself",Money(state.Own)));
            facts.Add(("Bites",card.hits.ToString()));
            facts.Add(("Bites cured",card.cured.ToString()));
            facts.Add(("Deaths",card.deaths.ToString()));
            if(!many)
            {
                if(card.crew.Length>0) facts.Add(("Distance walked",Far(card.crew[0].walked)));
                return;
            }
            CampaignState.Deeds loud=card.crew[0],rich=loud,far=loud;
            foreach(var d in card.crew)
            {
                if(d.noise>loud.noise) loud=d;
                if(d.gold>rich.gold) rich=d;
                if(d.walked>far.walked) far=d;
            }
            // Sixteen wide letters and a sum beside them would run into the words on the left.
            string Who(CampaignState.Deeds d) => Short(d.name,Face.Strong,20,232);
            honours.Add(("Most noise",Who(loud)));
            if(rich.gold>0) honours.Add(("Most loot",$"{Who(rich)}, {Money(rich.gold)}"));
            honours.Add(("Longest walk",$"{Who(far)}, {Far(far.walked)}"));
        }

        static string Far(float metres) => metres<1000 ? Mathf.RoundToInt(metres)+"\u00a0m" : (metres/1000).ToString("0.0",CultureInfo.InvariantCulture)+"\u00a0km";

        void Ending()
        {
            if(ended==0)
            {
                ended=Time.realtimeSinceStartup;
                Tally();
            }
            else if(facts.Count==0 && card!=null) Tally();
            Opened=ended;
            float age=Time.realtimeSinceStartup-ended;
            Alpha=Ease(age/.7f);
            Fill(new Rect(0,0,W,H),Color.black);
            Alpha=Ease((age-.6f)/1.5f);
            Forest(state.Game.CurrentRunState switch { Run.Extracted => Dawn, Run.CompleteVictory => Moonlight, Run.Escaped => Road, _ => Cold });
            Glow(420,H*.46f,1100,620,new Color(0,0,0,.42f));
            float x=132,y=H*.17f,wide=Mathf.Min(780,W-132*2-600);
            Alpha=Ease((age-1.5f)/.9f);
            Write(new Rect(x-3,y,W-x,140),endTitle,Face.Title,Mathf.Min(104,104*(wide+60)/Wide(endTitle,Face.Title,104)),Pale);
            y+=158;
            Alpha=Ease((age-2.3f)/.9f);
            y+=Para(x,y,wide,endText,Face.Text,26,Pale,true)+44;
            if(card?.story is {Length: >0} story)
            {
                Alpha=Ease((age-3.1f)/.9f);
                foreach(string line in story)
                {
                    Write(new Rect(x,y,wide,38),line,Face.Hand,Mathf.Min(25,25*wide/Mathf.Max(1,Wide(line,Face.Hand,25))),Amber);
                    y+=40;
                }
                y+=22;
            }
            Alpha=Ease((age-3.9f)/.8f);
            foreach(var perk in CampaignProfile.Fresh)
            {
                Sign(Of(perk),new Rect(x,y,52,52),Amber);
                Write(new Rect(x+74,y-4,wide-74,34),"New perk: "+CampaignRules.Title(perk),Face.Strong,23,Amber);
                Write(new Rect(x+74,y+29,wide-74,30),CampaignRules.Note(perk),Face.Text,20,Pale);
                y+=84;
            }
            if(endNext.Length>0) y+=Para(x,y,wide,endNext,Face.Text,22,Fade(Pale,.8f))+14;
            Enabled=age>3.9f;
            if(Button(1,new Rect(x,H-190,330,66),"Back to menu",Look.Main,size:25)) Leave();
            Enabled=true;
            Alpha=1;
            if(facts.Count>0) Receipt(Ease((age-3.1f)/.8f));
        }

        // The debt itself, with everything it cost written underneath.
        void Receipt(float t)
        {
            if(t<=0) return;
            const float wide=560,row=42;
            float signed=signedLine.Length>0 ? Tall(signedLine,Face.Text,18,wide-96)+6 : 0;
            float tall=150+signed+facts.Count*row+(honours.Count>0 ? 34+honours.Count*row : 0)+96;
            var r=new Rect(W-120-wide,(H-tall)*.5f-10,wide,tall);
            Alpha=t;
            Shift=new Vector2(70*(1-t),0);
            CampaignSkin.Sheet(r,state.Grid.seed,.94f,7);
            float x=r.x+48,y=r.y+38,inner=wide-96;
            Write(new Rect(x,y,inner,44),"Receipt",Face.Hand,30,Pencil);
            Write(new Rect(x,y+54,inner,28),worldLine,Face.Text,Fits(worldLine,18,inner),Fade(Pencil,.7f));
            if(signed>0) Para(x,y+82,inner,signedLine,Face.Text,18,Fade(Pencil,.7f));
            y+=100+signed;
            foreach(var (what,value) in facts) { Entry(x,y,inner,what,value); y+=row; }
            if(honours.Count>0)
            {
                y+=34;
                foreach(var (what,value) in honours) { Entry(x,y,inner,what,value); y+=row; }
            }
            Stamped(r.xMax-42,r.yMax-94,endStamp,-5,30,Stamp);
            Alpha=1;
            Shift=Vector2.zero;
        }

        static void Entry(float x,float y,float wide,string what,string value)
        {
            Write(new Rect(x,y,wide,34),what,Face.Text,20,Fade(Pencil,.86f),TextAnchor.MiddleLeft);
            Write(new Rect(x,y,wide,34),value,Face.Strong,20,Pencil,TextAnchor.MiddleRight);
            Fill(new Rect(x,y+37,wide,1),Fade(Pencil,.2f));
        }
    }
}
