using System.Collections.Generic;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;
using F=DebtHunt.World.MendForge;

namespace DebtHunt.World
{
    // Parts that are dragged to their place and turned until they fit: a gasket, a tube, the wheels of a clock, the pieces of a face.
    internal sealed class MendFit : MendJob
    {
        sealed class Part { internal Transform body; internal int kind; internal bool turns; internal float reach; }
        readonly List<Part> parts=new();
        readonly List<(Vector2 at,int kind)> seats=new();
        readonly List<(Transform t,float ratio)> train=new();
        readonly List<(Vector2 at,float turn)> starts=new();
        int held=-1;
        float since;
        Vector2 grip;
        Ring next;
        const int Each=4;               // x, y, turns, seat+1
        int I(int part) => First+part*Each;
        bool Gears => step.kind=="gears";
        internal override bool Turns => !Gears;

        void Add(Transform body,int kind,bool turns,float reach,Vector2 at,float turn)
        {
            parts.Add(new Part {body=body,kind=kind,turns=turns,reach=reach});
            starts.Add((at,turn));
        }
        float Askew() => new[]{-120,-90,-60,60,90,120,150,180}[dice.Next(8)]/360f;

        protected override void Build()
        {
            next=new Ring(root,.03f);
            switch(step.kind)
            {
                case "gears": Train(); break;
                case "shards": Shards(); break;
                case "gasket": Gasket(); break;
                case "impeller":
                    F.Put(root,"Housing",F.Lathe(44,.100f,0,.100f,.026f,.088f,.030f,.082f,.026f,.082f,.004f,0,.004f),F.Mat(PumpCoat,.6f,.4f),new Vector3(0,.025f,.030f));
                    F.Put(root,"Shaft",F.Slab(Keyed(.0085f),.030f,.001f,"shaft"),F.Mat(F.Steel,.95f,.65f),new Vector3(0,.025f,.026f));
                    seats.Add((new Vector2(0,.025f),0));
                    Add(Impeller(root),0,true,.07f,new Vector2(Any(-.11f,.11f),-.080f),Askew());
                    break;
                case "tube": Tube(); break;
                case "lens": Lens(); break;
                default:
                    Bay(root);
                    seats.Add((new Vector2(0,.030f),0));
                    Add(Module(root,false),0,true,.07f,new Vector2(Any(-.09f,.09f),-.085f),Askew());
                    break;
            }
            v=new float[First+parts.Count*Each];
            for(int i=0;i<parts.Count;i++) { v[I(i)]=starts[i].at.x; v[I(i)+1]=starts[i].at.y; v[I(i)+2]=starts[i].turn; }
        }

        // --- what the parts look like ---------------------------------------------------------------------------------

        internal static readonly Color PumpCoat=new(.20f,.33f,.38f);

        internal static void Bay(Transform root)
        {
            F.Put(root,"Bay",F.Plate(.170f,.110f,.004f,.004f),F.Mat(F.Dark*1.5f,.3f,.3f),new Vector3(0,.035f,.032f));
            F.Put(root,"Plug",F.Plate(.060f,.012f,.014f,.002f),F.Mat(F.Cream*.8f,0,.4f),new Vector3(-.035f,.082f,.030f));
        }

        // Studs that stand unevenly: only one way round will do.
        void Gasket()
        {
            var studs=new[]{new Vector2(-.075f,.030f),new Vector2(.075f,.030f),new Vector2(.075f,-.034f),new Vector2(-.040f,-.034f)};
            var up=Vector2.up*.035f;
            F.Put(root,"Block",F.Plate(.230f,.125f,.020f,.012f),F.Mat(new Color(.36f,.37f,.38f),.7f,.35f),new Vector3(0,.035f,.030f));
            foreach(float x in new[]{-.032f,.032f}) F.Put(root,"Bore",F.Lathe(30,.024f,.0005f,0,.0005f),F.Mat(F.Dark,.4f,.5f),new Vector3(x,.035f,.0095f),default,false);
            foreach(var s in studs) F.Put(root,"Stud",F.Lathe(14,.0042f,0,.0042f,.020f,.003f,.022f,0,.022f),F.Mat(F.Steel,.9f,.5f),On(s+up,-.010f));
            var body=F.Node(root,"Gasket");
            F.Put(body,"Sheet",F.Slab(F.Rounded(.200f,.100f,.012f),.0035f,.0008f,"gasket"),F.Mat(new Color(.55f,.30f,.16f),.1f,.25f),Vector3.zero);
            foreach(float x in new[]{-.032f,.032f}) F.Put(body,"Hole",F.Lathe(30,.0255f,0,.0255f,.0010f,.022f,.0010f,.022f,.0004f,0,.0004f),F.Mat(new Color(.12f,.11f,.10f),.5f,.4f),new Vector3(x,0,-.0036f),default,false);
            foreach(var s in studs) F.Put(body,"Eye",F.Lathe(20,.0082f,0,.0082f,.0012f,.0050f,.0012f,.0050f,.0004f,0,.0004f),F.Mat(F.Brass,.8f,.5f),On(s,.0036f),default,false);
            seats.Add((up,0));
            Add(body,0,true,.09f,new Vector2(Any(-.05f,.05f),-.085f),Askew());
        }

        void Tube()
        {
            Frame(root);
            var body=F.Node(root,"Tube");
            F.Put(body,"Glass",F.Slab(F.Rounded(.200f,.148f,.030f),.020f,.009f,"tube"),F.Mat(new Color(.16f,.20f,.19f),.2f,.92f),Vector3.zero);
            F.Put(body,"Notch",F.Plate(.020f,.007f,.004f,.002f),F.Mat(F.Amber,.2f,.5f,F.Amber*.4f),new Vector3(0,.064f,-.020f),default,false);
            F.Put(root,"Mark",F.Plate(.020f,.006f,.002f,.002f),F.Mat(F.Amber,.2f,.5f,F.Amber*.4f),new Vector3(0,.111f,.0095f),default,false);
            seats.Add((new Vector2(0,.025f),0));
            Add(body,0,true,.10f,new Vector2(Any(-.07f,.07f),-.070f),new[]{-.25f,.25f,.5f,-1/6f}[dice.Next(4)]);
        }
        internal static void Frame(Transform root)
        {
            F.Put(root,"Frame",F.Plate(.240f,.185f,.020f,.020f),F.Mat(F.Wood,0,.45f),new Vector3(0,.025f,.030f));
            F.Put(root,"Hollow",F.Plate(.208f,.156f,.001f,.026f),F.Mat(F.Dark),new Vector3(0,.025f,.0096f),default,false);
        }

        void Lens()
        {
            F.Put(root,"Barrel",F.Lathe(44,.074f,0,.074f,.030f,.064f,.034f,.058f,.030f,.058f,.006f,0,.006f),F.Mat(F.Dark*1.6f,.7f,.5f),new Vector3(0,.030f,.030f));
            var mark=F.Mat(F.Amber,0,.4f,F.Amber*.5f);
            F.Put(root,"Mark",F.Plate(.006f,.012f,.002f,.001f),mark,new Vector3(0,.099f,-.004f),default,false);
            var body=F.Node(root,"Lens");
            F.Put(body,"Ring",F.Lathe(44,.056f,0,.056f,.012f,.049f,.014f,.047f,.010f),F.Mat(F.Brass,.95f,.68f),Vector3.zero);
            F.Put(body,"Glass",F.Lathe(40,.047f,.004f,.044f,.0085f,.034f,.0130f,.020f,.0160f,0,.0172f),F.Mat(new Color(.30f,.40f,.46f),.35f,.97f),Vector3.zero);
            F.Put(body,"Notch",F.Plate(.006f,.010f,.003f,.001f),mark,new Vector3(0,.0515f,-.012f),default,false);
            seats.Add((new Vector2(0,.030f),0));
            Add(body,0,true,.056f,new Vector2(Any(-.10f,.10f),-.080f),Askew());
        }

        static List<Vector2> Keyed(float r)
        {
            var o=new List<Vector2>();
            for(int i=0;i<=18;i++) { float a=(35+i*(290f/18))*Mathf.Deg2Rad; o.Add(new Vector2(Mathf.Sin(a)*r,Mathf.Cos(a)*r)); }
            return o;
        }
        internal static Transform Impeller(Transform root)
        {
            var body=F.Node(root,"Impeller");
            F.Put(body,"Disc",F.Lathe(40,.070f,0,.070f,.003f,0,.003f),F.Mat(F.Brass*.7f,.9f,.45f),Vector3.zero);
            for(int i=0;i<5;i++)
            {
                var arm=F.Node(body,"Arm");
                arm.localRotation=Quaternion.Euler(0,0,-i*72);
                Blade(arm);
            }
            F.Put(body,"Hub",F.Lathe(26,.019f,.002f,.019f,.015f,.017f,.017f,0,.017f),F.Mat(F.Brass,.95f,.6f),Vector3.zero);
            F.Put(body,"Hole",F.Slab(Keyed(.0092f),.0004f,.0001f,"hole"),F.Mat(F.Dark),new Vector3(0,0,-.0171f),default,false);
            return body;
        }
        internal static Transform Blade(Transform arm)
        {
            var o=new List<Vector2>();
            for(int k=0;k<=8;k++) { float t=k/8f; o.Add(new Vector2(-.018f*t*t-.0022f,.016f+.049f*t)); }
            for(int k=8;k>=0;k--) { float t=k/8f; o.Add(new Vector2(-.018f*t*t+.0022f,.016f+.049f*t)); }
            return F.Put(arm,"Blade",F.Slab(o,.013f,.0007f,"blade"),F.Mat(F.Brass*1.05f,.92f,.6f),new Vector3(0,0,-.002f));
        }
        internal static Transform Module(Transform root,bool dead)
        {
            var body=F.Node(root,"Module");
            F.Put(body,"Board",F.Plate(.130f,.085f,.004f,.003f),F.Mat(dead ? F.Board*.45f : F.Board,.1f,.5f),Vector3.zero);
            F.Put(body,"Plug",F.Plate(.056f,.009f,.008f,.001f),F.Mat(F.Cream,0,.4f),new Vector3(-.035f,.044f,-.001f));
            F.Put(body,"Core",F.Plate(.036f,.030f,.026f,.002f),F.Mat(new Color(.30f,.31f,.32f),.7f,.35f),new Vector3(.036f,-.016f,-.003f));
            F.Put(body,"Winding",F.Plate(.024f,.036f,.022f,.006f,.004f),F.Mat(dead ? F.Dark : F.Copper,.7f,.5f),new Vector3(.036f,-.016f,-.003f));
            for(int i=0;i<3;i++) F.Put(body,"Can",F.Lathe(20,.0085f,0,.0085f,.020f,.0075f,.022f,0,.022f),F.Mat(dead && i==1 ? F.Rust*.6f : new Color(.16f,.25f,.42f),.3f,.55f),new Vector3(-.046f+i*.021f,-.022f,-.003f));
            for(int i=0;i<4;i++) F.Put(body,"Resistor",F.Plate(.015f,.005f,.005f,.002f),F.Mat(new Color(.72f,.56f,.38f),0,.4f),new Vector3(-.045f+i*.022f,.016f,-.003f),default,false);
            if(dead) F.Put(body,"Burn",F.Lathe(20,.020f,.0002f,0,.0008f),F.Mat(new Color(.02f,.018f,.016f),0,.05f),new Vector3(-.020f,.002f,-.0045f),default,false);
            return body;
        }

        // Teeth of the same size: whatever touches runs together.
        void Train()
        {
            const float unit=.00172f;
            int[] teeth={12,16,20};
            float R(int t) => t*unit;
            var chain=new List<int> {9};
            foreach(int k in Shuffled(3)) chain.Add(teeth[k]);
            chain.Add(9);
            var at=Vector2.zero;
            var places=new List<Vector2> {at};
            float way=dice.Next(2)==0 ? 1 : -1;
            for(int i=1;i<chain.Count;i++)
            {
                float a=way*Any(24,38)*Mathf.Deg2Rad;
                at+=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(R(chain[i-1])+R(chain[i])+.0004f);
                places.Add(at);
                way=-way;
            }
            var middle=(places[0]+places[^1])*.5f;
            for(int i=0;i<places.Count;i++) places[i]+=new Vector2(0,.050f)-middle;
            Material brass=F.Mat(F.Brass,.95f,.62f),dark=F.Mat(F.Steel*.8f,.95f,.55f);
            F.Put(root,"Plate",F.Plate(.330f,.160f,.006f,.010f),F.Mat(F.Brass*.40f,.8f,.38f),new Vector3(0,.052f,.032f));
            Transform Wheel(int t,Material m)
            {
                var g=F.Node(root,"Wheel "+t);
                F.Put(g,"Teeth",F.Gear(t,R(t),.0065f),m,Vector3.zero);
                F.Put(g,"Hub",F.Lathe(22,.0070f,.006f,.0070f,.0100f,.0060f,.0110f,0,.0110f),m,Vector3.zero);
                int windows=t>15 ? 5 : t>10 ? 3 : 0;
                for(int k=0;k<windows;k++)
                {
                    float a=k*2*Mathf.PI/windows,far=R(t)*.62f;
                    F.Put(g,"Window",F.Lathe(18,R(t)*.20f,.0003f,0,.0003f),F.Mat(F.Brass*.14f,.5f,.3f),new Vector3(Mathf.Cos(a)*far,Mathf.Sin(a)*far,-.0066f),default,false);
                }
                return g;
            }
            float turned=1;
            for(int i=0;i<places.Count;i++)
            {
                F.Put(root,"Axle",F.Lathe(14,.0021f,0,.0021f,.026f,0,.027f),F.Mat(F.Steel,.95f,.7f),On(places[i],-.026f));
                float ratio=turned*9f/chain[i];
                if(i==0 || i==places.Count-1) { var g=Wheel(chain[i],dark); g.localPosition=On(places[i],-.016f); train.Add((g,ratio)); }
                else { seats.Add((places[i],chain[i])); train.Add((null,ratio)); }
                turned=-turned;
            }
            var tray=Shuffled(4);
            float[] x={-.145f,-.055f,.045f,.140f};
            int[] lie={12,16,20,dice.Next(2)==0 ? 14 : 18};
            for(int i=0;i<4;i++) Add(Wheel(lie[i],brass),lie[i],false,R(lie[i]),new Vector2(x[tray[i]],-.092f),0);
        }

        void Shards()
        {
            const float wide=.074f,tall=.088f;
            var middle=new Vector2(0,.034f);
            var core=new Vector2(Any(-.012f,.012f),Any(-.012f,.012f));
            var cuts=new float[n];
            for(int i=0;i<n;i++) cuts[i]=(i+Any(-.17f,.17f))*2*Mathf.PI/n;
            Vector2 Rim(float a) { float k=1+.03f*Mathf.Sin(a*7+1); return new Vector2(Mathf.Cos(a)*wide*k,Mathf.Sin(a)*tall*k); }
            var bend=new Vector2[n];
            for(int i=0;i<n;i++)
            {
                var e=Rim(cuts[i]);
                var side=new Vector2(-e.y,e.x).normalized;
                bend[i]=Vector2.Lerp(core,e,Any(.40f,.62f))+side*(Any(.006f,.012f)*(dice.Next(2)==0 ? 1 : -1));
            }
            var stone=F.Own(Color.white,0,.38f);
            stone.SetTexture("_BaseMap",Face());
            F.Put(root,"Stone",F.Lathe(48,1.40f,-.006f,1.34f,.006f,1.06f,.012f,1.06f,0,0,0),F.Mat(F.Marble*.92f,0,.30f),On(middle,-.018f)).localScale=new Vector3(wide,tall,1);
            F.Put(root,"Break",F.Lathe(44,1,.0004f,0,.0004f),F.Mat(F.Marble*.36f,0,.05f),On(middle,-.017f),default,false).localScale=new Vector3(wide*1.05f,tall*1.05f,1);
            var lie=Shuffled(n);
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                float a=cuts[i],b=cuts[j]+(j==0 ? 2*Mathf.PI : 0);
                var o=new List<Vector2> {core,bend[i]};
                for(int k=0;k<=7;k++) o.Add(Rim(Mathf.Lerp(a,b,k/7f)));
                o.Add(bend[j]);
                var c=Vector2.zero;
                foreach(var p in o) c+=p/o.Count;
                for(int k=0;k<o.Count;k++) o[k]=o[k]-c-(o[k]-c).normalized*.0004f;
                var mesh=F.Slab(o,.013f,.0013f);
                // The picture goes over all of them, so the features lead the eye.
                var at=mesh.vertices;
                var uv=new Vector2[at.Length];
                for(int k=0;k<uv.Length;k++) uv[k]=new Vector2((at[k].x+c.x)/(2.1f*wide)+.5f,(at[k].y+c.y)/(2.1f*tall)+.5f);
                mesh.uv=uv;
                var body=F.Node(root,"Fragment");
                F.Put(body,"Stone",mesh,stone,Vector3.zero);
                seats.Add((middle+c,i));
                Add(body,i,true,.045f,new Vector2((lie[i]%2==0 ? -1 : 1)*Any(.128f,.145f),.085f-.075f*(lie[i]/2)),Askew());
            }
        }

        // Brows, eyes, nose and mouth in soft grooves.
        static Texture2D face;
        internal static Texture2D Face()
        {
            if(face) return face;
            const int s=128;
            face=new Texture2D(s,s,TextureFormat.RGBA32,true) {name="Marble face",wrapMode=TextureWrapMode.Clamp};
            var px=new Color[s*s];
            float Groove(float d,float half) => Mathf.Exp(-d*d/(half*half));
            for(int y=0;y<s;y++)
                for(int x=0;x<s;x++)
                {
                    float u=(x+.5f)/s*2-1,w=(y+.5f)/s*2-1,m=Mathf.Abs(u),dark=0;
                    dark+=.55f*Groove(w-(.36f-.5f*(m-.36f)*(m-.36f)),.045f)*Mathf.Clamp01((m-.12f)*9)*Mathf.Clamp01((.66f-m)*9);        // brow
                    float eye=new Vector2((m-.36f)/.19f,(w-.17f)/.085f).magnitude;
                    dark+=.75f*Groove(eye-1,.20f)+.5f*Mathf.Exp(-eye*eye*7);
                    dark+=.50f*Groove(m-(.055f+.11f*Mathf.Clamp01((.12f-w)/.42f)),.032f)*Mathf.Clamp01((.22f-w)*8)*Mathf.Clamp01((w+.32f)*9);   // nose
                    dark+=.45f*Groove(w+.30f,.035f)*Mathf.Clamp01((.19f-m)*12);
                    dark+=.80f*Groove(w-(-.50f+.35f*m*m),.028f)*Mathf.Clamp01((.34f-m)*9);                                                   // mouth
                    dark+=.35f*Groove(w+.64f,.05f)*Mathf.Clamp01((.20f-m)*9);
                    dark+=.55f*Mathf.Clamp01((new Vector2(u,w).magnitude-.70f)*1.6f);
                    float vein=.06f*Mathf.PerlinNoise(x*.05f+3,y*.09f)+.05f*Mathf.PerlinNoise(x*.21f,y*.17f+9);
                    var c=F.Marble*(1-.62f*Mathf.Clamp01(dark)-vein);
                    c.a=1;
                    px[y*s+x]=c;
                }
            face.SetPixels(px);
            face.Apply(true,true);
            return face;
        }

        // --- the hand -------------------------------------------------------------------------------------------------

        int Seat(int part) => Mathf.RoundToInt(v[I(part)+3])-1;
        bool Taken(int seat) { for(int i=0;i<parts.Count;i++) if(Seat(i)==seat) return true; return false; }

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            pressed=held>=0;
            if(h.down && held<0)
            {
                float best=1;
                for(int i=0;i<parts.Count;i++)
                {
                    if(Seat(i)>=0) continue;
                    float far=(new Vector2(v[I(i)],v[I(i)+1])-h.at).magnitude/Mathf.Max(.030f,parts[i].reach);
                    if(far<best) { best=far; held=i; }
                }
                if(held>=0) { grip=new Vector2(v[I(held)],v[I(held)+1])-h.at; Hear("mend_pick",h.at,.5f,8); }
            }
            if(held<0) return;
            int k=I(held);
            acted=true;
            grip=Vector2.Lerp(grip,Vector2.zero,1-Mathf.Exp(-9*h.dt));
            v[k]=Mathf.Clamp(h.at.x+grip.x,-Half,Half);
            v[k+1]=Mathf.Clamp(h.at.y+grip.y,-High,High);
            if(parts[held].turns && h.wheel!=0) { v[k+2]+=h.wheel/12; Hear("mend_turn",h.at,.35f,6); }
            var at=new Vector2(v[k],v[k+1]);
            int near=-1;
            float reach=.017f*h.room;
            for(int s=0;s<seats.Count;s++) if((seats[s].at-at).magnitude<reach && !Taken(s)) { near=s; reach=(seats[s].at-at).magnitude; }
            bool fits=near>=0 && seats[near].kind==parts[held].kind,straight=!parts[held].turns || Mathf.Abs(Mathf.DeltaAngle(0,v[k+2]*360))<22*h.room;
            // Near enough and the right way round: it slides home by itself, as things do that fit.
            if(fits && straight)
            {
                v[k]=seats[near].at.x; v[k+1]=seats[near].at.y;
                v[k+2]=Mathf.Round(v[k+2]);
                v[k+3]=near+1;
                held=-1;
                bool all=true;
                for(int s=0;s<seats.Count;s++) all&=Taken(s);
                if(all) Finish();
                return;
            }
            if(h.held) return;
            // Forced where it does not belong.
            if(near>=0) { Slip(); v[k+1]-=.045f; }
            held=-1;
        }

        internal override void Show(float dt)
        {
            for(int i=0;i<parts.Count;i++)
            {
                int k=I(i);
                bool home=v[k+3]>.5f;
                var p=parts[i];
                float lift=!home ? .014f : step.kind switch {"shards" => -.006f, "gasket" => -.009f, "tube" or "lens" or "module" => -.014f, _ => -.016f};
                p.body.localPosition=Vector3.Lerp(p.body.localPosition,On(new Vector2(v[k],v[k+1]),lift),1-Mathf.Exp(-(home ? 16 : 30)*dt));
                if(!Gears || !Done) p.body.localRotation=Quaternion.Slerp(p.body.localRotation,Quaternion.Euler(0,0,-v[k+2]*360),1-Mathf.Exp(-20*dt));
                if(Over(k+3,.5f)) Hear(step.kind switch {"shards" => "mend_stone", "gears" => "mend_gear", _ => "mend_seat"},new Vector2(v[k],v[k+1]),.8f);
            }
            next.At(!Done && !Gears && step.kind!="shards" ? On(seats[0].at,.020f) : null,step.kind is "module" or "gasket" or "tube" ? 1.3f : 1);
            if(!Gears || !Done) return;
            since+=dt;
            foreach(var (t,ratio) in train) if(t) t.localRotation=Quaternion.Euler(0,0,-288*since*ratio);
            for(int i=0;i<parts.Count;i++) if(Seat(i)>=0) parts[i].body.localRotation=Quaternion.Euler(0,0,-288*since*train[Seat(i)+1].ratio);
            Loop("mend_train",true,.6f);
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            int want=held;
            for(int i=0;i<parts.Count && want<0;i++) if(Seat(i)<0) foreach(var s in seats) if(s.kind==parts[i].kind) want=i;
            if(want<0) return;
            int k=I(want);
            if(held<0) { to=new Vector2(v[k],v[k+1]); press=(to-pointer).magnitude<.006f; return; }
            press=true;
            float off=Mathf.DeltaAngle(0,v[k+2]*360);
            if(parts[want].turns && Mathf.Abs(off)>=16) { wheel=-Mathf.Sign(off); return; }
            for(int s=0;s<seats.Count;s++) if(seats[s].kind==parts[want].kind && !Taken(s)) to=seats[s].at;
        }
    }

    // What does not belong there comes out: gravel, broken glass, a dead module.
    internal sealed class MendClear : MendJob
    {
        Transform[] bodies;
        float[] far;
        float zone=.085f;
        readonly Vector2 middle=new(0,.022f);
        int held=-1;
        Vector2 grip;
        const int Each=3;               // x, y, out
        int I(int i) => First+i*Each;

        protected override void Build()
        {
            bodies=new Transform[n];
            far=new float[n];
            v=new float[First+n*Each];
            if(step.kind=="module")
            {
                zone=.055f;
                MendFit.Bay(root);
                bodies[0]=MendFit.Module(root,true);
                v[I(0)+1]=.030f;
                return;
            }
            bool glass=step.kind=="glass";
            if(glass) { zone=.095f; MendFit.Frame(root); }
            else
            {
                F.Put(root,"Housing",F.Lathe(44,.100f,0,.100f,.026f,.088f,.030f,.082f,.026f,.082f,.004f,0,.004f),F.Mat(MendFit.PumpCoat,.6f,.4f),new Vector3(0,middle.y,.030f));
                F.Put(root,"Shaft",F.Lathe(20,.0085f,0,.0085f,.024f,0,.024f),F.Mat(F.Steel,.95f,.6f),new Vector3(0,middle.y,.026f));
            }
            for(int i=0;i<n;i++)
            {
                float a=(i+Any(-.25f,.25f))*2*Mathf.PI/n,r=Any(.030f,.058f),size=glass ? Any(.020f,.030f) : Any(.009f,.013f);
                var o=new List<Vector2>();
                int corners=glass ? 4 : 9;
                for(int k=0;k<corners;k++) { float b=(k+Any(-.3f,.3f))*2*Mathf.PI/corners; o.Add(new Vector2(Mathf.Cos(b),Mathf.Sin(b))*(size*Any(glass ? .6f : .85f,1.1f))); }
                bodies[i]=F.Node(root,glass ? "Glass" : "Stone");
                F.Put(bodies[i],"Body",F.Slab(o,glass ? .0035f : size*1.1f,glass ? .0008f : size*.45f),glass ? F.Mat(new Color(.30f,.42f,.40f),.2f,.95f) : F.Mat(new Color(.42f,.39f,.35f)*Any(.8f,1.2f),0,.15f),Vector3.zero,Quaternion.Euler(0,0,Any(0,360)));
                v[I(i)]=middle.x+Mathf.Cos(a)*r;
                v[I(i)+1]=middle.y+Mathf.Sin(a)*r;
            }
        }

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            pressed=held>=0;
            if(h.down && held<0)
            {
                float best=step.kind=="module" ? .07f : .030f*h.room;
                for(int i=0;i<n;i++)
                {
                    if(v[I(i)+2]>.5f) continue;
                    float d=(new Vector2(v[I(i)],v[I(i)+1])-h.at).magnitude;
                    if(d<best) { best=d; held=i; }
                }
                if(held>=0) { grip=new Vector2(v[I(held)],v[I(held)+1])-h.at; Hear("mend_pick",h.at,.5f,8); }
            }
            if(held<0) return;
            acted=true;
            int k=I(held);
            // Glass that is torn out in a hurry cuts and falls back.
            if(step.kind=="glass" && h.move.magnitude/Mathf.Max(.001f,h.dt)>1.5f*h.room) { Slip(.6f); held=-1; return; }
            v[k]=h.at.x+grip.x;
            v[k+1]=h.at.y+grip.y;
            if((new Vector2(v[k],v[k+1])-middle).magnitude>zone+.022f)
            {
                v[k+2]=1;
                held=-1;
                bool all=true;
                for(int i=0;i<n;i++) all&=v[I(i)+2]>.5f;
                if(all) Finish();
            }
            else if(!h.held) held=-1;
        }

        internal override void Show(float dt)
        {
            for(int i=0;i<n;i++)
            {
                int k=I(i);
                bool gone=v[k+2]>.5f;
                if(Over(k+2,.5f)) Hear(step.kind=="glass" ? "mend_glass" : step.kind=="module" ? "mend_seat" : "mend_stone",new Vector2(v[k],v[k+1]),.6f);
                // It drops over the lower rim into the box.
                if(gone) far[i]+=dt*(.4f+far[i]*9);
                var at=On(new Vector2(v[k],v[k+1]-far[i]),gone ? .03f : i==held ? .02f : step.kind=="module" ? -.012f : -.012f);
                bodies[i].localPosition=gone ? at : Vector3.Lerp(bodies[i].localPosition,at,1-Mathf.Exp(-30*dt));
                if(gone) bodies[i].Rotate(0,0,220*dt,Space.Self);
                bool on=far[i]<.35f;
                if(bodies[i].gameObject.activeSelf!=on) bodies[i].gameObject.SetActive(on);
            }
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            int want=held;
            for(int i=0;i<n && want<0;i++) if(v[I(i)+2]<.5f) want=i;
            if(want<0) return;
            var at=new Vector2(v[I(want)],v[I(want)+1]);
            if(held<0) { to=at; press=(at-pointer).magnitude<.006f; return; }
            press=true;
            var way=(at-middle).magnitude<.012f ? Vector2.down : (at-middle).normalized;
            to=middle+way*(zone+.05f);
        }
    }

    // Loose ends that belong somewhere: leads to their posts, springs to their hooks.
    internal sealed class MendWires : MendJob
    {
        Vector2[] from,post;
        int[] goal;                     // which post a lead belongs to
        F.Cable[] cables;
        Transform[] plugs,levers;
        int held=-1,all;                // all: with the burnt one, which only has to come off
        Ring next;
        bool Springs => step.kind=="springs";
        bool Stove => step.kind=="stove";
        const int Each=3;               // x, y, joined
        int I(int i) => First+i*Each;

        protected override void Build()
        {
            all=n+(Stove ? 1 : 0);
            v=new float[First+all*Each];
            from=new Vector2[all];
            post=new Vector2[n];
            cables=new F.Cable[all];
            plugs=new Transform[all];
            levers=new Transform[n];
            goal=Shuffled(n);
            next=new Ring(root,.014f);
            Material brass=F.Mat(F.Brass,.95f,.6f),dark=F.Mat(F.Dark*1.6f,.2f,.4f);
            float down=Stove ? .022f : 0;
            for(int i=0;i<n;i++)
            {
                float t=n>1 ? i/(n-1f)-.5f : 0;
                from[i]=Springs ? new Vector2(t*.270f,.100f) : new Vector2(-.165f,-t*.170f-down);
                post[i]=Springs ? new Vector2(t*.270f,-.062f) : new Vector2(.140f,-t*.170f-down);
            }
            if(Springs)
            {
                F.Put(root,"Bar",F.Plate(.340f,.014f,.012f,.003f),brass,new Vector3(0,.104f,.022f));
                F.Put(root,"Bed",F.Plate(.340f,.050f,.008f,.004f),F.Mat(F.Brass*.5f,.8f,.4f),new Vector3(0,-.100f,.030f));
            }
            else foreach(float x in new[]{-.172f,.148f}) F.Put(root,"Strip",F.Plate(.030f,.215f,.012f,.004f),dark,new Vector3(x,-down,.030f));
            string card="";
            for(int i=0;i<n;i++)
            {
                int k=goal[i];
                // The post says whose it is. At the stove it has a number, and only the card knows the rest.
                string mark=Stove ? (k+1).ToString() : F.Letters[i].ToString();
                if(Springs)
                {
                    levers[k]=F.Node(root,"Lever",new Vector3(post[k].x,post[k].y-.034f,.020f));
                    F.Put(levers[k],"Arm",F.Plate(.022f,.056f,.006f,.003f),F.Mat(F.Steel,.9f,.5f),new Vector3(0,.018f,0));
                    F.Put(levers[k],"Hook",F.Lathe(20,.0040f,0,.0040f,.012f,.0062f,.012f,.0062f,.015f,0,.016f),brass,new Vector3(0,.034f,-.004f));
                    F.Label(levers[k],mark,new Vector3(0,.010f,-.0068f),.018f,F.Dark,.03f);
                }
                else
                {
                    F.Put(root,"Post",F.Lathe(20,.0085f,0,.0085f,.004f,.0040f,.005f,.0040f,.016f,.0052f,.017f,0,.018f),brass,On(post[k],-.018f));
                    F.Label(root,mark,On(post[k]+Vector2.right*.024f,-.010f),.020f,Stove ? F.Cream : F.Wires[i],.03f);
                }
                card+=(i>0 ? "    " : "")+F.Letters[i]+"-"+(k+1);
            }
            if(Stove)
            {
                F.Put(root,"Card",F.Plate(.260f,.032f,.0012f,.002f,.0003f),F.Mat(F.Cream,0,.1f),new Vector3(-.010f,.122f,.014f));
                F.Label(root,card,new Vector3(-.010f,.122f,.0120f),.021f,new Color(.12f,.10f,.09f),.25f);
            }
            for(int i=0;i<all;i++)
            {
                bool burnt=i>=n;
                int k=I(i);
                if(burnt) from[i]=new Vector2(-.040f,-.138f);
                var end=burnt ? post[dice.Next(n)] : Springs ? new Vector2(from[i].x+Any(-.028f,.028f),Any(.010f,.035f)) : new Vector2(Any(-.085f,.010f),from[i].y+Any(-.022f,.022f));
                v[k]=end.x; v[k+1]=end.y;
                cables[i]=new F.Cable(root,Springs ? 96 : 22,Springs ? .0009f : .0030f,Springs ? F.Mat(F.Steel*1.1f,.95f,.7f) : F.Mat(burnt ? new Color(.05f,.045f,.04f) : F.Wires[i],0,burnt ? .05f : .45f));
                plugs[i]=F.Node(root,"End",On(end));
                if(Springs) F.Put(plugs[i],"Eye",F.Lathe(20,.0062f,0,.0062f,.0024f,.0034f,.0024f,.0034f,0),F.Mat(F.Steel*1.1f,.95f,.7f),Vector3.zero);
                else F.Put(plugs[i],"Shoe",F.Lathe(18,.0085f,0,.0085f,.004f,.0042f,.004f,.0042f,0),F.Mat(burnt ? F.Rust*.5f : F.Copper,.85f,.5f),Vector3.zero);
                if(burnt) continue;
                var tag=F.Put(plugs[i],"Tag",F.Plate(.019f,.018f,.0012f,.002f,.0003f),F.Mat(F.Cream,0,.15f),new Vector3(-.019f,.002f,-.005f),default,false);
                F.Label(tag,F.Letters[i].ToString(),new Vector3(0,0,-.0018f),.017f,new Color(.12f,.10f,.09f),.03f);
                if(!Springs) F.Put(root,"Clamp",F.Lathe(6,.0075f,0,.0075f,.008f,0,.009f),brass,On(from[i],-.018f));
            }
        }

        bool In(int i) => v[I(i)+2]>.5f;
        bool Blocked(int k) => Stove && !In(n) && (new Vector2(v[I(n)],v[I(n)+1])-post[k]).magnitude<.012f;

        internal override void Work(in MendHand h)
        {
            pointer=h.at;
            pressed=held>=0;
            if(h.down && held<0)
            {
                float best=.026f*h.room;
                for(int i=all-1;i>=0;i--)
                {
                    if(In(i)) continue;
                    float d=(new Vector2(v[I(i)],v[I(i)+1])-h.at).magnitude;
                    if(d<best) { best=d; held=i; }
                }
                if(held>=0) Hear("mend_pick",h.at,.5f,8);
            }
            if(held<0) return;
            acted=true;
            int k=I(held);
            var to=Vector2.Lerp(new Vector2(v[k],v[k+1]),h.at,1-Mathf.Exp(-24*h.dt));
            v[k]=to.x; v[k+1]=to.y;
            if(held==n && Stove)
            {
                // The burnt one: far enough from every post and it is out of the way.
                bool off=true;
                foreach(var p in post) off&=(p-to).magnitude>.055f;
                if(off) { v[k+2]=1; held=-1; Check(); }
                else if(!h.held) held=-1;
                return;
            }
            int near=-1;
            float reach=.017f*h.room;
            for(int p=0;p<n;p++) if((post[p]-h.at).magnitude<reach) { reach=(post[p]-h.at).magnitude; near=p; }
            if(near>=0 && near==goal[held] && !Blocked(near))
            {
                v[k]=post[near].x; v[k+1]=post[near].y; v[k+2]=1;
                held=-1;
                Check();
                return;
            }
            if(h.held) return;
            if(near>=0) { Slip(); if(Springs) v[k+1]+=.060f; else v[k]-=.060f; }
            held=-1;
        }
        void Check() { for(int i=0;i<all;i++) if(!In(i)) return; Finish(); }

        internal override void Show(float dt)
        {
            for(int i=0;i<all;i++)
            {
                int k=I(i);
                bool burnt=i>=n,home=In(i) && !burnt;
                plugs[i].localPosition=Vector3.Lerp(plugs[i].localPosition,On(new Vector2(v[k],v[k+1]),home ? -.006f : i==held ? .016f : .004f),1-Mathf.Exp(-30*dt));
                var end=plugs[i].localPosition;
                if(Springs) cables[i].Coil(On(from[i],-.012f),end,.0052f,13);
                else cables[i].Hang(On(from[i],burnt ? -.02f : -.012f),end,.016f+.05f*Mathf.Max(0,.20f-(from[i]-new Vector2(v[k],v[k+1])).magnitude),.010f+.002f*i);
                if(!Over(k+2,.5f)) continue;
                Hear(burnt ? "mend_pick" : Springs ? "mend_spring" : "mend_plug",new Vector2(v[k],v[k+1]),.8f);
                if(!burnt && !Springs) Sparks(new Vector2(v[k],v[k+1]),4,.25f);
            }
            if(Springs) for(int i=0;i<n;i++) { var l=levers[goal[i]]; l.localRotation=Quaternion.Slerp(l.localRotation,Quaternion.Euler(In(i) ? -16 : 10,0,0),1-Mathf.Exp(-9*dt)); }
            // Only the burnt one is pointed out. The rest is to be read.
            next.At(Stove && !In(n) && held!=n ? On(new Vector2(v[I(n)],v[I(n)+1]),.010f) : null);
        }

        internal override void Pilot(out Vector2 to,out bool press,out float wheel)
        {
            to=pointer; press=false; wheel=0;
            int want=held;
            for(int i=all-1;i>=0 && want<0;i--) if(!In(i)) want=i;
            if(want<0) return;
            var at=new Vector2(v[I(want)],v[I(want)+1]);
            if(held<0) { to=at; press=(at-pointer).magnitude<.006f; return; }
            press=true;
            to=want==n ? new Vector2(-.040f,-.090f) : post[goal[want]];
        }
    }
}
