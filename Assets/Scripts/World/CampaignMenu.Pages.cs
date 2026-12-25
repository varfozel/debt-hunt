using System.Collections.Generic;
using System.Globalization;
using Mirror;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Run=GameManager.RunState;

namespace DebtHunt.World
{
    // Pause, radio, notes, the choice after the debt and the last page.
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
            marketLine=prices.Contains(day) ? $"Double price today: {CampaignState.Name(state.DoubleToday)}." :
                "Something sells for double today. Hold your loot up at the workbench to find out what.";
            radioLine=prices.Contains(day+1) && !last ? $"Double price tomorrow: {CampaignState.Name(state.DoubleTomorrow)}." : "";
            if(page==Page.Board) LearnPlaces();
            if(page==Page.Journal) LearnJournal();
        }

        // What waits for the players tonight, or hunts them already.
        float Tonight(float x,float y,float wide)
        {
            if(!ruled) return 0;
            Sign(Of(rule),new Rect(x,y+4,46,46),Amber);
            Write(new Rect(x+68,y-2,wide-68,34),CampaignRules.Title(rule),Face.Strong,22,Pale);
            return 32+Mathf.Max(24,Para(x+68,y+31,wide-68,CampaignRules.Warning(rule),Face.Text,19,Muted));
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
            Write(new Rect(x,y,760,34),over ? "This game is over." : !Networked ? "The forest stands still. The game saves itself." :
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
            y+=Para(x,y,600,!Networked ? "The game saves itself. Next time you start by the cabin." :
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

        // --- radio --------------------------------------------------------------------------------

        int order=-1,lack;
        Vector3 stood;                                                  // where the shop was opened
        float ordered;

        void Buy(int i)
        {
            order=i;
            ordered=Time.unscaledTime;
            lack=state.Price(i)-state.Game.CurrentMoney;
            bool can=state.Sold(i) && lack<=0;
            Cue(can ? "ui_buy" : "ui_deny");
            if(!can) return;
            state.Buy(i,player.gameObject);
            Learn(true);
        }

        void Shop()
        {
            Dim(.58f);
            const float wide=1180,tall=862,pad=54;
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f,wide,tall);
            Glass(r,20,.93f);
            float x=r.x+pad,y=r.y+40,inner=wide-2*pad;
            Write(new Rect(x,y,600,62),"RADIO",Face.Title,46,Pale);
            Write(new Rect(x,y+62,760,30),"Orders are left outside, by the crate.",Face.Text,20,Muted);
            Write(new Rect(r.xMax-pad-400,y+2,400,28),"Cash",Face.Text,19,Muted,TextAnchor.UpperRight);
            Write(new Rect(r.xMax-pad-400,y+28,400,56),moneyLine,Face.Strong,40,Pale,TextAnchor.UpperRight);
            Dial(new Rect(x,y+116,inner,84));
            y+=226;
            var shop=CampaignRules.Shop;
            for(int i=0;i<shop.Length;i++,y+=100) Ware(i,shop[i],new Rect(x-16,y,inner+32,92));
            y+=16;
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

        void Ware(int i,CampaignRules.Ware ware,Rect r)
        {
            bool sold=state.Sold(i);
            int price=state.Price(i);
            bool can=sold && price<=state.Game.CurrentMoney;
            if(Press(10+i,r,out float lit,sold)) Buy(i);
            if(Event.current.type!=EventType.Repaint) return;
            float told=order==i ? Mathf.Clamp01((3.2f-(Time.unscaledTime-ordered))/.5f) : 0;
            Round(r,12,Fade(Pale,.03f+.06f*lit));
            if(told>0) Outline(r,12,Fade(lack>0 ? Error : Amber,.8f*told),2);
            if(Reached(10+i)) Outline(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),16,Amber,2);
            float y=r.center.y,quiet=sold ? 1 : .45f;
            Cap(r.x+18,y,digits[i],20);
            Sign(HudWords.Picture(ware.prefab),new Rect(r.x+80,y-30,60,60),Fade(can ? Color.Lerp(Pale,Amber,lit) : Muted,quiet));
            Write(new Rect(r.x+162,r.y+15,600,34),ware.name,Face.Strong,24,Fade(Pale,quiet));
            bool say=told>0;
            Write(new Rect(r.x+162,r.y+48,r.width-400,30),!sold ? "Sold to teams only. It is no use to you alone." :
                say ? lack>0 ? "Not enough money." : "Ordered. It lies outside, by the crate." : ware.note,
                Face.Text,19,say ? lack>0 ? Error : Amber : Fade(Muted,quiet));
            bool poor=sold && !can;
            Write(new Rect(r.xMax-240,r.y-(poor ? 13 : 0),216,r.height),Money(price),Face.Strong,30,can ? Amber : Fade(Muted,quiet),TextAnchor.MiddleRight);
            if(poor) Write(new Rect(r.xMax-300,r.y+52,276,26),$"{Money(price-state.Game.CurrentMoney)} short",Face.Text,17,Fade(Error,.85f),TextAnchor.UpperRight);
        }
        static readonly string[] digits={"1","2","3","4","5","6","7","8","9"};

        // --- a found note ---------------------------------------------------------------------------

        int note;
        // Torn from school books: these have squares, the others are bare.
        const int Squared=1<<0|1<<1|1<<7|1<<11;

        void Letter()
        {
            Dim(.7f);
            float wide=840,most=H-190;
            var one=CampaignNotes.All[note];
            float tall=PaperTall(one,wide,out float size);
            for(;tall>most && wide<1160;wide+=60) tall=PaperTall(one,wide+60,out size);
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f-30,wide,tall);
            Shift=new Vector2(0,34*(1-Ease(came)));
            Paper(r,note,one,size);
            Shift=Vector2.zero;
            float x=r.x,y=Mathf.Min(H-46,r.yMax+48);
            if(!CampaignProfile.Has(Perk.RedFilter))
                Write(new Rect(x,y-16,wide-180,32),$"{CampaignProfile.NotesRead} of {CampaignProfile.NotesForFilter} notes read. At {CampaignProfile.NotesForFilter} you get a red filter for the flashlight.",
                    Face.Text,19,Muted,TextAnchor.MiddleLeft);
            Hint(r.xMax-Wide("Close",Face.Text,19)-56,y,"E","Close");
        }

        static float PaperTall(CampaignNotes.Note one,float wide,out float size)
        {
            size=23;
            return 176+Tall(one.text,Face.Hand,size,wide-168);
        }

        static void Paper(Rect r,int index,CampaignNotes.Note one,float size)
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
            Para(r.x+84,r.y+118,r.width-168,one.text,Face.Hand,size,Fade(Pencil,.9f));
        }

        // --- the debt is paid -----------------------------------------------------------------------

        int picked;
        const string night="One last night, without a dawn. ",blind="Blind the wolf with a flare first. Otherwise the spear barely scratches it. ",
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
            Write(new Rect(x,y,all,34),"You owe nothing more, and the gate is open. What comes next is up to you.",Face.Text,23,Muted);
            y+=70;
            // Both cards are as tall as the longer text needs.
            string stay=Networked ? together : alone;
            float tall=Mathf.Max(390,174+Tall(stay,Face.Text,21,wide-80)+(CampaignProfile.Has(Perk.WolfFur) ? 44 : 96));
            if(Choose(1,new Rect(x,y,wide,tall),mine,Icon.Road,"Go home",
                "You win and the game ends. The wolf stays in the forest, and the cabin waits for the next debtor.",Perk.QuietBoots)) picked=1;
            if(Choose(2,new Rect(x+wide+gap,y,wide,tall),mine,Icon.Wolf,"Stay and kill the wolf",stay,Perk.WolfFur)) picked=2;
            y+=tall+42;
            if(!mine)
            {
                string who=OwnerName();
                Sign(Icon.Person,new Rect(x,y+10,40,40),Amber);
                Write(new Rect(x+58,y,all-58,60),$"{who} decides. Talk it over while it is quiet.",Face.Text,24,Pale,TextAnchor.MiddleLeft);
                return;
            }
            if(!Button(3,new Rect(x,y,all,70),picked==0 ? "Choose one of the two" : picked==1 ? "Go home" : "Stay for the night",Look.Main,live:picked!=0,size:25)) return;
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
            Para(r.x+40,r.y+174,r.width-80,text,Face.Text,21,Muted);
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
        string endTitle,endText,endStamp;
        readonly List<(string what,string value)> facts=new(),honours=new();

        void Tally()
        {
            var run=state.Game.CurrentRunState;
            bool many=card!=null ? card.crew.Length>1 : Networked && PlayerHealth.AllPlayers.Count>1;
            (endTitle,endStamp,endText)=run switch
            {
                Run.Extracted => ("DEBT PAID","PAID","The collector counts the money, nods and opens the gate. You walk to the highway and don't look back. "+
                    "Behind you the light in the cabin is on already: they are expecting the next one."),
                Run.CompleteVictory => ("THE FOREST IS SILENT","WOLF KILLED","The wolf lies by the fence, and at dawn it looks like a man again. Stepan is buried behind the cabin. "+
                    "The collector won't come back. He has nothing left to scare people with."),
                Run.Escaped => ("ESCAPED","ESCAPED","The whole forest hears the engine, but nothing in it can keep up. The debt stays on the table in the cabin. "+
                    "The collector knows the license plate. Keep moving."),
                _ when Hunted => ("THE LAST NIGHT",many ? "NEVER CAME BACK" : "LOST","The debt is paid, but the forest didn't let you go. The wolf was more patient than anyone. "+
                    "In the morning the collector will find the cabin empty and hang a new lock on the door."),
                _ => ("THE DEBT REMAINS","LOST","The collector counts the money twice and closes his notebook. He takes the generator with him and leaves the gate open. "+
                    "Tonight something will come to the cabin, and it won't knock.")
            };
            facts.Clear();
            honours.Clear();
            if(card==null) return;
            facts.Add(("Days in the forest",card.day.ToString()));
            facts.Add(("Earned",Money(card.earned)));
            facts.Add(("Left in the cash box",Money(card.balance)));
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
            y+=Para(x,y,wide,endText,Face.Text,26,Pale)+44;
            Alpha=Ease((age-3.9f)/.8f);
            foreach(var perk in CampaignProfile.Fresh)
            {
                Sign(Of(perk),new Rect(x,y,52,52),Amber);
                Write(new Rect(x+74,y-4,wide-74,34),"New perk: "+CampaignRules.Title(perk),Face.Strong,23,Amber);
                Write(new Rect(x+74,y+29,wide-74,30),CampaignRules.Note(perk),Face.Text,20,Pale);
                y+=84;
            }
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
            float tall=150+facts.Count*row+(honours.Count>0 ? 34+honours.Count*row : 0)+96;
            var r=new Rect(W-120-wide,(H-tall)*.5f-10,wide,tall);
            Alpha=t;
            Shift=new Vector2(70*(1-t),0);
            CampaignSkin.Sheet(r,state.Grid.seed,.94f,7);
            float x=r.x+48,y=r.y+38,inner=wide-96;
            Write(new Rect(x,y,inner,44),"Receipt",Face.Hand,30,Pencil);
            Write(new Rect(x,y+54,inner,28),$"World {state.Grid.seed}. {CampaignRules.Title(state.World)}",Face.Text,18,Fade(Pencil,.7f));
            y+=100;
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
