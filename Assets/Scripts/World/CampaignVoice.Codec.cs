using System;

namespace DebtHunt.World
{
    // The voice without Unity: a console program runs these very files against test speech, lost packets and clock drift.
    // Everything works at 16 kHz mono in packets of 40 ms.
    internal static class VoiceFormat
    {
        internal const int Rate=16000,Packet=640,Block=160,Span=Packet+Block,MaxBytes=200;
        // Shy: whoever said this does not want it to be kept.
        internal const byte Radio=1,End=2,Quiet=4,Shy=8;
    }

    // Any rate and channel count a microphone may have to 16 kHz mono.
    internal sealed class VoiceResampler
    {
        const int Phases=128,Zeros=12;
        readonly int channels,half,taps;
        readonly double step;
        readonly float[] table,line;
        int count;
        double at;

        internal VoiceResampler(int rate,int channels)
        {
            this.channels=Math.Max(1,channels);
            rate=Math.Max(4000,rate);
            step=rate/(double)VoiceFormat.Rate;
            double cut=2*Math.Min(7200.0/rate,.45);
            half=(int)Math.Ceiling(Zeros/cut);
            taps=2*half;
            table=new float[(Phases+1)*taps];
            line=new float[taps+rate/5];
            for(int phase=0;phase<=Phases;phase++)
            {
                double sum=0;
                for(int i=0;i<taps;i++)
                {
                    double x=i-half+1-phase/(double)Phases,part=x/half,arc=Math.PI*cut*x;
                    double value=Math.Abs(part)>=1 ? 0 : (Math.Abs(x)<1e-9 ? 1 : Math.Sin(arc)/arc)*Bessel(6.5*Math.Sqrt(1-part*part));
                    table[phase*taps+i]=(float)value;
                    sum+=value;
                }
                for(int i=0;i<taps;i++) table[phase*taps+i]/=(float)sum;
            }
            Clear();
        }

        internal static double Bessel(double x)
        {
            double sum=1,term=1;
            for(int k=1;k<30;k++) { term*=x/(2*k)*(x/(2*k)); sum+=term; }
            return sum;
        }

        internal void Clear()
        {
            Array.Clear(line,0,line.Length);
            count=half;
            at=half;
        }

        internal void Add(float[] sound,int frames)
        {
            frames=Math.Min(frames,line.Length-count);
            float share=1f/channels;
            for(int i=0;i<frames;i++)
            {
                float sum=0;
                for(int c=0;c<channels;c++) sum+=sound[i*channels+c];
                line[count++]=sum*share;
            }
        }

        // Fills up to the wanted length and says how much there was.
        internal int Read(float[] to,int from,int wanted)
        {
            int done=0;
            while(done<wanted && (int)at+half<count)
            {
                int first=(int)at-half+1;
                float place=(float)(at-(int)at)*Phases;
                int phase=Math.Min((int)place,Phases-1),row=phase*taps;
                float blend=place-phase,sum=0;
                // At 48 kHz every sample falls on a ready row.
                if(blend<1e-4f) for(int i=0;i<taps;i++) sum+=line[first+i]*table[row+i];
                else for(int i=0;i<taps;i++) sum+=line[first+i]*(table[row+i]+(table[row+taps+i]-table[row+i])*blend);
                to[from+done++]=sum;
                at+=step;
            }
            int old=Math.Min((int)at-half+1,count);
            if(old>0)
            {
                Array.Copy(line,old,line,0,count-old);
                count-=old;
                at-=old;
            }
            return done;
        }
    }

    // From the microphone to packets: high-pass, noise gate, automatic gain, limiter. The gain is learned slowly and only from
    // voiced speech. So every microphone ends up equally loud, while a whisper stays a whisper and a shout stays a shout.
    internal sealed class VoiceInput
    {
        const float Target=-24,Ceiling=.9f,Shut=.05f;
        const int Ahead=32,Windows=6,WindowBlocks=25,Hold=22,Store=32;
        readonly VoiceResampler resampler;
        readonly float[] block=new float[VoiceFormat.Block],last=new float[VoiceFormat.Block];
        readonly float[] ready=new float[Store*VoiceFormat.Block];
        readonly bool[] shut=new bool[Store];
        readonly float[] pitch=new float[192],need=new float[Ahead],late=new float[Ahead],held=new float[Ahead];
        readonly float[] lows=new float[Windows];
        readonly float high1,pole1,edge1,high2,pole2,edge2;
        int filled,wrote,read,turn,busy,heard,windowBlocks,window,open,learned;
        float a1,a2,b1,b2,soft,power,floor,low,speech=-32,gain=8,lift,gate,applied,hold=1;
        bool fresh,voiced;

        internal VoiceInput(int rate,int channels)
        {
            resampler=new VoiceResampler(rate,channels);
            Design(.5411961,out high1,out pole1,out edge1);
            Design(1.3065630,out high2,out pole2,out edge2);
            floor=-90;
            Begin();
        }

        // Numbers for the measurements.
        internal float Gain => gain;
        internal float Floor => floor;

        // A key goes down. What is known about the microphone stays, its sound does not.
        internal void Begin()
        {
            resampler.Clear();
            Array.Clear(pitch,0,pitch.Length);
            Array.Clear(late,0,Ahead);
            for(int i=0;i<Ahead;i++) need[i]=held[i]=1;
            filled=wrote=read=turn=busy=open=0;
            soft=power=gate=applied=0;
            hold=1;
            fresh=true;
            voiced=false;
        }

        internal void Add(float[] sound,int frames)
        {
            resampler.Add(sound,frames);
            for(;;)
            {
                filled+=resampler.Read(block,filled,VoiceFormat.Block-filled);
                if(filled<VoiceFormat.Block) return;
                filled=0;
                // The filter has to know the offset of the microphone before the first sample, or each press begins with a thump.
                for(int turn=0;fresh && turn<5*block.Length;turn++) High(block[block.Length-1-turn%block.Length]);
                fresh=false;
                for(int i=0;i<block.Length;i++) last[i]=block[i]=High(block[i]);
                Process();
            }
        }

        // The key went up: let the sound run out instead of cutting it, and fill the last packet.
        internal void Finish()
        {
            if(wrote==0) return;
            for(int i=0;i<block.Length;i++) block[i]=last[block.Length-1-i]*(.5f+.5f*MathF.Cos(MathF.PI*(i+.5f)/block.Length));
            Process();
            do { Array.Clear(block,0,block.Length); Process(); } while((wrote-read)%4!=0);
        }

        internal bool Take(float[] packet,out bool quiet)
        {
            quiet=true;
            if(wrote-read<4) return false;
            for(int i=0;i<4;i++,read++)
            {
                Array.Copy(ready,read%Store*VoiceFormat.Block,packet,i*VoiceFormat.Block,VoiceFormat.Block);
                quiet&=shut[read%Store];
            }
            return true;
        }

        void Process()
        {
            float sum=0;
            for(int i=0;i<block.Length;i++)
            {
                float x=block[i];
                sum+=x*x;
                soft+=(x-soft)*.3f;
                if((i&3)==3) pitch[152+i/4]=soft;
            }
            power+=(sum/block.Length-power)*.5f;
            float level=10*MathF.Log10(power+1e-10f);
            Listen(level);
            // A voice does not come and go within 20 ms, so half of the tests are enough.
            if((wrote&1)==0) voiced=level>-70 && Voiced();
            bool wasShut=gate<=Shut;
            // A steady hum is a tone too, but a quiet one that never moves is no voice.
            if(level>floor+8 || heard<30 || voiced && (level>floor+4 || level+gain>-32)) open=Hold; else if(open>0) open--;
            if(heard<30) heard++;
            gate=open>0 ? 1 : Math.Max(Shut,gate*.75f);

            if(voiced && level>floor+10)
            {
                // The first words count most. Shouting tells little about the microphone.
                learned=Math.Min(learned+1,800);
                speech+=(level-speech)/(learned+1)*(level>speech+10 && learned>50 ? .25f : 1);
            }
            float slew=learned<60 ? 1.5f : learned<200 ? .5f : .1f;
            gain+=Math.Clamp(Math.Clamp(Target-speech,-12,36)-gain,-slew,slew);
            // Light compression on top: a whisper may be quiet but must not be lost.
            float wanted=Math.Clamp((Target-level-gain)*.3f,-3,6);
            lift+=(wanted-lift)*(wanted<lift ? .4f : .07f);
            float next=MathF.Pow(10,(gain+lift)/20)*gate;
            int ramp=wasShut && gate==1 ? 32 : block.Length,slot=wrote%Store;
            for(int i=0;i<block.Length;i++)
            {
                float x=block[i]*(i<ramp ? applied+(next-applied)*(i+1)/ramp : next);
                ready[slot*block.Length+i]=Limit(x);
            }
            applied=next;
            shut[slot]=gate<=Shut;
            wrote++;
            if(wrote-read>Store) read=wrote-Store;
            Array.Copy(pitch,block.Length/4,pitch,0,pitch.Length-block.Length/4);
        }

        // Fourth order, 100 Hz: hum, rumble and the offset of cheap sound cards.
        float High(float x)
        {
            float y=high1*x+a1;
            a1=-2*high1*x-pole1*y+a2;
            a2=high1*x-edge1*y;
            float z=high2*y+b1;
            b1=-2*high2*y-pole2*z+b2;
            b2=high2*y-edge2*z;
            return z;
        }

        static void Design(double sharp,out float gain,out float pole,out float edge)
        {
            double turn=2*Math.PI*100/VoiceFormat.Rate,width=Math.Sin(turn)/(2*sharp),all=1+width;
            gain=(float)((1+Math.Cos(turn))/2/all);
            pole=(float)(-2*Math.Cos(turn)/all);
            edge=(float)((1-width)/all);
        }

        // The background is the quietest moment of the last second and a half.
        void Listen(float level)
        {
            if(level<low) low=level;
            if(++windowBlocks>=WindowBlocks)
            {
                windowBlocks=0;
                lows[window]=low;
                window=(window+1)%Windows;
                low=0;
            }
            float least=low;
            for(int i=0;i<Windows;i++) if(lows[i]<least) least=lows[i];
            floor=Math.Clamp(least,-90,-30);
        }

        // A voice repeats itself 75 to 400 times a second. Noise and whispering do not, and a hum only stays like itself for longer:
        // so the likeness has to fall before it may rise again.
        bool Voiced()
        {
            const int size=128,from=64;
            float own=1e-9f;
            for(int i=from;i<from+size;i++) own+=pitch[i]*pitch[i];
            bool fell=false;
            for(int lag=2;lag<=53;lag++)
            {
                float both=0,other=1e-9f;
                for(int i=from;i<from+size;i++) { float x=pitch[i-lag]; both+=pitch[i]*x; other+=x*x; }
                if(!fell) fell=both<=0 || both*both<.04f*own*other;
                else if(both>0 && both*both>.4f*own*other) return true;
            }
            return false;
        }

        // Looks 2 ms ahead, so nothing ever passes the ceiling and nothing is clipped either.
        float Limit(float x)
        {
            float size=Math.Abs(x),least=1,sum=0;
            if(size>Ceiling) { least=Ceiling/size; busy=2*Ahead; }
            need[turn]=least;
            late[turn]=x;
            if(busy==0)
            {
                held[turn]=1;
                turn=(turn+1)%Ahead;
                return late[turn];
            }
            for(int i=0;i<Ahead;i++) if(need[i]<least) least=need[i];
            float next=hold+(1-hold)*.0008f;
            if(next>least) next=least;
            // Fully open again: no more work until the next loud moment.
            if(next>.9999f && busy>0) { busy--; next=1; }
            hold=held[turn]=next;
            for(int i=0;i<Ahead;i++) sum+=held[i];
            turn=(turn+1)%Ahead;
            return late[turn]*sum/Ahead;
        }
    }

    // Cosine transform of 20 ms with windows that overlap by 10 ms.
    internal sealed class VoiceTransform
    {
        internal const int Size=320;
        const int Half=160,Rows=16,Columns=10,Edge=80;
        static readonly float[] cosine=new float[Half],sine=new float[Half],turnCos=new float[Half],turnSin=new float[Half];
        static readonly float[] window=new float[2*Size];
        readonly float[] re=new float[Half],im=new float[Half],re2=new float[Half],im2=new float[Half];
        readonly float[] wide=new float[2*Size],fold=new float[Size];

        static VoiceTransform()
        {
            for(int i=0;i<Half;i++)
            {
                cosine[i]=(float)Math.Cos(2*Math.PI*i/Half);
                sine[i]=(float)-Math.Sin(2*Math.PI*i/Half);
                turnCos[i]=(float)Math.Cos(Math.PI*(i+.125)/Size);
                turnSin[i]=(float)-Math.Sin(Math.PI*(i+.125)/Size);
            }
            for(int i=0;i<2*Size;i++)
            {
                int j=i<Size ? i : 2*Size-1-i;
                double rise=Math.Sin(Math.PI/2*(j-Edge+.5)/VoiceFormat.Block);
                window[i]=j<Edge ? 0 : j>=Edge+VoiceFormat.Block ? 1 : (float)Math.Sin(Math.PI/2*rise*rise);
            }
        }

        // The squared window: how much of a packet is there at the start of its overlap.
        internal static float Rise(int i) => window[Edge+i]*window[Edge+i];

        // Reads 480 samples.
        internal void Forward(float[] sound,int at,float[] to,int start)
        {
            for(int i=Edge;i<2*Size-Edge;i++) wide[i]=sound[at+i-Edge]*window[i];
            for(int i=0;i<Half;i++)
            {
                fold[i]=-wide[3*Half-1-i]-wide[3*Half+i];
                fold[Half+i]=wide[i]-wide[Size-1-i];
            }
            Turn(fold,0,to,start);
        }

        // Adds 480 samples.
        internal void Inverse(float[] from,int start,float[] sound,int at)
        {
            Turn(from,start,fold,0);
            for(int i=0;i<Half;i++)
            {
                wide[i]=fold[Half+i];
                wide[Size-1-i]=-fold[Half+i];
                wide[3*Half-1-i]=wide[3*Half+i]=-fold[i];
            }
            for(int i=Edge;i<2*Size-Edge;i++) sound[at+i-Edge]+=wide[i]*window[i];
        }

        void Turn(float[] from,int a,float[] to,int b)
        {
            for(int n=0;n<Half;n++)
            {
                float x=from[a+2*n],y=from[a+Size-1-2*n];
                re[n]=x*turnCos[n]-y*turnSin[n];
                im[n]=x*turnSin[n]+y*turnCos[n];
            }
            for(int c=0;c<Columns;c++) for(int k=0;k<Rows;k++)
            {
                float x=0,y=0;
                for(int r=0;r<Rows;r++)
                {
                    int t=r*k*Columns%Half,i=r*Columns+c;
                    x+=re[i]*cosine[t]-im[i]*sine[t];
                    y+=re[i]*sine[t]+im[i]*cosine[t];
                }
                int q=c*k;
                re2[k*Columns+c]=x*cosine[q]-y*sine[q];
                im2[k*Columns+c]=x*sine[q]+y*cosine[q];
            }
            const float scale=.0790569415f; // sqrt(2/320)
            for(int k=0;k<Rows;k++) for(int j=0;j<Columns;j++)
            {
                float x=0,y=0;
                for(int c=0;c<Columns;c++)
                {
                    int t=c*j*Rows%Half,i=k*Columns+c;
                    x+=re2[i]*cosine[t]-im2[i]*sine[t];
                    y+=re2[i]*sine[t]+im2[i]*cosine[t];
                }
                int n=k+Rows*j;
                to[b+2*n]=scale*(x*turnCos[n]-y*turnSin[n]);
                to[b+Size-1-2*n]=-scale*(x*turnSin[n]+y*turnCos[n]);
            }
        }
    }

    // A packet holds two transforms: band levels in steps of 3 dB, one gain, and the rounded coefficients, squeezed by a range
    // coder with fixed odds. It can be read without any other packet, so a lost one costs its own 40 ms and nothing after it.
    // Tried against IMA ADPCM on the same speech, this sounds cleaner at 60 percent of the size.
    internal static class VoiceModel
    {
        internal const int Bands=20,Lowest=-30,Highest=8,Finest=30,GainBits=7,GainLow=-64;
        internal static readonly int[] Edges={0,4,8,12,16,20,24,28,34,40,48,58,70,84,102,124,150,182,220,264,308};
        // Odds of a zero out of 4096, counted on test speech: a row for each 1.5 dB of the band's level above the step, a column
        // for how large the two values before were. Then the odds that a value ends there.
        internal static readonly ushort[] Zero=
        {
            3048,2564,2240, 2837,2277,2035, 2545,2075,1827, 2397,1907,1642, 2191,1757,1438, 1955,1681,1261, 1802,1625,1124,
            1636,1542,1018, 1439,1472,894, 1106,1326,789, 1001,1251,738, 850,1122,630, 691,928,560, 577,694,471
        };
        internal static readonly ushort[] Stop={3711,3507,3237,2938,2633,2347,2065,1817,1585,1372,1178,1006,864,730};
        // The same for the change of a level: first window from band to band, second window against the first.
        internal static readonly ushort[] Same={1511,1660},Enough={1660,1839};
        static readonly float[] power=new float[401];

        static VoiceModel()
        {
            for(int i=0;i<power.Length;i++) power[i]=(float)Math.Pow(2,(i-200)/4.0);
        }

        // Steps and levels count in quarters of a doubling, about 1.5 dB.
        internal static float Power(int quarters) => power[quarters+200];

        // Louder bands and their neighbours hide more noise. Whole numbers only: writer and reader must agree to the last bit.
        internal static void Plan(int[] levels,int[] coarse)
        {
            for(int frame=0;frame<2*Bands;frame+=Bands)
            {
                for(int b=0;b<Bands;b++) coarse[frame+b]=2*levels[frame+b];
                for(int b=1;b<Bands;b++) coarse[frame+b]=Math.Max(coarse[frame+b],coarse[frame+b-1]-5);
                for(int b=Bands-2;b>=0;b--) coarse[frame+b]=Math.Max(coarse[frame+b],coarse[frame+b+1]-12);
                for(int b=0;b<Bands;b++) coarse[frame+b]=coarse[frame+b]*141>>8;
            }
        }

        internal static int Guess(int[] levels,int band)
        {
            if(band<Bands) return levels[band-1];
            if(band==Bands) return levels[0];
            return levels[band-Bands]+((levels[band-1]-levels[band-Bands-1])*13+16>>5);
        }
    }

    internal sealed class VoiceEncoder
    {
        const int Size=VoiceTransform.Size,Bands=VoiceModel.Bands;
        readonly VoiceTransform transform=new VoiceTransform();
        readonly float[] span=new float[VoiceFormat.Span],lines=new float[2*Size];
        readonly int[] coarse=new int[2*Bands];
        readonly float[] zeroCost=new float[14*3],someCost=new float[14*3],moreCost=new float[14],stopCost=new float[14];
        readonly float[] sameCost=new float[2],otherCost=new float[2],furtherCost=new float[2];
        internal readonly int[] Levels=new int[2*Bands],Values=new int[2*Size];
        internal int Gain;
        ulong low;
        uint range;
        byte kept;
        int waiting,at;
        bool first;
        byte[] to;

        internal VoiceEncoder() => Weigh();

        internal void Weigh()
        {
            static float Bits(int odds) => -MathF.Log(odds/4096f)/MathF.Log(2);
            for(int row=0;row<2;row++)
            {
                sameCost[row]=Bits(VoiceModel.Same[row]);
                furtherCost[row]=Bits(4096-VoiceModel.Enough[row]);
                otherCost[row]=Bits(4096-VoiceModel.Same[row])+1+Bits(VoiceModel.Enough[row]);
            }
            for(int row=0;row<14;row++)
            {
                stopCost[row]=Bits(VoiceModel.Stop[row]);
                moreCost[row]=Bits(4096-VoiceModel.Stop[row]);
                for(int c=row*3;c<row*3+3;c++) { zeroCost[c]=Bits(VoiceModel.Zero[c]); someCost[c]=Bits(4096-VoiceModel.Zero[c])+1; }
            }
        }

        internal void Clear() => Array.Clear(span,0,span.Length);

        // For a packet nobody needs to hear: only remember its end, the next one overlaps it.
        internal void Skip(float[] packet)
        {
            Array.Copy(span,VoiceFormat.Packet,span,0,VoiceFormat.Block);
            Array.Copy(packet,0,span,VoiceFormat.Block,VoiceFormat.Packet);
        }

        // Returns the size, 0 if there is nothing worth sending.
        internal int Encode(float[] packet,byte[] into)
        {
            Skip(packet);
            transform.Forward(span,0,lines,0);
            transform.Forward(span,Size,lines,Size);
            int loudest;
            for(int band=0;band<2*Bands;band++)
            {
                int b=band%Bands,from=band/Bands*Size;
                float sum=0;
                for(int i=from+VoiceModel.Edges[b];i<from+VoiceModel.Edges[b+1];i++) sum+=lines[i]*lines[i];
                float level=2*MathF.Log(MathF.Sqrt(sum/(VoiceModel.Edges[b+1]-VoiceModel.Edges[b]))+1e-9f)/MathF.Log(2);
                Levels[band]=(int)Math.Clamp(MathF.Round(level),VoiceModel.Lowest,VoiceModel.Highest);
            }
            VoiceModel.Plan(Levels,coarse);
            float side=VoiceModel.GainBits+6;
            loudest=2*Levels[0]-coarse[0];
            for(int band=1;band<2*Bands;band++)
            {
                int row=band<Bands ? 0 : 1,change=Math.Abs(Levels[band]-VoiceModel.Guess(Levels,band));
                side+=change==0 ? sameCost[row] : otherCost[row]+(change-1)*furtherCost[row];
                loudest=Math.Max(loudest,2*Levels[band]-coarse[band]);
            }
            // The finest step that still fits.
            int fine=Math.Max(loudest-VoiceModel.Finest,VoiceModel.GainLow),rough=VoiceModel.GainLow+(1<<VoiceModel.GainBits)-1;
            while(fine<rough)
            {
                int middle=fine+rough>>1;
                if(Cost(middle)+side<=VoiceFormat.MaxBytes*8-6) rough=middle; else fine=middle+1;
            }
            for(Gain=fine;;Gain++)
            {
                int size=Write(into);
                if(size<=VoiceFormat.MaxBytes) return size;
                if(Gain>=VoiceModel.GainLow+(1<<VoiceModel.GainBits)-1) return 0;
            }
        }

        float Cost(int gain)
        {
            float bits=0;
            for(int band=0;band<2*Bands;band++)
            {
                int step=gain+coarse[band],over=2*Levels[band]-step,b=band%Bands,from=band/Bands*Size,near=0,before=0;
                if(over<-2 || Levels[band]==VoiceModel.Lowest) continue;
                int shift=over>11 ? over-8>>2 : 0,row=over-4*shift+2;
                float fine=VoiceModel.Power(-step);
                for(int i=from+VoiceModel.Edges[b];i<from+VoiceModel.Edges[b+1];i++)
                {
                    int value=(int)(Math.Abs(lines[i])*fine+.35f),part=value>>shift,like=row*3+Math.Min(2,near+before);
                    if(part==0) bits+=zeroCost[like]+(shift>0 ? shift+(value>0 ? 1 : 0) : 0);
                    else bits+=someCost[like]+(part-1)*moreCost[row]+stopCost[row]+shift;
                    before=near;
                    near=Math.Min(2,part);
                }
            }
            return bits;
        }

        int Write(byte[] into)
        {
            to=into;
            at=waiting=0;
            low=0;
            range=uint.MaxValue;
            kept=0;
            first=true;
            Raw(Gain-VoiceModel.GainLow,VoiceModel.GainBits);
            Raw(Levels[0]-VoiceModel.Lowest,6);
            for(int band=1;band<2*Bands;band++)
            {
                int row=band<Bands ? 0 : 1,change=Levels[band]-VoiceModel.Guess(Levels,band);
                Bit(change!=0,VoiceModel.Same[row]);
                if(change==0) continue;
                Raw(change<0 ? 1 : 0,1);
                for(int i=Math.Abs(change);i>1;i--) Bit(true,VoiceModel.Enough[row]);
                Bit(false,VoiceModel.Enough[row]);
            }
            for(int band=0;band<2*Bands;band++)
            {
                int step=Gain+coarse[band],over=2*Levels[band]-step,b=band%Bands,from=band/Bands*Size,near=0,before=0;
                if(over<-2 || Levels[band]==VoiceModel.Lowest)
                {
                    for(int i=from+VoiceModel.Edges[b];i<from+VoiceModel.Edges[b+1];i++) Values[i]=0;
                    continue;
                }
                int shift=over>11 ? over-8>>2 : 0,row=over-4*shift+2;
                float fine=VoiceModel.Power(-step);
                for(int i=from+VoiceModel.Edges[b];i<from+VoiceModel.Edges[b+1];i++)
                {
                    int value=(int)(Math.Abs(lines[i])*fine+.35f),part=value>>shift;
                    Bit(part!=0,VoiceModel.Zero[row*3+Math.Min(2,near+before)]);
                    if(part!=0)
                    {
                        for(int k=1;k<part;k++) Bit(true,VoiceModel.Stop[row]);
                        Bit(false,VoiceModel.Stop[row]);
                    }
                    if(shift>0) Raw(value&(1<<shift)-1,shift);
                    if(value!=0) Raw(lines[i]<0 ? 1 : 0,1);
                    Values[i]=value;
                    before=near;
                    near=Math.Min(2,part);
                }
            }
            return Close();
        }

        void Raw(int value,int bits) { while(bits-->0) Bit((value>>bits&1)!=0,2048); }

        void Bit(bool one,int zeroOdds)
        {
            uint bound=(range>>12)*(uint)zeroOdds;
            if(one) { low+=bound; range-=bound; } else range=bound;
            while(range<1u<<24) { range<<=8; Shift(); }
        }

        void Shift()
        {
            if((uint)low<0xFF000000u || low>uint.MaxValue)
            {
                byte carry=(byte)(low>>32);
                if(!first) Put((byte)(kept+carry));
                first=false;
                for(;waiting>0;waiting--) Put((byte)(0xFF+carry));
                kept=(byte)(low>>24);
            }
            else waiting++;
            low=(low&0x00FFFFFF)<<8;
        }

        void Put(byte value)
        {
            if(at<to.Length) to[at]=value;
            at++;
        }

        // The shortest number inside the last interval. The reader takes missing bytes as zeros.
        int Close()
        {
            ulong top=low+range-1;
            for(int bits=32;bits>=0;bits-=8)
            {
                ulong value=top>>bits<<bits;
                if(value<low) continue;
                low=value;
                break;
            }
            for(int i=0;i<5;i++) Shift();
            while(at>0 && at<=to.Length && to[at-1]==0) at--;
            return at;
        }
    }

    // Reads anything without harm: a broken or made up packet gives noise or is refused, never an exception.
    internal sealed class VoiceDecoder
    {
        const int Size=VoiceTransform.Size,Bands=VoiceModel.Bands;
        readonly VoiceTransform transform=new VoiceTransform();
        readonly float[] lines=new float[2*Size];
        readonly int[] levels=new int[2*Bands],coarse=new int[2*Bands];
        int gain,at,end,limit;
        uint range,code,seed=1;
        byte[] data;

        // How loud a packet is, in decibels below full scale, without unpacking the sound.
        internal bool Level(byte[] packet,int from,int count,out float decibels)
        {
            decibels=-100;
            if(!Head(packet,from,count)) return false;
            float sum=1e-10f;
            for(int band=0;band<2*Bands;band++)
                sum+=(VoiceModel.Edges[band%Bands+1]-VoiceModel.Edges[band%Bands])*VoiceModel.Power(4*levels[band]);
            decibels=10*MathF.Log10(sum/(2*Size));
            return true;
        }

        // 800 samples. The first and the last 160 are to be added to the neighbours.
        internal bool Decode(byte[] packet,int from,int count,float[] span)
        {
            Array.Clear(span,0,VoiceFormat.Span);
            if(!Head(packet,from,count)) return false;
            VoiceModel.Plan(levels,coarse);
            Array.Clear(lines,0,lines.Length);
            for(int band=0;band<2*Bands;band++)
            {
                int step=gain+coarse[band],over=2*levels[band]-step,b=band%Bands,start=band/Bands*Size,near=0,before=0;
                float level=VoiceModel.Power(2*levels[band]);
                if(levels[band]==VoiceModel.Lowest) continue;
                if(over>VoiceModel.Finest) return false;
                if(over<-2)
                {
                    // Too quiet to be sent. Noise of that level sounds better than a hole.
                    for(int i=start+VoiceModel.Edges[b];i<start+VoiceModel.Edges[b+1];i++) lines[i]=Noise()*level;
                    continue;
                }
                int shift=over>11 ? over-8>>2 : 0,row=over-4*shift+2;
                float size=VoiceModel.Power(step),fill=Math.Min(size*.25f,level*.7f);
                for(int i=start+VoiceModel.Edges[b];i<start+VoiceModel.Edges[b+1];i++)
                {
                    int value=0;
                    if(Bit(VoiceModel.Zero[row*3+Math.Min(2,near+before)]))
                    {
                        value=1;
                        while(Bit(VoiceModel.Stop[row])) if(++value>1000 || at>limit) return false;
                    }
                    before=near;
                    near=Math.Min(2,value);
                    if(shift>0) value=value<<shift|Raw(shift);
                    if(value==0) lines[i]=Noise()*fill;
                    else { float x=(value-.04f)*size; lines[i]=Raw(1)!=0 ? -x : x; }
                }
                if(at>limit) return false;
            }
            transform.Inverse(lines,0,span,0);
            transform.Inverse(lines,Size,span,Size);
            return true;
        }

        bool Head(byte[] packet,int from,int count)
        {
            if(packet==null || count<2 || count>VoiceFormat.MaxBytes) return false;
            data=packet;
            at=from;
            end=from+count;
            limit=from+VoiceFormat.MaxBytes+8;
            range=uint.MaxValue;
            code=0;
            for(int i=0;i<4;i++) code=code<<8|Next();
            gain=Raw(VoiceModel.GainBits)+VoiceModel.GainLow;
            levels[0]=Math.Min(Raw(6)+VoiceModel.Lowest,VoiceModel.Highest);
            for(int band=1;band<2*Bands;band++)
            {
                int row=band<Bands ? 0 : 1,change=0;
                if(Bit(VoiceModel.Same[row]))
                {
                    bool down=Raw(1)!=0;
                    change=1;
                    while(Bit(VoiceModel.Enough[row])) if(++change>60) return false;
                    if(down) change=-change;
                }
                levels[band]=Math.Clamp(VoiceModel.Guess(levels,band)+change,VoiceModel.Lowest,VoiceModel.Highest);
            }
            return at<=limit;
        }

        float Noise()
        {
            seed=seed*1664525+1013904223;
            return (int)seed*(1f/2147483648f);
        }

        int Raw(int bits)
        {
            int value=0;
            while(bits-->0) value=value<<1|(Bit(2048) ? 1 : 0);
            return value;
        }

        bool Bit(int zeroOdds)
        {
            uint bound=(range>>12)*(uint)zeroOdds;
            bool one=code>=bound;
            if(one) { code-=bound; range-=bound; } else range=bound;
            while(range<1u<<24) { range<<=8; code=code<<8|Next(); }
            return one;
        }

        uint Next()
        {
            uint value=at<end ? data[at] : 0u;
            at++;
            return value;
        }
    }
}
