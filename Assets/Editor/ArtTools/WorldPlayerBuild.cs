using System;
using UnityEditor;
using UnityEngine;

namespace DebtHunt.Art
{
    public sealed partial class WorldBuilder
    {
        // Kept for whoever knows this menu entry and DEBTHUNT_WINDOWS_EXE. The work is done by CampaignBuild.
        [MenuItem("Debt Hunt/Scene Builders/Build World Windows Player")]
        public static void BuildWorldPlayer()
        {
            string path=Application.isBatchMode ? Environment.GetEnvironmentVariable("DEBTHUNT_WINDOWS_EXE") :
                EditorUtility.SaveFilePanel("Build DebtHuntWorld","","DebtHuntWorld","exe");
            if(string.IsNullOrEmpty(path)) return;
            if(EditorTools.CampaignBuild.Build(path,false,false)!=0) throw new InvalidOperationException("World build failed, see "+EditorTools.CampaignBuild.Reports);
        }
    }
}
