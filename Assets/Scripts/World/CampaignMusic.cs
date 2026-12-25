using UnityEngine;
using UnityEngine.SceneManagement;

namespace DebtHunt.World
{
    // The score. It lives outside the scene, so the piece from the menu can end while the forest is still being built.
    // Most of the time nothing plays: the forest is enough, and music only says what the player already fears.
    internal sealed class CampaignMusic : MonoBehaviour
    {
        static CampaignMusic active;
        CampaignState state;
        bool lobby;
        float age;

        sealed class Track
        {
            internal AudioSource source,over;
            internal float now,gain,rise,fall,grip,again;
            internal bool fromStart;
        }
        Track menu,dread,chase,siege,last;
        AudioSource piece,sting,finale;
        float pieceLevel,finaleLevel,duck=1,ducked,dim=1,music=.8f,asked;

        // --- life ---------------------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Wake()
        {
            SceneManager.sceneLoaded-=Opened;
            SceneManager.sceneLoaded+=Opened;
            Come();
        }

        static void Opened(Scene scene,LoadSceneMode mode) => Come();

        // Only the campaign has a score. The scene is asked once, when it opens.
        static void Come()
        {
            bool here=FindFirstObjectByType<WorldExplorer>();
            if(!active && here)
            {
                var go=new GameObject("Music");
                DontDestroyOnLoad(go);
                active=go.AddComponent<CampaignMusic>();
            }
            if(!active) return;
            active.lobby=here;
            active.age=0;
        }

        internal static void Enter(CampaignState campaign)
        {
            if(!active) Come();
            if(!active) return;
            active.Forget();
            active.state=campaign;
            active.age=0;
            active.known=false;
            campaign.LevelChanged+=active.Felt;
        }

        internal static void Leave()
        {
            if(active) active.Forget();
        }

        void Forget()
        {
            if(state) state.LevelChanged-=Felt;
            state=null;
            bite=null;
            bitten=0;
            tense=pressed=0;
        }

        void Awake()
        {
            menu=Line("menu",.85f,3.5f,6,true);
            dread=Line("dread",.8f,5,9,false);
            chase=Line("chase",.75f,.2f,.5f,true);
            chase.over=Line("chase_near",0,0,0,true).source;
            siege=Line("siege",.75f,3,8,true);
            last=Line("last_hunt",.8f,2,8,true);
            piece=Source();
            sting=Source();
            finale=Source();
        }

        AudioSource Source()
        {
            var s=gameObject.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.spatialBlend=0;
            s.bypassReverbZones=true;
            s.priority=0;
            return s;
        }

        // What hunts begins on its first drum. What lurks goes on from where it was.
        Track Line(string cue,float gain,float rise,float fall,bool fromStart)
        {
            var t=new Track {source=Source(),gain=gain,rise=rise,fall=fall,fromStart=fromStart};
            t.source.clip=CampaignKit.Clip(cue);
            t.source.loop=true;
            return t;
        }

        // --- what happens ---------------------------------------------------------------------------

        bool known,dark;
        int day;
        GameManager.RunState run;
        CampaignState.Call call;
        string bite;
        float bitten,rest,tense,pressed;

        // The clock and the state are compared and not listened to: a client raises the morning twice,
        // and a save that is read back raises the day and the night of it while nobody is there yet.
        void Watch()
        {
            bool night=state.Clock.IsNight,first=!known || age<3;
            int today=state.Clock.CurrentDay;
            var now=state.Game.CurrentRunState;
            var visit=state.Collector;
            if(first && !known) rest=Random.Range(18f,30f);
            known=true;
            if(now!=run || first)
            {
                string end=Ending(now);
                if(end!=null && (now!=run || !finale.isPlaying) && Fire(finale,end)) finaleLevel=1;
                if(now==GameManager.RunState.EndlessHunt) pressed=70;
            }
            if(!first && Ending(now)==null && now!=GameManager.RunState.EndlessHunt)
            {
                if(night && !dark)
                {
                    Sting("stinger_dusk");
                    rest=Random.Range(70f,150f);
                    if(CampaignRules.Rule(today)==NightRule.Siege) pressed=45;
                }
                else if(!night && (dark || today!=day))
                {
                    Sting("stinger_dawn");
                    rest=Random.Range(45f,110f);
                }
                else if(visit==CampaignState.Call.Arriving && call!=visit) Sting("stinger_visit");
            }
            run=now;
            call=visit;
            dark=night;
            day=today;
        }

        static string Ending(GameManager.RunState run) => run switch
        {
            GameManager.RunState.Extracted => "ending_good",
            GameManager.RunState.CompleteVictory => "ending_wolf",
            GameManager.RunState.Escaped => "ending_truck",
            GameManager.RunState.Defeated => "ending_bad",
            _ => null
        };

        // My own bite. The name of it is made once.
        void Felt(string id,float value)
        {
            if(id.Length<5 || id[0]!='b' || id[4]!='/') return;
            if(bite==null && PlayerHealth.LocalPlayer) bite=CampaignState.BiteId(PlayerHealth.LocalPlayer);
            if(id!=bite) return;
            if(value>bitten && age>3) Sting("stinger_bite");
            bitten=value;
        }

        bool Fire(AudioSource source,string cue)
        {
            var clip=CampaignKit.Clip(cue);
            if(!clip) return false;
            source.Stop();
            source.clip=clip;
            source.Play();
            return true;
        }

        void Sting(string cue)
        {
            sting.volume=.85f*music;
            if(Fire(sting,cue)) ducked=sting.clip.length*.55f;
        }

        // --- every frame ----------------------------------------------------------------------------

        void Update()
        {
            if(AudioListener.pause) return;
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            if((asked-=dt)<0) { asked=.1f; music=CampaignProfile.Music; }
            age+=dt;
            bool game=state && state.Clock && state.Game,over=false;
            float d=0,c=0,s=0,l=0,g=0;
            if(game)
            {
                Watch();
                over=Ending(run)!=null;
                var ears=CampaignSound.Active;
                if(ears && !over)
                {
                    float near=ears.Near,hunted=ears.Hunted,close=Mathf.InverseLerp(95,20,near);
                    bool hunt=run==GameManager.RunState.EndlessHunt,siegeNight=dark && CampaignRules.Rule(day)==NightRule.Siege;
                    // Held for a while, or a wolf that walks along the edge would switch the music on and off.
                    tense=near<58 ? 12 : near>78 ? tense-dt : tense;
                    pressed=near<70 ? Mathf.Max(pressed,18) : pressed-dt;
                    if(hunt) l=pressed>0 ? Mathf.Max(.55f+.25f*close,hunted) : 0;
                    else
                    {
                        c=hunted;
                        g=Mathf.InverseLerp(28,9,near);
                        if(siegeNight) s=pressed>0 ? (.5f+.5f*close)*(1-hunted) : 0;
                        else d=tense>0 ? (.3f+.7f*close)*(1-hunted) : 0;
                    }
                    Rest(dt,tense<=0 && hunted<=0 && !hunt && !siegeNight && call==CampaignState.Call.None && ears.Storm<.5f);
                }
                else Rest(dt,false);
            }
            else Rest(dt,false);

            bool dead=game && !over && PlayerHealth.LocalPlayer && PlayerHealth.LocalPlayer.IsDead;
            dim=Mathf.MoveTowards(dim,dead ? .45f : 1,dt/2);
            ducked-=dt;
            duck=Mathf.MoveTowards(duck,ducked>0 && sting.isPlaying ? .4f : 1,dt/(ducked>0 ? .25f : 2.5f));
            float bus=music*duck*dim;
            Run(menu,!state && lobby && age>.6f ? 1 : 0,dt,bus);
            Run(dread,d,dt,bus);
            Run(chase,c,dt,bus);
            Grip(chase,g,dt,bus);
            Run(siege,s,dt,bus);
            Run(last,l,dt,bus);
            if(sting.isPlaying) sting.volume=.85f*music;
            if(piece.isPlaying) piece.volume=.6f*pieceLevel*bus;
            if(!finale.isPlaying) return;
            if(!over) finaleLevel=Mathf.MoveTowards(finaleLevel,0,dt/3);
            finale.volume=.95f*finaleLevel*music;
            if(finaleLevel<=0) finale.Stop();
        }

        // A few notes, and then for minutes nothing.
        void Rest(float dt,bool calm)
        {
            if(piece.isPlaying)
            {
                pieceLevel=Mathf.MoveTowards(pieceLevel,calm ? 1 : 0,dt/2.5f);
                if(pieceLevel<=0) piece.Stop();
                return;
            }
            if((rest-=dt)>0 || !calm || sting.isPlaying) return;
            rest=Random.Range(200f,400f);
            if(Fire(piece,dark ? "music_night" : "music_day")) pieceLevel=1;
        }

        static void Run(Track t,float want,float dt,float bus)
        {
            t.now=Mathf.MoveTowards(t.now,want,dt/(want>t.now ? t.rise : t.fall));
            bool heard=t.now>.001f && t.source.clip;
            if(!heard)
            {
                if(t.source.isPlaying) t.source.Pause();
                return;
            }
            if(!t.source.isPlaying && t.over && t.over.clip) Together(t);
            else if(!t.source.isPlaying && t.source.clip.loadState!=AudioDataLoadState.Loading)
            {
                if(t.fromStart && t.source.time>0) t.source.time=0;
                t.source.Play();
            }
            // Equal power, so two of them that cross do not leave a hole.
            t.source.volume=Mathf.Sin(t.now*Mathf.PI*.5f)*t.gain*bus;
        }

        // The chase has a second layer on the same bars. Both begin on one sample, which only the clock of the sound card can promise.
        static void Together(Track t)
        {
            if(Time.unscaledTime<t.again || t.source.clip.loadState==AudioDataLoadState.Loading || t.over.clip.loadState==AudioDataLoadState.Loading) return;
            t.again=Time.unscaledTime+.5f;
            double at=AudioSettings.dspTime+.05;
            t.source.Stop();
            t.over.Stop();
            t.source.PlayScheduled(at);
            t.over.PlayScheduled(at);
        }

        // It is heard as he closes in: strings, voices and more drums from 28 m, all of it at 9.
        static void Grip(Track t,float want,float dt,float bus)
        {
            t.grip=Mathf.MoveTowards(t.grip,want,dt/(want>t.grip ? .8f : 2.5f));
            if(t.now<=.001f)
            {
                t.grip=0;
                if(t.over.isPlaying) t.over.Stop();
                return;
            }
            t.over.volume=Mathf.Sin(t.now*Mathf.PI*.5f)*Mathf.Sin(t.grip*Mathf.PI*.5f)*.6f*bus;
        }
    }
}
