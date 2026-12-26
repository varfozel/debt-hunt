// Debt Hunt, werewolf: import settings, materials, animator, detail levels and the "Visual" prefab.
// The folder with DH_Werewolf.fbx may lie anywhere under Assets. Then: menu "Debt Hunt/Wolf/Build prefab", or in batch mode
//     -executeMethod WolfImport.BuildBatch
// It can be run again at any time: files keep their ids, and numbers changed by hand in the materials stay.
// On purpose this is no AssetPostprocessor: adding one makes Unity import every model and texture of the project again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

public static class WolfImport
{
    public const string ModelName = "DH_Werewolf", PrefabName = "DH_Werewolf_Visual";
    static readonly HashSet<string> Loops = new HashSet<string> { "Alert", "BackOff", "DoorBash", "EatBait", "Idle", "IdleSniff", "Prowl", "Retreat", "Run", "Search", "Sleep", "Stare", "StunnedLoop", "Walk" };

    // Metres at which the detail changes, for a camera with 60 degrees and lodBias 2 (the game's "PC" quality level).
    static readonly float[] Metres = { 4.5f, 10f, 22f, 160f };
    const float LodSize = 2.6f, LodBias = 2f;

    [MenuItem("Debt Hunt/Wolf/Build prefab")]
    public static void BuildMenu() { Selection.activeObject = Build(); }

    public static void BuildBatch()
    {
        try { Build(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static string FindModel()
    {
        string p = AssetDatabase.FindAssets(ModelName + " t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x => Path.GetFileNameWithoutExtension(x) == ModelName);
        if (p == null) throw new Exception("[Wolf] " + ModelName + ".fbx is not in the project");
        return p;
    }

    public static GameObject Build(string skin = "Obsidian")
    {
        string fbx = FindModel(), dir = Path.GetDirectoryName(fbx).Replace('\\', '/');
        Textures(dir);
        Dictionary<string, Material> mats = Materials(dir, skin);
        Model(fbx, mats);
        AnimatorController ctrl = Controller(dir + "/" + ModelName + ".controller", Clips(fbx), AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        GameObject prefab = Prefab(fbx, dir + "/" + PrefabName + ".prefab", ctrl, mats);
        AssetDatabase.SaveAssets();
        Check(prefab);
        return prefab;
    }

    // ------------------------------------------------------------------ textures
    static void Textures(string dir)
    {
        foreach (string p in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
        {
            string n = Path.GetFileNameWithoutExtension(p);
            if (!(AssetImporter.GetAtPath(p) is TextureImporter t)) continue;
            bool normal = n.EndsWith("_Normal"), colour = n.EndsWith("_BaseColor") || n.StartsWith("T_Eye_"), body = n.StartsWith("T_Body_");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = colour;
            t.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;                                  // alpha holds data everywhere (slope, smoothness, glow)
            t.mipmapEnabled = true; t.streamingMipmaps = body; t.anisoLevel = n == "T_Coat_Strand" ? 8 : body ? 4 : 2;
            t.wrapMode = n == "T_Coat_Strand" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.maxTextureSize = body ? 4096 : 2048;
            TextureImporterPlatformSettings s = t.GetPlatformTextureSettings("Standalone");
            s.overridden = true; s.maxTextureSize = t.maxTextureSize; s.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7; s.compressionQuality = 50;
            t.SetPlatformTextureSettings(s);
            if (EditorUtility.IsDirty(t) || AssetDatabase.WriteImportSettingsIfDirty(p)) t.SaveAndReimport();
        }
    }

    // ------------------------------------------------------------------ materials
    static Dictionary<string, Material> Materials(string dir, string skin)
    {
        Texture T(string n)
        {
            string p = AssetDatabase.FindAssets(n + " t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x => Path.GetFileNameWithoutExtension(x) == n);
            if (p == null) throw new Exception("[Wolf] texture missing: " + n);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        if (!AssetDatabase.IsValidFolder(dir + "/Materials")) AssetDatabase.CreateFolder(dir, "Materials");
        var all = new Dictionary<string, Material>();
        void M(string n, string shader, params (string, Texture)[] maps)
        {
            Shader s = Shader.Find(shader);
            if (s == null) throw new Exception("[Wolf] shader missing: " + shader);
            string p = dir + "/Materials/" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(s) { name = n }; AssetDatabase.CreateAsset(m, p); }
            else if (m.shader != s) m.shader = s;
            foreach ((string k, Texture t) in maps) m.SetTexture(k, t);
            all[n] = m; EditorUtility.SetDirty(m);
        }
        (string, Texture)[] coat = { ("_StrandMap", T("T_Coat_Strand")), ("_FlowMap", T("T_Coat_Flow")), ("_LockMap", T("T_Coat_Lock")), ("_ShadeMap", T("T_Coat_Shade")) };
        M("M_Wolf_Body", "DebtHunt/Wolf/Skin", ("_BaseMap", T("T_Body_" + skin + "_BaseColor")), ("_BumpMap", T("T_Body_Normal")), ("_MaskMap", T("T_Body_MaskMap")));
        M("M_Wolf_FurCore", "DebtHunt/Wolf/Fur", coat); M("M_Wolf_FurFringe", "DebtHunt/Wolf/Fur Fringe", coat);
        M("M_Wolf_LocksCore", "DebtHunt/Wolf/Fur", coat); M("M_Wolf_LocksFringe", "DebtHunt/Wolf/Fur Fringe", coat);
        M("M_Wolf_Eye", "DebtHunt/Wolf/Eye", ("_IrisMap", T("T_Eye_Amber"))); M("M_Wolf_EyeGlow", "DebtHunt/Wolf/Eye Glow", ("_IrisMap", T("T_Eye_Amber")));
        foreach (string n in new[] { "M_Wolf_LocksCore", "M_Wolf_LocksFringe" }) { all[n].SetFloat("_Locks", 1); all[n].EnableKeyword("_LOCKS"); }
        all["M_Wolf_LocksFringe"].renderQueue = all["M_Wolf_FurFringe"].shader.renderQueue + 1;      // guard hair lies over the coat
        AssetDatabase.SaveAssets();
        return all;
    }

    // ------------------------------------------------------------------ model and clips
    static void Model(string fbx, Dictionary<string, Material> mats)
    {
        var m = (ModelImporter)AssetImporter.GetAtPath(fbx);
        m.globalScale = 1; m.useFileScale = true; m.bakeAxisConversion = false; m.preserveHierarchy = true; m.sortHierarchyByName = false;
        m.importVisibility = false; m.importCameras = false; m.importLights = false; m.importConstraints = false; m.importAnimatedCustomProperties = false;
        m.importBlendShapes = true; m.importBlendShapeNormals = ModelImporterNormals.None;
        m.meshCompression = ModelImporterMeshCompression.Off; m.isReadable = false; m.addCollider = false; m.keepQuads = false; m.weldVertices = true; m.indexFormat = ModelImporterIndexFormat.Auto;
        m.optimizeMeshPolygons = false;                                     // the order of the triangles is the order of the hair layers
        m.optimizeMeshVertices = true; m.swapUVChannels = false; m.generateSecondaryUV = false;
        m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk;
        m.skinWeights = ModelImporterSkinWeights.Standard;
        m.animationType = ModelImporterAnimationType.Generic; m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; m.optimizeGameObjects = false;
        m.importAnimation = true; m.resampleCurves = true; m.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        m.animationRotationError = .08f; m.animationPositionError = .08f;           // more, and planted paws begin to swim
        m.animationScaleError = .5f; m.removeConstantScaleCurves = true;
        m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; m.materialLocation = ModelImporterMaterialLocation.InPrefab;
        foreach (KeyValuePair<string, Material> k in mats) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), k.Key), k.Value);
        m.SaveAndReimport();
        var list = new List<ModelImporterClipAnimation>();
        foreach (ModelImporterClipAnimation c in m.defaultClipAnimations)
        {
            c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1); c.loopTime = Loops.Contains(c.name); c.loopPose = false;
            c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true; c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;       // baked into the pose
            list.Add(c);
        }
        m.clipAnimations = list.ToArray(); m.SaveAndReimport();
    }

    public static Dictionary<string, AnimationClip> Clips(string fbx) =>
        AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);

    // ------------------------------------------------------------------ animator
    // States, fades, offsets and playback speeds follow clips/STATES.md. Parameters written by WerewolfAI: Speed (m/s, smoothed), IsChasing, IsStunned, IsDead,
    // AttackTrigger (0.26 s before the bite lands, and at every blow on a door), Mood (1 alert, 2 search, 3 asleep, 4 breaking a door, 5 at the bait,
    // 6 retreat after a bite, 7 howl, 8 stalking, 9 stepping back from the light, else 0). HitTrigger (shot, axe).
    static AnimatorController Controller(string path, Dictionary<string, AnimationClip> clips, GameObject model)
    {
        AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path) ?? AnimatorController.CreateAnimatorControllerAtPath(path);
        while (c.parameters.Length > 0) c.RemoveParameter(0);
        while (c.layers.Length > 1) c.RemoveLayer(1);
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        foreach (AnimatorStateTransition t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
        foreach (UnityEngine.Object old in AssetDatabase.LoadAllAssetsAtPath(path).Where(x => x is BlendTree || x is AvatarMask).ToArray()) UnityEngine.Object.DestroyImmediate(old, true);
        c.AddParameter("Speed", AnimatorControllerParameterType.Float); c.AddParameter("Mood", AnimatorControllerParameterType.Int);
        foreach (string n in new[] { "IsChasing", "IsStunned", "IsDead" }) c.AddParameter(n, AnimatorControllerParameterType.Bool);
        c.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger); c.AddParameter("HitTrigger", AnimatorControllerParameterType.Trigger);

        AnimationClip K(string n) => clips.TryGetValue(n, out AnimationClip a) ? a : throw new Exception("[Wolf] clip missing in the FBX: " + n);
        var st = new Dictionary<string, AnimatorState>(); int row = 0;
        AnimatorState S(string n, float speed = 1)
        {
            AnimatorState s = sm.AddState(n, new Vector3(320 + 260 * (row % 3), 40 + 70 * (row / 3))); row++; s.motion = K(n); s.speed = speed; s.writeDefaultValues = true; st[n] = s; return s;
        }
        AnimatorState Tree(string n, params (string clip, float at, float rate)[] kids)
        {
            AnimatorState s = c.CreateBlendTreeInController(n, out BlendTree bt, 0); bt.blendType = BlendTreeType.Simple1D; bt.blendParameter = "Speed"; bt.useAutomaticThresholds = false;
            foreach ((string clip, float at, float rate) in kids) bt.AddChild(K(clip), at);
            ChildMotion[] ch = bt.children; for (int i = 0; i < ch.Length; i++) { ch[i].threshold = kids[i].at; ch[i].timeScale = kids[i].rate; } bt.children = ch; s.writeDefaultValues = true; st[n] = s; return s;
        }
        // Playback speed = speed over the ground / speed of the clip, so the paws do not slide; walking on two legs and galloping on four mix over one metre per second only.
        S("Idle"); S("IdleSniff");
        Tree("Move", ("Idle", 0, 1), ("Walk", 1f, .56f), ("Walk", 1.8f, 1), ("Walk", 2.6f, 1.44f), ("Prowl", 3.4f, .74f), ("Prowl", 4.6f, 1), ("Prowl", 6.2f, 1.35f), ("Run", 7.2f, .87f), ("Run", 8.3f, 1), ("Run", 9.6f, 1.16f));
        Tree("Retreat", ("Retreat", 5.5f, 1), ("Retreat", 7f, 1.27f), ("Run", 7.8f, .94f), ("Run", 8.3f, 1), ("Run", 9.6f, 1.16f));
        S("Alert"); S("Search"); S("EatBait"); S("DoorBash"); S("Howl"); S("Sleep", .7f); S("WakeUp", 1.4f);
        S("Stare"); AnimatorState off = S("BackOff", 1 / 2.2f); off.speedParameterActive = true; off.speedParameter = "Speed";          // the paws step at 2.2 m/s
        S("AttackSwipe", 1.15f); S("AttackLunge"); S("StunnedLoop"); S("StunRecover"); S("Death");
        S("TurnLeft90"); S("TurnRight90");                                  // no way in: for CrossFade from code that turns the body meanwhile
        sm.defaultState = st["Idle"];

        void Set(AnimatorStateTransition t, float blend, float exit, float offset) { t.hasFixedDuration = true; t.duration = blend; t.hasExitTime = exit >= 0; if (exit >= 0) t.exitTime = exit; t.offset = offset; t.canTransitionToSelf = false; }
        AnimatorStateTransition To(string a, string b, float blend, float exit = -1, float offset = 0) { AnimatorStateTransition t = st[a].AddTransition(st[b]); Set(t, blend, exit, offset); return t; }
        AnimatorStateTransition Any(string b, float blend, float offset = 0) { AnimatorStateTransition t = sm.AddAnyStateTransition(st[b]); Set(t, blend, -1, offset); return t; }
        AnimatorConditionMode If = AnimatorConditionMode.If, Not = AnimatorConditionMode.IfNot, More = AnimatorConditionMode.Greater, Less = AnimatorConditionMode.Less, Is = AnimatorConditionMode.Equals, IsNot = AnimatorConditionMode.NotEqual;
        // back to standing or walking, whichever fits
        void Go(string a, float blend, float exit, Action<AnimatorStateTransition> when = null)
        {
            AnimatorStateTransition m = To(a, "Move", blend, exit); m.AddCondition(More, .15f, "Speed"); when?.Invoke(m); AnimatorStateTransition i = To(a, "Idle", blend, exit); i.AddCondition(Less, .151f, "Speed"); when?.Invoke(i);
        }

        // 1. death, light in the eyes, blows on a door: from everywhere
        Any("Death", .08f).AddCondition(If, 0, "IsDead"); To("Death", "Idle", 0).AddCondition(Not, 0, "IsDead");
        AnimatorStateTransition x = Any("StunnedLoop", .10f); x.AddCondition(If, 0, "IsStunned"); x.AddCondition(Not, 0, "IsDead");
        To("StunnedLoop", "StunRecover", .08f).AddCondition(Not, 0, "IsStunned"); To("StunRecover", "Move", .20f).AddCondition(More, 1.5f, "Speed"); Go("StunRecover", .15f, .85f);
        x = Any("DoorBash", .05f, .03f);          // the trigger comes 0.5 s before the bang, the claws strike 0.55 s into the clip
        x.AddCondition(If, 0, "AttackTrigger"); x.AddCondition(Is, 4, "Mood"); x.AddCondition(Not, 0, "IsDead"); x.canTransitionToSelf = true;

        // 2. bites. The trigger comes 0.26 s before the hit: both clips are entered so that the claws arrive then
        foreach (string a in new[] { "Move", "Alert", "Idle", "IdleSniff", "Search", "EatBait", "Howl", "WakeUp", "StunRecover", "Stare", "BackOff" })
        {
            x = To(a, "AttackLunge", .08f, -1, .145f); x.AddCondition(If, 0, "AttackTrigger"); x.AddCondition(More, 4f, "Speed"); x.AddCondition(IsNot, 4, "Mood");
            x = To(a, "AttackSwipe", .05f); x.AddCondition(If, 0, "AttackTrigger"); x.AddCondition(Less, 4.001f, "Speed"); x.AddCondition(IsNot, 4, "Mood");
        }
        foreach (string a in new[] { "AttackSwipe", "AttackLunge" }) { To(a, "Retreat", .18f, .60f).AddCondition(Is, 6, "Mood"); To(a, "Howl", .25f, .75f, .07f).AddCondition(Is, 7, "Mood"); Go(a, .15f, .85f); }

        // 3. moods. Search, door and bait are set while he still walks there: the clip only starts when he stands
        string[] free = { "Move", "Idle", "IdleSniff" };
        foreach (string a in free)
        {
            x = To(a, "Retreat", .20f); x.AddCondition(Is, 6, "Mood"); x.AddCondition(More, .5f, "Speed");
            To(a, "Alert", .10f).AddCondition(Is, 1, "Mood"); To(a, "Howl", .25f).AddCondition(Is, 7, "Mood"); To(a, "Sleep", .8f).AddCondition(Is, 3, "Mood");
            foreach ((string s, int mood, float blend) in new[] { ("Search", 2, .25f), ("EatBait", 5, .35f) }) { x = To(a, s, blend); x.AddCondition(Is, mood, "Mood"); x.AddCondition(Less, .5f, "Speed"); }
            x = To(a, "Stare", .30f); x.AddCondition(Is, 8, "Mood"); x.AddCondition(Less, .5f, "Speed"); To(a, "BackOff", .25f).AddCondition(Is, 9, "Mood");
        }
        To("DoorBash", "Idle", .25f, .97f);          // one blow for one trigger, then he stands until the next
        // stalking: he stands and stares (8), or steps back from the light (9)
        foreach (string a in new[] { "Stare", "BackOff" }) { To(a, "Alert", .12f).AddCondition(Is, 1, "Mood"); Go(a, .20f, -1, t => { t.AddCondition(IsNot, 8, "Mood"); t.AddCondition(IsNot, 9, "Mood"); }); }
        To("Stare", "BackOff", .25f).AddCondition(Is, 9, "Mood"); To("Stare", "Move", .25f).AddCondition(More, .7f, "Speed"); To("BackOff", "Stare", .30f).AddCondition(Is, 8, "Mood");
        Go("Retreat", .20f, -1, t => t.AddCondition(IsNot, 6, "Mood")); Go("Alert", .15f, -1, t => t.AddCondition(IsNot, 1, "Mood"));
        To("Howl", "Alert", .25f).AddCondition(Is, 1, "Mood"); Go("Howl", .25f, -1, t => t.AddCondition(IsNot, 7, "Mood"));          // never by time: the mood lasts longer than the clip, he would howl twice
        foreach ((string s, int mood, float blend) in new[] { ("Search", 2, .20f), ("EatBait", 5, .30f), ("DoorBash", 4, .20f) })
        {
            if (s != "DoorBash") To(s, "Alert", .20f).AddCondition(Is, 1, "Mood"); To(s, "Move", blend).AddCondition(More, .7f, "Speed"); Go(s, blend, -1, t => t.AddCondition(IsNot, mood, "Mood"));
        }
        To("Sleep", "Howl", .3f).AddCondition(Is, 7, "Mood"); To("Sleep", "WakeUp", .10f).AddCondition(IsNot, 3, "Mood");
        To("WakeUp", "Move", .25f, .5f).AddCondition(More, 1.5f, "Speed"); Go("WakeUp", .15f, .95f);

        // 4. standing and walking
        foreach (string a in new[] { "Idle", "IdleSniff" }) To(a, "Move", .2f).AddCondition(More, .3f, "Speed");
        To("Move", "Idle", .3f).AddCondition(Less, .1f, "Speed"); To("IdleSniff", "Idle", .3f).AddCondition(IsNot, 0, "Mood"); To("IdleSniff", "Idle", .3f, .97f);
        x = To("Idle", "IdleSniff", .3f, 2f); x.AddCondition(Is, 0, "Mood"); x.AddCondition(Less, .1f, "Speed");
        foreach (string a in new[] { "TurnLeft90", "TurnRight90" }) { To(a, "Alert", .12f).AddCondition(Is, 1, "Mood"); To(a, "Stare", .20f, .90f).AddCondition(Is, 8, "Mood"); To(a, "Move", .15f).AddCondition(More, 1.5f, "Speed"); To(a, "Idle", .15f, .95f); }

        // 5. a second layer for shots: spine, neck, head and arms jerk, the legs run on
        var mask = new AvatarMask { name = "Upper body" }; mask.AddTransformPath(model.transform, true);
        for (int i = 0; i < mask.transformCount; i++) mask.SetTransformActive(i, mask.GetTransformPath(i).Contains("Spine_01"));
        AssetDatabase.AddObjectToAsset(mask, c); c.AddLayer("Hit"); AnimatorControllerLayer[] ls = c.layers; ls[1].avatarMask = mask; ls[1].defaultWeight = .8f; ls[1].blendingMode = AnimatorLayerBlendingMode.Override; c.layers = ls;
        AnimatorStateMachine up = c.layers[1].stateMachine; AnimatorState none = up.AddState("None"), hit = up.AddState("HitReact"); up.defaultState = none; hit.motion = K("HitReact"); none.writeDefaultValues = hit.writeDefaultValues = true;
        AnimatorStateTransition h = up.AddAnyStateTransition(hit); Set(h, .04f, -1, 0); h.canTransitionToSelf = true; h.AddCondition(If, 0, "HitTrigger"); h = hit.AddTransition(none); Set(h, .15f, .65f, 0);
        EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
        return c;
    }

    // ------------------------------------------------------------------ prefab
    static GameObject Prefab(string fbx, string path, AnimatorController ctrl, Dictionary<string, Material> mats)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); go.name = PrefabName;
        try
        {
            foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(g);
            Dictionary<string, SkinnedMeshRenderer> r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(x => x.name);
            Transform[] bones = go.GetComponentsInChildren<Transform>(true); Transform B(string n) => bones.FirstOrDefault(x => x.name == n) ?? throw new Exception("[Wolf] bone missing: " + n);
            var an = go.GetComponent<Animator>(); if (an == null) an = go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms; an.updateMode = AnimatorUpdateMode.Normal;
            if (an.avatar == null) an.avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();

            // the coat itself casts no shadow, two light stand-ins do: the skin of LOD2 and the two layers of LOD3
            SkinnedMeshRenderer Shade(string n, string src)
            {
                SkinnedMeshRenderer a = r[src]; var o = new GameObject(n); o.transform.SetParent(a.transform.parent, false); var s = o.AddComponent<SkinnedMeshRenderer>();
                s.sharedMesh = a.sharedMesh; s.bones = a.bones; s.rootBone = a.rootBone; s.sharedMaterials = a.sharedMaterials; s.shadowCastingMode = ShadowCastingMode.ShadowsOnly; s.receiveShadows = false; return s;
            }
            SkinnedMeshRenderer[] shade = { Shade("Shadow_Body", "Body_LOD2"), Shade("Shadow_Fur", "Fur_LOD3") };
            foreach (SkinnedMeshRenderer s in r.Values.Concat(shade))
            {
                bool last = s.name.EndsWith("_LOD3"); if (!shade.Contains(s)) { s.shadowCastingMode = last ? ShadowCastingMode.On : ShadowCastingMode.Off; s.receiveShadows = true; }
                s.updateWhenOffscreen = false; s.skinnedMotionVectors = false; s.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; s.quality = SkinQuality.Bone4; s.lightProbeUsage = LightProbeUsage.BlendProbes; s.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                Transform rb = s.rootBone != null ? s.rootBone : s.transform; Vector3 k = rb.lossyScale; s.localBounds = new Bounds(rb.InverseTransformPoint(go.transform.TransformPoint(new Vector3(0, 1.1f, .1f))), new Vector3(4.2f / k.x, 4.2f / k.y, 4.2f / k.z));     // room for every clip
            }
            if (r.TryGetValue("EyeGlow", out SkinnedMeshRenderer glow)) { glow.shadowCastingMode = ShadowCastingMode.Off; glow.receiveShadows = false; }

            var lod = go.AddComponent<LODGroup>(); var set = new LOD[4]; string[] parts = { "Body", "Fur", "Locks" };
            for (int i = 0; i < 4; i++)
            {
                List<Renderer> q = parts.Select(p => p + "_LOD" + i).Where(r.ContainsKey).Select(n => (Renderer)r[n]).ToList(); q.Add(r["Eyes"]); q.Add(r["EyeGlow"]); if (i < 3) q.AddRange(shade);
                float h = LodBias * LodSize / (2f * Metres[i] * Mathf.Tan(30f * Mathf.Deg2Rad)); set[i] = new LOD(Mathf.Min(h, .99f - i * .01f), q.ToArray()) { fadeTransitionWidth = .1f };
            }
            lod.SetLODs(set); lod.size = LodSize; lod.localReferencePoint = new Vector3(0, 1.15f, 0); lod.fadeMode = LODFadeMode.CrossFade; lod.animateCrossFading = true;

            if (go.GetComponent<WolfLids>() == null) go.AddComponent<WolfLids>();          // the light of the eyes goes out behind closed lids

            // fixed points for lights, sounds and hits
            void Anchor(string n, string bone, Vector3 at) { var o = new GameObject(n).transform; o.SetParent(B(bone), false); o.position = at; o.rotation = go.transform.rotation; }
            Anchor("Anchor_Eye_L", "Eye_L", B("Eye_L").position + go.transform.forward * .04f); Anchor("Anchor_Eye_R", "Eye_R", B("Eye_R").position + go.transform.forward * .04f);
            Anchor("Anchor_Mouth", "Jaw", Vector3.Lerp(B("Jaw").position, B("Tongue_03").position, .8f)); Anchor("Anchor_Chest", "Spine_03", B("Spine_03").position);
            Anchor("Anchor_Claws_L", "Hand_L", B("Middle_02_L").position); Anchor("Anchor_Claws_R", "Hand_R", B("Middle_02_R").position);
            return PrefabUtility.SaveAsPrefabAsset(go, path);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    // ------------------------------------------------------------------ the other coats: same body, other colours
    [Serializable] class CoatValue { public string n = ""; public float[] c = new float[0]; public float v = 0; }
    [Serializable] class CoatData { public string name = "", eye = ""; public CoatValue[] fur = new CoatValue[0], eyes = new CoatValue[0]; }
    [Serializable] class CoatList { public CoatData[] skins = new CoatData[0]; }

    static string Folder() => Path.GetDirectoryName(FindModel()).Replace('\\', '/');

    // Closed core, soft fringe and guard hair are one coat and need the same numbers. Turn them in M_Wolf_FurCore, then take this menu.
    [MenuItem("Debt Hunt/Wolf/Give the coat of FurCore to fringe and guard hair")]
    public static void SameCoat()
    {
        Material Get(string n) => AssetDatabase.LoadAssetAtPath<Material>(Folder() + "/Materials/M_Wolf_" + n + ".mat") ?? throw new Exception("[Wolf] material missing: " + n);
        Material from = Get("FurCore"), body = Get("Body");
        foreach (string n in new[] { "FurFringe", "LocksCore", "LocksFringe" })
        {
            Material m = Get(n); float locks = m.GetFloat("_Locks"); int queue = m.renderQueue; bool own = queue != m.shader.renderQueue;
            m.CopyPropertiesFromMaterial(from); m.SetFloat("_Locks", locks); if (locks > .5f) m.EnableKeyword("_LOCKS"); else m.DisableKeyword("_LOCKS"); m.renderQueue = own ? queue : -1; EditorUtility.SetDirty(m);
        }
        foreach (string k in new[] { "_Bright", "_Knee", "_Wrap" }) body.SetFloat(k, from.GetFloat(k));          // the painted hair on the skin follows in the strength of light; its edge light is weaker on purpose
        EditorUtility.SetDirty(body); AssetDatabase.SaveAssets(); Debug.Log("[Wolf] fringe and guard hair have the numbers of M_Wolf_FurCore now");
    }
    [MenuItem("Debt Hunt/Wolf/Build the other coats")]
    public static void Coats()
    {
        string dir = Folder(), json = AssetDatabase.FindAssets("WolfSkins t:TextAsset").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(x => x.EndsWith("WolfSkins.json"));
        if (json == null) throw new Exception("[Wolf] WolfSkins.json is missing");
        var basis = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "/" + PrefabName + ".prefab"); if (basis == null) throw new Exception("[Wolf] build the prefab first");
        Textures(dir);
        foreach (CoatData k in JsonUtility.FromJson<CoatList>(File.ReadAllText(json)).skins.Where(x => x.name != "Obsidian"))
        {
            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Textures/" + n + ".png") ?? throw new Exception("[Wolf] texture missing: " + n);
            string folder = dir + "/Materials/" + k.name; if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(dir + "/Materials", k.name);
            var mine = new Dictionary<string, Material>();
            foreach (string n in new[] { "M_Wolf_Body", "M_Wolf_FurCore", "M_Wolf_FurFringe", "M_Wolf_LocksCore", "M_Wolf_LocksFringe", "M_Wolf_Eye", "M_Wolf_EyeGlow" })
            {
                var from = AssetDatabase.LoadAssetAtPath<Material>(dir + "/Materials/" + n + ".mat"); string p = folder + "/" + n + "_" + k.name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null) { m = new Material(from) { name = n + "_" + k.name }; AssetDatabase.CreateAsset(m, p); } else { m.shader = from.shader; m.CopyPropertiesFromMaterial(from); }
                if (n == "M_Wolf_Body") m.SetTexture("_BaseMap", T("T_Body_" + k.name + "_BaseColor"));
                if (n.StartsWith("M_Wolf_Eye")) m.SetTexture("_IrisMap", T("T_Eye_" + k.eye));
                foreach (CoatValue v in n.StartsWith("M_Wolf_Eye") ? k.eyes : n == "M_Wolf_Body" ? new CoatValue[0] : k.fur)
                {
                    if (!m.HasProperty(v.n)) throw new Exception("[Wolf] no such property: " + v.n);
                    if (v.c.Length == 3) m.SetColor(v.n, new Color(v.c[0], v.c[1], v.c[2], 1)); else m.SetFloat(v.n, v.v);
                }
                EditorUtility.SetDirty(m); mine[from.name] = m;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(basis);
            try
            {
                foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(x => x != null && mine.ContainsKey(x.name) ? mine[x.name] : x).ToArray();
                PrefabUtility.SaveAsPrefabAsset(go, dir + "/" + PrefabName + "_" + k.name + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            Debug.Log("[Wolf] coat " + k.name + ": " + mine.Count + " materials, prefab variant " + PrefabName + "_" + k.name);
        }
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ into the game
    [MenuItem("Debt Hunt/Wolf/Put into Werewolf.prefab")]
    public static void PutInGameMenu() { PutInGame(); }

    public static void PutInGameBatch()
    {
        try { Build(); PutInGame(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    // Swaps the child "Visual" of the game's werewolf for the new one. Everything in that prefab which pointed at the old body, its transform or its animator points at the new one afterwards.
    // Collider, agent, sounds, smoke and scripts are not touched. The red lamp before the old eyes goes with the old body: the new eyes glow by themselves.
    public static void PutInGame(string path = "Assets/Prefabs/Werewolf.prefab")
    {
        var visual = AssetDatabase.LoadAssetAtPath<GameObject>(Path.GetDirectoryName(FindModel()).Replace('\\', '/') + "/" + PrefabName + ".prefab"); if (visual == null) throw new Exception("[Wolf] build the prefab first");
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform old = root.transform.Find("Visual"); if (old == null) old = root.transform.Find("VisualRoot"); if (old == null) throw new Exception("[Wolf] " + path + " has no child Visual");
            var v = (GameObject)PrefabUtility.InstantiatePrefab(visual, root.transform); v.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); v.transform.localScale = Vector3.one; v.transform.SetSiblingIndex(old.GetSiblingIndex());
            foreach (Transform t in v.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = old.gameObject.layer;
            var swap = new Dictionary<UnityEngine.Object, UnityEngine.Object> { [old.gameObject] = v, [old] = v.transform }; if (old.GetComponentInChildren<Animator>(true) is Animator a) swap[a] = v.GetComponent<Animator>();
            var said = new List<string>();
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c.transform.IsChildOf(old) || c.transform.IsChildOf(v.transform)) continue;
                var so = new SerializedObject(c); SerializedProperty q = so.GetIterator();
                while (q.Next(true)) if (q.propertyType == SerializedPropertyType.ObjectReference && q.objectReferenceValue != null && swap.TryGetValue(q.objectReferenceValue, out UnityEngine.Object n)) { q.objectReferenceValue = n; said.Add(c.GetType().Name + "." + q.propertyPath); }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (MonoBehaviour b in root.GetComponents<MonoBehaviour>())          // at 8 m/s the clip that looks back over his shoulder is never seen, its paws step at 5.5
            {
                if (b == null) continue; var so = new SerializedObject(b); SerializedProperty q = so.FindProperty("retreatSpeed"); if (q == null || Mathf.Abs(q.floatValue - 8) > .01f) continue; q.floatValue = 6; so.ApplyModifiedPropertiesWithoutUndo(); said.Add("retreatSpeed 8 -> 6");
            }
            UnityEngine.Object.DestroyImmediate(old.gameObject); v.name = "Visual"; PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved); if (!saved) throw new Exception("[Wolf] could not save " + path);
            Debug.Log("[Wolf] " + path + " wears the new body; changed: " + string.Join(", ", said));
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ------------------------------------------------------------------ the engine's own numbers
    public static void Check(GameObject prefab)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); var bad = new List<string>(); var log = new System.Text.StringBuilder("[Wolf] numbers from the engine\n");
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); Transform[] all = go.GetComponentsInChildren<Transform>(true); Vector3 P(string n) => all.First(x => x.name == n).position;
            foreach (Transform t in all) if ((t.lossyScale - Vector3.one).magnitude > .001f) { bad.Add("scale " + t.lossyScale.ToString("F4") + " on " + t.name); break; }
            foreach (SkinnedMeshRenderer s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh m = s.sharedMesh; var b = new Mesh(); s.BakeMesh(b, true); Vector3 lo = Vector3.one * 99, hi = -lo; foreach (Vector3 p in b.vertices) { Vector3 q = s.transform.TransformPoint(p); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); } if (b.vertexCount == 0) { bad.Add("no points came back for " + s.name); continue; }
                long tris = 0; for (int i = 0; i < m.subMeshCount; i++) tris += m.GetIndexCount(i) / 3;
                log.AppendLine($"  {s.name,-12} {tris,7} triangles in {m.subMeshCount} parts, {m.vertexCount,6} points, {m.blendShapeCount} face shapes, {s.bones.Length} bones, x {lo.x:F2}..{hi.x:F2} y {lo.y:F3}..{hi.y:F3} z {lo.z:F2}..{hi.z:F2}, {string.Join(", ", s.sharedMaterials.Select(x => x ? x.name : "NONE"))}");
                if (s.sharedMaterials.Any(x => x == null) || s.sharedMaterials.Length != m.subMeshCount) bad.Add("materials of " + s.name);
                if ((s.name.StartsWith("Fur_") || s.name.StartsWith("Locks_")) && m.subMeshCount != 2) bad.Add(s.name + " must have two parts (core and fringe)");
                if (s.name == "Body_LOD0" || s.name == "Fur_LOD0")          // measured in the pose the skin is bound in; Unity stands the model in the first frame of the first clip
                {
                    float a = float.MaxValue, z = float.MinValue; foreach (Vector3 p in m.vertices) { a = Mathf.Min(a, p.y); z = Mathf.Max(z, p.y); } log.AppendLine($"    bound pose: {a:F3} to {z:F3} m");
                    if (Mathf.Abs(a) > .02f) bad.Add("feet at " + a.ToString("F3")); if (s.name == "Fur_LOD0" && Mathf.Abs(z - 2.35f) > .08f) bad.Add("height with the mane " + z.ToString("F3"));
                }
                UnityEngine.Object.DestroyImmediate(b);
            }
            if (P("Head").z < P("Pelvis").z + .2f) bad.Add("does not face +Z"); if (P("Hand_L").x > 0) bad.Add("left and right are swapped");
            log.AppendLine($"  head at {P("Head"):F3}, eyes {P("Eye_L"):F3} {P("Eye_R"):F3}, bones {all.Count(x => go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.bones.Contains(x)))}");
            foreach (KeyValuePair<string, AnimationClip> c in Clips(FindModel()).OrderBy(x => x.Key))
            {
                EditorCurveBinding[] k = AnimationUtility.GetCurveBindings(c.Value); log.AppendLine($"  clip {c.Key,-12} {c.Value.length,6:F3} s {(c.Value.isLooping ? "loop" : "once")} {k.Length} curves");
                if (k.Any(x => x.propertyName.StartsWith("blendShape."))) bad.Add("face shapes are keyed in " + c.Key); if (c.Value.isLooping != Loops.Contains(c.Key)) bad.Add("loop flag of " + c.Key); if (Mathf.Abs(c.Value.frameRate - 30) > .01f) bad.Add("frame rate of " + c.Key);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
        Debug.Log(log.ToString()); if (bad.Count > 0) throw new Exception("[Wolf] wrong after the import: " + string.Join("; ", bad.Distinct())); Debug.Log("[Wolf] prefab is ready: " + AssetDatabase.GetAssetPath(prefab));
    }
}
