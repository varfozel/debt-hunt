using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Ears of the local player: named cues, machines, forest bed, footsteps of everyone.
    public sealed class CampaignSound : MonoBehaviour
    {
        static CampaignSound active;
        CampaignState state;
        readonly List<AudioSource> voices=new();
        readonly Dictionary<string,AudioSource> loops=new();
        AudioSource wind,forest,night,chase,rain,ui;
        AudioLowPassFilter muffle;
        float chased,indoors,nextBird,nextBranch,nextFar,dread;
        internal float Storm;
        internal static float Volume=1;
        internal float Indoors => indoors;

        // Steps
        readonly Dictionary<PlayerController,(Vector3 at,float way)> remote=new();
        AudioClip last;
        float[,,] weights;
        TerrainLayer[] layers;
        WorldChunk mapped;

        internal void Setup(CampaignState campaign)
        {
            active=this;
            state=campaign;
            if(!GameAudioLibrary.Instance) Library();
            wind=Bed("breeze");
            forest=Bed("canopy");
            night=Bed("night");
            chase=Bed("chase");
            rain=Bed("rain");
            ui=Bed(null);
            NoiseSystem.OnNoiseEmitted+=Step;
            nextBird=4; nextBranch=20; nextFar=30;
        }

        void OnDestroy()
        {
            NoiseSystem.OnNoiseEmitted-=Step;
            if(active==this) active=null;
        }

        // The brother's scripts ask this library for their clips. Steps stay empty: they are played here by surface.
        void Library()
        {
            var lib=new GameObject("Audio library").AddComponent<GameAudioLibrary>();
            lib.transform.SetParent(transform,false);
            lib.breathTiredClip=CampaignKit.Clip("breath");
            lib.flashlightClickClip=CampaignKit.Clip("click");
            lib.playerHurtClip=CampaignKit.Clip("hurt");
            lib.generatorHumLoopClip=CampaignKit.Clip("generator");
            lib.fenceCrackleLoopClip=CampaignKit.Clip("crackle");
            lib.pickupLootClip=CampaignKit.Clip("pickup");
            lib.pickupForageClip=CampaignKit.Clip("forage");
            lib.sellCoinsClip=CampaignKit.Clip("coins");
            lib.flareHissClip=CampaignKit.Clip("flare");
            lib.electroSpearShotClip=CampaignKit.Clip("spear");
            lib.defibZapClip=CampaignKit.Clip("defib");
            lib.werewolfGrowlClip=CampaignKit.Clip("growl_wolf");
            lib.werewolfRoarClip=CampaignKit.Clip("roar");
            lib.werewolfStepClip=CampaignKit.Clip("step_wolf");
            lib.werewolfStunClip=CampaignKit.Clip("stun");
        }

        AudioSource Bed(string cue)
        {
            var s=gameObject.AddComponent<AudioSource>();
            s.playOnAwake=false;
            s.spatialBlend=0;
            s.volume=0;
            s.loop=cue!=null;
            if(cue==null) { s.volume=1; return s; }
            s.clip=CampaignKit.Clip(cue);
            if(!s.clip) return s;
            s.time=Random.value*s.clip.length*.9f;
            s.Play();
            return s;
        }

        internal static void Ui(string cue,float volume=.6f)
        {
            var clip=active ? CampaignKit.Clip(cue) : null;
            if(clip) active.ui.PlayOneShot(clip,volume);
        }

        // One shot in space. Far things are heard dull and late, as in a real forest.
        internal static void At(string cue,Vector3 position,float volume,float range)
        {
            var clip=active ? CampaignKit.Clip(cue) : null;
            if(clip) active.Play(clip,position,volume,range);
        }

        void Play(AudioClip clip,Vector3 position,float volume,float range,float pitch=0)
        {
            AudioSource voice=null;
            foreach(var v in voices) if(v && !v.isPlaying) { voice=v; break; }
            if(!voice)
            {
                if(voices.Count>=40) return;
                var go=new GameObject("Voice");
                go.transform.SetParent(transform,false);
                voice=go.AddComponent<AudioSource>();
                voice.playOnAwake=false;
                go.AddComponent<AudioLowPassFilter>();
                voices.Add(voice);
            }
            float away=Vector3.Distance(Ear,position);
            voice.transform.position=position;
            voice.clip=clip;
            voice.spatialBlend=1;
            voice.spread=Mathf.Lerp(40,0,Mathf.Clamp01(away/30));
            voice.rolloffMode=AudioRolloffMode.Custom;
            voice.SetCustomCurve(AudioSourceCurveType.CustomRolloff,Falloff);
            voice.minDistance=1;
            voice.maxDistance=range;
            voice.dopplerLevel=0;
            voice.volume=volume;
            voice.pitch=pitch>0 ? pitch : Random.Range(.95f,1.05f);
            voice.GetComponent<AudioLowPassFilter>().cutoffFrequency=Mathf.Lerp(21000,1400,Mathf.Clamp01(away/Mathf.Max(60,range*.8f)));
            if(away>70) voice.PlayDelayed(Mathf.Min(1.6f,away/340));
            else voice.Play();
        }

        static AnimationCurve falloff;
        static AnimationCurve Falloff => falloff??=new AnimationCurve(new Keyframe(0,1,0,-3.2f),new Keyframe(.12f,.64f),
            new Keyframe(.4f,.26f),new Keyframe(.75f,.07f),new Keyframe(1,0,-.1f,0));

        // Machines. Silent ones cost nothing.
        internal void Loop(string id,string cue,Vector3 position,float volume,float range,bool on)
        {
            if(!loops.TryGetValue(id,out var s) || !s)
            {
                if(!on) return;
                var clip=CampaignKit.Clip(cue);
                if(!clip) return;
                var go=new GameObject("Loop "+id);
                go.transform.SetParent(transform,false);
                s=go.AddComponent<AudioSource>();
                s.clip=clip;
                s.loop=true;
                s.spatialBlend=1;
                s.dopplerLevel=0;
                s.rolloffMode=AudioRolloffMode.Custom;
                s.SetCustomCurve(AudioSourceCurveType.CustomRolloff,Falloff);
                s.minDistance=1;
                loops[id]=s;
            }
            s.transform.position=position;
            s.maxDistance=range;
            s.volume=volume*Mathf.Lerp(1,.55f,indoors);
            if(on && !s.isPlaying) { s.time=Random.value*s.clip.length*.9f; s.Play(); }
            else if(!on && s.isPlaying) s.Stop();
        }

        AudioListener ear;
        internal Vector3 Ear
        {
            get
            {
                if(!ear || !ear.isActiveAndEnabled) ear=FindFirstObjectByType<AudioListener>();
                return ear ? ear.transform.position : Vector3.zero;
            }
        }

        static float Toward(float now,float then,float seconds) =>
            Mathf.MoveTowards(now,then,Time.unscaledDeltaTime/Mathf.Max(.01f,seconds));

        void Update()
        {
            AudioListener.volume=Volume;
            if(!state || !state.Clock) return;
            var at=Ear;
            float dt=Time.deltaTime;
            indoors=Toward(indoors,state.Scenery.Sheltered(at) ? 1 : 0,.5f);
            bool dark=state.Clock.IsNight;
            bool hunted=false;
            foreach(var w in WerewolfAI.All)
                hunted|=w && w.IsChasingPlayer && Vector3.Distance(w.transform.position,at)<70;
            chased=Toward(chased,hunted ? 1 : 0,hunted ? .7f : 4);
            float open=Mathf.Lerp(1,.25f,indoors),duck=1-.5f*chased;
            float gust=Mathf.PerlinNoise(Time.time*.06f,.4f);
            wind.volume=Mathf.Lerp(wind.volume,(.1f+.14f*gust+.2f*Storm)*open*duck,.05f);
            forest.volume=Mathf.Lerp(forest.volume,(dark ? .05f : .2f+.1f*gust)*open*duck*(1-Storm*.6f),.05f);
            night.volume=Mathf.Lerp(night.volume,(dark ? .3f : 0)*Mathf.Lerp(1,.6f,indoors)*duck,.03f);
            chase.volume=.45f*chased;
            rain.volume=Mathf.Lerp(rain.volume,Storm*Mathf.Lerp(.5f,.3f,indoors),.05f);
            Forest(at,dark,dt);
            Dread(at,dt);
            Remote(dt);
        }

        // Birds by day, a branch now and then, something far away at night.
        void Forest(Vector3 at,bool dark,float dt)
        {
            Vector3 Around(float near,float far)
            {
                float a=Random.value*Mathf.PI*2,r=Random.Range(near,far);
                return at+new Vector3(Mathf.Sin(a)*r,Random.Range(2f,8f),Mathf.Cos(a)*r);
            }
            if((nextBird-=dt)<0)
            {
                nextBird=Random.Range(6f,19f);
                if(!dark && Storm<.4f) At("bird",Around(9,26),.55f,60);
            }
            if((nextBranch-=dt)<0)
            {
                nextBranch=dark ? Random.Range(18f,46f) : Random.Range(35f,80f);
                At("branch",Around(8,20),.5f,45);
            }
            if((nextFar-=dt)<0)
            {
                nextFar=Random.Range(40f,95f);
                At("distant",Around(30,55),.6f,110);
            }
        }

        // The heart answers before the eyes do.
        void Dread(Vector3 at,float dt)
        {
            float near=200;
            foreach(var w in WerewolfAI.All)
                if(w && w.IsActiveInWorld && !w.IsAsleep) near=Mathf.Min(near,Vector3.Distance(w.transform.position,at));
            if(near>42 || (PlayerHealth.LocalPlayer && PlayerHealth.LocalPlayer.IsDead)) { dread=.3f; return; }
            if((dread-=dt)>0) return;
            float close=1-near/42;
            dread=Mathf.Lerp(1.25f,.52f,close);
            Ui("heart",Mathf.Lerp(.16f,.7f,close*close));
        }

        // --- steps --------------------------------------------------------------------

        void Step(Vector3 position,float radius,string tag)
        {
            float level=tag switch
            {
                "PlayerWalk" => .52f, "PlayerCrouch" => .24f, "PlayerSprint" => .8f, "PlayerJump" => .45f, "PlayerLand" => .95f, _ => 0
            };
            if(level==0) return;
            var me=PlayerHealth.LocalPlayer;
            if(!me || (position-me.transform.position).sqrMagnitude>.05f) return;
            var clip=Surface(position);
            if(clip) ui.PlayOneShot(clip,level*Random.Range(.85f,1f));
        }

        void Remote(float dt)
        {
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p==PlayerHealth.LocalPlayer || p.IsDead) continue;
                var c=p.GetComponent<PlayerController>();
                var now=p.transform.position;
                if(!remote.TryGetValue(c,out var s)) { remote[c]=(now,0); continue; }
                float step=Vector3.ProjectOnPlane(now-s.at,Vector3.up).magnitude;
                if(step>2) step=0;
                float speed=dt>0 ? step/dt : 0,way=s.way+step;
                if(way>(speed>5.4f ? 2.1f : 1.75f))
                {
                    way=0;
                    var clip=Surface(now);
                    if(clip) Play(clip,now,c.IsCrouching ? .25f : speed>5.4f ? .95f : .6f,speed>5.4f ? 34 : 20);
                }
                remote[c]=(now,way);
            }
        }

        AudioClip Surface(Vector3 foot)
        {
            string cue="step_dirt";
            if(Physics.Raycast(foot+Vector3.up*.35f,Vector3.down,out var hit,2.2f,~0,QueryTriggerInteraction.Ignore))
            {
                if(hit.collider is TerrainCollider) cue=Ground(foot);
                else
                {
                    string n=hit.collider.name;
                    cue=n.Contains("Rock") || n.Contains("Outcrop") || n.Contains("OUTCROP") || n.Contains("Boulder") || n.Contains("Concrete") ||
                        n.Contains("Freight") || n.Contains("Truck") ? "step_stone" : "step_wood";
                }
            }
            var clips=CampaignKit.Clips(cue);
            if(clips.Length==0) return null;
            var clip=clips[Random.Range(0,clips.Length)];
            if(clip==last && clips.Length>1) clip=clips[(System.Array.IndexOf(clips,clip)+1)%clips.Length];
            return last=clip;
        }

        // Only the tile underfoot is read, and only when it changes.
        string Ground(Vector3 foot)
        {
            var tile=state.Grid.At(foot);
            if(!tile) return "step_dirt";
            var data=tile.surface.terrainData;
            if(mapped!=tile)
            {
                mapped=tile;
                layers=data.terrainLayers;
                weights=data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight);
            }
            var local=foot-tile.surface.transform.position;
            int x=Mathf.Clamp((int)(local.x/data.size.x*weights.GetLength(1)),0,weights.GetLength(1)-1);
            int z=Mathf.Clamp((int)(local.z/data.size.z*weights.GetLength(0)),0,weights.GetLength(0)-1);
            int best=0;
            for(int i=1;i<layers.Length;i++) if(weights[z,x,i]>weights[z,x,best]) best=i;
            string name=layers.Length>0 && layers[best] ? layers[best].name.ToLowerInvariant() : "";
            if(name.Contains("trail") || name.Contains("road") || name.Contains("mud") || name.Contains("track")) return "step_gravel";
            if(name.Contains("rock") || name.Contains("stone")) return "step_stone";
            return name.Contains("grass") || name.Contains("meadow") || name.Contains("moss") ? "step_grass" : "step_dirt";
        }
    }
}
