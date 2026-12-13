using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BasePrototypeBuilder
{
    private const string RootObjectName = "Base_Prototype";
    private const string MaterialsFolder = "Assets/Materials/BasePrototype";

    public static readonly Vector3 BaseWorldPosition = new Vector3(0f, 5.0f, -132f);
    public static readonly Quaternion BaseWorldRotation = Quaternion.Euler(0f, 180f, 0f); // Gate faces NORTH (+Z) into the forest

    private const float BaseSize = 25f;
    private const float HalfSize = BaseSize * 0.5f;
    private const float FenceInset = 0.25f;
    private const float FenceLine = HalfSize - FenceInset; // 12.25m

    private struct Palette
    {
        public Material Floor;
        public Material ShelterWall;
        public Material ShelterRoof;
        public Material ShelterFloor;
        public Material FencePost;
        public Material FencePowered;
        public Material FenceUnpowered;
        public Material GeneratorBody;
        public Material GeneratorOn;
        public Material GeneratorOff;
        public Material Canister;
        public Material DarkMetal;
        public Material TerminalBody;
        public Material TerminalScreen;
        public Material LootZone;
        public Material LootPad;
        public Material LampFixture;
        public Material ChimneyStone;
        public Material WindowAmberLit;
        public Material WindowAmberDim;
        public Material WindowUnlit;
    }

    [MenuItem("DebtHunt/Build Base Prototype")]
    public static void BuildBasePrototype()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Base Prototype");
        int undoGroup = Undo.GetCurrentGroup();

        Palette palette = LoadOrCreatePalette();

        RemoveExistingBaseRoot();

        GameObject root = new GameObject(RootObjectName);
        Undo.RegisterCreatedObjectUndo(root, "Create Base Prototype Root");
        root.transform.SetPositionAndRotation(BaseWorldPosition, BaseWorldRotation);

        BuildGround(root.transform, palette);

        List<ElectricFence> fences = BuildPerimeterFence(root.transform, palette);
        List<Light> baseLights = new List<Light>();
        List<PoweredWindow> baseWindows = new List<PoweredWindow>();

        BuildShelter(root.transform, palette, baseLights, baseWindows);
        BuildYardLightPoles(root.transform, palette, baseLights);

        BaseGenerator generator = BuildGenerator(root.transform, palette, fences, baseLights, baseWindows);
        BuildBaseProps(root.transform, palette);
        BuildTestCanisters(root.transform, palette);
        BuildTerminal(root.transform, palette);
        BuildLootDropZone(root.transform, palette);
        BuildSpawnPoints(root.transform);

        bool attachedToPlayer = EnsurePlayerHasFuelCarrier();

        // Sync initial OFF visual/collider state in Edit Mode
        generator.ApplyPowerState();
        EditorUtility.SetDirty(generator);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        string playerNote = attachedToPlayer
            ? "Компонент FuelCarrier автоматично перевірено/додано на гравця у сцені."
            : "Гравець із PlayerInteraction не знайдений у сцені — додайте компонент FuelCarrier на об'єкт гравця вручну.";

        Debug.Log(
            $"[BasePrototypeBuilder] Побудовано greybox-базу 25×25 м: {fences.Count} секцій електропаркану, " +
            $"{baseLights.Count} ламп, генератор, термінал, зону здачі луту, 2 каністри та 4 точки спавну. {playerNote}",
            root);
    }

    private static void RemoveExistingBaseRoot()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject[] rootObjects = activeScene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            if (rootObjects[i].name == RootObjectName)
                Undo.DestroyObjectImmediate(rootObjects[i]);
        }
    }

    private static void BuildGround(Transform parent, Palette palette)
    {
        // Top sits at local Y = +0.02 (world Y = 5.02) cleanly above the Y=5.0m Terrain plateau without z-fighting
        GameObject ground = CreatePrimitive(
            PrimitiveType.Cube,
            "Ground_25x25",
            parent,
            new Vector3(0f, -0.23f, 0f),
            new Vector3(BaseSize, 0.5f, BaseSize),
            palette.Floor,
            keepCollider: true);

        ground.isStatic = true;
    }

    private static List<ElectricFence> BuildPerimeterFence(Transform parent, Palette palette)
    {
        Transform fenceRoot = CreateEmpty("PerimeterFence", parent);
        Transform postsRoot = CreateEmpty("FencePosts", fenceRoot);
        List<ElectricFence> fences = new List<ElectricFence>();

        // Corner & side posts every ~5m
        float[] sidePostCoords = { -FenceLine, -7.25f, -2.25f, 2.25f, 7.25f, FenceLine };

        // North & South posts
        for (int i = 0; i < sidePostCoords.Length; i++)
        {
            float x = sidePostCoords[i];
            CreateFencePost($"Post_North_{i + 1}", postsRoot, new Vector3(x, 0f, FenceLine), 3.2f, palette.FencePost);

            bool isGatePillar = Mathf.Approximately(Mathf.Abs(x), 2.25f);
            float southHeight = isGatePillar ? 3.8f : 3.2f;
            CreateFencePost($"Post_South_{i + 1}", postsRoot, new Vector3(x, 0f, -FenceLine), southHeight, palette.FencePost);
        }

        // East & West intermediate posts (skip corners already placed)
        float[] intermediateZ = { -7.25f, -2.25f, 2.25f, 7.25f };
        for (int i = 0; i < intermediateZ.Length; i++)
        {
            float z = intermediateZ[i];
            CreateFencePost($"Post_West_{i + 1}", postsRoot, new Vector3(-FenceLine, 0f, z), 3.2f, palette.FencePost);
            CreateFencePost($"Post_East_{i + 1}", postsRoot, new Vector3(FenceLine, 0f, z), 3.2f, palette.FencePost);
        }

        // Gate header beam on South entrance
        CreatePrimitive(
            PrimitiveType.Cube,
            "Gate_HeaderBeam",
            postsRoot,
            new Vector3(0f, 3.65f, -FenceLine),
            new Vector3(4.9f, 0.3f, 0.35f),
            palette.FencePost,
            keepCollider: true);

        // Low solid perimeter curbs (everywhere except the South entrance gate)
        CreatePrimitive(PrimitiveType.Cube, "Curb_North", postsRoot, new Vector3(0f, 0.15f, FenceLine), new Vector3(FenceLine * 2f, 0.3f, 0.3f), palette.FencePost, true);
        CreatePrimitive(PrimitiveType.Cube, "Curb_West", postsRoot, new Vector3(-FenceLine, 0.15f, 0f), new Vector3(0.3f, 0.3f, FenceLine * 2f), palette.FencePost, true);
        CreatePrimitive(PrimitiveType.Cube, "Curb_East", postsRoot, new Vector3(FenceLine, 0.15f, 0f), new Vector3(0.3f, 0.3f, FenceLine * 2f), palette.FencePost, true);
        CreatePrimitive(PrimitiveType.Cube, "Curb_South_Left", postsRoot, new Vector3(-7.25f, 0.15f, -FenceLine), new Vector3(10f, 0.3f, 0.3f), palette.FencePost, true);
        CreatePrimitive(PrimitiveType.Cube, "Curb_South_Right", postsRoot, new Vector3(7.25f, 0.15f, -FenceLine), new Vector3(10f, 0.3f, 0.3f), palette.FencePost, true);

        // Electric fence segments (wired to BaseGenerator)
        float fullSideLength = FenceLine * 2f - 0.3f;
        fences.Add(CreateElectricFenceSegment("ElectricFence_North", fenceRoot, new Vector3(0f, 0f, FenceLine), 0f, fullSideLength, palette));
        fences.Add(CreateElectricFenceSegment("ElectricFence_West", fenceRoot, new Vector3(-FenceLine, 0f, 0f), 90f, fullSideLength, palette));
        fences.Add(CreateElectricFenceSegment("ElectricFence_East", fenceRoot, new Vector3(FenceLine, 0f, 0f), 90f, fullSideLength, palette));
        fences.Add(CreateElectricFenceSegment("ElectricFence_South_Left", fenceRoot, new Vector3(-7.25f, 0f, -FenceLine), 0f, 9.7f, palette));
        fences.Add(CreateElectricFenceSegment("ElectricFence_South_Right", fenceRoot, new Vector3(7.25f, 0f, -FenceLine), 0f, 9.7f, palette));
        fences.Add(CreateElectricFenceSegment("ElectricFence_South_Gate", fenceRoot, new Vector3(0f, 0f, -FenceLine), 0f, 4.2f, palette));

        return fences;
    }

    private static void CreateFencePost(string name, Transform parent, Vector3 basePos, float height, Material material)
    {
        CreatePrimitive(
            PrimitiveType.Cube,
            name,
            parent,
            new Vector3(basePos.x, height * 0.5f, basePos.z),
            new Vector3(0.3f, height, 0.3f),
            material,
            keepCollider: true);
    }

    private static ElectricFence CreateElectricFenceSegment(
        string name,
        Transform parent,
        Vector3 position,
        float yRotationDegrees,
        float length,
        Palette palette)
    {
        GameObject segmentObj = new GameObject(name);
        segmentObj.transform.SetParent(parent, false);
        segmentObj.transform.localPosition = position;
        segmentObj.transform.localRotation = Quaternion.Euler(0f, yRotationDegrees, 0f);

        BoxCollider barrierCollider = segmentObj.AddComponent<BoxCollider>();
        barrierCollider.center = new Vector3(0f, 1.6f, 0f);
        barrierCollider.size = new Vector3(length, 2.8f, 0.25f);

        float[] wireHeights = { 0.7f, 1.35f, 2.0f, 2.65f };
        Renderer[] wireRenderers = new Renderer[wireHeights.Length];

        for (int i = 0; i < wireHeights.Length; i++)
        {
            GameObject wire = CreatePrimitive(
                PrimitiveType.Cube,
                $"Wire_{i + 1}",
                segmentObj.transform,
                new Vector3(0f, wireHeights[i], 0f),
                new Vector3(length, 0.08f, 0.08f),
                palette.FenceUnpowered,
                keepCollider: false);

            wireRenderers[i] = wire.GetComponent<Renderer>();
        }

        // Electric sparks ParticleSystem along the wires (activated when BaseGenerator runs)
        ParticleSystem sparkPs = CreateFenceSparkParticles(segmentObj.transform, length);

        AudioSource crackleSrc = null;
        AudioClip crackleClip = null;
        if (name.Contains("South_Gate") || name.Contains("North"))
        {
            crackleSrc = segmentObj.AddComponent<AudioSource>();
            crackleSrc.playOnAwake = false;
            crackleSrc.loop = true;
            crackleSrc.spatialBlend = 1f;
            crackleSrc.minDistance = 2.5f;
            crackleSrc.maxDistance = 16f;
            crackleSrc.volume = 0.28f;
            crackleSrc.rolloffMode = AudioRolloffMode.Linear;
            crackleClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Fence_Crackle.wav");
        }

        ElectricFence fence = segmentObj.AddComponent<ElectricFence>();

        SerializedObject so = new SerializedObject(fence);
        so.FindProperty("barrierCollider").objectReferenceValue = barrierCollider;

        SerializedProperty renderersProp = so.FindProperty("barrierRenderers");
        renderersProp.arraySize = wireRenderers.Length;
        for (int i = 0; i < wireRenderers.Length; i++)
            renderersProp.GetArrayElementAtIndex(i).objectReferenceValue = wireRenderers[i];

        so.FindProperty("poweredMaterial").objectReferenceValue = palette.FencePowered;
        so.FindProperty("unpoweredMaterial").objectReferenceValue = palette.FenceUnpowered;
        so.FindProperty("sparkParticles").objectReferenceValue = sparkPs;
        if (crackleSrc != null)
            so.FindProperty("crackleAudioSource").objectReferenceValue = crackleSrc;
        if (crackleClip != null)
            so.FindProperty("crackleClip").objectReferenceValue = crackleClip;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(fence);

        return fence;
    }

    private static ParticleSystem CreateFenceSparkParticles(Transform parent, float length)
    {
        GameObject vfxObj = new GameObject("ElectricSparks");
        vfxObj.transform.SetParent(parent, false);
        vfxObj.transform.localPosition = new Vector3(0f, 1.65f, 0f);

        ParticleSystem ps = vfxObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 2.0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.35f, 0.88f, 1.0f, 1f),
            new Color(0.82f, 0.96f, 1.0f, 1f));
        main.gravityModifier = 0.65f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;

        var emission = ps.emission;
        emission.enabled = false;
        emission.rateOverTime = Mathf.Clamp(length * 1.4f, 6f, 22f);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Mathf.Max(1f, length - 0.5f), 1.9f, 0.12f);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.55f, 0.94f, 1f), 0f), new GradientColorKey(new Color(0.15f, 0.55f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = grad;

        ParticleSystemRenderer psRend = vfxObj.GetComponent<ParticleSystemRenderer>();
        if (psRend != null)
        {
            psRend.sharedMaterial = StylizedTextureUtility.GetOrCreateParticleMaterial(
                "Mat_Particle_ElectricSpark",
                new Color(0.45f, 0.92f, 1.0f, 1f),
                additive: true);
            psRend.renderMode = ParticleSystemRenderMode.Billboard;
        }

        return ps;
    }

    private static void BuildShelter(Transform parent, Palette palette, List<Light> baseLights, List<PoweredWindow> baseWindows)
    {
        Transform shelterRoot = CreateEmpty("Shelter", parent);

        // Shelter footprint: X in [-5, +5] (10m), Z in [1.5, 8.5] (7m), wall height 3.6m
        const float wallHeight = 3.6f;
        const float wallThickness = 0.3f;
        Color warmAmber = new Color(1.0f, 0.549f, 0.165f); // #FF8C2A warm amber horror beacon

        // Visual interior floor plate (non-colliding, rests cleanly on Ground_25x25)
        CreatePrimitive(
            PrimitiveType.Cube,
            "Shelter_FloorTrim",
            shelterRoot,
            new Vector3(0f, 0.01f, 5.0f),
            new Vector3(9.8f, 0.02f, 6.8f),
            palette.ShelterFloor,
            keepCollider: false);

        // Back (North) wall
        CreatePrimitive(PrimitiveType.Cube, "Wall_North", shelterRoot, new Vector3(0f, wallHeight * 0.5f, 8.5f), new Vector3(10.3f, wallHeight, wallThickness), palette.ShelterWall, true);
        // West wall
        CreatePrimitive(PrimitiveType.Cube, "Wall_West", shelterRoot, new Vector3(-5.0f, wallHeight * 0.5f, 5.0f), new Vector3(wallThickness, wallHeight, 7.0f), palette.ShelterWall, true);
        // East wall
        CreatePrimitive(PrimitiveType.Cube, "Wall_East", shelterRoot, new Vector3(5.0f, wallHeight * 0.5f, 5.0f), new Vector3(wallThickness, wallHeight, 7.0f), palette.ShelterWall, true);

        // Front (South) wall with 2.6m wide x 2.6m tall centered doorway
        CreatePrimitive(PrimitiveType.Cube, "Wall_South_Left", shelterRoot, new Vector3(-3.15f, wallHeight * 0.5f, 1.5f), new Vector3(3.7f, wallHeight, wallThickness), palette.ShelterWall, true);
        CreatePrimitive(PrimitiveType.Cube, "Wall_South_Right", shelterRoot, new Vector3(3.15f, wallHeight * 0.5f, 1.5f), new Vector3(3.7f, wallHeight, wallThickness), palette.ShelterWall, true);
        CreatePrimitive(PrimitiveType.Cube, "Wall_South_DoorHeader", shelterRoot, new Vector3(0f, 3.1f, 1.5f), new Vector3(2.6f, 1.0f, wallThickness), palette.ShelterWall, true);

        // Sloped Gabled Roof with overhanging eaves (ridge runs along Z at X=0, peak at Y=5.75m)
        Transform roofRoot = CreateEmpty("GabledRoof", shelterRoot);
        const float roofSpanZ = 8.8f; // generous eaves overhang front & back

        GameObject leftSlope = CreatePrimitive(PrimitiveType.Cube, "RoofSlope_West", roofRoot, new Vector3(-2.95f, 4.58f, 5.0f), new Vector3(6.6f, 0.24f, roofSpanZ), palette.ShelterRoof, true);
        leftSlope.transform.localRotation = Quaternion.Euler(0f, 0f, 23f);

        GameObject rightSlope = CreatePrimitive(PrimitiveType.Cube, "RoofSlope_East", roofRoot, new Vector3(2.95f, 4.58f, 5.0f), new Vector3(6.6f, 0.24f, roofSpanZ), palette.ShelterRoof, true);
        rightSlope.transform.localRotation = Quaternion.Euler(0f, 0f, -23f);

        CreatePrimitive(PrimitiveType.Cube, "RoofRidge_Beam", roofRoot, new Vector3(0f, 5.82f, 5.0f), new Vector3(0.32f, 0.28f, roofSpanZ + 0.15f), palette.DarkMetal, false);

        // Stepped triangular gable filler walls (North & South)
        float[] gableWidths = { 8.6f, 6.0f, 3.4f, 1.2f };
        for (int g = 0; g < gableWidths.Length; g++)
        {
            float gy = wallHeight + 0.28f + g * 0.50f;
            CreatePrimitive(PrimitiveType.Cube, $"Gable_South_{g}", roofRoot, new Vector3(0f, gy, 1.5f), new Vector3(gableWidths[g], 0.52f, wallThickness), palette.ShelterWall, false);
            CreatePrimitive(PrimitiveType.Cube, $"Gable_North_{g}", roofRoot, new Vector3(0f, gy, 8.5f), new Vector3(gableWidths[g], 0.52f, wallThickness), palette.ShelterWall, false);
        }

        // Front porch canopy awning over doorway
        GameObject porchAwning = CreatePrimitive(PrimitiveType.Cube, "Porch_Overhang", roofRoot, new Vector3(0f, 3.05f, 0.65f), new Vector3(3.6f, 0.16f, 1.75f), palette.ShelterRoof, false);
        porchAwning.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
        CreatePrimitive(PrimitiveType.Cube, "Porch_PostLeft", roofRoot, new Vector3(-1.55f, 1.45f, 0.05f), new Vector3(0.18f, 2.9f, 0.18f), palette.FencePost, true);
        CreatePrimitive(PrimitiveType.Cube, "Porch_PostRight", roofRoot, new Vector3(1.55f, 1.45f, 0.05f), new Vector3(0.18f, 2.9f, 0.18f), palette.FencePost, true);

        // Stone Chimney on East-North roof slope + gentle rising hearth smoke VFX
        Transform chimney = CreateEmpty("StoneChimney", shelterRoot);
        CreatePrimitive(PrimitiveType.Cube, "Chimney_Base", chimney, new Vector3(3.1f, 3.2f, 7.4f), new Vector3(1.15f, 3.4f, 1.15f), palette.ChimneyStone, false);
        CreatePrimitive(PrimitiveType.Cube, "Chimney_Shaft", chimney, new Vector3(3.1f, 5.55f, 7.4f), new Vector3(0.95f, 2.1f, 0.95f), palette.ChimneyStone, false);
        CreatePrimitive(PrimitiveType.Cube, "Chimney_Cap", chimney, new Vector3(3.1f, 6.68f, 7.4f), new Vector3(1.18f, 0.18f, 1.18f), palette.DarkMetal, false);
        CreateSmokeParticles("ChimneySmokeVFX", chimney, new Vector3(3.1f, 6.85f, 7.4f), startSize: 0.45f, endSize: 1.85f, riseSpeed: 1.15f, rate: 5f, playOnAwake: true, new Color(0.72f, 0.78f, 0.82f, 0.28f));

        // Small framed windows with warm amber emission (#FF8C2A) & soft exterior spill lights
        Transform windowsRoot = CreateEmpty("ShelterWindows", shelterRoot);
        baseWindows.Add(CreateAmberWindow("Window_South_Left", windowsRoot, new Vector3(-3.2f, 2.05f, 1.32f), 0f, palette, addExteriorGlow: true, castSoftShadows: true));
        baseWindows.Add(CreateAmberWindow("Window_South_Right", windowsRoot, new Vector3(3.2f, 2.05f, 1.32f), 0f, palette, addExteriorGlow: true, castSoftShadows: true));
        baseWindows.Add(CreateAmberWindow("Window_West", windowsRoot, new Vector3(-5.18f, 2.05f, 5.0f), 90f, palette, addExteriorGlow: true, castSoftShadows: false));
        baseWindows.Add(CreateAmberWindow("Window_East", windowsRoot, new Vector3(5.18f, 2.05f, 5.0f), -90f, palette, addExteriorGlow: true, castSoftShadows: false));

        // Generator-powered overhead shelter flood lamps (#FF8C2A)
        Transform lightsRoot = CreateEmpty("ShelterLights", shelterRoot);
        baseLights.Add(CreateLanternCeilingFixture("Light_Shelter_Left", lightsRoot, new Vector3(-2.4f, 3.42f, 5.0f), 14f, 6.2f, warmAmber, palette, LightShadows.Soft));
        baseLights.Add(CreateLanternCeilingFixture("Light_Shelter_Right", lightsRoot, new Vector3(2.4f, 3.42f, 5.0f), 14f, 6.2f, warmAmber, palette, LightShadows.None));

        // Always-on cozy hearth & porch oil lanterns (#FF8C2A with Soft Shadows so base glows as a warm island even before generator starts)
        CreateAlwaysOnOilLantern("Lantern_Porch_WarmBeacon", shelterRoot, new Vector3(0f, 2.72f, 0.65f), 15f, 5.2f, warmAmber, palette, LightShadows.Soft);
        CreateAlwaysOnOilLantern("Lantern_ShelterHearth_Interior", shelterRoot, new Vector3(0.4f, 2.55f, 6.2f), 12.5f, 3.8f, warmAmber, palette, LightShadows.Soft);
    }

    private static PoweredWindow CreateAmberWindow(
        string name,
        Transform parent,
        Vector3 localPos,
        float yRot,
        Palette palette,
        bool addExteriorGlow,
        bool castSoftShadows)
    {
        Transform winRoot = CreateEmpty(name, parent);
        winRoot.localPosition = localPos;
        winRoot.localRotation = Quaternion.Euler(0f, yRot, 0f);

        // Dark wood outer window frame & mullion crossbars (no colliders)
        CreatePrimitive(PrimitiveType.Cube, "Frame_Top", winRoot, new Vector3(0f, 0.50f, 0f), new Vector3(1.18f, 0.10f, 0.14f), palette.FencePost, false);
        CreatePrimitive(PrimitiveType.Cube, "Frame_Bottom", winRoot, new Vector3(0f, -0.50f, 0f), new Vector3(1.26f, 0.12f, 0.18f), palette.FencePost, false);
        CreatePrimitive(PrimitiveType.Cube, "Frame_Left", winRoot, new Vector3(-0.54f, 0f, 0f), new Vector3(0.10f, 0.94f, 0.14f), palette.FencePost, false);
        CreatePrimitive(PrimitiveType.Cube, "Frame_Right", winRoot, new Vector3(0.54f, 0f, 0f), new Vector3(0.10f, 0.94f, 0.14f), palette.FencePost, false);
        CreatePrimitive(PrimitiveType.Cube, "Mullion_V", winRoot, new Vector3(0f, 0f, -0.02f), new Vector3(0.06f, 0.92f, 0.06f), palette.FencePost, false);
        CreatePrimitive(PrimitiveType.Cube, "Mullion_H", winRoot, new Vector3(0f, 0f, -0.02f), new Vector3(1.02f, 0.06f, 0.06f), palette.FencePost, false);

        // Emissive glass pane
        GameObject glass = CreatePrimitive(PrimitiveType.Cube, "GlassPane", winRoot, new Vector3(0f, 0f, 0.02f), new Vector3(1.00f, 0.90f, 0.05f), palette.WindowAmberDim, false);
        PoweredWindow pw = glass.AddComponent<PoweredWindow>();

        Light glowLight = null;
        if (addExteriorGlow)
        {
            GameObject lightObj = new GameObject("WindowAmberGlow");
            lightObj.transform.SetParent(winRoot, false);
            lightObj.transform.localPosition = new Vector3(0f, -0.05f, -0.75f);
            glowLight = lightObj.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.range = 10.5f;
            glowLight.intensity = 4.2f;
            glowLight.color = new Color(1.0f, 0.549f, 0.165f); // #FF8C2A
            glowLight.shadows = castSoftShadows ? LightShadows.Soft : LightShadows.None;
            glowLight.shadowStrength = 0.75f;
            glowLight.enabled = true;
        }

        SerializedObject so = new SerializedObject(pw);
        so.FindProperty("targetRenderer").objectReferenceValue = glass.GetComponent<Renderer>();
        so.FindProperty("litMaterial").objectReferenceValue = palette.WindowAmberLit;
        so.FindProperty("dimEmberMaterial").objectReferenceValue = palette.WindowAmberDim;
        so.FindProperty("unlitMaterial").objectReferenceValue = palette.WindowUnlit;
        so.FindProperty("optionalWindowLight").objectReferenceValue = glowLight;
        so.FindProperty("keepDimEmberWhenUnpowered").boolValue = true; // Cozy hearth glow even when generator is off!
        so.FindProperty("fullLightIntensity").floatValue = 4.4f;
        so.FindProperty("unpoweredEmberMultiplier").floatValue = 0.52f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pw);

        return pw;
    }

    private static void BuildYardLightPoles(Transform parent, Palette palette, List<Light> baseLights)
    {
        Transform yardLightsRoot = CreateEmpty("YardLights", parent);
        Color warmAmber = new Color(1.0f, 0.549f, 0.165f); // #FF8C2A
        GameObject lampPostModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.StreetLampPost);

        // 1. Two tall generator-powered yard streetlamps illuminating the central courtyard (with Soft Shadows!)
        (string name, Vector3 pos, float yaw, bool generatorControlled)[] lampSpecs =
        {
            ("YardLampPost_West", new Vector3(-8.2f, 0f, -3.2f), 65f, true),
            ("YardLampPost_East", new Vector3(8.2f, 0f, -3.2f), -65f, true),
            // 2. Two cozy always-on entrance gate lampposts welcoming players back from the dark forest!
            ("GateLampPost_Left", new Vector3(-3.2f, 0f, -11.2f), 15f, false),
            ("GateLampPost_Right", new Vector3(3.2f, 0f, -11.2f), -15f, false)
        };

        for (int i = 0; i < lampSpecs.Length; i++)
        {
            var spec = lampSpecs[i];
            Transform poleGroup = CreateEmpty(spec.name, yardLightsRoot);
            poleGroup.localPosition = spec.pos;
            poleGroup.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);
            poleGroup.gameObject.isStatic = true;

            CapsuleCollider poleCol = poleGroup.gameObject.AddComponent<CapsuleCollider>();
            poleCol.center = new Vector3(0f, 2.0f, 0f);
            poleCol.radius = 0.18f;
            poleCol.height = 4.0f;

            if (lampPostModel != null)
            {
                GameObject inst = AssetLibraryUtility.InstantiateNormalizedByHeight(
                    lampPostModel,
                    poleGroup,
                    "Visual",
                    4.15f,
                    0f,
                    stripInternalColliders: true);

                AssetLibraryUtility.ApplyGroupMaterials(inst, palette.FencePost, new Dictionary<string, Material>
                {
                    { "stone", palette.ChimneyStone },
                    { "wood", palette.ShelterWall },
                    { "iron", palette.DarkMetal },
                    { "glass", palette.LampFixture }
                });
            }
            else
            {
                CreatePrimitive(PrimitiveType.Cylinder, "Pole", poleGroup, new Vector3(0f, 2.0f, 0f), new Vector3(0.18f, 2.0f, 0.18f), palette.DarkMetal, false);
                CreatePrimitive(PrimitiveType.Sphere, "Bulb", poleGroup, new Vector3(0f, 3.65f, 0.65f), new Vector3(0.24f, 0.24f, 0.24f), palette.LampFixture, false);
            }

            // Downward warm amber #FF8C2A Spot Light with Soft Shadows + soft warm Point Light halo
            GameObject spotObj = new GameObject($"{spec.name}_SpotLight");
            spotObj.transform.SetParent(poleGroup, false);
            spotObj.transform.localPosition = new Vector3(0f, 3.55f, 0.84f);
            spotObj.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);

            Light spot = spotObj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = warmAmber;
            spot.range = spec.generatorControlled ? 22f : 16f;
            spot.spotAngle = spec.generatorControlled ? 88f : 76f;
            spot.innerSpotAngle = 42f;
            spot.intensity = spec.generatorControlled ? 20f : 11f;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.82f;

            GameObject haloObj = new GameObject($"{spec.name}_PointHalo");
            haloObj.transform.SetParent(poleGroup, false);
            haloObj.transform.localPosition = new Vector3(0f, 3.48f, 0.84f);

            Light halo = haloObj.AddComponent<Light>();
            halo.type = LightType.Point;
            halo.color = warmAmber;
            halo.range = spec.generatorControlled ? 13f : 9.5f;
            halo.intensity = spec.generatorControlled ? 4.2f : 2.6f;
            halo.shadows = LightShadows.None;

            if (spec.generatorControlled)
            {
                baseLights.Add(spot);
                baseLights.Add(halo);
            }
        }
    }

    private static Light CreateLanternCeilingFixture(
        string name,
        Transform parent,
        Vector3 localPos,
        float range,
        float intensity,
        Color color,
        Palette palette,
        LightShadows shadows)
    {
        Transform holder = CreateEmpty(name, parent);
        holder.localPosition = localPos;

        GameObject lanternModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.CampLantern);
        if (lanternModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedByHeight(lanternModel, holder, "Visual", 0.38f, -0.34f, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.DarkMetal, new Dictionary<string, Material>
            {
                { "glass", palette.LampFixture },
                { "metal", palette.DarkMetal }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cylinder, "Fixture", holder, new Vector3(0f, -0.12f, 0f), new Vector3(0.24f, 0.12f, 0.24f), palette.LampFixture, false);
        }

        GameObject lightObj = new GameObject($"{name}_PointLight");
        lightObj.transform.SetParent(holder, false);
        lightObj.transform.localPosition = new Vector3(0f, -0.26f, 0f);

        Light lightComp = lightObj.AddComponent<Light>();
        lightComp.type = LightType.Point;
        lightComp.range = range;
        lightComp.intensity = intensity;
        lightComp.color = color;
        lightComp.shadows = shadows;
        lightComp.shadowStrength = 0.78f;
        return lightComp;
    }

    private static void CreateAlwaysOnOilLantern(
        string name,
        Transform parent,
        Vector3 localPos,
        float range,
        float intensity,
        Color color,
        Palette palette,
        LightShadows shadows)
    {
        Light l = CreateLanternCeilingFixture(name, parent, localPos, range, intensity, color, palette, shadows);
        l.enabled = true;
    }

    private static BaseGenerator BuildGenerator(
        Transform parent,
        Palette palette,
        List<ElectricFence> fences,
        List<Light> baseLights,
        List<PoweredWindow> baseWindows)
    {
        // Collider and BaseGenerator MUST live on the same root GameObject; geometry lives under Visual
        GameObject generatorObj = new GameObject("BaseGenerator");
        generatorObj.transform.SetParent(parent, false);
        generatorObj.transform.localPosition = new Vector3(-7.2f, 0.7f, 2.5f);

        BoxCollider rootCol = generatorObj.AddComponent<BoxCollider>();
        rootCol.center = Vector3.zero;
        rootCol.size = new Vector3(1.8f, 1.4f, 1.2f);

        Transform visual = CreateEmpty("Visual", generatorObj.transform);
        GameObject genModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.BaseGenerator);
        if (genModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(
                genModel,
                visual,
                "Generator_Model",
                new Vector3(1.85f, 1.65f, 1.25f),
                new Vector3(0f, -0.7f, 0f),
                alignBottomToTargetY: true,
                stripInternalColliders: true);

            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.GeneratorBody, new Dictionary<string, Material>
            {
                { "frame", palette.DarkMetal },
                { "exhaust", palette.DarkMetal },
                { "panel", palette.TerminalBody },
                { "fueltank", palette.Canister }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cube, "Body", visual, Vector3.zero, new Vector3(1.8f, 1.4f, 1.2f), palette.GeneratorBody, keepCollider: false);
            CreatePrimitive(PrimitiveType.Cylinder, "ExhaustPipe", visual, new Vector3(-0.55f, 0.95f, 0.25f), new Vector3(0.16f, 0.45f, 0.16f), palette.DarkMetal, keepCollider: false);
        }

        // Status indicator light block (no collider)
        GameObject indicatorObj = CreatePrimitive(
            PrimitiveType.Cube,
            "StatusIndicator",
            visual,
            new Vector3(0.55f, 0.16f, -0.60f),
            new Vector3(0.28f, 0.22f, 0.08f),
            palette.GeneratorOff,
            keepCollider: false);

        // Exhaust smoke ParticleSystem (enabled when generator runs)
        ParticleSystem exhaustSmoke = CreateSmokeParticles(
            "ExhaustSmokeVFX",
            generatorObj.transform,
            new Vector3(-0.56f, 1.15f, -0.28f),
            startSize: 0.16f,
            endSize: 0.72f,
            riseSpeed: 1.45f,
            rate: 12f,
            playOnAwake: false,
            new Color(0.32f, 0.35f, 0.38f, 0.42f));

        // Cozy work lantern next to diesel generator so players can spot & refuel it in pitch darkness
        CreateAlwaysOnOilLantern(
            "Generator_WorkLantern",
            generatorObj.transform,
            new Vector3(0.62f, 0.85f, -0.44f),
            7.5f,
            2.4f,
            new Color(1.0f, 0.549f, 0.165f),
            palette,
            LightShadows.None);

        AudioSource humSource = generatorObj.AddComponent<AudioSource>();
        humSource.playOnAwake = false;
        humSource.loop = true;
        humSource.spatialBlend = 1f;
        humSource.minDistance = 3f;
        humSource.maxDistance = 28f;
        humSource.volume = 0.55f;
        humSource.rolloffMode = AudioRolloffMode.Linear;
        AudioClip humClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Generator_Hum.wav");

        BaseGenerator generator = generatorObj.AddComponent<BaseGenerator>();

        SerializedObject so = new SerializedObject(generator);
        so.FindProperty("maxFuel").floatValue = 100f;
        so.FindProperty("currentFuel").floatValue = 35f;
        so.FindProperty("fuelConsumptionPerSecond").floatValue = 0.25f;
        so.FindProperty("isRunning").boolValue = false;
        so.FindProperty("lowFuelWarningSeconds").floatValue = 25f;

        SerializedProperty fencesProp = so.FindProperty("electricFences");
        fencesProp.arraySize = fences.Count;
        for (int i = 0; i < fences.Count; i++)
            fencesProp.GetArrayElementAtIndex(i).objectReferenceValue = fences[i];

        SerializedProperty lightsProp = so.FindProperty("baseLights");
        lightsProp.arraySize = baseLights.Count;
        for (int i = 0; i < baseLights.Count; i++)
            lightsProp.GetArrayElementAtIndex(i).objectReferenceValue = baseLights[i];

        SerializedProperty windowsProp = so.FindProperty("baseWindows");
        if (windowsProp != null)
        {
            windowsProp.arraySize = baseWindows.Count;
            for (int i = 0; i < baseWindows.Count; i++)
                windowsProp.GetArrayElementAtIndex(i).objectReferenceValue = baseWindows[i];
        }

        so.FindProperty("exhaustSmokeParticles").objectReferenceValue = exhaustSmoke;
        so.FindProperty("generatorAudioSource").objectReferenceValue = humSource;
        if (humClip != null)
            so.FindProperty("generatorHumClip").objectReferenceValue = humClip;
        so.FindProperty("statusIndicatorRenderer").objectReferenceValue = indicatorObj.GetComponent<Renderer>();
        so.FindProperty("runningMaterial").objectReferenceValue = palette.GeneratorOn;
        so.FindProperty("stoppedMaterial").objectReferenceValue = palette.GeneratorOff;
        so.FindProperty("baseCenter").vector3Value = BaseWorldPosition;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(generator);

        return generator;
    }

    private static ParticleSystem CreateSmokeParticles(
        string name,
        Transform parent,
        Vector3 localPos,
        float startSize,
        float endSize,
        float riseSpeed,
        float rate,
        bool playOnAwake,
        Color tint)
    {
        GameObject vfxObj = new GameObject(name);
        vfxObj.transform.SetParent(parent, false);
        vfxObj.transform.localPosition = localPos;

        ParticleSystem ps = vfxObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = playOnAwake;
        main.duration = 4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.75f, riseSpeed * 1.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.8f, startSize * 1.2f);
        main.startColor = tint;
        main.gravityModifier = -0.06f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 45;

        var emission = ps.emission;
        emission.enabled = playOnAwake;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = 0.16f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, Mathf.Max(1.2f, endSize / Mathf.Max(0.05f, startSize))));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(tint.a, 0.18f), new GradientAlphaKey(0f, 1f) });
        colOverLife.color = g;

        ParticleSystemRenderer pr = vfxObj.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.sharedMaterial = StylizedTextureUtility.GetOrCreateParticleMaterial(
                "Mat_Particle_SmokeSoft",
                new Color(0.75f, 0.80f, 0.84f, 0.55f),
                additive: false);
            pr.renderMode = ParticleSystemRenderMode.Billboard;
        }

        return ps;
    }

    private static void BuildBaseProps(Transform parent, Palette palette)
    {
        Transform propsRoot = CreateEmpty("BaseProps", parent);

        GameObject crateModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.WoodenCrate);
        GameObject barrelModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.MetalBarrel);
        GameObject lanternModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.CampLantern);

        // Yard crates & fuel barrels near generator and shelter walls (staying clear of main walkways)
        PlaceBaseProp("YardCrate_01", propsRoot, crateModel, new Vector3(-9.6f, 0f, 6.2f), 14f, 0.92f, palette.ShelterFloor, palette.FencePost, true);
        PlaceBaseProp("YardCrate_02", propsRoot, crateModel, new Vector3(-9.4f, 0.90f, 6.3f), -18f, 0.72f, palette.ShelterFloor, palette.FencePost, false);
        PlaceBaseProp("YardCrate_03", propsRoot, crateModel, new Vector3(8.8f, 0f, 6.5f), -22f, 0.95f, palette.ShelterFloor, palette.FencePost, true);

        PlaceBaseProp("FuelBarrel_01", propsRoot, barrelModel, new Vector3(-9.5f, 0f, 2.2f), 0f, 0.96f, palette.Canister, palette.DarkMetal, true);
        PlaceBaseProp("FuelBarrel_02", propsRoot, barrelModel, new Vector3(-9.3f, 0f, 3.1f), 45f, 0.96f, palette.GeneratorBody, palette.DarkMetal, true);
        PlaceBaseProp("FuelBarrel_03", propsRoot, barrelModel, new Vector3(9.6f, 0f, 2.0f), 18f, 0.96f, palette.GeneratorBody, palette.DarkMetal, true);

        // Shelter interior workbench, cot & storm lantern (placed along back/east walls away from terminal/door)
        Transform interior = CreateEmpty("ShelterInteriorProps", propsRoot);
        CreatePrimitive(PrimitiveType.Cube, "Workbench_Top", interior, new Vector3(3.3f, 0.88f, 7.6f), new Vector3(2.4f, 0.10f, 0.95f), palette.ShelterFloor, true).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Workbench_LegL", interior, new Vector3(2.25f, 0.44f, 7.6f), new Vector3(0.12f, 0.88f, 0.82f), palette.FencePost, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Workbench_LegR", interior, new Vector3(4.35f, 0.44f, 7.6f), new Vector3(0.12f, 0.88f, 0.82f), palette.FencePost, false).isStatic = true;

        PlaceBaseProp("Workbench_Lantern", interior, lanternModel, new Vector3(3.85f, 0.93f, 7.55f), 20f, 0.36f, palette.DarkMetal, palette.WindowAmberLit, false);
        PlaceBaseProp("Porch_Crate", propsRoot, crateModel, new Vector3(3.2f, 0f, 0.6f), 8f, 0.78f, palette.ShelterFloor, palette.FencePost, true);
    }

    private static void PlaceBaseProp(
        string name,
        Transform parent,
        GameObject modelPrefab,
        Vector3 localPos,
        float yRot,
        float height,
        Material mainMat,
        Material accentMat,
        bool addCollider)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        obj.isStatic = true;

        if (modelPrefab != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedByHeight(modelPrefab, obj.transform, "Model", height, 0f, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, mainMat, new Dictionary<string, Material>
            {
                { "frame", accentMat },
                { "glass", accentMat },
                { "metal", mainMat }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cube, "Fallback", obj.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(height, height, height), mainMat, keepCollider: false);
        }

        if (addCollider)
        {
            BoxCollider col = obj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, height * 0.5f, 0f);
            col.size = new Vector3(height * 0.88f, height, height * 0.88f);
        }
    }

    private static void BuildTestCanisters(Transform parent, Palette palette)
    {
        Transform canistersRoot = CreateEmpty("TestFuelCanisters", parent);

        CreateFuelCanister("FuelCanister_01", canistersRoot, new Vector3(-5.4f, 0.275f, 0.9f), 18f, 50f, palette);
        CreateFuelCanister("FuelCanister_02", canistersRoot, new Vector3(-4.6f, 0.275f, 0.4f), -24f, 50f, palette);
    }

    private static void CreateFuelCanister(
        string name,
        Transform parent,
        Vector3 position,
        float yRotationDegrees,
        float fuelAmount,
        Palette palette)
    {
        // Collider and FuelCanister MUST live on the same root GameObject; geometry lives under Visual
        GameObject canisterObj = new GameObject(name);
        canisterObj.transform.SetParent(parent, false);
        canisterObj.transform.localPosition = position;
        canisterObj.transform.localRotation = Quaternion.Euler(0f, yRotationDegrees, 0f);

        BoxCollider box = canisterObj.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.36f, 0.55f, 0.22f);

        Transform visual = CreateEmpty("Visual", canisterObj.transform);
        GameObject importedCanister = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.FuelCanister);
        if (importedCanister != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedCanister, visual, "Model", box.size, box.center, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.Canister, new Dictionary<string, Material>
            {
                { "cap", palette.DarkMetal },
                { "handle", palette.DarkMetal }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cube, "Body", visual, Vector3.zero, new Vector3(0.36f, 0.55f, 0.22f), palette.Canister, keepCollider: false);
            CreatePrimitive(PrimitiveType.Cylinder, "Cap", visual, new Vector3(0.08f, 0.30f, 0f), new Vector3(0.09f, 0.055f, 0.08f), palette.DarkMetal, keepCollider: false);
        }

        FuelCanister canister = canisterObj.AddComponent<FuelCanister>();
        SerializedObject so = new SerializedObject(canister);
        so.FindProperty("fuelAmount").floatValue = fuelAmount;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(canister);
    }

    private static void BuildTerminal(Transform parent, Palette palette)
    {
        // Collider and BaseTerminal MUST live on the same root GameObject; detailed steel console & monitor live under Visual
        GameObject terminalObj = new GameObject("BaseTerminal");
        terminalObj.transform.SetParent(parent, false);
        terminalObj.transform.localPosition = new Vector3(-2.8f, 0.85f, 7.6f);

        BoxCollider col = terminalObj.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = new Vector3(1.26f, 1.72f, 0.72f);

        Transform visual = CreateEmpty("Visual", terminalObj.transform);
        GameObject termModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.BaseTerminal);
        if (termModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(
                termModel,
                visual,
                "Terminal_Model",
                new Vector3(1.28f, 1.82f, 0.74f),
                new Vector3(0f, -0.85f, 0f),
                alignBottomToTargetY: true,
                stripInternalColliders: true);

            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.TerminalBody, new Dictionary<string, Material>
            {
                { "cabinet", palette.TerminalBody },
                { "dark", palette.DarkMetal },
                { "screen", palette.TerminalScreen }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cube, "ConsoleBody", visual, Vector3.zero, new Vector3(1.2f, 1.7f, 0.6f), palette.TerminalBody, false);
            CreatePrimitive(PrimitiveType.Cube, "Screen", visual, new Vector3(0f, 0.35f, -0.32f), new Vector3(0.76f, 0.44f, 0.05f), palette.TerminalScreen, false);
        }

        // Subtle CRT monitor glow illuminating the shelter operator desk
        GameObject crtGlowObj = new GameObject("TerminalScreenGlow");
        crtGlowObj.transform.SetParent(visual, false);
        crtGlowObj.transform.localPosition = new Vector3(-0.10f, 0.42f, -0.48f);
        Light crtLight = crtGlowObj.AddComponent<Light>();
        crtLight.type = LightType.Point;
        crtLight.color = new Color(0.32f, 0.88f, 0.76f);
        crtLight.range = 3.2f;
        crtLight.intensity = 1.15f;
        crtLight.shadows = LightShadows.None;

        terminalObj.AddComponent<BaseTerminal>();
    }

    private static void BuildLootDropZone(Transform parent, Palette palette)
    {
        Transform lootGroup = CreateEmpty("LootDropArea", parent);

        // Collider and LootDropZone MUST live on the same root GameObject; wooden cargo pallet & crates live under Visual
        GameObject dropZoneObj = new GameObject("LootDropZone");
        dropZoneObj.transform.SetParent(lootGroup, false);
        dropZoneObj.transform.localPosition = new Vector3(6.8f, 0.55f, 2.5f);

        BoxCollider col = dropZoneObj.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = new Vector3(2.3f, 1.15f, 1.75f);

        Transform visual = CreateEmpty("Visual", dropZoneObj.transform);
        GameObject cratesModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.LootDropCrates);
        if (cratesModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(
                cratesModel,
                visual,
                "LootDropCrates_Model",
                new Vector3(2.35f, 2.25f, 1.75f),
                new Vector3(0f, -0.55f, 0f),
                alignBottomToTargetY: true,
                stripInternalColliders: true);

            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.LootZone, new Dictionary<string, Material>
            {
                { "wood", palette.LootZone },
                { "iron", palette.DarkMetal },
                { "glass", palette.LampFixture }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cube, "WoodenCrate", visual, Vector3.zero, new Vector3(2.1f, 0.95f, 1.5f), palette.LootZone, false);
        }

        // Warm amber #FF8C2A lantern light hanging from the wooden crate post with Soft Shadows!
        GameObject dropLightObj = new GameObject("LootDrop_WarmLanternLight");
        dropLightObj.transform.SetParent(visual, false);
        dropLightObj.transform.localPosition = new Vector3(0.55f, 1.38f, 0.68f);
        Light dropLight = dropLightObj.AddComponent<Light>();
        dropLight.type = LightType.Point;
        dropLight.color = new Color(1.0f, 0.549f, 0.165f); // #FF8C2A
        dropLight.range = 11.5f;
        dropLight.intensity = 3.8f;
        dropLight.shadows = LightShadows.Soft;
        dropLight.shadowStrength = 0.78f;

        dropZoneObj.AddComponent<LootDropZone>();
    }

    private static void BuildSpawnPoints(Transform parent)
    {
        Transform spawnRoot = CreateEmpty("SpawnPoints", parent);

        Vector3[] positions =
        {
            new Vector3(-2.0f, 0.1f, -5.0f),
            new Vector3(2.0f, 0.1f, -5.0f),
            new Vector3(-2.0f, 0.1f, -7.5f),
            new Vector3(2.0f, 0.1f, -7.5f)
        };

        Texture2D spawnIcon = EditorGUIUtility.IconContent("sv_label_3").image as Texture2D;

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject spawnPoint = new GameObject($"SpawnPoint_{i + 1:00}");
            spawnPoint.transform.SetParent(spawnRoot, false);
            spawnPoint.transform.localPosition = positions[i];
            spawnPoint.transform.localRotation = Quaternion.identity; // Facing +Z (toward shelter)

            if (spawnIcon != null)
                EditorGUIUtility.SetIconForObject(spawnPoint, spawnIcon);
        }
    }

    private static bool EnsurePlayerHasFuelCarrier()
    {
        PlayerInteraction playerInteraction = Object.FindFirstObjectByType<PlayerInteraction>();
        if (playerInteraction == null)
            return false;

        GameObject playerObj = playerInteraction.gameObject;
        FuelCarrier carrier = playerObj.GetComponent<FuelCarrier>();
        if (carrier == null)
            carrier = Undo.AddComponent<FuelCarrier>(playerObj);

        SerializedObject so = new SerializedObject(carrier);
        SerializedProperty holdPointProp = so.FindProperty("holdPoint");

        if (holdPointProp.objectReferenceValue == null)
        {
            Camera playerCamera = playerObj.GetComponentInChildren<Camera>();
            Transform holdParent = playerCamera != null ? playerCamera.transform : playerObj.transform;

            Transform existingHoldPoint = holdParent.Find("CanisterHoldPoint");
            if (existingHoldPoint == null)
            {
                GameObject holdObj = new GameObject("CanisterHoldPoint");
                Undo.RegisterCreatedObjectUndo(holdObj, "Create CanisterHoldPoint");
                holdObj.transform.SetParent(holdParent, false);
                holdObj.transform.localPosition = new Vector3(0.45f, -0.35f, 0.75f);
                holdObj.transform.localRotation = Quaternion.identity;
                existingHoldPoint = holdObj.transform;
            }

            holdPointProp.objectReferenceValue = existingHoldPoint;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(carrier);
        }

        return true;
    }

    private static Transform CreateEmpty(string name, Transform parent)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        return obj.transform;
    }

    private static GameObject CreatePrimitive(
        PrimitiveType primitiveType,
        string name,
        Transform parent,
        Vector3 localPosition,
        Vector3 localScale,
        Material material,
        bool keepCollider)
    {
        GameObject obj = GameObject.CreatePrimitive(primitiveType);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        obj.transform.localScale = localScale;

        if (!keepCollider)
        {
            Collider col = obj.GetComponent<Collider>();
            if (col != null)
                Object.DestroyImmediate(col);
        }

        if (material != null)
        {
            Renderer rend = obj.GetComponent<Renderer>();
            if (rend != null)
                rend.sharedMaterial = material;
        }

        return obj;
    }

    private static Palette LoadOrCreatePalette()
    {
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Palette palette = new Palette
        {
            Floor = GetOrCreateMaterial("Mat_BaseFloor", new Color(0.24f, 0.23f, 0.21f)),
            ShelterWall = GetOrCreateMaterial("Mat_ShelterWall", new Color(0.46f, 0.38f, 0.30f)),
            ShelterRoof = GetOrCreateMaterial("Mat_ShelterRoof", new Color(0.22f, 0.24f, 0.26f)),
            ShelterFloor = GetOrCreateMaterial("Mat_ShelterFloor", new Color(0.38f, 0.32f, 0.25f)),
            FencePost = GetOrCreateMaterial("Mat_FencePost", new Color(0.24f, 0.25f, 0.27f), metallic: 0.45f),
            FencePowered = GetOrCreateMaterial("Mat_FencePowered", new Color(0.15f, 0.85f, 1.0f), emissionColor: new Color(0.25f, 1.5f, 2.0f)),
            FenceUnpowered = GetOrCreateMaterial("Mat_FenceUnpowered", new Color(0.16f, 0.18f, 0.20f), metallic: 0.35f),
            GeneratorBody = GetOrCreateMaterial("Mat_GeneratorBody", new Color(0.28f, 0.32f, 0.27f), metallic: 0.48f),
            GeneratorOn = GetOrCreateMaterial("Mat_GeneratorOn", new Color(0.15f, 0.9f, 0.25f), emissionColor: new Color(0.2f, 1.3f, 0.35f)),
            GeneratorOff = GetOrCreateMaterial("Mat_GeneratorOff", new Color(0.55f, 0.12f, 0.12f)),
            Canister = GetOrCreateMaterial("Mat_FuelCanister", new Color(0.62f, 0.16f, 0.14f), metallic: 0.42f),
            DarkMetal = GetOrCreateMaterial("Mat_DarkMetal", new Color(0.15f, 0.16f, 0.18f), metallic: 0.62f),
            TerminalBody = GetOrCreateMaterial("Mat_TerminalBody", new Color(0.25f, 0.28f, 0.30f), metallic: 0.55f),
            TerminalScreen = GetOrCreateMaterial("Mat_TerminalScreen", new Color(0.16f, 0.78f, 0.64f), emissionColor: new Color(0.22f, 1.15f, 0.92f)),
            LootZone = GetOrCreateMaterial("Mat_LootZone", new Color(0.52f, 0.40f, 0.28f)),
            LootPad = GetOrCreateMaterial("Mat_LootPad", new Color(0.32f, 0.26f, 0.19f)),
            LampFixture = GetOrCreateMaterial("Mat_LampFixture", new Color(1.0f, 0.549f, 0.165f), emissionColor: new Color(3.2f, 1.55f, 0.38f)),
            ChimneyStone = GetOrCreateMaterial("Mat_ChimneyStone", new Color(0.34f, 0.37f, 0.38f), smoothness: 0.16f),
            WindowAmberLit = GetOrCreateMaterial("Mat_WindowAmberLit", new Color(1.0f, 0.549f, 0.165f), emissionColor: new Color(3.4f, 1.62f, 0.36f), smoothness: 0.65f),
            WindowAmberDim = GetOrCreateMaterial("Mat_WindowAmberDim", new Color(0.88f, 0.45f, 0.14f), emissionColor: new Color(1.55f, 0.72f, 0.16f), smoothness: 0.58f),
            WindowUnlit = GetOrCreateMaterial("Mat_WindowUnlit", new Color(0.08f, 0.13f, 0.16f), smoothness: 0.72f)
        };

        // Apply 1K CC0 Poly Haven PBR textures (Albedo + Normal + AO) across EVERY structure & prop on the Base!
        StylizedTextureUtility.ApplyStylizedPBR(palette.Floor, StylizedTextureUtility.StylizedSurfaceType.TrailDirt, new Vector2(8f, 8f), bumpScale: 0.75f, smoothness: 0.16f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.ShelterWall, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(3f, 2f), bumpScale: 0.8f, smoothness: 0.18f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.ShelterRoof, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(3f, 3f), bumpScale: 0.85f, smoothness: 0.26f, metallic: 0.42f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.ShelterFloor, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(3f, 2.5f), bumpScale: 0.65f, smoothness: 0.22f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.FencePost, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1f, 2f), bumpScale: 0.75f, smoothness: 0.34f, metallic: 0.48f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.GeneratorBody, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1.5f, 1.5f), bumpScale: 0.8f, smoothness: 0.34f, metallic: 0.52f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.Canister, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1.2f, 1.2f), bumpScale: 0.65f, smoothness: 0.38f, metallic: 0.42f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.DarkMetal, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1.5f, 1.5f), bumpScale: 0.7f, smoothness: 0.36f, metallic: 0.62f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.TerminalBody, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1.5f, 1.5f), bumpScale: 0.7f, smoothness: 0.40f, metallic: 0.55f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.LootZone, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(2f, 2f), bumpScale: 0.8f, smoothness: 0.20f, metallic: 0f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.LootPad, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(2f, 2f), bumpScale: 0.7f, smoothness: 0.18f, metallic: 0f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.ChimneyStone, StylizedTextureUtility.StylizedSurfaceType.MossyStone, new Vector2(2f, 3f), bumpScale: 0.88f, smoothness: 0.18f);

        AssetDatabase.SaveAssets();
        return palette;
    }

    private static Material GetOrCreateMaterial(
        string materialName,
        Color baseColor,
        Color? emissionColor = null,
        float smoothness = 0.25f,
        float metallic = 0f)
    {
        string assetPath = $"{MaterialsFolder}/{materialName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        bool isNew = mat == null;

        if (isNew)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            mat = new Material(shader) { name = materialName };
        }

        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness"))
            mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", metallic);

        if (emissionColor.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emissionColor.Value);
        }

        if (isNew)
            AssetDatabase.CreateAsset(mat, assetPath);
        else
            EditorUtility.SetDirty(mat);

        return mat;
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        int slashIndex = folderPath.LastIndexOf('/');
        string parentFolder = folderPath.Substring(0, slashIndex);
        string newFolderName = folderPath.Substring(slashIndex + 1);
        AssetDatabase.CreateFolder(parentFolder, newFolderName);
    }
}
