using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // A card that works through the whole beat of the screen gets hot and loud, and in the first dense wood the picture stumbles. So when the
    // card needs most of the beat for some seconds, the world is drawn a little smaller and brought back to full size with sharp edges (FSR).
    // Writing, signs and menus are drawn afterwards and always have the full size. It changes seldom, by one step, and if it can, unseen.
    internal sealed class ForestSteady
    {
        static readonly float[] Steps={1,.92f,.85f,.77f,.7f};
        const float Busy=.8f,Idle=.55f;             // share of the beat
        const float Patience=4,Rest=20,Pause=8;     // seconds: too busy for so long, idle for so long, between two steps
        const float Least=.7f,Lines=900;            // never less of the height of the screen, never fewer lines
        const float Sharp=.85f;                     // 1 is sharpest. The usual .92 makes thin needles glitter that are smoothed without history

        readonly UniversalRenderPipelineAsset pipeline;
        readonly UpscalingFilterSelection filter;
        readonly bool ownSharp;
        readonly float sharp;
        readonly FrameTiming[] latest=new FrameTiming[1];
        bool asleep;
        float basis,put;                            // what the chosen quality asks for, and what was written last
        int step,lowest,tall;
        float card,work,pace,beat;                  // milliseconds: card, processor, from picture to picture, what the screen gives them
        float over,under,since=Pause-Patience,blind,lived,ask;
        int vain;                                   // steps that have changed nothing
        Quaternion last=Quaternion.identity;

        internal ForestSteady()
        {
            pipeline=UniversalRenderPipeline.asset;
            // Pictures and times of the tests must stay comparable, and in the editor its own windows are in the time of the card, too.
            asleep=!pipeline || (Application.isEditor || Application.isBatchMode || CampaignAutotest.Wanted) &&
                Array.IndexOf(Environment.GetCommandLineArgs(),"-dhsteady")<0;
            if(asleep) return;
            basis=put=pipeline.renderScale;
            filter=pipeline.upscalingFilter;
            ownSharp=pipeline.fsrOverrideSharpness;
            sharp=pipeline.fsrSharpness;
            if(!FrameTimingManager.IsFeatureEnabled())
            {
                Say("the card tells no times (Frame Timing Stats are off in the project), the picture keeps its size");
                asleep=true;
                return;
            }
            Put(0);
        }

        internal void Tick(Transform eye)
        {
            if(asleep) return;
            float dt=Time.unscaledDeltaTime;
            // The settings write the size of the chosen quality again whenever something is changed there, and a window can be pulled larger.
            bool other=pipeline.renderScale!=put;
            if(other) basis=pipeline.renderScale;
            if(other || tall!=Screen.height)
            {
                tall=Screen.height;
                lowest=Steps.Length-1;
                while(lowest>0 && (basis*Steps[lowest]<Least-.001f || basis*Steps[lowest]*tall<Lines)) lowest--;
                Put(Mathf.Min(step,lowest));
            }
            FrameTimingManager.CaptureFrameTimings();
            var turned=eye ? eye.rotation : last;
            bool quick=Quaternion.Angle(last,turned)>dt*140;
            last=turned;
            // One long frame says something about the disk, not about the card.
            if(dt>.2f || dt<=0 || FrameTimingManager.GetLatestTimings(1,latest)==0 || latest[0].gpuFrameTime<=0) return;
            if((ask-=dt)<=0) Beat();
            float k=1-Mathf.Exp(-dt*3);
            var t=latest[0];
            card=card<=0 ? (float)t.gpuFrameTime : Mathf.Lerp(card,(float)t.gpuFrameTime,k);
            work=Mathf.Lerp(work,(float)Math.Max(t.cpuMainThreadFrameTime,t.cpuRenderThreadFrameTime),k);
            pace=pace<=0 ? dt*1000 : Mathf.Lerp(pace,dt*1000,k);
            var state=CampaignState.Active;
            bool plays=state && state.session && state.session.Playing,menu=CampaignMenu.Open;
            // Behind a menu, before the game and in a window that has been left the card has other work than in the forest.
            bool counts=plays && !menu && Application.isFocused;
            if(counts && lived<30 && (lived+=dt)>=30) Say("after half a minute");
            int to=Decide(step,lowest,card,work,pace,beat,dt,quick || menu || !plays,counts);
            if(to==step) return;
            string what=to>step ? "smaller" : blind>0 ? "smaller did not help, back" : "larger";
            Put(to);
            Say(what);
        }

        // The step the picture should have now. Nothing but numbers from here on, so that it can be tested without a card.
        internal int Decide(int step,int lowest,float card,float work,float pace,float beat,float dt,bool unseen,bool counts)
        {
            blind-=dt;
            // With some drivers the time of the card may contain the waiting for the screen. Then it is always exactly the whole beat, however
            // small the picture is, and no picture comes late. Two steps through which that never changes prove it. Then the size comes back,
            // and for a quarter of an hour only pictures that do come late count.
            bool stuck=Mathf.Abs(card-beat)<beat*.06f && pace<beat*1.04f;
            if(!stuck) vain=0;
            if(vain>=2 && since>=3)
            {
                vain=0;
                blind=900;
                since=over=under=0;
                return Mathf.Max(0,step-2);
            }
            if(blind>0 && pace<beat*1.1f) card=beat*.7f;
            int way=Judge(card,work,beat,dt,unseen,counts);
            if(way==0 || way>0 && step>=lowest || way<0 && step<=0) return step;
            vain=stuck && way>0 ? vain+1 : 0;
            return step+way;
        }

        // 1 asks for a smaller picture, -1 for a larger one.
        int Judge(float card,float work,float beat,float dt,bool unseen,bool counts)
        {
            since+=dt;
            // What has been counted waits as long as a menu is open: that is the best moment for a step that is due.
            if(counts)
            {
                // A smaller picture does not make a slow processor quicker.
                bool fair=work<beat || work<card*1.1f;
                over=fair && card>beat*Busy ? over+dt : 0;
                under=fair && card<beat*Idle ? under+dt : 0;
            }
            bool less=over>=Patience,more=under>=Rest;
            // A moment in which nobody can see it is worth waiting for. The hot card waits four seconds, the finer picture a minute.
            if(!less && !more || since<Pause || !unseen && over<Patience+4 && under<Rest+60) return 0;
            since=over=under=0;
            return less ? 1 : -1;
        }

        void Beat()
        {
            ask=1;
            int beats=QualitySettings.vSyncCount;
            float rate=beats>0 ? (float)Screen.currentResolution.refreshRateRatio.value : 0;
            beat=rate>20 ? beats*1000/rate : 1000/60f;
        }

        void Put(int to)
        {
            step=to;
            pipeline.renderScale=basis*Steps[to];
            put=pipeline.renderScale;
            // The pipeline takes everything above .95 for the full size, but would send it through the filter all the same.
            bool small=put<.95f;
            pipeline.upscalingFilter=small ? UpscalingFilterSelection.FSR : filter;
            pipeline.fsrOverrideSharpness=small || ownSharp;
            pipeline.fsrSharpness=small ? Sharp : sharp;
        }

        void Say(string what)
        {
            string size=FormattableString.Invariant($"{put*Screen.height:0} of {Screen.height} lines, card {card:0.0} of {beat:0.0} ms");
            Debug.Log(FormattableString.Invariant($"Picture: {what}. {size}, processor {work:0.0} ms, a picture every {pace:0.0} ms"));
        }

        // The numbers belong to the project, in the editor they would stay changed.
        internal void Forget()
        {
            if(asleep) return;
            asleep=true;
            if(pipeline.renderScale==put) pipeline.renderScale=basis;
            pipeline.upscalingFilter=filter;
            pipeline.fsrOverrideSharpness=ownSharp;
            pipeline.fsrSharpness=sharp;
        }
    }
}
