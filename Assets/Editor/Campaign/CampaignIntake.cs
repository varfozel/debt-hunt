using System;
using System.IO;
using System.Linq;
using System.Reflection;
using DebtHunt.World;
using UnityEditor;
using UnityEngine;

namespace DebtHunt.EditorTools
{
    // One start of the editor for every model that came in:
    //   -executeMethod DebtHunt.EditorTools.CampaignIntake.Run -dhsteps PeopleImport.Make,CampaignIntake.Picture,CampaignIntake.Kit[,CampaignBuild.Windows]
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
        // --- steps of its own: what has a way back when it is called without an argument, and what only exists after an import ---

        static void Picture()
        {
            int wrong=PicturePass.Apply(true);
            if(wrong>0) throw new InvalidOperationException($"the picture pass found {wrong} problems");
        }

        // tools/kit.py names the prefabs that are in the project before the editor starts. The ones an import has just made come in here.
        static readonly string[] folders={"Assets/Art/Production/People","Assets/Art/Production/Interior","Assets/Campaign/Props"};
        static void Kit()
        {
            var kit=AssetDatabase.LoadAssetAtPath<CampaignKit>("Assets/Campaign/Resources/CampaignKit.asset");
            var props=kit.props.Where(p=>p.prefab).ToDictionary(p=>p.name,p=>p.prefab);
            int before=props.Count;
            foreach(string path in folders.Where(Directory.Exists).SelectMany(f=>Directory.GetFiles(f,"*.prefab")))
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\','/'));
                if(!prefab) throw new InvalidOperationException("cannot open "+path);
                props[Path.GetFileNameWithoutExtension(path)]=prefab;
            }
            var list=props.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new CampaignKit.Prop {name=p.Key,prefab=p.Value}).ToArray();
            if(!list.Select(p=>p.prefab).SequenceEqual(kit.props.Select(p=>p.prefab)))
            {
                kit.props=list;
                EditorUtility.SetDirty(kit);
            }
            Debug.Log($"[intake] kit: {before} props before, {list.Length} now: "+string.Join(", ",list.Select(p=>p.name)));
        }

        static Type[] Types(Assembly a) { try { return a.GetTypes(); } catch(ReflectionTypeLoadException) { return Type.EmptyTypes; } }
    }
}
