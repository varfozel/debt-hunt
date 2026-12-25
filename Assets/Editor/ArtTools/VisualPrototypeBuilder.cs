using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DebtHunt.Art
{
    public enum BuildStep { BuildFullScene, RebuildVegetation, RebuildTerrain, RebuildLighting, SetupPlayer, ValidateScene }

    public static class VisualPrototypeBuilder
    {
        const string ScenePath = "Assets/Scenes/Archive/SceneForCodex.unity";
        const string Art = "Assets/Art/VisualPrototype/";
        const string TerrainPath = Art+"VisualPrototypeTerrain.asset";
        const string Player = "Assets/Prefabs/PlayerNetworked.prefab";
        const string Rig = "Prototype_LocalPlayer";
        const string World = "VisualPrototype_World";
        const string Landscape = "VisualPrototype_Terrain_100m";
        internal const string Foundation = Art+"Pass2Foundation.prefab";

        [MenuItem("Debt Hunt/Scene Builders/Build Visual Prototype")]
        public static void Build() => Run(BuildStep.BuildFullScene);

        [MenuItem("Debt Hunt/Scene Builders/Build Co-op Windows Player")]
        public static void BuildCoopPlayer()
        {
            string path;
            if (Application.isBatchMode)
            {
                path=Environment.GetEnvironmentVariable("DEBTHUNT_WINDOWS_EXE");
                if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                    !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Set DEBTHUNT_WINDOWS_EXE to the absolute output executable path.");
                var backend=PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone);
                Debug.Log($"Windows x64 backend: {backend}");
                if (backend!=ScriptingImplementation.Mono2x)
                    throw new InvalidOperationException("The diagnostic build requires Standalone Mono.");
            }
            else
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode ||
                    !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                path=EditorUtility.SaveFilePanel("Build SceneForCodex", "", "DebtHunt", "exe");
            }
            if (string.IsNullOrEmpty(path)) return;
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{ScenePath}, locationPathName=path, target=BuildTarget.StandaloneWindows64
            });
            var summary=report.summary;
            Debug.Log($"Co-op player: {summary.result} ({summary.totalErrors} errors, {summary.totalWarnings} warnings), {summary.totalTime}, {summary.outputPath}");
            if (Application.isBatchMode && (summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded || summary.totalErrors!=0))
                throw new InvalidOperationException("Windows build failed. See the build report.");
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static T Need<T>(string path) where T:UnityEngine.Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            Require(asset, "Missing asset — "+path);
            return asset;
        }

        static void Preflight(VisualPrototypeSettings config)
        {
            Require(config.terrainSize>=80 && config.terrainSize<=200,"Terrain size must be 80–200 m.");
            BorealPass.CheckCabinKit();
            EnvironmentAudioBuilder.Preflight();
            var template=Need<GameObject>(Foundation);
            Require(template.transform.Find("Props/Abandoned_Ranger_Cabin") &&
                template.transform.Find("VisualPrototype_ReviewCamera"), "Incomplete foundation prefab.");
            if(config.spawnPlayer)
            {
                var player=Need<GameObject>(Player);
                var catalogue=CoopCatalogue.Load();
                Require(catalogue && catalogue.playerPrefab==player && catalogue.backpackPrefab &&
                    catalogue.backpackPrefab.GetComponent<Mirror.NetworkIdentity>(), "Missing BorealCoop network catalogue.");
                Require(player.GetComponent<PlayerController>() && player.GetComponent<CharacterController>() &&
                    player.GetComponent<NetworkPlayerSetup>() && player.GetComponent<PlayerFlashlight>() &&
                    player.transform.Find("Visual/ThirdPersonItemSocket") &&
                    player.GetComponent<PlayerInteraction>() && player.GetComponentInChildren<PlayerCamera>(true) &&
                    player.GetComponentInChildren<AudioListener>(true) && player.transform.Find("Visual"),
                    "PlayerNetworked is missing local player components.");
            }
            for(int i=0;i<10;i++)
            {
                var name=(i<5?"Fir":"Pine")+i%5;
                var model=Need<GameObject>(Art+"Canopy/"+name+".fbx");
                for(int j=0;j<3;j++)
                    Require(model.transform.Find(name+"Tier"+j)?.GetComponent<MeshFilter>()?.sharedMesh,"Missing mesh in "+name);
            }
            for(int i=1;i<=3;i++)
                Need<GameObject>($"Assets/ZNS3D/FREE_VEGETATION_PACK/PREFABS/Rock_{i}.prefab");
            Need<Texture2D>(Art+"Canopy/Spray.png");
            Need<TerrainLayer>("Assets/Terrain/TL_ForestFloor.terrainlayer");
            foreach(var set in new[]{"ForestFloor","TrailDirt","SwampMud","MossyStone","TreeBark","WoodPlanks","RustyMetal"})
            foreach(var map in new[]{"Albedo","Normal","AO"})
                if(map!="AO" || set!="ForestFloor" && set!="TrailDirt" && set!="SwampMud")
                    Need<Texture2D>($"Assets/Art/Textures/PH_{set}_{map}.jpg");
            foreach(var shader in new[]{"DebtHunt/Overcast","DebtHunt/Forest litter","Universal Render Pipeline/Lit","Universal Render Pipeline/Terrain/Lit"})
                Require(Shader.Find(shader),"Missing shader — "+shader);
        }

        static Scene Open(bool full)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !PrefabStageUtility.GetCurrentPrefabStage(),"Finish Play Mode, compilation or Prefab Mode first.");
            var scene=SceneManager.GetActiveScene();
            Require(SceneManager.sceneCount==1 && !scene.isDirty,"Save pending changes and open only one scene before building.");
            if(scene.path==ScenePath) return scene;
            if(File.Exists(ScenePath)) return EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            Require(full,"Run Build Full Scene first.");
            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }

        static GameObject Root(Scene scene,string name) =>
            scene.GetRootGameObjects().SingleOrDefault(g=>g.name==name);

        static void ProtectContents(Transform world)
        {
            Require(world.Cast<Transform>().Count(t=>t.name=="Boreal_Generated")==1,
                "Multiple generated groups detected. Review the hierarchy before rebuilding.");
            var old=world.Find("Boreal_Generated");
            if(!old) return;
            var cover=old.GetComponentInChildren<GroundCover>(true);
            Require(cover && cover.generated!=null && cover.generated.Length>0,
                "Unregistered generated hierarchy. Build stopped to protect hand edits.");
            var known=new HashSet<Transform>(cover.generated);
            foreach(var item in old.GetComponentsInChildren<Transform>(true))
                Require(known.Contains(item),"Move the manual object outside Boreal_Generated before rebuilding — "+item.name);
        }

        public static string Run(BuildStep step)
        {
            bool full=step==BuildStep.BuildFullScene;
            var config=VisualPrototypeSettings.Get();
            Preflight(config);
            var scene=Open(full);
            var w=Root(scene,World);
            var land=Root(scene,Landscape);
            if(!full) Require(w && land && w.transform.Find("Boreal_Generated"),"Run Build Full Scene first.");
            if(w && w.transform.Find("Boreal_Generated") && (full || step==BuildStep.RebuildVegetation || step==BuildStep.RebuildTerrain))
                ProtectContents(w.transform);
            if(land)
                Require(land.GetComponent<Terrain>() && AssetDatabase.GetAssetPath(land.GetComponent<Terrain>().terrainData)==TerrainPath,
                    "Refusing to overwrite an unrelated terrain.");
            Require(!scene.GetRootGameObjects().Any(g=>g.GetComponentsInChildren<Terrain>(true).Any(t=>t.gameObject!=land)),
                "Unexpected additional Terrain.");
            var player=Root(scene,Rig);
            if(player) Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(player)==Player,
                "A manual object already uses the prototype player name.");
            Require(!scene.GetRootGameObjects().Any(g=>g!=player && g.GetComponentInChildren<PlayerController>(true)),
                "An additional player is present. Move it outside the demo scene before building.");
            if(step==BuildStep.ValidateScene) return Validate(scene,w.transform,land.GetComponent<Terrain>());
            if(!w)
            {
                w=UnityEngine.Object.Instantiate(Need<GameObject>(Foundation));
                w.name=World;
            }
            var world=w.transform;
            if(full)
            {
                foreach(Transform group in Need<GameObject>(Foundation).transform)
                {
                    var existing=world.Find(group.name);
                    if(!existing) UnityEngine.Object.Instantiate(group,world,false).name=group.name;
                    else foreach(Transform item in group)
                        if(!existing.Find(item.name)) UnityEngine.Object.Instantiate(item,existing,false).name=item.name;
                }
            }
            if(!land)
            {
                var td=AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath);
                if(!td)
                {
                    td=new TerrainData();
                    AssetDatabase.CreateAsset(td,TerrainPath);
                }
                land=Terrain.CreateTerrainGameObject(td);
                land.name=Landscape;
            }
            var terrain=land.GetComponent<Terrain>();
            if(!full && step!=BuildStep.RebuildTerrain && step!=BuildStep.SetupPlayer && step!=BuildStep.RebuildLighting)
                Require(Mathf.Approximately(terrain.terrainData.size.x,config.terrainSize),"Rebuild Terrain first to apply the new size.");
            if(step!=BuildStep.SetupPlayer) BorealPass.Generate(world,terrain,config,step);
            if(full || step==BuildStep.SetupPlayer || step==BuildStep.RebuildTerrain)
                Setup(world,terrain,player,config);
            if(string.IsNullOrEmpty(scene.path))
                Require(!File.Exists(ScenePath),"Scene already exists.");
            EnvironmentAudioBuilder.Bind(world);
            Undo.FlushUndoRecordObjects();
            EditorSceneManager.MarkSceneDirty(scene);
            Validate(scene,world,terrain,false);
            Require(EditorSceneManager.SaveScene(scene,ScenePath),"Scene save failed.");
            return Validate(scene,world,terrain);
        }

        static void Setup(Transform world,Terrain terrain,GameObject player,VisualPrototypeSettings config)
        {
            var review=world.Find("VisualPrototype_ReviewCamera");
            var session=GetOrAdd<PrototypeLocalSession>(world.gameObject);
            session.player=null;
            var source=review.GetComponent<Camera>();
            source.enabled=!config.spawnPlayer;
            review.GetComponent<AudioListener>().enabled=!config.spawnPlayer;
            terrain.GetComponent<TerrainCollider>().enabled=config.generateColliders || config.spawnPlayer;
            if(!config.spawnPlayer)
            {
                if(player)
                {
                    player.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                }
                return;
            }
            if(!player) player=(GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(Player));
            player.name=Rig;
            session.player=player.GetComponent<PlayerController>();
            session.sleeve=Need<Material>("Assets/Art/ProceduralProps/Canvas.mat");
            session.leather=Need<Material>("Assets/Art/ProceduralProps/ShadowWood.mat");
            session.trim=Need<Material>("Assets/Art/ProceduralProps/Brass.mat");
            session.terrain=terrain;
            session.predator=Need<GameObject>("Assets/Prefabs/Werewolf.prefab").GetComponent<WerewolfAI>();
            session.rainMaterial=Need<Material>("Assets/Materials/VFX/Mat_Particle_SmokeSoft.mat");
            session.weatherSeed=config.generationSeed;
            Require(session.predator && session.predator.GetComponent<UnityEngine.AI.NavMeshAgent>() &&
                world.Find("Lighting/Warm_Sun") && player.GetComponent<PlayerHealth>(), "Missing survival dependencies.");
            PrototypeLocalSession.Pickup Pickup(string name,float x,float z) => new PrototypeLocalSession.Pickup
            {
                prefab=Need<GameObject>("Assets/Prefabs/Loot/"+name+".prefab").GetComponent<LootItem>(),
                point=new Vector2(x,z)
            };
            PrototypeLocalSession.Pickup Roadside(string name,float z,float offset) =>
                Pickup(name,BorealPass.Road(z)+offset,z);
            session.pickups=new[]{
                Roadside("Loot_CopperCoil",-35,.25f), Roadside("ForestMushroom",-31,-1),
                Roadside("Loot_OldTools",-26,.9f), Roadside("ForestMushroom",-23,1),
                Roadside("Loot_MilitaryCase",-18,-.65f), Roadside("Loot_ScrapMetal",-11,1),
                Roadside("Loot_SwampArtifact",-5,-.7f), Pickup("Loot_GoldBar",3,.6f),
                Pickup("Medkit",8,4.85f), Pickup("Flare",11,6.5f),
                Roadside("Loot_MilitaryCase",10,1), Roadside("Loot_GoldBar",23,-.9f)
            };
            Require(player.GetComponent<PlayerInventory>() && session.pickups.All(p=>p.prefab && p.prefab.GetComponent<Collider>()),
                "Missing inventory, loot or pickup collider.");
            Require(session.pickups.All(p=>p.prefab.GetComponent<Mirror.NetworkIdentity>()) &&
                session.pickups.Sum(p=>p.prefab.CanBeSold ? p.prefab.Value*(p.prefab.Value>=300 ? 2 : 1) : 0)>=2500,
                "Co-op needs network loot and enough value for a full team.");
            var registry=CoopCatalogue.Load();
            var entries=registry.identities;
            Require(entries.All(e=>e.prefab && e.prefab.GetComponent<Mirror.NetworkIdentity>() &&
                    AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.prefab))==e.guid) &&
                entries.Select(e=>e.guid).Distinct().Count()==entries.Length &&
                session.pickups.Select(p=>p.prefab.gameObject)
                    .Concat(new[]{registry.playerPrefab,registry.backpackPrefab,session.predator.gameObject})
                    .All(prefab=>entries.Any(e=>e.prefab==prefab)), "Invalid co-op spawn catalogue.");
            var room=world.Find("Boreal_Generated/Ranger quarters");
            Require(room && room.Find("RepairBench") && room.Find("TrestleTable"),"Missing trading stations.");
            player.SetActive(true);
            var visual=player.transform.Find("Visual").gameObject;
            visual.SetActive(false);
            var camera=player.GetComponentInChildren<Camera>(true);
            var listener=camera.GetComponent<AudioListener>();
            camera.enabled=listener.enabled=true;
            camera.fieldOfView=source.fieldOfView;
            camera.nearClipPlane=source.nearClipPlane;
            camera.farClipPlane=source.farClipPlane;
            camera.allowHDR=source.allowHDR;
            var urp=camera.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing=true;
            // Wind-driven cover has no motion vector pass. Keep the spatial resolve.
            urp.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality=AntialiasingQuality.High;
            // Absolute local overrides keep rebuilds independent of previous head bob settings.
            using (var view=new SerializedObject(camera.GetComponent<PlayerCamera>()))
            {
                view.FindProperty("walkBobAmplitudeY").floatValue=.026f;
                view.FindProperty("walkBobAmplitudeX").floatValue=.014f;
                view.FindProperty("sprintBobAmplitudeY").floatValue=.046f;
                view.FindProperty("sprintBobAmplitudeX").floatValue=.025f;
                view.FindProperty("crouchBobAmplitudeY").floatValue=.013f;
                view.ApplyModifiedPropertiesWithoutUndo();
            }
            var spawn=new Vector3(-5,0,-38)*(terrain.terrainData.size.x/100);
            spawn.y=terrain.SampleHeight(spawn)+terrain.transform.position.y+.08f;
            player.transform.SetPositionAndRotation(spawn,Quaternion.Euler(0,review.eulerAngles.y,0));
            foreach(var part in new UnityEngine.Object[]{player,player.transform,visual,camera,listener,urp})
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }

        static T GetOrAdd<T>(GameObject g) where T:Component => g.TryGetComponent<T>(out var c) ? c : g.AddComponent<T>();

        internal static void Solids(Transform world,Terrain terrain,VisualPrototypeSettings settings)
        {
            var root=world.Find("Boreal_Generated");
            var cabin=world.Find("Props/Abandoned_Ranger_Cabin");
            var floor=GetOrAdd<BoxCollider>(cabin.Find("Floor_Visual").gameObject);
            floor.center=new Vector3(0,-2,0);
            floor.size=new Vector3(1,5,1);
            var porch=root.Find("Joinery").gameObject.AddComponent<BoxCollider>();
            porch.center=new Vector3(0,.025f,3.68f);
            porch.size=new Vector3(3.55f,.15f,2.04f);
            foreach(Transform beam in porch.transform)
                if(beam.localScale.y>2 && beam.localPosition.z>4) beam.gameObject.AddComponent<BoxCollider>();
            foreach(var rocks in new[]{world.Find("Environment"),root.Find("Outcrops")})
                foreach(Transform rock in rocks)
                    if(rock.GetComponent<MeshFilter>() && (rock.name.StartsWith("MossyRock_") || rock.name.StartsWith("Rock_")))
                        GetOrAdd<MeshCollider>(rock.gameObject).sharedMesh=rock.GetComponent<MeshFilter>().sharedMesh;
            foreach(Transform prop in world.Find("Props"))
            {
                if(!prop.name.StartsWith("FallenLog_") && prop.name!="WeatheredCrate" && prop.name!="RustyBarrel") continue;
                foreach(var mesh in prop.GetComponentsInChildren<MeshFilter>())
                    if(mesh.name!="Moss") GetOrAdd<MeshCollider>(mesh.gameObject).sharedMesh=mesh.sharedMesh;
            }
            foreach(var group in new[]{root,world.Find("Environment"),world.Find("Props")})
            foreach(var col in group.GetComponentsInChildren<Collider>(true))
            {
                if(group!=root)
                {
                    var top=col.transform;
                    while(top.parent && top.parent!=group) top=top.parent;
                    if(!Need<GameObject>(Foundation).transform.Find(group.name+"/"+top.name)) continue;
                }
                col.enabled=settings.generateColliders && !col.isTrigger;
                if(PrefabUtility.IsPartOfPrefabInstance(col)) PrefabUtility.RecordPrefabInstancePropertyModifications(col);
            }
            var session=world.GetComponent<PrototypeLocalSession>();
            terrain.GetComponent<TerrainCollider>().enabled=settings.generateColliders || (session && session.player);
        }

        static string Validate(Scene scene,Transform world,Terrain terrain,bool log=true)
        {
            var roots=scene.GetRootGameObjects();
            T[] All<T>() where T:Component => roots.SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
            Require(All<Camera>().Count(c=>c.isActiveAndEnabled)==1 && All<AudioListener>().Count(a=>a.isActiveAndEnabled)==1,
                "Expected one active camera and one AudioListener.");
            var managers=All<DebtHunt.Sound.AudioManager>();
            Require(managers.Length==1 && All<DebtHunt.Sound.AudioZone>().Length==1 &&
                managers[0].cabin && managers[0].mixer && managers[0].listener && managers[0].listener.isActiveAndEnabled &&
                All<DebtHunt.Sound.FootstepController>().Length==1 && All<DebtHunt.Sound.AmbienceController>().Length==1 &&
                All<DebtHunt.Sound.SpatialAudioEmitter>().Length==3,"Invalid environment audio setup.");
            var players=All<PlayerController>();
            Require(players.Length<=1,"Duplicate players.");
            var local=players.SingleOrDefault(p=>p.isActiveAndEnabled);
            if(local)
                Require(world.GetComponent<PrototypeLocalSession>() && world.GetComponent<PrototypeLocalSession>().player==local &&
                    local.GetComponent<CharacterController>().enabled && local.GetComponentInChildren<PlayerCamera>().isActiveAndEnabled &&
                    local.GetComponentInChildren<Camera>().isActiveAndEnabled && terrain.GetComponent<TerrainCollider>().enabled,
                    "Invalid player rig or missing terrain collision.");
            Require(All<Light>().Count(l=>l.type==LightType.Directional && l.isActiveAndEnabled)==1,"Check sun count.");
            var field=All<GroundCover>().Single();
            Require(field.terrain==terrain && field.material && field.patches.Length==8 &&
                field.patches.All(p=>p.mesh && p.placements!=null),"Missing ground cover assets.");
            var root=world.Find("Boreal_Generated");
            Require(root && root.Find("Conifers") && root.Find("Outer forest") && root.Find("Joinery"), "Incomplete generated groups.");
            var conifers=root.Find("Conifers");
            var floor=world.Find("Props/Abandoned_Ranger_Cabin/Floor_Visual");
            Require(floor && floor.GetComponent<Collider>() && root.Find("Joinery").GetComponent<Collider>() &&
                conifers.Cast<Transform>().All(t=>t.GetComponent<CapsuleCollider>()),"Missing floor, porch or trunk collider.");
            Require(terrain.terrainData.terrainLayers.Length==4 &&
                terrain.terrainData.terrainLayers.All(l=>l && l.diffuseTexture && l.normalMapTexture),
                "Incomplete terrain materials.");
            Require(conifers.childCount==conifers.GetComponentsInChildren<LODGroup>(true).Count(g=>g.lodCount==3),
                "Invalid tree LOD groups.");
            foreach(var c in All<Component>())
            {
                Require(c,"Missing script in scene.");
                if(c is Renderer r) Require(r.sharedMaterials.All(m=>m && m.shader && m.shader.isSupported),"Missing material on "+r.name);
                if(c is MeshFilter mf) Require(mf.sharedMesh,"Missing mesh on "+mf.name);
                using var so=new SerializedObject(c);
                var it=so.GetIterator();
                while(it.NextVisible(true))
                    if(it.propertyType==SerializedPropertyType.ObjectReference && !it.objectReferenceValue && it.objectReferenceInstanceIDValue!=0)
                        throw new InvalidOperationException("Missing reference on "+c.name+"."+it.propertyPath);
            }
            string summary=$"SceneForCodex • {conifers.childCount} trees • {root.Find("Outer forest").childCount} distant • "+
                $"{field.patches.Sum(p=>p.placements.Length)} ground placements • {All<Transform>().Length} objects • "+
                $"{All<Collider>().Count(c=>c.enabled && c.gameObject.activeInHierarchy)} active colliders • "+(local?"FPS":"review");
            if(log) Debug.Log(summary);
            return summary;
        }
    }
}
