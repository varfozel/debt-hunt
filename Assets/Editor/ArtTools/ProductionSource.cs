using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace DebtHunt.Art
{
    // Only delivered files inside this namespace opt into these import settings.
    sealed class ProductionSource : AssetPostprocessor
    {
        internal const string Basis="DH.ModelSpace.1";
        // People, wolf and raven carry bones, clips and larger textures. Their own importers look after them.
        static bool Mine(string path) => path.StartsWith(Production.Root) && !path.StartsWith(Production.Root + "People/") &&
            !path.StartsWith(Production.Root + "Wolf/") && !path.StartsWith(Production.Root + "Raven/");
        void OnPreprocessModel()
        {
            if (!Mine(assetPath)) return;
            var m = (ModelImporter)assetImporter;
            m.userData=Basis;
            m.globalScale = 1;
            m.useFileScale = true;
            m.bakeAxisConversion = true;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;
            m.importAnimation = m.importLights = m.importCameras = m.addCollider = m.isReadable = false;
            m.animationType = ModelImporterAnimationType.None;
            m.meshCompression = ModelImporterMeshCompression.Off; // Preserve sub-mm contact planes.
            m.materialImportMode = assetPath.Contains("/Trim/") ?
                ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!Mine(assetPath)) return;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                // The delivery already has a half turn baked into the FBX export copy.
                // With Unity's baked axis conversion it inverts both horizontal axes.
                // Undo it on mesh data, including the tangent frame, never on a hinge.
                static Vector3 Turn(Vector3 p) => new(-p.x,p.y,-p.z);
                mesh.vertices=mesh.vertices.Select(Turn).ToArray();
                mesh.normals=mesh.normals.Select(Turn).ToArray();
                mesh.tangents=mesh.tangents.Select(t=>new Vector4(-t.x,t.y,-t.z,t.w)).ToArray();
                mesh.RecalculateBounds();
                if (assetPath.Contains("/Atlas/") && mesh.subMeshCount > 1)
                {
                    // The artist baked every finish onto one UV page.
                    mesh.triangles = mesh.triangles;
                    filter.GetComponent<Renderer>().sharedMaterials = new Material[1];
                }
                // Preserve the artist's metre-based UVs on scaled Timber primitives.
                if (assetPath.Contains("_Size"))
                {
                    var size = mesh.bounds.size;
                    var scale = new Vector3(1/size.x,1/size.y,1/size.z);
                    mesh.vertices = mesh.vertices.Select(p => Vector3.Scale(p,scale)).ToArray();
                    mesh.normals = mesh.normals.Select(n => Vector3.Scale(n,size).normalized).ToArray();
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                }
            }
        }

        void OnPreprocessTexture()
        {
            if (!Mine(assetPath)) return;
            var t = (TextureImporter)assetImporter;
            bool cut = assetPath.EndsWith("_Cutout.png");
            t.textureType = assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = assetPath.Contains("_BaseColor") || assetPath.EndsWith("_Emission.png");
            t.mipmapEnabled = true;
            t.mipMapsPreserveCoverage = cut;
            t.alphaTestReferenceValue = .46f;
            t.alphaIsTransparency = cut;
            t.alphaSource = cut || assetPath.EndsWith("_MetallicSmoothness.png") ?
                TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.maxTextureSize = assetPath.Contains("/KIT_Shared/") ? 2048 : t.sRGBTexture ? 1024 : 512;
            t.textureCompression = TextureImporterCompression.Compressed;
            t.isReadable = false;
        }
    }

    static partial class Production
    {
        public const string Root = "Assets/Art/Production/";
        const string Menu = "Debt Hunt/Art Tools/";
        const string Ledger = "Docs/Development/ProductionImport.json";
        const string Source = "ArtProduction/";
        internal class Entry
        {
            public JObject spec, report;
            public string id, key, variant, reason;
            public string Target => (string)spec["existing_prefab"];
            public string Name => (string)spec["name"];
            public bool Adapter => Target == "Assets/Art/WorldLocations/Base_0.prefab";
            public bool Meadow => (string)report["slot_order"][0] == "Meadow";
            public bool Trim => report["textures"]["BaseColor"] == null;
            public string Folder => Root + (Trim || report["textures"]["Cards_Normal"] != null ? "Trim/" : "Atlas/") + id + "/";
            public string Model(int tier) => Folder + key + (tier==0 ? "" : "_LOD"+tier) + (Adapter ? "_UnitAdapter" : "") + ".fbx";
            public string Prefab => Root+"Variants/"+key+".prefab";
            public IEnumerable<string> Files()
            {
                foreach (string p in report["export_paths"])
                    if (p.Contains("_Size") || p.Contains("_BerryUnit") ||
                        Enumerable.Range(0,3).Any(i=>Path.GetFileName(Model(i))==Path.GetFileName(p))) yield return p;
                if (Meadow) yield break;
                foreach (var map in ((JObject)report["textures"]).Properties())
                    if (!map.Name.Contains("master") && !map.Name.Contains("Roughness") &&
                        (!map.Name.StartsWith("Cards_") || map.Name=="Cards_BaseColor_Cutout")) yield return (string)map.Value;
            }
            public string Destination(string p) => p.EndsWith(".fbx") ? Folder+Path.GetFileName(p) : Root+p.Substring(Source.Length);
        }

        static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));
        static List<Entry> Scan()
        {
            var status = Read(Source+"Reports/ProductionStatus.json")["assets"];
            var entries = new List<Entry>();
            foreach (JObject spec in Read(Source+"Brief/ASSET_MANIFEST.json")["assets"])
            {
                if ((string)spec["action"]=="KEEP") continue;
                string id = (string)spec["asset_id"];
                for (int i=1;i<=(int)spec["variants"];i++)
                {
                    string v = $"V{i:00}";
                    var e = new Entry {id=id, spec=spec, key=id+"_"+v, variant=v};
                    entries.Add(e);
                    try
                    {
                        var state = status[id]?["variants"]?[v];
                        var r = e.report = Read($"{Source}Reports/{id}/{v}.json");
                        var check = r["validation"];
                        var issues = check.SelectTokens("$..pass").Where(t=>!(bool)t)
                            .Select(t=>t.Parent.Parent.ToString(Formatting.None).Replace("|","/")).ToList();
                        if ((string)state?["status"]!="COMPLETED" || issues.Count>0)
                            e.reason = (string)state?["status"]+" "+string.Join(" ",issues);
                        else if ((string)r["variant_id"]!=e.key || (string)state["variant_id"]!=e.key ||
                            !((string)r["review_status"]).StartsWith("COMPLETED") ||
                            check["fbx_reimport"].Count()!=3 || check["fbx_reimport"].Any(j=>
                                (int)j["objects"]!=1 || !(bool)j["tris_match"] || !(bool)j["dims_match"] ||
                                !j["uv_layers"].Any()) || (bool?)check["dimensions"]["pass"]!=true ||
                            (bool?)check["pivot"]["pass"]!=true || check["triangle_caps"].Count()!=3)
                            e.reason="Incomplete or inconsistent validation report";
                        else
                        {
                            foreach (string f in e.Files().Concat(r["source_paths"].Values<string>()))
                                if (!f.StartsWith(Source) || f.Contains("..") || !File.Exists(f)) throw new InvalidDataException("Missing or invalid "+f);
                            for (int l=0;l<3;l++)
                                if (!e.Files().Any(p=>e.Destination(p)==e.Model(l))) throw new InvalidDataException("Missing "+e.Model(l));
                            foreach (string s in e.Trim ? r["slot_order"].Values<string>().Select(x=>x+"_") : new[]{""})
                                foreach (string map in new[]{"BaseColor","Normal","MetallicSmoothness","Occlusion"})
                                    if (r["textures"][s+map]==null) throw new InvalidDataException("Missing "+s+map);
                        }
                    }
                    catch (Exception ex) { e.reason=ex.Message; }
                }
            }
            return entries;
        }

        [MenuItem(Menu+"Validate Production Assets")]
        public static void Validate()
        {
            var all=Scan();
            Debug.Log($"Production {all.Count(e=>e.reason==null)}/{all.Count} eligible\n"+
                string.Join("\n",all.Where(e=>e.reason!=null).Select(e=>e.key+" "+e.reason)));
        }

        static string Hash(string file)
        {
            using var sha=SHA256.Create();
            using var input=File.OpenRead(file);
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
        }

        static JObject Index() => File.Exists(Ledger) ? Read(Ledger) : new JObject();
        // All neutral AO sheets in the shared kit currently have identical content.
        // Keep a single binding until a future export introduces surface-specific AO.
        const string SharedAO=Source+"Textures/KIT_Shared/Oak_Occlusion.png";
        static string Canonical(string p) =>
            p.Contains("/KIT_Shared/") && p.EndsWith("_Occlusion.png") && File.Exists(SharedAO)
                && Hash(p)==Hash(SharedAO) ? SharedAO : p;
        static void SaveIndex(JObject index) => File.WriteAllText(Ledger,index.ToString(Formatting.Indented)+"\n");

        static HashSet<string> Stage()
        {
            var all=Scan().Where(e=>e.reason==null).ToList();
            var index=Index();
            var files=(JObject)(index["files"]??=new JObject());
            var variants=(JObject)(index["variants"]??=new JObject());
            var seen=new HashSet<string>();
            var changed=new HashSet<string>();
            var refresh=new HashSet<string>();
            int copied=0;
            foreach (var e in all)
            {
                string reportHash=Hash($"{Source}Reports/{e.id}/{e.variant}.json");
                if ((string)variants[e.key]!=reportHash) refresh.Add(e.key);
                variants[e.key]=reportHash;
                foreach (var p in e.Files().Select(Canonical))
                {
                    if (!seen.Add(p))
                    {
                        if (changed.Contains(p)) refresh.Add(e.key);
                        continue;
                    }
                    string target=e.Destination(p), hash=Hash(p);
                    string old=File.Exists(target) ? Hash(target) : null;
                    if (old!=hash || (string)files[p]!=hash)
                    {
                        changed.Add(p);
                        refresh.Add(e.key);
                    }
                    if (old!=hash)
                    {
                        if (old!=null && old!=(string)files[p])
                            throw new IOException("Local asset changed. Refusing to overwrite "+target);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(p,target,true);
                        copied++;
                    }
                    files[p]=hash;
                }
            }
            Debug.Log($"Production staging: {all.Count} variants, {copied} changed files");
            if (copied>0) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            using (new AssetDatabase.AssetEditingScope())
            foreach (var e in all)
            foreach (string model in e.Files().Where(p=>p.EndsWith(".fbx")).Select(e.Destination))
                if (AssetImporter.GetAtPath(model).userData!=ProductionSource.Basis)
                    AssetDatabase.ImportAsset(model,ImportAssetOptions.ForceUpdate);
            // Remove obsolete bookkeeping only. Never delete an earlier artist or Unity asset.
            foreach (var key in files.Properties().Where(t=>!seen.Contains(t.Name)).ToArray()) key.Remove();
            SaveIndex(index);
            foreach (var e in all)
            {
                var g=AssetDatabase.LoadAssetAtPath<GameObject>(e.Model(0));
                if (!g) throw new IOException(e.Model(0));
                var f=g.GetComponentInChildren<MeshFilter>();
                if (!f) throw new IOException("No mesh "+e.key);
                if (f.transform.localToWorldMatrix!=Matrix4x4.identity)
                    throw new InvalidDataException("Unexpected model transform "+e.key);
            }
            return refresh;
        }
    }
}
