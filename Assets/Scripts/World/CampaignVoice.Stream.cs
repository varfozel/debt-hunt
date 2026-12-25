using System;
using System.Threading;

namespace DebtHunt.World
{
    // One speaker between the network and the loudspeaker. The main thread puts packets in, the audio thread takes sound out, and
    // neither waits for the other: a slot belongs to the writer until its number is published, then to the reader until he has
    // moved on. The reader measures how much sound is left after each of his turns and keeps the smallest rest just above zero by
    // playing up to a few percent faster or slower. That covers jitter, two sound cards that disagree about time, and frame drops.
    internal sealed class VoiceStream
    {
        const int Slots=32,Packet=VoiceFormat.Packet,Block=VoiceFormat.Block,Rate=VoiceFormat.Rate;
        internal const int Half=13,Taps=2*Half;
        const int Phases=128,Patience=24,FarBehind=8;
        const float Margin=.015f*Rate,Enough=.12f*Rate;
        enum Kind { Wait, Speech, Silence, Gap }
        enum Rest { None, Tail, Bridge }

        sealed class Slot
        {
            internal readonly float[] Span=new float[VoiceFormat.Span];
            internal int Number;
            internal byte Flags;
        }

        static readonly float[] table=Table();
        readonly Slot[] slots=new Slot[Slots];

        // Main thread only.
        int wide=2*Slots,opened;
        ushort last;
        bool any;
        double heard;

        // Written by one side, read by the other.
        int newest,next=2*Slots,closing;

        // Audio thread only.
        readonly float[] line=new float[Taps+2*Block],tail=new float[Block],past=new float[4*Block],loop=new float[2*Block];
        Kind kind;
        Rest rest;
        Slot current;
        bool playing,waiting;
        int phase,count,frozen,ending,period,turn;
        double at,wait,played;
        float fade,strength,low,high,mean,keptLow,keptHigh,keptMean,range=.09f*Rate;

        // For the measurements.
        internal int Lost,Late,Skipped;
        internal bool Playing => playing;
        internal bool OnRadio { get; private set; }

        internal VoiceStream()
        {
            for(int i=0;i<Slots;i++) slots[i]=new Slot();
        }

        static float[] Table()
        {
            var made=new float[(Phases+1)*Taps];
            for(int phase=0;phase<=Phases;phase++)
            {
                double sum=0;
                for(int i=0;i<Taps;i++)
                {
                    double x=i-Half+1-phase/(double)Phases,part=x/Half,arc=Math.PI*.93*x;
                    double value=Math.Abs(part)>=1 ? 0 : VoiceResampler.Bessel(6*Math.Sqrt(1-part*part));
                    if(Math.Abs(x)>1e-9) value*=Math.Sin(arc)/arc;
                    made[phase*Taps+i]=(float)value;
                    sum+=value;
                }
                for(int i=0;i<Taps;i++) made[phase*Taps+i]/=(float)sum;
            }
            return made;
        }

        // --- main thread --------------------------------------------------------------------------------------------------

        // The place for a packet, or null if it is a repeat, too late, or there is no room. Fill it, then call Close.
        internal float[] Open(ushort order,double now)
        {
            int step=any ? (short)(order-last) : 1;
            // Who was out of earshot missed any number of packets: after a pause every number is a new beginning.
            if(any && step<=0 && now-heard>1) step=Slots+1;
            int number=wide+step,reading=Volatile.Read(ref next);
            heard=now;
            if(number<reading) { Late++; return null; }
            var slot=slots[number&Slots-1];
            if(slot.Number>=reading) return null;
            if(step>0)
            {
                wide=number;
                last=order;
            }
            any=true;
            opened=number;
            return slot.Span;
        }

        internal void Close(byte flags)
        {
            var slot=slots[opened&Slots-1];
            slot.Flags=flags;
            if((flags&VoiceFormat.End)!=0) Volatile.Write(ref closing,opened);
            Volatile.Write(ref slot.Number,opened);
            if(opened>newest) Volatile.Write(ref newest,opened);
        }

        // --- audio thread -------------------------------------------------------------------------------------------------

        // Writes sound for one turn. False means silence, the buffer is left alone. Ratio is 16000 / rate of the sound card.
        internal bool Read(float[] to,int frames,double ratio)
        {
            int start=0;
            if(!playing)
            {
                if(Volatile.Read(ref newest)<next) return false;
                if(!waiting)
                {
                    waiting=true;
                    wait=Math.Clamp(range-.025*Rate,.04*Rate,.12*Rate);
                }
                double turns=wait/ratio;
                if(turns>=frames) { wait-=frames*ratio; return false; }
                waiting=false;
                start=(int)turns;
                Begin();
                Array.Clear(to,0,start);
            }
            float haste=Math.Max(low-Margin,mean-Enough)/Rate;
            double speed=low>1e8f ? 1 : 1+Math.Clamp(haste,-.03f,.06f),step=ratio*speed;
            for(int i=start;i<frames;i++)
            {
                while((int)at+Half>=count && playing) More();
                if(!playing) { Array.Clear(to,i,frames-i); return true; }
                to[i]=Between(line,at);
                at+=step;
            }
            Watch((float)((frames-start)*ratio),(float)(speed-1));
            return true;
        }

        // The sound between two samples. Needs Half of them on either side.
        internal static float Between(float[] line,double at)
        {
            int first=(int)at-Half+1,row;
            float place=(float)(at-(int)at)*Phases,sum=0;
            row=Math.Min((int)place,Phases-1);
            float blend=place-row;
            row*=Taps;
            for(int t=0;t<Taps;t++) sum+=line[first+t]*(table[row+t]+(table[row+Taps+t]-table[row+t])*blend);
            return sum;
        }

        void Begin()
        {
            int top=Volatile.Read(ref newest);
            for(int number=Math.Max(next,top-2);number<=top;number++)
            {
                if(Volatile.Read(ref slots[number&Slots-1].Number)!=number) continue;
                Volatile.Write(ref next,number);
                break;
            }
            playing=true;
            phase=frozen=ending=0;
            rest=Rest.None;
            Array.Clear(line,0,line.Length);
            Array.Clear(past,0,past.Length);
            count=Taps;
            at=Half;
            played=0;
            low=1e9f;
            high=-1e9f;
            mean=0;
        }

        void Stop(bool clean)
        {
            // The spread seen now is the best guess for how long to hold the first packet next time.
            if(clean && played>.6*Rate) range=Math.Clamp(high-low,.06f*Rate,.16f*Rate);
            playing=false;
        }

        void Watch(float passed,float haste)
        {
            played+=passed;
            // Once the last packet is here the rest runs dry on purpose.
            int top=Volatile.Read(ref newest);
            if(!playing || ending>0 || Volatile.Read(ref closing)==top) return;
            float left=(top+1-next)*Packet-phase*Block+count-(float)at-Half,share=passed/Rate;
            if(low>1e8f) mean=left;
            low=left<low ? left : low+passed*.008f+(left-low)*share*.1f;
            high=left>high ? left : high-passed*.008f-(high-left)*share*.1f;
            mean+=(left-mean)*Math.Min(1,share);
            Shift(-haste*passed);
        }

        void Shift(float samples)
        {
            low+=samples;
            high+=samples;
            mean+=samples;
        }

        // Ten more milliseconds behind those that are still in use.
        void More()
        {
            if(ending==1) { Stop(true); return; }
            int from=(int)at-Half+1;
            Array.Copy(line,from,line,0,count-from);
            count-=from;
            at-=from;
            Make(line,count);
            Array.Copy(past,Block,past,0,past.Length-Block);
            Array.Copy(line,count,past,past.Length-Block,Block);
            count+=Block;
            if(ending>1) ending--;
        }

        void Make(float[] to,int from)
        {
            if(phase==0 && ending==0) Choose();
            switch(kind)
            {
                case Kind.Speech:
                    var span=current.Span;
                    if(phase==0)
                    {
                        Leave(to,from);
                        for(int i=0;i<Block;i++) to[from+i]+=span[i];
                    }
                    else Array.Copy(span,phase*Block,to,from,Block);
                    if(phase==3)
                    {
                        Array.Copy(span,Packet,tail,0,Block);
                        rest=Rest.Tail;
                    }
                    break;
                case Kind.Silence:
                    Leave(to,from);
                    break;
                case Kind.Gap:
                    Bridge(to,from);
                    break;
                case Kind.Wait:
                    // Nothing newer is here either. Hold the timeline, so that a late packet is still played.
                    if(frozen==0) { keptLow=low; keptHigh=high; keptMean=mean; }
                    Bridge(to,from);
                    Shift(Block);
                    if(++frozen>=Patience)
                    {
                        Restore(0);
                        Stop(false);
                    }
                    return;
            }
            // Free the slot only after its last block is out.
            if(ending==0 && ++phase==4) { phase=0; Volatile.Write(ref next,next+1); }
        }

        void Choose()
        {
            int top=Volatile.Read(ref newest);
            if(top-next>=FarBehind)
            {
                // After a stall the present matters more than the past.
                int jump=top-2-next;
                Skipped+=jump;
                Volatile.Write(ref next,next+jump);
                Shift(-jump*Packet);
                frozen=0;
            }
            for(bool missed=false;;)
            {
                current=slots[next&Slots-1];
                if(Volatile.Read(ref current.Number)!=next)
                {
                    if(top<=next) { kind=Kind.Wait; return; }
                    // Newer ones are here, so this one is lost. Time spent waiting counts as its own, the timeline stays as it was.
                    Lost++;
                    if(frozen<4)
                    {
                        if(frozen>0) Restore(0);
                        kind=Kind.Gap;
                        phase=frozen;
                        frozen=0;
                        return;
                    }
                    frozen-=4;
                    missed=true;
                    Volatile.Write(ref next,next+1);
                    continue;
                }
                if(missed) Restore(frozen*Block);
                frozen=0;
                if((current.Flags&VoiceFormat.End)!=0)
                {
                    // One block for the last overlap and one to empty the resampler.
                    kind=Kind.Silence;
                    ending=3;
                    Volatile.Write(ref next,next+1);
                    return;
                }
                OnRadio=(current.Flags&VoiceFormat.Radio)!=0;
                kind=(current.Flags&VoiceFormat.Quiet)!=0 ? Kind.Silence : Kind.Speech;
                // Silence is the place to catch up unnoticed.
                if(kind==Kind.Speech || top<=next || low>1e8f || Math.Max(low-Margin,mean-Enough)<Packet) return;
                Skipped++;
                missed=false;
                Volatile.Write(ref next,next+1);
                Shift(-Packet);
            }
        }

        void Restore(float later)
        {
            low=keptLow+later;
            high=keptHigh+later;
            mean=keptMean+later;
        }

        // What was playing before fades out under the next packet.
        void Leave(float[] to,int from)
        {
            if(rest==Rest.Tail) Array.Copy(tail,0,to,from,Block);
            else if(rest==Rest.Bridge) for(int i=0;i<Block;i++) to[from+i]=Repeat()*(1-VoiceTransform.Rise(i));
            else Array.Clear(to,from,Block);
            rest=Rest.None;
        }

        // Continues the last period of the voice and lets it die away within 60 ms.
        void Bridge(float[] to,int from)
        {
            if(rest==Rest.None) { Array.Clear(to,from,Block); return; }
            if(rest==Rest.Bridge) { for(int i=0;i<Block;i++) to[from+i]=Repeat(); return; }
            Grasp();
            for(int i=0;i<Block;i++) to[from+i]=tail[i]+Repeat()*VoiceTransform.Rise(i);
            rest=Rest.Bridge;
        }

        float Repeat()
        {
            float x=loop[turn]*fade*strength;
            if(++turn==period) turn=0;
            fade-=1f/(6*Block);
            if(fade<0) fade=0;
            return x;
        }

        void Grasp()
        {
            const int window=240;
            int end=past.Length,best=0;
            float most=0,own=1e-9f;
            for(int i=end-window;i<end;i+=2) own+=past[i]*past[i];
            for(int lag=44;lag<=290;lag+=2) Try(lag,2);
            for(int lag=best-1,stop=best+1;best>0 && lag<=stop;lag+=2) Try(lag,2);
            period=best>0 && most>.16f ? best : 2*Block-40;
            strength=most>.16f ? 1 : .6f;
            const int blend=40;
            for(int i=0;i<period;i++) loop[i]=past[end-period+i];
            // The end of the piece has to lead into its beginning.
            for(int i=0;i<blend;i++) loop[period-blend+i]+=(past[end-period-blend+i]-loop[period-blend+i])*(i+.5f)/blend;
            turn=0;
            fade=1;

            void Try(int lag,int stride)
            {
                float both=0,other=1e-9f;
                for(int i=end-window;i<end;i+=stride) { float x=past[i-lag]; both+=past[i]*x; other+=x*x; }
                float like=both>0 ? both*both/(own*other) : 0;
                if(like>most) { most=like; best=lag; }
            }
        }
    }

    // Where a voice comes from for this listener. The main thread sets the goals, the audio thread glides towards them.
    internal class VoicePlace
    {
        // Loudness, treble in Hz, side from -1 to 1.
        internal volatile float Near,Treble=8000,Side;
        // Audio thread only.
        internal readonly float[] Line=new float[256];
        internal float near,treble,side,first,second,shadeLeft,shadeRight;
        internal int Turn;
        internal bool Sounding;
    }

    // A friend.
    internal sealed class VoiceSeat : VoicePlace
    {
        internal readonly VoiceStream Stream=new VoiceStream();
        // How noisy his radio is from 0 to 1.
        internal volatile float Noise;
        internal float radio;
    }

    // Everything the listener hears of the others: voices around him in stereo, and the radio in his hand.
    internal sealed class VoiceMixer
    {
        internal const int Seats=8;
        const int Chunk=256;
        readonly VoiceSeat[] seats=new VoiceSeat[Seats];
        readonly float[] mono=new float[Chunk],left=new float[Chunk],right=new float[Chunk],air=new float[Chunk];
        // Own handset, handsets of others nearby on either side, and the hiss of a dead channel. Set by the main thread.
        internal volatile float Handset,OthersLeft,OthersRight;
        internal volatile bool Hiss;
        // Words that the forest repeats. Null most of the time.
        internal volatile VoiceEcho Echo;
        int clicks;
        // Audio thread only.
        int clicked,designed;
        uint seed=22222;
        bool open;
        float burst,after,bed,hand,othersLeft,othersRight,wander,channel;
        Filter high,low1,low2,last;

        internal struct Filter
        {
            float g0,g1,g2,p1,p2,a,b;

            internal void Set(bool highPass,double hertz,double sharp,double rate)
            {
                double turn=2*Math.PI*Math.Min(hertz,rate*.45)/rate,c=Math.Cos(turn),width=Math.Sin(turn)/(2*sharp),all=1+width;
                g0=g2=(float)((highPass ? 1+c : 1-c)/2/all);
                g1=(float)((highPass ? -1-c : 1-c)/all);
                p1=(float)(-2*c/all);
                p2=(float)((1-width)/all);
            }

            internal float Next(float x)
            {
                float y=g0*x+a;
                a=g1*x-p1*y+b;
                b=g2*x-p2*y;
                return y;
            }
        }

        internal VoiceSeat this[int i]
        {
            get => Volatile.Read(ref seats[i]);
            set => Volatile.Write(ref seats[i],value);
        }

        // The key of the own radio.
        internal void Click() => Interlocked.Increment(ref clicks);

        internal void Render(float[] data,int channels,int rate)
        {
            if(channels<1 || rate<4000) return;
            if(designed!=rate)
            {
                designed=rate;
                high.Set(true,380,.8,rate);
                low1.Set(false,2900,.9,rate);
                low2.Set(false,3100,.7,rate);
                last.Set(false,3300,.8,rate);
            }
            int frames=data.Length/channels;
            for(int done=0;done<frames;done+=Chunk) Part(data,done*channels,Math.Min(Chunk,frames-done),channels,rate);
        }

        void Part(float[] data,int at,int frames,int channels,int rate)
        {
            bool sound=false,talking=false;
            float noise=0,glide=1-MathF.Exp(-frames/(rate*.03f)),quick=1-MathF.Exp(-frames/(rate*.008f));
            double ratio=VoiceFormat.Rate/(double)rate;
            for(int s=0;s<Seats;s++)
            {
                var seat=Volatile.Read(ref seats[s]);
                if(seat==null || !seat.Stream.Read(mono,frames,ratio)) { if(seat!=null) seat.Sounding=false; continue; }
                if(!sound) { Array.Clear(left,0,frames); Array.Clear(right,0,frames); Array.Clear(air,0,frames); sound=true; }
                Around(seat,frames,rate,glide);
                bool radio=seat.Stream.OnRadio && seat.Stream.Playing;
                float from=seat.radio,to=from+((radio ? 1 : 0)-from)*quick;
                for(int i=0;i<frames;i++) air[i]+=mono[i]*(from+(to-from)*i/frames);
                seat.radio=to;
                if(!radio) continue;
                talking=true;
                noise=Math.Max(noise,seat.Noise);
            }
            var echo=Echo;
            if(echo!=null && echo.Read(mono,frames,rate))
            {
                if(!sound) { Array.Clear(left,0,frames); Array.Clear(right,0,frames); Array.Clear(air,0,frames); sound=true; }
                Around(echo,frames,rate,glide);
            }
            int pressed=Volatile.Read(ref clicks);
            bool click=pressed!=clicked,hiss=Hiss;
            clicked=pressed;
            if(!sound && !click && !hiss && burst<.001f && after<=0 && channel<.001f) { open=false; return; }
            if(!sound) { Array.Clear(left,0,frames); Array.Clear(right,0,frames); Array.Clear(air,0,frames); }
            Radio(frames,rate,talking,hiss,click,noise,glide);
            for(int i=0;i<frames;i++)
            {
                float l=Soft(left[i]),r=Soft(right[i]);
                if(channels==1) data[at+i]+=(l+r)*.5f;
                else
                {
                    data[at+i*channels]+=l;
                    data[at+i*channels+1]+=r;
                }
            }
        }

        // Distance, walls and direction: level, treble, a later and duller far ear.
        void Around(VoicePlace seat,int frames,int rate,float glide)
        {
            if(!seat.Sounding)
            {
                // A new sentence starts where he is now, not where he was.
                seat.Sounding=true;
                seat.near=seat.Near;
                seat.treble=seat.Treble;
                seat.side=seat.Side;
            }
            float near=seat.near,side=seat.side,treble=seat.treble;
            seat.near+=(seat.Near-near)*glide;
            seat.side+=(seat.Side-side)*glide;
            seat.treble+=(seat.Treble-treble)*glide;
            if(near<1e-4f && seat.near<1e-4f) return;
            float soft=1-MathF.Exp(-2*MathF.PI*Math.Min(seat.treble,rate*.45f)/rate),shade=1-MathF.Exp(-2*MathF.PI*1800/rate);
            float step=1f/frames,longest=.0006f*rate;
            for(int i=0;i<frames;i++)
            {
                float t=(i+1)*step,s=side+(seat.side-side)*t,g=near+(seat.near-near)*t;
                seat.first+=(mono[i]-seat.first)*soft;
                seat.second+=(seat.first-seat.second)*soft;
                seat.Line[seat.Turn]=seat.second*g;
                float a=Back(seat,Math.Max(0,s)*longest),b=Back(seat,Math.Max(0,-s)*longest);
                seat.shadeLeft+=(a-seat.shadeLeft)*shade;
                seat.shadeRight+=(b-seat.shadeRight)*shade;
                float darkLeft=Math.Max(0,s)*.7f,darkRight=Math.Max(0,-s)*.7f;
                left[i]+=(a+(seat.shadeLeft-a)*darkLeft)*(1-s*.45f);
                right[i]+=(b+(seat.shadeRight-b)*darkRight)*(1+s*.45f);
                seat.Turn=seat.Turn+1&255;
            }
        }

        static float Back(VoicePlace seat,float samples)
        {
            int whole=(int)samples;
            float part=samples-whole,a=seat.Line[seat.Turn-whole&255],b=seat.Line[seat.Turn-whole-1&255];
            return a+(b-a)*part;
        }

        // A small handset: narrow, a little overdriven, noise that grows with the distance, a hiss when the channel opens and closes.
        void Radio(int frames,int rate,bool talking,bool hiss,bool click,float noise,float glide)
        {
            if(talking && !open) burst=.55f;
            if(!talking && open) after=.16f*rate;
            open=talking;
            if(talking) after=0;
            if(click) burst=Math.Max(burst,.25f);
            float goal=hiss ? .11f : talking ? .006f+.030f*noise*noise+.012f*noise : 0;
            float decay=MathF.Exp(-1f/(.022f*rate)),step=1f/frames,h=hand,l=othersLeft,r=othersRight,quick=1-MathF.Exp(-1f/(.003f*rate));
            hand+=(Handset-hand)*glide;
            othersLeft+=(OthersLeft-othersLeft)*glide;
            othersRight+=(OthersRight-othersRight)*glide;
            for(int i=0;i<frames;i++)
            {
                seed=seed*1664525+1013904223;
                float white=(int)seed*(1f/2147483648f);
                wander+=(white-wander)*.0004f;
                if(after>0) after--;
                bed+=(goal-bed)*.002f;
                burst*=decay;
                // The channel itself is shut hard, that is the sound people know.
                channel+=((talking || hiss || after>0 || burst>.001f ? 1 : 0)-channel)*quick;
                float x=air[i]+white*(bed*(1+18*Math.Abs(wander))+burst+(after>0 ? .15f : 0));
                x=low1.Next(high.Next(x))*3.2f;
                x=x>3 ? 1 : x<-3 ? -1 : x*(27+x*x)/(27+9*x*x);
                x=last.Next(low2.Next(x))*.42f*channel;
                float t=(i+1)*step;
                left[i]+=x*(h+(hand-h)*t+l+(othersLeft-l)*t);
                right[i]+=x*(h+(hand-h)*t+r+(othersRight-r)*t);
            }
        }

        // Several people at once must not crackle.
        static float Soft(float x)
        {
            float size=Math.Abs(x);
            if(size<=.7f) return x;
            size=.7f+.3f*(1-1/(1+(size-.7f)/.3f));
            return x<0 ? -size : size;
        }
    }
}
