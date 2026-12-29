using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace DebtHunt.World
{
    // Can the bench be worked with closed eyes, is the torn fence heard, does a missing clip keep still? Asks the sources, not the loudspeakers.
    internal sealed partial class CampaignAutotest
    {
        // A build that is older than the sounds gets silent stand-ins, so the wiring can be tried all the same.
        static void StandIn(string cue,float seconds)
        {
            if(CampaignKit.Clips(cue).Length>0) return;
            var kit=(Dictionary<string,AudioClip[]>)typeof(CampaignKit).GetField("byCue",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            kit[cue]=new[]{AudioClip.Create(cue,(int)(seconds*22050),1,22050,false)};
        }
        static AudioSource Source(string id) => CampaignSound.Active.GetComponentsInChildren<AudioSource>().FirstOrDefault(s=>s.name=="Loop "+id);
        static bool Sounds(string clip) => CampaignSound.Active.GetComponentsInChildren<AudioSource>().Any(s=>s.clip && s.isPlaying && s.clip.name.StartsWith(clip));

        IEnumerator ByEar()
        {
            Drain();
            CampaignSound.At("no_such_cue",Feet,1,10);
            Drain("CampaignKit has no sound no_such_cue");
            Check("a cue without a clip is silence",!Sounds("no_such_cue"));
            StandIn("bench_low",9.6f); StandIn("bench_hot",6); StandIn("hum_low",9); StandIn("surge",3); StandIn("carry_set",.5f); StandIn("carry_set_earth",.8f);
            Outfit();
            State.TestLay(Set);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            // Up to just below the crack, then let go until it is slack, twice.
            float lowLeast=9,lowMost=0,hotLeast=9,hotMost=0,early=0,late=0,jump=0,was=0;
            int wrong=0,seen=0;
            bool up=true;
            int turns=0;
            for(float t=0;t<14 && turns<4;t+=Time.deltaTime)
            {
                yield return null;
                float now=CampaignToil.Tension;
                if(up ? now>93 : now<8) { up=!up; turns++; CampaignKeys.Hold(KeyCode.E,up); if(up) CampaignKeys.Strike(KeyCode.E); }
                var low=Source("bench low");
                var hot=Source("bench hot");
                if(!low || !low.isPlaying) continue;
                seen++;
                if(up && was>0 && now>was && low.pitch<lowMost-.35f) wrong++;
                if(was>0 && Time.deltaTime<.04f) jump=Mathf.Max(jump,Mathf.Abs(low.pitch-was));
                was=low.pitch;
                lowLeast=Mathf.Min(lowLeast,low.pitch); lowMost=Mathf.Max(lowMost,low.pitch);
                bool sings=hot && hot.isPlaying;
                if(sings) { hotLeast=Mathf.Min(hotLeast,hot.pitch); hotMost=Mathf.Max(hotMost,hot.pitch); }
                if(sings && now<60 && up) early=Mathf.Max(early,hot.volume);
                if(sings && now>85) late=Mathf.Max(late,hot.volume);
            }
            CampaignKeys.Hold(KeyCode.E,false);
            Check("the low voice climbs with the tension",seen>20 && lowMost-lowLeast>.25f,$"{lowLeast:0.00} to {lowMost:0.00}, {seen} frames");
            Check("without a step",jump<.12f,$"{jump:0.000}");
            Check("the hot one sings above 75 and climbs",late>.6f && hotMost-hotLeast>.15f,$"{hotLeast:0.00} to {hotMost:0.00}, volume {late:0.00}");
            Check("and is silent below 60",early<.05f,$"{early:0.00}");
            yield return LetGo();
            yield return Rest(1.5f);
            Check("nobody at it, nothing is heard",!Sounds("bench_low") && !Sounds("bench_hot"));

            State.TestLevel(CampaignState.GateId(0),1);
            yield return Rest(3);
            Check("a torn gate is heard in the engine",Sounds("hum_low") && Source("hum low").volume>.3f);
            // A simultaneous raid can tear another gate. The hum follows AnyTorn, not gate zero.
            for(int i=0;i<State.Scenery.Gates.Count;i++) State.TestLevel(CampaignState.GateId(i),0);
            Check("the entire fence is mended",!State.AnyTorn);
            yield return Rest(4);
            Check("until it is mended",!Sounds("hum_low"));

            State.TestLay("");
            // The clip runs by the real clock, so the work has to as well.
            Slow();
            Warp(Feet);
            yield return Rest(1);
            CampaignKeys.Hold(KeyCode.E);
            yield return Frames(2);
            CampaignToil.Begin("nothing","",CampaignSound.Surge,Feet,3,()=>{ });
            Check("the work at the generator begins",CampaignToil.Surges);
            Check("his hands are at the starter",CampaignLabor.Now==Labor.Surge,CampaignLabor.Now);
            for(float t=0;t<4 && CampaignToil.On && CampaignToil.Part<.4f;t+=Time.deltaTime) yield return null;
            var surge=Source(CampaignSound.Surge);
            Check("the surge rises from its beginning",surge && surge.isPlaying && Mathf.Abs(surge.time-CampaignToil.Part*surge.clip.length)<.45f,surge ? $"{surge.time:0.00} s at {CampaignToil.Part:0.00}, playing {surge.isPlaying}, at work {CampaignToil.On}" : "no source");
            CampaignKeys.Hold(KeyCode.E,false);
            yield return Rest(.5f);
            Check("and breaks off when he lets go",!Sounds("surge"));
            Quick();

            CampaignSound.Thud(Set+"(Clone)",State.Home.transform.TransformPoint(0,.4f,0),0);
            yield return Frames(2);
            Check("heavy on the boards",Sounds("carry_set") && !Sounds("carry_set_earth"));
            yield return Rest(1.2f);
            Warp(State.Scenery.Gates[0].position);
            yield return Rest(.5f);
            CampaignSound.Thud(Set+"(Clone)",State.Scenery.Gates[0].position+Vector3.up*.2f,0);
            yield return Frames(2);
            Check("heavy on the ground",Sounds("carry_set_earth"));
            State.TestLay("");
        }
    }
}
