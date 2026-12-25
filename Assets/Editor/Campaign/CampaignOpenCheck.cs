using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DebtHunt.Art;
using DebtHunt.World;
using Mirror;
using TMPro;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace DebtHunt.EditorTools
{
    // After the import: is everything there that the campaign needs? It looks and changes nothing. In batch mode:
    //   Unity.exe -batchmode -nographics -projectPath <project> -logFile <log> -executeMethod DebtHunt.EditorTools.CampaignOpenCheck.Run [-dhreport <folder>]
    // An error is something a player would run into, a warning is something in a corner of the project the game does not use.
    // Exit code: 0 no errors, 1 errors. With scripts that do not compile Unity never gets here and says so in the log.
    public static class CampaignOpenCheck
    {
        [Serializable] sealed class Finding { public string part,path,text; }
        [Serializable] sealed class Sheet
        {
            public string unity,when;
            public double seconds;
            public int prefabs,materials,shaders,variants,colliders;
            public List<Finding> errors=new(),warnings=new();
            public List<string> notes=new();
        }
        static Sheet sheet;
        static HashSet<string> used;                                    // every asset the scene, the kit and the catalogue lead to

        static readonly string[] wares={"Loot_ScrapMetal","Loot_OldTools","Loot_CopperCoil","Loot_SwampArtifact","Loot_MilitaryCase","Loot_GoldBar",
            "ForestMushroom","Canister","Medkit","Flare","HuntingWeapon","Defibrillator","Axe"};
        // People's work that came as it is and that the game never loads.
        static readonly string[] foreign={"Assets/Mirror/Examples","Assets/Mirror/Tests","Assets/TextMesh Pro/Examples","Assets/ScriptTemplates"};

        static void Bad(string part,string path,string text) => Add(sheet.errors,part,path,text);
        static void Odd(string part,string path,string text) => Add(sheet.warnings,part,path,text);
        static void Add(List<Finding> list,string part,string path,string text)
        {
            if(list.Count<1500 && !list.Any(f=>f.part==part && f.path==path && f.text==text)) list.Add(new Finding {part=part,path=path,text=text});
        }
        // Serious in the game, a remark elsewhere.
        static void Tell(string part,string path,string text) { if(used.Contains(path)) Bad(part,path,text); else Odd(part,path,text); }

        [MenuItem("Debt Hunt/Campaign/Check the project")]
        static void FromMenu()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Check();
        }

        public static void Run()
        {
            int code=1;
            try { code=Check(); }
            catch(Exception e) { Debug.LogError("[check] "+e); }
            if(Application.isBatchMode) EditorApplication.Exit(code);
        }

        static int Check()
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            sheet=new Sheet {unity=Application.unityVersion,when=DateTime.Now.ToString("s")};
            used=new HashSet<string>();
            if(EditorUtility.scriptCompilationFailed) Bad("scripts","","The scripts do not compile, the rest of this list may be wrong");
            if(!File.Exists(CampaignBuild.Scene)) Bad("scene",CampaignBuild.Scene,"missing");
            var roots=new List<string> {CampaignBuild.Scene};
            // A Resources folder is always packed, whatever refers to it.
            roots.AddRange(AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/") && p.Contains("/Resources/") && !Foreign(p) && !AssetDatabase.IsValidFolder(p)));
            foreach(var path in AssetDatabase.GetDependencies(roots.ToArray(),true)) used.Add(path);
            foreach(var (name,part) in new (string,Action)[]
                {("kit",Kit),("catalogue",Catalogue),("scene",Scene),("prefabs",Prefabs),("materials",Materials),("shaders",Shaders),("picture",Picture),("language",Language),("letters",Letters),("settings",Settings)})
            {
                double from=watch.Elapsed.TotalSeconds;
                try { part(); }
                catch(Exception e) { Bad(name,"","this part of the check stopped: "+e); }
                sheet.notes.Add(FormattableString.Invariant($"{name}: {watch.Elapsed.TotalSeconds-from:0.0} s"));
            }
            sheet.seconds=Math.Round(watch.Elapsed.TotalSeconds,1);
            Write();
            return sheet.errors.Count>0 ? 1 : 0;
        }

        static bool Foreign(string path) => foreign.Any(path.StartsWith);

        // --- what the code asks for by name -----------------------------------------------------------------

        static readonly Regex literal=new(@"""([^""\\]*)""");
        // Every plain text inside the brackets of a call, also in "a ? b : c".
        static IEnumerable<(string call,string first,string second,string file)> Calls()
        {
            foreach(var file in Directory.GetFiles("Assets/Scripts","*.cs",SearchOption.AllDirectories))
            {
                string name=Path.GetFileName(file);
                if(name.StartsWith("CampaignAutotest")) continue;
                string code=File.ReadAllText(file);
                foreach(Match m in Regex.Matches(code,@"\b(CampaignKit\.(?:Find|Place|Has|Clip|Clips)|CampaignSound\.(?:At|Ui)|(?:state\.)?Sound|(?:Ears\.|owner\.Ears\.)?Loop|Ui|At)\("))
                {
                    // Up to the closing bracket, split at the commas of this level.
                    int depth=1,i=m.Index+m.Length,start=i;
                    var parts=new List<string>();
                    bool text=false;
                    for(;i<code.Length && depth>0;i++)
                    {
                        char c=code[i];
                        if(c=='"' && code[i-1]!='\\') text=!text;
                        if(text) continue;
                        if(c is '(' or '[' or '{') depth++;
                        else if(c is ')' or ']' or '}') depth--;
                        if(depth==0 || depth==1 && c==',') { parts.Add(code.Substring(start,i-start)); start=i+1; }
                    }
                    yield return (m.Groups[1].Value,parts.Count>0 ? parts[0] : "",parts.Count>1 ? parts[1] : "",name);
                }
            }
        }
        static IEnumerable<string> Words(string argument) => literal.Matches(argument).Cast<Match>().Select(m=>m.Groups[1].Value).Where(w=>w.Length>1 && !w.Contains(' ') && !w.Contains('/'));

        static void Kit()
        {
            var kit=Resources.Load<CampaignKit>("CampaignKit");
            string path=kit ? AssetDatabase.GetAssetPath(kit) : "Assets/Campaign/Resources/CampaignKit.asset";
            if(!kit) { Bad("kit",path,"There is no CampaignKit in a Resources folder: no fence, no truck, no sounds"); return; }
            foreach(var field in typeof(CampaignKit).GetFields().Where(f=>f.FieldType==typeof(Material)))
                if(!(Material)field.GetValue(kit)) Bad("kit",path,"material "+field.Name+" is empty");
            foreach(var twice in kit.props.GroupBy(p=>p.name).Where(g=>g.Count()>1)) Bad("kit",path,"prop named twice: "+twice.Key);
            foreach(var twice in kit.sounds.GroupBy(p=>p.name).Where(g=>g.Count()>1)) Bad("kit",path,"sound named twice: "+twice.Key);
            foreach(var p in kit.props) if(!p.prefab) Bad("kit",path,"prop without a prefab: "+p.name);
            foreach(var s in kit.sounds) if(s.clips==null || s.clips.Length==0 || s.clips.Any(c=>!c)) Bad("kit",path,"sound without a clip: "+s.name);
            var props=new HashSet<string>(kit.props.Select(p=>p.name));
            var sounds=new HashSet<string>(kit.sounds.Select(s=>s.name));
            var wanted=new HashSet<string>();
            foreach(var (call,first,second,file) in Calls())
            {
                bool prop=call is "CampaignKit.Find" or "CampaignKit.Place" or "CampaignKit.Has";
                bool loop=call.EndsWith("Loop");
                string argument=loop ? second : first;
                // "step_"+ground is only the beginning of a name.
                bool begins=argument.Contains('+');
                // In "part=="fuel" ? "pour" : "repair"" the first word is only a question.
                foreach(var word in Words(Regex.Replace(argument,@"[=!]=\s*""[^""]*""","")))
                {
                    var known=prop ? props : sounds;
                    if(begins) wanted.UnionWith(known.Where(n=>n.StartsWith(word)));
                    else wanted.Add(word);
                    // "Has" asks, so a missing one is allowed for.
                    if(begins ? known.Any(n=>n.StartsWith(word)) : known.Contains(word)) continue;
                    if(call=="CampaignKit.Has") Odd("kit",path,$"{file} would like the prop {word}");
                    else Bad("kit",path,$"{file} needs the {(prop ? "prop" : "sound")} {word}");
                }
            }
            foreach(var idle in props.Concat(sounds).Where(n=>!wanted.Contains(n))) sheet.notes.Add("kit: nobody asks by a plain name for "+idle);
            foreach(var p in kit.props.Where(p=>p.prefab))
                if(p.prefab.GetComponentInChildren<NetworkIdentity>(true)) Bad("kit",AssetDatabase.GetAssetPath(p.prefab),"a prop must not carry a NetworkIdentity");
            sheet.notes.Add($"kit: {kit.props.Length} props, {kit.sounds.Length} sounds, {wanted.Count} names in the code");
        }

        static void Catalogue()
        {
            var catalogue=CoopCatalogue.Load();
            if(!catalogue) { Bad("catalogue","BorealCoop","missing in Resources"); return; }
            string path=AssetDatabase.GetAssetPath(catalogue);
            if(!catalogue.playerPrefab) Bad("catalogue",path,"no player prefab");
            if(!catalogue.backpackPrefab) Bad("catalogue",path,"no backpack prefab");
            var ids=new Dictionary<uint,string>();
            foreach(var entry in catalogue.identities)
            {
                if(!entry.prefab) { Bad("catalogue",path,"an entry without a prefab, guid "+entry.guid); continue; }
                string own=AssetDatabase.GetAssetPath(entry.prefab);
                if(!entry.prefab.TryGetComponent<NetworkIdentity>(out _)) Bad("catalogue",own,"no NetworkIdentity");
                if(AssetDatabase.AssetPathToGUID(own)!=entry.guid) Bad("catalogue",own,$"the catalogue has guid {entry.guid}, the file has {AssetDatabase.AssetPathToGUID(own)}");
                if(Guid.TryParse(entry.guid,out var guid))
                {
                    uint id=NetworkIdentity.AssetGuidToUint(guid);
                    if(ids.TryGetValue(id,out var other)) Bad("catalogue",own,"the same network number as "+other);
                    ids[id]=own;
                }
                else Bad("catalogue",own,"not a guid: "+entry.guid);
                if(entry.prefab.TryGetComponent<LootItem>(out _) && !entry.prefab.GetComponentInChildren<Collider>(true)) Bad("catalogue",own,"nobody can pick up a thing without a collider");
            }
            var names=new HashSet<string>(catalogue.identities.Where(e=>e.prefab).Select(e=>e.prefab.name));
            foreach(var ware in wares) if(!names.Contains(ware)) Bad("catalogue",path,"the rules hand out "+ware+", the catalogue does not know it");
            var beasts=catalogue.identities.Where(e=>e.prefab && e.prefab.GetComponent<WerewolfAI>()).Select(e=>e.prefab).ToArray();
            if(beasts.Length!=1) Bad("catalogue",path,$"{beasts.Length} werewolves, one is needed");
            foreach(var beast in beasts)
            {
                var agent=beast.GetComponent<NavMeshAgent>();
                if(!agent) { Bad("catalogue",AssetDatabase.GetAssetPath(beast),"the werewolf has no NavMeshAgent"); continue; }
                var size=NavMesh.GetSettingsByID(agent.agentTypeID);
                if(size.agentTypeID!=agent.agentTypeID) Bad("catalogue",AssetDatabase.GetAssetPath(beast),"his kind of agent does not exist in the navigation settings");
                sheet.notes.Add(FormattableString.Invariant($"werewolf: map for radius {size.agentRadius}, height {size.agentHeight}, slope {size.agentSlope}, climb {size.agentClimb}"));
            }
        }

        // --- things with parts --------------------------------------------------------------------------------

        static string Name(Transform t) => t.parent ? Name(t.parent)+"/"+t.name : t.name;

        static void Look(GameObject root,string path)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
            {
                int lost=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if(lost>0) Tell("scripts",path,$"{Name(t)}: {lost} missing scripts");
                if(PrefabUtility.IsPrefabAssetMissing(t.gameObject)) Tell("prefabs",path,Name(t)+": its prefab is gone");
                foreach(var c in t.GetComponents<Component>())
                {
                    if(!c || c is Transform) continue;
                    foreach(var gap in Gaps(c)) Tell("references",path,$"{Name(t)}, {c.GetType().Name}.{gap} points to something that is gone");
                    if(c is MonoBehaviour or TextMesh) Read(c,path,Name(t));
                    if(c is Renderer r && r is not ParticleSystemRenderer && r is not TrailRenderer && r is not LineRenderer)
                    {
                        if(r.sharedMaterials.Length==0 || r.sharedMaterials.Any(m=>!m)) Tell("materials",path,Name(t)+": a surface without a material");
                        if(r is SkinnedMeshRenderer skin ? !skin.sharedMesh : c.TryGetComponent<MeshFilter>(out var f) && !f.sharedMesh && !c.GetComponent<TMP_Text>()) Tell("meshes",path,Name(t)+": no mesh");
                    }
                    if(c is AudioSource sound && sound.playOnAwake && !sound.clip) Odd("sounds",path,Name(t)+": plays at once, but nothing");
                    if(c is MeshCollider wall) Wall(wall,path,t);
                }
            }
        }

        static IEnumerable<string> Gaps(Object thing)
        {
            var found=new List<string>();
            using var data=new SerializedObject(thing);
            var p=data.GetIterator();
            while(p.NextVisible(true))
                if(p.propertyType==SerializedPropertyType.ObjectReference && !p.objectReferenceValue && p.objectReferenceInstanceIDValue!=0) found.Add(p.propertyPath);
            return found;
        }

        // The built game cannot read a mesh without Read/Write. The hunt then puts a solid box in its place, and a house has no inside for a wolf.
        static void Wall(MeshCollider wall,string path,Transform t)
        {
            sheet.colliders++;
            var mesh=wall.sharedMesh;
            if(!mesh) { Tell("colliders",path,Name(t)+": a MeshCollider without a mesh"); return; }
            if(mesh.isReadable || wall.isTrigger) return;
            string from=AssetDatabase.GetAssetPath(mesh);
            var place=t.GetComponentInParent<WorldPoi>(true);
            bool house=place && (place.kind==WorldPoi.Kind.Base || place.GetComponentsInChildren<Transform>(true).Any(c=>c.name=="KitPortal"));
            string text=$"{mesh.name} in {from} is not readable, in the built game it is a solid box for the wolf's map";
            if(house && Hollow(mesh)) Tell("navigation",path,text);
            else Odd("navigation",path,text);
        }
        // A plank is a box anyway. A wall with a door in it is not.
        static bool Hollow(Mesh mesh)
        {
            var s=mesh.bounds.size;
            float[] sides={s.x,s.y,s.z};
            Array.Sort(sides);
            return sides[1]>1.2f && sides[2]>1.2f;
        }

        static void Scene()
        {
            var scene=EditorSceneManager.OpenScene(CampaignBuild.Scene,OpenSceneMode.Single);
            var roots=scene.GetRootGameObjects();
            foreach(var root in roots) Look(root,CampaignBuild.Scene);
            T Only<T>() where T:Component
            {
                var all=roots.SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
                if(all.Length!=1) Bad("scene",CampaignBuild.Scene,$"{all.Length} x {typeof(T).Name}, one is needed");
                return all.FirstOrDefault();
            }
            var session=Only<WorldExplorer>();
            var grid=Only<WorldGrid>();
            var stream=Only<WorldStreamingController>();
            if(session && !session.player) Bad("scene",CampaignBuild.Scene,"WorldExplorer.player is empty");
            if(stream)
            {
                for(int i=0;i<stream.models.Length;i++)
                    if(stream.models[i].tiers==null || stream.models[i].tiers.Any(m=>!m) || stream.models[i].materials.Any(m=>!m)) Bad("scene",CampaignBuild.Scene,$"plant {i} has no mesh or no material");
                if(stream.cover.Any(m=>!m)) Bad("scene",CampaignBuild.Scene,"a kind of grass has no mesh");
                if(!stream.litter) Bad("scene",CampaignBuild.Scene,"the grass has no material");
            }
            if(!grid) return;
            if(grid.chunks.Any(c=>!c || !c.surface || !c.surface.terrainData)) Bad("scene",CampaignBuild.Scene,"a tile of the terrain is missing");
            foreach(WorldPoi.Kind kind in Enum.GetValues(typeof(WorldPoi.Kind)))
                if(!grid.library.Any(p=>p && p.kind==kind)) Bad("scene",CampaignBuild.Scene,"the library has no place of the kind "+kind);
            if(grid.library.Any(p=>!p)) Bad("scene",CampaignBuild.Scene,"an empty place in the library");
            if(grid.recipe==null || grid.recipe.Problem(grid) is string issue && issue.Length>0) Bad("scene",CampaignBuild.Scene,"the recipe does not fit the scene: "+grid.recipe?.Problem(grid));
            sheet.notes.Add($"scene: seed {grid.seed}, {grid.chunks.Length} tiles, {grid.library.Length} kinds of places, {grid.locations?.Length} placed");
        }

        static void Prefabs()
        {
            foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                if(Foreign(path)) continue;
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                sheet.prefabs++;
                if(!prefab) { Tell("prefabs",path,"cannot be loaded"); continue; }
                Look(prefab,path);
            }
            foreach(var path in AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/") && p.EndsWith(".asset") && !Foreign(p)))
            {
                var all=AssetDatabase.LoadAllAssetsAtPath(path);
                if(all.Length==0 || all.Any(a=>!a)) { Tell("scripts",path,"an asset whose script is gone"); continue; }
                foreach(var part in all.OfType<ScriptableObject>())
                {
                    foreach(var gap in Gaps(part)) Tell("references",path,$"{part.name}.{gap} points to something that is gone");
                    if(!path.Contains("/Fonts/") && part is not TMP_FontAsset) Read(part,path,part.name);
                }
            }
        }

        // --- surfaces ----------------------------------------------------------------------------------------------

        static readonly Dictionary<Shader,HashSet<string>> worn=new();      // the sets of keywords the materials of the game use

        static void Materials()
        {
            worn.Clear();
            foreach(var guid in AssetDatabase.FindAssets("t:Material"))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                if(Foreign(path) || path.StartsWith("Packages/") && !used.Contains(path)) continue;
                foreach(var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                {
                    sheet.materials++;
                    if(!m.shader) { Tell("materials",path,m.name+" has no shader"); continue; }
                    if(m.shader.name=="Hidden/InternalErrorShader") { Tell("materials",path,m.name+" is pink, its shader is gone"); continue; }
                    if(!m.HasProperty("_BaseMap") && m.HasProperty("_MainTex") && m.shader.name is "Standard" or "Diffuse" or "Specular")
                        Tell("materials",path,m.name+" uses the old shader "+m.shader.name+", which is pink in this project");
                    foreach(var gap in Gaps(m)) Tell("materials",path,m.name+": "+gap+" points to a picture that is gone");
                    if(!used.Contains(path)) continue;
                    if(!worn.TryGetValue(m.shader,out var sets)) worn[m.shader]=sets=new HashSet<string>();
                    if(sets.Count<12) sets.Add(string.Join(" ",m.shaderKeywords.OrderBy(k=>k,StringComparer.Ordinal)));
                }
            }
        }

        // The import only reads a shader. Whether it compiles is known when somebody tries, so this tries.
        static void Shaders()
        {
            var own=AssetDatabase.FindAssets("t:Shader",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>!Foreign(p)).ToArray();
            string[][] frames=
            {
                new string[0],
                new[]{"_MAIN_LIGHT_SHADOWS_CASCADE","_FORWARD_PLUS","_ADDITIONAL_LIGHTS","_ADDITIONAL_LIGHT_SHADOWS","_SHADOWS_SOFT","_SCREEN_SPACE_OCCLUSION","FOG_EXP2","INSTANCING_ON"}
            };
            foreach(var path in own)
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
                if(!shader) { Tell("shaders",path,"cannot be loaded"); continue; }
                sheet.shaders++;
                foreach(var m in ShaderUtil.GetShaderMessages(shader)) Say(path,m.severity,m.message,m.file,m.line);
                if(ShaderUtil.ShaderHasError(shader)) Tell("shaders",path,"has errors");
                if(!used.Contains(path) && !path.Contains("/Campaign/")) continue;
                var known=new HashSet<string>(shader.keywordSpace.keywordNames);
                var sets=worn.TryGetValue(shader,out var s) ? s.ToArray() : new[]{""};
                var data=ShaderUtil.GetShaderData(shader);
                int lower=data.ActiveSubshaderIndex>=0 ? data.ActiveSubshaderIndex : 0;
                if(data.SubshaderCount==0) { Tell("shaders",path,"has no part for this pipeline"); continue; }
                var sub=data.GetSubshader(lower);
                for(int i=0;i<sub.PassCount;i++)
                {
                    var pass=sub.GetPass(i);
                    var done=new HashSet<string>();
                    foreach(var set in sets)
                        foreach(var frame in frames)
                        {
                            var keywords=set.Split(' ').Concat(frame).Where(k=>k.Length>0 && known.Contains(k)).Distinct().ToArray();
                            if(!done.Add(string.Join(" ",keywords))) continue;
                            foreach(var stage in new[]{ShaderType.Vertex,ShaderType.Fragment})
                            {
                                if(!pass.HasShaderStage(stage)) continue;
                                sheet.variants++;
                                var info=pass.CompileVariant(stage,keywords,ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64);
                                foreach(var m in info.Messages) Say(path,m.severity,m.message,m.file,m.line);
                                if(!info.Success) Tell("shaders",path,$"pass {pass.Name}, {stage} does not compile with [{string.Join(" ",keywords)}]");
                            }
                        }
                }
            }
            static void Say(string path,ShaderCompilerMessageSeverity severity,string text,string file,int line)
            {
                string what=$"{text} ({Path.GetFileName(file)}:{line})";
                if(severity==ShaderCompilerMessageSeverity.Error) Tell("shaders",path,what);
                else Odd("shaders",path,what);
            }
        }

        // --- the pipeline --------------------------------------------------------------------------------------------

        static void Picture()
        {
            var normal=GraphicsSettings.defaultRenderPipeline;
            if(!normal) Bad("pipeline","ProjectSettings/GraphicsSettings.asset","no render pipeline, everything is pink");
            int before=QualitySettings.GetQualityLevel();
            for(int i=0;i<QualitySettings.names.Length;i++)
            {
                var pipeline=QualitySettings.GetRenderPipelineAssetAt(i);
                if(!pipeline) pipeline=normal;
                if(!pipeline) continue;
                string path=AssetDatabase.GetAssetPath(pipeline);
                using var data=new SerializedObject(pipeline);
                var list=data.FindProperty("m_RendererDataList");
                for(int k=0;list!=null && k<list.arraySize;k++)
                {
                    var renderer=list.GetArrayElementAtIndex(k).objectReferenceValue;
                    if(!renderer) { Bad("pipeline",path,$"renderer {k} is missing"); continue; }
                    using var inner=new SerializedObject(renderer);
                    var features=inner.FindProperty("m_RendererFeatures");
                    for(int f=0;features!=null && f<features.arraySize;f++)
                        if(!features.GetArrayElementAtIndex(f).objectReferenceValue) Bad("pipeline",AssetDatabase.GetAssetPath(renderer),$"feature {f} is missing");
                }
                sheet.notes.Add($"quality {i} {QualitySettings.names[i]}: {Path.GetFileName(path)}{(i==before ? " (chosen)" : "")}");
            }
            if(PlayerSettings.colorSpace!=ColorSpace.Linear) Bad("pipeline","ProjectSettings/ProjectSettings.asset","the colour space is not linear");
        }

        // --- the language ----------------------------------------------------------------------------------------------

        // Everything a player can see is English. Only a name somebody types may look different, and no file holds one.
        static readonly Regex cyrillic=new(@"[\u0400-\u052F]");
        static string Short(string text) { text=text.Replace('\n',' ').Replace('\r',' ').Trim(); return text.Length>110 ? text.Substring(0,110)+"..." : text; }

        // Texts that are stored with a thing: labels, item names, prompts.
        static void Read(Object thing,string path,string where)
        {
            using var data=new SerializedObject(thing);
            var p=data.GetIterator();
            while(p.NextVisible(true))
            {
                if(p.propertyType!=SerializedPropertyType.String || p.name=="m_Name" || !cyrillic.IsMatch(p.stringValue)) continue;
                string text=$"{where}, {thing.GetType().Name}.{p.propertyPath} is not English: {Short(p.stringValue)}";
                if(path.StartsWith("Assets/Prefabs/") || path.StartsWith("Assets/Campaign/")) Bad("language",path,text);
                else Tell("language",path,text);
            }
        }

        // Texts in the code. What only a developer sees does not count: logs, comments, headings of the inspector.
        static void Language()
        {
            int found=0;
            foreach(var full in Directory.GetFiles("Assets/Scripts","*.cs",SearchOption.AllDirectories))
            {
                string file=full.Replace('\\','/'),code=File.ReadAllText(file);
                if(Path.GetFileName(file).StartsWith("CampaignAutotest") || !cyrillic.IsMatch(code)) continue;
                foreach(var (line,text) in Texts(code))
                {
                    // The letters of a Ukrainian keyboard that a typed code may hold.
                    if(text.StartsWith("IiLl|")) continue;
                    found++;
                    string what=$"line {line} is not English: {Short(text)}";
                    // The wolf gives his reasons to the log only.
                    if(file.StartsWith("Assets/Scripts/World/") || used.Contains(file) && !file.EndsWith("/WerewolfAI.cs")) Bad("language",file,what);
                    else Odd("language",file,what);
                }
            }
            sheet.notes.Add($"language: {found} texts in the code are not English");
        }

        static readonly Regex developer=new(@"\bDebug\s*\.\s*Log|\[\s*(Header|Tooltip|ContextMenu|Obsolete|CreateAssetMenu|AddComponentMenu|MenuItem|InspectorName|TextArea)\s*\(");
        static IEnumerable<(int line,string text)> Texts(string code)
        {
            int line=1,start=0;                                         // start of the statement this text belongs to
            for(int i=0;i<code.Length;i++)
            {
                char c=code[i];
                if(c=='\n') { line++; continue; }
                if(c=='/' && i+1<code.Length && code[i+1]=='/') { while(i+1<code.Length && code[i+1]!='\n') i++; continue; }
                if(c=='/' && i+1<code.Length && code[i+1]=='*')
                {
                    for(i+=2;i+1<code.Length && !(code[i]=='*' && code[i+1]=='/');i++) if(code[i]=='\n') line++;
                    i++;
                    continue;
                }
                if(c=='\'') { i++; if(i<code.Length && code[i]=='\\') i++; while(i+1<code.Length && code[i]!='\'') i++; continue; }
                if(c is ';' or '{' or '}') { start=i+1; continue; }
                if(c!='"') continue;
                bool verbatim=i>0 && (code[i-1]=='@' || i>1 && code[i-1]=='$' && code[i-2]=='@'),filled=i>0 && (code[i-1]=='$' || i>1 && code[i-1]=='@' && code[i-2]=='$');
                int first=line,from=i+1,depth=0;
                for(i++;i<code.Length;i++)
                {
                    char d=code[i];
                    if(d=='\n') line++;
                    if(filled && d=='{') { if(depth==0 && i+1<code.Length && code[i+1]=='{') { i++; continue; } depth++; continue; }
                    if(filled && d=='}' && depth>0) { depth--; continue; }
                    // A text inside the braces of a text: "{(ok ? "yes" : "no")}".
                    if(depth>0) { if(d=='"') { for(i++;i<code.Length && code[i]!='"';i++) if(code[i]=='\\') i++; } continue; }
                    if(!verbatim && d=='\\') { i++; continue; }
                    if(d!='"') continue;
                    if(verbatim && i+1<code.Length && code[i+1]=='"') { i++; continue; }
                    break;
                }
                string text=code.Substring(from,Math.Max(0,Math.Min(i,code.Length)-from));
                if(cyrillic.IsMatch(text) && !developer.IsMatch(code.Substring(start,from-start))) yield return (first,text);
            }
        }

        // Every letter a player reads has to be in the fonts, and every letter he may type for his name.
        static void Letters()
        {
            const string all="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?'\"’“”…()[]%$#&/+-−×"+
                "АБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯабвгґдеєжзиіїйклмнопрстуфхцчшщьюя";
            if(!Resources.Load<TMP_Settings>("TMP Settings")) Bad("letters","TMP Settings","TextMesh Pro is not set up, no text in the world");
            var code=string.Join("\n",Directory.GetFiles("Assets/Scripts","*.cs",SearchOption.AllDirectories).Select(File.ReadAllText));
            foreach(Match m in Regex.Matches(code,@"Make\(""([A-Za-z0-9_-]+)"",\d+"))
            {
                string name=m.Groups[1].Value;
                var font=Resources.Load<Font>("Fonts/"+name);
                if(!font) { Bad("letters","Resources/Fonts/"+name,"the font is missing"); continue; }
                string path=AssetDatabase.GetAssetPath(font);
                var missing=string.Concat(all.Where(c=>!font.HasCharacter(c)));
                if(missing.Length>0) Bad("letters",path,"these letters are missing: "+missing);
                if(AssetImporter.GetAtPath(path) is TrueTypeFontImporter {includeFontData:false}) Bad("letters",path,"the font is not packed into the game");
            }
        }

        static void Settings()
        {
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(scenes.FirstOrDefault()!=CampaignBuild.Scene)
                Odd("settings","ProjectSettings/EditorBuildSettings.asset","File > Build would build "+(scenes.FirstOrDefault() ?? "nothing")+" instead of "+CampaignBuild.Scene);
            foreach(var gone in scenes.Where(s=>!File.Exists(s))) Odd("settings","ProjectSettings/EditorBuildSettings.asset","in the list of scenes, but gone: "+gone);
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64)) Bad("settings","","Windows build support is not installed");
            var tags=new HashSet<string>(UnityEditorInternal.InternalEditorUtility.tags);
            var layers=new HashSet<string>(UnityEditorInternal.InternalEditorUtility.layers);
            foreach(var file in Directory.GetFiles("Assets/Scripts","*.cs",SearchOption.AllDirectories))
            {
                string code=File.ReadAllText(file);
                foreach(Match m in Regex.Matches(code,@"(?:CompareTag|FindWithTag|FindGameObjectWithTag|FindGameObjectsWithTag)\(""([^""]+)""\)|\btag\s*=\s*""([^""]+)"""))
                {
                    string tag=m.Groups[1].Value+m.Groups[2].Value;
                    if(!tags.Contains(tag)) Bad("settings",file,"the tag "+tag+" does not exist");
                }
                foreach(Match m in Regex.Matches(code,@"LayerMask\.(?:NameToLayer|GetMask)\(""([^""]+)"""))
                    if(!layers.Contains(m.Groups[1].Value)) Bad("settings",file,"the layer "+m.Groups[1].Value+" does not exist");
            }
        }

        static void Write()
        {
            var b=new StringBuilder();
            b.AppendLine($"{sheet.errors.Count} errors, {sheet.warnings.Count} warnings. Unity {sheet.unity}, {sheet.when}, {sheet.seconds} s, "+
                $"{sheet.prefabs} prefabs, {sheet.materials} materials, {sheet.shaders} shaders in {sheet.variants} variants, {sheet.colliders} mesh colliders");
            foreach(var f in sheet.errors) b.AppendLine($"ERROR {f.part}: {f.path}: {f.text}");
            foreach(var f in sheet.warnings) b.AppendLine($"warning {f.part}: {f.path}: {f.text}");
            foreach(var n in sheet.notes) b.AppendLine("note "+n);
            string file=Path.Combine(CampaignBuild.Reports,"open_check");
            File.WriteAllText(file+".txt",b.ToString());
            File.WriteAllText(file+".json",JsonUtility.ToJson(sheet,true));
            Debug.Log($"[check] {sheet.errors.Count} errors, {sheet.warnings.Count} warnings, report {file}.txt");
        }
    }
}
