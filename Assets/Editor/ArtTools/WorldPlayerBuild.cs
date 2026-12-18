using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DebtHunt.Art
{
    public sealed partial class WorldBuilder
    {
        [MenuItem("Debt Hunt/Scene Builders/Build World Windows Player")]
        public static void BuildWorldPlayer()
        {
            string path=Application.isBatchMode ? Environment.GetEnvironmentVariable("DEBTHUNT_WINDOWS_EXE") :
                EditorUtility.SaveFilePanel("Build DebtHuntWorld","","DebtHuntWorld","exe");
            if(string.IsNullOrEmpty(path)) return;
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{Target},locationPathName=path,target=BuildTarget.StandaloneWindows64
            });
            var s=report.summary;
            Debug.Log($"Campaign build {s.result} ({s.totalErrors} errors, {s.totalWarnings} warnings), {s.totalTime}");
            if(s.result!=BuildResult.Succeeded) throw new InvalidOperationException("World build failed.");
        }
    }
}
