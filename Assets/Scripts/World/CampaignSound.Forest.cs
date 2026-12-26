using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The forest around the player and the wolf in it.
    public sealed partial class CampaignSound
    {
        // --- beds ---------------------------------------------------------------------------------

        sealed class Bed
        {
            internal AudioSource source;
            internal AudioLowPassFilter filter;
            internal float now;
        }
        Bed wind,crowns,night,rain,roof;
        AudioReverbZone space;
        float hush,veil,mixed;

        void Beds()
        {
            wind=Lay("breeze");
            crowns=Lay("canopy");
            night=Lay("night");
            rain=Lay("rain");
            roof=Lay("rain_roof");
            var go=new GameObject("Space");
            go.transform.SetParent(transform,false);
            space=go.AddComponent<AudioReverbZone>();
            space.minDistance=60;
            space.maxDistance=90;
            space.reverbPreset=AudioReverbPreset.User;
            space.HFReference=5000;
            space.LFReference=250;
            nextBird=4; nextBranch=20; nextFar=30; nextThunder=20;
        }

        // Each on an object of its own, because a filter takes everything that sits beside it.
        Bed Lay(string cue)
        {
            var s=Flat("Bed "+cue);
            s.priority=30;
            s.loop=true;
            s.volume=0;
            s.clip=CampaignKit.Clip(cue);
            return new Bed {source=s,filter=s.gameObject.AddComponent<AudioLowPassFilter>()};
        }

        void Blow(Bed bed,float target,float dt,float seconds,float cut)
        {
            if(!bed.source.clip) return;
            bed.now=Mathf.Lerp(bed.now,target,1-Mathf.Exp(-dt*3/seconds));
            bool heard=bed.now>.004f;
            if(heard && !bed.source.isPlaying && !AudioListener.pause)
            {
                bed.source.time=Random.value*bed.source.clip.length*.9f;
                bed.source.Play();
            }
            else if(!heard && bed.source.isPlaying) bed.source.Stop();
            if(!heard) return;
            bed.source.volume=bed.now;
            bed.filter.cutoffFrequency=cut;
        }

        // Something broke between the trees, and everybody there listens.
        float held;
        internal void Hold(float seconds) => held=seconds;

        // Wind and rain stay outside. With the wolf near even the trees hold their breath: silence is the first warning.
        void Air(Vector3 at,float dt)
        {
            bool dark=state.Clock.IsNight,dead=PlayerHealth.LocalPlayer && PlayerHealth.LocalPlayer.IsDead;
            veil=Toward(veil,dead ? 1 : 0,2.5f);
            held=Mathf.Max(0,held-dt);
            hush=Toward(hush,near<75 ? 1 : held>0 ? .8f : 0,near<75 ? 5 : held>0 ? 1 : 14);
            float gust=Mathf.PerlinNoise(Time.time*.06f,.4f),open=Mathf.Lerp(1,.42f,indoors),still=1-.7f*hush;
            float cut=Mathf.Lerp(21000,750,Mathf.Sqrt(indoors));
            if(veil>0) cut=Mathf.Min(cut,Mathf.Lerp(21000,900,veil));
            Blow(wind,(.26f+.34f*gust+.5f*Storm+.9f*CampaignWeather.Breeze)*open*Mathf.Lerp(still,1,Storm),dt,3,cut);
            Blow(crowns,dark ? .08f : (.5f+.2f*gust+.6f*CampaignWeather.Breeze)*(1-Storm*.7f)*open*still,dt,6,cut);
            Blow(night,dark ? Mathf.Lerp(.95f,.6f,indoors)*(1-.35f*hush)*(1-Storm*.5f) : .12f,dt,8,cut);
            Blow(rain,Storm*(1-indoors*.75f),dt,2.5f,cut);
            Blow(roof,Storm*indoors*.85f,dt,.8f,22000);
            space.transform.position=at;
            if((mixed-=dt)>0) return;
            mixed=.2f;
            // Between trunks a voice comes back after a tenth of a second and without its top. At night there is less to cover it.
            float o=1-indoors;
            space.room=(int)Mathf.Lerp(-1500,dark ? -1350 : -2100,o);
            space.roomHF=(int)Mathf.Lerp(-1400,-3000,o);
            space.roomLF=0;
            space.decayTime=Mathf.Lerp(.45f,1.5f,o);
            space.decayHFRatio=Mathf.Lerp(.8f,.54f,o);
            space.reflections=(int)Mathf.Lerp(-900,-2400,o);
            space.reflectionsDelay=Mathf.Lerp(.006f,.12f,o);
            space.reverb=(int)Mathf.Lerp(-200,-500,o);
            space.reverbDelay=Mathf.Lerp(.011f,.07f,o);
            space.diffusion=Mathf.Lerp(100,79,o);
            space.density=100;
        }

        // --- what lives there ---------------------------------------------------------------------

        float nextBird,nextBranch,nextFar,nextThunder,thundered=-99;

        static Vector3 Around(Vector3 at,float close,float far)
        {
            float a=Random.value*Mathf.PI*2,r=Random.Range(close,far);
            return at+new Vector3(Mathf.Sin(a)*r,Random.Range(2f,8f),Mathf.Cos(a)*r);
        }

        // Birds by day, a branch now and then, something far away at night. None of it while the wolf is near.
        void Forest(Vector3 at,float dt)
        {
            bool dark=state.Clock.IsNight,quiet=hush>.35f;
            float morning=dark ? 0 : 1-Mathf.Clamp01(state.Clock.PhaseProgress/.12f);
            if((nextBird-=dt)<0)
            {
                nextBird=Random.Range(6f,19f)*Mathf.Lerp(1,.35f,morning);
                if(!dark && !quiet && Storm<.4f) At("bird",Around(at,9,26),Random.Range(.4f,.7f),60);
            }
            if((nextBranch-=dt)<0)
            {
                nextBranch=dark ? Random.Range(18f,46f) : Random.Range(35f,80f);
                if(!quiet) At("branch",Around(at,8,20),Random.Range(.4f,.65f),45);
            }
            if((nextFar-=dt)<0)
            {
                nextFar=dark ? Random.Range(40f,95f) : Random.Range(80f,170f);
                var clips=CampaignKit.Clips("distant");
                // The first two are wood that knocks and wood that groans. The rest calls, and only in the dark.
                if(!quiet && clips.Length>0) Play("distant",clips[Random.Range(0,dark ? clips.Length : Mathf.Min(2,clips.Length))],Around(at,30,55),.7f,110);
            }
            // Whoever draws the lightning plays its thunder. If nobody does, it is only heard.
            if((nextThunder-=dt)>=0) return;
            nextThunder=Random.Range(24f,70f);
            if(Storm>.6f && Time.time-thundered>75)
            {
                float since=thundered;
                At("thunder",Around(at,60,150)+Vector3.up*60,.9f,520);
                thundered=since;
            }
        }

        // --- the wolf ------------------------------------------------------------------------------

        // Its own script keeps one clip of everything for the whole game, so breath, nose and death are played here.
        sealed class Beast
        {
            internal WerewolfAI wolf;
            internal AudioSource mouth;
            internal Voice throat;
            internal string breath,sleep;
            internal float sniff,air=1;
            internal bool dead;
        }
        readonly List<Beast> beasts=new();
        float near=999,hunted;
        internal float Near => near;
        internal float Hunted => hunted;

        Beast Known(WerewolfAI wolf)
        {
            for(int i=beasts.Count-1;i>=0;i--)
            {
                if(beasts[i].wolf==wolf) return beasts[i];
                if(beasts[i].wolf) continue;
                Loop(beasts[i].breath,"wolf_breath",Vector3.zero,0,1,false);
                Loop(beasts[i].sleep,"wolf_sleep",Vector3.zero,0,1,false);
                beasts.RemoveAt(i);
            }
            var b=new Beast {wolf=wolf,mouth=wolf.GetComponent<AudioSource>(),dead=wolf.IsDead};
            b.breath="breath "+wolf.GetInstanceID();
            b.sleep="sleep "+wolf.GetInstanceID();
            beasts.Add(b);
            return b;
        }

        // The wolf's script asks here first. It gets another take every time, with walls and distance, and the sound runs with him.
        // The numbers are its own: growl, step, roar, stun, breath, snarl, stalk.
        internal static bool Say(WerewolfAI wolf,int kind,float volume)
        {
            CampaignAutotest.Rang(kind==3 ? "stun" : "wolf");
            if(!Active || !wolf) return false;
            // His sleep is a loop, and his death is played when it is seen.
            if(kind==4 || wolf.IsDead) return true;
            var (cue,loud,range)=kind switch
            {
                0 => ("growl_wolf",1.15f,70f), 1 => ("step_wolf",1.5f,60f), 2 => ("roar",1,180), 3 => ("stun",1,160), 5 => ("snarl",1,90), 6 => ("stalk",1,48), _ => default
            };
            if(cue==null) return false;
            Active.Speak(wolf,cue,Mathf.Min(1,volume*loud),range);
            return true;
        }

        void Speak(WerewolfAI wolf,string cue,float volume,float range)
        {
            var b=Known(wolf);
            // One throat makes one sound. A growl waits for the end of a roar, a roar does not wait for a growl.
            if((cue is "growl_wolf" or "wolf_sniff" or "stalk") && Speaks(b)) return;
            var clip=Take(cue);
            var v=clip ? Play(cue,clip,wolf.transform.position+Vector3.up*1.3f,volume,range) : null;
            if(v==null) return;
            v.body=wolf.transform;
            if(cue=="step_wolf") return;
            if(b.throat!=v && Speaks(b)) b.throat.cut=true;
            b.throat=v;
        }

        // The voice may have been given to somebody else since then.
        static bool Speaks(Beast b) =>
            b.throat!=null && !b.throat.cut && b.throat.body && b.throat.body==b.wolf.transform && b.throat.until>Time.timeAsDouble+.15;

        void Wolves(Vector3 at,float dt)
        {
            near=999;
            bool chase=false;
            foreach(var w in WerewolfAI.All)
            {
                if(!w) continue;
                var b=Known(w);
                var here=w.transform.position+Vector3.up*1.3f;
                float away=Vector3.Distance(here,at);
                bool asleep=w.IsAsleep,awake=w.IsActiveInWorld && !asleep,after=awake && w.IsChasingPlayer;
                bool mute=awake && CampaignState.Silent;
                if(awake && !mute) near=Mathf.Min(near,away);
                chase|=after && away<70;
                if(!b.mouth) b.mouth=w.GetComponent<AudioSource>();
                if(w.IsDead && !b.dead)
                {
                    // Whatever he was saying ends here.
                    if(Speaks(b)) b.throat.cut=true;
                    if(b.mouth) b.mouth.Stop();
                    At("wolf_death",here,1,260);
                }
                b.dead=w.IsDead;
                if(b.mouth) b.mouth.mute=asleep || b.dead;
                Loop(b.sleep,"wolf_sleep",here,.8f,20,asleep);
                b.air=Toward(b.air,Speaks(b) ? .12f : 1,.35f);
                Loop(b.breath,"wolf_breath",here,(after ? .8f : .5f)*b.air,after ? 17 : 13,awake && !mute);
                if(!awake || mute || w.CurrentState is not (WerewolfState.Search or WerewolfState.Investigate) || away>30) { b.sniff=Mathf.Max(b.sniff,1.2f); continue; }
                if((b.sniff-=dt)>0) continue;
                b.sniff=Random.Range(2.6f,6f);
                Speak(w,"wolf_sniff",.75f,26);
            }
            hunted=Toward(hunted,chase ? 1 : 0,chase ? .5f : 5);
        }

        // The heart answers before the eyes do.
        float dread;
        void Dread(float dt)
        {
            if(near>42 || (PlayerHealth.LocalPlayer && PlayerHealth.LocalPlayer.IsDead)) { dread=.3f; return; }
            if((dread-=dt)>0) return;
            float close=1-near/42;
            dread=Mathf.Lerp(1.25f,.52f,close);
            Ui("heart",Mathf.Lerp(.16f,.7f,close*close));
        }
    }
}
