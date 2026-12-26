using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Ears of the local player: named cues and machines. The other parts of this class: Forest, Steps. Music is CampaignMusic.
    public sealed partial class CampaignSound : MonoBehaviour
    {
        internal static CampaignSound Active { get; private set; }
        CampaignState state;
        AudioSource ui;
        float indoors,born,shuffle,master=1;
        internal float Storm;
        internal static float Volume=1;
        internal float Indoors => indoors;
        internal CampaignState State => state;

        internal void Setup(CampaignState campaign)
        {
            Active=this;
            state=campaign;
            born=Time.unscaledTime;
            if(!GameAudioLibrary.Instance) Library();
            ui=Flat("Interface");
            ui.ignoreListenerPause=true;
            Beds();
            NoiseSystem.OnNoiseEmitted+=Step;
            CampaignMusic.Enter(state);
        }

        void OnDestroy()
        {
            NoiseSystem.OnNoiseEmitted-=Step;
            if(Active!=this) return;
            Active=null;
            CampaignMusic.Leave();
        }

        // The brother's scripts ask this library for their clips. Steps stay empty: they are played here by surface.
        GameAudioLibrary library;
        void Library()
        {
            library=new GameObject("Audio library").AddComponent<GameAudioLibrary>();
            library.transform.SetParent(transform,false);
            library.flashlightClickClip=CampaignKit.Clip("click");
            library.generatorHumLoopClip=CampaignKit.Clip("generator");
            library.fenceCrackleLoopClip=CampaignKit.Clip("crackle");
            library.flareHissClip=CampaignKit.Clip("flare");
            library.defibZapClip=CampaignKit.Clip("defib");
            library.werewolfGrowlClip=CampaignKit.Clip("growl_wolf");
            library.werewolfRoarClip=CampaignKit.Clip("roar");
            library.werewolfStepClip=CampaignKit.Clip("step_wolf");
            library.werewolfStunClip=CampaignKit.Clip("stun");
            Shuffle();
        }

        // He asks for one clip and always gets the same. So the clip behind the name changes now and then.
        void Shuffle()
        {
            library.breathTiredClip=CampaignKit.Clip("breath");
            library.playerHurtClip=CampaignKit.Clip("hurt");
            library.pickupLootClip=CampaignKit.Clip("pickup");
            library.pickupForageClip=CampaignKit.Clip("forage");
            library.sellCoinsClip=CampaignKit.Clip("coins");
            library.electroSpearShotClip=CampaignKit.Clip("spear");
        }

        AudioSource Flat(string label)
        {
            var go=new GameObject(label);
            go.transform.SetParent(transform,false);
            var s=go.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.spatialBlend=0;
            s.bypassReverbZones=true;
            s.priority=20;
            return s;
        }

        internal static void Ui(string cue,float volume=.6f)
        {
            var clip=Active ? Active.Take(cue) : null;
            if(clip) Active.ui.PlayOneShot(clip,volume);
        }

        // One shot in space. Far things are heard dull and late, as in a real forest.
        internal static void At(string cue,Vector3 position,float volume,float range)
        {
            if(!Active) return;
            if(cue=="thunder") Active.thundered=Time.time;
            var clip=Active.Take(cue);
            if(clip) Active.Play(cue,clip,position,volume,range);
        }

        static readonly string[] quiet={"Loot_SwampArtifact","Loot_Boots","Loot_Antlers","Loot_Violin","Loot_Glasses","Loot_Camera","Loot_Watch","Loot_Radio"};

        // A thing that comes down. Iron clanks, the rest only thumps.
        internal static void Thud(string what,Vector3 at,float loud)
        {
            if(Weighty(what,at)) return;
            bool iron=what.StartsWith("Loot_") ? !System.Array.Exists(quiet,q=>what.StartsWith(q)) : what.StartsWith("Axe") || what.StartsWith("Canister");
            if(iron) At("prop",at,loud>0 ? .9f : .2f,loud>0 ? 48 : 14);
            else At("step_dirt",at,.55f,14);
        }

        // Never the same take twice in a row.
        readonly Dictionary<string,int> takes=new();
        AudioClip Take(string cue)
        {
            var clips=CampaignKit.Clips(cue);
            if(clips.Length<2) return CampaignKit.Clip(cue);
            takes.TryGetValue(cue,out int i);
            takes[cue]=i=(i+Random.Range(1,clips.Length))%clips.Length;
            return clips[i];
        }

        // --- voices -------------------------------------------------------------------------------

        // What must be heard and what may be lost in a crowd. Everything that is not here is 1.
        static readonly Dictionary<string,int> rank=new()
        {
            ["howl"]=4,["roar"]=4,["snarl"]=4,["wolf_death"]=4,["stun"]=4,["growl"]=3,["horn"]=3,["door_hit"]=3,["door_break"]=3,["zap"]=3,
            ["defib"]=3,["engine_start"]=3,["wolf_sniff"]=2,["thunder"]=2,["radio"]=2,["whisper"]=2,["container"]=2,["generator_start"]=2,
            ["generator_stop"]=2,
            ["wire_touch"]=4,["surge_blow"]=4,["post_snap"]=4,["line_bitten"]=3,["claws_wall"]=3,["door_lean"]=2,["drag"]=3,["crows"]=3,["trap_snap"]=4,
            ["bell"]=4,["stalk"]=3,["whistle"]=3,["tins"]=3,["scratch"]=3,["choke"]=3,["radio_voice"]=3,["listen"]=3,
            ["trap_rattle"]=2,["safe_open"]=2,["saw_jam"]=2,["saw_free"]=2,["ravens_up"]=2,["bench_miss"]=3,["bench_crack"]=4,["bench_creak"]=2,["relic_far"]=3,["relic_take"]=3,["relic_dust"]=2,["find_rare"]=2,["hare_thump"]=2,["bird"]=0,["branch"]=0,["distant"]=0,["crackle_short"]=0,["crackle"]=0
        };
        // The recordings of these carry the echo of the forest already.
        static readonly HashSet<string> echoes=new() {"howl","horn","thunder","distant","bird","caw","crows","wolf_death","bell","whistle","tins","ravens_up","relic_far","rangers"};

        sealed class Voice
        {
            internal AudioSource source;
            internal AudioLowPassFilter filter;
            internal string cue;
            internal int rank;
            // In game time, because a pause stops the sound too.
            internal double born,until;
            // Who carries it along, and whether his next sound has taken his breath.
            internal Transform body;
            internal bool cut;
        }
        readonly Voice[] voices=new Voice[28];

        Voice Free(string cue,int need)
        {
            double now=Time.timeAsDouble;
            Voice free=null,weak=null;
            int twins=0;
            for(int i=0;i<voices.Length;i++)
            {
                var v=voices[i];
                if(v==null)
                {
                    if(free==null) free=voices[i]=Born();
                    break;
                }
                if(v.until<=now) { free??=v; continue; }
                // Two parts of the game may announce the same roar. One is enough.
                if(v.cue==cue && need==4 && now-v.born<.5) return null;
                if(v.cue==cue) twins++;
                if(v.rank<need && (weak==null || v.rank<weak.rank || v.rank==weak.rank && v.until<weak.until)) weak=v;
            }
            // Ten sparks at once are one spark, only louder.
            return twins>=4 && need<4 ? null : free ?? weak;
        }

        Voice Born()
        {
            var go=new GameObject("Voice");
            go.transform.SetParent(transform,false);
            var s=go.AddComponent<AudioSource>();
            s.playOnAwake=false;
            Shape(s);
            return new Voice {source=s,filter=go.AddComponent<AudioLowPassFilter>()};
        }

        static void Shape(AudioSource s)
        {
            s.spatialBlend=1;
            s.dopplerLevel=0;
            s.minDistance=1;
            s.rolloffMode=AudioRolloffMode.Custom;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff,Falloff);
        }

        Voice Play(string cue,AudioClip clip,Vector3 position,float volume,float range)
        {
            float away=Vector3.Distance(Ear,position);
            if(away>range) return null;
            int need=rank.TryGetValue(cue,out int r) ? r : 1;
            var v=Free(cue,need);
            if(v==null) return null;
            // Thunder is as wide as the sky, and the way to it takes little away.
            bool apart=Apart(position,away),sky=cue=="thunder";
            var s=v.source;
            s.Stop();
            s.transform.position=position;
            s.clip=clip;
            s.priority=need switch { 4 => 8, 3 => 40, 2 => 90, 1 => 128, _ => 190 };
            s.spread=sky ? 140 : Mathf.Lerp(50,0,away/30);
            s.maxDistance=sky ? range*4 : range;
            s.volume=volume*(apart ? Mathf.Lerp(1,.55f,indoors) : 1);
            s.pitch=need==4 ? Random.Range(.97f,1.03f) : Random.Range(.95f,1.05f);
            s.reverbZoneMix=echoes.Contains(cue) ? 0 : Mathf.Lerp(.5f,1,away/40);
            v.filter.cutoffFrequency=Cut(away,apart);
            v.cue=cue;
            v.rank=need;
            float late=away>40 ? Mathf.Min(4.2f,away/340) : 0;
            v.born=Time.timeAsDouble;
            v.until=v.born+late+clip.length/s.pitch+.1;
            v.body=null;
            v.cut=false;
            if(late>0) s.PlayDelayed(late);
            else s.Play();
            return v;
        }

        // A roar runs along with the one who roars.
        void Carry(float dt)
        {
            double now=Time.timeAsDouble;
            foreach(var v in voices)
            {
                if(v==null) break;
                if(v.until<=now) continue;
                if(v.body) v.source.transform.position=v.body.position+Vector3.up*1.3f;
                if(!v.cut || (v.source.volume-=dt*9)>0) continue;
                v.source.Stop();
                v.until=0;
            }
        }

        static AnimationCurve falloff;
        static AnimationCurve Falloff => falloff??=new AnimationCurve(new Keyframe(0,1,0,-3.6f),new Keyframe(.12f,.64f,-2.1f,-2.1f),
            new Keyframe(.4f,.26f,-.85f,-.85f),new Keyframe(.75f,.07f,-.34f,-.34f),new Keyframe(1,0,-.2f,0));

        // Air eats the top of a far sound: twelve kilohertz are left after 50 m, two after 400. A plank wall eats nearly all of it.
        float Cut(float away,bool apart)
        {
            float open=Mathf.Clamp(21000/(1+Mathf.Pow(away/70,1.25f)),900,21000);
            if(apart) open=Mathf.Min(open,Mathf.Lerp(21000,1200,Mathf.Sqrt(indoors)));
            return veil>0 ? Mathf.Min(open,Mathf.Lerp(21000,1500,veil)) : open;
        }

        // One of us under a roof and the other not. What is close is never behind a wall: that is the door itself.
        bool Apart(Vector3 position,float away) =>
            indoors>.5f && away>4.5f && !state.Scenery.Sheltered(position);

        // --- machines -----------------------------------------------------------------------------

        sealed class Machine
        {
            internal AudioSource source;
            internal AudioLowPassFilter filter;
            internal bool on,playing,warm,apart,jam;
            internal float level,since,look,wait,rise,fall;
        }
        readonly Dictionary<string,Machine> loops=new();

        // Called every frame by whoever owns the machine. Silent and far ones cost nothing.
        internal void Loop(string id,string cue,Vector3 position,float volume,float range,bool on,float pitch=1)
        {
            if(!loops.TryGetValue(id,out var m) || !m.source)
            {
                if(!on) return;
                var clip=CampaignKit.Clip(cue);
                if(!clip) return;
                var go=new GameObject("Loop "+id);
                go.transform.SetParent(transform,false);
                m=new Machine {source=go.AddComponent<AudioSource>(),filter=go.AddComponent<AudioLowPassFilter>(),rise=.4f,fall=.4f};
                m.source.playOnAwake=false;
                m.source.clip=clip;
                m.source.loop=true;
                Shape(m.source);
                // The start of these is a sound of its own that ends in the same running engine, so the loop comes in under it.
                if(cue=="generator" || id=="wreck") { m.wait=cue=="generator" ? 4.7f : 4.3f; m.rise=1.6f; m.fall=.1f; }
                if(cue is "saw" or "fire" or "wolf_sleep") { m.rise=2; m.fall=1.6f; }
                if(Hands(cue)) { m.rise=.08f; m.fall=.12f; }
                if(cue=="surge") m.source.loop=false;
                loops[id]=m;
            }
            float dt=Time.deltaTime;
            if(m.on!=on)
            {
                m.on=on;
                m.since=0;
                // What already ran when he came is simply running.
                m.warm=on && Time.unscaledTime-born<5;
                // The jam is heard in a clip that begins as the running saw, and the log that comes free in one that ends as it.
                if(cue=="saw")
                {
                    m.wait=on && m.jam ? 2.6f : 0;
                    m.jam=!on && state.On(state.Jam);
                    m.fall=m.jam ? .12f : 1.6f;
                }
            }
            m.since+=dt;
            bool up=on && (m.warm || m.since>=m.wait);
            m.level=Mathf.MoveTowards(m.level,up ? 1 : 0,dt/(up ? m.warm ? .3f : m.rise : m.fall));
            float away=Vector3.Distance(Ear,position);
            bool heard=m.level>0 && away<range;
            // A new sound card stops every source, and nobody else starts a loop again.
            if(heard!=m.playing || heard && !m.source.isPlaying && !AudioListener.pause)
            {
                m.playing=heard;
                if(!heard) { m.source.Stop(); return; }
                // The surge is as long as the work at it, so whoever goes on where he was hears it from there.
                m.source.time=m.source.clip.length*(m.source.loop ? Random.value*.9f : Mathf.Min(CampaignToil.Part,.97f));
                m.source.Play();
                m.look=0;
            }
            if(!heard) return;
            if((m.look-=dt)<=0) { m.look=.8f; m.apart=Apart(position,away); }
            m.source.transform.position=position;
            m.source.maxDistance=range;
            m.source.pitch=pitch;
            m.source.volume=volume*m.level*(m.apart ? Mathf.Lerp(1,.5f,indoors) : 1);
            m.filter.cutoffFrequency=Cut(away,m.apart);
        }

        AudioListener ear;
        float search;
        internal Vector3 Ear
        {
            get
            {
                if((!ear || !ear.isActiveAndEnabled) && Time.unscaledTime>=search)
                {
                    search=Time.unscaledTime+.25f;
                    ear=FindFirstObjectByType<AudioListener>();
                }
                return ear ? ear.transform.position : Vector3.zero;
            }
        }

        static float Toward(float now,float then,float seconds) =>
            Mathf.MoveTowards(now,then,Time.deltaTime/Mathf.Max(.01f,seconds));

        void Update()
        {
            if(Volume!=master) AudioListener.volume=master=Volume;
            if(!state || !state.Clock) return;
            var at=Ear;
            float dt=Time.deltaTime;
            indoors=Toward(indoors,state.Scenery.Sheltered(at) ? 1 : 0,.45f);
            Wolves(at,dt);
            Carry(dt);
            Air(at,dt);
            Forest(at,dt);
            Dread(dt);
            Remote(dt);
            if(library && (shuffle-=dt)<0) { shuffle=2.5f; Shuffle(); }
        }
    }
}
