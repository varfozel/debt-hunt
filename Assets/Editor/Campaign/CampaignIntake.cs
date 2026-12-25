using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DebtHunt.EditorTools
{
    // One start of the editor for every model that came in:
    //   -executeMethod DebtHunt.EditorTools.CampaignIntake.Run -dhsteps PeopleImport.Make,RavenImport.Make[,CampaignBuild.Windows]
    // Each step is a static method without needed arguments. A step that fails does not stop the others, but nothing is built after a failure.
    public static class CampaignIntake
    {
        public static void Run()
        {
            int bad=0;
            foreach(string step in CampaignBuild.Argument("-dhsteps","").Split(',',StringSplitOptions.RemoveEmptyEntries))
            {
                int dot=step.LastIndexOf('.');
                string home=step[..dot],name=step[(dot+1)..];
                if(home=="CampaignBuild" && bad>0) { Debug.Log("[intake] no build, "+bad+" steps failed"); break; }
                var watch=System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var type=AppDomain.CurrentDomain.GetAssemblies().SelectMany(Types).First(t=>t.Name==home || t.FullName==home);
                    var method=type.GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Where(m=>m.Name==name).OrderBy(m=>m.GetParameters().Length).First();
                    AssetDatabase.SaveAssets();
                    method.Invoke(null,method.GetParameters().Select(p=>p.HasDefaultValue ? p.DefaultValue : null).ToArray());
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[intake] ok {step}, {watch.Elapsed.TotalSeconds:0} s");
                }
                catch(Exception e)
                {
                    bad++;
                    Debug.LogException(e.InnerException ?? e);
                    Debug.Log($"[intake] FAILED {step}: {(e.InnerException ?? e).Message}");
                }
            }
            Debug.Log($"[intake] end, {bad} failed");
            EditorApplication.Exit(bad);
        }
        static Type[] Types(Assembly a) { try { return a.GetTypes(); } catch(ReflectionTypeLoadException) { return Type.EmptyTypes; } }
    }
}
