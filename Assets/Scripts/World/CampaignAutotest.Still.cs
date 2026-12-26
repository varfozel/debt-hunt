using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // The picture behind the lobby, Resources/Menu/Forest.png: the cabin at night with a lit window exactly where CampaignSkin.Scene.cs
    // expects it. DebtHunt.exe -dhtest still -dhstill "ORDERS", one after the other, separated by semicolons:
    //   search                           48 small pictures on three sheets, their poses are in the log. Without orders this is all it does
    //   again 16                         the best sixteen of them once more, in the light that was ordered meanwhile
    //   pose x,y,z,field,window[,tilt]   one of them once more, as wide as the last "wide" said
    //   print x,y,z,field,window[,tilt]  the chosen one: pictures/Forest.png, 2560 x 1440, without grain and dark corners. The next is Forest_1
    //   mist .2 | hour .5 | sky FullMoon | power 1 | wide 1280      for everything that follows
    //   light E:/night.json              other numbers of CampaignLook, when they are newer than the build
    //   pass 40                          that many seconds go by, the clouds move on
    //   wait                             goes on with the lines that somebody adds to orders.txt beside the log, until one of them is "end"
    internal sealed partial class CampaignAutotest
    {
        const float PaneX=.57f,PaneY=.8f;                               // from the left and from the top, "Home" of the menu
        // The middle of the panes that shine, in the space of the cabin. The fourth window is shut.
        static readonly (string name,Vector3 at,Vector3 way)[] shining=
        {
            ("front",new(2.024f,1.702f,-2.713f),Vector3.back), ("left",new(-3.357f,1.702f,0),Vector3.left),
            ("right",new(3.357f,1.702f,0),Vector3.right)
        };
        static readonly PropertyInfo sky=typeof(CampaignState).GetProperty("World",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
        float haze=.2f,late=.5f,tilt=3;
        int wide=640,stills,sheets,prints;
        readonly List<(float score,Vector3 from,float field,int window)> poses=new();

        IEnumerable<Step> Postcard()
        {
            Quick();
            yield return Must("start",1200,Enter(report.seed));
            yield return Must("a picture",120,Film(640,360));
            yield return Must("the lens",300,Mount());
            foreach(string order in Argument("-dhstill","search").Split(';'))
                if(order.Trim().Length>0) yield return Do(order.Trim(),3600,Obey(order.Trim()));
            yield return Do("leave",300,Dismount());
        }

        static float Value(string s,float fallback) => float.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out float v) ? v : fallback;

        IEnumerator Obey(string order)
        {
            var words=order.Split(new[]{' '},2,StringSplitOptions.RemoveEmptyEntries);
            string rest=words.Length>1 ? words[1].Trim() : "";
            var q=rest.Split(',').Select(s=>Value(s,float.NaN)).ToArray();
            bool pose=q.Length is 5 or 6 && !q.Any(float.IsNaN) && q[4]>=0 && q[4]<shining.Length;
            switch(words[0])
            {
                case "search": yield return Search(); yield return Sheets(48); break;
                case "again": yield return Sheets((int)Value(rest,16)); break;
                case "pose" when pose: tilt=q.Length>5 ? q[5] : 3; yield return Small(q); break;
                case "print" when pose: tilt=q.Length>5 ? q[5] : 3; yield return Large(q); break;
                case "mist": haze=Value(rest,haze); break;
                case "hour": late=Value(rest,late); yield return Hour(true,late); break;
                case "sky" when Enum.TryParse<WorldCondition>(rest,out var world): sky.SetValue(State,world); yield return Steady(150); break;
                case "power": State.TestTank(CampaignRules.TankSize); State.TestLevel(CampaignState.Power,Value(rest,1)); break;
                case "light": JsonUtility.FromJsonOverwrite(File.ReadAllText(rest),CampaignLook.Active); break;
                case "wide": wide=Mathf.Clamp((int)Value(rest,wide),160,2560); break;
                case "pass": yield return Steady((int)(Value(rest,0)*30)); break;
                case "wait": yield return Await(); break;
                default: Check("an order that can be obeyed",false,order,false); break;
            }
        }

        IEnumerator Await()
        {
            string path=Path.Combine(folder,"orders.txt");
            for(int done=0;;)
            {
                // Somebody looks at the last picture. The night does not go on meanwhile, and the wolf does not come.
                Quick(1/30f,0);
                string[] lines=Array.Empty<string>();
                if(File.Exists(path))
                    using(var r=new StreamReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)))
                        lines=r.ReadToEnd().Split('\n');
                // The last piece has no line end yet, it may still be growing.
                if(done>=lines.Length-1) { Thread.Sleep(100); yield return null; continue; }
                string order=lines[done++].Trim();
                if(order=="end") { Quick(); yield break; }
                if(order.Length==0) continue;
                Quick();
                Note("order "+order);
                yield return Obey(order);
                Note("done  "+order);
            }
        }

        // --- the camera ---------------------------------------------------------------------------------

        // The player stands under it, unseen. The forest, the grass and the weather follow the camera that is called main.
        IEnumerator Mount()
        {
            Lamp(false);
            yield return Hour(true,late);
            var mine=Eye;
            lens=new GameObject("Autotest lens") {tag="MainCamera"}.AddComponent<Camera>();
            lens.CopyFrom(mine);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(mine.GetUniversalAdditionalCameraData()),lens.GetUniversalAdditionalCameraData());
            lens.targetTexture=film;
            lens.usePhysicalProperties=true;
            lens.sensorSize=new Vector2(32,18);
            lens.gateFit=Camera.GateFitMode.Vertical;
            mine.enabled=false;
            foreach(var r in Me.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff=true;
            var home=State.Home.transform;
            Note($"world {State.World}, quality {CampaignProfile.Quality}, the cabin at {Exact(home.position)}, turned by {home.eulerAngles.y:0}");

            // This file knows the windows by heart. If somebody moves them, the light of the menu would breathe beside them.
            var cabin=home.worldToLocalMatrix;
            Bounds? glass=null;
            foreach(var r in State.Scenery.Shell.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh=r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
                var paint=r.sharedMaterials;
                for(int i=0;mesh && i<paint.Length;i++)
                {
                    int part=r.subMeshStartIndex+i;
                    if(!paint[i] || !paint[i].name.StartsWith("GlazingAmber") || part>=mesh.subMeshCount) continue;
                    var box=mesh.GetSubMesh(part).bounds;
                    var m=cabin*(r.isPartOfStaticBatch ? Matrix4x4.identity : r.localToWorldMatrix);
                    var b=new Bounds(m.MultiplyPoint3x4(box.center),Vector3.zero);
                    foreach(var c in new[]{box.min,box.max}) b.Encapsulate(m.MultiplyPoint3x4(c));
                    if(glass==null) glass=b;
                    else { var all=glass.Value; all.Encapsulate(b); glass=all; }
                }
            }
            Need("there is glass that shines",glass!=null);
            var g=glass.Value;
            float off=Mathf.Max(Mathf.Abs(g.min.x-shining[1].at.x),Mathf.Abs(g.max.x-shining[2].at.x),
                Mathf.Abs(g.min.z-shining[0].at.z),Mathf.Abs(g.center.y-shining[0].at.y));
            Check("the windows shine where this file says",off<.05f,$"{Exact(g.min)} to {Exact(g.max)}, off by {off:0.000} m",false);
        }

        IEnumerator Dismount()
        {
            if(lens) Destroy(lens.gameObject);
            lens=null;
            if(Eye) Eye.enabled=true;
            yield return LeaveIfInside();
        }

        static string Exact(Vector3 v) => FormattableString.Invariant($"{v.x:0.00},{v.y:0.00},{v.z:0.00}");

        // The window comes to its place by turning the lens and by shifting its picture upwards, the way one photographs houses: a lens that
        // looks up makes all trunks lean inwards. A few degrees are left, quite upright looks drawn.
        void Aim(Vector3 from,float field,Vector3 at)
        {
            lens.targetTexture=film;
            lens.focalLength=Camera.FieldOfViewToFocalLength(field,lens.sensorSize.y);
            lens.transform.position=from;
            lens.lensShift=Vector2.zero;
            float turn=Quaternion.LookRotation(at-from).eulerAngles.y;
            for(int i=0;i<12;i++)
            {
                lens.transform.rotation=Quaternion.Euler(-tilt,turn,0);
                turn+=(lens.WorldToViewportPoint(at).x-PaneX)*field*1.4f;
            }
            float still=lens.WorldToViewportPoint(at).y;
            lens.lensShift=new Vector2(0,.1f);
            float moved=lens.WorldToViewportPoint(at).y-still;
            lens.lensShift=new Vector2(0,(1-PaneY-still)/moved*.1f);
        }

        // The moon stands where its light comes from.
        static Vector3 Moon => RenderSettings.sun ? -RenderSettings.sun.transform.forward : Vector3.down;
        Vector3 MoonSeen => lens.WorldToViewportPoint(lens.transform.position+Moon*900);

        // The weather goes its own way otherwise.
        IEnumerator Steady(int frames)
        {
            while(frames-->0)
            {
                State.Scenery.Weather.Storm=0;
                State.Scenery.Weather.Mist=haze;
                yield return null;
            }
        }

        // Afterwards the forest gets the time to arrive: grass is planted square by square, and a cloud of mist lives for eleven seconds.
        IEnumerator Stand(Vector3 from,float field,int window,int frames)
        {
            Aim(from,field,State.Home.transform.TransformPoint(shining[window].at));
            Warp(State.Ground(from,out var floor) ? floor : from);
            Hunt.Calm();
            Breathe();
            yield return Steady(frames);
            // Nobody is in the picture.
            foreach(var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)) r.forceRenderingOff=true;
            foreach(var wolf in WerewolfAI.All) if(wolf) foreach(var r in wolf.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff=true;
            // The letters on the signposts take no light and no fog: at night they are white specks.
            foreach(var t in FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                foreach(var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff=true;
        }

        // What changes its level of detail fades for half a second, and only while somebody looks.
        IEnumerator Preview()
        {
            lens.Render();
            yield return Steady(20);
        }

        Color32[] Taken(int w,int h)
        {
            var on=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var raw=new Texture2D(w,h,TextureFormat.RGB24,false);
            lens.targetTexture=on;
            lens.Render();
            var old=RenderTexture.active;
            RenderTexture.active=on;
            raw.ReadPixels(new Rect(0,0,w,h),0,0,false);
            RenderTexture.active=old;
            lens.targetTexture=film;
            RenderTexture.ReleaseTemporary(on);
            var px=raw.GetPixels32();
            Destroy(raw);
            return px;
        }

        void Keep(Color32[] px,int w,int h,string name,bool exact=false)
        {
            var t=new Texture2D(w,h,TextureFormat.RGB24,false);
            t.SetPixels32(px);
            t.Apply(false);
            if(exact) File.WriteAllBytes(Path.Combine(Pictures,name+".png"),t.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(Pictures,name+".jpg"),t.EncodeToJPG(90));
            Destroy(t);
            pictures++;
        }

        // Is the window really seen, how dark is it where the menu will stand, and how much light has the whole of it.
        string Judged(Color32[] px,int w,int h)
        {
            int cx=(int)(PaneX*w),cy=(int)((1-PaneY)*h),reach=Mathf.Max(2,w/160),warm=0;
            for(int y=cy-reach;y<=cy+reach;y++) for(int x=cx-reach;x<=cx+reach;x++) { var p=px[y*w+x]; warm=Mathf.Max(warm,p.r-p.b); }
            double left=0,all=0;
            for(int i=0;i<px.Length;i++) { int light=px[i].r*2+px[i].g*5+px[i].b; all+=light; if(i%w<w/3) left+=light; }
            return FormattableString.Invariant($"warm {warm}, left {left*3/8/px.Length:0.0}, whole {all/8/px.Length:0.0}");
        }

        static string Pose(Vector3 from,float field,int window) => FormattableString.Invariant($"{Exact(from)},{field:0.#},{window}");

        // --- many small ones ------------------------------------------------------------------------------

        static float Free(Ray ray,float far,float thick=0) =>
            (thick>0 ? Physics.SphereCast(ray,thick,out var hit,far,~0,QueryTriggerInteraction.Ignore) :
                Physics.Raycast(ray,out hit,far,~0,QueryTriggerInteraction.Ignore)) ? hit.distance : far;

        // What one wants behind a menu: trunks close by on the left and at the right edge, nothing between the eye and the cabin, and above its
        // roof the sky and not a trunk. The moon is welcome in the free part of the sky, or at least behind the roof.
        // Only trunks have a body, whether a bough hangs before the window can be seen in the picture alone.
        float Framed(float far)
        {
            float left=0,right=0,open=0,near=Mathf.Min(far*.55f,24);
            for(int i=0;i<16;i++)
            for(int k=0;k<4;k++)
            {
                float x=(i+.5f)/16,d=Free(lens.ViewportPointToRay(new Vector3(x,.3f+.16f*k)),far);
                if(x<.33f) left+=d<near ? 1 : 0;
                else if(x>.82f) right+=d<near ? 1 : 0;
                else if(x is >.4f and <.76f) open+=d<far*.8f ? 0 : 1;
            }
            static Vector3 Level(Vector3 v) => new Vector3(v.x,0,v.z).normalized;
            var eye=lens.transform.position;
            var m=MoonSeen;
            bool shown=m.z>0 && m.x is >.42f and <.9f && m.y is >.55f and <.95f && Free(new Ray(eye,Moon),70)>=70;
            float behind=Vector3.Dot(Level(lens.transform.forward),Level(Moon));
            var ridge=State.Home.transform.TransformPoint(0,5.4f,0)-eye;
            bool clear=Free(new Ray(eye,ridge),ridge.magnitude+45)>ridge.magnitude+44;
            // Half of the left third in trunks is the best, a wall of them is not.
            return open/24*2+(1-Mathf.Abs(left/20-.45f)/.55f)*1.2f+Mathf.Min(1,right/6)*.7f+(shown ? .7f : 0)+behind*.4f+(clear ? .4f : 0);
        }

        IEnumerator Search()
        {
            tilt=3;
            var home=State.Home.transform;
            // The fence is mostly holes, but its body is a wall. It is out of the way as long as places are looked for.
            var fence=FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name=="Fence")
                .SelectMany(t=>t.GetComponentsInChildren<Collider>()).Where(c=>c.enabled).ToArray();
            foreach(var c in fence) c.enabled=false;
            Physics.SyncTransforms();
            var all=new List<(float score,Vector3 from,float field,int window)>();
            for(int window=0;window<shining.Length;window++)
            {
                var at=home.TransformPoint(shining[window].at);
                var outward=home.TransformDirection(shining[window].way);
                // The cabin stands in a clearing, the first tall trees are forty metres away from it.
                for(float far=14;far<=68;far+=3)
                {
                    for(float turn=-60;turn<=60;turn+=5)
                    foreach(float rise in new[]{1,1.7f,2.8f})
                    {
                        if(!State.Ground(at+Quaternion.Euler(0,turn,0)*outward*far,out var from)) continue;
                        from.y+=rise;
                        if(Physics.CheckSphere(from,.7f,~0,QueryTriggerInteraction.Ignore)) continue;
                        float way=(at-from).magnitude;
                        if(Free(new Ray(from,at-from),way-.4f,.3f)<way-.41f) continue;
                        // Metres of the picture's half height at the cabin: once it is the subject, once the forest is.
                        foreach(float half in new[]{8,12f})
                        {
                            float field=Mathf.Clamp(2*Mathf.Atan(half/far)*Mathf.Rad2Deg,14,66);
                            Aim(from,field,at);
                            all.Add((Framed(way),from,field,window));
                        }
                    }
                    yield return null;
                }
            }
            foreach(var c in fence) if(c) c.enabled=true;
            // The best of each neighbourhood, so that no two of them show the same. A few of them from the yard, to compare.
            poses.Clear();
            foreach(var one in all.OrderByDescending(p=>p.score))
            {
                if(poses.Count==48) break;
                bool Yard(Vector3 from) => Flat(from,home.position)<30;
                if(poses.Any(p=>p.window==one.window && Flat(p.from,one.from)<5.5f) || poses.Count(p=>p.window==one.window)==16 ||
                    Yard(one.from) && poses.Count(p=>p.window==one.window && Yard(p.from))==4) continue;
                poses.Add(one);
            }
            Note($"{all.Count} views of a window, {poses.Count} of them are drawn, the fence has {fence.Length} bodies");
            var up=home.InverseTransformDirection(Moon);
            Note(FormattableString.Invariant($"the moon stands {Mathf.Asin(Moon.y)*Mathf.Rad2Deg:0} degrees high, seen from the cabin at {up:0.00}"));
            Check("there is a choice",poses.Count>=24,poses.Count);
        }

        // Sixteen on a sheet, the best first.
        IEnumerator Sheets(int most)
        {
            const int w=640,h=360,across=4;
            most=Mathf.Min(most,poses.Count);
            if(most==0) yield break;
            // One look before the first of them: by processor every shader has to be learned once.
            yield return Stand(poses[0].from,poses[0].field,poses[0].window,30);
            yield return Preview();
            var sheet=new Texture2D(w*across,h*across,TextureFormat.RGB24,false);
            for(int n=0;n<most;n++)
            {
                var (score,from,field,window)=poses[n];
                yield return Stand(from,field,window,60);
                var px=Taken(w,h);
                sheet.SetPixels32(n%across*w,(across-1-n/across%across)*h,w,h,px);
                string where=$"pose {n} sheet {sheets} row {n/across%across+1} column {n%across+1}: {Pose(from,field,window)}   ";
                where+=FormattableString.Invariant($"frame {score:0.00}, {Flat(from,State.Home.transform.position):0} m, moon {MoonSeen:0.00}, ");
                Note(where+Judged(px,w,h));
                if(n%16<15 && n<most-1) continue;
                sheet.Apply(false);
                File.WriteAllBytes(Path.Combine(Pictures,$"still_sheet{sheets++}.jpg"),sheet.EncodeToJPG(88));
                pictures++;
            }
            Destroy(sheet);
        }

        IEnumerator Small(float[] q)
        {
            yield return Stand(new Vector3(q[0],q[1],q[2]),q[3],(int)q[4],330);
            yield return Preview();
            int w=wide/16*16,h=w/16*9;
            var px=Taken(w,h);
            string name=$"still_{stills++:00}";
            Keep(px,w,h,name);
            Note($"{name}: {Pose(new Vector3(q[0],q[1],q[2]),q[3],(int)q[4])} mist {haze:0.00} hour {late:0.00} {State.World}   {Judged(px,w,h)}");
        }

        // --- the large one ----------------------------------------------------------------------------------

        // Kept in full depth until the last step and scattered there, so that the dark sky has no steps in it. The menu has a grain and
        // dark corners of its own, and it shows only a part of the picture in windows of another shape.
        IEnumerator Large(float[] q)
        {
            // A card draws it at twice the size, that is kinder to thin needles. The processor would need minutes for it.
            const int w=2560,h=1440;
            int window=(int)q[4],times=byProcessor ? 1 : 2;
            yield return Stand(new Vector3(q[0],q[1],q[2]),q[3],window,330);
            yield return Preview();
            var clear=ScriptableObject.CreateInstance<VolumeProfile>();
            clear.Add<Vignette>().intensity.Override(0);
            clear.Add<FilmGrain>().intensity.Override(0);
            // The glow is as wide as in a window of common size.
            clear.Add<Bloom>().maxIterations.Override(6+times/2);
            var pane=new GameObject("Autotest clear glass").AddComponent<Volume>();
            pane.isGlobal=true;
            pane.priority=100;
            pane.sharedProfile=clear;
            var data=lens.GetUniversalAdditionalCameraData();
            bool scattered=data.dithering;
            data.dithering=false;
            yield return Steady(1);
            var on=new RenderTexture(w*times,h*times,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear) {filterMode=FilterMode.Bilinear};
            var small=new RenderTexture(w,h,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var raw=new Texture2D(w,h,TextureFormat.RGBAHalf,false,true);
            lens.targetTexture=on;
            var old=RenderTexture.active;
            double from=Real;
            lens.Render();
            Graphics.Blit(on,small);
            RenderTexture.active=small;
            raw.ReadPixels(new Rect(0,0,w,h),0,0,false);
            RenderTexture.active=old;
            Measure("drawing the large picture",Real-from,"s");
            var seen=lens.WorldToViewportPoint(State.Home.transform.TransformPoint(shining[window].at));
            Check("the window is where the menu expects it",Mathf.Abs(seen.x-PaneX)<.001f && Mathf.Abs(1-seen.y-PaneY)<.001f,Exact(seen),false);
            lens.targetTexture=film;
            data.dithering=scattered;
            Destroy(on);
            Destroy(small);
            Destroy(pane.gameObject);
            Destroy(clear);
            var dice=new System.Random(7);
            var light=raw.GetPixels();
            Destroy(raw);
            byte Scattered(float v) =>
                (byte)Mathf.Clamp(Mathf.LinearToGammaSpace(Mathf.Clamp01(v))*255+(float)(dice.NextDouble()+dice.NextDouble())*.5f,0,255);
            var px=new Color32[light.Length];
            for(int i=0;i<px.Length;i++) px[i]=new Color32(Scattered(light[i].r),Scattered(light[i].g),Scattered(light[i].b),255);
            string name=prints++==0 ? "Forest" : "Forest_"+(prints-1);
            Keep(px,w,h,name,true);
            Note($"{name}.png: {Pose(new Vector3(q[0],q[1],q[2]),q[3],window)} mist {haze:0.00} hour {late:0.00} {State.World}   {Judged(px,w,h)}");
        }
    }
}
