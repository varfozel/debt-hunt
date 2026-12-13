using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class Stage3SetupBuilder
{
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string LootPrefabsFolder = "Assets/Prefabs/Loot";
    private const string MaterialsFolder = "Assets/Materials/Stage3";
    private const string MedkitPrefabPath = "Assets/Prefabs/Loot/Medkit.prefab";
    private const string DeathBackpackPrefabPath = "Assets/Prefabs/DeathBackpack.prefab";
    private const string DynamicFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF Dynamic.asset";
    private const string SourceTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";

    private const string SurvivalPanelName = "BottomLeft_SurvivalPanel";
    private const string TestMedkitsRootName = "TestMedkits";

    [MenuItem("DebtHunt/Setup Stage 3 (Survival, Light & Noise)")]
    public static void SetupStage3()
    {
        // Ensure Stage 2 HUD / Managers exist first if not yet set up
        if (Object.FindFirstObjectByType<GameHUD>() == null || Object.FindFirstObjectByType<GameManager>() == null)
            Stage2SetupBuilder.SetupStage2();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Stage 3 (Survival, Light & Noise)");
        int undoGroup = Undo.GetCurrentGroup();

        MedkitItem medkitPrefab = EnsureMedkitPrefab();
        DeathBackpack backpackPrefab = EnsureDeathBackpackPrefab();
        TMP_FontAsset cyrillicFont = EnsureDynamicCyrillicFont();

        Transform[] spawnPoints = FindBaseSpawnPoints();

        // 1. Setup Player components (PlayerHealth + PlayerFlashlight + Spot Light on Camera)
        PlayerController playerController = Object.FindFirstObjectByType<PlayerController>();
        PlayerHealth playerHealth = null;
        PlayerFlashlight playerFlashlight = null;

        if (playerController != null)
        {
            GameObject playerObj = playerController.gameObject;
            Light spotLight = EnsurePlayerFlashlightSpotLight(playerObj);
            playerFlashlight = EnsurePlayerFlashlight(playerObj, spotLight);
            playerHealth = EnsurePlayerHealth(playerObj, backpackPrefab, spawnPoints);
        }
        else
        {
            Debug.LogWarning("[Stage3SetupBuilder] Об'єкт гравця (PlayerController) не знайдено у сцені!");
        }

        // 2. Wire GameManager spawn points & revive cost
        GameManager gameManager = Object.FindFirstObjectByType<GameManager>();
        if (gameManager != null)
        {
            SerializedObject gmSo = new SerializedObject(gameManager);
            gmSo.FindProperty("reviveCost").intValue = 150;
            AssignTransformArray(gmSo.FindProperty("playerSpawnPoints"), spawnPoints);
            gmSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gameManager);
        }

        // 3. Wire Medkit prefab into ResourceSpawner (if present) + place 2 test medkits on base
        WireMedkitToResourceSpawner(medkitPrefab);
        PlaceTestMedkitsOnBase(medkitPrefab);

        // 4. Add Stage 3 Survival HUD block (2 Hearts, [F] Flashlight, Noise/Stealth bar) to GameHUD
        GameHUD gameHud = Object.FindFirstObjectByType<GameHUD>();
        if (gameHud != null)
            BuildSurvivalHudPanel(gameHud, cyrillicFont, playerHealth, playerFlashlight, playerController);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        if (playerController != null)
            Selection.activeGameObject = playerController.gameObject;

        Debug.Log(
            "[Stage3SetupBuilder] Етап 3 налаштовано: NoiseSystem, PlayerFlashlight ([F] + Spot Light на камері), " +
            "PlayerHealth (2 серця, невразливість 3с, адреналін 3с, Debug [K] урон / [B] тест викупу), " +
            "Medkit.prefab (+2 тестові аптечки на базі), DeathBackpack.prefab, викуп у BaseTerminal ($150) та оновлений HUD.");
    }

    private static Light EnsurePlayerFlashlightSpotLight(GameObject playerObj)
    {
        Camera playerCam = playerObj.GetComponentInChildren<Camera>();
        Transform lightParent = playerCam != null ? playerCam.transform : playerObj.transform;

        Light[] existingLights = lightParent.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < existingLights.Length; i++)
        {
            if (existingLights[i] != null && existingLights[i].type == LightType.Spot)
                return existingLights[i];
        }

        GameObject spotObj = new GameObject("PlayerFlashlight_SpotLight");
        Undo.RegisterCreatedObjectUndo(spotObj, "Create Player Flashlight SpotLight");
        spotObj.transform.SetParent(lightParent, false);
        spotObj.transform.localPosition = new Vector3(0.18f, -0.10f, 0.15f);
        spotObj.transform.localRotation = Quaternion.identity;

        Light spotLight = spotObj.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 30f;
        spotLight.spotAngle = 54f;
        spotLight.intensity = 20f;
        spotLight.color = new Color(1.0f, 0.96f, 0.88f);
        spotLight.shadows = LightShadows.Soft;
        spotLight.enabled = false;

        return spotLight;
    }

    private static PlayerFlashlight EnsurePlayerFlashlight(GameObject playerObj, Light spotLight)
    {
        PlayerFlashlight flashlight = playerObj.GetComponent<PlayerFlashlight>();
        if (flashlight == null)
            flashlight = Undo.AddComponent<PlayerFlashlight>(playerObj);

        SerializedObject so = new SerializedObject(flashlight);
        so.FindProperty("spotLight").objectReferenceValue = spotLight;
        so.FindProperty("toggleKey").intValue = (int)KeyCode.F;
        so.FindProperty("toggleNoiseRadius").floatValue = 3f;
        so.FindProperty("startOn").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(flashlight);

        return flashlight;
    }

    private static PlayerHealth EnsurePlayerHealth(GameObject playerObj, DeathBackpack backpackPrefab, Transform[] spawnPoints)
    {
        PlayerHealth health = playerObj.GetComponent<PlayerHealth>();
        if (health == null)
            health = Undo.AddComponent<PlayerHealth>(playerObj);

        SerializedObject so = new SerializedObject(health);
        so.FindProperty("maxHearts").intValue = 2;
        so.FindProperty("currentHearts").intValue = 2;
        so.FindProperty("invulnerabilityDuration").floatValue = 3f;
        so.FindProperty("adrenalineDuration").floatValue = 3f;
        so.FindProperty("adrenalineSpeedMultiplier").floatValue = 1.4f;
        so.FindProperty("deathBackpackPrefab").objectReferenceValue = backpackPrefab;
        so.FindProperty("enableDebugKeys").boolValue = true;
        so.FindProperty("debugDamageKey").intValue = (int)KeyCode.K;
        so.FindProperty("debugSoloBuybackKey").intValue = (int)KeyCode.B;
        AssignTransformArray(so.FindProperty("respawnPoints"), spawnPoints);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(health);

        return health;
    }

    private static MedkitItem EnsureMedkitPrefab()
    {
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.Medkit);
        MedkitItem existing = AssetDatabase.LoadAssetAtPath<MedkitItem>(MedkitPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && importedModel == null)
            return existing;

        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material whiteMat = GetOrCreateMaterial("Mat_MedkitWhite", new Color(0.82f, 0.84f, 0.83f));
        StylizedTextureUtility.ApplyStylizedPBR(whiteMat, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1f, 1f), bumpScale: 0.35f, smoothness: 0.36f, metallic: 0.18f);
        Material redCrossMat = GetOrCreateMaterial("Mat_MedkitCrossRed", new Color(0.78f, 0.14f, 0.15f), new Color(0.28f, 0.04f, 0.04f));

        // Root holds BoxCollider + MedkitItem; all mesh geometry lives inside child Visual
        GameObject root = new GameObject("Medkit");
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.38f, 0.22f, 0.30f);

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual.transform, "Model", box.size, box.center, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, whiteMat, new Dictionary<string, Material>
            {
                { "cross", redCrossMat }
            });
        }
        else
        {
            CreateDecorativeChild(visual.transform, "Body", Vector3.zero, new Vector3(0.38f, 0.22f, 0.30f), whiteMat);
            CreateDecorativeChild(visual.transform, "Cross_A", new Vector3(0f, 0.115f, 0f), new Vector3(0.21f, 0.018f, 0.065f), redCrossMat);
            CreateDecorativeChild(visual.transform, "Cross_B", new Vector3(0f, 0.115f, 0f), new Vector3(0.068f, 0.018f, 0.20f), redCrossMat);
        }

        MedkitItem medkit = root.AddComponent<MedkitItem>();
        SerializedObject so = new SerializedObject(medkit);
        so.FindProperty("itemName").stringValue = "Аптечка";
        so.FindProperty("value").intValue = 0;
        so.FindProperty("rarity").enumValueIndex = (int)LootRarity.Rare;
        so.FindProperty("healAmount").intValue = 1;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, MedkitPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return saved != null ? saved.GetComponent<MedkitItem>() : null;
    }

    private static DeathBackpack EnsureDeathBackpackPrefab()
    {
        GameObject backpackModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.DeathBackpack);
        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material bagMat = GetOrCreateMaterial("Mat_DeathBackpack", new Color(0.24f, 0.27f, 0.22f));
        StylizedTextureUtility.ApplyStylizedPBR(bagMat, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(2f, 2f), bumpScale: 0.45f, smoothness: 0.16f);
        Material strapMat = GetOrCreateMaterial("Mat_DeathBackpackStrap", new Color(0.48f, 0.30f, 0.16f));
        StylizedTextureUtility.ApplyStylizedPBR(strapMat, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1.5f, 1.5f), bumpScale: 0.5f, smoothness: 0.28f);

        // Root holds BoxCollider + DeathBackpack; all mesh geometry lives inside child Visual
        GameObject root = new GameObject("DeathBackpack");
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.55f, 0.48f, 0.36f);

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        if (backpackModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(backpackModel, visual.transform, "Model", box.size, box.center, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, bagMat, new Dictionary<string, Material>
            {
                { "canvas", bagMat },
                { "strap", strapMat }
            });
        }
        else
        {
            CreateDecorativeChild(visual.transform, "Body", Vector3.zero, new Vector3(0.55f, 0.45f, 0.34f), bagMat);
            CreateDecorativeChild(visual.transform, "Pocket", new Vector3(0f, -0.045f, 0.175f), new Vector3(0.37f, 0.21f, 0.06f), strapMat);
            CreateDecorativeChild(visual.transform, "TopFlap", new Vector3(0f, 0.20f, 0.03f), new Vector3(0.52f, 0.08f, 0.32f), strapMat);
        }

        root.AddComponent<DeathBackpack>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, DeathBackpackPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return saved != null ? saved.GetComponent<DeathBackpack>() : null;
    }

    private static void WireMedkitToResourceSpawner(MedkitItem medkitPrefab)
    {
        if (medkitPrefab == null)
            return;

        ResourceSpawner[] spawners = Object.FindObjectsByType<ResourceSpawner>(FindObjectsSortMode.None);
        for (int i = 0; i < spawners.Length; i++)
        {
            SerializedObject so = new SerializedObject(spawners[i]);
            so.FindProperty("medkitPrefab").objectReferenceValue = medkitPrefab;
            so.FindProperty("medkitSpawnChance").floatValue = 0.15f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawners[i]);
        }
    }

    private static void PlaceTestMedkitsOnBase(MedkitItem medkitPrefab)
    {
        if (medkitPrefab == null)
            return;

        GameObject baseRoot = GameObject.Find("Base_Prototype");
        Transform parent = baseRoot != null ? baseRoot.transform : null;

        Transform existing = parent != null ? parent.Find(TestMedkitsRootName) : GameObject.Find(TestMedkitsRootName)?.transform;
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject container = new GameObject(TestMedkitsRootName);
        Undo.RegisterCreatedObjectUndo(container, "Create Test Medkits");
        if (parent != null)
            container.transform.SetParent(parent, false);

        Vector3[] positions =
        {
            new Vector3(1.6f, 0.12f, 5.2f),  // Inside shelter
            new Vector3(2.4f, 0.12f, 5.0f)   // Inside shelter beside first
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(medkitPrefab.gameObject, container.transform);
            instance.name = $"Medkit_Test_{i + 1:00}";
            instance.transform.localPosition = positions[i];
            instance.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 12f : -22f, 0f);
        }
    }

    private static void BuildSurvivalHudPanel(
        GameHUD gameHud,
        TMP_FontAsset font,
        PlayerHealth playerHealth,
        PlayerFlashlight playerFlashlight,
        PlayerController playerController)
    {
        Transform hudTransform = gameHud.transform;
        Transform existing = hudTransform.Find(SurvivalPanelName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject panel = CreatePanel(SurvivalPanelName, hudTransform, new Color(0.05f, 0.07f, 0.10f, 0.82f));
        Undo.RegisterCreatedObjectUndo(panel, "Create Survival HUD Panel");
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(0f, 0f);
        panelRect.pivot = new Vector2(0f, 0f);
        panelRect.anchoredPosition = new Vector2(24f, 24f);
        panelRect.sizeDelta = new Vector2(316f, 174f);

        // Row 1: 2 Heart Icons + Health Status Text
        Image[] heartIcons = new Image[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject heartObj = CreatePanel($"Heart_{i + 1}", panel.transform, new Color(0.92f, 0.20f, 0.22f, 1f));
            RectTransform hRect = heartObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(0f, 1f);
            hRect.pivot = new Vector2(0f, 1f);
            hRect.anchoredPosition = new Vector2(14f + i * 32f, -14f);
            hRect.sizeDelta = new Vector2(24f, 24f);
            heartIcons[i] = heartObj.GetComponent<Image>();

            TextMeshProUGUI heartGlyph = CreateText("Glyph", heartObj.transform, font, "+", 18, FontStyles.Bold, TextAlignmentOptions.Center);
            StretchFull(heartGlyph.GetComponent<RectTransform>());
        }

        TextMeshProUGUI healthText = CreateText("HealthStatusText", panel.transform, font, "Здоров'я: 2 / 2", 16, FontStyles.Bold, TextAlignmentOptions.Left);
        RectTransform htRect = healthText.GetComponent<RectTransform>();
        htRect.anchorMin = new Vector2(0f, 1f);
        htRect.anchorMax = new Vector2(1f, 1f);
        htRect.pivot = new Vector2(0f, 1f);
        htRect.anchoredPosition = new Vector2(84f, -14f);
        htRect.sizeDelta = new Vector2(-96f, 26f);

        // Row 2: Stamina Bar
        TextMeshProUGUI staminaText = CreateText("StaminaText", panel.transform, font, "Витривалість: 100%", 14, FontStyles.Normal, TextAlignmentOptions.Left);
        RectTransform stTextRect = staminaText.GetComponent<RectTransform>();
        stTextRect.anchorMin = new Vector2(0f, 1f);
        stTextRect.anchorMax = new Vector2(1f, 1f);
        stTextRect.pivot = new Vector2(0f, 1f);
        stTextRect.anchoredPosition = new Vector2(14f, -44f);
        stTextRect.sizeDelta = new Vector2(-28f, 20f);

        GameObject stamBg = CreatePanel("StaminaBar_BG", panel.transform, new Color(0.16f, 0.18f, 0.22f, 0.9f));
        RectTransform stamBgRect = stamBg.GetComponent<RectTransform>();
        stamBgRect.anchorMin = new Vector2(0f, 1f);
        stamBgRect.anchorMax = new Vector2(1f, 1f);
        stamBgRect.pivot = new Vector2(0.5f, 1f);
        stamBgRect.anchoredPosition = new Vector2(0f, -66f);
        stamBgRect.sizeDelta = new Vector2(-28f, 10f);

        GameObject stamFillObj = CreatePanel("StaminaBar_Fill", stamBg.transform, new Color(0.32f, 0.84f, 0.92f, 1f));
        StretchFull(stamFillObj.GetComponent<RectTransform>());
        Image staminaBarFill = stamFillObj.GetComponent<Image>();
        staminaBarFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        staminaBarFill.type = Image.Type.Filled;
        staminaBarFill.fillMethod = Image.FillMethod.Horizontal;
        staminaBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        staminaBarFill.fillAmount = 1f;

        // Row 3: Flashlight Status ([F])
        TextMeshProUGUI flashlightText = CreateText("FlashlightStatusText", panel.transform, font, "[F] Ліхтарик: ВИМК", 15, FontStyles.Bold, TextAlignmentOptions.Left);
        RectTransform ftRect = flashlightText.GetComponent<RectTransform>();
        ftRect.anchorMin = new Vector2(0f, 1f);
        ftRect.anchorMax = new Vector2(1f, 1f);
        ftRect.pivot = new Vector2(0f, 1f);
        ftRect.anchoredPosition = new Vector2(14f, -86f);
        ftRect.sizeDelta = new Vector2(-28f, 22f);

        // Row 4: Noise / Stealth label + fill bar
        TextMeshProUGUI noiseText = CreateText("NoiseStatusText", panel.transform, font, "Скритність: ТИХО (0 м)", 14, FontStyles.Normal, TextAlignmentOptions.Left);
        RectTransform ntRect = noiseText.GetComponent<RectTransform>();
        ntRect.anchorMin = new Vector2(0f, 1f);
        ntRect.anchorMax = new Vector2(1f, 1f);
        ntRect.pivot = new Vector2(0f, 1f);
        ntRect.anchoredPosition = new Vector2(14f, -114f);
        ntRect.sizeDelta = new Vector2(-28f, 20f);

        GameObject barBg = CreatePanel("NoiseBar_BG", panel.transform, new Color(0.16f, 0.18f, 0.22f, 0.9f));
        RectTransform bgRect = barBg.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0f);
        bgRect.anchorMax = new Vector2(1f, 0f);
        bgRect.pivot = new Vector2(0.5f, 0f);
        bgRect.anchoredPosition = new Vector2(0f, 14f);
        bgRect.sizeDelta = new Vector2(-28f, 14f);

        GameObject barFillObj = CreatePanel("NoiseBar_Fill", barBg.transform, new Color(0.28f, 0.82f, 0.48f, 1f));
        StretchFull(barFillObj.GetComponent<RectTransform>());
        Image noiseBarFill = barFillObj.GetComponent<Image>();
        noiseBarFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        noiseBarFill.type = Image.Type.Filled;
        noiseBarFill.fillMethod = Image.FillMethod.Horizontal;
        noiseBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        noiseBarFill.fillAmount = 0f;

        // Wire into GameHUD
        SerializedObject hudSo = new SerializedObject(gameHud);
        if (playerHealth != null)
            hudSo.FindProperty("playerHealth").objectReferenceValue = playerHealth;
        if (playerFlashlight != null)
            hudSo.FindProperty("playerFlashlight").objectReferenceValue = playerFlashlight;
        if (playerController != null)
            hudSo.FindProperty("playerController").objectReferenceValue = playerController;

        SerializedProperty heartsProp = hudSo.FindProperty("heartIcons");
        heartsProp.arraySize = heartIcons.Length;
        for (int i = 0; i < heartIcons.Length; i++)
            heartsProp.GetArrayElementAtIndex(i).objectReferenceValue = heartIcons[i];

        hudSo.FindProperty("healthStatusText").objectReferenceValue = healthText;
        hudSo.FindProperty("staminaText").objectReferenceValue = staminaText;
        hudSo.FindProperty("staminaBarFill").objectReferenceValue = staminaBarFill;
        hudSo.FindProperty("flashlightText").objectReferenceValue = flashlightText;
        hudSo.FindProperty("noiseStatusText").objectReferenceValue = noiseText;
        hudSo.FindProperty("noiseBarFill").objectReferenceValue = noiseBarFill;
        hudSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(gameHud);
    }

    private static Transform[] FindBaseSpawnPoints()
    {
        List<Transform> points = new List<Transform>();
        GameObject spawnContainer = GameObject.Find("SpawnPoints");
        if (spawnContainer != null)
        {
            for (int i = 0; i < spawnContainer.transform.childCount; i++)
                points.Add(spawnContainer.transform.GetChild(i));
        }

        return points.ToArray();
    }

    private static void AssignTransformArray(SerializedProperty prop, Transform[] transforms)
    {
        if (prop == null)
            return;

        prop.arraySize = transforms != null ? transforms.Length : 0;
        for (int i = 0; i < prop.arraySize; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = transforms[i];
    }

    private static void CreateDecorativeChild(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
            Object.DestroyImmediate(col);

        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null)
            rend.sharedMaterial = mat;
    }

    private static Material GetOrCreateMaterial(string name, Color baseColor, Color? emission = null)
    {
        string path = $"{MaterialsFolder}/{name}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        Material mat = new Material(shader) { name = name };
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", baseColor);

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emission.Value);
        }

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static TMP_FontAsset EnsureDynamicCyrillicFont()
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynamicFontPath);
        if (existing != null)
            return existing;

        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceTtfPath);
        if (sourceFont == null)
            return TMP_Settings.defaultFontAsset;

        TMP_FontAsset dynamicFont = TMP_FontAsset.CreateFontAsset(sourceFont);
        if (dynamicFont == null)
            return TMP_Settings.defaultFontAsset;

        dynamicFont.name = "LiberationSans SDF Dynamic";
        AssetDatabase.CreateAsset(dynamicFont, DynamicFontPath);

        if (dynamicFont.atlasTexture != null)
            AssetDatabase.AddObjectToAsset(dynamicFont.atlasTexture, dynamicFont);
        if (dynamicFont.material != null)
            AssetDatabase.AddObjectToAsset(dynamicFont.material, dynamicFont);

        AssetDatabase.SaveAssets();
        return dynamicFont;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.layer = LayerMask.NameToLayer("UI");
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color color)
    {
        GameObject obj = CreateUIObject(name, parent);
        Image img = obj.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return obj;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string content,
        float fontSize,
        FontStyles style,
        TextAlignmentOptions alignment)
    {
        GameObject obj = CreateUIObject(name, parent);
        TextMeshProUGUI txt = obj.AddComponent<TextMeshProUGUI>();
        if (font != null)
            txt.font = font;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.alignment = alignment;
        txt.color = Color.white;
        txt.raycastTarget = false;
        return txt;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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
