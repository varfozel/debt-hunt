using System.Collections.Generic;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;
using F=DebtHunt.World.MendForge;

namespace DebtHunt.World
{
    // Nuts and a wrench. Round and round or to and fro, the ratchet takes both; at the click it is enough.
    internal sealed class MendBolts : MendJob
    {
        Vector2[] at;
        int[] order;
        Transform[] heads;
        Transform wrench;
        Ring next;
        int on=-1;
        bool tilted;
        float quick,ratchet;
        const float Rounds=1.35f,Strips=1.16f,Radius=.0115f;
        int I(int i) => First+i;            // 0 loose, 1 tight
        int Stuck(int i) => First+n+i;      // rust that has to break first
        int Grip => First+2*n;              // which one the wrench is on, and where its handle points

        protected override void Build()
        {
            v=new float[First+2*n+2];
            at=new Vector2[n];
            heads=new Transform[n];
            order=new int[n];
            bool machine=step.kind=="machine",cover=step.kind=="cover";
            var steel=F.Mat(F.Steel,.9f,.45f);
            if(machine) F.Put(root,"Foot",F.Plate(.300f,.120f,.008f,.010f),F.Mat(new Color(.20f,.27f,.24f),.7f,.4f),new Vector3(0,.015f,.012f));
            else if(cover)
            {
                F.Put(root,"Housing",F.Lathe(44,.104f,0,.104f,.026f,0,.026f),F.Mat(MendFit.PumpCoat,.6f,.4f),new Vector3(0,.015f,.034f));
                F.Put(root,"Cover",F.Lathe(44,.100f,0,.100f,.010f,.094f,.013f,.046f,.016f,.040f,.024f,0,.026f),F.Mat(MendFit.PumpCoat*1.25f,.6f,.45f),new Vector3(0,.015f,.012f));
            }
            else
            {
                F.Put(root,"Block",F.Plate(.330f,.210f,.018f,.016f),F.Mat(new Color(.30f,.31f,.32f),.7f,.3f),new Vector3(0,.010f,.032f));
                var head=F.Node(root,"Head",new Vector3(0,.010f,.012f));
                F.Put(head,"Plate",F.Plate(.300f,.185f,.016f,.020f),F.Mat(new Color(.40f,.41f,.42f),.8f,.42f),Vector3.zero);
                for(int k=0;k<7;k++) F.Put(head,"Fin",F.Plate(.108f-.012f*Mathf.Abs(k-3),.0045f,.018f,.001f),F.Mat(new Color(.44f,.45f,.46f),.8f,.4f),new Vector3(0,-.030f+k*.010f,-.014f));
                F.Put(head,"Plug",F.Lathe(6,.0095f,0,.0095f,.010f,0,.010f),steel,new Vector3(0,0,-.030f));
                F.Put(head,"Pin",F.Lathe(18,.0062f,.010f,.0062f,.022f,.003f,.024f,0,.024f),F.Mat(F.Cream,0,.8f),new Vector3(0,0,-.030f));
            }
            float turn=Any(-.06f,.06f);
            int stuck=machine ? -1 : dice.Next(n);
            for(int i=0;i<n;i++)
            {
                float a=turn+(i+.5f)/n;
                at[i]=machine ? new Vector2(-.115f+.115f*i,.015f+(i==1 ? -.036f : .034f)) : cover ? new Vector2(0,.015f)+Circle(Vector2.zero,.070f,a) :
                    new Vector2(0,.010f)+Vector2.Scale(Circle(Vector2.zero,1,a),new Vector2(.122f,.072f));
                bool rusty=i==stuck;
                F.Put(root,"Washer",F.Lathe(26,.0165f,0,.0165f,.0014f,.0160f,.0018f,0,.0018f),steel,On(at[i],.0045f));
                heads[i]=F.Node(root,"Bolt");
                F.Put(heads[i],"Nut",F.Lathe(6,Radius,0,Radius,.0075f,Radius*.86f,.0092f,0,.0092f),rusty ? F.Mat(F.Rust,.35f,.15f) : F.Mat(F.Steel*1.05f,.92f,.6f),Vector3.zero);
                F.Put(heads[i],"Thread",F.Lathe(14,.0045f,.004f,.0045f,.0150f,.0036f,.0162f,0,.0162f),steel,Vector3.zero);
                v[I(i)]=Any(.05f,.30f);
                v[Stuck(i)]=rusty ? 1 : 0;
            }
            // Crosswise: always the one that lies opposite.
            var left=new List<int>();
            for(int i=0;i<n;i++) left.Add(i);
            int last=dice.Next(n);
            for(int i=0;i<n;i++)
            {
                order[i]=last;
                left.Remove(last);
                int best=-1;
                float far=-1;
                foreach(int k in left) { float d=(at[k]-at[last]).magnitude; if(d>far+.001f) { far=d; best=k; } }
                last=best;
            }
            wrench=F.Node(root,"Wrench");
            F.Put(wrench,"Ring",F.Lathe(24,.0205f,0,.0205f,.0085f,.0190f,.0095f,.0122f,.0095f,.0122f,0),F.Mat(F.Steel*1.1f,.95f,.68f),Vector3.zero);
            F.Put(wrench,"Handle",F.Plate(.125f,.0135f,.0065f,.005f,.0018f),F.Mat(F.Steel*1.05f,.95f,.62f),new Vector3(.080f,0,-.0015f));
            F.Put(wrench,"Grip",F.Plate(.060f,.0175f,.0105f,.007f,.003f),F.Mat(new Color(.55f,.10f,.06f),0,.45f),new Vector3(.125f,0,.0005f));
            v[Grip]=-1;
            next=new Ring(root,.0185f);
        }

        internal override bool Sudden(int i) => i<First || i>=Grip;
        int Next { get { foreach(int i in order) if(v[I(i)]<.98f) return i; return -1; } }

        internal override void Work(in MendHand h)
        {
            tool=on>=0 ? MendTool.Wrench : MendTool.Tweezers;
            pointer=h.at;
            pressed=on>=0;
            if(on<0 && h.held)
            {
                float best=.045f*h.room;
                for(int i=0;i<n;i++) if((at[i]-h.at).magnitude is var d && d<best && (v[I(i)]<.98f || h.down)) { best=d; on=i; }
                if(on>=0) { Hear("mend_pick",at[on],.55f,10); tilted=false; }
            }
            if(on<0) return;
            if(!h.held)
            {
                on=-1;
                v[Grip]=-1;
                if(Next<0) Finish();
                return;
            }
            v[Grip]=on;
            var way=h.at-at[on];
            if(way.magnitude>.006f) v[Grip+1]=Mathf.Atan2(way.y,way.x)/(2*Mathf.PI);
            float round=Round(h,at[on]);
            if(round==0) return;
            acted=true;
            quick=Mathf.Lerp(quick,Mathf.Abs(round)/Mathf.Max(.001f,h.dt),.2f);
            if(quick>2.6f) loud=true;
            if(v[Stuck(on)]>0) { v[Stuck(on)]=Mathf.Max(0,v[Stuck(on)]-Mathf.Abs(round)/.75f); return; }
            if(round<0) return;
            float before=v[I(on)];
            v[I(on)]=Mathf.Min(Strips,before+round/Rounds*(before>.75f ? .6f : 1));
            // A plate that is drawn down on one side only warps.
            if(!tilted && before<=.5f && v[I(on)]>.5f && Next!=on) { tilted=true; Slip(.7f); }
            if(before<Strips && v[I(on)]>=Strips) Slip();
        }

        internal override void Show(float dt)
        {
            int grip=Mathf.RoundToInt(v[Grip]);
            for(int i=0;i<n;i++)
            {
                float t=Mathf.Min(1,v[I(i)]),jam=v[Stuck(i)];
                var shiver=jam>0 && jam<1 ? new Vector2(Mathf.Sin(Time.time*90),Mathf.Cos(Time.time*77))*.0005f : Vector2.zero;
                heads[i].localPosition=On(at[i]+shiver,.0062f+.010f*(1-t));
                heads[i].localRotation=Quaternion.Euler(0,0,-v[I(i)]*Rounds*360);
                if(Over(I(i),1)) Hear("mend_click",at[i],1,18);
                if(was[Stuck(i)]>0 && jam<=0) { Hear("mend_free",at[i],.9f,22); Sparks(at[i],8,.4f); }
            }
            bool has=grip>=0 && grip<n;
            if(wrench.gameObject.activeSelf!=has) wrench.gameObject.SetActive(has);
            if(has)
            {
                wrench.localPosition=On(at[grip],.0085f+.010f*(1-Mathf.Min(1,v[I(grip)])));
                wrench.localRotation=Quaternion.Euler(0,0,v[Grip+1]*360);
                ratchet+=Mathf.Abs(Mathf.DeltaAngle(v[Grip+1]*360,was[Grip+1]*360));
                if(ratchet>34) { ratchet=0; Hear(v[Stuck(grip)]>0 ? "mend_squeak" : "mend_ratchet",at[grip],.5f,14); }
            }
            int then=Done ? -1 : Next;
            next.At(then>=0 && then!=grip ? On(at[then],.006f) : null);
        }

        float swung;
        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            wheel=0;
            to=pointer;
            press=false;
            int want=on>=0 ? on : Next;
            if(want<0 || on>=0 && v[I(on)]>=1) return;
            var way=pointer-at[want];
            if(on<0) { press=way.magnitude<.034f; to=press ? pointer : at[want]+(way.magnitude>.001f ? way.normalized : Vector2.up)*.028f; return; }
            press=true;
            swung=Mathf.Atan2(way.x,way.y)/(2*Mathf.PI)+.11f;
            to=Circle(at[want],.030f,swung);
        }
    }

    // A line that is followed with something hot: too fast and it stays thin, too slow and it burns, beside it and the board is scorched.
    internal sealed class MendSeam : MendJob
    {
        Vector2[] line;
        Transform[] drops;
        float[] heat;
        bool[] burnt;
        float astray,arc;
        bool welds;
        Light light;
        Transform ball;
        Ring next;
        const float Enough=.8f;
        int I(int i) => First+i;

        protected override void Build()
        {
            welds=step.chore==Rules.Chore.Weld;
            next=new Ring(root,welds ? .012f : .010f);
            var points=new List<Vector2>();
            if(welds) Torn(points); else Joints(points);
            line=points.ToArray();
            v=new float[First+line.Length];
            heat=new float[line.Length];
            burnt=new bool[line.Length];
            drops=new Transform[line.Length];
            var bead=F.Own(F.Steel,.9f,.55f);
            for(int i=0;i<line.Length;i++)
            {
                drops[i]=F.Put(root,"Bead",F.Lathe(14,1,0,.92f,.35f,.62f,.70f,.25f,.90f,0,.95f),bead,On(line[i],welds ? -.0156f : -.0182f),default,false);
                drops[i].localScale=Vector3.zero;
                F.Put(root,"Trace",F.Lathe(8,.0012f,.0005f,0,.0005f),F.Mat(F.Cream,0,.2f,F.Cream*.35f),On(line[i],welds ? -.0150f : -.0176f),default,false);
            }
            if(!welds) return;
            ball=F.Put(root,"Arc",F.Lathe(16,0,-1,.7f,-.7f,1,0,.7f,.7f,0,1),F.Mat(Color.white,0,0,new Color(2.2f,2.6f,3.2f)),Vector3.zero,default,false);
            ball.localScale=Vector3.zero;
            var go=new GameObject("Arc");
            go.transform.SetParent(root,false);
            light=go.AddComponent<Light>();
            light.type=LightType.Point;
            light.color=new Color(.72f,.86f,1);
            light.range=2.2f;
            light.intensity=0;
            light.shadows=LightShadows.None;
        }

        // Two torn lips and the dark between them.
        void Torn(List<Vector2> points)
        {
            const int each=26;
            F.Put(root,"Sheet",F.Plate(.360f,.250f,.010f,.006f),F.Mat(new Color(.45f,.10f,.07f),.55f,.45f),new Vector3(0,0,.026f));
            float a=Any(0,6),b=Any(0,6),lean=Any(-.18f,.18f);
            for(int i=0;i<each;i++) { float x=-.135f+.270f*i/(each-1f); points.Add(new Vector2(x,lean*x+.020f*Mathf.Sin(x*17+a)+.010f*Mathf.Sin(x*41+b))); }
            var rip=new List<Vector2>();
            for(int i=0;i<each;i++) rip.Add(points[i]+Vector2.up*(.0022f+.0014f*Mathf.Sin(i*2.7f)));
            for(int i=each-1;i>=0;i--) rip.Add(points[i]-Vector2.up*(.0022f+.0014f*Mathf.Sin(i*3.9f)));
            F.Put(root,"Tear",F.Slab(rip,.0006f,.0002f),F.Mat(new Color(.015f,.012f,.012f)),new Vector3(0,0,.0158f),default,false);
        }

        void Joints(List<Vector2> points)
        {
            const int each=9;
            F.Put(root,"Board",F.Plate(.340f,.200f,.005f,.004f),F.Mat(F.Board,.1f,.5f),new Vector3(0,0,.024f));
            for(int k=0;k<5;k++) F.Put(root,"Track",F.Plate(.300f-.03f*k,.0035f,.0006f,.0015f,.0002f),F.Mat(F.Copper,.7f,.5f),new Vector3(-.005f*k,-.075f+.036f*k,.0188f),default,false);
            for(int j=0;j<n;j++)
            {
                var c=new Vector2((j-(n-1)*.5f)*.105f+Any(-.012f,.012f),Any(-.035f,.035f));
                float start=Any(0,1);
                F.Put(root,"Pad",F.Lathe(30,.0270f,0,.0270f,.0006f,0,.0006f),F.Mat(F.Copper,.85f,.55f),On(c,-.0186f),default,false);
                F.Put(root,"Pin",F.Lathe(16,.0060f,0,.0060f,.012f,.0045f,.014f,0,.014f),F.Mat(F.Steel,.95f,.6f),On(c,-.0186f));
                for(int i=0;i<each;i++) points.Add(Circle(c,.0155f,start+.80f*i/(each-1f)));
            }
        }

        internal override void Work(in MendHand h)
        {
            tool=welds ? MendTool.Torch : MendTool.Iron;
            pointer=h.at;
            pressed=h.held;
            if(!h.held) { astray=0; return; }
            acted=true;
            loud|=welds;
            float wide=(welds ? .0125f : .0090f)*Mathf.Sqrt(h.room),near=99;
            bool all=true;
            for(int i=0;i<line.Length;i++)
            {
                float d=(line[i]-h.at).magnitude;
                near=Mathf.Min(near,d);
                if(d<=wide)
                {
                    v[I(i)]=Mathf.Min(3,v[I(i)]+h.dt*(welds ? 7.5f : 6)*(1-d/wide));
                    if(v[I(i)]>2.5f && !burnt[i]) { burnt[i]=true; Slip(welds ? .35f : .5f); }
                }
                all&=v[I(i)]>=Enough;
            }
            if(near<=wide*1.7f) astray=0;
            else if((astray+=h.dt)>.30f) { astray=-.5f; Slip(.6f); }
            if(all) Finish();
        }

        internal override void Show(float dt)
        {
            int first=-1;
            for(int i=0;i<line.Length;i++)
            {
                float a=v[I(i)];
                heat[i]=a>was[I(i)]+.0005f ? Mathf.Min(1,heat[i]+dt*8) : Mathf.MoveTowards(heat[i],0,dt*(welds ? .55f : .9f));
                float s=(welds ? .0062f : .0048f)*Mathf.Sqrt(Mathf.Clamp01(a))*(1+.12f*Mathf.Max(0,a-1.4f));
                drops[i].localScale=new Vector3(s,s,s*.75f);
                Paint(drops[i],a>2.4f ? new Color(.16f,.14f,.13f) : welds ? F.Steel : new Color(.78f,.80f,.82f),new Color(1.0f,.34f,.06f)*(3.2f*heat[i]*heat[i]));
                if(first<0 && a<Enough) first=i;
            }
            next.At(!Done && first>=0 && !(mine && pressed) ? On(line[first],welds ? -.010f : -.014f) : null);
            bool burns=pressed && !Done;
            Loop(welds ? "mend_weld" : "mend_solder",burns,welds ? .9f : .55f,1,welds ? 45 : 14);
            if(light)
            {
                light.transform.localPosition=On(pointer,.07f);
                light.intensity=burns ? Random.Range(.10f,.34f) : 0;
                float a=burns ? Random.Range(.0035f,.0085f) : 0;
                ball.localScale=new Vector3(a,a,a);
                ball.localPosition=On(pointer,-.010f);
            }
            if(!burns || (arc-=dt)>0) return;
            arc=welds ? Random.Range(.02f,.07f) : Random.Range(.18f,.4f);
            Sparks(pointer,welds ? 5 : 1,welds ? .55f : .15f);
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            for(int i=0;i<line.Length;i++)
            {
                if(v[I(i)]>=Enough) continue;
                to=line[i];
                press=(to-pointer).magnitude<(pressed ? .014f : .006f);
                return;
            }
        }
    }

    // Oil on the right points, then to and fro. Every swing goes a little farther, and whoever forces it only hurts it.
    internal sealed class MendFree : MendJob
    {
        Vector2[] points;
        Transform lever;
        Transform[] films;
        Ring next;
        bool on;
        int side;
        float strain,rest,squeak;
        const int Angle=First,Limit=First+1,Oiled=First+2;
        static readonly Vector2 hub=new(0,-.020f);
        const float Long=.115f,Least=9,Most=78;
        internal override float Unit => 1/250f;

        protected override void Build()
        {
            v=new float[Oiled+n];
            v[Limit]=Least;
            points=new Vector2[n];
            films=new Transform[n];
            next=new Ring(root,.013f);
            F.Put(root,"Housing",F.Lathe(44,.088f,0,.088f,.022f,.080f,.026f,.040f,.026f,.036f,.014f,0,.014f),F.Mat(MendFit.PumpCoat,.6f,.35f),On(hub,-.034f));
            float start=Any(0,1);
            for(int i=0;i<n;i++)
            {
                points[i]=hub+Circle(Vector2.zero,.060f,start+(i+Any(-.15f,.15f))/n);
                F.Put(root,"Hole",F.Lathe(20,.0065f,0,.0065f,.003f,.0042f,.003f,.0042f,.0008f,0,.0008f),F.Mat(F.Brass,.9f,.5f),On(points[i],-.0085f),default,false);
                films[i]=F.Put(root,"Oil",F.Lathe(20,1,0,.8f,.35f,0,.5f),F.Mat(new Color(.10f,.06f,.02f),.2f,.95f),On(points[i],-.0070f),default,false);
                films[i].localScale=Vector3.zero;
            }
            lever=F.Node(root,"Lever",On(hub,-.012f));
            F.Put(lever,"Shaft",F.Lathe(26,.017f,-.004f,.017f,.016f,.015f,.018f,0,.018f),F.Mat(F.Steel,.95f,.55f),Vector3.zero);
            F.Put(lever,"Arm",F.Plate(.012f,Long,.008f,.004f,.002f),F.Mat(F.Steel*1.05f,.95f,.6f),new Vector3(0,Long*.5f,-.010f));
            F.Put(lever,"Grip",F.Lathe(24,.011f,0,.012f,.004f,.012f,.018f,.009f,.022f,0,.022f),F.Mat(new Color(.55f,.10f,.06f),0,.5f),new Vector3(0,Long,-.014f));
        }

        bool Greased { get { for(int i=0;i<n;i++) if(v[Oiled+i]<.5f) return false; return true; } }
        static Vector2 At(float angle) => hub+new Vector2(Mathf.Sin(angle*Mathf.Deg2Rad),Mathf.Cos(angle*Mathf.Deg2Rad))*Long;

        internal override void Work(in MendHand h)
        {
            bool greased=Greased;
            tool=greased ? MendTool.None : MendTool.Oil;
            pointer=h.at;
            pressed=on || !greased && h.held;
            if(!greased)
            {
                if(!h.down) return;
                acted=true;
                for(int i=0;i<n;i++) if((points[i]-h.at).magnitude<.018f*h.room && v[Oiled+i]<.5f) { v[Oiled+i]=1; return; }
                Slip(.4f);      // on the floor with it
                return;
            }
            if(h.down && (h.at-At(v[Angle])).magnitude<.040f*h.room) on=true;
            if(!h.held) on=false;
            if(!on) return;
            acted=true;
            var way=h.at-hub;
            float want=Mathf.Clamp(Mathf.Atan2(way.x,way.y)*Mathf.Rad2Deg,-115,115),limit=v[Limit];
            v[Angle]=Mathf.MoveTowards(v[Angle],Mathf.Clamp(want,-limit,limit),h.dt*340);
            rest-=h.dt;
            // Against the stop with force: it groans and scores the shaft.
            strain=Mathf.Abs(want)>limit+30*h.room ? strain+h.dt : 0;
            if(strain>.28f && rest<=0) { Slip(.6f); rest=1; strain=0; }
            int now=v[Angle]>=limit*.94f ? 1 : v[Angle]<=-limit*.94f ? -1 : 0;
            if(now==0 || now==side) return;
            side=now;
            v[Limit]=Mathf.Min(Most,limit+4+limit*.22f);
            if(v[Limit]>=Most) Finish();
        }

        internal override void Show(float dt)
        {
            int dry=-1;
            for(int i=0;i<n;i++)
            {
                float a=v[Oiled+i];
                if(Over(Oiled+i,.5f)) Hear("mend_oil",points[i],.7f,10);
                float s=Mathf.Lerp(films[i].localScale.x,.012f*a,1-Mathf.Exp(-4*dt));
                films[i].localScale=new Vector3(s,s,.0025f);
                if(a<.5f && dry<0) dry=i;
            }
            if(Done) { spin+=dt; lever.localRotation=Quaternion.Euler(0,0,-v[Angle]-900*spin*Mathf.Exp(-spin)); }
            else lever.localRotation=Quaternion.Euler(0,0,-v[Angle]);
            squeak+=Mathf.Abs(v[Angle]-was[Angle]);
            if(squeak>24+v[Limit]*.5f) { squeak=0; Hear("mend_squeak",hub,.75f-.5f*v[Limit]/Most,16); }
            if(Over(1,.5f)) Hear("mend_free",hub,.9f,18);
            next.At(Done ? null : dry>=0 ? On(points[dry],.002f) : on ? null : On(At(v[Angle]),.030f),dry<0 ? 1.2f : 1);
        }
        float spin;

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            for(int i=0;i<n;i++) if(v[Oiled+i]<.5f) { to=points[i]; press=(to-pointer).magnitude<.006f; return; }
            if(!on) { to=At(v[Angle]); press=(to-pointer).magnitude<.012f; return; }
            press=true;
            to=At((side>=0 ? -1 : 1)*(v[Limit]+6));
        }
    }

    // A needle, a thread, two rows of holes.
    internal sealed class MendStitch : MendJob
    {
        Vector2[] holes;
        F.Cable[] threads;
        Ring next;
        bool on;
        int laid;
        const int Count=First;              // through so many of them
        int Tip => First+1;
        internal override float Unit => 1/2000f;
        internal override bool Sudden(int i) => i<=Count;

        protected override void Build()
        {
            holes=new Vector2[n*2];
            v=new float[First+3];
            next=new Ring(root,.0095f);
            float a=Any(0,6),tilt=Any(-.12f,.12f);
            F.Put(root,"Metal",F.Plate(.370f,.150f,.006f,.006f),F.Mat(new Color(.45f,.10f,.07f),.55f,.45f),new Vector3(0,-.045f,.030f));
            foreach(int s in new[]{-1,1})
            {
                var o=new List<Vector2>();
                float Edge(float x) => tilt*x+.010f*Mathf.Sin(x*16+a);
                for(int i=0;i<=14;i++) { float x=-.165f+.330f*i/14f; o.Add(new Vector2(x,Edge(x)+s*.0025f)); }
                for(int i=14;i>=0;i--) { float x=-.165f+.330f*i/14f; o.Add(new Vector2(x,Edge(x)+s*.050f)); }
                F.Put(root,"Leather",F.Slab(o,.007f,.0022f),F.Mat(s>0 ? F.Leather*1.25f : F.Leather,0,.32f),new Vector3(0,0,.022f));
                if(s>0) continue;
                for(int i=0;i<holes.Length;i++) { float x=-.140f+.280f*i/(holes.Length-1f)+Any(-.004f,.004f); holes[i]=new Vector2(x,Edge(x)+(i%2==0 ? -1 : 1)*Any(.013f,.021f)); }
            }
            threads=new F.Cable[holes.Length];
            for(int i=0;i<holes.Length;i++)
            {
                F.Put(root,"Hole",F.Lathe(16,.0030f,0,.0030f,.0006f,0,.0004f),F.Mat(new Color(.03f,.02f,.015f)),On(holes[i],-.0148f),default,false);
                threads[i]=new F.Cable(root,8,.0013f,F.Mat(F.Cream,0,.25f));
                threads[i].body.gameObject.SetActive(false);
            }
        }

        internal override void Work(in MendHand h)
        {
            tool=MendTool.Needle;
            pointer=h.at;
            pressed=h.held;
            v[Tip]=h.at.x; v[Tip+1]=h.at.y;
            int count=Mathf.RoundToInt(v[Count]);
            if(count>=holes.Length) return;
            float off=(holes[count]-h.at).magnitude;
            if(h.down)
            {
                acted=true;
                // Taken up again from the last hole as well.
                on=off<.012f*h.room || count>0 && (holes[count-1]-h.at).magnitude<.016f*h.room;
                if(!on) { if(Mathf.Abs(h.at.y)<.06f) Slip(.45f); return; }
            }
            if(!h.held) on=false;
            if(!on) return;
            acted=true;
            if(off>=.0085f*h.room) return;
            v[Count]=++count;
            if(count==holes.Length) Finish();
        }

        internal override void Show(float dt)
        {
            int count=Mathf.RoundToInt(v[Count]);
            for(int i=0;i<threads.Length;i++)
            {
                bool drawn=i>0 && i<count,live=i==count && i>0 && !Done;
                var body=threads[i].body.gameObject;
                if(body.activeSelf!=(drawn || live)) body.SetActive(drawn || live);
                if(live) threads[i].Hang(On(holes[i-1],-.013f),On(new Vector2(v[Tip],v[Tip+1]),.010f),.004f,.006f);
                else if(drawn && i>=laid) threads[i].Hang(On(holes[i-1],-.0135f),On(holes[i],-.0135f),0,.0022f);
            }
            if(count>laid) Hear("mend_thread",holes[Mathf.Clamp(count-1,0,holes.Length-1)],.6f,8);
            laid=count;
            next.At(count<holes.Length ? On(holes[count],-.010f) : null);
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            wheel=0;
            int count=Mathf.RoundToInt(v[Count]);
            to=holes[Mathf.Min(count,holes.Length-1)];
            press=on || (to-pointer).magnitude<.005f;
        }
    }

    // Bent blades: the tip is drawn back to the mark.
    internal sealed class MendBend : MendJob
    {
        readonly Transform[] arms=new Transform[5];
        readonly bool[] bent=new bool[5];
        int on=-1;
        Ring next;
        static readonly Vector2 hub=new(0,.005f);
        int I(int i) => First+i;            // degrees off
        int Set(int i) => First+5+i;        // 1: straight, and it stays so
        internal override float Unit => 1/500f;

        protected override void Build()
        {
            v=new float[First+10];
            next=new Ring(root,.013f);
            F.Put(root,"Vice",F.Plate(.300f,.040f,.024f,.006f),F.Mat(new Color(.22f,.28f,.32f),.7f,.4f),new Vector3(0,-.118f,.030f));
            var wheel=F.Node(root,"Impeller",On(hub,-.012f));
            wheel.localScale=Vector3.one*1.35f;
            F.Put(wheel,"Disc",F.Lathe(40,.070f,0,.070f,.003f,0,.003f),F.Mat(F.Brass*.7f,.9f,.45f),Vector3.zero);
            F.Put(wheel,"Hub",F.Lathe(26,.019f,.002f,.019f,.015f,.017f,.017f,0,.017f),F.Mat(F.Brass,.95f,.6f),Vector3.zero);
            var which=Shuffled(5);
            for(int i=0;i<n;i++) bent[which[i]]=true;
            for(int i=0;i<5;i++)
            {
                arms[i]=F.Node(wheel,"Arm");
                MendFit.Blade(arms[i]);
                v[I(i)]=bent[i] ? Any(20,34)*(dice.Next(2)==0 ? 1 : -1) : 0;
                v[Set(i)]=bent[i] ? 0 : 1;
                var mark=F.Node(wheel,"Mark");
                mark.localRotation=Quaternion.Euler(0,0,-i*72);
                F.Put(mark,"Line",F.Plate(.0030f,.010f,.0008f,.0006f,.0002f),F.Mat(F.Amber,0,.3f,F.Amber*.8f),new Vector3(-.018f,.0755f,-.002f),default,false);
            }
        }

        const float Tip=.0675f*1.35f,Lead=-15.5f;  // the blade is curved, its tip runs behind
        Vector2 At(int i) => hub+Circle(Vector2.zero,Tip,(i*72+v[I(i)]+Lead)/360);

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            pressed=on>=0;
            if(h.down && on<0)
            {
                float best=.030f*h.room;
                for(int i=0;i<5;i++) if(v[Set(i)]<.5f && (At(i)-h.at).magnitude is var d && d<best) { best=d; on=i; }
                if(on>=0) Hear("mend_pick",h.at,.5f,8);
            }
            if(on<0) return;
            acted=true;
            if(h.held)
            {
                var way=h.at-hub;
                float want=Mathf.DeltaAngle(on*72+Lead,Mathf.Atan2(way.x,way.y)*Mathf.Rad2Deg);
                v[I(on)]=Mathf.MoveTowards(v[I(on)],Mathf.Clamp(want,-40,40),h.dt*120);
                return;
            }
            float off=Mathf.Abs(v[I(on)]),room=6*h.room;
            if(off<room)
            {
                if(off>room*.45f) fault=Mathf.Min(1,fault+.10f*off/room);
                v[I(on)]=0;
                v[Set(on)]=1;
            }
            on=-1;
            for(int i=0;i<5;i++) if(v[Set(i)]<.5f) return;
            Finish();
        }

        internal override void Show(float dt)
        {
            int first=-1;
            for(int i=0;i<5;i++)
            {
                arms[i].localRotation=Quaternion.Euler(0,0,-(i*72+v[I(i)]));
                if(Over(Set(i),.5f)) Hear("mend_seat",At(i),.8f,16);
                if(first<0 && v[Set(i)]<.5f) first=i;
                creak+=Mathf.Abs(v[I(i)]-was[I(i)]);
            }
            if(creak>7) { creak=0; Hear("mend_squeak",hub,.45f,12); }
            next.At(first>=0 && on!=first ? On(At(first),.012f) : null);
        }
        float creak;

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            int want=on;
            for(int i=0;i<5 && want<0;i++) if(v[Set(i)]<.5f) want=i;
            if(want<0) return;
            if(on<0) { to=At(want); press=(to-pointer).magnitude<.006f; return; }
            to=hub+Circle(Vector2.zero,Tip,(want*72+Lead)/360);
            press=Mathf.Abs(v[I(want)])>1.2f;
        }
    }

    // Rust or glue that has to be rubbed off.
    internal sealed class MendWipe : MendJob
    {
        Vector2[] at;
        Transform[] stains;
        float speed;
        bool Rust => step.kind=="rust";
        int I(int i) => First+i;            // what is left of it

        protected override void Build()
        {
            at=new Vector2[n];
            stains=new Transform[n];
            v=new float[First+n];
            if(Rust)
            {
                F.Put(root,"Shaft",F.Lathe(48,.045f,-.180f,.045f,.180f),F.Mat(F.Steel,.95f,.6f),new Vector3(0,0,.045f),Quaternion.Euler(0,90,0));
                foreach(float x in new[]{-.150f,.150f}) F.Put(root,"Collar",F.Lathe(48,.045f,-.016f,.057f,-.016f,.060f,-.012f,.060f,.012f,.057f,.016f,.045f,.016f),F.Mat(MendFit.PumpCoat,.6f,.4f),new Vector3(x,0,.045f),Quaternion.Euler(0,90,0));
            }
            else
            {
                const float wide=.095f,tall=.112f;
                var stone=F.Own(Color.white,0,.55f);
                stone.SetTexture("_BaseMap",MendFit.Face());
                var o=new List<Vector2>();
                for(int i=0;i<40;i++) { float a=i*Mathf.PI/20; o.Add(new Vector2(Mathf.Cos(a)*wide,Mathf.Sin(a)*tall)); }
                var mesh=F.Slab(o,.014f,.005f);
                var p=mesh.vertices;
                var uv=new Vector2[p.Length];
                for(int i=0;i<uv.Length;i++) uv[i]=new Vector2(p[i].x/(2.1f*wide)+.5f,p[i].y/(2.1f*tall)+.5f);
                mesh.uv=uv;
                F.Put(root,"Face",mesh,stone,new Vector3(0,.005f,.022f));
            }
            for(int i=0;i<n;i++)
            {
                at[i]=Rust ? new Vector2(-.112f+.224f*i/(n-1f),Any(-.020f,.020f)) : new Vector2(0,.005f)+Circle(Vector2.zero,Any(.030f,.068f),(i+Any(-.2f,.2f))/n);
                v[I(i)]=1;
                var o=new List<Vector2>();
                for(int k=0;k<14;k++) o.Add(Circle(Vector2.zero,Any(.014f,.022f),k/14f));
                stains[i]=F.Put(root,"Stain",F.Slab(o,Rust ? .0022f : .0038f,Rust ? .0010f : .0030f),Rust ? F.Mat(F.Rust,.1f,.08f) : F.Mat(new Color(.80f,.62f,.26f),0,.92f),On(at[i],Rust ? .0048f : -.0082f),default,false);
            }
        }

        internal override void Work(in MendHand h)
        {
            tool=Rust ? MendTool.Brush : MendTool.Cloth;
            pointer=h.at;
            pressed=h.held;
            speed=Mathf.Lerp(speed,h.held ? h.move.magnitude/Mathf.Max(.001f,h.dt) : 0,.25f);
            if(!h.held) return;
            acted=true;
            float left=0;
            for(int i=0;i<n;i++)
            {
                float d=(at[i]-h.at).magnitude;
                if(d<.036f*h.room) v[I(i)]=Mathf.Max(0,v[I(i)]-h.move.magnitude*(1-.5f*d/.036f)*5.2f);
                left=Mathf.Max(left,v[I(i)]);
            }
            if(left<=0) Finish();
        }

        internal override void Show(float dt)
        {
            float rubbed=0;
            for(int i=0;i<n;i++)
            {
                float a=v[I(i)];
                rubbed+=was[I(i)]-a;
                float s=a>0 ? .35f+.65f*a : 0;
                stains[i].localScale=new Vector3(s,s,Mathf.Max(.05f,a));
                if(was[I(i)]>0 && a<=0) Hear("mend_gleam",at[i],.5f,8);
            }
            hums=Mathf.MoveTowards(hums,mine ? Mathf.Clamp01(speed*2.2f) : rubbed>0 ? .7f : 0,dt*6);
            Loop(Rust ? "mend_brush" : "mend_rub",hums>.02f && !Done,.7f*hums,.9f+.25f*hums,Rust ? 16 : 9);
            if(Rust && rubbed>.02f) Sparks(pointer,2,.2f);
        }
        float hums;

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            for(int i=0;i<n;i++)
                if(v[I(i)]>0) { to=at[i]+Circle(Vector2.zero,.014f,Time.time*2.2f); press=(at[i]-pointer).magnitude<.030f; return; }
        }
    }
}
