using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DebtHunt.Art;
using DebtHunt.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.EditorTools
{
    // The part of the picture that lives in assets only the editor should write: the ground of the built world, the terrain
    // settings of the scene and the materials that get wet. It can run as often as one likes and says what it changed. In batch mode:
    //   Unity.exe -batchmode -projectPath <project> -logFile <log> -executeMethod DebtHunt.EditorTools.PicturePass.Run
    // Exit code: 0 everything is in place, 1 something is missing, the log says what.
    public static class PicturePass
    {
        const string Scene="Assets/Scenes/DebtHuntWorld.unity",Palette="Assets/Art/VisualPrototype/Canopy/",Look="Assets/Campaign/Look/";
        const string Lit="Universal Render Pipeline/Lit",Wet="DebtHunt/Weathered";
        // Where the things of the world keep their materials. The figures, the hands and the wolf stay as they are.
        static readonly string[] outdoors={"Assets/Art/Production/","Assets/Art/ProceduralProps/","Assets/Art/WorldLocations/","Assets/Art/VisualPrototype/"};
        static int bad,changed;

        // With -nographics no shader counts as supported, only what the compiler said can be judged there.
        static bool Runs(Shader shader) => shader && (shader.isSupported || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null);
        static void Say(string text) => Debug.Log("[picture] "+text);
        static void Bad(string text) { bad++; Debug.LogError("[picture] "+text); }

        public static void Run()
        {
            int code=1;
            try { code=Apply(true)==0 ? 0 : 1; }
            catch(Exception e) { Debug.LogError("[picture] "+e); }
            if(Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Debt Hunt/Campaign/Picture: apply")]
        static void FromMenu()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Apply(true);
        }

        // The way back, should the shader for wet things cause trouble: the same materials with the shader of the pipeline.
        [MenuItem("Debt Hunt/Campaign/Picture: props without weather")]
        static void Dry()
        {
            changed=0;
            Dress(Wet,Lit);
            AssetDatabase.SaveAssets();
            Say($"{changed} materials use {Lit} again");
        }

        // Returns how many things are missing. Another batch method may call it as one of its steps.
        public static int Apply(bool wet)
        {
            bad=changed=0;
            Shaders();
            Files();
            World();
            if(wet) Dress(Lit,Wet);
            AssetDatabase.SaveAssets();
            Say($"done, {changed} changes, {bad} problems");
            return bad;
        }

        static void Shaders()
        {
            foreach(var name in new[]{"ForestGround","Weathered","MovingNeedles","Litter","Overcast"})
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(Palette+name+".shader");
                if(!shader) { Bad("shader is missing: "+name); continue; }
                foreach(var m in ShaderUtil.GetShaderMessages(shader))
                    if(m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) Say($"{name}, line {m.line}: {m.message}");
                if(ShaderUtil.ShaderHasError(shader)) Bad(name+" does not compile");
                else if(!Runs(shader)) Bad(name+" does not run on this graphics card");
            }
        }

        static void Files()
        {
            var look=AssetDatabase.LoadAssetAtPath<CampaignLook>(Look+"Resources/CampaignLook.asset");
            if(!look) Bad("CampaignLook.asset cannot be loaded, the game takes the numbers of the code");
            else if(!look.splash || look.splash.shader.name!="DebtHunt/Rain") Bad("the splashes have no material or not the shader of the rain");
            else if(look.night.density<=0 || look.day.power<=0) Bad("CampaignLook.asset is empty");
            var ground=AssetDatabase.LoadAssetAtPath<Material>(Palette+"ForestTerrain.mat");
            if(!ground || ground.shader.name!="DebtHunt/Forest Ground") Bad("ForestTerrain.mat does not use the shader of the forest ground");
            else foreach(var p in new[]{"_Moss","_MossNormal","_MossMask","_Meadow","_MeadowNormal","_MeadowMask","_Breakup"})
                if(!ground.GetTexture(p)) Bad("ForestTerrain.mat has no picture in "+p);
            var cover=AssetDatabase.LoadAssetAtPath<Material>(Palette+"Meadow.mat");
            if(!cover || !cover.HasProperty("_Breakup") || !cover.GetTexture("_Breakup")) Bad("Meadow.mat has no picture in _Breakup, all plants have one colour");

            int high=Array.IndexOf(QualitySettings.names,"PC");
            var pipeline=(high<0 ? null : QualitySettings.GetRenderPipelineAssetAt(high)) as UniversalRenderPipelineAsset;
            if(!pipeline) { Bad("the quality level PC has no pipeline"); return; }
            using var data=new SerializedObject(pipeline);
            float Number(string name)
            {
                var p=data.FindProperty(name);
                return p==null ? -1 : p.propertyType==SerializedPropertyType.Float ? p.floatValue : p.intValue;
            }
            Say($"pipeline {pipeline.name}: shadows {pipeline.shadowDistance:0} m, sun map {Number("m_MainLightShadowmapResolution")}, lamp map {Number("m_AdditionalLightsShadowmapResolution")}, "+
                $"soft {Number("m_SoftShadowQuality")}, grading {pipeline.colorGradingMode}, profile {(pipeline.volumeProfile ? pipeline.volumeProfile.name : "none")}");
            if(pipeline.shadowDistance<100 || Number("m_AdditionalLightsShadowmapResolution")<4096) Bad("PC_RPAsset.asset is not the one of the picture");
            if(!pipeline.volumeProfile || pipeline.volumeProfile.components.Count==0 || pipeline.volumeProfile.components.Any(c=>!c)) Bad("the colour profile of the pipeline is empty");
            if(PlayerSettings.colorSpace!=ColorSpace.Linear) Bad("the colour space is not linear");
        }

        // The four layers of the built world are copies. They keep their place and their names, only the pictures in them change.
        static void World()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(scene.path!=Scene)
            {
                if(!File.Exists(Scene)) { Bad("missing "+Scene); return; }
                scene=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            }
            var grid=UnityEngine.Object.FindFirstObjectByType<WorldGrid>(FindObjectsInactive.Include);
            if(!grid || grid.chunks==null || grid.chunks.Length==0) { Bad("the scene has no world"); return; }
            var layers=WorldBuilder.Layers(grid.chunkSize);
            foreach(var l in layers)
                if(!l.diffuseTexture || !l.normalMapTexture || !l.maskMapTexture) Bad("ground layer "+l.name+" has no picture, normals or mask");
            Say("ground layers: "+string.Join(", ",layers.Select(l=>$"{l.name} {l.tileSize.x:0.00} m")));

            var ground=AssetDatabase.LoadAssetAtPath<Material>(Palette+"ForestTerrain.mat");
            int before=changed;
            foreach(var c in grid.chunks)
            {
                var t=c ? c.surface : null;
                if(!t || !t.terrainData) { Bad("a tile of the world has no terrain"); continue; }
                if(!t.terrainData.terrainLayers.SequenceEqual(layers)) Bad(c.Id+" has other layers than the palette, the names decide how a step sounds");
                bool other=false;
                if(ground && t.materialTemplate!=ground) { t.materialTemplate=ground; other=true; }
                // The far picture of a terrain knows neither moss nor wet ground.
                if(t.basemapDistance<2000) { t.basemapDistance=2000; other=true; }
                if(!t.drawInstanced) { t.drawInstanced=true; other=true; }
                if(!other) continue;
                EditorUtility.SetDirty(t);
                changed++;
            }
            Pines();
            var sky=AssetDatabase.LoadAssetAtPath<Material>(Palette+"Haze.mat");
            if(sky && RenderSettings.skybox!=sky) { RenderSettings.skybox=sky; changed++; }
            if(!RenderSettings.sun) Bad("the scene has no sun");
            else if(RenderSettings.sun.shadows!=LightShadows.Soft) { RenderSettings.sun.shadows=LightShadows.Soft; changed++; }
            if(changed==before) return;
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) Bad("the scene could not be saved");
            else Say($"{changed-before} settings of the scene changed");
        }

        // Firs and pines shared one drawn branch. The three tints stay paired: 0 to 2 are the firs, 3 to 5 the same ones for pines.
        static void Pines()
        {
            var trees=UnityEngine.Object.FindFirstObjectByType<WorldStreamingController>(FindObjectsInactive.Include);
            if(!trees || trees.models==null) { Bad("the scene has no trees"); return; }
            int pines=0,dressed=0;
            foreach(var m in trees.models)
            {
                if(m.tiers==null || m.tiers.Length==0 || m.materials==null ||
                    !Path.GetFileName(AssetDatabase.GetAssetPath(m.tiers[0])).StartsWith("Pine")) continue;
                pines++;
                for(int i=0;i<m.materials.Length;i++)
                    for(int k=0;k<3;k++)
                    {
                        if(!m.materials[i] || m.materials[i].name!="Needles"+k) continue;
                        var own=AssetDatabase.LoadAssetAtPath<Material>(Palette+"Needles"+(k+3)+".mat");
                        if(!own) { Bad("missing Needles"+(k+3)+".mat"); continue; }
                        m.materials[i]=own;
                        dressed++;
                        break;
                    }
            }
            if(dressed==0) return;
            EditorUtility.SetDirty(trees);
            changed+=dressed;
            Say($"{dressed} of {pines} pines have needles of their own now");
        }

        // Everything the world is built of, from one shader to the other. All numbers, pictures and keywords stay.
        static void Dress(string from,string to)
        {
            var shader=Shader.Find(to);
            if(!Runs(shader) || ShaderUtil.ShaderHasError(shader)) { Bad("cannot find or run "+to+", the materials stay as they are"); return; }
            var names=new List<string>();
            foreach(var path in AssetDatabase.GetDependencies(Scene,true))
            {
                if(!path.EndsWith(".mat") || !outdoors.Any(path.StartsWith)) continue;
                var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m || !m.shader || m.shader.name!=from) continue;
                // The other shader has neither of these two ways to work. Nothing in the world uses them today.
                if(to==Wet && (m.IsKeywordEnabled("_SPECULAR_SETUP") || m.IsKeywordEnabled("_PARALLAXMAP"))) { Say("stays dry: "+path); continue; }
                int queue=m.rawRenderQueue;
                var words=m.shaderKeywords;
                m.shader=shader;
                m.shaderKeywords=words;
                if(m.rawRenderQueue!=queue) m.renderQueue=queue;
                EditorUtility.SetDirty(m);
                names.Add(m.name);
                changed++;
            }
            if(names.Count>0) Say($"{names.Count} materials from {from} to {to}: {string.Join(", ",names)}");
        }
    }
}
