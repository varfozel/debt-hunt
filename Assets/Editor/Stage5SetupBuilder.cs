using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class Stage5SetupBuilder
{
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string LootPrefabsFolder = "Assets/Prefabs/Loot";
    private const string MaterialsFolder = "Assets/Materials/Stage5";

    private const string MedkitPrefabPath = "Assets/Prefabs/Loot/Medkit.prefab";
    private const string FuelCanisterPrefabPath = "Assets/Prefabs/FuelCanister.prefab";
    private const string DefibrillatorPrefabPath = "Assets/Prefabs/Loot/Defibrillator.prefab";
    private const string FlarePrefabPath = "Assets/Prefabs/Loot/Flare.prefab";
    private const string HuntingWeaponPrefabPath = "Assets/Prefabs/Loot/HuntingWeapon.prefab";

    private const string DynamicFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF Dynamic.asset";
    private const string SourceTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";

    private const string TerminalUIRootName = "Stage5_TerminalUI";
    private const string BossBarPanelName = "TopCenter_WerewolfBar";
    private const string DeliveryPointName = "TerminalDeliveryPoint";

    [MenuItem("DebtHunt/Setup Stage 5 (Shop, Defibrillator & Final Hunt)")]
    public static void SetupStage5()
    {
        if (Object.FindFirstObjectByType<GameManager>() == null || Object.FindFirstObjectByType<GameHUD>() == null)
            Stage2SetupBuilder.SetupStage2();

        if (Object.FindFirstObjectByType<PlayerHealth>() == null)
            Stage3SetupBuilder.SetupStage3();

        if (Object.FindFirstObjectByType<WerewolfAI>() == null)
            Stage4SetupBuilder.SetupStage4();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Stage 5 (Shop, Defibrillator & Final Hunt)");
        int undoGroup = Undo.GetCurrentGroup();

        TMP_FontAsset font = EnsureDynamicCyrillicFont();

        // 1. Ensure all 5 shop prefabs exist
        MedkitItem medkitPrefab = AssetDatabase.LoadAssetAtPath<MedkitItem>(MedkitPrefabPath);
        FuelCanister fuelCanisterPrefab = AssetDatabase.LoadAssetAtPath<FuelCanister>(FuelCanisterPrefabPath);
        DefibrillatorItem defibPrefab = EnsureDefibrillatorPrefab();
        FlareItem flarePrefab = EnsureFlarePrefab();
        HuntingWeaponItem weaponPrefab = EnsureHuntingWeaponPrefab();

        // 2. Find core scene systems
        GameManager gameManager = Object.FindFirstObjectByType<GameManager>();
        DayNightCycle dayNightCycle = Object.FindFirstObjectByType<DayNightCycle>();
        WerewolfAI werewolf = Object.FindFirstObjectByType<WerewolfAI>();
        DebtOutcomeUI outcomeUI = Object.FindFirstObjectByType<DebtOutcomeUI>();
        BaseTerminal baseTerminal = Object.FindFirstObjectByType<BaseTerminal>();
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();

        // 3. Setup FinalHuntManager on Managers
        FinalHuntManager finalHuntManager = EnsureFinalHuntManager(gameManager, dayNightCycle, werewolf, outcomeUI);

        // 4. Create Delivery Point right next to BaseTerminal
        Transform deliveryPoint = EnsureTerminalDeliveryPoint(baseTerminal);

        // 5. Build BaseTerminalUI on Canvas
        BaseTerminalUI terminalUI = null;
        if (canvas != null)
        {
            terminalUI = BuildBaseTerminalUI(
                canvas.transform,
                font,
                gameManager,
                outcomeUI,
                deliveryPoint,
                medkitPrefab,
                fuelCanisterPrefab,
                defibPrefab,
                flarePrefab,
                weaponPrefab);
        }

        // 6. Wire BaseTerminal -> BaseTerminalUI, GameManager, DebtOutcomeUI
        BaseTerminal[] terminals = Object.FindObjectsByType<BaseTerminal>(FindObjectsSortMode.None);
        for (int i = 0; i < terminals.Length; i++)
        {
            SerializedObject termSo = new SerializedObject(terminals[i]);
            termSo.FindProperty("gameManager").objectReferenceValue = gameManager;
            termSo.FindProperty("terminalUI").objectReferenceValue = terminalUI;
            termSo.FindProperty("outcomeUI").objectReferenceValue = outcomeUI;
            termSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(terminals[i]);
        }

        // 7. Ensure WerewolfAI health = 100
        if (werewolf != null)
        {
            SerializedObject wSo = new SerializedObject(werewolf);
            wSo.FindProperty("maxHealth").floatValue = 100f;
            wSo.FindProperty("currentHealth").floatValue = 100f;
            wSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(werewolf);
        }

        // 8. Add Final Hunt Boss Health Bar to GameHUD
        GameHUD gameHud = Object.FindFirstObjectByType<GameHUD>();
        if (gameHud != null)
            BuildWerewolfBossBar(gameHud, font);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        if (terminalUI != null)
            Selection.activeGameObject = terminalUI.gameObject;

        Debug.Log(
            "[Stage5SetupBuilder] Етап 5 успішно налаштовано: створено префаби Defibrillator, Flare, HuntingWeapon; " +
            "додано FinalHuntManager, TerminalDeliveryPoint, інтерактивний UI терміналу магазину (Stage5_TerminalUI) та шкалу Вовкулаки на HUD!",
            finalHuntManager);
    }

    [MenuItem("DebtHunt/Debug/Add $1500 (Play Mode)")]
    public static void DebugAddTestMoney()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Stage5SetupBuilder] Запустіть Play Mode, щоб додати тестові $1500.");
            return;
        }

        GameManager gm = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        if (gm != null)
            gm.AddMoney(1500);
        else
            Debug.LogWarning("[Stage5SetupBuilder] GameManager не знайдено!");
    }

    #region Prefabs

    private static DefibrillatorItem EnsureDefibrillatorPrefab()
    {
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.Defibrillator);
        DefibrillatorItem existing = AssetDatabase.LoadAssetAtPath<DefibrillatorItem>(DefibrillatorPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && importedModel == null)
            return existing;

        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material bodyMat = GetOrCreateMaterial("Mat_DefibBody", new Color(0.95f, 0.78f, 0.12f));
        Material padMat = GetOrCreateMaterial("Mat_DefibPads", new Color(0.18f, 0.85f, 1.0f), new Color(0.15f, 0.85f, 1.0f));
        Material darkMat = GetOrCreateMaterial("Mat_GearDark", new Color(0.15f, 0.16f, 0.19f));

        // Root holds BoxCollider + DefibrillatorItem; geometry lives under Visual
        GameObject root = new GameObject("Defibrillator");
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.40f, 0.24f, 0.30f);

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual.transform, "Model", box.size, box.center, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, bodyMat, new Dictionary<string, Material>
            {
                { "paddle", padMat },
                { "screen", darkMat }
            });
        }
        else
        {
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(0.40f, 0.24f, 0.30f), bodyMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "Paddle_Left", new Vector3(-0.10f, 0.135f, 0f), new Vector3(0.13f, 0.055f, 0.18f), padMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "Paddle_Right", new Vector3(0.10f, 0.135f, 0f), new Vector3(0.13f, 0.055f, 0.18f), padMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "Handle", new Vector3(0f, 0.05f, -0.155f), new Vector3(0.20f, 0.04f, 0.042f), darkMat);
        }

        DefibrillatorItem item = root.AddComponent<DefibrillatorItem>();
        SerializedObject so = new SerializedObject(item);
        so.FindProperty("itemName").stringValue = "Дефібрилятор";
        so.FindProperty("value").intValue = 0;
        so.FindProperty("rarity").enumValueIndex = (int)LootRarity.Rare;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, DefibrillatorPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return saved != null ? saved.GetComponent<DefibrillatorItem>() : null;
    }

    private static FlareItem EnsureFlarePrefab()
    {
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.Flare);
        FlareItem existing = AssetDatabase.LoadAssetAtPath<FlareItem>(FlarePrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && importedModel == null)
            return existing;

        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material flareRedMat = GetOrCreateMaterial("Mat_FlareBody", new Color(0.92f, 0.14f, 0.20f), new Color(0.65f, 0.08f, 0.12f));
        Material capMat = GetOrCreateMaterial("Mat_FlareCap", new Color(0.95f, 0.85f, 0.35f));

        // Root holds CapsuleCollider + FlareItem; geometry lives under Visual
        GameObject root = new GameObject("Flare");
        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = Vector3.zero;
        col.radius = 0.07f;
        col.height = 0.56f;

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual.transform, "Model", new Vector3(0.14f, 0.52f, 0.14f), Vector3.zero, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, flareRedMat, new Dictionary<string, Material>
            {
                { "igniter", capMat },
                { "tip", capMat }
            });
        }
        else
        {
            CreateDecorativeChild(visual.transform, PrimitiveType.Cylinder, "Body", Vector3.zero, new Vector3(0.11f, 0.26f, 0.11f), flareRedMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cylinder, "FlareCap", new Vector3(0f, 0.27f, 0f), new Vector3(0.125f, 0.048f, 0.125f), capMat);
        }

        FlareItem item = root.AddComponent<FlareItem>();
        SerializedObject so = new SerializedObject(item);
        so.FindProperty("itemName").stringValue = "Сигнальний фаєр";
        so.FindProperty("value").intValue = 0;
        so.FindProperty("rarity").enumValueIndex = (int)LootRarity.Common;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, FlarePrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return saved != null ? saved.GetComponent<FlareItem>() : null;
    }

    private static HuntingWeaponItem EnsureHuntingWeaponPrefab()
    {
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.HuntingWeapon);
        HuntingWeaponItem existing = AssetDatabase.LoadAssetAtPath<HuntingWeaponItem>(HuntingWeaponPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && importedModel == null)
            return existing;

        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material metalMat = GetOrCreateMaterial("Mat_HuntingWeaponBody", new Color(0.18f, 0.20f, 0.24f), smoothness: 0.45f);
        Material coilMat = GetOrCreateMaterial("Mat_HuntingWeaponCoil", new Color(0.20f, 0.85f, 1.0f), new Color(0.45f, 1.6f, 2.0f));

        // Root holds BoxCollider + HuntingWeaponItem; geometry lives under Visual
        GameObject root = new GameObject("HuntingWeapon");
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.16f, 0.20f, 0.96f);

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual.transform, "Model", box.size, box.center, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, metalMat, new Dictionary<string, Material>
            {
                { "coil", coilMat },
                { "prong", coilMat }
            });
        }
        else
        {
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(0.12f, 0.16f, 0.92f), metalMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cylinder, "Barrel", new Vector3(0f, 0.025f, 0.48f), new Vector3(0.055f, 0.16f, 0.055f), metalMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "ElectroCoil_A", new Vector3(0f, 0.025f, 0.23f), new Vector3(0.15f, 0.088f, 0.075f), coilMat);
            CreateDecorativeChild(visual.transform, PrimitiveType.Cube, "ElectroCoil_B", new Vector3(0f, 0.025f, 0.39f), new Vector3(0.15f, 0.088f, 0.075f), coilMat);
        }

        HuntingWeaponItem item = root.AddComponent<HuntingWeaponItem>();
        SerializedObject so = new SerializedObject(item);
        so.FindProperty("itemName").stringValue = "Електро-спис";
        so.FindProperty("value").intValue = 0;
        so.FindProperty("rarity").enumValueIndex = (int)LootRarity.Rare;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, HuntingWeaponPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return saved != null ? saved.GetComponent<HuntingWeaponItem>() : null;
    }

    #endregion

    #region Scene Setup & UI Builders

    private static FinalHuntManager EnsureFinalHuntManager(
        GameManager gameManager,
        DayNightCycle dayNightCycle,
        WerewolfAI werewolf,
        DebtOutcomeUI outcomeUI)
    {
        FinalHuntManager manager = Object.FindFirstObjectByType<FinalHuntManager>();
        if (manager == null)
        {
            GameObject host = gameManager != null ? gameManager.gameObject : GameObject.Find("Managers");
            if (host == null)
            {
                host = new GameObject("Managers");
                Undo.RegisterCreatedObjectUndo(host, "Create Managers");
            }

            manager = Undo.AddComponent<FinalHuntManager>(host);
        }

        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("gameManager").objectReferenceValue = gameManager;
        so.FindProperty("dayNightCycle").objectReferenceValue = dayNightCycle;
        so.FindProperty("werewolf").objectReferenceValue = werewolf;
        so.FindProperty("outcomeUI").objectReferenceValue = outcomeUI;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);

        return manager;
    }

    private static Transform EnsureTerminalDeliveryPoint(BaseTerminal baseTerminal)
    {
        GameObject existing = GameObject.Find(DeliveryPointName);
        if (existing != null)
            return existing.transform;

        GameObject pointObj = new GameObject(DeliveryPointName);
        Undo.RegisterCreatedObjectUndo(pointObj, "Create Terminal Delivery Point");

        if (baseTerminal != null)
        {
            pointObj.transform.SetParent(baseTerminal.transform.parent, false);
            pointObj.transform.position = baseTerminal.transform.position + baseTerminal.transform.TransformDirection(new Vector3(1.55f, -0.75f, -0.25f));
        }
        else
        {
            pointObj.transform.position = new Vector3(-1.2f, 0.1f, 7.3f);
        }

        Texture2D icon = EditorGUIUtility.IconContent("sv_label_2").image as Texture2D;
        if (icon != null)
            EditorGUIUtility.SetIconForObject(pointObj, icon);

        return pointObj.transform;
    }

    private static BaseTerminalUI BuildBaseTerminalUI(
        Transform canvasTransform,
        TMP_FontAsset font,
        GameManager gameManager,
        DebtOutcomeUI outcomeUI,
        Transform deliveryPoint,
        MedkitItem medkitPrefab,
        FuelCanister fuelCanisterPrefab,
        DefibrillatorItem defibPrefab,
        FlareItem flarePrefab,
        HuntingWeaponItem weaponPrefab)
    {
        Transform existing = canvasTransform.Find(TerminalUIRootName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject rootObj = CreateUIObject(TerminalUIRootName, canvasTransform);
        Undo.RegisterCreatedObjectUndo(rootObj, "Create Stage5 Terminal UI");
        StretchFull(rootObj.GetComponent<RectTransform>());

        // Dimmed backdrop + terminal window card
        GameObject panelRoot = CreatePanel("TerminalBackdrop", rootObj.transform, new Color(0f, 0f, 0f, 0.66f), raycastTarget: true);
        StretchFull(panelRoot.GetComponent<RectTransform>());

        GameObject card = CreatePanel("TerminalCard", panelRoot.transform, new Color(0.08f, 0.10f, 0.14f, 0.97f), raycastTarget: true);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(780f, 620f);

        // Header bar
        GameObject headerBar = CreatePanel("HeaderBar", card.transform, new Color(0.12f, 0.17f, 0.24f, 1f), raycastTarget: false);
        RectTransform hbRect = headerBar.GetComponent<RectTransform>();
        hbRect.anchorMin = new Vector2(0f, 1f);
        hbRect.anchorMax = new Vector2(1f, 1f);
        hbRect.pivot = new Vector2(0.5f, 1f);
        hbRect.anchoredPosition = Vector2.zero;
        hbRect.sizeDelta = new Vector2(0f, 62f);

        TextMeshProUGUI headerText = CreateText("HeaderBalanceText", headerBar.transform, font, "ТЕРМІНАЛ БАЗИ   |   БАЛАНС: $0   |   БОРГ: $1000", 21, FontStyles.Bold, TextAlignmentOptions.Left);
        RectTransform htRect = headerText.GetComponent<RectTransform>();
        htRect.anchorMin = new Vector2(0f, 0f);
        htRect.anchorMax = new Vector2(0.78f, 1f);
        htRect.offsetMin = new Vector2(20f, 0f);
        htRect.offsetMax = Vector2.zero;

        Button closeBtn = CreateButton("Btn_Close", headerBar.transform, font, "Закрити [Esc]", new Color(0.68f, 0.20f, 0.20f), 16);
        RectTransform cbRect = closeBtn.GetComponent<RectTransform>();
        cbRect.anchorMin = new Vector2(0.80f, 0.16f);
        cbRect.anchorMax = new Vector2(0.98f, 0.84f);
        cbRect.offsetMin = Vector2.zero;
        cbRect.offsetMax = Vector2.zero;

        // Section 1: Debt & Revive
        TextMeshProUGUI sec1Header = CreateText("Section1_Title", card.transform, font, "БОРГ ТА ВИКУП", 17, FontStyles.Bold, TextAlignmentOptions.Left);
        sec1Header.color = new Color(1.0f, 0.84f, 0.36f);
        SetTopAnchored(sec1Header.GetComponent<RectTransform>(), 22f, -76f, 736f, 26f);

        Button payDebtBtn = CreateButton("Btn_PayDebt", card.transform, font, "Сплатити борг одним платежем ($1000)", new Color(0.18f, 0.56f, 0.28f), 16, out TextMeshProUGUI payDebtBtnText);
        SetTopAnchored(payDebtBtn.GetComponent<RectTransform>(), 22f, -108f, 360f, 52f);

        Button payReviveBtn = CreateButton("Btn_PayRevive", card.transform, font, "Викуп напарника ($150)", new Color(0.22f, 0.44f, 0.68f), 16, out TextMeshProUGUI payReviveBtnText);
        SetTopAnchored(payReviveBtn.GetComponent<RectTransform>(), 398f, -108f, 360f, 52f);

        // Section 2: Equipment Shop
        TextMeshProUGUI sec2Header = CreateText("Section2_Title", card.transform, font, "МАГАЗИН СПОРЯДЖЕННЯ", 17, FontStyles.Bold, TextAlignmentOptions.Left);
        sec2Header.color = new Color(0.45f, 0.88f, 1.0f);
        SetTopAnchored(sec2Header.GetComponent<RectTransform>(), 22f, -176f, 736f, 26f);

        Button buyMedkitBtn = CreateShopRow(card.transform, font, "Row_Medkit", -210f, "Аптечка", "Відновлює 1 серце (ЛКМ в руках)", "$60");
        Button buyFuelBtn = CreateShopRow(card.transform, font, "Row_Fuel", -278f, "Аварійна каністра палива", "Заправляє генератор бази (+40 палива)", "$80");
        Button buyDefibBtn = CreateShopRow(card.transform, font, "Row_Defib", -346f, "Дефібрилятор", "Одноразове миттєве воскресіння в полі (1 серце, гучний розряд)", "$200");
        Button buyFlareBtn = CreateShopRow(card.transform, font, "Row_Flare", -414f, "Сигнальний фаєр", "Осліплює та робить Вовкулаку вразливим до крит. шкоди", "$70");
        Button buyWeaponBtn = CreateShopRow(card.transform, font, "Row_Weapon", -482f, "Мисливський електро-спис", "Зброя для фінального полювання (крит по оглушеному монстру)", "$150");

        // Footer feedback line
        GameObject footerBar = CreatePanel("FooterBar", card.transform, new Color(0.05f, 0.06f, 0.09f, 1f), raycastTarget: false);
        RectTransform fbRect = footerBar.GetComponent<RectTransform>();
        fbRect.anchorMin = new Vector2(0f, 0f);
        fbRect.anchorMax = new Vector2(1f, 0f);
        fbRect.pivot = new Vector2(0.5f, 0f);
        fbRect.anchoredPosition = Vector2.zero;
        fbRect.sizeDelta = new Vector2(0f, 52f);

        TextMeshProUGUI feedbackText = CreateText("FeedbackText", footerBar.transform, font, "Оберіть товар або операцію.", 16, FontStyles.Normal, TextAlignmentOptions.Center);
        StretchFull(feedbackText.GetComponent<RectTransform>());

        panelRoot.SetActive(false);

        BaseTerminalUI ui = rootObj.AddComponent<BaseTerminalUI>();
        SerializedObject so = new SerializedObject(ui);
        so.FindProperty("gameManager").objectReferenceValue = gameManager;
        so.FindProperty("outcomeUI").objectReferenceValue = outcomeUI;
        so.FindProperty("deliveryPoint").objectReferenceValue = deliveryPoint;

        so.FindProperty("medkitPrefab").objectReferenceValue = medkitPrefab;
        so.FindProperty("fuelCanisterPrefab").objectReferenceValue = fuelCanisterPrefab;
        so.FindProperty("defibrillatorPrefab").objectReferenceValue = defibPrefab;
        so.FindProperty("flarePrefab").objectReferenceValue = flarePrefab;
        so.FindProperty("huntingWeaponPrefab").objectReferenceValue = weaponPrefab;

        so.FindProperty("medkitPrice").intValue = 60;
        so.FindProperty("fuelCanisterPrice").intValue = 80;
        so.FindProperty("defibrillatorPrice").intValue = 200;
        so.FindProperty("flarePrice").intValue = 70;
        so.FindProperty("huntingWeaponPrice").intValue = 150;

        so.FindProperty("panelRoot").objectReferenceValue = panelRoot;
        so.FindProperty("headerBalanceText").objectReferenceValue = headerText;
        so.FindProperty("feedbackText").objectReferenceValue = feedbackText;
        so.FindProperty("closeButton").objectReferenceValue = closeBtn;

        so.FindProperty("payDebtButton").objectReferenceValue = payDebtBtn;
        so.FindProperty("payDebtButtonText").objectReferenceValue = payDebtBtnText;
        so.FindProperty("payReviveButton").objectReferenceValue = payReviveBtn;
        so.FindProperty("payReviveButtonText").objectReferenceValue = payReviveBtnText;

        so.FindProperty("buyMedkitButton").objectReferenceValue = buyMedkitBtn;
        so.FindProperty("buyFuelCanisterButton").objectReferenceValue = buyFuelBtn;
        so.FindProperty("buyDefibrillatorButton").objectReferenceValue = buyDefibBtn;
        so.FindProperty("buyFlareButton").objectReferenceValue = buyFlareBtn;
        so.FindProperty("buyHuntingWeaponButton").objectReferenceValue = buyWeaponBtn;

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ui);
        return ui;
    }

    private static Button CreateShopRow(
        Transform parent,
        TMP_FontAsset font,
        string name,
        float posY,
        string itemTitle,
        string description,
        string priceLabel)
    {
        GameObject row = CreatePanel(name, parent, new Color(0.13f, 0.16f, 0.21f, 0.92f), raycastTarget: false);
        SetTopAnchored(row.GetComponent<RectTransform>(), 22f, posY, 736f, 58f);

        TextMeshProUGUI titleTxt = CreateText("Title", row.transform, font, itemTitle, 17, FontStyles.Bold, TextAlignmentOptions.Left);
        RectTransform tr = titleTxt.GetComponent<RectTransform>();
        tr.anchorMin = new Vector2(0f, 0.48f);
        tr.anchorMax = new Vector2(0.75f, 1f);
        tr.offsetMin = new Vector2(14f, 0f);
        tr.offsetMax = new Vector2(0f, -4f);

        TextMeshProUGUI descTxt = CreateText("Description", row.transform, font, description, 13, FontStyles.Normal, TextAlignmentOptions.Left);
        descTxt.color = new Color(0.75f, 0.78f, 0.84f);
        RectTransform dr = descTxt.GetComponent<RectTransform>();
        dr.anchorMin = new Vector2(0f, 0f);
        dr.anchorMax = new Vector2(0.75f, 0.50f);
        dr.offsetMin = new Vector2(14f, 4f);
        dr.offsetMax = Vector2.zero;

        Button buyBtn = CreateButton("Btn_Buy", row.transform, font, $"Купити  {priceLabel}", new Color(0.18f, 0.52f, 0.62f), 15);
        RectTransform br = buyBtn.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.77f, 0.14f);
        br.anchorMax = new Vector2(0.98f, 0.86f);
        br.offsetMin = Vector2.zero;
        br.offsetMax = Vector2.zero;

        return buyBtn;
    }

    private static void BuildWerewolfBossBar(GameHUD gameHud, TMP_FontAsset font)
    {
        Transform hudTransform = gameHud.transform;
        Transform existing = hudTransform.Find(BossBarPanelName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject panel = CreatePanel(BossBarPanelName, hudTransform, new Color(0.08f, 0.04f, 0.06f, 0.84f), raycastTarget: false);
        Undo.RegisterCreatedObjectUndo(panel, "Create Werewolf Boss Bar");
        RectTransform pRect = panel.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.5f, 1f);
        pRect.anchorMax = new Vector2(0.5f, 1f);
        pRect.pivot = new Vector2(0.5f, 1f);
        pRect.anchoredPosition = new Vector2(0f, -24f);
        pRect.sizeDelta = new Vector2(540f, 64f);

        TextMeshProUGUI bossText = CreateText("WerewolfBossText", panel.transform, font, "ВОВКУЛАКА: 100 / 100 HP", 16, FontStyles.Bold, TextAlignmentOptions.Center);
        RectTransform btRect = bossText.GetComponent<RectTransform>();
        btRect.anchorMin = new Vector2(0f, 0.48f);
        btRect.anchorMax = new Vector2(1f, 1f);
        btRect.offsetMin = new Vector2(10f, 0f);
        btRect.offsetMax = new Vector2(-10f, -4f);

        GameObject barBg = CreatePanel("Bar_BG", panel.transform, new Color(0.18f, 0.16f, 0.18f, 0.95f), raycastTarget: false);
        RectTransform bgRect = barBg.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0f);
        bgRect.anchorMax = new Vector2(1f, 0f);
        bgRect.pivot = new Vector2(0.5f, 0f);
        bgRect.anchoredPosition = new Vector2(0f, 10f);
        bgRect.sizeDelta = new Vector2(-28f, 16f);

        GameObject fillObj = CreatePanel("Bar_Fill", barBg.transform, new Color(0.85f, 0.16f, 0.18f, 1f), raycastTarget: false);
        StretchFull(fillObj.GetComponent<RectTransform>());
        Image fillImg = fillObj.GetComponent<Image>();
        fillImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImg.fillAmount = 1f;

        panel.SetActive(false);

        SerializedObject hudSo = new SerializedObject(gameHud);
        hudSo.FindProperty("werewolfBossPanel").objectReferenceValue = panel;
        hudSo.FindProperty("werewolfBossText").objectReferenceValue = bossText;
        hudSo.FindProperty("werewolfHealthFill").objectReferenceValue = fillImg;
        hudSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(gameHud);
    }

    #endregion

    #region Helpers

    private static void CreateDecorativeChild(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;
        if (type == PrimitiveType.Cylinder && name == "Barrel")
            obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
            Object.DestroyImmediate(col);

        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null)
            rend.sharedMaterial = mat;
    }

    private static Material GetOrCreateMaterial(string name, Color baseColor, Color? emission = null, float smoothness = 0.25f)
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
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);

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

    private static GameObject CreatePanel(string name, Transform parent, Color color, bool raycastTarget)
    {
        GameObject obj = CreateUIObject(name, parent);
        Image img = obj.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycastTarget;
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

    private static Button CreateButton(string name, Transform parent, TMP_FontAsset font, string label, Color bgColor, float fontSize)
    {
        return CreateButton(name, parent, font, label, bgColor, fontSize, out _);
    }

    private static Button CreateButton(
        string name,
        Transform parent,
        TMP_FontAsset font,
        string label,
        Color bgColor,
        float fontSize,
        out TextMeshProUGUI labelText)
    {
        GameObject btnObj = CreatePanel(name, parent, bgColor, raycastTarget: true);
        Button button = btnObj.AddComponent<Button>();

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
        colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.48f, 0.65f);
        button.colors = colors;

        labelText = CreateText("Label", btnObj.transform, font, label, fontSize, FontStyles.Bold, TextAlignmentOptions.Center);
        StretchFull(labelText.GetComponent<RectTransform>());
        return button;
    }

    private static void SetTopAnchored(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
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

    #endregion
}
