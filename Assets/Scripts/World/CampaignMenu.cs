using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Run=GameManager.RunState;

namespace DebtHunt.World
{
    // All pages of a running campaign. This part decides which page is on top and what the world does meanwhile,
    // the other parts draw. OnGUI returns at once while nothing is open.
    public sealed partial class CampaignMenu : MonoBehaviour
    {
        public enum Page { None, Pause, Settings, Shop, Board, Journal, Note, Decision, Ending, Doorpost }

        static CampaignMenu active;
        WorldExplorer session;
        CampaignState state;
        PlayerController player;
        PlayerHealth health;
        PlayerInventory inventory;
        AudioSource voice;
        Page page,back,standing;
        int changed=-1,closed=-1;
        float came,since,nextLook;
        bool stopped,leaving,guest,asked,granted,hunted;
        Run known;
        CampaignState.Card card;

        // Still true in the frame that closes a page: the same press must not open a door behind it.
        public static bool Open => active && (active.page!=Page.None || active.closed==Time.frameCount);
        static bool Networked => NetworkServer.active || NetworkClient.active;

        internal static void Build(WorldExplorer session,CampaignState state,PlayerController player)
        {
            if(!session || !state || !player) return;
            if(active) DestroyImmediate(active);
            var menu=active=session.gameObject.AddComponent<CampaignMenu>();
            menu.useGUILayout=false;
            menu.session=session;
            menu.state=state;
            menu.player=player;
            menu.health=player.GetComponent<PlayerHealth>();
            menu.inventory=player.GetComponent<PlayerInventory>();
            menu.guest=!state.Owner;
            menu.known=state.Game.CurrentRunState;
            menu.since=Time.unscaledTime;
            // The world may stand still and be silent. The menu keeps a voice of its own.
            var go=new GameObject("Menu sound");
            go.transform.SetParent(session.transform,false);
            menu.voice=go.AddComponent<AudioSource>();
            menu.voice.playOnAwake=false;
            menu.voice.spatialBlend=0;
            menu.voice.ignoreListenerPause=true;
            Voice=menu.voice;
            CampaignProfile.Fresh.Clear();
            CampaignSkin.Prepare();
            menu.Remember();
            try { menu.Survey(); }
            catch(Exception e) { Debug.LogException(e); } // A cabin without a map is still a cabin.
        }

        void OnDestroy()
        {
            Stop(false);
            if(page==Page.Settings) Settings.Close();
            if(Voice==voice) Voice=null;
            foreach(var t in new[]{inkMap,waterMap,loop,hatch}) if(t) Destroy(t);
            if(active!=this) return;
            active=null;
            if(guest && !asked) CampaignLobby.Notice="The connection to your friend is lost. You can join again, your things are still there.";
        }

        // --- doors to the pages -----------------------------------------------------------------

        internal static void Show(Page to)
        {
            if(!active) return;
            if(to==Page.None) Close();
            else if(active.Ready) active.Go(to,Page.None,to is Page.Shop or Page.Board or Page.Doorpost ? "ui_open" : null);
        }

        internal static void Read(int note)
        {
            if(!active || note<0 || note>=CampaignNotes.All.Length || !active.Ready) return;
            CampaignProfile.NoteRead(note);
            active.note=note;
            active.Go(Page.Note,Page.None,"paper");
        }

        internal static void Close()
        {
            if(active && active.page!=active.standing) active.Go(active.standing,Page.None,"ui_close");
        }

        // Nobody reads while he hangs on a ladder.
        bool Ready => session.Playing && !(state.Scenery && state.Scenery.Climbing);

        void Go(Page to,Page from=Page.None,string cue=null)
        {
            if(page==Page.Settings && to!=page) Settings.Close();
            bool fresh=page!=to;
            page=to;
            back=from;
            changed=Time.frameCount;
            if(to==Page.None) closed=Time.frameCount;
            if(fresh) { came=0; leaving=false; }
            if(cue!=null) Cue(cue);
            Hold();
            if(!fresh) return;
            switch(to)
            {
                case Page.Settings: Settings.Open(); break;
                case Page.Pause: house=session.Port!=0 ? CampaignOnline.House : null; copied=-9; break;
                case Page.Shop: order=-1; stood=player.transform.position; break;
                case Page.Decision: picked=0; break;
                case Page.Ending: Opened=Time.realtimeSinceStartup; break;
            }
            if(to!=Page.None) Learn(true);
        }

        // One step back, as Esc and the button in the corner do it.
        void Back()
        {
            if(leaving) { leaving=false; Cue("ui_close"); }
            else if(page is Page.Decision or Page.Ending) Go(Page.Pause,Page.None,"ui_open");
            else Go(back!=Page.None ? back : standing,Page.None,"ui_close");
        }

        // Mouse, hands and time belong to the page as long as it is there.
        void Hold()
        {
            bool covers=page!=Page.None;
            if(player) player.SetCursorLocked(!covers);
            if(inventory) inventory.SetInputEnabled(!covers && health && !health.IsDead);
            Stop(covers && !Networked && (page==Page.Pause || back==Page.Pause));
        }

        void Stop(bool on)
        {
            if(stopped==on) return;
            stopped=on;
            Time.timeScale=on ? 0 : 1;
            AudioListener.pause=on;
        }

        void Leave()
        {
            asked=true;
            Stop(false);
            CampaignProfile.Save();
            session.ReturnToMenu();
        }

        // --- every frame ------------------------------------------------------------------------

        float tabbed=-9;
        void Update()
        {
            if(!state || !state.Game || !state.Clock || !player) return;
            if(Input.GetKeyDown(KeyCode.F10)) asked=true;
            Follow();
            if(page==Page.None)
            {
                if(Time.unscaledTime>=nextLook) { nextLook=Time.unscaledTime+1; Wander(); }
                if(changed==Time.frameCount || !Ready) return;
                if(standing!=Page.None) Go(standing,Page.None,"ui_open");
                else if(Input.GetKeyDown(KeyCode.Escape)) Go(Page.Pause,Page.None,"ui_open");
                // A tap opens the journal. Whoever holds the key looks at the overview of the HUD.
                else if(Input.GetKeyDown(KeyCode.Tab)) tabbed=Time.unscaledTime;
                else if(Input.GetKeyUp(KeyCode.Tab) && Time.unscaledTime<tabbed+.25f) { tabbed=-9; Go(Page.Journal,Page.None,"paper"); }
                return;
            }
            // Dawn may lift the player from the ground and hand him his mouse back while he reads.
            if(Cursor.lockState!=CursorLockMode.None) player.SetCursorLocked(false);
            inventory.SetInputEnabled(false);
            came=Mathf.MoveTowards(came,1,Time.unscaledDeltaTime*(page is Page.Decision or Page.Ending ? .8f : 6));
            Learn(false);
            if(changed==Time.frameCount) return;
            bool thing=page is Page.Shop or Page.Board or Page.Note or Page.Doorpost;
            if(thing && (health.IsDead || standing!=Page.None)) { Close(); return; }
            var at=player.transform.position;
            if(page==Page.Shop && state.Scenery.Radio && (at-stood).sqrMagnitude>1 &&
                (state.Scenery.Radio.position-at).sqrMagnitude>25) { Close(); return; }
            if(Input.GetKeyDown(KeyCode.Escape)) { Back(); return; }
            if(thing && Input.GetKeyDown(KeyCode.E)) { Close(); return; }
            if(Input.GetKeyDown(KeyCode.Tab))
            {
                if(page==Page.Journal) Back();
                else Go(Page.Journal,page==Page.Pause || back==Page.Pause ? Page.Pause : Page.None,"paper");
                return;
            }
            if(page!=Page.Shop) return;
            Dialled();
        }

        static bool Over(Run run) => run is Run.Extracted or Run.CompleteVictory or Run.Defeated or Run.Escaped;

        // The state and the card of the end travel separately and may arrive in any order.
        void Follow()
        {
            var run=state.Game.CurrentRunState;
            if(run!=known)
            {
                known=run;
                since=Time.unscaledTime;
            }
            hunted|=run==Run.EndlessHunt;
            float age=Time.unscaledTime-since;
            var was=standing;
            standing=run==Run.DebtPaidDecision && age>1.6f ? Page.Decision : Page.None;
            if(Over(run))
            {
                card??=state.Summary;
                if(!granted && (card!=null || age>8))
                {
                    granted=true;
                    Reward(run);
                }
                // Who has just chosen to go home knows what comes. Whoever has lost still sees what has happened to him.
                if(granted && age>(run==Run.Extracted ? 1.2f : 4)) standing=Page.Ending;
            }
            if(was!=standing && page==was && was!=Page.None) Go(standing);
        }

        bool Perished => card!=null && card.why=="dead";
        bool Hunted => card!=null ? card.why=="hunt" : hunted;

        void Reward(Run run)
        {
            var perk=run switch
            {
                Run.Extracted => Perk.QuietBoots, Run.Escaped => Perk.SpareCanister, Run.CompleteVictory => Perk.WolfFur,
                Run.Defeated when !Hunted && !Perished => Perk.FirstAid, _ => Perk.None
            };
            if(perk!=Perk.None) CampaignProfile.Unlock(perk);
            // A world that an older edition has saved can be played to its end, but it is no campaign of this one.
            if(state.Birth==0 || CampaignState.Sandbox) return;
            // Whoever drops out on the last page and comes back sees it a second time. That is still one campaign, and one win.
            bool again=state.Grid.seed==wonSeed && Time.realtimeSinceStartup-wonAt<=600 && state.Birth==wonBirth;
            if(!again) again=!CampaignProfile.Record(state.RunOf(player,run));
            if(again) return;
            CampaignProfile.Played++;
            if(run!=Run.Defeated)
            {
                CampaignProfile.Wins++;
                trusted=CampaignRules.Points(state.Signed);
            }
            wonBirth=state.Birth;
            wonSeed=state.Grid.seed;
            wonAt=Time.realtimeSinceStartup;
        }

        int trusted;                        // points this campaign has just earned
        static int wonSeed,wonBirth;
        static float wonAt=-1e6f;

        // --- what this player knows ---------------------------------------------------------------

        // Places he has been to, for the pencil marks on the map. A few campaigns back is far enough.
        const string SeenKey="DebtHunt.Seen";
        int seen;

        void Remember()
        {
            string mine=state.Grid.seed+":";
            foreach(string one in PlayerPrefs.GetString(SeenKey,"").Split(';'))
                if(one.StartsWith(mine,StringComparison.Ordinal)) int.TryParse(one.Substring(mine.Length),out seen);
            // The same code begun once more is a new forest for its marks.
            if(state.Clock.CurrentDay==1 && !state.Clock.IsNight && state.Clock.PhaseProgress<.02f) seen=1;
        }

        void Wander()
        {
            var places=state.Grid.locations;
            int before=seen;
            var at=player.transform.position;
            for(int i=0;i<places.Length && i<31;i++)
            {
                float reach=places[i].radius+7;
                if((places[i].transform.position-at).sqrMagnitude<reach*reach) seen|=1<<i;
            }
            if(seen==before) return;
            string mine=state.Grid.seed+":";
            var all=new List<string> {mine+seen};
            foreach(string one in PlayerPrefs.GetString(SeenKey,"").Split(';'))
                if(one.Length>0 && !one.StartsWith(mine,StringComparison.Ordinal) && all.Count<12) all.Add(one);
            PlayerPrefs.SetString(SeenKey,string.Join(";",all));
        }

        // --- drawing ----------------------------------------------------------------------------

        void OnGUI()
        {
            if(page==Page.None || !state || !state.Game) return;
            GUI.depth=-10;
            if(!Begin((int)page)) return;
            TabWalks=false;
            Alpha=Ease(came);
            switch(page)
            {
                case Page.Pause: Pause(); break;
                case Page.Settings: Options(); break;
                case Page.Shop: Shop(); break;
                case Page.Board: Board(); break;
                case Page.Journal: Journal(); break;
                case Page.Note: Letter(); break;
                case Page.Decision: Crossroads(); break;
                case Page.Ending: Ending(); break;
                case Page.Doorpost: Doorpost(); break;
            }
            End();
        }

        static void Dim(float strength)
        {
            Fill(new Rect(0,0,W,H),new Color(.012f,.027f,.031f,strength));
            Vignette(.55f);
        }

        static string Money(int sum) => CampaignLobby.Money(sum);
    }
}
