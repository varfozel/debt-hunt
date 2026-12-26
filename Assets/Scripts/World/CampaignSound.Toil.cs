using UnityEngine;

namespace DebtHunt.World
{
    // What the hands do and what the machines answer: the bench by ear, the surge, the torn fence, heavy things, waking up.
    public sealed partial class CampaignSound
    {
        internal const string Surge="surge";
        static bool Hands(string cue) => cue is "bench_low" or "bench_hot" or Surge;

        // --- the bench ----------------------------------------------------------------------------

        // Both voices follow the tension without a step, up and down, so that one can work with closed eyes. The low one says how far it is
        // to the hot work. The hot one comes up just before it begins and climbs until the thing breaks. Whoever lets go hears it unwind.
        const float Early=6;
        float strain;
        internal void Bench(Vector3 at,float tension,bool pushes)
        {
            // Hands of friends are told in steps. A crack is a cut.
            strain=tension<strain-30 ? tension : Mathf.MoveTowards(strain,tension,Time.deltaTime*120);
            float part=strain/CampaignRules.Breaks,sings=Mathf.InverseLerp(CampaignRules.Taut-Early,CampaignRules.Taut+3,strain),
                high=Mathf.InverseLerp(CampaignRules.Taut-Early,CampaignRules.Breaks,strain);
            Loop("bench low","bench_low",at,(pushes ? Mathf.Lerp(.45f,.95f,part) : .4f*part)*Mathf.Lerp(1,.55f,sings),
                CampaignRules.BenchQuiet*1.6f,pushes || strain>2,.80f*Mathf.Pow(1.6f,part));
            Loop("bench hot","bench_hot",at,(pushes ? 1 : .35f)*sings*Mathf.Lerp(.55f,1,high),CampaignRules.BenchLoud*1.2f,sings>0,Mathf.Lerp(.92f,1.26f,high));
        }

        // --- the current --------------------------------------------------------------------------

        // With a gate torn off the engine labours: one hears in bed that the ring is open.
        float gap,gates;
        bool open;
        internal void Engine(Vector3 at,bool power)
        {
            if((gates-=Time.deltaTime)<=0) { gates=.4f; open=state.AnyTorn; }
            gap=Toward(gap,open && power ? 1 : 0,1.5f);
            Loop("generator","generator",at,Mathf.Lerp(.75f,.5f,gap),42,power,1-.05f*gap);
            Loop("hum low","hum_low",at,.9f*gap,42,power && gap>0);
            Loop(Surge,Surge,at,1,40,CampaignToil.Surges);
            // A machine that stutters works slower than its sound. The blow has to come at the end of the rise.
            if(!CampaignToil.Surges || !loops.TryGetValue(Surge,out var rise) || !rise.source.isPlaying) return;
            float then=rise.source.clip.length*Mathf.Min(CampaignToil.Part,.97f);
            if(Mathf.Abs(rise.source.time-then)>.25f) rise.source.time=then;
        }

        // --- heavy things -------------------------------------------------------------------------

        static readonly RaycastHit[] under=new RaycastHit[8];
        static bool Weighty(string what,Vector3 at)
        {
            int cut=what.IndexOf('(');
            if(!CampaignRules.Heavy(cut<0 ? what : what.Substring(0,cut).TrimEnd()) || CampaignKit.Clips("carry_set").Length==0) return false;
            // Its own boards are no floor.
            bool earth=false;
            float near=99;
            int n=Physics.RaycastNonAlloc(at+Vector3.up*.35f,Vector3.down,under,2.6f,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                if(under[i].distance>=near || under[i].collider.GetComponentInParent<LootItem>()) continue;
                near=under[i].distance;
                earth=under[i].collider is TerrainCollider;
            }
            At(earth ? "carry_set_earth" : "carry_set",at,.95f,30);
            return true;
        }

        // --- waking -------------------------------------------------------------------------------

        // In the dark one hears who carries him. Whoever lay until noon hears the noon before he sees it.
        internal static void Carried(float dark)
        {
            if(!Active) return;
            Ui("rangers",.8f);
            var clock=Active.state.Clock;
            if(!clock || clock.IsNight || clock.PhaseProgress<.3f) return;
            var noon=CampaignKit.Clip("noon");
            if(!noon) return;
            var s=Active.waking ? Active.waking : Active.waking=Active.Flat("Waking");
            s.ignoreListenerPause=true;
            s.clip=noon;
            s.volume=.8f;
            s.PlayDelayed(Mathf.Max(0,dark-2.5f));
        }
        AudioSource waking;
    }
}
