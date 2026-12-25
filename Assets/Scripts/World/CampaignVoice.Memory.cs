using System;

namespace DebtHunt.World
{
    // A few words of one friend, for the forest to repeat. They are cut where he paused, so that they begin and end cleanly.
    // They live in this object only: never written to a disk, never sent to anybody, gone with the campaign.
    internal sealed class VoiceMemory
    {
        // All lengths in blocks of 10 ms.
        const int Longest=180,Shortest=50,Pause=11,Natural=16,Before=3,After=5,Full=240;
        const int Pieces=8,Block=VoiceFormat.Block;
        const float Spoken=.004f,Faint=.00025f;

        sealed class Piece
        {
            internal readonly short[] Sound=new short[Longest*Block];
            internal int Length,Ends;
            internal double Said;
        }

        readonly Piece[] pieces=new Piece[Pieces];
        // What he is saying now, how strong each block of it is, and where the words in it are. The gap at i lies before word i.
        readonly float[] take=new float[(Full+1)*Block],power=new float[Full+1];
        readonly int[] starts=new int[32],ends=new int[32],gaps=new int[33];
        int filled,lead;
        bool running,torn=true;
        ushort next;
        double kept=-99;

        internal VoiceMemory()
        {
            for(int i=0;i<Pieces;i++) pieces[i]=new Piece();
        }

        internal int Count
        {
            get
            {
                int n=0;
                foreach(var p in pieces) if(p.Length>0) n++;
                return n;
            }
        }

        // One packet of a sentence. It overlaps with the next one by a block, so its last block waits.
        internal void Add(float[] span,ushort order,double now)
        {
            // Something is missing in between: the words on both sides of the hole may be broken.
            if(order!=next)
            {
                Stop(now);
                torn=true;
            }
            if(!running)
            {
                running=true;
                filled=0;
                lead=torn ? 0 : Natural;
                Array.Clear(take,0,Block);
            }
            next=(ushort)(order+1);
            int at=filled*Block;
            for(int i=0;i<Block;i++) take[at+i]+=span[i];
            Array.Copy(span,Block,take,at+Block,VoiceFormat.Packet);
            for(int i=0;i<VoiceFormat.Packet;i+=Block) Weigh();
            if(filled>Full-4) Cut(now);
        }

        // A packet without speech. After silence a word begins at its beginning. The key and the radio may cut into one.
        internal void Skip(bool silence,ushort order,double now)
        {
            Stop(now);
            next=(ushort)(order+1);
            torn=!silence;
        }

        void Stop(double now)
        {
            if(!running) return;
            running=false;
            Weigh();
            Cut(now);
        }

        void Weigh()
        {
            float sum=0;
            for(int i=filled*Block,end=i+Block;i<end;i++) sum+=take[i]*take[i];
            power[filled++]=sum/Block;
        }

        // Finds the words, and keeps as many in a row as fit.
        void Cut(double now)
        {
            float top=0,low=1,sum=0;
            for(int i=0;i<filled;i++)
            {
                sum+=power[i];
                if(i<4) continue;
                top=Math.Max(top,sum/5);
                low=Math.Min(low,sum/5);
                sum-=power[i-4];
            }
            // Silence begins 23 dB below the loudest syllable, in a noisy room a little above the noise.
            float floor=Math.Max(Math.Clamp(low*2.5f,top*.005f,top*.05f),1e-6f);
            int count=0,silent=lead;
            for(int i=0;i<filled;i++)
            {
                if(power[i]<floor) { silent++; continue; }
                if(count==0 || silent>=Pause)
                {
                    gaps[count]=silent;
                    starts[count++]=i;
                }
                ends[count-1]=i+1;
                silent=0;
            }
            gaps[count]=silent;
            // Without a pause before or after it, it is only a part of a word.
            int word=count>0 && gaps[0]<Pause ? 1 : 0,last=gaps[count]<Pause ? count-1 : count;
            while(word<last)
            {
                int best=-1,most=0;
                for(int to=word;to<last;to++)
                {
                    int length=ends[to]-starts[word]+Before+After,worth=length+10*Math.Min(gaps[to+1],Natural);
                    if(length>Longest) break;
                    if(length<Shortest || worth<most) continue;
                    most=worth;
                    best=to;
                }
                if(best<0) { word++; continue; }
                Keep(Math.Max(0,starts[word]-Before),Math.Min(filled,ends[best]+After),
                    (gaps[word]>=Natural ? 1 : 0)+(gaps[best+1]>=Natural ? 1 : 0),floor,now);
                word=best+1;
            }
            if(!running) return;
            // The word he is in the middle of begins the next take, unless it is too long already.
            int from=filled;
            lead=silent;
            if(last>=0 && last<count && filled-starts[last]+Before<=Longest)
            {
                from=Math.Max(0,starts[last]-Before);
                lead=gaps[last]-(starts[last]-from);
            }
            Array.Copy(take,from*Block,take,0,(filled-from+1)*Block);
            Array.Copy(power,from,power,0,filled-from);
            filled-=from;
        }

        void Keep(int from,int to,int ends,float floor,double now)
        {
            int loud=0;
            float sum=0;
            for(int i=from;i<to;i++)
            {
                if(power[i]<floor) continue;
                loud++;
                sum+=power[i];
            }
            // Keys and chairs make short sounds with silence in between, speech is mostly sound.
            if(2*loud<to-from || sum<Faint*loud) return;
            // An empty place, or the oldest one among the poorest. One long sentence must not push out everything he said before.
            Piece piece=null;
            foreach(var p in pieces)
            {
                if(p.Length==0) { piece=p; break; }
                if(p.Ends<=ends && (piece==null || p.Ends<piece.Ends || p.Ends==piece.Ends && p.Said<piece.Said)) piece=p;
            }
            if(piece==null || piece.Length>0 && now-kept<15) return;
            kept=now;
            piece.Said=now;
            piece.Ends=ends;
            piece.Length=(to-from)*Block;
            // Never louder than somebody who simply talks.
            float gain=32767*Math.Min(1,MathF.Sqrt(Spoken*loud/sum));
            for(int i=0;i<piece.Length;i++)
            {
                float fade=Math.Min(1,Math.Min(i/(float)Block,(piece.Length-i)/(4f*Block)));
                piece.Sound[i]=(short)Math.Clamp(take[from*Block+i]*gain*fade,-32767,32767);
            }
        }

        // Something he said some time ago, whole sentences first. It is not kept any longer: nobody hears the same words twice.
        internal VoiceEcho Recall(double now,double age,float dice)
        {
            int most=-1,count=0;
            foreach(var p in pieces)
            {
                if(p.Length==0 || now-p.Said<age || p.Ends<most) continue;
                if(p.Ends>most) count=0;
                most=p.Ends;
                count++;
            }
            int pick=Math.Min((int)(dice*count),count-1);
            foreach(var p in pieces)
            {
                if(p.Length==0 || now-p.Said<age || p.Ends!=most || pick-->0) continue;
                var echo=new VoiceEcho(p.Sound,p.Length);
                p.Length=0;
                return echo;
            }
            return null;
        }
    }

    // These words once more, and not quite right: lower and slower, hollow as through a long muzzle, and then it breathes out.
    internal sealed class VoiceEcho : VoicePlace
    {
        // There and back in a muzzle of 20 cm that is closed at one end, in seconds, and what comes back.
        const float Muzzle=.00117f,Return=.55f,Dull=2600;
        const float Pace=.935f,Sag=.045f,Rest=.06f,Exhale=.5f;
        readonly float[] sound,tube=new float[512];
        readonly float strength,level;
        double at=VoiceStream.Half;
        int designed,delay,turn,past;
        uint seed=22222;
        float back,damp,air;
        VoiceMixer.Filter high,low;
        // Set by the audio thread when the last sound is out.
        internal volatile bool Done;

        internal VoiceEcho(short[] words,int length)
        {
            // With silence on both sides for the interpolation.
            sound=new float[length+2*VoiceStream.Taps];
            Shape(VoiceFormat.Rate);
            float plain=1e-9f,hollow=1e-9f;
            for(int i=0;i<length;i++)
            {
                float x=words[i]/32767f;
                sound[VoiceStream.Taps+i]=x;
                plain+=x*x;
                x=Hollow(x);
                hollow+=x*x;
            }
            // The muzzle lifts some voices more than others. None may come out louder than it was.
            level=MathF.Sqrt(plain/hollow);
            strength=MathF.Sqrt(plain/Math.Max(1,length));
            Array.Clear(tube,0,tube.Length);
            back=0;
        }

        void Shape(int rate)
        {
            designed=rate;
            delay=Math.Clamp((int)(Muzzle*rate),1,tube.Length-1);
            damp=1-MathF.Exp(-2*MathF.PI*Dull/rate);
        }

        float Hollow(float x)
        {
            back+=(tube[turn-delay&511]-back)*damp;
            x-=Return*back;
            tube[turn]=x;
            turn=turn+1&511;
            return x;
        }

        internal bool Read(float[] to,int frames,int rate)
        {
            if(Done) return false;
            if(designed!=rate)
            {
                Shape(rate);
                air=strength*4.2f*MathF.Sqrt(rate/48000f);
                high.Set(true,420,.7,rate);
                low.Set(false,1500,1,rate);
            }
            // He runs down a little towards the end.
            double step=VoiceFormat.Rate/(double)rate*(Pace-Sag*at/sound.Length),end=sound.Length-VoiceStream.Half-1;
            for(int i=0;i<frames;i++)
            {
                float x=0;
                if(at<end)
                {
                    x=VoiceStream.Between(sound,at);
                    at+=step;
                }
                else
                {
                    float t=(past++/(float)rate-Rest)/Exhale;
                    if(t>=1)
                    {
                        Array.Clear(to,i,frames-i);
                        Done=true;
                        return true;
                    }
                    if(t>0)
                    {
                        seed=seed*1664525+1013904223;
                        float swell=6.75f*t*(1-t)*(1-t),flutter=1-.35f*(.5f-.5f*MathF.Cos(66*t));
                        x=low.Next(high.Next((int)seed*(1f/2147483648f)))*air*swell*flutter;
                    }
                }
                to[i]=Hollow(x)*level;
            }
            return true;
        }
    }
}
