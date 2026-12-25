using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace DebtHunt.EditorTools
{
    // The Windows game. In batch mode:
    //   Unity.exe -batchmode -nographics -projectPath <project> -logFile <log> -executeMethod DebtHunt.EditorTools.CampaignBuild.Windows
    //             [-dhbuild <folder>/DebtHunt.exe] [-dhreport <folder>] [-dhvariant release|development|both] [-dhship]
    // Exit code: 0 built, 1 not built, 2 built with errors, 3 cannot be built on this PC.
    public static class CampaignBuild
    {
        public const string Scene="Assets/Scenes/DebtHuntWorld.unity";
        // Beside the project: E:/bratgame/debt-hunt builds into E:/bratgame/Build.
        static string Outside => Path.GetFullPath(Path.Combine(Application.dataPath,"../../Build"));

        [Serializable] sealed class Asset { public string path,type; public double kb; }
        [Serializable] sealed class Phase { public string name; public double seconds; }
        [Serializable] sealed class Outcome
        {
            public string variant,result,output,unity,version,started,backend;
            public double seconds,sizeMb;
            public int errors,warnings;
            public List<string> errorTexts=new(),warningTexts=new();
            public List<Phase> phases=new();
            public List<Asset> types=new(),largest=new();
        }

        internal static string Argument(string name,string fallback=null)
        {
            var all=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(all,name);
            return i>=0 && i+1<all.Length ? all[i+1] : fallback;
        }
        // Somebody at the editor gets the report among the other logs of the project.
        internal static string Reports => Directory.CreateDirectory(Argument("-dhreport",Application.isBatchMode ? Outside+"/reports" : "Logs")).FullName;

        public static void Windows()
        {
            int code=1;
            try
            {
                string exe=Argument("-dhbuild",Environment.GetEnvironmentVariable("DEBTHUNT_WINDOWS_EXE") is {Length:>0} old ? old : Outside+"/DebtHunt/DebtHunt.exe");
                string variant=Argument("-dhvariant","release");
                bool timing=!Environment.GetCommandLineArgs().Contains("-dhship");
                code=0;
                if(variant is "release" or "both") code=Math.Max(code,Build(exe,false,timing));
                if(variant is "development" or "both") code=Math.Max(code,Build(variant=="both" ? Beside(exe) : exe,true,timing));
                if(variant is not ("release" or "development" or "both")) { Debug.LogError("[build] Unknown variant "+variant); code=1; }
            }
            catch(Exception e)
            {
                Debug.LogError("[build] "+e);
                code=1;
            }
            if(Application.isBatchMode) EditorApplication.Exit(code);
        }

        // E:/x/DebtHunt/DebtHunt.exe and E:/x/DebtHunt-development/DebtHunt.exe
        static string Beside(string exe) => Path.Combine(Path.GetDirectoryName(exe)+"-development",Path.GetFileName(exe));

        [MenuItem("Debt Hunt/Campaign/Build Windows game")]
        static void Release() => Ask(false);
        [MenuItem("Debt Hunt/Campaign/Build Windows game (development)")]
        static void Development() => Ask(true);
        static void Ask(bool development)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string path=EditorUtility.SaveFilePanel("Debt Hunt","","DebtHunt","exe");
            if(string.IsNullOrEmpty(path)) return;
            if(Build(path,development,false)==0) EditorUtility.RevealInFinder(path);
        }

        // timing: the game measures how long the card needs for a frame. Switched on for test builds, costs a little.
        public static int Build(string exe,bool development,bool timing)
        {
            var o=new Outcome {variant=development ? "development" : "release",output=exe,unity=Application.unityVersion,
                version=PlayerSettings.bundleVersion,started=DateTime.Now.ToString("s")};
            string Wrong()
            {
                if(!Path.IsPathRooted(exe) || !exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) return "Give the full path of the .exe: "+exe;
                if(!File.Exists(Scene)) return "Missing scene "+Scene;
                if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64)) return "Windows build support is not installed";
                if(EditorUtility.scriptCompilationFailed) return "The scripts do not compile";
                try { if(File.Exists(exe)) using(File.Open(exe,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) { } }
                catch(IOException) { return "The game is still running: "+exe; }
                return null;
            }
            if(Wrong() is string issue)
            {
                o.result="Impossible";
                o.errors=1;
                o.errorTexts.Add(issue);
                Write(o);
                return 3;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            var target=NamedBuildTarget.Standalone;
            var backend=PlayerSettings.GetScriptingBackend(target);
            bool stats=PlayerSettings.enableFrameTimingStats;
            BuildReport report;
            var clock=Stopwatch.StartNew();
            try
            {
                if(backend!=ScriptingImplementation.Mono2x) PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.Mono2x);
                PlayerSettings.enableFrameTimingStats=timing || stats;
                o.backend=PlayerSettings.GetScriptingBackend(target).ToString();
                report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes=new[]{Scene},locationPathName=exe,target=BuildTarget.StandaloneWindows64,targetGroup=BuildTargetGroup.Standalone,
                    options=development ? BuildOptions.Development|BuildOptions.CompressWithLz4 : BuildOptions.CompressWithLz4HC
                });
            }
            finally
            {
                // The project keeps the settings it had.
                if(backend!=ScriptingImplementation.Mono2x) PlayerSettings.SetScriptingBackend(target,backend);
                PlayerSettings.enableFrameTimingStats=stats;
            }
            var s=report.summary;
            o.result=s.result.ToString();
            o.seconds=Math.Round(clock.Elapsed.TotalSeconds,1);
            o.sizeMb=Math.Round(s.totalSize/1048576.0,1);
            o.errors=s.totalErrors;
            o.warnings=s.totalWarnings;
            foreach(var step in report.steps)
            {
                if(step.depth<=1 && step.duration.TotalSeconds>=1) o.phases.Add(new Phase {name=step.name,seconds=Math.Round(step.duration.TotalSeconds,1)});
                foreach(var m in step.messages)
                {
                    var list=m.type is LogType.Error or LogType.Exception or LogType.Assert ? o.errorTexts : m.type==LogType.Warning ? o.warningTexts : null;
                    if(list!=null && list.Count<200 && !list.Contains(m.content)) list.Add(m.content);
                }
            }
            var parts=report.packedAssets.SelectMany(p=>p.contents).ToArray();
            o.types=parts.GroupBy(p=>p.type.Name).Select(g=>new Asset {type=g.Key,path=g.Count()+" pieces",kb=Kb(g.Sum(p=>(double)p.packedSize))})
                .OrderByDescending(a=>a.kb).Take(12).ToList();
            o.largest=parts.Where(p=>!string.IsNullOrEmpty(p.sourceAssetPath)).GroupBy(p=>p.sourceAssetPath)
                .Select(g=>new Asset {path=g.Key,type=g.First().type.Name,kb=Kb(g.Sum(p=>(double)p.packedSize))}).OrderByDescending(a=>a.kb).Take(60).ToList();
            Write(o);
            if(s.result!=BuildResult.Succeeded || !File.Exists(exe)) return 1;
            return s.totalErrors>0 ? 2 : 0;
        }
        static double Kb(double bytes) => Math.Round(bytes/1024,1);

        static void Write(Outcome o)
        {
            var b=new StringBuilder();
            b.AppendLine($"{o.result}: {o.variant} {o.version}, Unity {o.unity}, {o.backend}, {o.started}");
            b.AppendLine(FormattableString.Invariant($"{o.output}, {o.sizeMb} MB, {o.seconds} s, {o.errors} errors, {o.warnings} warnings"));
            foreach(var e in o.errorTexts) b.AppendLine("ERROR "+e);
            foreach(var w in o.warningTexts.Take(40)) b.AppendLine("warning "+w.Split('\n')[0]);
            foreach(var p in o.phases) b.AppendLine(FormattableString.Invariant($"phase {p.seconds,7:0.0} s  {p.name}"));
            foreach(var t in o.types) b.AppendLine(FormattableString.Invariant($"type  {t.kb/1024,7:0.0} MB {t.type}, {t.path}"));
            foreach(var a in o.largest) b.AppendLine(FormattableString.Invariant($"asset {a.kb/1024,7:0.0} MB {a.path}"));
            string file=Path.Combine(Reports,"build_"+o.variant);
            File.WriteAllText(file+".txt",b.ToString());
            File.WriteAllText(file+".json",JsonUtility.ToJson(o,true));
            Debug.Log($"[build] {o.result} {o.variant} {o.sizeMb} MB in {o.seconds} s, {o.errors} errors, report {file}.txt");
        }
    }
}
