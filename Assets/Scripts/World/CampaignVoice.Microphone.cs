using System;
using UnityEngine;

namespace DebtHunt.World
{
    // The microphone of this computer. It survives a missing device, a refusal by Windows, a pulled cable and a change of the
    // chosen one. Opening it holds the game up for a moment, so it is opened once and then keeps running.
    // Until a key is held nothing is read from it: its own buffer of two seconds simply overwrites itself.
    internal sealed class VoiceMicrophone
    {
        const int Seconds=2;
        const float First=.5f;
        AudioClip clip;
        VoiceInput input;
        string device,asked,name;
        float[] sound;
        int rate,channels,chunk,frames,at,seen,heard;
        float moved,again,pause=First,most,tried=-9,opened;
        // A made up voice for tests on a computer without a microphone.
        float actor,spoken;

        internal VoiceInput Input => input;
        internal bool Works => actor>0 || clip;
        // It is about to be opened, for the first time or once more.
        internal bool Opening { get; private set; }=true;
        // Windows knows a microphone, whether it can be opened or not.
        internal bool Found { get; private set; }
        // A second of perfect silence is no room, however quiet. Windows hands out zeros when it does not let the game listen.
        internal bool Mute => actor<=0 && heard>rate && most<1e-6f;

        // Every frame. Chosen is the name from the settings, empty for the usual device.
        internal void Keep(bool wanted,string chosen,float now)
        {
            if(actor>0) return;
            if(!wanted || asked!=chosen)
            {
                Close();
                again=0;
                pause=First;
                Opening=true;
                if(!wanted) return;
            }
            if(!clip)
            {
                if(now>=again) Open(chosen,now);
                return;
            }
            int position=Microphone.GetPosition(device);
            if(position!=seen)
            {
                seen=position;
                moved=now;
                if(now-opened>10) pause=First;
            }
            // A pulled cable is not reported, the position just stops. Neither is a device that another program took.
            else if(now-moved>1) Fail(now);
        }

        // Somebody wants to talk and there is nothing to talk into. Perhaps one was plugged in since the last attempt.
        internal void Hurry(float now)
        {
            if(now<tried+1) return;
            again=now;
            Opening=true;
        }

        // Other headphones often bring another microphone. It is opened again only if it really is another one: a wireless headset
        // changes its sound as soon as its microphone opens, and would never come to rest. If the old one died, Keep notices.
        internal void Look(float now)
        {
            if(actor>0 || !clip || Pick(asked)==name) return;
            Close();
            again=now+.3f;
            Opening=true;
        }

        // The usual one of the computer comes first in the list.
        static string Pick(string chosen)
        {
            var all=Microphone.devices;
            return all.Length==0 ? null : Array.IndexOf(all,chosen)>=0 ? chosen : all[0];
        }

        void Open(string chosen,float now)
        {
            asked=chosen;
            tried=opened=now;
            long before=System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                name=Pick(chosen);
                Found=name!=null;
                if(!Found) { Fail(now); return; }
                device=name==chosen ? name : null;
                Microphone.GetDeviceCaps(device,out int least,out int most);
                // Two zeros mean that every rate will do.
                int wanted=most<=0 ? 48000 : Mathf.Clamp(48000,least,most);
                clip=Microphone.Start(device,true,Seconds,wanted);
                if(!clip || clip.frequency<4000) { Fail(now); return; }
                if(input==null || rate!=clip.frequency || channels!=clip.channels)
                {
                    rate=clip.frequency;
                    channels=clip.channels;
                    input=new VoiceInput(rate,channels);
                }
                frames=clip.samples;
                chunk=rate/100;
                sound=new float[chunk*channels];
                seen=-1;
                // Some headsets need a second or two before the first sound arrives.
                moved=now+2;
                Opening=false;
                // The game stood still for this long. Without the name of the device: people name them after themselves.
                double took=(System.Diagnostics.Stopwatch.GetTimestamp()-before)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                Debug.Log($"Microphone open: {rate} Hz, {channels} channels, {took:0} ms");
                // Another microphone may have been chosen in the middle of a word.
                Begin(now);
            }
            catch(Exception problem)
            {
                Debug.LogWarning("Microphone: "+problem.Message);
                Fail(now);
            }
        }

        void Fail(float now)
        {
            Close();
            Opening=false;
            // The scrap of a word that was on its way is not worth hearing now.
            input?.Begin();
            // Looking for devices costs a moment each time. After a few attempts only a key press starts another one.
            again=pause>20 ? float.MaxValue : now+pause;
            pause*=2;
        }

        internal void Close()
        {
            if(!clip) return;
            Microphone.End(device);
            UnityEngine.Object.Destroy(clip);
            clip=null;
        }

        // A key goes down. Only sound from now on counts, not what the device heard before.
        internal void Begin(float now)
        {
            heard=0;
            most=0;
            spoken=now;
            input?.Begin();
            if(clip) at=(Mathf.Max(0,Microphone.GetPosition(device))/chunk+1)*chunk%frames;
        }

        // Hands over the next 10 ms, false if they are not there yet.
        internal bool Pump(float now)
        {
            if(actor>0) return Act(now);
            if(!clip) return false;
            int position=Microphone.GetPosition(device),ready=position-at;
            // A device that has stopped says 0. What lies there was heard long before the key went down.
            if(position==0 && !Microphone.IsRecording(device)) return false;
            if(ready<-frames/2) ready+=frames; else if(ready>frames/2) ready-=frames;
            // After a long pause of the game the old sound is worth nothing, or it is not even clear how old it is.
            if(ready<-2*chunk || ready>rate*.4f)
            {
                at=((position-rate/10)/chunk*chunk+frames)%frames;
                ready=(position-at+frames)%frames;
            }
            if(ready<chunk || !clip.GetData(sound,at)) return false;
            foreach(float x in sound) most=Math.Max(most,Math.Abs(x));
            heard+=chunk;
            at=(at+chunk)%frames;
            input.Add(sound,chunk);
            return true;
        }

        // --- test voice -----------------------------------------------------------------------------------------------------

        internal void Pretend(bool on)
        {
            Close();
            actor=on ? 1 : 0;
            input=null;
            if(!on) return;
            rate=48000;
            channels=1;
            chunk=480;
            sound=new float[chunk];
            input=new VoiceInput(rate,channels);
        }

        // Buzzing vowels with pauses, loud and quiet like a sentence.
        bool Act(float now)
        {
            // After a long pause of the game the old sound is dropped here, too.
            if(now-spoken>.4f) spoken=now-.1f;
            if(spoken>=now) return false;
            for(int i=0;i<chunk;i++)
            {
                float t=spoken+i/(float)rate,pitch=130+25*Mathf.Sin(t*2.1f),sum=0,part=Mathf.Repeat(t,1.4f);
                actor+=pitch/rate;
                if(actor>2) actor-=1;
                for(int k=1;k<20;k++) sum+=Mathf.Sin(2*Mathf.PI*k*actor)/(1+Mathf.Abs(k*pitch-600-250*Mathf.Sin(t*5))*.012f);
                sound[i]=part<1 ? sum*.06f*(.6f+.4f*Mathf.Sin(t*17)) : 0;
            }
            spoken+=.01f;
            input.Add(sound,chunk);
            return true;
        }
    }
}
