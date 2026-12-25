using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // Talking in a campaign with friends. Hold V: heard around the speaker, and by the wolf. Hold B: heard in every radio as long as
    // the mast is on the air, and around the speaker as well.
    // Privacy: what the microphone hears is dropped unread unless one of the two keys is held. Sound goes only to the players who
    // may hear it, the server forgets a packet as soon as it is passed on, and nothing is ever written to a disk. A few words stay
    // in the memory of those who heard them, so that the forest can repeat them (CampaignVoice.Echo.cs). One switch ends that.
    internal sealed partial class CampaignVoice : MonoBehaviour
    {
        // Player to server, unreliable, 25 a second while a key is held.
        public struct Speak : NetworkMessage { public byte flags; public ushort order; public ArraySegment<byte> data; }
        // Server to the players who may hear it.
        public struct Heard : NetworkMessage { public uint who; public byte flags; public ushort order; public ArraySegment<byte> data; }
        // "I am ready to hear voices", from the dead also where they listen, and whether the forest has to leave him alone.
        public struct Ear : NetworkMessage { public Vector3 at; public bool shy; }

        const KeyCode NearKey=KeyCode.V,RadioKey=KeyCode.B;
        const float Clear=8,Gone=32,Reach=34,Whisper=9,Shout=24,Handset=6;
        const string Deaf="The microphone is silent. Check that it's on and that Windows lets the game use it.";
        enum Mode { Silent, Near, Radio, Hiss }

        // What the server knows about a player who talks or listens.
        sealed class Guest
        {
            internal NetworkIdentity identity;
            internal PlayerHealth health;
            internal PlayerController body;
            internal Vector3 ear;
            internal double last,noise;
            internal double tokens=Burst;
            internal float before=-100,loudest=-100;
            internal bool shy;
            // Players of whom his machine remembers nothing, and until when nobody asks again.
            internal readonly Dictionary<uint,double> unheard=new Dictionary<uint,double>();

            internal bool Here(NetworkConnectionToClient from)
            {
                if(!ReferenceEquals(identity,from.identity) || !health)
                {
                    identity=from.identity;
                    health=identity ? identity.GetComponent<PlayerHealth>() : null;
                    body=identity ? identity.GetComponent<PlayerController>() : null;
                }
                return health;
            }
        }
        const double Burst=40,PerSecond=30;

        // A voice that comes from somewhere, and what stands in its way.
        class Source
        {
            internal VoicePlace place;
            internal double look;
            internal bool blocked;
            internal float wall;
        }

        // Another player as this one hears him.
        sealed class Speaker : Source
        {
            internal uint id;
            internal PlayerHealth health;
            internal PlayerController body;
            internal readonly VoiceSeat seat=new VoiceSeat();
            internal VoiceMemory memory;
            internal double sound=-9,radio=-9,packet=-9;
            internal bool shy;

            internal Speaker() => place=seat;
        }

        static CampaignVoice active;

        CampaignState state;
        PlayerController player;
        PlayerHealth health;
        AudioSource source;
        AudioClip silence;
        AudioListener listener;
        readonly VoiceMixer mixer=new VoiceMixer();
        readonly VoiceMicrophone microphone=new VoiceMicrophone();
        readonly VoiceEncoder encoder=new VoiceEncoder();
        readonly VoiceDecoder decoder=new VoiceDecoder();
        readonly float[] packet=new float[VoiceFormat.Packet];
        readonly byte[] bytes=new byte[VoiceFormat.MaxBytes];
        readonly Speaker[] speakers=new Speaker[VoiceMixer.Seats];
        readonly Dictionary<NetworkConnectionToClient,Guest> guests=new Dictionary<NetworkConnectionToClient,Guest>();
        readonly List<NetworkConnectionToClient> gone=new List<NetworkConnectionToClient>();
        readonly RaycastHit[] hits=new RaycastHit[16];
        readonly Guest self=new Guest();

        bool allowed=true,sending,closing,onRadio,said,warned,hurried,air,broken;
        float volume=1;
        string chosen="";
        int crowd;
        ushort order;
        double now,nextCensus,company,started,sounded,closeAt,endAgain,nextAir,toldAt=-9,nextListener,nextPlay,rehearsal;
        bool rehearseRadio;
        byte endFlags;
        Vector3 told;
        volatile int cardRate;
        volatile bool rewire,failed;
        int sent,received;
        // What really left for the loudspeaker. Written by the audio thread, read by a test.
        volatile float output;
        volatile int blocks,cardChannels;

        // --- for the rest of the game ----------------------------------------------------------------------------------------

        internal static void Attach(CampaignState state,PlayerController player)
        {
            if(active)
            {
                // Off at once: at the end of the frame it would close the microphone that the new one has just opened.
                active.gameObject.SetActive(false);
                Destroy(active.gameObject);
                active=null;
            }
            if(!state || !player || !NetworkServer.active && !NetworkClient.active) return;
            // Asleep until everything is in place: the audio thread starts to ask as soon as the source plays.
            var go=new GameObject("Voice chat");
            go.SetActive(false);
            go.transform.SetParent(state.transform,false);
            var source=go.AddComponent<AudioSource>();
            var voice=go.AddComponent<CampaignVoice>();
            voice.state=state;
            voice.player=player;
            voice.health=player.GetComponent<PlayerHealth>();
            voice.source=source;
            source.playOnAwake=false;
            source.loop=true;
            source.spatialBlend=0;
            source.priority=0;
            source.dopplerLevel=0;
            source.bypassReverbZones=true;
            source.ignoreListenerPause=true;
            active=voice;
            go.SetActive(true);
        }

        // True while a player is heard, and for the own player while he is on and the microphone has something to say.
        internal static bool Talking(uint netId)
        {
            if(!active) return false;
            if(active.player && netId==active.player.netId)
                return active.sending && !active.closing && active.now-Math.Max(active.sounded,active.started)<.6;
            foreach(var speaker in active.speakers) if(speaker!=null && speaker.id==netId) return active.now-speaker.sound<.3;
            return false;
        }

        // Mirror closes the connection when a message arrives that nobody has asked for. So both sides listen from the first moment
        // of a session, and the server speaks only to those who have said that they are ready. Mirror forgets the handlers when the
        // session ends. They are not taken back earlier: a friend may still be talking.
        internal static void Serve()
        {
            NetworkServer.ReplaceHandler<Speak>(OnSpeak);
            NetworkServer.ReplaceHandler<Ear>(OnEar);
            NetworkServer.ReplaceHandler<Echoed>(OnEchoed);
        }

        internal static void Listen()
        {
            NetworkClient.ReplaceHandler<Heard>(OnHeard);
            NetworkClient.ReplaceHandler<Echo>(OnEcho);
            NetworkClient.ReplaceHandler<Unsaid>(OnUnsaid);
        }

        // For a test without people: a made up voice talks for some seconds.
        internal static void Rehearse(float seconds,bool radio)
        {
            if(!active) return;
            active.rehearsal=Time.unscaledTimeAsDouble+seconds;
            active.rehearseRadio=radio;
            active.microphone.Pretend(true);
        }

        // How loud all voices together have just been: 0 is silence, 1 the most there is.
        internal static float Output => active ? active.output : 0;
        internal static int Received => active ? active.received : 0;

        internal static string Report()
        {
            if(!active) return "no voice chat";
            int lost=0,late=0,skipped=0,kept=0;
            foreach(var speaker in active.speakers)
            {
                if(speaker==null) continue;
                var stream=speaker.seat.Stream;
                lost+=stream.Lost;
                late+=stream.Late;
                skipped+=stream.Skipped;
                if(speaker.memory!=null) kept+=speaker.memory.Count;
            }
            string sound=active.failed ? "failed" : "fine";
            return $"sent {active.sent}, received {active.received}, lost {lost}, late {late}, skipped {skipped}, sound {sound}, "+
                $"{active.blocks} blocks of {active.cardChannels} channels at {active.cardRate} Hz, now {active.output:0.000}, "+
                $"{kept} pieces kept, {active.echoes} repeated";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => active=null;

        static void OnSpeak(NetworkConnectionToClient from,Speak message) => Guarded(from,message);
        static void OnEar(NetworkConnectionToClient from,Ear message) { if(active) active.Admit(from,message); }
        static void OnEchoed(NetworkConnectionToClient from,Echoed message) { if(active) active.Answer(from,message); }
        static void OnUnsaid(Unsaid message) { if(active) active.Forgo(message.who); }

        // Mirror also closes the connection after an exception. A voice is not worth that.
        static void Guarded(NetworkConnectionToClient from,Speak message)
        {
            if(!active) return;
            try { active.Relay(from,message); }
            catch(Exception problem) { active.Complain(problem); }
        }

        static void OnHeard(Heard message)
        {
            if(!active) return;
            try { active.Receive(message); }
            catch(Exception problem) { active.Complain(problem); }
        }

        static void OnEcho(Echo message)
        {
            if(!active) return;
            try { active.Hearken(message); }
            catch(Exception problem) { active.Complain(problem); }
        }

        void Complain(Exception problem)
        {
            if(!broken) Debug.LogException(problem,this);
            broken=true;
        }

        // --- life ------------------------------------------------------------------------------------------------------------

        void OnEnable()
        {
            if(NetworkServer.active) Serve();
            if(NetworkClient.active) Listen();
            CampaignProfile.Changed+=Profile;
            AudioSettings.OnAudioConfigurationChanged+=NewCard;
            Profile();
            Wire();
            now=Time.unscaledTimeAsDouble;
        }

        void OnDisable()
        {
            CampaignProfile.Changed-=Profile;
            AudioSettings.OnAudioConfigurationChanged-=NewCard;
            microphone.Close();
        }

        void OnDestroy()
        {
            if(active==this) active=null;
            if(silence) Destroy(silence);
        }

        void Profile()
        {
            allowed=CampaignProfile.Voice;
            // Off means off in both directions: the settings hide the volume along with everything else.
            volume=allowed ? CampaignProfile.VoiceVolume : 0;
            chosen=CampaignProfile.Microphone ?? "";
            bool wants=!allowed || !CampaignProfile.Repeats;
            if(wants==shy) return;
            shy=wants;
            if(shy) foreach(var speaker in speakers) if(speaker!=null) speaker.memory=null;
            // The server is told in the next frame.
            toldAt=-9;
            nextCensus=0;
        }

        void NewCard(bool device) => rewire=true;

        // Another loudspeaker, headphones in or out: Unity stops every source and forgets clips that were made at run time.
        void Wire()
        {
            rewire=false;
            cardRate=AudioSettings.outputSampleRate;
            if(silence) Destroy(silence);
            // Two channels, or there would be no left and right to place a voice between.
            silence=AudioClip.Create("Voice chat",4096,2,cardRate,false);
            silence.SetData(new float[8192],0);
            source.clip=silence;
            source.Play();
        }

        // The audio thread. All voices are placed in space here instead of on a source per head: a source far away may be switched off
        // by Unity, and this way the whole path from the network to the ear can be tested outside the game.
        void OnAudioFilterRead(float[] data,int channels)
        {
            if(failed) return;
            try
            {
                Array.Clear(data,0,data.Length);
                mixer.Render(data,channels,cardRate);
                float top=output*.8f;
                foreach(float x in data) top=Math.Max(top,Math.Abs(x));
                output=top;
                cardChannels=channels;
                blocks++;
            }
            catch(Exception)
            {
                failed=true;
                output=0;
                Array.Clear(data,0,data.Length);
            }
        }

        void Update()
        {
            now=Time.unscaledTimeAsDouble;
            if(!state || !player || !NetworkClient.isConnected) return;
            if(rewire)
            {
                Wire();
                microphone.Look((float)now);
            }
            if(now>=nextPlay)
            {
                nextPlay=now+.5;
                if(!source.isPlaying) source.Play();
            }
            if(now>=nextCensus) Census();
            // A friend who drops out usually comes back, so the microphone waits a little for him. In an automatic test nobody is there
            // who could agree to a microphone. It uses the made up voice.
            microphone.Keep(allowed && now<company && !CampaignAutotest.Wanted,chosen,(float)now);
            Talk(Wish());
        }

        // Who is here. Seats are made before the first word, not during it.
        void Census()
        {
            nextCensus=now+.5;
            crowd=0;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p) continue;
                crowd++;
                if(p!=health && p.netId!=0) Find(p.netId,p);
            }
            if(crowd>1) company=now+10;
            for(int i=0;i<speakers.Length;i++)
            {
                var speaker=speakers[i];
                if(speaker==null) continue;
                if(speaker.health)
                {
                    if(!shy && !speaker.shy) speaker.memory??=new VoiceMemory();
                    continue;
                }
                speakers[i]=null;
                mixer[i]=null;
            }
            // Said again now and then: the first one may have reached a server that was not ready itself.
            if(!health || !health.IsDead) Tell(player.transform.position,false);
            if(!NetworkServer.active) return;
            gone.Clear();
            foreach(var connection in guests.Keys)
                if(!NetworkServer.connections.TryGetValue(connection.connectionId,out var known) || known!=connection) gone.Add(connection);
            foreach(var connection in gone) guests.Remove(connection);
        }

        Speaker Find(uint id,PlayerHealth who=null)
        {
            int free=-1;
            for(int i=0;i<speakers.Length;i++)
            {
                if(speakers[i]==null) { if(free<0) free=i; }
                else if(speakers[i].id==id && speakers[i].health) return speakers[i];
            }
            if(!who && NetworkClient.spawned.TryGetValue(id,out var identity) && identity) who=identity.GetComponent<PlayerHealth>();
            if(!who || free<0) return null;
            var speaker=new Speaker {id=id,health=who,body=who.GetComponent<PlayerController>()};
            speakers[free]=speaker;
            mixer[free]=speaker.seat;
            return speaker;
        }

        // --- speaking --------------------------------------------------------------------------------------------------------

        Mode Wish()
        {
            if(rehearsal>0)
            {
                if(now<rehearsal) return rehearseRadio && OnAir ? Mode.Radio : Mode.Near;
                rehearsal=0;
                microphone.Pretend(false);
            }
            bool near=Input.GetKey(NearKey),radio=Input.GetKey(RadioKey);
            if(!near && !radio)
            {
                said=warned=hurried=false;
                return Mode.Silent;
            }
            if(!Application.isFocused) return Mode.Silent;
            if(!health || health.IsDead)
            {
                Once("Ravens can't talk. The left button caws.");
                return Mode.Silent;
            }
            if(radio && !OnAir)
            {
                Once("Only static on the radio. Repair the radio mast.");
                return Mode.Hiss;
            }
            if(crowd<2) return Mode.Silent;
            if(!allowed)
            {
                Once("Voice chat is off. Turn it on in the settings.");
                return Mode.Silent;
            }
            if(!microphone.Works)
            {
                if(!hurried) microphone.Hurry((float)now);
                hurried=true;
                if(!microphone.Opening) Once(microphone.Found ? Deaf : "No microphone. Plug one in and press the key again.");
                return Mode.Silent;
            }
            return radio ? Mode.Radio : Mode.Near;
        }

        void Once(string text)
        {
            if(said) return;
            said=true;
            CampaignHud.Say(text);
        }

        // Asking the state builds a string, so not every frame.
        bool OnAir
        {
            get
            {
                if(now<nextAir) return air;
                nextAir=now+.25;
                return air=state.RadioOnAir;
            }
        }

        void Talk(Mode wish)
        {
            float time=(float)now;
            bool talks=wish==Mode.Near || wish==Mode.Radio;
            mixer.Hiss=wish==Mode.Hiss;
            if(talks)
            {
                closing=false;
                bool radio=wish==Mode.Radio;
                if(radio && (!sending || !onRadio)) mixer.Click();
                onRadio=radio;
                if(!sending)
                {
                    sending=true;
                    started=now;
                    sounded=0;
                    endAgain=0;
                    encoder.Clear();
                    microphone.Begin(time);
                }
                if(microphone.Mute && !warned)
                {
                    warned=true;
                    CampaignHud.Say(Deaf);
                }
            }
            else if(sending && !closing)
            {
                // The end of the last word is still on its way through the sound card, 60 ms are enough for it. What is said after the
                // key came up is nobody's business.
                closing=true;
                closeAt=now+(health && health.IsDead ? 0 : .06);
            }
            if(sending)
            {
                // Piece by piece: after a hitch there is more sound than the input chain has room for.
                while((!closing || now<closeAt) && microphone.Pump(time)) Pass();
                if(closing && now>=closeAt) Finish();
            }
            else if(endAgain>0 && now>=endAgain)
            {
                // The end is worth a second packet: without it the others wait a quarter of a second for more.
                endAgain=0;
                Send(endFlags,(ushort)(order-1),0);
            }
        }

        void Finish()
        {
            microphone.Input?.Finish();
            Pass();
            endFlags=onRadio ? (byte)(VoiceFormat.End|VoiceFormat.Radio) : VoiceFormat.End;
            Send(endFlags,order++,0);
            endAgain=now+.05;
            if(onRadio) mixer.Click();
            sending=closing=onRadio=false;
        }

        void Pass()
        {
            var input=microphone.Input;
            while(input!=null && input.Take(packet,out bool quiet))
            {
                int size=0;
                if(quiet) encoder.Skip(packet); else size=encoder.Encode(packet,bytes);
                if(size>0) sounded=now;
                // Silence is sent as such, in a few bytes. Then nobody takes it for a lost packet.
                Send(size>0 ? (byte)0 : VoiceFormat.Quiet,order++,size);
                // The wolf hears it on the server. This is only for the own noise meter.
                if(size>0 && !NetworkServer.active && decoder.Level(bytes,0,size,out float level))
                    Rouse(self,player.transform.position,level);
            }
        }

        void Send(byte flags,ushort number,int size)
        {
            if(!NetworkClient.isConnected) return;
            if(onRadio) flags|=VoiceFormat.Radio;
            sent++;
            NetworkClient.Send(new Speak {flags=flags,order=number,data=new ArraySegment<byte>(bytes,0,size)},Channels.Unreliable);
        }

        // The server sees where the living are. Only a raven has to say where he sits, and only when he has moved.
        void Tell(Vector3 at,bool raven)
        {
            if(now-toldAt<(raven && (at-told).sqrMagnitude>1 ? .25 : 4)) return;
            toldAt=now;
            told=at;
            NetworkClient.Send(new Ear {at=at,shy=shy});
        }

        // --- the server ------------------------------------------------------------------------------------------------------

        void Admit(NetworkConnectionToClient from,Ear message)
        {
            if(!guests.TryGetValue(from,out var guest)) guests[from]=guest=new Guest();
            // Broken numbers would make every distance true or false at random.
            float size=message.at.sqrMagnitude;
            guest.ear=float.IsNaN(size) || float.IsInfinity(size) ? Vector3.zero : message.at;
            Spare(from,guest,message.shy);
        }

        // Decides who hears a packet. The client says only what he sounds like and which key he holds.
        void Relay(NetworkConnectionToClient from,Speak message)
        {
            if(!guests.TryGetValue(from,out var guest) || !guest.Here(from) || guest.health.IsDead) return;
            double time=Time.unscaledTimeAsDouble;
            guest.tokens=Math.Min(Burst,guest.tokens+(time-guest.last)*PerSecond);
            guest.last=time;
            if(guest.tokens<1) return;
            guest.tokens--;

            int size=message.data.Count;
            byte flags=(byte)(message.flags&(VoiceFormat.Radio|VoiceFormat.End|VoiceFormat.Quiet));
            bool sound=(flags&(VoiceFormat.End|VoiceFormat.Quiet))==0;
            float level=-100;
            if(sound ? !decoder.Level(message.data.Array,message.data.Offset,size,out level) : size>0) return;
            if((flags&VoiceFormat.Radio)!=0 && !OnAir) flags&=unchecked((byte)~VoiceFormat.Radio);
            if(guest.shy) flags|=VoiceFormat.Shy;
            if(sound) Rouse(guest,guest.health.transform.position,level);

            var mouth=Mouth(guest.health,guest.body);
            foreach(var pair in guests)
            {
                var other=pair.Value;
                if(pair.Key==from || !pair.Key.isReady || !other.Here(pair.Key)) continue;
                bool dead=other.health.IsDead;
                var ear=dead ? other.ear : Mouth(other.health,other.body);
                bool near=(ear-mouth).sqrMagnitude<Reach*Reach;
                // The dead have no radio, but they may sit on the shoulder of somebody who has.
                bool radio=(flags&VoiceFormat.Radio)!=0 && (!dead || BesideRadio(ear,guest.health));
                if(!near && !radio) continue;
                pair.Key.Send(new Heard
                {
                    who=from.identity.netId,
                    flags=radio ? flags : (byte)(flags&~VoiceFormat.Radio),
                    order=message.order,
                    data=message.data
                },Channels.Unreliable);
            }
        }

        static bool BesideRadio(Vector3 ear,PlayerHealth speaker)
        {
            foreach(var p in PlayerHealth.AllPlayers)
                if(p && p!=speaker && !p.IsDead && (p.transform.position+Vector3.up-ear).sqrMagnitude<(Handset+1)*(Handset+1)) return true;
            return false;
        }

        // The wolf hears a voice as far as it was loud. The level comes from the sound itself, so nobody can shout and claim to whisper.
        void Rouse(Guest guest,Vector3 at,float level)
        {
            double time=Time.unscaledTimeAsDouble;
            // The first word is listened to for a moment before it counts.
            if(time-guest.noise>1.5) { guest.noise=time+.12; guest.loudest=guest.before=-100; }
            // Two packets in a row, so that a knock against the microphone is no shout.
            guest.loudest=Mathf.Max(guest.loudest,Mathf.Min(level,guest.before));
            guest.before=level;
            if(time<guest.noise) return;
            guest.noise=time+.6;
            // Breath is no noise.
            if(guest.loudest>-46)
            {
                float loud=Mathf.InverseLerp(-36,-8.5f,guest.loudest);
                NoiseSystem.EmitNoise(at,Mathf.Lerp(Whisper,Shout,loud*loud),"Voice");
            }
            guest.loudest=-100;
        }

        // --- listening -------------------------------------------------------------------------------------------------------

        void Receive(Heard message)
        {
            if(!player || message.who==player.netId) return;
            var speaker=Find(message.who);
            if(speaker==null) return;
            received++;
            byte flags=(byte)(message.flags&(VoiceFormat.Radio|VoiceFormat.End|VoiceFormat.Quiet|VoiceFormat.Shy));
            var stream=speaker.seat.Stream;
            var span=stream.Open(message.order,now);
            if(span==null) return;
            speaker.packet=now;
            if((flags&(VoiceFormat.End|VoiceFormat.Quiet))==0)
            {
                if(decoder.Decode(message.data.Array,message.data.Offset,message.data.Count,span)) speaker.sound=now;
                else flags|=VoiceFormat.Quiet;
            }
            if((flags&VoiceFormat.Radio)!=0) speaker.radio=now;
            Remember(speaker,message.order,flags,span);
            stream.Close(flags);
        }

        // After the cameras have moved.
        void LateUpdate()
        {
            if(!state || !player) return;
            if(failed && !broken)
            {
                broken=true;
                Debug.LogError("The voice chat stopped: an error on the audio thread.",this);
            }
            var ear=Listener();
            if(!ear) return;
            Vector3 at=ear.position,right=ear.right,ahead=ear.forward;
            bool dead=health && health.IsDead;
            if(dead && NetworkClient.isConnected) Tell(at,true);
            float left=0,other=0;
            foreach(var speaker in speakers)
            {
                if(speaker==null || !speaker.health) continue;
                var mouth=Mouth(speaker.health,speaker.body);
                var way=mouth-at;
                float far=way.magnitude,side=Side(way,right,far);
                if(now-speaker.packet<1.5) Hear(speaker,1,at,way,far,side,ahead);
                speaker.seat.Noise=Mathf.Clamp01(far/1000);
                // Somebody else's handset nearby is heard too, but not the one that is being spoken into.
                if(far>=Handset || speaker.health.IsDead || now-speaker.radio<.5) continue;
                float near=1-far/Handset,level=(dead ? .55f*near : .06f)*near*volume;
                left+=level*(1-side*.6f);
                other+=level*(1+side*.6f);
            }
            mixer.Handset=dead ? 0 : volume;
            mixer.OthersLeft=left;
            mixer.OthersRight=other;
            if(forest.place!=null) Haunted(at,right,ahead);
        }

        static float Side(Vector3 way,Vector3 right,float far) =>
            far>.01f ? Vector3.Dot(way,right)/far*Mathf.Clamp01(far/1.2f) : 0;

        // Clear up to 8 m, gone at 32, duller with every step and behind a wall.
        void Hear(Source voice,float level,Vector3 at,Vector3 way,float far,float side,Vector3 ahead)
        {
            bool first=now-voice.look>1;
            if(now>=voice.look && far<Reach)
            {
                voice.look=now+.2;
                voice.blocked=Blocked(at,way,far,out _);
            }
            float wall=voice.blocked ? 1 : 0;
            voice.wall=first ? wall : Mathf.MoveTowards(voice.wall,wall,Time.unscaledDeltaTime*4);
            float loud=far<Clear ? Mathf.Lerp(1,.62f,Mathf.InverseLerp(1.5f,Clear,far))
                : .62f*Mathf.Pow(Mathf.InverseLerp(Gone,Clear,far),1.7f);
            // 12 kHz beside him, 1.8 kHz at the edge.
            float treble=12000*Mathf.Pow(.15f,Mathf.InverseLerp(3,Gone,far));
            float behind=far>.5f ? Mathf.Max(0,-Vector3.Dot(way,ahead)/far) : 0;
            treble*=1-.35f*behind;
            treble=Mathf.Lerp(treble,Mathf.Min(treble,1100),voice.wall);
            var place=voice.place;
            place.Near=1.5f*level*volume*loud*Mathf.Lerp(1,.42f,voice.wall);
            place.Treble=treble;
            place.Side=side;
        }

        // A wall or a hill. Trunks and stones share one mesh per piece of forest and stop no voice. Nor do poles, things and anybody
        // who stands between: those are capsules, bodies or small.
        bool Blocked(Vector3 from,Vector3 way,float far,out bool trunk)
        {
            trunk=false;
            if(far<.5f) return false;
            int count=Physics.RaycastNonAlloc(from,way/far,hits,far-.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=hits[i].collider;
                if(hit is TerrainCollider) return true;
                if(hit is CharacterController || hit is CapsuleCollider || hit.attachedRigidbody) continue;
                if(hit is MeshCollider && hit.TryGetComponent<WorldChunk>(out _)) { trunk=true; continue; }
                var size=hit.bounds.size;
                if(Mathf.Max(size.x,Mathf.Max(size.y,size.z))>1.6f) return true;
            }
            return false;
        }

        static Vector3 Mouth(PlayerHealth who,PlayerController body) =>
            who.transform.position+Vector3.up*(body && body.IsCrouching ? 1.05f : 1.5f);

        // The dead may look through another camera.
        Transform Listener()
        {
            if(listener && listener.isActiveAndEnabled) return listener.transform;
            if(now<nextListener) return null;
            nextListener=now+.5;
            foreach(var one in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if(one.isActiveAndEnabled) { listener=one; return one.transform; }
            return null;
        }
    }
}
