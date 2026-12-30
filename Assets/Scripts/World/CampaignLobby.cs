using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;

namespace DebtHunt.World
{
    // The first thing anybody sees. Files are read when a page opens or a code changes, never while the page is drawn.
    sealed partial class CampaignLobby
    {
        enum Page { Front, Solo, Host, Join, Settings, Keys }
        const ushort UsualPort=7777;
        const string WelcomeKey="DebtHunt.Welcome", PortKey="DebtHunt.Port", ForestKey="DebtHunt.Forest";

        // One old debt on its slip of paper. The words are ready before anybody looks at it.
        sealed class Slip
        {
            internal int seed;
            internal DateTime date;
            internal WorldCondition world;
            internal bool finished,broken,friends,dated;
            internal float part;
            internal string day,money,paid,when,stamp,code,owes="";
            internal Clause clauses;
        }

        readonly WorldGrid grid;
        readonly List<Slip> slips=new();
        readonly Reel reel=new(),near=new();
        Page page;
        string code,port,friend="",issue,trouble,owedAlone,owedMany;
        int value,doomed;
        bool playable,welcome,findable;
        Slip chosen;
        WorldCondition world;
        float turn,came,launched;
        // Told by the menu of a game that ended without being asked to.
        internal static string Notice;

        public CampaignLobby(WorldGrid world)
        {
            grid=world;
            CampaignState.Sandbox=false;
            welcome=PlayerPrefs.GetInt(WelcomeKey,0)!=0;
            port=PlayerPrefs.GetInt(PortKey,UsualPort).ToString();
            CampaignSkin.Prepare();
            Refresh();
            // The world of the scene is ready at once, so it is the one for the first evening.
            Select(Last!=0 || slips.Exists(s=>s.seed==grid.seed) ? Fresh() : grid.seed);
        }

        // --- saved games --------------------------------------------------------------------------

        // The forest of the newest campaign, also when its saved game is thrown away: never the same one twice running.
        internal static int Last { get => PlayerPrefs.GetInt(ForestKey,0); set => PlayerPrefs.SetInt(ForestKey,value); }
        internal int Offered => value;
        internal int Fresh() => CampaignRules.Wood(CampaignProfile.Wins,Last,UnityEngine.Random.Range,seed=>seed==value || slips.Exists(s=>s.seed==seed));

        float again=float.MaxValue;         // a file that somebody else is holding is looked at once more
        void Refresh()
        {
            again=float.MaxValue;
            slips.Clear();
            trouble=null;
            Owed();
            string prefix=$"world-v{WorldRecipe.Version}-";
            try
            {
                foreach(string path in Directory.EnumerateFiles(WorldCampaign.Folder,prefix+"*.json"))
                {
                    string stem=Path.GetFileNameWithoutExtension(path);
                    if(int.TryParse(stem.Substring(prefix.Length),out int id) && stem==prefix+id) slips.Add(Read(id,File.GetLastWriteTime(path)));
                }
                slips.Sort((a,b)=>a.finished!=b.finished ? a.finished ? 1 : -1 : a.broken!=b.broken ? a.broken ? 1 : -1 : b.date.CompareTo(a.date));
            }
            catch(IOException) { trouble="The folder with your saved games can't be read."; }
            catch(UnauthorizedAccessException) { trouble="No access to your saved games. Check the permissions of the folder."; }
        }

        // What a new world costs somebody who has won this often. A saved one keeps the debt it began with.
        void Owed()
        {
            int tier=CampaignProfile.Wins;
            owedAlone="Debt: "+Money(CampaignRules.Debt(1,tier));
            owedMany="Debt for 1 to 4 players: "+Money(CampaignRules.Debt(1,tier));
            for(int i=2;i<=4;i++) owedMany+=", "+Money(CampaignRules.Debt(i,tier));
        }

        Slip Read(int seed,DateTime date)
        {
            var slip=new Slip {seed=seed,date=date,code="World "+seed,when=When(date)};
            try
            {
                var data=WorldCampaign.ReadSlot(seed,grid,true);
                int day=Mathf.Clamp(data.day,1,CampaignRules.Nights);
                int tier=data.tier>0 ? data.tier-1 : data.debt>0 ? 1 : CampaignProfile.Wins;
                int debt=data.debt>0 ? data.debt : CampaignRules.Debt(1,tier),paid=data.paid ? debt : Mathf.Min(data.paidIn,debt);
                slip.world=data.Condition;
                slip.finished=data.Finished;
                slip.friends=data.crew>1;
                slip.part=paid/(float)debt;
                slip.day=data.state==GameManager.RunState.EndlessHunt ? "Last night" : data.day>=CampaignRules.LastMorning ? "Last morning" : data.night ? $"Night {day}" : $"Day {day}";
                slip.money=$"{CampaignRules.Title(data.Condition)}, {Money(data.balance)} in cash";
                slip.paid=paid>=debt ? $"Debt of {Money(debt)} paid" : $"{Money(paid)} of {Money(debt)} paid";
                slip.owes=paid>=debt ? slip.paid : "Debt: "+slip.paid;
                slip.clauses=(Clause)data.clauses;
                slip.stamp=data.state switch
                {
                    GameManager.RunState.Extracted => "PAID", GameManager.RunState.CompleteVictory => "WOLF KILLED",
                    GameManager.RunState.Escaped => "ESCAPED", GameManager.RunState.Defeated => "LOST", _ => null
                };
            }
            catch(OldCampaignException e)
            {
                slip.broken=slip.dated=true;
                slip.day="Older version";
                slip.paid=e.Message;
                slip.money="";
            }
            catch(IOException e)
            {
                slip.broken=slip.dated=true;
                slip.day="Not now";
                slip.paid=e.Message;
                slip.money="";
                again=Time.unscaledTime+1;
            }
            catch(Exception)
            {
                slip.broken=true;
                slip.day="Can't be read";
                slip.paid="The file is damaged or belongs to another version of the game.";
                slip.money="";
            }
            return slip;
        }

        static string When(DateTime date)
        {
            var today=DateTime.Now.Date;
            string As(string form) => date.ToString(form,CultureInfo.InvariantCulture);
            return date.Date==today ? "Today, "+As("HH:mm") : date.Date==today.AddDays(-1) ? "Yesterday, "+As("HH:mm") :
                As(date.Year==today.Year ? "MMMM d, HH:mm" : "MMMM d, yyyy");
        }

        internal static string Money(int sum) => (sum<0 ? "−$" : "$")+Math.Abs(sum);

        void Select(int seed)
        {
            code=seed.ToString();
            Check();
        }

        void Check()
        {
            chosen=null;
            playable=false;
            issue=trouble;
            if(issue!=null) return;
            if(!int.TryParse(code,out value))
            {
                issue=code.Length==0 ? "Enter a world code or take a random one." : long.TryParse(code,out _) ? "This code is too long." : "A world code is a number.";
                return;
            }
            chosen=slips.Find(s=>s.seed==value);
            if(chosen!=null)
            {
                world=chosen.world;
                if(chosen.broken) issue=chosen.dated ? chosen.paid : "This save can't be read. Try another code.";
                else if(chosen.finished) issue="This game is over. Try another code.";
            }
            else
            {
                world=WorldCampaign.Create(grid.recipe,value).Condition;
                issue=grid.recipe.Problem(grid);
            }
            playable=issue==null;
        }

        void Delete(Slip slip)
        {
            string path=WorldCampaign.PathFor(slip.seed);
            try
            {
                foreach(string tail in new[]{"",".bak",".tmp"}) File.Delete(path+tail);
                for(int i=1;i<=WorldCampaign.DamagedKept;i++) File.Delete(path+WorldCampaign.DamagedTail+i);
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException) { Debug.LogWarning("Save not deleted: "+e.Message); }
            Refresh();
            Check();
        }

        // --- the window -----------------------------------------------------------------------------

        public void Draw(WorldExplorer session,bool busy,string message,bool failed)
        {
            session.useGUILayout=false;
            if(!busy && Time.unscaledTime>again) { Refresh(); Check(); }
            if(!Begin(100+(busy ? failed ? 20 : 10 : (int)page))) return;
            TabWalks=true;
            Air(session,busy);
            Forest(Night,busy || page==Page.Front ? 0 : .34f);
            if(busy) Loading(session,message,failed);
            else Menu(session);
            End();
        }

        void Turn(Page to)
        {
            if(page==Page.Settings && to!=page) CampaignMenu.Settings.Close();
            if(to==Page.Settings) CampaignMenu.Settings.Open();
            if(to==Page.Join) CampaignOnline.Search(WorldNetworkManager.Protocol);
            else CampaignOnline.StopSearch();
            games=Array.Empty<CampaignOnline.Game>();
            if(to is Page.Solo or Page.Host && page==Page.Front) { Refresh(); Check(); }
            GUIUtility.keyboardControl=0;
            doomed=0;
            came=0;
            page=to;
        }

        void Menu(WorldExplorer session)
        {
            var e=Event.current;
            if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape && !Typing && page!=Page.Front)
            {
                if(doomed!=0) doomed=0;
                else Turn(Page.Front);
                Cue("ui_close");
                e.Use();
            }
            if(e.type==EventType.Repaint)
            {
                turn=Mathf.MoveTowards(turn,page==Page.Front ? 0 : 1,Time.unscaledDeltaTime*4.5f);
                came=Mathf.MoveTowards(came,1,Time.unscaledDeltaTime*4.5f);
            }
            float t=Ease(turn),wide=Mathf.Clamp(W*.3125f,540,640);
            Side(session,t);
            // Which build this is, for two who want to play together. Only here, never in the forest.
            Write(new Rect(W-324,H-46,300,30),Application.version,Face.Text,18,Fade(Muted,.7f),TextAnchor.MiddleRight);
            if(page==Page.Front)
            {
                // Whoever cannot read the menu finds his language without it.
                int now=(int)CampaignWords.Now,next=(now+1)%CampaignWords.Names.Length;
                if(Button(12,new Rect(W-24-210,H-104,210,46),CampaignWords.Names[next],Look.Plain,size:20)) CampaignWords.Now=(Tongue)next;
                if(Button(13,new Rect(W-24-270,H-166,270,46),"Repair sandbox",Look.Plain,size:20)) Practise(session);
                return;
            }
            // The page comes from the right, where the list of the menu has just pointed.
            float ease=Ease(came);
            Alpha=ease;
            Shift=new Vector2(26*(1-ease),0);
            var glass=new Rect(wide,64,W-wide-64,H-128);
            Glass(glass,18,.92f);
            var area=new Rect(glass.x+52,glass.y+40,glass.width-104,glass.height-84);
            switch(page)
            {
                case Page.Solo: Play(session,area,false); break;
                case Page.Host: Play(session,area,true); break;
                case Page.Join: Join(session,area); break;
                case Page.Settings:
                    Title(area,"SETTINGS",null,0);
                    CampaignMenu.Settings.Draw(new Rect(area.x,area.y+96,area.width,area.height-96));
                    break;
                case Page.Keys: Keys(area); break;
            }
            Alpha=1;
            Shift=Vector2.zero;
        }

        // Beside the title a page may have something else, so the line below it keeps to its own column.
        static void Title(Rect area,string text,string note,float wide)
        {
            Write(new Rect(area.x,area.y,area.width,60),text,Face.Title,42,Pale);
            if(note!=null) Write(new Rect(area.x,area.y+56,wide,30),note,Face.Text,Fits(note,20,wide),Muted);
        }

        // --- name of the game and the list on the left ------------------------------------------------

        static readonly (Page page,string text)[] ways=
        {
            (Page.Solo,"Play alone"),(Page.Host,"Host a game for friends"),(Page.Join,"Join a game"),
            (Page.Settings,"Settings"),(Page.Keys,"Controls")
        };

        void Side(WorldExplorer session,float t)
        {
            float x=Mathf.Lerp(132,84,t),y=Mathf.Lerp(H*.13f,84,t),size=Mathf.Lerp(108,54,t);
            // Dark behind the words, whatever the forest does there.
            Glow(x+260,y+330,760,620,new Color(0,0,0,.36f));
            Spaced(x+size*.02f,y,"DEBT HUNT",Face.Title,size,size*.04f,Pale);
            if(t<1) Write(new Rect(x+5,y+size*1.42f,900,40),"Six nights, one debt, and a forest that stays awake",Face.Text,26,Fade(Color.Lerp(Muted,Pale,.6f),1-t));

            float pitch=Mathf.Lerp(64,56,t);
            y=Mathf.Lerp(y+size*1.42f+104,226,t);
            var last=slips.Count>0 && !slips[0].finished && !slips[0].broken ? slips[0] : null;
            if(last!=null)
            {
                if(Nav(1,new Rect(x,y,440,pitch),"Continue")) Continue(session,last);
                if(t<1) Write(new Rect(x+22+Wide("Continue",Face.Text,29)+24,y,420,pitch),last.friends ? last.day+", with friends" : last.day,Face.Text,21,Fade(Muted,.8f*(1-t)),TextAnchor.MiddleLeft);
                y+=pitch;
            }
            for(int i=0;i<ways.Length;i++,y+=pitch)
            {
                if(Nav(2+i,new Rect(x,y,440,pitch),ways[i].text,page==ways[i].page) && page!=ways[i].page)
                {
                    Turn(ways[i].page);
                    Cue("ui_open");
                }
                // Why the last game ended, beside the way back into it.
                if(ways[i].page==Page.Join && Notice!=null && t<1)
                    Write(new Rect(x+22+Wide(ways[i].text,Face.Text,29)+24,y,W-x-300,pitch),Notice,Face.Text,21,Fade(Error,1-t),TextAnchor.MiddleLeft);
            }
            if(Nav(8,new Rect(x,y,440,pitch),"Quit")) Quit();

            y=H-Mathf.Lerp(168,146,t);
            Write(new Rect(x+4,y-34,300,28),"Your name",Face.Text,19,Muted);
            CampaignProfile.Name=Field(9,new Rect(x+2,y,412,54),CampaignProfile.Name,CampaignProfile.NameLength,"Debtor","name");
        }

        void Continue(WorldExplorer session,Slip slip)
        {
            Select(slip.seed);
            // With friends there is more to decide than one press should do.
            if(slip.friends) Turn(Page.Host);
            else if(playable) Launch(session,"solo",value,"",UsualPort);
        }

        void Launch(WorldExplorer session,string mode,int seed,string at,ushort udp)
        {
            Notice=null;
            launched=Time.realtimeSinceStartup;
            joins=mode=="join";
            // The forest that already stands in the scene is not grown again, only checked.
            round=!joins && seed==grid.seed ? 1 : 0;
            step=0;
            heard=null;
            part=.02f;
            // Somebody who has never been there gets the first ones in their order: they are what he needs on the first day.
            hint=CampaignProfile.Played==0 && slips.Count==0 ? 0 : UnityEngine.Random.Range(0,hints.Length);
            bar=0;
            if(!joins) Last=seed;
            CampaignProfile.Save();
            CampaignMenu.Settings.Close();
            session.Launch(mode,seed,at,udp);
        }

        // The bench with everything that can be mended, in the forest that already stands. No trace of it stays: see CampaignState.Sandbox.
        internal void Practise(WorldExplorer session)
        {
            int last=Last;
            CampaignState.Sandbox=true;
            Launch(session,"solo",grid.seed,"",UsualPort);
            Last=last;
        }

        static void Quit()
        {
            CampaignProfile.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        // --- a game of one's own ------------------------------------------------------------------------

        void Play(WorldExplorer session,Rect area,bool host)
        {
            float gap=Mathf.Min(64,area.width*.055f),left=(area.width-gap)*.54f,x=area.x,y=area.y;
            Title(area,host ? "HOST A GAME" : "PLAY ALONE",host ? "Up to four players. The world is saved on your computer." :
                "The world saves itself. Come back to it any time.",left);
            y+=112;
            float third=host ? 118 : 0;
            Write(new Rect(x,y,300,28),"World code",Face.Text,19,Muted);
            float box=left-168-(host ? third+14 : 0);
            string typed=Field(20,new Rect(x,y+32,box,54),code,11,"e.g. 8651","seed",!playable);
            if(typed!=code) { code=typed; Check(); }
            if(Button(21,new Rect(x+box+14,y+32,154,54),"Random",icon:Icon.Dice,size:21)) Select(Fresh());
            if(host)
            {
                Write(new Rect(x+left-third,y,third,28),"UDP port",Face.Text,19,Muted);
                port=Field(22,new Rect(x+left-third,y+32,third,54),port,5,"7777","port",!Port(out _));
            }
            y+=104;
            Write(new Rect(x,y,left,28),"The same code always grows the same forest.",Face.Text,18,Fade(Muted,.85f));
            y+=46;

            // What kind of forest it is. Nobody should learn that at night.
            // The strip has room for the longest of them, so nothing below moves when the code changes.
            float room=left-104,most=0;
            foreach(var one in worlds) most=Mathf.Max(most,Tall(CampaignRules.Note(one),Face.Text,19,room));
            var strip=new Rect(x,y,left,most+56);
            Round(strip,12,Fade(Ink,.62f));
            var lit=world==WorldCondition.Calm ? Muted : Amber;
            string note=CampaignRules.Note(world);
            float at=strip.center.y-(Tall(note,Face.Text,19,room)+32)*.5f;
            Sign(Of(world),new Rect(strip.x+22,strip.center.y-20,40,40),lit);
            Write(new Rect(strip.x+84,at-2,room,32),CampaignRules.Title(world),Face.Strong,22,lit);
            Para(strip.x+84,at+30,room,note,Face.Text,19,Pale);
            y+=strip.height+10;

            // And what it costs. A saved world says how far its own debt is paid.
            bool saved=chosen!=null && !chosen.broken;
            string owes=saved ? chosen.owes : host ? owedMany : owedAlone;
            Write(new Rect(x,y,left,26),owes,Face.Text,Fits(owes,18,left),Muted);
            y+=25;
            y+=15;

            y+=Perks(x,y,left)+20;
            if(host)
            {
                Rule(x,y,left,.1f);
                y+=14;
                Write(new Rect(x,y,left-80,40),"Let friends in from the internet",Face.Strong,21,Pale,TextAnchor.MiddleLeft);
                bool now=Toggle(23,new Rect(x,y,left,40),welcome);
                if(now!=welcome) { welcome=now; PlayerPrefs.SetInt(WelcomeKey,now ? 1 : 0); }
                Para(x,y+44,left,"While you play, your router opens one port and the game gives you a code for friends. "+
                    "The code contains your internet address, so give it only to people you trust.",Face.Text,18,Muted);
            }

            var start=new Rect(x,area.yMax-66,left,66);
            bool good=playable && (!host || Port(out _));
            string why=playable ? host && !Port(out _) ? "A port is a number from 1 to 65535." : null : issue;
            if(why!=null) Write(new Rect(x,start.y-40,left,32),why,Face.Text,Fits(why,19,left),Error,TextAnchor.MiddleLeft);
            string act=chosen!=null && playable ? host ? "Continue with friends" : "Continue" : host ? "Start the game" : "Enter the forest";
            if(Button(24,start,act,Look.Main,live:good,size:25))
            {
                if(host)
                {
                    Port(out ushort udp);
                    CampaignOnline.Welcome=welcome;
                    PlayerPrefs.SetInt(PortKey,udp);
                    Launch(session,"host",value,"",udp);
                }
                else Launch(session,"solo",value,"",UsualPort);
            }
            var right=new Rect(x+left+gap,area.y+6,area.width-left-gap,area.height-6);
            right.yMin+=Terms(right,saved ? chosen : null);
            Slips(right);
        }

        bool Port(out ushort udp) => ushort.TryParse(port,out udp) && udp!=0;

        static readonly WorldCondition[] worlds=(WorldCondition[])Enum.GetValues(typeof(WorldCondition));
        static readonly Perk[] perks=(Perk[])Enum.GetValues(typeof(Perk));
        float Perks(float x,float y,float wide)
        {
            Write(new Rect(x,y,wide,28),"Perk for this game",Face.Text,19,Muted);
            y+=36;
            float gap=10,side=Mathf.Min(78,(wide-gap*(perks.Length-1))/perks.Length);
            var shown=CampaignProfile.Chosen;
            float best=0;
            for(int i=0;i<perks.Length;i++)
            {
                var perk=perks[i];
                bool has=CampaignProfile.Has(perk),mine=CampaignProfile.Chosen==perk;
                var r=new Rect(x+i*(side+gap),y,side,side);
                if(Press(60+i,r,out float lit))
                {
                    if(has) CampaignProfile.Chosen=perk;
                    Cue(has ? "ui_click" : "ui_deny");
                }
                if(lit>best) { best=lit; shown=perk; }
                if(Event.current.type!=EventType.Repaint) continue;
                Round(r,12,mine ? Fade(Amber,.16f+.06f*lit) : Color.Lerp(Fade(Slate,has ? .75f : .3f),Fade(Pale,.16f),lit));
                Outline(r,12,mine ? Amber : Fade(Pale,(has ? .1f : .05f)+.2f*lit),mine ? 2 : 1);
                float icon=side*.52f;
                Sign(Of(perk),new Rect(r.center.x-icon*.5f,r.center.y-icon*.5f,icon,icon),mine ? Amber : has ? Pale : Fade(Muted,.42f));
                if(!has)
                {
                    Round(new Rect(r.xMax-25,r.yMax-25,22,22),11,Fade(Ink,.95f));
                    Sign(Icon.Lock,new Rect(r.xMax-22,r.yMax-22,16,16),Fade(Muted,.9f));
                }
                if(Reached(60+i)) Outline(new Rect(r.x-5,r.y-5,r.width+10,r.height+10),17,Amber,2);
            }
            y+=side+12;
            bool open=CampaignProfile.Has(shown);
            Write(new Rect(x,y,wide,30),CampaignRules.Title(shown),Face.Strong,21,open ? Pale : Muted);
            Write(new Rect(x,y+29,wide,28),CampaignRules.Note(shown),Face.Text,Fits(CampaignRules.Note(shown),19,wide),Fade(Muted,open ? 1 : .8f));
            if(!open)
            {
                float at=Wide(CampaignRules.Title(shown),Face.Strong,21)+18;
                string how=Way(shown);
                Write(new Rect(x+at,y+1,wide-at,30),how,Face.Text,Fits(how,19,wide-at),Amber);
            }
            return 36+side+12+60;
        }

        // Joined after a colon a sentence starts small.
        static readonly Dictionary<Perk,string> way=new();
        static string Way(Perk perk)
        {
            if(way.TryGetValue(perk,out var s)) return s;
            s=CampaignRules.Source(perk);
            if(s.Length==0) return "";
            return way[perk]="To unlock: "+char.ToLowerInvariant(s[0])+s.Substring(1);
        }

        // --- slips of paper ---------------------------------------------------------------------------------

        void Slips(Rect area)
        {
            Write(new Rect(area.x,area.y,area.width,44),"Saved games",Face.Strong,26,Pale);
            var view=new Rect(area.x-14,area.y+58,area.width+14,area.height-58);
            if(slips.Count==0)
            {
                Sign(Icon.Note,new Rect(area.x,area.y+76,44,44),Fade(Muted,.5f));
                Write(new Rect(area.x+62,area.y+70,area.width-62,90),"Nothing here yet. Every game saves itself.",
                    Face.Text,20,Muted,TextAnchor.UpperLeft,true);
                return;
            }
            const float tall=128,step=148;
            float y=Open(reel,view)+12;
            Slip gone=null;
            for(int i=0;i<slips.Count;i++,y+=step)
                if(Paper(slips[i],new Rect(view.x+14,y,view.width-34,tall),100+Mathf.Min(i,90)*2)) gone=slips[i];
            Shut(reel,290,slips.Count*step+12);
            if(gone!=null) { doomed=0; Delete(gone); }
        }

        // True when the owner of the slip said twice that he does not need it.
        bool Paper(Slip slip,Rect r,int id)
        {
            bool mine=chosen==slip,asks=doomed==slip.seed && doomed!=0,yes=false;
            var bin=new Rect(r.xMax-50,r.yMax-50,38,38);
            bool drop=!asks && Press(id+1,bin,out _),pick=!asks && Press(id,r,out _);
            if(Event.current.type==EventType.Repaint)
            {
                float lit=Lit(id),bright=mine ? 1 : asks ? .72f : .8f+.1f*Mathf.Max(lit,Lit(id+1));
                Sheet(r,slip.seed,bright,4,mine ? 1 : .4f);
                if(mine) Outline(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),6,Amber,2);
                if(Reached(id)) Outline(new Rect(r.x-8,r.y-8,r.width+16,r.height+16),9,Amber,2);
                if(!asks)
                {
                    // The stamp of a finished game takes the corner of the date, nothing written is ever under it.
                    float ink=slip.finished || slip.broken ? .82f : 1,x=r.x+24,inner=r.width-48;
                    Write(new Rect(x,r.y+12,inner,48),slip.day,Face.Strong,slip.broken ? 24 : 30,Fade(Pencil,ink));
                    if(slip.stamp!=null) Stamped(r.xMax-18,r.y+13,slip.stamp,-4,21,Stamp);
                    else Write(new Rect(x,r.y+18,inner,28),slip.when,Face.Text,18,Fade(Pencil,.8f*ink),TextAnchor.UpperRight);
                    if(slip.broken) Write(new Rect(x,r.y+54,inner-52,60),slip.paid,Face.Text,19,Fade(Pencil,.95f*ink),TextAnchor.UpperLeft,true);
                    else
                    {
                        string aside=slip.stamp!=null ? slip.when : slip.code;
                        float room=inner-Wide(aside,Face.Text,18)-14,line=inner-56;
                        Write(new Rect(x,r.y+58,room,28),slip.paid,Face.Text,Fits(slip.paid,19,room),Fade(Pencil,.95f*ink));
                        Write(new Rect(x,r.y+59,inner,26),aside,Face.Text,18,Fade(Pencil,.8f*ink),TextAnchor.UpperRight);
                        Fill(new Rect(x,r.y+88,line,3),Fade(Pencil,.22f));
                        Fill(new Rect(x,r.y+88,line*slip.part,3),Fade(Pencil,.85f*ink));
                        Sign(Of(slip.world),new Rect(x-2,r.y+97,22,22),Fade(Pencil,.85f*ink));
                        Write(new Rect(x+27,r.y+94,line-27,28),slip.money,Face.Text,Fits(slip.money,18,line-27),Fade(Pencil,.85f*ink),TextAnchor.MiddleLeft);
                    }
                    float near=Mathf.Max(Lit(id+1),Mathf.Max(lit,mine ? .7f : 0));
                    if(near>0) Sign(Icon.Trash,new Rect(bin.x+7,bin.y+7,24,24),Fade(Color.Lerp(Pencil,Stamp,Lit(id+1)),near));
                }
                else Write(new Rect(r.x+24,r.y+16,r.width-48,36),"Delete this world for good?",Face.Strong,21,Pencil);
            }
            if(asks)
            {
                float half=(r.width-48-14)*.5f;
                if(Button(id+1,new Rect(r.x+24,r.yMax-66,half,46),"Delete",Look.Harm,size:20)) yes=true;
                if(Button(id,new Rect(r.x+38+half,r.yMax-66,half,46),"Keep",size:20)) doomed=0;
                return yes;
            }
            if(drop) { doomed=slip.seed; Cue("paper"); }
            else if(pick) { Select(slip.seed); Cue("paper"); }
            return false;
        }

        // --- a game of somebody else --------------------------------------------------------------------------

        CampaignOnline.Game[] games=Array.Empty<CampaignOnline.Game>();
        readonly List<string> told=new();

        void Join(WorldExplorer session,Rect area)
        {
            float gap=Mathf.Min(64,area.width*.055f),left=(area.width-gap)*.54f,x=area.x,y=area.y;
            Title(area,"JOIN A GAME","If you leave, your things wait for you.",left);
            y+=112;
            Write(new Rect(x,y,left,28),"Your friend's code or address",Face.Text,19,Muted);
            float paste=150;
            string typed=Field(20,new Rect(x,y+32,left-paste-14,58),friend,64,"F45XM-HQ1DH-BCAQ0","friend",friend.Length>0 && !findable,24);
            if(typed!=friend) Friend(typed);
            if(Button(21,new Rect(x+left-paste,y+32,paste,58),"Paste",size:21))
            {
                GUIUtility.keyboardControl=0;
                Friend(GUIUtility.systemCopyBuffer);
            }
            y+=100;
            string word=friend.Length==0 ? "Your friend finds the code on the pause screen." : findable ? "Looks right. You can join." :
                "No code or address looks like this. Check it again.";
            Write(new Rect(x,y,left,28),word,Face.Text,Fits(word,19,left),friend.Length>0 && !findable ? Error : Muted);
            y+=58;
            y+=Perks(x,y,left)+24;
            Rule(x,y,left,.1f);
            y+=20;
            Steps(x,y,left);
            if(Button(24,new Rect(x,area.yMax-66,left,66),"Join",Look.Main,live:findable,size:25)) Launch(session,"join",0,friend,UsualPort);
            Nearby(session,new Rect(x+left+gap,area.y+6,area.width-left-gap,area.height-6));
        }

        void Friend(string text)
        {
            text=(text??"").Replace("\r","").Replace("\n","").Trim();
            if(text.Length>64) text=text.Substring(0,64);
            friend=text;
            findable=text.Length>0 && CampaignOnline.Read(text,UsualPort,out _,out _,out _);
        }

        static readonly string[] steps=
        {
            "You both need the same version of the game.","At home your friend's game appears on the right.",
            "Anywhere else, ask them for their code."
        };
        static void Steps(float x,float y,float wide)
        {
            foreach(string step in steps)
            {
                Round(new Rect(x+4,y+12,6,6),3,Fade(Amber,.8f));
                Write(new Rect(x+26,y,wide-26,30),step,Face.Text,Fits(step,19,wide-26),Muted);
                y+=34;
            }
        }

        void Nearby(WorldExplorer session,Rect area)
        {
            Write(new Rect(area.x,area.y,area.width,44),"Games nearby",Face.Strong,26,Pale);
            float t=Time.realtimeSinceStartup;
            for(int i=0;i<3;i++)
            {
                float beat=Mathf.Clamp01(Mathf.Sin(t*2.4f-i*.7f));
                Round(new Rect(area.x+Wide("Games nearby",Face.Strong,26)+18+i*14,area.y+16,6,6),3,Fade(Amber,.2f+.6f*beat));
            }
            var view=new Rect(area.x-8,area.y+62,area.width+8,area.height-62);
            if(games.Length==0)
            {
                Sign(Icon.Friends,new Rect(area.x,area.y+76,44,44),Fade(Muted,.5f));
                Write(new Rect(area.x+62,area.y+70,area.width-62,90),"Nobody yet. Your friend has to host a game on the same network.",Face.Text,20,Muted,TextAnchor.UpperLeft,true);
            }
            else
            {
                const float tall=88,step=100;
                float y=Open(near,view)+8;
                for(int i=0;i<games.Length;i++,y+=step)
                {
                    var g=games[i];
                    bool open=g.fits && g.players<4;
                    var r=new Rect(view.x+8,y,view.width-30,tall);
                    if(Press(100+Mathf.Min(i,90),r,out float lit,open)) { Cue("ui_click"); Launch(session,"join",0,$"{g.address}:{g.port}",g.port); }
                    if(Event.current.type!=EventType.Repaint) continue;
                    Round(r,12,Color.Lerp(Fade(Slate,open ? .7f : .3f),Fade(Amber,.18f),lit));
                    Outline(r,12,Color.Lerp(Fade(Pale,.09f),Amber,lit*.8f));
                    Sign(Icon.Friends,new Rect(r.x+20,r.y+24,40,40),open ? Color.Lerp(Muted,Amber,lit) : Fade(Muted,.4f));
                    Write(new Rect(r.x+80,r.y+14,r.width-100,34),Short(g.name,Face.Strong,23,r.width-110),Face.Strong,23,open ? Pale : Fade(Muted,.6f));
                    Write(new Rect(r.x+80,r.y+46,r.width-100,30),i<told.Count ? told[i] : "",Face.Text,19,open ? Muted : Fade(Muted,.55f));
                    if(Reached(100+i)) Outline(new Rect(r.x-5,r.y-5,r.width+10,r.height+10),17,Amber,2);
                }
                Shut(near,291,games.Length*step+8);
            }
            // The list grows on a thread of its own. It is taken over here, between two frames, so that a click meets what was drawn.
            if(Event.current.type!=EventType.Repaint || games==CampaignOnline.Nearby) return;
            games=CampaignOnline.Nearby;
            told.Clear();
            foreach(var g in games)
                told.Add(!g.fits ? "Another version of the game" : g.players>=4 ? $"Day {g.day}, full" : $"Day {g.day}, {g.players} of 4 players");
        }

        // --- keys -----------------------------------------------------------------------------------------------

        static void Keys(Rect area)
        {
            Title(area,"CONTROLS",null,0);
            float y=area.y+96;
            y+=CampaignMenu.Settings.Keys(new Rect(area.x,y,area.width,area.height))+34;
            Rule(area.x,y,area.width,.1f);
            y+=26;
            Para(area.x,y,Mathf.Min(area.width,860),"By day, fetch the heavy things with the cart, mend them at the bench and sell them to the buyer while his van is there. "+
                "By night the wolf comes for what is still in the cabin, so keep the fence alive and stand at the gate with your flashlight. "+
                visits,Face.Text,21,Muted);
        }

        // --- while the forest grows ------------------------------------------------------------------------------

        // Days, sums and amounts come from the rules, so that a change there does not make a liar of the menu.
        static readonly string visits=Visits();
        static string Visits()
        {
            string days="";
            for(int d=1;d<=CampaignRules.LastMorning;d++)
                if(CampaignRules.IsVisit(d)) days+=(days.Length==0 ? "" : d==CampaignRules.LastMorning ? " and " : ", ")+d;
            return $"The collector comes at dawn on days {days}.";
        }

        static readonly string[] hints=
        {
            // the first evening
            "A place that was searched stays empty. The real money is far away, heavy and broken.",
            visits+" Each time he takes only what is due, and the rest waits for his next visit.",
            "The fence holds the wolf off as long as there is fuel, and every touch costs some. When a gate is torn, mend it before it comes back.",
            "Shine your flashlight in the wolf's eyes when it touches the wire. Twice, and it has to look for another gate.",
            "The wolf takes the best thing you have, and first of all what stands outside. Bring it in, or sell it before dark.",
            // and everything else
            "Miss one payment and the collector takes the generator until the next dawn. Miss another and he takes everything.",
            $"As long as you bleed, the wolf can smell you. A brew of {CampaignRules.MushroomsPerBrew} forest mushrooms, a medkit or a ration in the Village stops it.",
            "Scrap, old tools and coils are worth more as spare parts than as money. Take them apart at the bench.",
            $"The sawmill pays {Money(CampaignRules.SawPay)} once a night, {Money(CampaignRules.SawPart)} at a time. The saw jams once, so somebody has to stay, and the whole forest hears it.",
            "Every morning the radio offers a job for parts or fuel. Nobody has to do it. It ends at the next dawn.",
            "The safe in the cabin was Stepan's. Its four digits are pencilled on the notes at the Lookout, the Camp, the Shelter and the Woodshed.",
            "A bear trap holds the wolf for a few seconds, and you as well. Rusty ones lie in the grass near the Den and the Village.",
            "Ring the bell in the Village after dark, and the wolf comes to it from anywhere. Don't wait for it there.",
            "The map in the cabin shows how many heavy pieces are left at every place. What is far away is worth more.",
            "After dark you can listen in at the radio mast. Then all of you see where the wolf is.",
            "What you buy for the cabin stays there. The collector still wants all of his money.",
            "The swamp relic whispers, and the wolf comes for whoever carries it. Throw it far away from you, and it goes there instead.",
            "Blind the wolf with a flare, then use the shock spear. Without the flare it barely feels it.",
            "Walk past the crows, never run. The wolf hears them take off from far away.",
            "A light in the night that never sways is not your friend's flashlight.",
            "By day the wolf sleeps under the ravens. From day 3 on that is where the most is left to fetch. Crouch there, and don't run."
        };
        int hint;
        float bar,hintAge;

        void Loading(WorldExplorer session,string message,bool failed)
        {
            // The line ends before the fence of the cabin.
            float x=132,wide=Mathf.Min(900,W*.5f-140),y;
            Glow(x+380,H-300,980,460,new Color(0,0,0,.5f));
            if(failed)
            {
                y=H-430;
                Write(new Rect(x,y,wide,70),"NO WAY IN",Face.Title,48,Pale);
                Write(new Rect(x,y+86,wide,130),message,Face.Text,24,Error,TextAnchor.UpperLeft,true);
                var e=Event.current;
                if(Button(1,new Rect(x,H-190,330,64),"Back to menu",Look.Main,Icon.Back) || (e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape))
                    session.ReturnToMenu();
                return;
            }
            if(Event.current.type!=EventType.Repaint) return;
            Count(message);
            // While nobody answers there may be advice instead of a step. Steps are a word or two, advice is a sentence.
            bool advice=part<0 && message.Length>40;
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            hintAge+=dt;
            if(hintAge>8) { hintAge=0; hint=(hint+1)%hints.Length; }
            float seen=Ease(hintAge/.7f)*Ease((8-hintAge)/.6f);
            if(advice) Write(new Rect(x,H-420,wide,190),message,Face.Text,30,Error,TextAnchor.LowerLeft,true);
            else Write(new Rect(x,H-420,wide,190),hints[hint],Face.Text,34,Fade(Pale,seen),TextAnchor.LowerLeft,true);
            // The wolf's lesson is the last quarter of the way. A guest has none.
            float goal=joins || part<0 ? part : part*.75f+.24f*session.Learned;
            bar=part<0 ? bar : Mathf.Lerp(bar,Mathf.Max(bar,goal),1-Mathf.Exp(-5*dt));
            y=H-168;
            var line=new Rect(x,y,wide,4);
            Round(line,2,Fade(Pale,.14f));
            if(part>=0) Round(new Rect(x,y,Mathf.Max(4,wide*bar),4),2,Amber);
            else
            {
                float at=Mathf.PingPong(Time.realtimeSinceStartup*.4f,1);
                Round(new Rect(x+(wide-160)*Ease(at),y,160,4),2,Amber);
            }
            Glow(part>=0 ? x+wide*bar : -100,y+2,46,30,Fade(Amber,.45f));
            float key=Wide("Back to menu",Face.Text,19)+86;
            Write(new Rect(x,y+20,wide-key-20,64),Doing,Face.Text,21,Muted,TextAnchor.UpperLeft,true);
            Hint(x+wide-key,y+36,"F10","Back to menu");
        }

        // The world counts twice while it is made: its tiles, and then what stands on them. Only the numbers are read here,
        // whatever words stand around them.
        bool joins;
        int round,step;
        float part;
        string heard;

        void Count(string message)
        {
            if(ReferenceEquals(message,heard)) return;
            heard=message;
            if(Numbers(message,out int i,out int n))
            {
                if(i<step) round=1;
                step=i;
                part=round==0 ? .06f+.76f*(i-1)/n : .84f+.13f*(i-1)/n;
            }
            else part=step==0 ? joins ? -1 : .02f : round==0 ? .83f : .98f;
        }

        static bool Numbers(string text,out int i,out int n)
        {
            i=n=0;
            int slash=text.LastIndexOf('/'),a=slash,b=slash+1;
            if(slash<0) return false;
            while(a>0 && char.IsDigit(text[a-1])) a--;
            while(b<text.Length && char.IsDigit(text[b])) b++;
            return int.TryParse(text.Substring(a,slash-a),out i) && int.TryParse(text.Substring(slash+1,b-slash-1),out n) && n>0;
        }

        string Doing => part<0 ? "Knocking at your friend's door" : part<.06f ? "Unfolding the map" : part<.83f ? "Growing the forest" :
            part<.84f ? "Putting up the cabins" : part<.98f ? "Checking every tree" : heard.Length>40 ? heard : "One last look around";

        // --- wind outside ----------------------------------------------------------------------------------------

        // There is no player yet and so no ears. They go away again before his own appear.
        AudioSource wind;
        void Air(WorldExplorer session,bool busy)
        {
            if(Event.current.type!=EventType.Repaint) return;
            if(busy)
            {
                if(!wind) return;
                float left=1-(Time.realtimeSinceStartup-launched)/.7f;
                wind.volume=.3f*Mathf.Clamp01(left);
                if(left>0) return;
                if(Voice && Voice.gameObject==wind.gameObject) Voice=null;
                UnityEngine.Object.Destroy(wind.gameObject);
                wind=null;
                return;
            }
            if(!wind)
            {
                var go=new GameObject("Lobby sound");
                go.transform.SetParent(session.transform,false);
                go.AddComponent<AudioListener>();
                Voice=go.AddComponent<AudioSource>();
                Voice.playOnAwake=false;
                Voice.spatialBlend=0;
                wind=go.AddComponent<AudioSource>();
                wind.playOnAwake=false;
                wind.spatialBlend=0;
                wind.loop=true;
                wind.volume=0;
                wind.clip=CampaignKit.Clip("night");
                if(wind.clip) wind.Play();
            }
            wind.volume=Mathf.MoveTowards(wind.volume,.3f,Time.unscaledDeltaTime*.12f);
        }
    }
}
