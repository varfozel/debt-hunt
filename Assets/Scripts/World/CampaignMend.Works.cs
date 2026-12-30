using UnityEngine;
using F=DebtHunt.World.MendForge;

namespace DebtHunt.World
{
    // Knobs that are turned until it is right: a picture that stands, a station, a clock that beats evenly.
    internal sealed class MendTune : MendJob
    {
        Vector2[] at;
        Transform[] knobs;
        float[] goal,gain,err;
        int on=-1;
        float still,clock,roll,notch;
        bool touched;
        Texture2D screen;
        Color32[] picture,shown;
        Material glass;
        Transform swing,needle,slide;
        readonly Transform[] bars=new Transform[9],lamps=new Transform[2];
        readonly float[] beat=new float[2];
        internal bool Wide => step.kind=="projector";
        int I(int i) => First+i;
        const float Near=.085f;             // turns: so near it counts as found
        const int W=72,H=54;

        protected override void Build()
        {
            tool=MendTool.None;
            n=step.kind switch {"projector" => 3, "picture" => 2, _ => 1};
            v=new float[First+n];
            at=new Vector2[n];
            knobs=new Transform[n];
            goal=new float[n];
            gain=new float[n];
            err=new float[n];
            bool nut=step.kind=="beat";
            float y=Wide ? .010f : -.098f,size=Wide ? .036f : .029f;
            for(int i=0;i<n;i++)
            {
                at[i]=new Vector2(nut ? .140f : (i-(n-1)*.5f)*(Wide ? .125f : .110f),nut ? -.060f : y);
                goal[i]=Any(.45f,.95f)*(dice.Next(2)==0 ? 1 : -1);
                gain[i]=dice.Next(2)==0 ? 1 : -1;
                knobs[i]=F.Node(root,"Knob",On(at[i],-.022f));
                if(nut) F.Put(knobs[i],"Nut",F.Gear(22,size,.016f),F.Mat(F.Brass,.95f,.65f),Vector3.zero);
                else
                {
                    F.Put(knobs[i],"Skirt",F.Lathe(40,size,0,size,.004f,size*.86f,.008f,0,.008f),F.Mat(F.Steel*.8f,.9f,.55f),Vector3.zero);
                    F.Put(knobs[i],"Body",F.Gear(24,size*.72f,.026f),F.Mat(F.Rubber*1.6f,.1f,.55f),Vector3.zero);
                }
                F.Put(knobs[i],"Mark",F.Plate(.0035f,size*.5f,.0008f,.001f,.0002f),F.Mat(F.Cream,0,.3f,F.Cream*.6f),new Vector3(0,size*.42f,nut ? -.0165f : -.0265f),default,false);
            }
            switch(step.kind)
            {
                case "hold": case "picture": Tube(); break;
                case "projector": Wall(); break;
                case "radio": Scale(); break;
                default: Pendulum(); break;
            }
        }

        static void Spread(Mesh mesh,float wide,float tall)
        {
            var p=mesh.vertices;
            var uv=new Vector2[p.Length];
            for(int i=0;i<uv.Length;i++) uv[i]=new Vector2(p[i].x/wide+.5f,p[i].y/tall+.5f);
            mesh.uv=uv;
        }

        void Tube()
        {
            F.Put(root,"Frame",F.Plate(.250f,.180f,.018f,.020f),F.Mat(F.Wood,0,.45f),new Vector3(0,.045f,.030f));
            screen=new Texture2D(W,H,TextureFormat.RGBA32,false) {name="Tube",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            glass=F.Own(new Color(.02f,.02f,.02f),0,.9f,Color.white*1.25f);
            glass.SetTexture("_EmissionMap",screen);
            var face=F.Slab(F.Rounded(.200f,.148f,.026f),.006f,.003f);
            Spread(face,.200f,.148f);
            F.Put(root,"Glass",face,glass,new Vector3(0,.045f,.012f));
            picture=Scene(W,H);
            shown=new Color32[W*H];
        }

        // A test card with a cabin on it: something that is plainly upright and plainly straight.
        static Color32[] Scene(int w,int h)
        {
            var px=new Color32[w*h];
            for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    float u=(x+.5f)/w*2-1,t=(y+.5f)/h*2-1,l=.42f+.22f*t;                                    // sky
                    if((new Vector2(u*1.33f,t)-new Vector2(.72f,.60f)).magnitude<.17f) l=.95f;                 // moon
                    foreach(var (c,s) in new[]{(-.78f,.95f),(-.52f,.70f),(.80f,.80f)})
                        if(t>-.45f && t<-.45f+s && Mathf.Abs(u-c)<.17f*(1-(t+.45f)/s)*(1-.35f*Mathf.Repeat((t+.45f)*5,1))) l=.13f;
                    if(Mathf.Abs(u-.12f)<.36f && t<.06f && t>-.50f) l=.62f;                                    // house
                    if(Mathf.Abs(u-.12f)<.46f*(1-(t-.06f)/.38f) && t>=.06f && t<.44f) l=.24f;                   // roof
                    if(Mathf.Abs(u-.12f)<.085f && t<-.14f && t>-.50f) l=.10f;
                    if(Mathf.Abs(Mathf.Abs(u-.12f)-.23f)<.055f && Mathf.Abs(t+.16f)<.075f) l=.98f;
                    if(t<=-.50f) l=.30f+.05f*Mathf.Sin(u*40+t*60);
                    if(Mathf.Abs(u)>.965f || Mathf.Abs(t)>.955f) l=.85f;                                       // the rim of the card
                    byte b=(byte)(Mathf.Clamp01(l)*255);
                    px[y*w+x]=new Color32((byte)(b*.86f),b,(byte)(b*.92f),255);
                }
            return px;
        }

        // Over the piece, on the wall behind the bench. The frame there is drawn with chalk.
        static readonly Vector3 wall=new(0,.420f,.34f);
        void Wall()
        {
            F.Put(root,"Panel",F.Plate(.390f,.120f,.010f,.006f),F.Mat(F.Dark*1.7f,.5f,.4f),new Vector3(0,.010f,.032f));
            const int w=144,h=108;
            screen=new Texture2D(w,h,TextureFormat.RGBA32,true) {name="Slide",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            screen.SetPixels32(Scene(w,h));
            screen.Apply(true,true);
            glass=F.Own(new Color(.01f,.01f,.01f),0,0,new Color(1.5f,1.35f,1.05f));
            glass.SetTexture("_EmissionMap",screen);
            slide=F.Node(root,"Slide",wall);
            var quad=F.Slab(new[]{new Vector2(-.24f,-.18f),new Vector2(.24f,-.18f),new Vector2(.24f,.18f),new Vector2(-.24f,.18f)},.002f,.0002f);
            Spread(quad,.48f,.36f);
            F.Put(slide,"Light",quad,glass,Vector3.zero,default,false);
            var chalk=F.Mat(F.Cream,0,.1f,F.Cream*.55f);
            foreach(var (x,y,a,b) in new[]{(0f,.186f,.504f,.006f),(0f,-.186f,.504f,.006f),(.249f,0f,.006f,.378f),(-.249f,0f,.006f,.378f)})
                F.Put(root,"Chalk",F.Plate(a,b,.001f,.001f,.0002f),chalk,wall+new Vector3(x,y,-.004f),default,false);
        }

        void Scale()
        {
            F.Put(root,"Case",F.Plate(.300f,.135f,.010f,.010f),F.Mat(F.Wood*1.1f,0,.5f),new Vector3(0,.040f,.030f));
            F.Put(root,"Scale",F.Plate(.260f,.050f,.002f,.004f),F.Mat(new Color(.75f,.60f,.32f),0,.5f,new Color(.42f,.27f,.08f)),new Vector3(0,.070f,.0195f),default,false);
            for(int i=0;i<=12;i++) F.Put(root,"Line",F.Plate(.0014f,i%3==0 ? .024f : .013f,.0006f,.0004f,.0001f),F.Mat(F.Dark),new Vector3(-.114f+i*.019f,.078f,.0172f),default,false);
            needle=F.Put(root,"Needle",F.Plate(.0024f,.046f,.001f,.0008f,.0002f),F.Mat(new Color(.8f,.08f,.04f),0,.4f,new Color(.9f,.10f,.04f)),new Vector3(0,.070f,.0160f),default,false);
            for(int i=0;i<bars.Length;i++) bars[i]=F.Put(root,"Bar",F.Plate(.018f,.030f,.003f,.002f),F.Own(F.Dark,0,.4f),new Vector3(-.092f+i*.023f,.008f,.0195f),default,false);
        }

        void Pendulum()
        {
            F.Put(root,"Back",F.Plate(.300f,.250f,.004f,.010f),F.Mat(new Color(.24f,.14f,.08f),0,.5f),new Vector3(-.045f,.005f,.033f));
            swing=F.Node(root,"Pendulum",new Vector3(-.045f,.112f,.008f));
            F.Put(swing,"Rod",F.Plate(.004f,.160f,.002f,.001f),F.Mat(F.Brass,.95f,.6f),new Vector3(0,-.080f,0));
            F.Put(swing,"Bob",F.Lathe(40,.024f,0,.026f,.003f,.022f,.008f,0,.011f),F.Mat(F.Brass,.95f,.72f),new Vector3(0,-.165f,0));
            F.Put(root,"Pivot",F.Lathe(20,.008f,0,.008f,.010f,0,.012f),F.Mat(F.Steel,.95f,.6f),new Vector3(-.045f,.112f,.006f));
            F.Put(root,"Plumb",F.Plate(.0024f,.210f,.0006f,.0006f,.0002f),F.Mat(F.Cream,0,.3f,F.Cream*.35f),new Vector3(-.045f,.005f,.0285f),default,false);
            for(int i=0;i<2;i++) lamps[i]=F.Put(root,"Beat",F.Lathe(24,.0085f,0,.0085f,.003f,.0055f,.006f,0,.007f),F.Own(F.Amber*.25f,0,.7f),new Vector3(-.045f+(i==0 ? -.112f : .112f),.105f,.028f),default,false);
        }

        float Error(int i) => (v[I(i)]-goal[i])*gain[i];

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            if(on<0 && h.held)
            {
                float best=(Wide ? .060f : .055f)*h.room;
                for(int i=0;i<n;i++) if((at[i]-h.at).magnitude is var d && d<best) { best=d; on=i; }
            }
            if(on>=0 && !h.held) on=-1;
            pressed=on>=0;
            if(on>=0)
            {
                still=0;
                float round=Round(h,at[on]);
                if(round!=0) { acted=touched=true; v[I(on)]=Mathf.Clamp(v[I(on)]+round*.62f,-1.6f,1.6f); }
                return;
            }
            if(!touched) return;
            float worst=0;
            for(int i=0;i<n;i++) worst=Mathf.Max(worst,Mathf.Abs(Error(i)));
            if(worst>Near*h.room) { still=0; return; }
            // The hand is off and it holds: as good as he has left it.
            if((still+=h.dt)<.35f) return;
            fault=Mathf.Clamp01(fault+Mathf.InverseLerp(.022f*h.room,Near*h.room,worst)*.55f);
            Finish();
        }

        internal override void Show(float dt)
        {
            for(int i=0;i<n;i++)
            {
                knobs[i].localRotation=Quaternion.Euler(0,0,-v[I(i)]*360);
                err[i]=Error(i);
                notch+=Mathf.Abs(v[I(i)]-was[I(i)]);
            }
            if(notch>.035f) { notch=0; Hear("mend_turn",at[0],.35f,8); }
            clock+=dt;
            switch(step.kind)
            {
                case "hold": case "picture": Rolls(dt); break;
                case "projector": Throws(); break;
                case "radio": Sings(); break;
                default: Beats(dt); break;
            }
        }

        // The last bit nobody can see any more, so it is taken as right.
        float Off(int i) => Done ? 0 : Mathf.Sign(err[i])*Mathf.Max(0,Mathf.Abs(err[i])-.012f);

        void Rolls(float dt)
        {
            float a=Off(0),b=n>1 ? Off(1) : 0;
            roll=a==0 ? Mathf.MoveTowards(roll,Mathf.Round(roll),dt*1.5f) : roll+dt*a*3.4f;
            float snow=Mathf.Clamp01(.10f+Mathf.Abs(b)*.9f+Mathf.Abs(a)*.25f);
            int t=(int)(clock*30);
            for(int y=0;y<H;y++)
            {
                int from=(int)Mathf.Repeat(y+roll*H,H),lean=Mathf.RoundToInt(b*(from-H*.5f)*1.7f+(Mathf.Abs(b)>.02f ? Mathf.Sin(from*.5f+clock*9)*b*9 : 0));
                float line=(from<2 ? .15f : 1)*(1-snow*.75f);
                for(int x=0;x<W;x++)
                {
                    var c=picture[from*W+(int)Mathf.Repeat(x+lean,W)];
                    uint r=unchecked((uint)(x*374761393+y*668265263+t*1274126177));
                    r=unchecked((r^(r>>13))*1103515245u);
                    float grain=((r>>16)&255)*snow*.7f;
                    byte P(byte q) => (byte)Mathf.Clamp(q*line+grain,0,255);
                    shown[y*W+x]=new Color32(P(c.r),P(c.g),P(c.b),255);
                }
            }
            screen.SetPixels32(shown);
            screen.Apply(false);
            Loop("mend_static",!Done,.12f+.5f*snow,1,12);
            if(Over(1,.5f)) Hear("mend_tube",at[0],.8f,16);
        }

        void Throws()
        {
            float x=Off(0),y=Off(1),z=Mathf.Abs(Off(2));
            slide.localPosition=wall+new Vector3(Mathf.Clamp(x,-1,1)*.34f,Mathf.Clamp(y,-1,1)*.24f,0);
            slide.localScale=Vector3.one*(1+z*.10f);
            screen.mipMapBias=z<.001f ? -.5f : Mathf.Clamp(z*7,0,5);
            glass.SetColor(Glows,new Color(1.5f,1.35f,1.05f)*((.94f+.06f*Mathf.PerlinNoise(clock*14,0))/(1+z*1.6f)));
            Loop("mend_projector",true,.5f,1,16);
            if(Over(1,.5f)) Hear("mend_seat",at[1],.8f);
        }

        void Sings()
        {
            float clear=Mathf.Clamp01(1-Mathf.Abs(Off(0))/.22f);
            clear*=clear;
            needle.localPosition=new Vector3(Mathf.Clamp(v[I(0)],-1.1f,1.1f)*.104f,.070f,.0160f);
            for(int i=0;i<bars.Length;i++)
            {
                float lit=Mathf.Clamp01(clear*bars.Length-i+.25f*Mathf.PerlinNoise(clock*9,i));
                Paint(bars[i],F.Dark,Color.Lerp(new Color(.9f,.35f,.06f),new Color(.25f,.9f,.35f),i/(bars.Length-1f))*(1.6f*lit));
            }
            Loop("mend_static",true,.5f*(1-clear)+.03f,1,14);
            Loop("mend_station",clear>.02f,.75f*clear,1+.05f*Mathf.Clamp(Off(0),-1,1),18);
        }

        // The clockwork gives its push off the middle: one half of the swing is longer than the other, and one hears it.
        float phase=.3f;
        void Beats(float dt)
        {
            float off=Mathf.Clamp(Off(0)*30,-17,17),before=Mathf.Sin(phase)*20+off;
            phase+=dt*Mathf.PI*1.55f;
            float now=Mathf.Sin(phase)*20+off;
            swing.localRotation=Quaternion.Euler(0,0,now);
            if(before*now<0) { int side=now>0 ? 1 : 0; Hear(side==0 ? "mend_tick" : "mend_tock",at[0],.85f,16); beat[side]=1; }
            for(int i=0;i<2;i++) { beat[i]=Mathf.MoveTowards(beat[i],0,dt*4); Paint(lamps[i],F.Amber*.25f,F.Amber*(2.4f*beat[i])); }
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            wheel=0;
            to=pointer;
            press=false;
            int want=on;
            if(want<0 || Mathf.Abs(Error(want))<.018f)
            {
                want=-1;
                for(int i=0;i<n && want<0;i++) if(Mathf.Abs(Error(i))>=.018f) want=i;
                if(want<0 || on>=0) return;
            }
            var way=pointer-at[want];
            if(on<0) { press=way.magnitude is >.014f and <.040f; if(!press) to=at[want]+Vector2.up*.028f; return; }
            press=true;
            float swung=Mathf.Atan2(way.x,way.y)/(2*Mathf.PI)+Mathf.Clamp((goal[want]-v[I(want)])*1.6f,-.10f,.10f);
            to=Circle(at[want],.028f,swung);
        }
    }

    // Keys in the right order: the sum on the slip, the burners as the card counts them.
    internal sealed class MendKeys : MendJob
    {
        Vector2[] at;
        Transform[] keys,coils;
        int[] order;                        // which key comes when
        float[] dip,warm;
        Transform drawer;
        TMPro.TextMeshPro sum;
        Ring next;
        bool Stove => step.kind=="burners";
        const int Count=First,Last=First+1,Tries=First+2;   // so many are right; the last key, and how often one was pressed
        string written="";
        internal override float Unit => 1/500f;
        internal override bool Sudden(int i) => true;

        protected override void Build()
        {
            tool=MendTool.None;
            v=new float[First+3];
            v[Last]=-1;
            next=new Ring(root,.02f);
            order=new int[n];
            Material brass=F.Mat(F.Brass,.95f,.6f),paper=F.Mat(F.Cream,0,.1f);
            var ink=new Color(.12f,.10f,.09f);
            if(Stove)
            {
                at=new Vector2[4];
                keys=new Transform[4];
                coils=new Transform[4];
                order=Shuffled(4);
                n=4;
                F.Put(root,"Top",F.Plate(.380f,.150f,.006f,.010f),F.Mat(new Color(.80f,.80f,.76f),.1f,.7f),new Vector3(0,.030f,.030f));
                string card="";
                for(int i=0;i<4;i++)
                {
                    at[i]=new Vector2(-.135f+.090f*i,-.090f);
                    coils[i]=F.Node(root,"Burner",new Vector3(at[i].x,.028f,.022f));
                    F.Put(coils[i],"Plate",F.Lathe(36,.038f,0,.038f,.002f,0,.002f),F.Mat(F.Dark*1.4f,.7f,.4f),Vector3.zero);
                    for(int k=0;k<4;k++) F.Put(coils[i],"Coil",F.Lathe(36,.0345f-.0085f*k,.002f,.0345f-.0085f*k,.006f,.0300f-.0085f*k,.006f,.0300f-.0085f*k,.002f),F.Own(new Color(.10f,.095f,.09f),.4f,.35f),Vector3.zero);
                    F.Label(root,F.Letters[i].ToString(),new Vector3(at[i].x,-.056f,.018f),.018f,F.Cream,.03f);
                    keys[i]=F.Node(root,"Switch",On(at[i],-.022f));
                    F.Put(keys[i],"Knob",F.Lathe(36,.021f,0,.021f,.010f,.018f,.013f,0,.013f),F.Mat(F.Rubber*1.5f,.1f,.6f),Vector3.zero);
                    F.Put(keys[i],"Bar",F.Plate(.008f,.034f,.020f,.003f,.002f),F.Mat(F.Cream,0,.5f),Vector3.zero);
                    card+=(i>0 ? "  " : "")+F.Letters[order[i]];
                }
                F.Put(root,"Card",F.Plate(.170f,.034f,.0012f,.002f,.0003f),paper,new Vector3(0,.122f,.012f));
                F.Label(root,card,new Vector3(0,.122f,.0100f),.026f,ink,.16f);
            }
            else
            {
                at=new Vector2[10];
                keys=new Transform[10];
                F.Put(root,"Front",F.Plate(.380f,.250f,.008f,.010f),F.Mat(F.Brass*.55f,.85f,.45f),new Vector3(0,.010f,.034f));
                string slip="";
                for(int i=0;i<n;i++) { order[i]=dice.Next(i==0 ? 1 : 0,10); slip+=order[i]; }
                for(int d=0;d<10;d++)
                {
                    at[d]=d==0 ? new Vector2(.090f,-.102f) : new Vector2(.045f+.045f*((d-1)%3),.036f-.046f*((d-1)/3));
                    keys[d]=F.Node(root,"Key",On(at[d],-.014f));
                    F.Put(keys[d],"Stem",F.Lathe(12,.005f,-.012f,.005f,.004f),brass,Vector3.zero);
                    F.Put(keys[d],"Ring",F.Lathe(32,.0190f,.002f,.0190f,.008f,.0170f,.010f,.0160f,.0085f,0,.0085f),brass,Vector3.zero);
                    F.Put(keys[d],"Face",F.Lathe(32,.0160f,.008f,.0155f,.0095f,0,.0095f),F.Mat(F.Cream,0,.75f),Vector3.zero,default,false);
                    F.Label(keys[d],d.ToString(),new Vector3(0,0,-.0102f),.022f,ink,.04f);
                }
                F.Put(root,"Slip",F.Plate(.120f,.052f,.0010f,.001f,.0002f),paper,new Vector3(-.105f,.052f,.020f),Quaternion.Euler(0,0,2.5f));
                F.Label(root,Money(slip),new Vector3(-.105f,.052f,.0182f),.030f,ink,.12f);
                F.Put(root,"Window",F.Plate(.150f,.050f,.004f,.004f),F.Mat(F.Dark*.5f,0,.1f),new Vector3(-.105f,.112f,.024f));
                sum=F.Label(root,"",new Vector3(-.105f,.112f,.0185f),.032f,new Color(1,.88f,.62f),.14f);
                drawer=F.Node(root,"Drawer",new Vector3(-.105f,-.060f,.026f));
                F.Put(drawer,"Box",F.Plate(.150f,.080f,.012f,.003f),F.Mat(F.Wood*1.2f,0,.5f),Vector3.zero);
                F.Put(drawer,"Pull",F.Lathe(24,.010f,.010f,.006f,.016f,.011f,.022f,0,.026f),brass,Vector3.zero);
            }
            dip=new float[keys.Length];
            warm=new float[4];
        }
        static string Money(string digits) => "$"+(digits.Length>2 ? digits.Substring(0,digits.Length-2) : "0")+"."+digits.PadLeft(2,'0').Substring(Mathf.Max(0,digits.Length-2));

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            pressed=h.held;
            if(!h.down) return;
            int hit=-1;
            float best=.0235f*Mathf.Sqrt(h.room);
            for(int i=0;i<at.Length;i++) if((at[i]-h.at).magnitude is var d && d<best) { best=d; hit=i; }
            if(hit<0) return;
            acted=true;
            int count=Mathf.RoundToInt(v[Count]);
            if(Stove) for(int i=0;i<count;i++) if(order[i]==hit) return;    // it is on already
            v[Last]=hit;
            v[Tries]+=1;
            if(order[count]!=hit) { Slip(); return; }
            v[Count]=++count;
            if(count==n) Finish();
        }

        internal override void Show(float dt)
        {
            int count=Mathf.RoundToInt(v[Count]),last=Mathf.RoundToInt(v[Last]);
            if(Rose(Tries,.5f) && last>=0 && last<keys.Length) { dip[last]=1; Hear(Stove ? "mend_switch" : "mend_key",at[last],.8f,16); }
            for(int i=0;i<keys.Length;i++)
            {
                dip[i]=Mathf.MoveTowards(dip[i],0,dt*5);
                if(!Stove) { keys[i].localPosition=On(at[i],-.014f-.008f*Mathf.Sin(dip[i]*Mathf.PI)); continue; }
                bool lit=false;
                for(int k=0;k<count;k++) lit|=order[k]==i;
                keys[i].localRotation=Quaternion.Slerp(keys[i].localRotation,Quaternion.Euler(0,0,lit ? -90 : dip[i]*25),1-Mathf.Exp(-14*dt));
                warm[i]=Mathf.MoveTowards(warm[i],lit ? 1 : 0,dt*.9f);
                var glow=new Color(1,.20f,.03f)*(2.6f*warm[i]*warm[i]);
                foreach(Transform c in coils[i]) if(c.name=="Coil") Paint(c,new Color(.10f,.095f,.09f),glow);
            }
            if(Stove) { Loop("mend_hum",count>0,.10f*count,1,9); next.At(null); return; }
            string now="";
            for(int i=0;i<count;i++) now+=order[i];
            if(now!=written) { written=now; sum.text=Money(now); }
            if(Over(1,.5f)) Hear("mend_drawer",new Vector2(-.105f,-.060f),.9f,24);
            drawer.localPosition=Vector3.Lerp(drawer.localPosition,new Vector3(-.105f,-.060f-(Done ? .014f : 0),Done ? -.055f : .026f),1-Mathf.Exp(-11*dt));
        }

        float rests;
        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            wheel=0;
            int count=Mathf.RoundToInt(v[Count]);
            to=at[order[Mathf.Min(count,n-1)]];
            // A finger has to come up between two keys, and the same key may come twice.
            if((to-pointer).magnitude<.004f && Time.time>rests) { press=!pressed; if(press) rests=Time.time+.16f; }
            else press=false;
        }
    }

    // Three wheels of a lock, seen through the hole. The dial takes one of them along at a time. Whoever turns back while the notch
    // stands at the top has set it.
    internal sealed class MendDial : MendJob
    {
        const int Turned=First,Wheel=First+1,Notch=First+2;     // the dial, how many are set, how far each notch is from the top (turns)
        static readonly Vector2 hub=new(0,-.052f);
        readonly Transform[] wheels=new Transform[3];
        readonly Transform[] marks=new Transform[3];
        Transform dial,bolt;
        Ring next;
        bool on;
        float way,back,tick;

        static Vector2 At(int i) => new(-.095f+.095f*i,.078f);
        internal override bool Sudden(int i) => i!=Turned;

        protected override void Build()
        {
            tool=MendTool.None;
            n=3;
            v=new float[Notch+3];
            next=new Ring(root,.040f);
            Material steel=F.Mat(F.Steel,.95f,.6f),brass=F.Mat(F.Brass,.95f,.65f);
            F.Put(root,"Door",F.Plate(.400f,.300f,.010f,.006f),F.Mat(new Color(.20f,.23f,.22f),.75f,.4f),new Vector3(0,0,.032f));
            float side=dice.Next(2)==0 ? 1 : -1;
            for(int i=0;i<3;i++)
            {
                v[Notch+i]=side*Any(.32f,.70f);
                side=-side;
                F.Put(root,"Hole",F.Lathe(40,.0405f,0,.0405f,.0030f,.0360f,.0030f,.0360f,.0005f,0,.0005f),F.Mat(F.Dark*.8f,.6f,.4f),On(At(i),-.022f),default,false);
                wheels[i]=F.Node(root,"Wheel",On(At(i),-.0205f));
                F.Put(wheels[i],"Disc",F.Gear(36,.031f,.006f),i==1 ? steel : brass,Vector3.zero);
                F.Put(wheels[i],"Notch",F.Plate(.0125f,.019f,.0008f,.002f,.0002f),F.Mat(new Color(.01f,.01f,.01f)),new Vector3(0,.0255f,-.0060f),default,false);
                F.Put(wheels[i],"Edge",F.Plate(.0050f,.012f,.0006f,.001f,.0002f),F.Mat(F.Amber,0,.3f,F.Amber*1.1f),new Vector3(0,.0245f,-.0068f),default,false);
                F.Put(wheels[i],"Pin",F.Lathe(18,.006f,.006f,.006f,.009f,0,.010f),steel,Vector3.zero);
                marks[i]=F.Put(root,"Fence",F.Plate(.0075f,.020f,.006f,.001f),F.Own(F.Amber*.5f,.2f,.5f),On(At(i)+Vector2.up*.045f,-.018f),default,false);
            }
            F.Put(root,"Rose",F.Lathe(56,.070f,0,.070f,.003f,.066f,.005f,0,.005f),F.Mat(F.Dark*1.2f,.6f,.5f),On(hub,-.022f));
            dial=F.Node(root,"Dial",On(hub,-.017f));
            F.Put(dial,"Disc",F.Lathe(56,.062f,0,.062f,.005f,.058f,.007f,0,.007f),F.Mat(F.Rubber*1.5f,.3f,.6f),Vector3.zero);
            for(int i=0;i<40;i++)
            {
                var line=F.Node(dial,"Line");
                line.localRotation=Quaternion.Euler(0,0,-i*9);
                F.Put(line,"Mark",F.Plate(.0011f,i%5==0 ? .010f : .005f,.0004f,.0003f,.0001f),F.Mat(F.Cream,0,.3f,F.Cream*.3f),new Vector3(0,.052f,-.0070f),default,false);
            }
            F.Put(dial,"Knob",F.Gear(20,.028f,.030f),steel,Vector3.zero);
            bolt=F.Put(root,"Bolt",F.Plate(.070f,.022f,.020f,.004f,.003f),steel,new Vector3(.140f,-.052f,.026f));
        }

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            if(h.down && (h.at-hub).magnitude<.085f*h.room) on=true;
            if(!h.held) on=false;
            pressed=on;
            if(!on) return;
            float round=Round(h,hub);
            if(round==0) return;
            acted=loud=true;
            int i=Mathf.RoundToInt(v[Wheel]);
            if(i>=3) return;
            float room=.040f*h.room;
            v[Turned]+=round;
            // The direction counts, not the trembling of the hand.
            if(way==0 || Mathf.Sign(round)==Mathf.Sign(way)) { way=Mathf.Clamp(way+round,-1,1); back=0; v[Notch+i]=Mathf.Repeat(v[Notch+i]+round+.5f,1)-.5f; return; }
            back+=Mathf.Abs(round);
            if(back<.022f) return;
            float off=Mathf.Abs(v[Notch+i]);
            way=round;
            back=0;
            if(off>room)
            {
                if(off<room*2.2f) Slip(.4f);        // so near, and gone past it
                v[Notch+i]=Mathf.Repeat(v[Notch+i]+round+.5f,1)-.5f;
                return;
            }
            fault=Mathf.Min(1,fault+.16f*Mathf.InverseLerp(room*.35f,room,off));
            v[Notch+i]=0;
            v[Wheel]=i+1;
            if(i==2) Finish();
        }

        internal override void Show(float dt)
        {
            dial.localRotation=Quaternion.Euler(0,0,-v[Turned]*360);
            int set=Mathf.RoundToInt(v[Wheel]);
            for(int i=0;i<3;i++)
            {
                wheels[i].localRotation=Quaternion.Euler(0,0,-v[Notch+i]*360);
                bool good=i<set || i==set && Mathf.Abs(v[Notch+i])<.040f;
                marks[i].localPosition=Vector3.Lerp(marks[i].localPosition,On(At(i)+Vector2.up*(i<set ? .030f : .045f),-.018f),1-Mathf.Exp(-14*dt));
                Paint(marks[i],F.Amber*.5f,good ? new Color(.25f,1f,.35f)*1.6f : F.Amber*(i==set ? .9f : .05f));
            }
            tick+=Mathf.Abs(v[Turned]-was[Turned]);
            if(tick>.025f) { tick=0; Hear("mend_dial",hub,.6f,40); }
            if(Rose(Wheel,.5f)) Hear("mend_wheel",At(Mathf.Clamp(set-1,0,2)),.95f,45);
            if(Over(1,.5f)) Hear("safe_open",hub,.9f,45);
            bolt.localPosition=Vector3.Lerp(bolt.localPosition,new Vector3(Done ? .070f : .140f,-.052f,.026f),1-Mathf.Exp(-9*dt));
            next.At(set<3 ? On(At(set),-.016f) : null);
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            wheel=0;
            var arm=pointer-hub;
            if(!on) { to=hub+Vector2.up*.045f; press=(to-pointer).magnitude<.012f; return; }
            press=true;
            int i=Mathf.RoundToInt(v[Wheel]);
            if(i>=3) { to=pointer; return; }
            float left=-v[Notch+i];
            // First to the top, then a little back the other way.
            float turn=Mathf.Abs(left)<.008f ? way>0 ? -.05f : .05f : Mathf.Clamp(left*1.3f,-.09f,.09f);
            to=hub+Circle(Vector2.zero,.045f,Mathf.Atan2(arm.x,arm.y)/(2*Mathf.PI)+turn);
        }
    }

    // Something that is pulled down: the lever of the drill, with patience, or the cord of an engine, with all one has.
    internal sealed class MendPull : MendJob
    {
        const int Way=First,Heat=First+1,Pulls=First+2;     // how far down 0 to 1, how hot, how many pulls have counted
        bool Cord => step.kind=="cord";
        Transform grip,bit,chips,engine,fly;
        F.Cable rope;
        Ring next;
        bool on,spent;
        float speed,shake,turned,spark,cools;
        const float Top=.095f,Low=-.100f;
        const float Bites=.21f;             // of the whole way a second: faster no steel gives way
        float X => Cord ? .060f : .140f;

        protected override void Build()
        {
            v=new float[First+3];
            next=new Ring(root,.022f);
            tool=MendTool.None;
            Material steel=F.Mat(F.Steel,.95f,.6f),red=F.Mat(new Color(.55f,.10f,.06f),0,.5f);
            grip=F.Node(root,"Grip");
            if(Cord)
            {
                engine=F.Node(root,"Engine");
                F.Put(engine,"Cover",F.Lathe(48,.092f,0,.092f,.018f,.080f,.024f,.030f,.026f,.030f,.030f,0,.030f),F.Mat(new Color(.52f,.12f,.07f),.4f,.5f),new Vector3(-.075f,.020f,.034f));
                fly=F.Node(engine,"Fan",new Vector3(-.075f,.020f,.008f));
                for(int i=0;i<9;i++) { var a=F.Node(fly,"Slot"); a.localRotation=Quaternion.Euler(0,0,i*40); F.Put(a,"Vane",F.Plate(.009f,.036f,.0010f,.004f,.0003f),F.Mat(F.Dark),new Vector3(0,.054f,0),default,false); }
                F.Put(engine,"Mouth",F.Lathe(24,.011f,0,.011f,.012f,.007f,.014f,0,.012f),steel,new Vector3(X,Top+.018f,.022f));
                rope=new F.Cable(root,6,.0021f,F.Mat(F.Cream*.8f,0,.2f));
                F.Put(grip,"Bar",F.Plate(.058f,.016f,.016f,.007f,.005f),red,Vector3.zero);
            }
            else
            {
                F.Put(root,"Door",F.Plate(.400f,.300f,.010f,.006f),F.Mat(new Color(.20f,.23f,.22f),.75f,.4f),new Vector3(0,0,.036f));
                F.Put(root,"Cross",F.Lathe(30,.020f,0,.020f,.0006f,.018f,.0006f,.018f,0),F.Mat(F.Amber,0,.3f,F.Amber*.6f),new Vector3(-.055f,0,.0255f),default,false);
                bit=F.Node(root,"Drill",new Vector3(-.055f,0,0));
                F.Put(bit,"Bit",F.Lathe(5,0,-.004f,.0052f,.004f,.0052f,.060f,0,.060f),steel,Vector3.zero);
                F.Put(bit,"Chuck",F.Lathe(6,.014f,.040f,.020f,.050f,.020f,.076f,.012f,.082f,0,.082f),F.Mat(F.Steel*.8f,.95f,.5f),Vector3.zero);
                chips=F.Put(root,"Chips",F.Lathe(26,1.0f,0,.75f,.25f,.3f,.45f,0,.45f),F.Mat(F.Steel*.9f,.9f,.3f),new Vector3(-.055f,0,.0258f),default,false);
                chips.localScale=Vector3.zero;
                F.Put(root,"Rail",F.Plate(.012f,.230f,.006f,.004f,.002f),F.Mat(F.Dark*1.4f,.6f,.5f),new Vector3(X,0,.026f));
                F.Put(grip,"Knob",F.Lathe(26,.008f,-.014f,.008f,0,.017f,.002f,.019f,.014f,.012f,.024f,0,.025f),red,Vector3.zero);
            }
            grip.localPosition=On(new Vector2(X,Top),.004f);
        }

        Vector2 Grip => new(X,Mathf.Lerp(Top,Low,v[Way]));

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            pressed=on;
            if(h.down && (h.at-Grip).magnitude<.035f*h.room) { on=true; spent=false; }
            if(!h.held) on=false;
            float want=Mathf.InverseLerp(Top,Low,h.at.y);
            if(Cord)
            {
                if(!on) { v[Way]=Mathf.MoveTowards(v[Way],0,h.dt*3.5f); speed=0; return; }
                float before=v[Way];
                v[Way]=want;
                speed=Mathf.Max(speed*Mathf.Exp(-5*h.dt),(want-before)/Mathf.Max(.001f,h.dt));
                acted=true;
                if(spent || before>.80f || want<.80f) return;
                spent=true;
                // Slowly it only turns over.
                if(speed<1.7f/Mathf.Sqrt(h.room)) return;
                loud=true;
                v[Pulls]+=1;
                if(v[Pulls]>=n) Finish();
                return;
            }
            v[Heat]=Mathf.Max(0,v[Heat]-h.dt*.45f);
            cools-=h.dt;
            if(!on) return;
            float lead=want-v[Way];
            if(lead<=0) return;
            acted=loud=true;
            v[Way]=Mathf.Min(1,v[Way]+Mathf.Min(lead,Bites*h.dt));
            // The hand is far ahead of the bit: it does not cut, it burns.
            float press=lead-.13f*h.room;
            if(press>0) v[Heat]+=h.dt*(.7f+4*press);
            if(v[Heat]>1 && cools<=0) { v[Heat]=.35f; cools=.8f; Slip(.7f); }
            if(v[Way]>=.995f) Finish();
        }

        internal override void Show(float dt)
        {
            grip.localPosition=On(Grip,.004f);
            next.At(!Done && !on && v[Way]<.05f ? On(Grip,.030f) : null);
            float went=v[Way]-was[Way];
            if(Cord)
            {
                rope.Hang(new Vector3(X,Top+.016f,.008f),On(Grip+Vector2.up*.008f,.012f),0,0);
                if(Rose(Pulls,.5f)) { Hear("mend_cord",Grip,.95f,40); shake=Done ? 9 : .5f; if(!Done) Hear("choke",Grip,.6f,40); }
                if(Over(1,.5f)) { Hear("mend_engine",Grip,.95f,45); Sparks(new Vector2(-.13f,.02f),6,.4f); }
                shake=Mathf.MoveTowards(shake,0,dt);
                turned+=dt*(Done ? 1500 : shake>0 ? 700*shake : 0)+went*900;
                fly.localRotation=Quaternion.Euler(0,0,-turned);
                float s=shake>0 ? .0014f : 0;
                engine.localPosition=new Vector3(Mathf.Sin(Time.time*97)*s,Mathf.Sin(Time.time*131)*s,0);
                return;
            }
            bool cuts=went>0 && !Done;
            turned+=dt*(cuts ? 1400 : on ? 700 : 0);
            bit.localRotation=Quaternion.Euler(0,0,-turned);
            bit.localPosition=new Vector3(-.055f,0,Mathf.Lerp(-.004f,.030f,v[Way]));
            float c=.026f*Mathf.Sqrt(v[Way]);
            chips.localScale=new Vector3(c,c,.012f*v[Way]);
            Paint(chips,F.Steel*.9f,new Color(1,.25f,.04f)*(1.6f*v[Heat]*v[Heat]));
            Loop("mend_drill",cuts || on,cuts ? .95f : .45f,.92f+.35f*v[Heat],45);
            if(!cuts || (spark-=dt)>0) return;
            spark=Random.Range(.04f,.14f)*(v[Heat]>.5f ? .5f : 1);
            Sparks(new Vector2(-.055f,0),v[Heat]>.5f ? 6 : 2,.3f+.3f*v[Heat]);
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            wheel=0;
            to=Grip;
            if(!on) { press=v[Way]<.02f && (to-pointer).magnitude<.006f || !Cord && (to-pointer).magnitude<.006f; return; }
            press=!(Cord && spent);
            to=new Vector2(X,Cord ? Low : Mathf.Lerp(Top,Low,Mathf.Min(1.02f,v[Way]+.09f)));
        }
    }
}
