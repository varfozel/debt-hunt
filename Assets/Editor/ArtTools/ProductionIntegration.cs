using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DebtHunt.World;

namespace DebtHunt.Art
{
    static partial class Production
    {
        const string ReportPath="Docs/Development/ProductionAssets.md";
        static bool Direct(Entry e) => e.Target!=null && !e.Adapter &&
            e.id!="DH_RANGER_GLOVE" && (string)e.spec["action"]!="NEW";
        static IEnumerable<Entry> DirectTargets() =>
            Available().Where(Direct).GroupBy(e=>e.Target).Select(g=>g.First());
        static IEnumerable<string> Locations() =>
            Directory.GetFiles(Sites,"*.prefab").Select(p=>p.Replace('\\','/')).OrderBy(p=>p)
                .Where(p=>Need<GameObject>(p).GetComponent<WorldPoi>());

        [MenuItem(Menu+"Update Existing Assets")]
        public static void UpdateExisting()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("Use Edit Mode outside Prefab Mode");
            library=null;
            if (Available().Count==0) throw new InvalidOperationException("Import Completed Assets first");
            var index=Index();
            var updates=(JObject)(index["bindings"]??=new JObject());
            foreach (var e in DirectTargets())
            {
                if (AssetDatabase.AssetPathToGUID(e.Target)!=(string)e.spec["prefab_guid"])
                    throw new InvalidDataException("GUID mismatch "+e.Target);
                var original=Need<GameObject>(e.Target);
                var colliderCount=original.GetComponentsInChildren<Collider>(true).Length;
                var scripts=original.GetComponentsInChildren<MonoBehaviour>(true).Select(c=>c.GetType()).ToArray();
                if (Linked(original,e) && e.id!="DH_WEREWOLF" && e.id!="DH_BERRY_BUSH")
                {
                    updates[e.Target]=Hash(e.Target);
                    continue;
                }
                Edit(e.Target,go=>{
                    if (e.Target.StartsWith(Props)) Apply(go,e);
                    else Actor(go,e);
                });
                var updated=Need<GameObject>(e.Target);
                if (updated.GetComponentsInChildren<Collider>(true).Length!=colliderCount ||
                    !updated.GetComponentsInChildren<MonoBehaviour>(true).Select(c=>c.GetType()).SequenceEqual(scripts))
                    throw new InvalidDataException("Prefab structure changed "+e.key);
                updates[e.Target]=Hash(e.Target);
            }
            foreach (string path in Locations())
            {
                Edit(path,Dress);
                updates[path]=Hash(path);
            }
            SaveIndex(index);
            Audit();
            Report();
        }

        static bool Linked(GameObject go,Entry e)
        {
            var node=e.Target.StartsWith(Props) ? go.transform :
                go.transform.Find(e.id=="DH_BERRY_BUSH" ? "Visual/FoliageVisual" : "Visual");
            return node && node.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh==MeshAt(e.Model(0)) &&
                node.GetComponent<MeshRenderer>().sharedMaterials.SequenceEqual(Tier(e,0).sharedMaterials);
        }

        static void Check(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var go=t.gameObject;
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go)>0 ||
                    PrefabUtility.IsPrefabAssetMissing(go)) throw new InvalidDataException("Missing script/prefab "+root.name+"/"+go.name);
                foreach (var script in go.GetComponents<MonoBehaviour>())
                {
                    using var serialized=new SerializedObject(script);
                    var property=serialized.GetIterator();
                    while (property.Next(true))
                        if (property.propertyType==SerializedPropertyType.ObjectReference &&
                            property.objectReferenceInstanceIDValue!=0 && !property.objectReferenceValue)
                            throw new InvalidDataException("Broken reference "+go.name+"/"+property.propertyPath);
                }
                if (go.TryGetComponent<MeshCollider>(out var col) && !col.sharedMesh)
                    throw new InvalidDataException("Missing collider mesh "+go.name);
                if (!go.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                if (!go.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh ||
                    renderer.sharedMaterials.Length==0 || renderer.sharedMaterials.Any(m=>!m || !m.shader || m.shader.name=="Hidden/InternalErrorShader"))
                    throw new InvalidDataException("Missing mesh or material "+root.name+"/"+go.name);
                if (!AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(Root)) continue;
                if (renderer.sharedMaterials.Length!=f.sharedMesh.subMeshCount)
                    throw new InvalidDataException("Submesh mismatch "+go.name);
                foreach (var mat in renderer.sharedMaterials)
                {
                    if (!mat.enableInstancing) throw new InvalidDataException("Instancing disabled "+mat.name);
                    if (!AssetDatabase.GetAssetPath(mat).StartsWith(Root)) continue;
                    if (!mat.GetTexture("_BaseMap") || (mat.shader.name=="Universal Render Pipeline/Lit" &&
                        (!mat.GetTexture("_BumpMap") || !mat.GetTexture("_MetallicGlossMap") || !mat.GetTexture("_OcclusionMap"))))
                        throw new InvalidDataException("Missing PBR texture "+mat.name);
                }
            }
            foreach (var group in root.GetComponentsInChildren<LODGroup>(true))
            {
                var tiers=group.GetLODs();
                if (tiers.Length!=3 || tiers.Any(l=>l.renderers.Length==0 || l.renderers.Any(r=>!r) ||
                    l.renderers.Distinct().Count()!=l.renderers.Length) ||
                    tiers[0].screenRelativeTransitionHeight<=tiers[1].screenRelativeTransitionHeight ||
                    tiers[1].screenRelativeTransitionHeight<=tiers[2].screenRelativeTransitionHeight)
                    throw new InvalidDataException("Invalid LODs "+root.name);
            }
        }

        static void Audit()
        {
            foreach (var e in Available()) Check(Need<GameObject>(e.Prefab));
            foreach (var e in DirectTargets())
            {
                var go=Need<GameObject>(e.Target);
                Check(go);
                if (!Linked(go,e)) throw new InvalidDataException("Missing production link "+e.key);
                if (!e.Target.StartsWith(Props) && go.GetComponentsInChildren<Mirror.NetworkIdentity>(true).Length!=1)
                    throw new InvalidDataException("Network prefab "+go.name);
            }
            var catalogue=CoopCatalogue.Load();
            if (!catalogue || !catalogue.playerPrefab || !catalogue.backpackPrefab ||
                !catalogue.identities.Any(i=>i.prefab && i.prefab.GetComponent<WerewolfAI>()) ||
                catalogue.identities.Any(i=>!i.prefab || !i.prefab.GetComponent<Mirror.NetworkIdentity>() ||
                    AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(i.prefab))!=i.guid))
                throw new InvalidDataException("BorealCoop identity or GUID mismatch");
            int pairs=0;
            foreach (var path in Locations())
            {
                var go=Need<GameObject>(path);
                Check(go);
                var poi=go.GetComponent<WorldPoi>();
                if (poi.loot.Length==0 || poi.entrances.Length==0 || go.GetComponentInChildren<Mirror.NetworkIdentity>(true))
                    throw new InvalidDataException("POI sockets/identity "+path);
                var nodes=go.GetComponentsInChildren<Transform>();
                foreach (var t in nodes)
                {
                    if (t.name=="KitPortal")
                    {
                        var leaves=t.parent.Cast<Transform>().Where(l=>l.name=="KitLeaf" &&
                            Vector3.Distance(l.position,t.position)<1.6f).ToArray();
                        if (t.GetComponents<BoxCollider>().Length!=3 || (leaves.Length!=0 &&
                            (leaves.Length!=2 || leaves.Any(l=>!l.GetComponent<BoxCollider>() ||
                            Mathf.Abs(l.GetComponent<MeshFilter>().sharedMesh.bounds.size.x-.98f)>.001f))))
                            throw new InvalidDataException("Portal fit "+path);
                        if (leaves.Length==2) pairs++;
                    }
                    if (t.name=="KitDeck" && Mathf.Abs(t.GetComponent<MeshFilter>().sharedMesh.bounds.max.y-.32f)>.001f ||
                        t.name=="KitRoof" && Mathf.Abs(t.GetComponent<MeshFilter>().sharedMesh.bounds.size.z-3)>.001f ||
                        t.name=="KitSteps" && t.GetComponents<BoxCollider>().Length!=2)
                        throw new InvalidDataException("Modular fit "+path+"/"+t.name);
                    if (t.name=="WoodenCrate" && !t.GetComponent<Collider>()) throw new InvalidDataException(path);
                }
                if (poi.kind==WorldPoi.Kind.Base)
                    foreach (string name in new[]{"RepairBench","TrestleTable","CabinDoor"})
                        if (!nodes.Single(t=>t.name==name).GetComponent<Collider>()) throw new InvalidDataException("Device "+name);
            }
            Debug.Log($"Production checks passed: {Available().Count} variants, {DirectTargets().Count()} direct prefabs, "+
                $"{Locations().Count()} locations, {pairs} door pairs, {catalogue.identities.Length} registered identities.");
        }

        [MenuItem(Menu+"Integration Report")]
        public static void Report()
        {
            library=null;
            var all=Scan();
            var ready=Available();
            var sites=Locations().Select(Need<GameObject>).ToList();
            var linked=DirectTargets().Where(e=>Linked(Need<GameObject>(e.Target),e)).ToList();
            var meshes=sites.SelectMany(g=>g.GetComponentsInChildren<MeshFilter>()).Where(f=>f.sharedMesh)
                .Select(f=>AssetDatabase.GetAssetPath(f.sharedMesh)).ToList();
            var adapters=ready.Where(e=>e.Adapter && meshes.Any(p=>p.StartsWith(e.Folder+e.key))).ToList();
            var text=new StringBuilder();
            text.AppendLine("# Production asset inventory");
            text.AppendLine("\nSee [integration and verification](Pass101Integration.md) for usage, limitations and test evidence.\n");
            text.AppendLine($"Manifest orders excluding KEEP | {all.Select(e=>e.id).Distinct().Count()} IDs / {all.Count} variants");
            text.AppendLine("---|---");
            text.AppendLine($"Imported | {ready.Select(e=>e.id).Distinct().Count()} IDs / {ready.Count} variants");
            text.AppendLine($"New three-tier visual prefabs | {ready.Count} including {ready.Count(e=>(string)e.spec["action"]=="NEW")} NEW");
            text.AppendLine($"Existing direct prefab links | {linked.Count} including {linked.Count(e=>(string)e.spec["action"]=="UPGRADE")} UPGRADE");
            text.AppendLine($"Replaced models | {linked.Concat(adapters).Where(e=>(string)e.spec["action"]=="REPLACE").Select(e=>e.id).Distinct().Count()} REPLACE IDs in existing prefab hierarchies");
            text.AppendLine($"POI prefabs | {sites.Count} with {meshes.Count(p=>p.StartsWith(Root))} production mesh bindings across tiers");
            text.AppendLine($"LODGroups | {ready.Count+sites.Concat(linked.Select(e=>Need<GameObject>(e.Target))).Sum(g=>g.GetComponentsInChildren<LODGroup>().Length)}");
            text.AppendLine($"Materials / textures / FBX | {Directory.GetFiles(Root,"*.mat",SearchOption.AllDirectories).Length} / {Directory.GetFiles(Root,"*.png",SearchOption.AllDirectories).Length} / {Directory.GetFiles(Root,"*.fbx",SearchOption.AllDirectories).Length}");
            text.AppendLine("\n## Variants\n\nID | Action | Binding or reason for deferral\n---|---|---");
            foreach (var e in all)
            {
                string binding=e.reason ?? (!File.Exists(e.Prefab) ? "Awaiting import" :
                    linked.Any(x=>x.key==e.key) ? e.Target :
                    meshes.Any(p=>p.StartsWith(e.Folder+e.key)) ? "WorldLocations" :
                    e.Meadow ? "WorldStreamingController cover palette" :
                    e.id=="DH_RANGER_GLOVE" ? "WorldExplorer / PrototypeHands" :
                    "Visual library only");
                text.AppendLine($"{e.key} | {e.spec["action"]} | {binding}");
            }
            File.WriteAllText(ReportPath,text.ToString().Replace("\r\n","\n"));
            Debug.Log("Integration report: "+ReportPath);
        }

        public static void Integrate()
        {
            Import();
            UpdateExisting();
        }

        public static void GenerateAndVerify()
        {
            Integrate();
            WorldBuilder.Build();
            WorldBuilder.ValidateOpenWorld();
            var roots=SceneManager.GetActiveScene().GetRootGameObjects();
            var grid=roots.Select(o=>o.GetComponent<WorldGrid>()).Single(g=>g);
            var stream=grid.GetComponent<WorldStreamingController>();
            if (!grid.GetComponent<WorldExplorer>().glove || stream.cover.Length<17 ||
                stream.cover.Skip(8).Append(stream.cover[2]).Any(m=>!m || !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)))
                throw new InvalidDataException("Missing visual palette");
            foreach (var root in roots) Check(root);
            Report();
            Debug.Log("Production world validated");
        }
    }
}
