using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using Debug=UnityEngine.Debug;

namespace DebtHunt.World
{
    // Plays the campaign by itself: DebtHunt.exe -dhtest <scenario> -dhout <folder> [-dhseed n] [-dhlimit seconds] [-dhport n] [-dhshared folder].
    // It opens the doors a player opens: Launch, the ray and Interact, Use, Buy, UseHeld, Decide. A normal start never creates it.
    internal sealed partial class CampaignAutotest : MonoBehaviour
    {
        const string Version="1";
        static readonly string scenario=Argument("-dhtest");
        static CampaignAutotest live;
        internal static bool Wanted => scenario!=null;

        static string Argument(string name,string fallback=null)
        {
            var all=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(all,name);
            return i>=0 && i+1<all.Length ? all[i+1] : fallback;
        }
        // "-dhsaves guest1": a folder of his own for the saved games. "-dhprofile guest1": settings, wins and pass of his own (CampaignAutotest.Keys.cs).
        static int Argument(string name,int fallback) =>
            int.TryParse(Argument(name),NumberStyles.Integer,CultureInfo.InvariantCulture,out int n) ? n : fallback;

        // WorldExplorer calls this from every Awake, also after each return to the menu.
        internal static void Begin(WorldExplorer session)
        {
            if(!live)
            {
                var go=new GameObject("Campaign autotest");
                DontDestroyOnLoad(go);
                live=go.AddComponent<CampaignAutotest>();
            }
            live.session=session;
            live.menus++;
        }

        // --- report ---------------------------------------------------------------------------

        [Serializable] sealed class Line { public string step,what,detail; public bool ok; public float at; }
        [Serializable] sealed class Fact { public string name,unit; public double value; }
        [Serializable] sealed class Trouble { public string kind,step,text,stack; public int count; }
        [Serializable] sealed class Report
        {
            public string scenario,version=Version,game,unity,graphics,device,started,ended="";
            public bool finished,passed,batch;
            public int seed,exit=-1,checks,failed,errors,warnings;
            public float seconds;
            public string step="";
            public List<Line> failures=new();
            public List<Trouble> troubles=new();
            public List<Fact> facts=new();
            public List<Line> all=new();
        }

        readonly Report report=new();
        readonly Stopwatch real=Stopwatch.StartNew();
        WorldExplorer session;
        int menus;
        string folder;
        StreamWriter log;
        bool ended;
        double Real => real.Elapsed.TotalSeconds;
        static bool Blind => SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null;
        // tools/soft.py draws without the card, one picture takes forty seconds then.
        bool byProcessor;

        void Write(string text)
        {
            var state=session ? session.State : null;
            string when=state && state.Clock ? $" d{state.Clock.CurrentDay}{(state.Clock.IsNight ? "n" : " ")}{state.Clock.PhaseProgress:0.00}" : "";
            lock(gate) log?.WriteLine(string.Format(CultureInfo.InvariantCulture,"[{0,7:0.0}{1}] {2}",Real,when,text));
        }

        bool Check(string what,bool ok,object detail=null,bool picture=true)
        {
            var line=new Line {step=step?.name ?? "",what=what,ok=ok,detail=(detail==null ? "" : Text(detail))+(ok ? "" : SawLast()),at=(float)Real};
            report.checks++;
            report.all.Add(line);
            if(!ok)
            {
                report.failed++;
                report.failures.Add(line);
                if(picture) Snap("fail_"+report.failed);
            }
            Write((ok ? "ok    " : "FAIL  ")+what+(line.detail.Length>0 ? ": "+line.detail : ""));
            return ok;
        }
        static string Text(object value) => value is IFormattable f ? f.ToString(value is Vector3 ? "0.0" : null,CultureInfo.InvariantCulture) : value.ToString();
        bool Same<T>(string what,T got,T want) => Check(what,EqualityComparer<T>.Default.Equals(got,want),
            EqualityComparer<T>.Default.Equals(got,want) ? Text((object)got ?? "null") : $"{got}, expected {want}");
        bool Around(string what,double got,double want,double within) => Check(what,Math.Abs(got-want)<=within,
            FormattableString.Invariant($"{got:0.##}, expected {want:0.##} +-{within:0.##}"));
        // Nothing after this line of the step makes sense without it.
        sealed class Halt : Exception { public Halt(string why) : base(why) { } }
        void Need(string what,bool ok,object detail=null) { if(!Check(what,ok,detail)) throw new Halt(what); }
        void Note(string text) => Write("      "+text);
        void Measure(string name,double value,string unit="")
        {
            report.facts.Add(new Fact {name=name,value=Math.Round(value,4),unit=unit});
            Write(FormattableString.Invariant($"fact  {name} = {value:0.####} {unit}"));
        }

        void Save()
        {
            report.seconds=(float)Real;
            report.step=step?.name ?? "";
            string path=Path.Combine(folder,"result.json");
            try
            {
                File.WriteAllText(path+".tmp",JsonUtility.ToJson(report,true));
                if(File.Exists(path)) File.Delete(path);
                File.Move(path+".tmp",path);
            }
            catch(Exception e) { Write("result.json not written: "+e.Message); }
        }

        // --- log watch --------------------------------------------------------------------------

        readonly object gate=new();
        readonly Queue<(LogType type,string text,string stack)> heard=new();
        readonly Dictionary<string,Trouble> known=new();
        string bake="";                                                 // what the hunt says about its navigation
        bool swapped;                                                   // the code is newer than the build around it

        // Lines that say nothing about the game: a PC without a sound card or without a picture.
        static readonly string[] harmless=
        {
            "FMOD", "Failed to initialize audio", "audio device", "Microphone", "is not supported on this GPU", "does not support compute",
            "Graphics device is null", "GraphicsDevice", "RenderTexture.Create", "Curl error", "Kernel at index", "NullGfxDevice"
        };
        // Warnings that mean a missing part of the game.
        static readonly string[] grave=
            {"Nothing to use as","CampaignKit has no","CampaignKit is missing","No network item","Hunt disabled","is damaged","is held by another program","referenced script"};

        void Heard(string text,string stack,LogType type) { lock(gate) heard.Enqueue((type,text,stack)); }

        void Drain(string expectedWarning=null)
        {
            bool matched=false;
            while(true)
            {
                (LogType type,string text,string stack) m;
                lock(gate) { if(heard.Count==0) break; m=heard.Dequeue(); }
                if(!matched && expectedWarning!=null && m.type==LogType.Warning && m.text==expectedWarning)
                {
                    matched=true;
                    continue;
                }
                if(m.type==LogType.Log)
                {
                    if(m.text.StartsWith("Hunt bake")) bake=m.text;
                    if(m.text.StartsWith("Hunt bake") || m.text.StartsWith("World seed")) Write("log   "+m.text);
                    continue;
                }
                if(m.text.StartsWith("[WerewolfAI]")) Roused(m.text);
                // Swapped code in an older build asks for sounds and models the build does not have yet.
                bool early=swapped && m.text.Contains("CampaignKit has no");
                bool wrong=!early && (m.type!=LogType.Warning || grave.Any(m.text.Contains));
                // Host and guest on one machine write the same file of the profile. Two people do not.
                bool quiet=harmless.Any(m.text.Contains) || scenario=="net" && m.text.Contains("haring violation");
                string key=m.type+Regex.Replace(m.text,@"[\d.,-]+","#");
                if(key.Length>160) key=key.Substring(0,160);
                if(known.TryGetValue(key,out var old)) { old.count++; continue; }
                string kind=quiet ? "ignored" : wrong ? m.type==LogType.Warning ? "missing" : m.type.ToString().ToLowerInvariant() : "warning";
                var t=new Trouble {kind=kind,step=step?.name ?? "",text=m.text.Length>600 ? m.text.Substring(0,600) : m.text,
                    stack=wrong && !quiet ? m.stack.Length>1500 ? m.stack.Substring(0,1500) : m.stack : "",count=1};
                known[key]=t;
                if(report.troubles.Count<300) report.troubles.Add(t);
                if(quiet) continue;
                if(wrong) { report.errors++; Write($"ERROR {kind}: {t.text}\n{t.stack}"); }
                else { report.warnings++; Write("warn  "+t.text.Split('\n')[0]); }
            }
            if(expectedWarning!=null) Check("expected warning emitted once",matched,expectedWarning);
        }

        // --- words --------------------------------------------------------------------------------

        // What the game says, read from the journal of the screen. It keeps thirty lines, so nothing is missed from one frame to the next.
        readonly List<string> said=new();
        string newest;
        void Listen()
        {
            var all=CampaignHud.Log;
            int from=all.Count;
            while(from>0 && !ReferenceEquals(all[from-1],newest)) from--;
            for(int i=from;i<all.Count;i++)
            {
                said.Add(all[i]);
                Write("say   "+all[i]);
                English("a message",all[i]);
            }
            if(all.Count>0) newest=all[all.Count-1];
        }

        // The wording may change at any time, so this asks only whether the player was told something.
        // A part is a value out of the rules, never a sentence typed here.
        void Spoke(string what,int since,string part=null)
        {
            Listen();
            var fresh=said.Skip(since).ToArray();
            // The journal does not repeat the line it already ends with.
            if(fresh.Length==0 && said.Count>0) { Note($"nothing new was said, or the same words again: {what}. Last: {said[^1]}"); return; }
            bool Has(string s) => s.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0;
            if(part!=null && !fresh.Any(Has) && since>0 && since<=said.Count && Has(said[since-1])) { Note($"the same words again, and then something else: {what}. {said[since-1]} | {fresh[0]}"); return; }
            Check(what,part==null ? fresh.Length>0 : fresh.Any(Has),
                (part==null ? "" : $"'{part}' in: ")+string.Join(" | ",fresh.Take(6)));
        }

        // The game speaks English. Only a name that somebody typed may look different, and this test types none.
        static readonly Regex cyrillic=new(@"[\u0400-\u052F]");
        readonly HashSet<string> foreign=new(),styled=new();
        void English(string where,string text)
        {
            if(string.IsNullOrEmpty(text)) return;
            CampaignWords.T(text);                                       // in the other language, for the list of what is missing
            if(CampaignWords.Now==Tongue.English && cyrillic.IsMatch(text) && foreign.Add(text)) Check("in English: "+where,false,text,false);
            // House rules of the texts. Worth a line, not worth a failed night.
            if(text.IndexOf('!')>=0 && styled.Add(text)) Remark("an exclamation mark",where,text);
            if(text.StartsWith("[E") && text.EndsWith(".") && styled.Add(text)) Remark("a full stop after a prompt",where,text);
        }
        void Remark(string what,string where,string text)
        {
            if(report.troubles.Count<300) report.troubles.Add(new Trouble {kind="style",step=step?.name ?? "",text=$"{what}, {where}: {text}",stack="",count=1});
            Write($"style {what}, {where}: {text}");
        }

        // Whatever stands on the screen or on a post in the forest, looked at every other second.
        double readAt;
        void ReadScreen()
        {
            if(scenario is "perf" or "brawl" or "woods" || Real<readAt) return;
            readAt=Real+2;
            foreach(var t in FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None)) English("text of "+t.name,t.text);
            foreach(var t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include,FindObjectsSortMode.None)) English("text of "+t.name,t.text);
            foreach(var t in FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None)) English("text of "+t.name,t.text);
        }

        // --- the plan ------------------------------------------------------------------------------

        sealed class Step { public string name; public float limit; public bool vital,opens; public IEnumerator body; }
        static Step Do(string name,float limit,IEnumerator body) => new() {name=name,limit=limit,body=body};
        // When this one fails, everything up to the next chapter is pointless.
        static Step Must(string name,float limit,IEnumerator body) => new() {name=name,limit=limit,body=body,vital=true};
        static Step Chapter(string name) => new() {name=name,opens=true};

        IEnumerator<Step> plan;
        Step step;
        double stepSince;
        int stepFailed;
        bool skipping;
        float limit;
        readonly Stack<IEnumerator> stack=new();

        IEnumerable<Step> Plan() => scenario switch
        {
            "first" => First(),
            "smoke" => Smoke(),
            "learn" => Lesson(),
            "slices" => Extremes(),
            "places" => Places(),
            "debt" => Debt(),
            "nights" => Nights(),
            "raid" => Errands(),
            "world" => World(),
            "random" => Muddle(),
            "host" => Host(),
            "join" => Join(),
            "party" => Party(),
            "duo" => Duo(),
            "perf" => Perf(),
            "brawl" => Fight(),
            "woods" => Woods(),
            "chase" => Hounds(),
            "stalk" => Prowl(),
            "shots" => Shots(),
            "move" => Move(),
            "walk" => Walk(),
            "walkdays" => WalkDays(),
            "edge" => Edge(),
            "safe" => Safe(),
            "tower" => Treed(),
            "work" => Extras(),
            "things" => Things(),
            "look" => Look(),
            "still" => Postcard(),
            "saves" => Saves(),
            "onward" => Onward(),
            "life" => Wounds(),
            "week" => Life(),
            "income" => Income(),
            "spots" => SmallOnes(),
            "newcomer" => Newcomer(),
            "relics" => Glows(),
            "bench" => Benches(),
            "finds" => Hoard(),
            "resume" => Resumes(),
            "balance" => Balance(),
            "road" => RoadDays(),
            "hunted" => Hunted(),
            "riches" => Riches(),
            "chart" => Chart(),
            "forests" => Forests(),
            "retrace" => Retrace(),
            "goods" => Backbone(),
            "transport" => Transports(),
            "backpack" => Backpacks(),
            "words" => Words_(),
            "sandbox" => Sandboxes(),
            "store" => Stores(),
            "acts" => Acts(),
            "hands" => Argument("-dhwho","")=="door" ? Doorway_() : Answers(),
            "guard" => Guard(),
            "sitting" => Sitting(),
            "orders" => Orders(),
            "deck" => Cards_(),
            "legacy" => Legacy(),
            "rest" => RestOfNight(),
            "cheat" => Cheats(),
            "campaign" => Campaigns(),
            _ => throw new ArgumentException("Unknown scenario "+scenario)
        };

        void Awake()
        {
            folder=Argument("-dhout",Path.Combine(Application.persistentDataPath,"autotest",scenario));
            Directory.CreateDirectory(folder);
            log=new StreamWriter(Path.Combine(folder,"log.txt"),false,new UTF8Encoding(false)) {AutoFlush=true};
            report.scenario=scenario;
            report.game=Application.version+(Debug.isDebugBuild ? " development" : " release");
            report.unity=Application.unityVersion;
            swapped=Environment.GetCommandLineArgs().Contains("-dhswapped");
            report.graphics=SystemInfo.graphicsDeviceType.ToString();
            byProcessor=SystemInfo.graphicsDeviceName.IndexOf("Basic Render",StringComparison.OrdinalIgnoreCase)>=0;
            report.device=$"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB, {SystemInfo.processorType}, {SystemInfo.systemMemorySize} MB";
            report.started=DateTime.Now.ToString("s");
            report.batch=Application.isBatchMode;
            report.seed=Argument("-dhseed",Home);
            limit=Argument("-dhlimit",scenario is "world" or "nights" or "random" or "saves" ? 3600 : scenario is "walk" or "walkdays" or "forests" or "income" or "balance" or "road" or "hunted" or "campaign" ? 9000 : 2400);
            Application.runInBackground=true;
            Application.logMessageReceivedThreaded+=Heard;
            Write($"{scenario}: game {report.game}, Unity {report.unity}, {report.graphics}, {report.device}");
            Watch();
            try
            {
                Reserve();
                plan=Plan().GetEnumerator();
            }
            catch(Exception e)
            {
                Check("scenario can start",false,e.Message);
                plan=Enumerable.Empty<Step>().GetEnumerator();
            }
            Save();
        }

        double saved;
        bool loud;
        void Update()
        {
            Interlocked.Increment(ref beat);
            if(ended) return;
            Drain();
            Listen();
            ReadScreen();
            if(session) English("the menu while it works",session.Message);
            Clock();
            Watching();
            Feet_();
            if(living) Diarist();
            if(keeps_ && living) Keeps_();
            if(reading) Reader();
            // Somebody may be sitting in front of the loudspeakers.
            if(AudioListener.volume>0 && !loud)
            {
                loud=true;
                Check("the test makes no sound",false,FormattableString.Invariant($"volume {AudioListener.volume:0.##} in the step '{step?.name}'"),false);
            }
            if(Real-saved>5) { saved=Real; Save(); }
            if(Real>limit) { Check("time limit of the scenario",false,$"{limit} s"); Over(); return; }
            // Short steps follow one another in the same frame.
            for(int guard=0;guard<500;guard++)
            {
                if(step==null && !Next()) { Over(); return; }
                if(step==null) continue;
                bool running;
                try { running=Advance(); }
                catch(Halt) { Drop(); continue; }
                catch(Exception e)
                {
                    Check("no exception in the step",false,e.ToString());
                    Drop();
                    continue;
                }
                if(!running) { Close(); continue; }
                if(Real-stepSince<=step.limit*(byProcessor ? 8 : 1)) return;
                Check("deadline",false,$"step took more than {step.limit*(byProcessor ? 8 : 1)} s");
                Drop();
            }
        }

        bool Next()
        {
            try { if(!plan.MoveNext()) return false; }
            catch(Exception e) { Check("plan",false,e.ToString()); return false; }
            var next=plan.Current;
            if(next.opens) { skipping=false; Write("=== "+next.name); return true; }
            if(skipping) { Write("skip  "+next.name); return true; }
            step=next;
            stepSince=Real;
            stepFailed=report.failed;
            stack.Clear();
            stack.Push(step.body);
            Write("--- "+step.name);
            return true;
        }

        // A coroutine of our own: one failure costs one step, never the whole evening.
        bool Advance()
        {
            while(stack.Count>0)
            {
                var top=stack.Peek();
                if(!top.MoveNext()) { stack.Pop(); (top as IDisposable)?.Dispose(); continue; }
                if(top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                return true;
            }
            return false;
        }

        void Close()
        {
            if(step.vital && report.failed>stepFailed) skipping=true;
            step=null;
        }

        void Drop()
        {
            if(step.vital) skipping=true;
            while(stack.Count>0) try { (stack.Pop() as IDisposable)?.Dispose(); } catch(Exception e) { Write("cleanup: "+e.Message); }
            step=null;
        }

        void Over()
        {
            if(ended) return;
            ended=true;
            Time.timeScale=1;
            Time.captureDeltaTime=0;
            CloseTrack();
            try { plan.Dispose(); } catch(Exception e) { Write("cleanup: "+e.Message); }
            Drain();
            PutBack();
            FeetDone();
            Measure("longest standstill",freeze,"s");
            if(CampaignWords.Now!=Tongue.English) File.WriteAllLines(Path.Combine(folder,"missing.txt"),CampaignWords.Missing.OrderBy(m=>m,StringComparer.Ordinal));
            report.finished=true;
            report.passed=report.failed==0 && report.errors==0;
            report.exit=report.passed ? 0 : 1;
            report.ended=DateTime.Now.ToString("s");
            step=null;
            Save();
            if(Twosome) Flag("over");                                     // nobody waits for somebody who has left
            Write($"{(report.passed ? "PASSED" : "FAILED")}: {report.checks} checks, {report.failed} failed, {report.errors} errors, {report.warnings} warnings, {Real:0} s");
            Quit(report.exit);
        }

        static void Quit(int code)
        {
#if UNITY_EDITOR
            if(Application.isBatchMode) UnityEditor.EditorApplication.Exit(code);
            else UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit(code);
#endif
        }

        void OnDestroy()
        {
            Application.logMessageReceivedThreaded-=Heard;
            PutBack();
            stopped=true;
            lock(gate) { log?.Dispose(); log=null; }
            if(live==this) live=null;
        }

        // --- watchdog --------------------------------------------------------------------------------

        // A game that hangs cannot report it. This thread does, and then ends its own process.
        const float Frozen=300;
        int beat;
        volatile bool stopped;
        double freeze;

        void Watch()
        {
            bool editor=Application.isEditor;
            string path=Path.Combine(folder,"hang.txt");
            if(File.Exists(path)) File.Delete(path);
            int last=beat;
            double since=Real;
            new Thread(()=>
            {
                while(!stopped)
                {
                    Thread.Sleep(100);
                    int now=Volatile.Read(ref beat);
                    if(now!=last) { last=now; since=Real; continue; }
                    freeze=Math.Max(freeze,Real-since);
                    if(Real-since<Frozen) continue;
                    File.WriteAllText(path,$"No frame for {Frozen} s in step '{report.step}'.");
                    if(!editor) Process.GetCurrentProcess().Kill();
                    return;
                }
            }) {IsBackground=true,Name="Autotest watchdog"}.Start();
        }

        // --- time ---------------------------------------------------------------------------------------

        // Quick: every frame is the same small slice of the game, as many frames as the PC can do. Wolves, timers and physics
        // see sane steps at any speed. Zero slice: real time, needed for the network and for measuring.
        float slice,speed=1;
        bool paused;
        void Quick(float seconds=1/30f,float scale=1) { slice=seconds; speed=scale; }
        void Slow() { slice=0; speed=1; }
        // For what a player has to wait for, on the card. "-dhpace 1": the pictures come as they do for him. "-dhpace 2": the same, but the
        // loading screen waits for the screen, too, as it did until build new5.
        int? itsPace;
        void Clock()
        {
            // The pause page owns the time scale while it is open.
            if(!paused && Time.timeScale!=speed) Time.timeScale=speed;
            if(Time.captureDeltaTime!=slice) Time.captureDeltaTime=slice;
            itsPace??=Argument("-dhpace",0);
            if(itsPace==1) return;
            if(itsPace==2)
            {
                if(QualitySettings.vSyncCount!=CampaignProfile.Beat) QualitySettings.vSyncCount=CampaignProfile.Beat;
                if(Application.targetFrameRate!=-1) Application.targetFrameRate=-1;
                return;
            }
            // The player's own frame limit would only make the test longer. In real time sixty frames are enough.
            int limit=slice>0 || scenario is "perf" or "brawl" or "woods" ? -1 : 60;
            if(Application.targetFrameRate!=limit) Application.targetFrameRate=limit;
            if(QualitySettings.vSyncCount!=0) QualitySettings.vSyncCount=0;
        }

        static IEnumerator Frames(int n) { while(n-->0) yield return null; }
        static IEnumerator Wait(float seconds) { for(float t=0;t<seconds;t+=Time.deltaTime) yield return null; }
        IEnumerator Rest(float seconds) { for(double end=Real+seconds;Real<end;) yield return null; }

        // Game seconds.
        IEnumerator Until(string what,float seconds,Func<bool> done,Func<object> detail=null)
        {
            float t=0;
            while(!done())
            {
                if((t+=Time.deltaTime)>seconds) { Check(what,false,$"not within {seconds:0.#} s of play. {detail?.Invoke()}"); yield break; }
                yield return null;
            }
            Check(what,true,$"after {t:0.0} s");
        }

        // Real seconds, for loading and for the other process.
        IEnumerator Soon(string what,float seconds,Func<bool> done,Func<object> detail=null)
        {
            double from=Real;
            while(!done())
            {
                if(Real-from>seconds) { Check(what,false,$"not within {seconds:0} s. {detail?.Invoke()}"); throw new Halt(what); }
                yield return null;
            }
            Check(what,true,$"after {Real-from:0.0} s");
        }
    }
}
