using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // The forest repeats you. While a friend talks with V, the machines of the others remember a few of his words. On some nights
    // the server picks somebody who is alone, and his machine lets him hear such words once more: from where the wolf is, and not
    // quite right. No sign appears over the friend's name, so whoever looks can tell.
    // Privacy: the words are kept in memory only (CampaignVoice.Memory.cs), nobody keeps his own, and the server never has any.
    // Who switches it off in the settings is remembered by nobody, and what the others had of him is dropped at once.
    internal sealed partial class CampaignVoice
    {
        // Server to one listener: now he hears this player there.
        public struct Echo : NetworkMessage { public uint who; public Vector3 at; }
        // His answer. No means that his machine remembers nothing, and the chance is not used up.
        public struct Echoed : NetworkMessage { public uint who; public bool heard; }
        // Server to the others: nobody may remember this player.
        public struct Unsaid : NetworkMessage { public uint who; }

        // A friend's voice is gone at 32 m and lost in the wind a good deal earlier. The forest is not louder than he is.
        const float Nearest=18,Farthest=23,Alone=25,Apart=40,Range=250;
        const int PerNight=2;
        const double Old=45;

        // The server.
        int night=-1,chances;
        float pause;
        uint missed;
        NetworkConnectionToClient lonely;

        // The listener. Shy: he wants no part in it.
        readonly Source forest=new Source();
        Vector3 spot;
        double borrowed,faded=-99;
        int echoes;
        bool shy;

        // For the hint to newcomers: true for a while after the forest has spoken to this player.
        internal static bool Fooled => active && active.now-active.faded is > 2 and < 20;

        // --- the server ------------------------------------------------------------------------------------------------------

        // Once per frame of the night.
        internal static void Haunt(float dt)
        {
            if(!active || !NetworkServer.active) return;
            // Whatever goes wrong in here, the night has to go on.
            try { active.Lurk(dt); }
            catch(System.Exception problem) { active.Complain(problem); }
        }

        // For a test: at once, without looking who is alone.
        internal static void Haunt(uint listener,uint who,Vector3 at)
        {
            if(!active || !NetworkServer.active) return;
            foreach(var to in active.guests.Keys) if(to.identity && to.identity.netId==listener) active.Ask(to,who,at);
        }

        void Lurk(float dt)
        {
            float length=state.Clock.CurrentPhaseDuration;
            if(night!=state.Clock.CurrentDay)
            {
                night=state.Clock.CurrentDay;
                chances=night>=2 ? PerNight : 0;
                pause=Random.Range(.12f,.4f)*length;
            }
            if(chances<1 || (pause-=dt)>0) return;
            // Nobody is alone? Perhaps in a moment.
            pause=2;
            int pairs=0;
            uint who=0;
            var way=Vector3.zero;
            NetworkConnectionToClient to=null;
            foreach(var one in guests)
            {
                if(!Lonely(one.Key,one.Value,out var toWolf)) continue;
                foreach(var other in guests)
                {
                    if(!Missed(one.Value,other.Key,other.Value) || Random.Range(0,++pairs)>0) continue;
                    to=one.Key;
                    who=other.Key.identity.netId;
                    way=toWolf;
                }
            }
            if(to==null || !Spot(guests[to],way,out var at)) return;
            chances--;
            pause=Random.Range(.25f,.5f)*length;
            Ask(to,who,at);
        }

        void Ask(NetworkConnectionToClient to,uint who,Vector3 at)
        {
            lonely=to;
            missed=who;
            to.Send(new Echo {who=who,at=at});
        }

        void Answer(NetworkConnectionToClient from,Echoed message)
        {
            if(from!=lonely || message.who!=missed) return;
            lonely=null;
            if(message.heard) return;
            chances=Mathf.Min(chances+1,PerNight);
            pause=3;
            // They may still talk to each other tonight.
            if(guests.TryGetValue(from,out var guest)) guest.unheard[missed]=Time.unscaledTimeAsDouble+60;
        }

        // Alive, nobody near him, under the open sky or at the door of the cabin, not talking himself, and a wolf is about.
        bool Lonely(NetworkConnectionToClient who,Guest guest,out Vector3 way)
        {
            way=default;
            if(guest.shy || !who.isReady || !guest.Here(who) || guest.health.IsDead || Time.unscaledTimeAsDouble-guest.last<3) return false;
            var at=guest.health.transform.position;
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p!=guest.health && !p.IsDead && (p.transform.position-at).sqrMagnitude<Alone*Alone) return false;
            float best=Range*Range;
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf || !wolf.IsActiveInWorld || wolf.IsAsleep) continue;
                var there=wolf.transform.position-at;
                // So close it has better things to do.
                if(there.sqrMagnitude<Nearest*Nearest) return false;
                if(wolf.IsChasingPlayer || wolf.CurrentState==WerewolfState.Stunned || there.sqrMagnitude>=best) continue;
                best=there.sqrMagnitude;
                way=there;
            }
            way.y=0;
            if(way==Vector3.zero || !state.Scenery.Sheltered(at)) return way!=Vector3.zero;
            if(!state.devices.TryGetValue(state.Home.Socket("door"),out var door) || !door) return false;
            if((door.transform.position-at).sqrMagnitude>4*4) return false;
            // From in there only the side of the door counts, and only while it is open: Spot looks for a free line.
            var yard=door.transform.position-state.Home.transform.position;
            yard.y=0;
            if(Vector3.Angle(way,yard)>40) way=yard;
            return true;
        }

        // Alive, far away, silent right now, and not known to be a stranger to this listener.
        static bool Missed(Guest listener,NetworkConnectionToClient who,Guest guest)
        {
            double time=Time.unscaledTimeAsDouble;
            if(guest==listener || guest.shy || !guest.Here(who) || guest.health.IsDead || time-guest.last<3) return false;
            if((guest.health.transform.position-listener.health.transform.position).sqrMagnitude<Apart*Apart) return false;
            return !listener.unheard.TryGetValue(who.identity.netId,out double until) || time>until;
        }

        // Towards the wolf, if possible behind a trunk. Never behind a hill or a house, where he would hear nothing.
        bool Spot(Guest guest,Vector3 way,out Vector3 at)
        {
            at=default;
            bool found=false;
            var ear=Mouth(guest.health,guest.body);
            way.Normalize();
            for(int i=0;i<11;i++)
            {
                // Straight on, then to both sides in turn, further each time.
                var turn=Quaternion.Euler(0,(i+1)/2*(i%2==0 ? -7 : 7),0);
                if(!state.Ground(ear+turn*way*Random.Range(Nearest,Farthest),out var place)) continue;
                place.y+=1.3f;
                var line=place-ear;
                if(Blocked(ear,line,line.magnitude,out bool trunk) || found && !trunk) continue;
                at=place;
                found=true;
                if(trunk) break;
            }
            return found;
        }

        // The others hear it from the server as soon as he has changed his mind.
        void Spare(NetworkConnectionToClient from,Guest guest,bool wants)
        {
            if(wants && !guest.shy && guest.Here(from))
                foreach(var to in guests.Keys)
                    if(to!=from && to.isReady) to.Send(new Unsaid {who=from.identity.netId});
            guest.shy=wants;
        }

        // --- the listener ----------------------------------------------------------------------------------------------------

        // Part of what he hears anyway. The radio is not for the forest.
        void Remember(Speaker speaker,ushort number,byte flags,float[] span)
        {
            speaker.shy=(flags&VoiceFormat.Shy)!=0;
            if(speaker.shy) speaker.memory=null;
            if(speaker.memory==null) return;
            if((flags&(VoiceFormat.End|VoiceFormat.Quiet|VoiceFormat.Radio))==0) speaker.memory.Add(span,number,now);
            else speaker.memory.Skip((flags&VoiceFormat.Quiet)!=0,number,now);
        }

        void Forgo(uint who)
        {
            foreach(var speaker in speakers)
            {
                if(speaker==null || speaker.id!=who) continue;
                speaker.shy=true;
                speaker.memory=null;
            }
        }

        void Hearken(Echo message)
        {
            bool heard=false;
            if(!shy && volume>0 && forest.place==null && health && !health.IsDead)
                foreach(var speaker in speakers)
                {
                    if(speaker==null || speaker.id!=message.who) continue;
                    // In a test nobody waits until the words are old.
                    var words=speaker.memory?.Recall(now,CampaignAutotest.Wanted ? 1 : Old,Random.value);
                    if(words==null) break;
                    heard=true;
                    echoes++;
                    borrowed=now;
                    spot=message.at;
                    forest.place=words;
                    forest.look=-9;
                }
            NetworkClient.Send(new Echoed {who=message.who,heard=heard});
        }

        // Like a friend who stands there, a little quieter.
        void Haunted(Vector3 at,Vector3 right,Vector3 ahead)
        {
            var words=(VoiceEcho)forest.place;
            // Without a sound card nobody takes the words away.
            if(words.Done || now-borrowed>6)
            {
                forest.place=mixer.Echo=null;
                faded=now;
                return;
            }
            var way=spot-at;
            float far=way.magnitude;
            Hear(forest,.8f,at,way,far,Side(way,right,far),ahead);
            // Only now does the audio thread get to see it: it begins where it is, not in front of him.
            mixer.Echo=words;
        }
    }
}
