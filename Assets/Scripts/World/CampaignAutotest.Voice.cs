using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Two games: the voice chat, and the forest that repeats it. CampaignAutotest.Net.cs calls HostTalks and GuestTalks.
    internal sealed partial class CampaignAutotest
    {
        // A made up voice talks on one side. What counts is what leaves for the loudspeaker on the other. In a test the game opens
        // no microphone.
        IEnumerator HostTalks()
        {
            yield return Says("host",false);
            int noises=0;
            float widest=0;
            void Noted(Vector3 at,float radius,string tag)
            {
                if(tag!="Voice" || Vector3.Distance(at,Friend.transform.position)>3) return;
                noises++;
                widest=Mathf.Max(widest,radius);
            }
            NoiseSystem.OnNoiseEmitted+=Noted;
            try { yield return Hears("guest",true); }
            finally { NoiseSystem.OnNoiseEmitted-=Noted; }
            Check("the wolf can hear him, too",noises>=3 && widest>=9 && widest<=24,$"{noises} times, up to {widest:0.0} m");
            yield return Says("headphones",false);
            yield return Hears("far",false);
            string mast=State.Key(Kind.Radio,"mast");
            State.TestLevel(mast,Day.CurrentDay);
            yield return Hears("radio",true);
            State.TestLevel(mast,0);
            yield return Hears("mast-off",false);
            // The guest is still alone out there: the forest says something of the host's to him.
            yield return Meet("alone",60);
            CampaignVoice.Haunt(Friend.netId,Me.netId,Friend.transform.position+new Vector3(20,1.3f,0));
            yield return Meet("repeated",60);
        }

        IEnumerator GuestTalks()
        {
            var before=Me.transform.position;
            yield return Hears("host",true);
            yield return Says("guest",false);
            // Headphones in or out stop every sound of the game. The voice has to come back.
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            yield return Rest(1);
            yield return Hears("headphones",true);
            // Out of earshot only the radio helps, and only while the mast works.
            var home=State.Home.transform.position;
            Vector3 away=default;
            Need("there is ground 60 m away",Enumerable.Range(0,24).Any(i=>
                State.Ground(home+Quaternion.Euler(0,i*15,0)*Vector3.forward*60,out away)));
            Warp(away);
            yield return Rest(3);
            yield return Says("far",false);
            yield return Soon("the mast works here, too",20,()=>State.RadioOnAir);
            yield return Says("radio",true);
            yield return Soon("and is silent again",20,()=>!State.RadioOnAir);
            yield return Says("mast-off",true);
            // Words of the host once more, from the forest. No sign shows over his name.
            uint who=Friend.netId;
            float loudest=0;
            bool icon=false;
            Flag("alone");
            for(double end=Real+8;Real<end;)
            {
                loudest=Mathf.Max(loudest,CampaignVoice.Output);
                icon|=CampaignVoice.Talking(who);
                yield return null;
            }
            Measure("voice forest",loudest);
            Check("the forest repeats him without a sign",loudest>.01f && !icon && CampaignVoice.Fooled,
                FormattableString.Invariant($"loudest {loudest:0.000}, icon {icon}. ")+CampaignVoice.Report());
            Flag("repeated");
            if(State.Ground(before,out var floor)) Warp(floor);
            yield return Rest(2);
        }

        IEnumerator Says(string word,bool radio)
        {
            yield return Meet(word+"-ear",60);
            CampaignVoice.Rehearse(4,radio);
            float own=0;
            for(double end=Real+3;Real<end;) { own=Mathf.Max(own,CampaignVoice.Output); yield return null; }
            // On the radio he hears his own key click.
            if(!radio) Check("nobody hears himself",own<.002f,own);
            yield return Meet(word+"-over",60);
        }

        IEnumerator Hears(string word,bool audible)
        {
            uint who=Friend.netId;
            int from=CampaignVoice.Received;
            float loudest=0;
            bool icon=false;
            Flag(word+"-ear");
            for(double end=Real+5;Real<end;)
            {
                loudest=Mathf.Max(loudest,CampaignVoice.Output);
                icon|=CampaignVoice.Talking(who);
                yield return null;
            }
            int packets=CampaignVoice.Received-from;
            string seen=FormattableString.Invariant($"loudest {loudest:0.000}, {packets} packets, icon {icon}. ")+CampaignVoice.Report();
            Measure("voice "+word,loudest);
            if(audible) Check("he is heard: "+word,loudest>.03f && packets>60 && icon,seen);
            else Check("nothing is heard: "+word,loudest<.002f && packets==0 && !icon,seen);
            yield return Soon("then it is quiet",10,()=>CampaignVoice.Output<.002f && !CampaignVoice.Talking(who));
            Flag(word+"-over");
        }
    }
}
