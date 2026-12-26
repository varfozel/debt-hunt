using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // What the forest costs and how it looks. Both need a graphics card. A window is not needed: everything is drawn into a texture,
    // so the same code runs on a desktop and in a session where nobody sits.
    internal sealed partial class CampaignAutotest
    {
        // Sixty frames on an RTX 2060 are about thirteen milliseconds on the RTX 3060 of this PC.
        const double Budget=13;

        IEnumerable<Step> Perf()
        {
            Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("a picture to measure",60,Film(1920,1080));
            yield return Do("saving",60,CostOfSaving());
            yield return Do("day",60,Hour(false,.35f));
            yield return Do("day, road",240,Ride("day, road",6,20));
            yield return Do("day, in the woods",240,Wander("day, woods",4.6f,18));
            foreach(var kind in new[]{Kind.Sawmill,Kind.Settlement,Kind.Storage})
                yield return Do("day, "+kind,120,Around("day, "+kind,kind,14));
            yield return Do("day, from the tower",120,FromTheTower("day, tower",12));
            yield return Do("day, cabin",120,AtTheCabin("day, cabin",12));
            yield return Do("night",60,Hour(true,.5f));
            yield return Do("night, road with a lamp",240,Ride("night, road",6,20,true));
            yield return Do("night, in the woods with a lamp",240,Wander("night, woods",4.6f,18,true));
            yield return Do("night, cabin with everything on",120,AtTheCabin("night, cabin",12));
            yield return Do("night, two wolves and a flare",120,Brawl("night, wolves and a flare",8));
            yield return Do("leave",120,LeaveIfInside());
            foreach(var (condition,name) in new[]{(WorldCondition.Downpour,"storm"),(WorldCondition.Fog,"fog")})
            {
                yield return Chapter(name);
                yield return Must(name+": start",900,EnterWith(condition));
                yield return Must(name+": a picture to measure",60,Film(1920,1080));
                yield return Do(name+": day",60,Hour(false,.4f));
                yield return Do(name+": day, road",240,Ride(name+", day, road",6,14));
                yield return Do(name+": night",60,Hour(true,.5f));
                yield return Do(name+": night, road",240,Ride(name+", night, road",6,14,true));
                yield return Do(name+": night, cabin",120,AtTheCabin(name+", night, cabin",10));
                yield return Do(name+": leave",120,LeaveIfInside());
            }
            yield return Do("write it down",10,Costs());
        }

        // Only the fight: does the picture stand still when the wolf turns up?
        IEnumerable<Step> Fight()
        {
            Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("a picture to measure",60,Film(1920,1080));
            yield return Do("night",60,Hour(true,.5f));
            yield return Do("night, cabin with everything on",120,AtTheCabin("night, cabin",6));
            foreach(string name in new[]{"the first fight","the second fight"}) yield return Do(name,120,Brawl(name,8));
            yield return Do("leave",120,LeaveIfInside());
        }

        // Only the forest floor: what grows there costs time on every step a player takes.
        IEnumerable<Step> Woods()
        {
            Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("a picture to measure",60,Film(1920,1080));
            yield return Do("day",60,Hour(false,.35f));
            yield return Do("day, in the woods",240,Wander("day, woods",4.6f,18));
            yield return Do("day, cabin",120,AtTheCabin("day, cabin",8));
            yield return Do("night",60,Hour(true,.5f));
            yield return Do("night, in the woods with a lamp",240,Wander("night, woods",4.6f,18,true));
            yield return Do("night, cabin with everything on",120,AtTheCabin("night, cabin",8));
            yield return Do("leave",120,LeaveIfInside());
        }

        IEnumerable<Step> Shots()
        {
            Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("a picture",60,Film(1920,1080));
            yield return Do("day",300,DayAlbum());
            yield return Do("the screen",120,ScreenAlbum());
            yield return Do("night",400,NightAlbum());
            yield return Do("leave",120,LeaveIfInside());
            foreach(var (condition,name) in new[]{(WorldCondition.Downpour,"15_storm"),(WorldCondition.Fog,"16_fog")})
            {
                yield return Chapter(name);
                yield return Must(name+": start",900,EnterWith(condition));
                yield return Must(name+": a picture",60,Film(1920,1080));
                yield return Do(name,200,WeatherAlbum(name,condition==WorldCondition.Downpour));
                yield return Do(name+": leave",120,LeaveIfInside());
            }
            yield return Do("all of them",10,Album());
        }

        IEnumerator EnterWith(WorldCondition condition)
        {
            int seed=101;
            while(seed<400 && WorldCampaign.Create(session.Grid.recipe,seed).Condition!=condition) seed++;
            yield return Enter(seed);
        }

        // --- film ------------------------------------------------------------------------------------

        RenderTexture film;
        Texture2D print,dot;
        Camera lens;
        int drawn;
        bool byHand;                                                    // without a window nothing is drawn unless somebody asks
        Camera Shown => lens ? lens : Eye;

        void Drawn(ScriptableRenderContext context,Camera camera) { if(camera==Shown) drawn++; }

        IEnumerator Film(int width,int height)
        {
            Need("there is a graphics card",!Blind,"this scenario cannot run with -nographics");
            if(!film)
            {
                film=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB) {name="Autotest film"};
                Need("the picture can be made",film.Create());
                print=new Texture2D(width,height,TextureFormat.RGB24,false);
                dot=new Texture2D(1,1,TextureFormat.RGB24,false);
                RenderPipelineManager.endCameraRendering+=Drawn;
            }
            guarded=true;
            Eye.targetTexture=film;
            byHand=false;
            drawn=0;
            yield return Frames(5);
            byHand=drawn==0;
            Expose();
            Need("the camera draws",drawn>0);
            Note($"{width} x {height}, drawn {(byHand ? "by the test" : "by the game")}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, {SystemInfo.graphicsDeviceName}");
        }

        void Expose() { if(byHand) Shown.Render(); }

        // The card has finished when a pixel can be read.
        void Finish()
        {
            var old=RenderTexture.active;
            RenderTexture.active=film;
            dot.ReadPixels(new Rect(0,0,1,1),0,0,false);
            RenderTexture.active=old;
        }

        // The hands of the clock. Only for pictures and measuring, every other scenario waits.
        static readonly FieldInfo elapsed=typeof(DayNightCycle).GetField("phaseElapsed",BindingFlags.NonPublic|BindingFlags.Instance);
        IEnumerator Hour(bool night,float progress)
        {
            if(Day.IsNight!=night) { if(night) Day.ForceStartNight(); else Day.ForceStartNextDay(); }
            Need("the clock can be set",elapsed!=null);
            elapsed.SetValue(Day,progress*Day.CurrentPhaseDuration);
            Day.SetPaused(true);
            Hunt.Calm();
            yield return Rest(3);                                        // sky, fog and weather follow slowly
        }

        // Up and down with the head. The game keeps this angle for itself.
        static readonly FieldInfo nod=typeof(PlayerCamera).GetField("verticalRotation",BindingFlags.NonPublic|BindingFlags.Instance);
        void Face(Vector3 at)
        {
            var way=at-Eye.transform.position;
            var flat=Vector3.ProjectOnPlane(way,Vector3.up);
            if(flat.sqrMagnitude>.001f) Me.transform.rotation=Quaternion.LookRotation(flat);
            nod?.SetValue(Me.GetComponentInChildren<PlayerCamera>(),-Mathf.Atan2(way.y,flat.magnitude)*Mathf.Rad2Deg);
        }

        // --- measuring -----------------------------------------------------------------------------------

        [Serializable] sealed class Take
        {
            public string name;
            public int frames,hitches,firstHitches,collections;
            // Milliseconds. "frame" is everything one after the other when the test draws itself, "real" is what a player would get.
            public double real,fps,low1,frame,median,p95,p99,worst,firstWorst,submit,wait,cpu,render,gpu,garbage;
            public List<Fact> meters=new();
        }
        [Serializable] sealed class Sheet
        {
            public string device,quality,version; public int width,height; public bool byHand; public double saveMs,saveKb;
            public List<Take> takes=new();
        }
        readonly Sheet sheet=new();

        static readonly (string name,string stat,int kind,double scale,string unit)[] meters=
        {
            ("main thread","Main Thread",0,1e-6,"ms"), ("render thread","Render Thread",0,1e-6,"ms"), ("graphics card","GPU Frame Time",1,1e-6,"ms"),
            ("draw calls","Draw Calls Count",1,1,""), ("batches","Total Batches Count",1,1,""), ("set pass calls","SetPass Calls Count",1,1,""),
            ("triangles","Triangles Count",1,1e-6,"M"), ("shadow casters","Shadow Casters Count",1,1,""),
            ("used memory","Total Used Memory",2,1/1048576.0,"MB"), ("process memory","System Used Memory",2,1/1048576.0,"MB"),
            ("textures","Texture Memory",2,1/1048576.0,"MB"), ("meshes","Mesh Memory",2,1/1048576.0,"MB"),
            ("garbage per frame","GC Allocated In Frame",2,1,"B")
        };

        // The first way through loads and compiles things, it is told apart. The second one is measured.
        IEnumerator Measured(string name,float seconds,Action<float> move)
        {
            var take=new Take {name=name};
            var times=new List<double>(20000);
            var late=new List<string>();
            var watch=new Stopwatch();
            for(float t=0;t<seconds;)
            {
                watch.Restart();
                move(t);
                Expose();
                if(byHand) Finish();
                yield return null;
                double ms=watch.Elapsed.TotalMilliseconds;
                take.firstWorst=Math.Max(take.firstWorst,ms);
                if(ms>50) take.firstHitches++;
                if(ms>40) late.Add(FormattableString.Invariant($"{ms:0} ms at -{seconds-t:0.00} s"));
                t+=(float)ms/1000*2.5f;
            }
            var recorders=meters.Select(m=>ProfilerRecorder.StartNew(m.kind==0 ? ProfilerCategory.Internal : m.kind==1 ? ProfilerCategory.Render : ProfilerCategory.Memory,m.stat,1)).ToArray();
            var sums=new double[meters.Length];
            var counts=new int[meters.Length];
            var timing=new FrameTiming[1];
            double submit=0,wait=0,cpu=0,render=0,gpu=0,garbage=0;
            int timed=0;
            long managed=GC.GetTotalMemory(false);
            int collections=GC.CollectionCount(0);
            var part=new Stopwatch();
            yield return null;
            for(double t=0;t<seconds;)
            {
                watch.Restart();
                move((float)t);
                if(byHand)
                {
                    part.Restart();
                    Expose();
                    submit+=part.Elapsed.TotalMilliseconds;
                    Finish();
                    wait+=part.Elapsed.TotalMilliseconds;
                }
                FrameTimingManager.CaptureFrameTimings();
                if(FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].cpuFrameTime>0)
                {
                    cpu+=Math.Max(0,timing[0].cpuMainThreadFrameTime);
                    render+=timing[0].cpuRenderThreadFrameTime;
                    gpu+=timing[0].gpuFrameTime;
                    timed++;
                }
                for(int i=0;i<recorders.Length;i++) if(recorders[i].Valid && recorders[i].LastValue>0) { sums[i]+=recorders[i].LastValue; counts[i]++; }
                long now=GC.GetTotalMemory(false);
                if(now>managed) garbage+=now-managed;
                managed=now;
                yield return null;
                double ms=watch.Elapsed.TotalMilliseconds;
                times.Add(ms);
                if(ms>40) late.Add(FormattableString.Invariant($"{ms:0} ms at {t:0.00} s"));
                t+=ms/1000;
            }
            if(!Check($"{name}: measured",times.Count>10,times.Count)) yield break;
            int n=times.Count;
            take.collections=GC.CollectionCount(0)-collections;
            take.frames=n;
            take.frame=times.Average();
            take.hitches=times.Count(t=>t>50);
            times.Sort();
            take.median=times[n/2];
            take.p95=times[Math.Min(n-1,(int)(n*.95))];
            take.p99=times[Math.Min(n-1,(int)(n*.99))];
            take.worst=times[n-1];
            double slow=times.Skip(n-Math.Max(1,n/100)).Average();
            take.submit=submit/n;
            take.wait=(wait-submit)/n;
            take.garbage=garbage/n;
            if(timed>0) { take.cpu=cpu/timed; take.render=render/timed; take.gpu=gpu/timed; }
            for(int i=0;i<recorders.Length;i++)
            {
                if(counts[i]>0) take.meters.Add(new Fact {name=meters[i].name,value=Math.Round(sums[i]/counts[i]*meters[i].scale,3),unit=meters[i].unit});
                recorders[i].Dispose();
            }
            // Drawn by hand, processor and card work one after the other. In the game they work at the same time.
            take.real=!byHand ? take.frame : take.gpu>0 ? Math.Max(take.frame-take.wait,Math.Max(take.render,take.gpu)) : Math.Max(take.frame-take.wait,take.wait+take.submit*.5);
            take.fps=1000/take.real;
            take.low1=1000/(slow*take.real/take.frame);
            sheet.takes.Add(take);
            Measure(name+": frame",take.real,"ms");
            Measure(name+": one percent low",take.low1,"fps");
            Note(FormattableString.Invariant($"{n} frames, all in a row {take.frame:0.0} ms, median {take.median:0.0}, p99 {take.p99:0.0}, worst {take.worst:0} ms; submit {take.submit:0.0}, wait {take.wait:0.0}, card {take.gpu:0.0}; ")+
                FormattableString.Invariant($"first look: worst {take.firstWorst:0} ms, {take.firstHitches} hitches; garbage {take.garbage:0} B a frame, {take.collections} collections; ")+
                string.Join(", ",take.meters.Select(m=>FormattableString.Invariant($"{m.name} {m.value:0.##} {m.unit}"))));
            if(late.Count>0) Note("stood still: "+string.Join(", ",late.Take(24)));
            Check($"{name}: sixty frames a second",take.real<=Budget,FormattableString.Invariant($"{take.real:0.0} ms, {Budget} allowed on this card"));
            Check($"{name}: no long hitches",take.hitches<=1,$"{take.hitches} frames over 50 ms");
            Check($"{name}: hardly any garbage",take.garbage<4096,$"{take.garbage:0} bytes a frame");
        }

        // The same road every time: the longest one that leaves the cabin.
        List<Vector3> Longest()
        {
            var road=State.Grid.routes.Where(r=>r.from==WorldGrid.Site.Base || r.to==WorldGrid.Site.Base).OrderByDescending(Length).First();
            var points=road.points.ToList();
            if(road.to==WorldGrid.Site.Base) points.Reverse();
            return points;
        }
        static float Length(WorldGrid.Route road)
        {
            float sum=0;
            for(int i=1;i<road.points.Length;i++) sum+=Flat(road.points[i-1],road.points[i]);
            return sum;
        }

        static Vector3 Along(List<Vector3> points,float metres)
        {
            for(int i=1;i<points.Count;i++)
            {
                float leg=Flat(points[i-1],points[i]);
                if(metres<=leg) return Vector3.Lerp(points[i-1],points[i],leg>0 ? metres/leg : 0);
                metres-=leg;
            }
            return points[^1];
        }

        IEnumerator Ride(string name,float pace,float seconds,bool lamp=false)
        {
            var road=Longest();
            Lamp(lamp);
            yield return Measured(name,seconds,t=>
            {
                var p=Along(road,24+t*pace);
                var ahead=Along(road,24+t*pace+7);
                if(State.Ground(p,out var floor)) Warp(floor);
                Face(ahead+Vector3.up*1.2f+Quaternion.Euler(0,Mathf.Sin(t*.5f)*50,0)*(ahead-p));
            });
            Lamp(false);
        }

        // From one small place to the next, straight through the trees, as somebody goes who searches.
        IEnumerator Wander(string name,float pace,float seconds,bool lamp=false)
        {
            var open=State.Grid.Spots.Select(s=>s.at).ToList();
            var way=new List<Vector3> {State.Home.transform.position};
            while(open.Count>0 && way.Count<14)
            {
                var next=open.OrderBy(p=>Flat(p,way[^1])).First();
                open.Remove(next);
                way.Add(next);
            }
            Lamp(lamp);
            yield return Measured(name,seconds,t=>
            {
                var p=Along(way,20+t*pace);
                var ahead=Along(way,20+t*pace+7);
                if(State.Ground(p,out var floor)) Warp(floor);
                Face(ahead+Vector3.up*1.2f+Quaternion.Euler(0,Mathf.Sin(t*.5f)*50,0)*(ahead-p));
            });
            Lamp(false);
        }

        IEnumerator Around(string name,Kind kind,float seconds)
        {
            var site=State.SiteOf(kind);
            var middle=site.transform.position;
            float ring=Mathf.Clamp(site.radius*.9f,10,26);
            yield return Measured(name,seconds,t=>
            {
                var p=middle+Quaternion.Euler(0,t/seconds*360,0)*Vector3.forward*ring;
                if(State.Ground(p,out var floor)) Warp(floor);
                Face(middle+Vector3.up*2.5f);
            });
        }

        IEnumerator FromTheTower(string name,float seconds)
        {
            var top=State.Scenery.LadderTop;
            Need("the tower has a top",top);
            Warp(State.Ground(top.position+Vector3.up,out var floor) ? floor : top.position);
            yield return Frames(3);
            yield return Measured(name,seconds,t=>Face(Eye.transform.position+Quaternion.Euler(8,t/seconds*360,0)*Vector3.forward*20));
        }

        IEnumerator AtTheCabin(string name,float seconds)
        {
            FenceOn();
            var home=State.Home.transform;
            var p=home.TransformPoint(0,0,-9.5f);
            Warp(State.Ground(p,out var floor) ? floor : p);
            Lamp(Day.IsNight);
            yield return Measured(name,seconds,t=>Face(Eye.transform.position+Quaternion.Euler(0,home.eulerAngles.y+t/seconds*360,0)*Vector3.forward*15));
            Lamp(false);
        }

        // The worst moment of a night: both wolves in the lamp, a flare on the ground.
        IEnumerator Brawl(string name,float seconds)
        {
            yield return Clearing(10);
            Hunt.Night(3);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            var away=(there-here).normalized;
            int i=0;
            foreach(var wolf in Hunt.Out) Bring(wolf,there+Vector3.Cross(Vector3.up,away)*(i++==0 ? 1.4f : -1.4f));
            Warp(here);
            Lamp(true);
            Hold("Flare");
            Face(there);
            Click();
            yield return Measured(name,seconds,t=>Face(there+Vector3.up));
            Lamp(false);
            Hunt.Calm();
        }

        IEnumerator CostOfSaving()
        {
            var watch=Stopwatch.StartNew();
            const int n=10;
            for(int i=0;i<n;i++) State.SaveNow();
            sheet.saveMs=watch.Elapsed.TotalMilliseconds/n;
            sheet.saveKb=new FileInfo(session.SavePath).Length/1024.0;
            Measure("one save",sheet.saveMs,"ms");
            Measure("size of a save",sheet.saveKb,"KB");
            Check("a save fits between two frames",sheet.saveMs<8,FormattableString.Invariant($"{sheet.saveMs:0.0} ms"));
            yield break;
        }

        IEnumerator Costs()
        {
            sheet.device=report.device;
            sheet.quality=QualitySettings.names[QualitySettings.GetQualityLevel()];
            sheet.version=report.game;
            sheet.width=film.width;
            sheet.height=film.height;
            sheet.byHand=byHand;
            File.WriteAllText(Path.Combine(folder,"perf.json"),JsonUtility.ToJson(sheet,true));
            Measure("memory at the end",Profiler.GetTotalAllocatedMemoryLong()/1048576.0,"MB");
            Check("every place was measured",sheet.takes.Count>=14,sheet.takes.Count);
            yield break;
        }

        // --- pictures ---------------------------------------------------------------------------------------

        int pictures;
        string Pictures => Directory.CreateDirectory(Path.Combine(folder,"pictures")).FullName;

        void Develop(string path)
        {
            var old=RenderTexture.active;
            RenderTexture.active=film;
            print.ReadPixels(new Rect(0,0,film.width,film.height),0,0,false);
            RenderTexture.active=old;
            print.Apply(false);
            File.WriteAllBytes(path,print.EncodeToJPG(93));
            pictures++;
            // A black or empty picture is a finding of its own.
            var px=print.GetPixels32();
            double sum=0,squares=0;
            int n=0;
            for(int i=0;i<px.Length;i+=97) { double v=(px[i].r+px[i].g*2+px[i].b)/4.0; sum+=v; squares+=v*v; n++; }
            double mean=sum/n,spread=Math.Sqrt(Math.Max(0,squares/n-mean*mean));
            Check(Path.GetFileName(path)+" shows something",spread>2 && mean>1.5,FormattableString.Invariant($"brightness {mean:0}, contrast {spread:0}"));
        }

        // Several frames, so that streaming, exposure and smoothing over time have settled.
        // Unity stops looping particles that no camera draws, and by hand no camera draws between two pictures.
        void Breathe()
        {
            if(!byHand) return;
            foreach(var p in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                var main=p.main;
                main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            }
        }

        IEnumerator Settle(float seconds)
        {
            Breathe();
            // By processor one picture takes longer than the whole wait. The game lives on its own first: fires grow, smoke rises.
            if(byHand) for(float left=2.5f;left>0;left-=Time.deltaTime) yield return null;
            for(double end=Real+seconds;Real<end;) { Expose(); yield return null; }
            Expose();
        }

        // Through the eyes of the player, hands and lamp included.
        IEnumerator Portrait(string name,Vector3 feet,Vector3 at,float seconds=1.2f)
        {
            Warp(feet);
            Breathe();
            if(byHand) for(float left=2.5f;left>0;left-=Time.deltaTime) { Face(at); yield return null; }
            for(double end=Real+seconds;Real<end;) { Face(at); Expose(); yield return null; }
            Expose();
            Develop(Path.Combine(Pictures,name+".jpg"));
        }

        // From a tripod. The player stands under it, unseen.
        IEnumerator Shoot(string name,Vector3 eye,Vector3 at,float view=58,float seconds=1.2f)
        {
            yield return null; // The hands hide the real thing behind their own copy of it only at the end of a frame.
            var mine=Eye;
            var hidden=Me.GetComponentsInChildren<Renderer>(true).Where(r=>!r.forceRenderingOff).ToArray();
            var go=new GameObject("Autotest lens") {tag="MainCamera"};
            try
            {
                lens=go.AddComponent<Camera>();
                lens.CopyFrom(mine);
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(mine.GetUniversalAdditionalCameraData()),lens.GetUniversalAdditionalCameraData());
                lens.targetTexture=film;
                lens.fieldOfView=view;
                go.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
                foreach(var r in hidden) r.forceRenderingOff=true;
                Warp(State.Ground(eye,out var floor) ? floor : eye);
                mine.enabled=false;
                yield return Settle(seconds);
                Develop(Path.Combine(Pictures,name+".jpg"));
            }
            finally
            {
                lens=null;
                Destroy(go);
                if(mine) mine.enabled=true;
                foreach(var r in hidden) if(r) r.forceRenderingOff=false;
            }
        }

        // The nearest place to the wanted one from which most of the thing can be seen.
        Vector3 Tripod(Vector3 target,float distance,float bearing,float height,float body=2)
        {
            var best=target+Quaternion.Euler(0,bearing,0)*Vector3.forward*distance+Vector3.up*height;
            float score=float.NegativeInfinity;
            for(int k=0;k<24;k++)
            {
                float turn=(k+1)/2*15*(k%2==0 ? 1 : -1);
                foreach(float part in new[]{1,.86f,.72f})
                {
                    if(!State.Ground(target+Quaternion.Euler(0,bearing+turn,0)*Vector3.forward*distance*part,out var floor)) continue;
                    var p=floor+Vector3.up*height;
                    if(Physics.CheckSphere(p,.7f,~0,QueryTriggerInteraction.Ignore)) continue;
                    var across=Vector3.Cross(Vector3.up,(target-p).normalized);
                    float open=0;
                    for(int i=0;i<9;i++)
                    {
                        var way=target+across*((i%3-1)*body*.8f)+Vector3.up*(i/3*body*.4f)-p;
                        float wanted=Mathf.Max(1,way.magnitude-body);
                        // Branches have no colliders. A trunk close to the line stands for them.
                        open+=Physics.SphereCast(p,.6f,way.normalized,out var hit,wanted,~0,QueryTriggerInteraction.Ignore) ? hit.distance/wanted : 1;
                    }
                    float s=open/9-Mathf.Abs(turn)/360-(1-part)*.4f;
                    if(s>score) { score=s; best=p; }
                }
            }
            return best;
        }

        IEnumerator OfPlace(string name,Kind kind,float bearing,float height=1.7f,float up=2.4f,float near=1.1f)
        {
            var site=State.SiteOf(kind);
            var target=site.transform.position;
            if(State.Ground(target,out var floor)) target.y=Mathf.Min(target.y,floor.y);
            float distance=Mathf.Clamp(site.radius*near,9,30);
            yield return Shoot(name,Tripod(target+Vector3.up*1.6f,distance,site.transform.eulerAngles.y+bearing,height,Mathf.Clamp(site.radius*.35f,2,7)),target+Vector3.up*up);
        }

        IEnumerator DayAlbum()
        {
            var home=State.Home.transform;
            var gate=State.Scenery.Gates[0];
            yield return Hour(false,.38f);
            yield return Shoot("01_cabin_day",Tripod(home.position+Vector3.up*1.6f,13,home.eulerAngles.y+205,1.75f,4),home.position+Vector3.up*2.2f);
            yield return Portrait("02_cabin_inside",home.TransformPoint(1.4f,.12f,-1.9f),State.Scenery.Radio.position+Vector3.down*.15f);
            var road=Longest();
            State.Ground(Along(road,70),out var spot);
            yield return Shoot("04_road_day",spot+Vector3.up*1.7f,Along(road,84)+Vector3.up*1.3f);
            yield return OfPlace("05_sawmill",Kind.Sawmill,200);
            yield return OfPlace("06_radio",Kind.Radio,190,1.6f,6,1.25f);
            yield return OfPlace("07_settlement",Kind.Settlement,180);
            yield return OfPlace("08_storage",Kind.Storage,170);
            yield return OfPlace("09_danger",Kind.Danger,180);
            // From where somebody looks through the binoculars.
            if(Check("somebody can stand on the tower",Reach(Device(State.Key(Kind.Lookout,"glass")),out var deck)>0))
            {
                var ahead=Vector3.ProjectOnPlane(deck.aim-deck.foot,Vector3.up).normalized;
                yield return Shoot("10_from_the_tower",deck.foot+Vector3.up*1.68f,deck.foot+Vector3.up*1.1f+ahead*12,66);
            }
            yield return Hour(false,.93f);
            FenceOn();
            yield return Shoot("03_generator_dusk",Tripod(State.Scenery.GeneratorPosition,6.5f,home.eulerAngles.y+150,1.6f,1.2f),State.Scenery.GeneratorPosition+Vector3.up*.3f);
            // Extra: how the gate and its lamps look to somebody who comes home late.
            yield return Shoot("17_gate_dusk",gate.position+gate.rotation*new Vector3(1.2f,1.7f,9),gate.position+Vector3.up*1.6f);
        }

        IEnumerator NightAlbum()
        {
            var home=State.Home.transform;
            yield return Hour(true,.45f);
            FenceOn();
            var camp=State.SiteOf(Kind.Camp);
            string fire=camp.Socket("fire");
            if(Device(fire) && !State.On(fire)) { Hold("Loot_ScrapMetal"); State.Use(fire,Near(fire)); }
            if(!State.On(fire)) State.TestLevel(fire,1);
            var flames=Device(fire) ? Device(fire).transform.position : camp.transform.position;
            yield return Shoot("11_camp_fire",Tripod(flames+Vector3.up*.6f,6,camp.transform.eulerAngles.y+160,1.4f,1),flames+Vector3.up*.7f);
            yield return Shoot("12_cabin_night",Tripod(home.position+Vector3.up*1.6f,12.5f,home.eulerAngles.y+160,1.7f,4),home.position+Vector3.up*2);

            yield return Clearing(9);
            Hunt.Night(3);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            var wolf=Wolf;
            Need("he is out",wolf);
            foreach(var other in Hunt.Out.ToArray()) if(other!=wolf) other.Withdraw();
            var spot=here;
            var before=there;
            Warp(spot);
            Lamp(true);
            Bring(wolf,before);
            Turn(wolf,spot);
            yield return Portrait("13_wolf_in_the_lamp",spot,before+Vector3.up*1.3f,.7f);
            Bring(wolf,before);
            wolf.ApplyFlareBlind(12,12); // The camera needs its time to settle, and he must still be there.
            Turn(wolf,spot);
            yield return Shoot("18_wolf_portrait",before+(spot-before).normalized*3.4f+Vector3.up*1.5f+Vector3.Cross(Vector3.up,(spot-before).normalized)*1.2f,before+Vector3.up*1.35f,46,.5f);
            Lamp(false);

            // At the wire, seen from the yard.
            var gate=State.Scenery.Gates[0];
            var outside=gate.position+gate.rotation*new Vector3(4.5f,0,1.4f);
            var inside=gate.position+gate.rotation*new Vector3(1.5f,0,-6);
            if(State.Ground(inside,out var yard)) inside=yard;
            Warp(inside);
            Lamp(true);
            Bring(wolf,outside);
            Turn(wolf,inside);
            Hunt.Spark(outside);
            yield return Portrait("14_wolf_at_the_fence",inside,outside+Vector3.up*1.3f,.35f);
            Lamp(false);
            Hunt.Calm();
        }

        static void Turn(Component who,Vector3 to)
        {
            var way=Vector3.ProjectOnPlane(to-who.transform.position,Vector3.up);
            if(way.sqrMagnitude>.01f) who.transform.rotation=Quaternion.LookRotation(way);
        }

        IEnumerator WeatherAlbum(string name,bool night)
        {
            yield return Hour(night,night ? .45f : .12f);
            FenceOn();
            yield return Rest(3);
            var home=State.Home.transform;
            if(night) yield return Shoot(name,Tripod(home.position+Vector3.up*1.6f,12.5f,home.eulerAngles.y+190,1.7f,4),home.position+Vector3.up*2.2f);
            else
            {
                var road=Longest();
                State.Ground(Along(road,60),out var spot);
                yield return Shoot(name,spot+Vector3.up*1.7f,Along(road,74)+Vector3.up*1.3f);
            }
        }

        // Canvas pictures need no window, the pages of the menu do.
        IEnumerator ScreenAlbum()
        {
            yield return Hour(false,.5f);
            Lamp(false);
            guarded=false;
            Warp(State.Ground(Doorstep()-State.Home.transform.forward*3,out var floor) ? floor : Doorstep());
            Money(1240);
            EmptyPockets();
            Hold("Loot_ScrapMetal");
            Hold("Loot_OldTools");
            Hold("Flare");
            State.Say("Believe me, this is only a test. The money is already in the cash box.",20);
            Face(State.Home.transform.position+Vector3.up*1.6f);
            yield return Rest(1.5f);
            yield return Screened("20_screen");
            foreach(var page in new[]{CampaignMenu.Page.Pause,CampaignMenu.Page.Settings,CampaignMenu.Page.Shop,CampaignMenu.Page.Board,CampaignMenu.Page.Journal})
            {
                if(Application.isBatchMode) { Note("pages of the menu need a window"); break; }
                paused=true;
                CampaignMenu.Show(page);
                yield return Rest(.7f);
                yield return Screened("21_page_"+page);
                CampaignMenu.Close();
                yield return Frames(3);
                paused=false;
            }
            Body.TakeDamage(1);
            yield return Rest(.4f);
            yield return Screened("22_screen_hurt");
            guarded=true;
            EmptyPockets();
        }

        IEnumerator Screened(string name)
        {
            if(!Application.isBatchMode)
            {
                var back=Eye.targetTexture;
                Eye.targetTexture=null;
                yield return Frames(3);
                ScreenCapture.CaptureScreenshot(Path.Combine(Pictures,name+".png"));
                yield return Frames(4);
                if(Eye) Eye.targetTexture=back;
                pictures++;
                yield break;
            }
            // Hung in front of the camera for a moment. Colours pass through the lens then, the places are right.
            var hung=FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
            foreach(var c in hung) { c.renderMode=RenderMode.ScreenSpaceCamera; c.worldCamera=Eye; c.planeDistance=Eye.nearClipPlane+.01f; }
            for(int i=0;i<4;i++) { Canvas.ForceUpdateCanvases(); Expose(); yield return null; }
            Canvas.ForceUpdateCanvases();
            Expose();
            Develop(Path.Combine(Pictures,name+".jpg"));
            foreach(var c in hung) if(c) { c.renderMode=RenderMode.ScreenSpaceOverlay; c.worldCamera=null; }
        }

        IEnumerator Album()
        {
            Measure("pictures",pictures);
            Check("all pictures were taken",pictures>=18,pictures);
            yield break;
        }

        // --- a look at any moment --------------------------------------------------------------------------------

        // Called at named moments and at every failed check. Costs nothing where there is no card.
        int snaps;
        void Snap(string name)
        {
            if(Blind || ended || snaps>=60 || !session) return;
            snaps++;
            string file=Path.Combine(Pictures,$"snap{snaps:00}_{string.Concat(name.Select(c=>char.IsLetterOrDigit(c) ? c : '_'))}");
            if(!Application.isBatchMode) { ScreenCapture.CaptureScreenshot(file+".png"); return; }
            var eye=session.Playing && Me ? Eye : Camera.main;
            if(!eye) return;
            var small=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var old=RenderTexture.active;
            var target=eye.targetTexture;
            var copy=new Texture2D(small.width,small.height,TextureFormat.RGB24,false);
            try
            {
                eye.targetTexture=small;
                eye.Render();
                RenderTexture.active=small;
                copy.ReadPixels(new Rect(0,0,small.width,small.height),0,0,false);
                copy.Apply(false);
                File.WriteAllBytes(file+".jpg",copy.EncodeToJPG(85));
            }
            catch(Exception e) { Write("no picture: "+e.Message); }
            finally
            {
                eye.targetTexture=target;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(small);
                Destroy(copy);
            }
        }
    }
}
