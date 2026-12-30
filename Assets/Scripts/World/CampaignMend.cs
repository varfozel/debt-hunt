using System;
using System.Collections.Generic;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    internal struct MendHand
    {
        internal Vector2 at,move;           // on the board, metres
        internal bool held,down,up;
        internal float wheel;               // notches
        internal float room;                // 1, more with a friend at his side
        internal float dt;
    }

    internal enum MendTool { None, Tweezers, Wrench, Iron, Torch, Driver, Oil, Needle, Cloth, Brush }

    // One step of a repair. Everything that can be seen of it is in the numbers v and in the seed, so a friend who looks on sees the same
    // work. The one who works changes the numbers (Work), everybody draws them (Show) and hears what has changed.
    internal abstract class MendJob
    {
        internal Rules.Step step;
        internal Transform root;            // the board: x to the right, y up, the eye on the side of -z
        internal float[] v=Array.Empty<float>();
        internal float fault;               // 0 to 1, only on the machine of the one who works
        internal bool loud,acted;           // since the last report
        internal bool Done => v[1]>.5f;
        internal virtual float Unit => 1/4000f;             // the finest step in which a number is told to the others
        internal virtual bool Turns => false;               // the wheel does something here
        internal virtual bool Sudden(int i) => i<First;     // jumps instead of gliding on their screens
        internal MendTool tool=MendTool.Tweezers;
        internal Vector2 pointer;           // where the tool is, drawn from this
        internal bool pressed;
        internal bool mine;
        protected System.Random dice;
        protected int n;
        protected float[] was;
        protected const int First=2;        // v[0]: mistakes so far, v[1]: done
        internal const float Half=.19f,High=.14f;

        internal static MendJob Make(Rules.Step step,int seed,Transform root)
        {
            MendJob job=step.chore switch
            {
                Rules.Chore.Fit => new MendFit(), Rules.Chore.Clear => new MendClear(), Rules.Chore.Bolts => new MendBolts(), Rules.Chore.Wires => new MendWires(),
                Rules.Chore.Solder or Rules.Chore.Weld => new MendSeam(), Rules.Chore.Tune => new MendTune(), Rules.Chore.Free => new MendFree(),
                Rules.Chore.Stitch => new MendStitch(), Rules.Chore.Bend => new MendBend(), Rules.Chore.Wipe => new MendWipe(), Rules.Chore.Keys => new MendKeys(),
                Rules.Chore.Dial => new MendDial(), _ => new MendPull()
            };
            job.step=step;
            job.root=root;
            job.dice=new System.Random(seed);
            job.n=job.dice.Next(step.least,step.most+1);
            job.Build();
            job.was=(float[])job.v.Clone();
            return job;
        }

        protected abstract void Build();
        internal abstract void Work(in MendHand hand);
        internal abstract void Show(float dt);
        // What a pair of hands that knows the way would do now: for the self-test.
        internal abstract void Pilot(out Vector2 to,out bool press,out float wheel);

        internal void Draw(float dt)
        {
            if(Rose(0,.5f)) { Hear("mend_miss",pointer,.9f,30); Sparks(pointer,5,.35f); }
            Show(dt);
            Array.Copy(v,was,v.Length);
        }

        // --- helpers ------------------------------------------------------------------------------------------------

        protected float Any(float a,float b) => a+(b-a)*(float)dice.NextDouble();
        protected int[] Shuffled(int count)
        {
            var a=new int[count];
            for(int i=0;i<count;i++) a[i]=i;
            for(int i=count-1;i>0;i--) { int j=dice.Next(i+1); (a[i],a[j])=(a[j],a[i]); }
            return a;
        }
        protected void Slip(float cost=1)
        {
            fault=Mathf.Min(1,fault+cost*Rules.Careless);
            v[0]+=1;
            loud=true;
        }
        protected void Finish() { v[1]=1; acted=true; }
        // Something has just grown over a mark: for sounds and sparks, here and on the machine of a friend.
        protected bool Rose(int i,float by) => v[i]-was[i]>=by || Mathf.Floor(v[i]+.5f)>Mathf.Floor(was[i]+.5f) && by>=.5f;
        protected bool Over(int i,float mark) => v[i]>=mark && was[i]<mark;
        protected Vector3 On(Vector2 p,float lift=0) => new(p.x,p.y,-lift);
        protected void Hear(string cue,Vector2 at,float loudness=.7f,float range=14) => CampaignSound.At(cue,root.TransformPoint(On(at)),loudness,range);
        protected void Loop(string cue,bool on,float loudness=.6f,float pitch=1,float range=16)
        {
            if(on) MendLoops.Ask(cue,root.position,loudness,range,pitch);
        }
        protected void Sparks(Vector2 at,int count,float force)
        {
            if(CampaignState.Active && CampaignState.Active.Scenery) CampaignState.Active.Scenery.Glints(root.TransformPoint(On(at,.008f)),count,force);
        }
        // How far round a point the hand has gone, in turns, clockwise.
        protected static float Round(in MendHand h,Vector2 about)
        {
            Vector2 now=h.at-about,then=now-h.move;
            if(now.magnitude<.005f || then.magnitude<.005f) return 0;
            return Mathf.Clamp(-Vector2.SignedAngle(then,now)/360,-.25f,.25f);
        }
        protected static Vector2 Circle(Vector2 about,float radius,float turns) => about+new Vector2(Mathf.Sin(turns*2*Mathf.PI),Mathf.Cos(turns*2*Mathf.PI))*radius;

        // A ring of light round the thing that comes next.
        protected sealed class Ring
        {
            readonly Transform body;
            readonly float size;
            internal Ring(Transform root,float radius)
            {
                size=radius;
                body=MendForge.Put(root,"Next",MendForge.Lathe(40,1,0,1,.0012f,1.09f,.0012f,1.09f,0),MendForge.Mat(MendForge.Amber,0,.3f,MendForge.Amber*1.7f),Vector3.zero,default,false);
                body.gameObject.SetActive(false);
            }
            internal void At(Vector3? where,float bigger=1)
            {
                if(body.gameObject.activeSelf!=where.HasValue) body.gameObject.SetActive(where.HasValue);
                if(!where.HasValue) return;
                body.localPosition=where.Value;
                float s=size*bigger*(1+.06f*Mathf.Sin(Time.time*5));
                body.localScale=new Vector3(s,s,1);
            }
        }
        protected static readonly int Base=Shader.PropertyToID("_BaseColor"),Glows=Shader.PropertyToID("_EmissionColor");
        static MaterialPropertyBlock block;
        protected static void Paint(Transform t,Color color,Color glow)
        {
            var r=t.GetComponent<MeshRenderer>();
            block??=new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(Base,color);
            block.SetColor(Glows,glow);
            r.SetPropertyBlock(block);
        }
    }

    // What hums, hisses and grinds goes on as long as somebody asks for it every frame.
    internal static class MendLoops
    {
        sealed class Voice { internal Vector3 at; internal float loud,range,pitch=1; internal int frame=-9; }
        static readonly Dictionary<string,Voice> voices=new();
        internal static void Ask(string cue,Vector3 at,float loud,float range,float pitch)
        {
            if(!voices.TryGetValue(cue,out var v)) voices[cue]=v=new Voice();
            v.at=at; v.loud=loud; v.range=range; v.pitch=pitch; v.frame=Time.frameCount;
        }
        internal static void Run(CampaignSound ears)
        {
            if(ears) foreach(var (cue,v) in voices) ears.Loop("mend "+cue,cue,v.at,v.loud,v.range,Time.frameCount<=v.frame+1,v.pitch);
        }
    }

    // The opened piece on the bench, for everybody in the cabin: a hatch that swings open, the board behind it, the tool, a lamp over it.
    internal sealed class MendStage
    {
        readonly Transform root,frame,lid,tray;
        readonly Light lamp;
        MendJob job;
        float[] told;
        internal int Index { get; private set; }=-1;
        internal int Seed { get; private set; }
        internal float DoneFor { get; private set; }    // seconds since the step was finished here
        MendTool shown=(MendTool)(-1);
        Transform tool;
        float open,swing;
        bool closing;
        internal readonly string prefab;
        internal MendJob Job => job;
        internal Transform Board => root;
        internal bool Closed => closing && open<=0;
        internal readonly float size;
        readonly bool flat;

        internal MendStage(Transform parent,string prefab,Vector3 at,Quaternion turn,float size,bool flat)
        {
            this.prefab=prefab;
            this.size=size;
            this.flat=flat;
            root=MendForge.Node(parent,"Work");
            root.SetPositionAndRotation(at,turn);
            root.localScale=Vector3.one*size;
            frame=MendForge.Node(root,"Hatch");
            var craft=flat ? Rules.Craft.Metal : Rules.BenchCraft(prefab);
            var coat=flat ? MendForge.Wood : craft switch {Rules.Craft.Electric => new Color(.13f,.15f,.15f), Rules.Craft.Fine => new Color(.20f,.125f,.07f), _ => new Color(.15f,.17f,.18f)};
            const float w=.43f,h=.33f;
            if(!flat)
            {
                MendForge.Put(frame,"Back",MendForge.Plate(w,h,.012f,.008f),MendForge.Mat(coat*.8f,.1f,.25f),new Vector3(0,0,.052f));
                foreach(var (x,y,a,b) in new[]{(0f,h*.5f-.007f,w,.014f),(0f,.007f-h*.5f,w,.014f),(w*.5f-.007f,0f,.014f,h),(.007f-w*.5f,0f,.014f,h)})
                    MendForge.Put(frame,"Rim",MendForge.Plate(a,b,.062f,.003f),MendForge.Mat(coat*1.25f,.35f,.4f),new Vector3(x,y,.052f));
                foreach(var (x,y) in new[]{(-1f,-1f),(1f,-1f),(-1f,1f),(1f,1f)})
                    MendForge.Put(frame,"Screw",MendForge.Lathe(18,.0045f,0,.0045f,.0015f,.003f,.0026f,0,.0026f),MendForge.Mat(MendForge.Steel,.9f,.55f),new Vector3(x*(w*.5f-.007f),y*(h*.5f-.007f),-.010f));
                lid=MendForge.Node(root,"Lid",new Vector3(-w*.5f,0,-.012f));
                MendForge.Put(lid,"Cover",MendForge.Plate(w,h,.004f,.008f),MendForge.Mat(coat*1.4f,.4f,.42f),new Vector3(w*.5f,0,0));
                for(int i=0;i<4;i++) MendForge.Put(lid,"Slot",MendForge.Plate(.16f,.006f,.001f,.003f,.0004f),MendForge.Mat(MendForge.Dark),new Vector3(w*.5f,-.03f+i*.02f,-.0042f),default,false);
            }
            tray=MendForge.Node(root,"Parts");
            var go=new GameObject("Work lamp");
            go.transform.SetParent(root,false);
            go.transform.localPosition=new Vector3(-.16f,.24f,-.34f);
            lamp=go.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.range=1.1f*size;
            lamp.color=new Color(1,.86f,.66f);
            lamp.intensity=0;
            lamp.shadows=LightShadows.None;
            CampaignSound.At("mend_open",at,.7f,14);
            Pose();
        }

        internal void Begin(Rules.Step step,int index,int seed,bool mine)
        {
            Clear();
            Index=index;
            Seed=seed;
            told=null;
            DoneFor=0;
            job=MendJob.Make(step,unchecked(seed*31+index*7919),MendForge.Node(tray,step.kind));
            job.mine=mine;
        }

        // What the machine of the one who works has reported.
        internal void Told(int index,short[] v,Vector2 at,byte tool,bool pressed)
        {
            if(job==null || job.mine || index!=Index || v==null || v.Length!=job.v.Length) return;
            told??=new float[v.Length];
            for(int i=0;i<v.Length;i++) told[i]=v[i]*job.Unit;
            aim=at;
            job.pressed=pressed;
            job.tool=(MendTool)Mathf.Min(tool,(int)MendTool.Brush);
        }
        Vector2 aim;
        internal short[] Report()
        {
            var r=new short[job.v.Length];
            for(int i=0;i<r.Length;i++) r[i]=(short)Mathf.Clamp(Mathf.RoundToInt(job.v[i]/job.Unit),short.MinValue,short.MaxValue);
            return r;
        }
        void Clear() { job=null; for(int i=tray.childCount-1;i>=0;i--) { tray.GetChild(i).gameObject.SetActive(false); UnityEngine.Object.Destroy(tray.GetChild(i).gameObject); } }

        internal void Close() { if(!closing) CampaignSound.At("mend_shut",root.position,.7f,14); closing=true; }
        internal void Destroy() { if(root) UnityEngine.Object.Destroy(root.gameObject); }

        // Where the head goes while he works: so near that the board fills the picture, a little from above.
        internal Pose Eye(float view)
        {
            float tall=job is MendTune {Wide: true} ? 1.0f : .49f,far=tall*.5f*size/Mathf.Tan(view*.5f*Mathf.Deg2Rad);
            var middle=job is MendTune {Wide: true} ? new Vector3(0,.20f,0) : new Vector3(0,-.012f,0);
            var from=root.TransformPoint(middle+new Vector3(0,.045f,-far/size));
            var to=root.TransformPoint(middle);
            return new Pose(from,Quaternion.LookRotation(to-from,flat ? root.up : Vector3.up));
        }

        void Pose()
        {
            float e=Mathf.SmoothStep(0,1,open);
            if(lid) lid.localRotation=Quaternion.Euler(0,Mathf.Lerp(0,152,e),0);
            if(lid && lid.gameObject.activeSelf!=(open<.98f)) lid.gameObject.SetActive(open<.98f);
            frame.localScale=Vector3.one*Mathf.Lerp(.96f,1,e);
            tray.gameObject.SetActive(open>.12f);
            lamp.intensity=.42f*e*size*size;
        }

        internal void Step(float dt)
        {
            float was=open;
            open=Mathf.MoveTowards(open,closing ? 0 : 1,dt*(closing ? 2.6f : 2.2f));
            if(was!=open) Pose();
            if(job==null) { Hold(MendTool.None); return; }
            if(told!=null)
            {
                float k=1-Mathf.Exp(-14*dt);
                for(int i=0;i<told.Length;i++) job.v[i]=job.Sudden(i) || Mathf.Abs(told[i]-job.v[i])<.0004f ? told[i] : Mathf.Lerp(job.v[i],told[i],k);
                job.pointer=Vector2.Lerp(job.pointer,aim,k);
            }
            if(dt>0) job.Draw(dt);
            if(job.Done) DoneFor+=dt;
            Hold(job.Done ? MendTool.None : job.tool);
            if(!tool) return;
            swing=Mathf.MoveTowards(swing,job.pressed ? 1 : 0,dt*9);
            tool.localPosition=new Vector3(job.pointer.x,job.pointer.y,-.013f-.012f*(1-swing));
        }

        // The tool: its tip is at the pointer, its handle leans to the lower right, out of the way.
        void Hold(MendTool what)
        {
            if(what==shown) return;
            shown=what;
            if(tool) UnityEngine.Object.Destroy(tool.gameObject);
            tool=null;
            if(what is MendTool.None or MendTool.Wrench) return;
            tool=MendForge.Node(root,what.ToString());
            var lean=MendForge.Node(tool,"Lean");
            lean.localRotation=Quaternion.FromToRotation(Vector3.back,new Vector3(.62f,-.60f,-.62f));
            Material steel=MendForge.Mat(MendForge.Steel,.95f,.62f),wood=MendForge.Mat(new Color(.50f,.25f,.10f),0,.5f),dark=MendForge.Mat(MendForge.Rubber,0,.4f);
            void Turned(Material m,int sides,params float[] line) => MendForge.Put(lean,"Part",MendForge.Lathe(sides,line),m,Vector3.zero,default,false);
            switch(what)
            {
                case MendTool.Tweezers:
                    foreach(int s in new[]{-1,1})
                        MendForge.Put(lean,"Leg",MendForge.Lathe(8,.0006f,0,.0022f,.05f,.0030f,.10f,.0012f,.115f),steel,Vector3.zero,Quaternion.Euler(0,s*3.2f,0),false);
                    break;
                case MendTool.Iron:
                    Turned(MendForge.Mat(MendForge.Copper,.9f,.5f,new Color(.55f,.16f,.03f)),16,0,0,.0012f,.002f,.0030f,.016f,.0030f,.030f);
                    Turned(steel,16,.0052f,.028f,.0052f,.075f);
                    Turned(wood,18,.0052f,.075f,.0110f,.082f,.0095f,.12f,.0110f,.165f,0,.168f);
                    break;
                case MendTool.Torch:
                    Turned(MendForge.Mat(MendForge.Copper,.9f,.5f),16,.0022f,.012f,.0036f,.016f,.0048f,.050f);
                    Turned(MendForge.Mat(MendForge.Brass,.9f,.55f),16,.0048f,.050f,.0092f,.054f,.0092f,.082f,.0070f,.086f);
                    Turned(dark,18,.0070f,.086f,.0125f,.092f,.0125f,.175f,0,.178f);
                    break;
                case MendTool.Driver:
                    Turned(steel,10,0,0,.0020f,.004f,.0020f,.080f);
                    Turned(MendForge.Mat(new Color(.62f,.12f,.08f),0,.65f),8,.0040f,.080f,.0105f,.088f,.0105f,.145f,0,.150f);
                    break;
                case MendTool.Oil:
                    Turned(steel,12,.0010f,0,.0026f,.050f,.0040f,.062f);
                    Turned(MendForge.Mat(new Color(.18f,.30f,.24f),.6f,.6f),22,.0040f,.062f,.024f,.074f,.024f,.118f,.018f,.126f,0,.127f);
                    break;
                case MendTool.Needle:
                    Turned(steel,8,0,0,.0010f,.012f,.0010f,.062f,0,.064f);
                    break;
                case MendTool.Cloth:
                    MendForge.Put(tool,"Cloth",MendForge.Plate(.050f,.040f,.013f,.012f,.005f),MendForge.Mat(new Color(.62f,.55f,.43f),0,.05f),new Vector3(0,0,.006f),Quaternion.Euler(0,0,12),false);
                    break;
                case MendTool.Brush:
                    MendForge.Put(tool,"Hair",MendForge.Plate(.044f,.016f,.012f,.002f),MendForge.Mat(MendForge.Brass*.8f,.7f,.3f),new Vector3(0,0,.008f),default,false);
                    MendForge.Put(tool,"Back",MendForge.Plate(.050f,.020f,.010f,.004f,.003f),wood,new Vector3(0,0,-.004f),default,false);
                    MendForge.Put(tool,"Stick",MendForge.Plate(.100f,.013f,.009f,.005f,.003f),wood,new Vector3(.066f,-.030f,-.006f),Quaternion.Euler(0,0,-32),false);
                    break;
            }
        }
    }
}
