// Pictures of the werewolf out of the engine, without a window.
//   -executeMethod WolfProof.Run -wolfShots "E:/path/a.json;E:/path/b.json" -wolfOut E:/path/folder      (WolfProof.BuildAndRun makes the prefab first, with -wolfInGame also the swap in Werewolf.prefab)
//   With -force-d3d11 -force-driver-type-warp the processor draws and the graphics card stays free.
// shots.json: { "width":1280, "height":720, "scene":"", "spot":[x,y,z,yaw], "shots":[ { "file":"day_close", "light":"day|night|torch", "clip":"Idle", "time":0.5, "yaw":20, "metres":2.2, "eye":1.6, "look":1.7, "fov":60, "lod":-1 } ] }
// yaw 0 looks him in the face, 90 at his left side. With "scene" the pictures are taken in that scene with its own light ("torch" adds the player's lamp, "day" and "night" change nothing there).
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class WolfProof
{
    [Serializable] class Shot { public string file = "shot", light = "day", clip = "Idle"; public float time, yaw, metres = 4, eye = 1.6f, look = 1.4f, side, fov = 60; public int lod = -1; }
    [Serializable] class Plan { public int width = 1280, height = 720; public string scene = ""; public float[] spot = { 0, 0, 0, 0 }; public Shot[] shots = new Shot[0]; }

    static string Arg(string k) { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    public static void Run() { Go(false); }
    public static void BuildAndRun() { Go(true); }          // import, prefab and pictures in one session

    static void Go(bool build)
    {
        try
        {
            if (Arg("-force-driver-type-warp") != null || Environment.GetCommandLineArgs().Contains("-force-driver-type-warp"))          // somebody plays on this PC: the card must stay alone
                if (!SystemInfo.graphicsDeviceName.Contains("Basic Render")) throw new Exception("[Wolf] asked for the software device, got " + SystemInfo.graphicsDeviceName);
            if (build) { WolfImport.Build(); if (Environment.GetCommandLineArgs().Contains("-wolfInGame")) WolfImport.PutInGame(); }
            foreach (string f in Arg("-wolfShots").Split(';')) Take(JsonUtility.FromJson<Plan>(File.ReadAllText(f)), Arg("-wolfOut"));
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static Light Lamp(string n, LightType t, Color c, float power, Vector3 turn)
    {
        var l = new GameObject(n).AddComponent<Light>(); l.type = t; l.color = c; l.intensity = power; l.shadows = LightShadows.Soft; l.transform.rotation = Quaternion.Euler(turn); l.gameObject.AddComponent<UniversalAdditionalLightData>(); return l;
    }

    static void Take(Plan plan, string folder)
    {
        Directory.CreateDirectory(folder); ShaderUtil.allowAsyncCompilation = false; Texture.streamingTextureForceLoadAll = true; bool own = string.IsNullOrEmpty(plan.scene);
        if (own) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); else EditorSceneManager.OpenScene(plan.scene, OpenSceneMode.Single);
        string fbx = WolfImport.FindModel(); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path.GetDirectoryName(fbx).Replace('\\', '/') + "/" + WolfImport.PrefabName + ".prefab");
        var wolf = (GameObject)PrefabUtility.InstantiatePrefab(prefab); var spot = new Vector3(plan.spot[0], plan.spot[1], plan.spot[2]); wolf.transform.SetPositionAndRotation(spot, Quaternion.Euler(0, plan.spot[3], 0));
        var clips = WolfImport.Clips(fbx); foreach (SkinnedMeshRenderer s in wolf.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
        LODGroup lod = wolf.GetComponent<LODGroup>(); lod.animateCrossFading = false;

        Light sun = null, moon = null;
        if (own)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Plane); g.transform.localScale = Vector3.one * 12; var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")); gm.SetColor("_BaseColor", new Color(.20f, .175f, .15f)); gm.SetFloat("_Smoothness", .08f); g.GetComponent<Renderer>().sharedMaterial = gm;
            sun = Lamp("Sun", LightType.Directional, new Color(.96f, .89f, .77f), 1.7f, new Vector3(38, 205, 0)); moon = Lamp("Moon", LightType.Directional, new Color(.55f, .68f, .95f), .16f, new Vector3(42, 150, 0));
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0165f; RenderSettings.ambientMode = AmbientMode.Custom;
            var v = new GameObject("Volume").AddComponent<Volume>(); v.isGlobal = true; v.profile = ScriptableObject.CreateInstance<VolumeProfile>(); Tonemapping tm = v.profile.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES); Bloom bl = v.profile.Add<Bloom>(true); bl.intensity.Override(.35f); bl.threshold.Override(1f);
        }
        Light torch = Lamp("Torch", LightType.Spot, new Color(.867f, .949f, 1f), 30, Vector3.zero); torch.range = 38; torch.spotAngle = 52; torch.innerSpotAngle = 22;
        var cam = new GameObject("ProofCamera").AddComponent<Camera>(); cam.nearClipPlane = .05f; cam.farClipPlane = 400; cam.allowHDR = true; UniversalAdditionalCameraData ac = cam.GetUniversalAdditionalCameraData(); ac.renderPostProcessing = true; ac.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; ac.antialiasingQuality = AntialiasingQuality.High; ac.renderShadows = true;
        var rt = new RenderTexture(plan.width, plan.height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt; var tex = new Texture2D(plan.width, plan.height, TextureFormat.RGB24, false);
        var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Debug.Log($"[Wolf] {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, pipeline {(pipe ? pipe.name : "NONE")}, msaa {(pipe ? pipe.msaaSampleCount : 0)}, hdr {(pipe && pipe.supportsHDR)}, colour space {QualitySettings.activeColorSpace}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, lodBias {QualitySettings.lodBias}, crossfade {(pipe && pipe.enableLODCrossFade)}");

        foreach (Shot s in plan.shots)
        {
            if (!clips.TryGetValue(s.clip, out AnimationClip clip)) throw new Exception("[Wolf] no clip " + s.clip);
            clip.SampleAnimation(wolf, Mathf.Min(s.time, clip.length)); wolf.transform.SetPositionAndRotation(spot, Quaternion.Euler(0, plan.spot[3], 0)); lod.ForceLOD(s.lod);
            Vector3 dir = Quaternion.Euler(0, plan.spot[3] - s.yaw, 0) * Vector3.forward, right = Vector3.Cross(Vector3.up, -dir), aim = spot + Vector3.up * s.look + right * s.side, at = spot + dir * s.metres + Vector3.up * s.eye + right * s.side;
            cam.transform.position = at; cam.transform.rotation = Quaternion.LookRotation(aim - at); cam.fieldOfView = s.fov;
            bool dark = s.light != "day"; torch.enabled = s.light == "torch"; torch.transform.position = at + right * .12f - Vector3.up * .45f; torch.transform.rotation = Quaternion.LookRotation(aim - torch.transform.position);
            if (own)
            {
                sun.enabled = !dark; moon.enabled = dark; var sh = new SphericalHarmonicsL2(); sh.AddAmbientLight(dark ? new Color(.0035f, .0045f, .0075f) : new Color(.13f, .15f, .165f)); sh.AddDirectionalLight(Vector3.up, dark ? new Color(.55f, .70f, 1f) : new Color(.70f, .82f, .92f), dark ? .008f : .30f); RenderSettings.ambientProbe = sh;
                RenderSettings.fogColor = dark ? new Color(.010f, .013f, .020f) : new Color(.49f, .60f, .64f); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = dark ? new Color(.010f, .013f, .020f) : new Color(.49f, .60f, .64f);
            }
            cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, plan.width, plan.height), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, s.file + ".png"), tex.EncodeToPNG()); Color[] px = tex.GetPixels(); Debug.Log($"[Wolf] picture {s.file}: mean {px.Average(p => p.grayscale):F3}, brightest {px.Max(p => p.grayscale):F3}");
        }
        cam.targetTexture = null;
    }
}
