using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class Stage2SetupBuilder
{
    private const string HudRootName = "Stage2_HUD";
    private const string OutcomeRootName = "Stage2_OutcomePanel";
    private const string SourceTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
    private const string DynamicFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF Dynamic.asset";

    [MenuItem("DebtHunt/Setup Stage 2 (Cycle, Economy & HUD)")]
    public static void SetupStage2()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Stage 2 (Cycle, Economy & HUD)");
        int undoGroup = Undo.GetCurrentGroup();

        TMP_FontAsset cyrillicFont = EnsureDynamicCyrillicFont();

        // 1. Managers: GameManager + DayNightCycle
        GameManager gameManager = EnsureManagers(out DayNightCycle dayNightCycle);

        // 2. Player: PlayerInventory + LootHoldPoint
        PlayerController playerController = Object.FindFirstObjectByType<PlayerController>();
        PlayerInventory playerInventory = EnsurePlayerInventory(playerController);

        // 3. Wire GameManager references
        SerializedObject gmSo = new SerializedObject(gameManager);
        gmSo.FindProperty("dayNightCycle").objectReferenceValue = dayNightCycle;
        if (playerController != null)
            gmSo.FindProperty("playerController").objectReferenceValue = playerController;
        if (playerInventory != null)
            gmSo.FindProperty("slotInventory").objectReferenceValue = playerInventory;
        gmSo.FindProperty("targetDebt").intValue = 1000;
        gmSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(gameManager);

        // 4. Canvas + Minimal HUD + Outcome Panel
        Canvas canvas = EnsureCanvas();
        UpgradeExistingPromptsFont(canvas, cyrillicFont);

        GameHUD gameHud = BuildMinimalHUD(canvas.transform, cyrillicFont, gameManager, dayNightCycle, playerInventory);
        DebtOutcomeUI outcomeUI = BuildOutcomePanel(canvas.transform, cyrillicFont, gameManager, playerController);

        // 5. Wire BaseTerminal, LootDropZone, and ResourceSpawner
        WireSceneInteractablesAndSpawners(gameManager, dayNightCycle, outcomeUI);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = gameHud.gameObject;

        Debug.Log(
            "[Stage2SetupBuilder] Етап 2 успішно налаштовано: DayNightCycle (6 діб), GameManager (борг $1000), " +
            "PlayerInventory (4 слоти), BaseTerminal, LootDropZone, ResourceSpawner та мінімальний HUD на Canvas.",
            gameHud);
    }

    private static GameManager EnsureManagers(out DayNightCycle dayNightCycle)
    {
        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        GameObject managersObj;

        if (gm == null)
        {
            managersObj = GameObject.Find("Managers");
            if (managersObj == null)
            {
                managersObj = new GameObject("Managers");
                Undo.RegisterCreatedObjectUndo(managersObj, "Create Managers");
            }

            gm = Undo.AddComponent<GameManager>(managersObj);
        }
        else
        {
            managersObj = gm.gameObject;
        }

        dayNightCycle = Object.FindFirstObjectByType<DayNightCycle>();
        if (dayNightCycle == null)
            dayNightCycle = Undo.AddComponent<DayNightCycle>(managersObj);

        // Wire Directional Light & force canonical Day/Dusk/Night lighting & fog preset into DayNightCycle
        Light dirLight = FindDirectionalLight();
        Undo.RecordObject(dayNightCycle, "Configure DayNightCycle Preset");
        dayNightCycle.ApplyCanonicalPhasePreset(dirLight);
        EditorUtility.SetDirty(dayNightCycle);

        return gm;
    }

    private static PlayerInventory EnsurePlayerInventory(PlayerController playerController)
    {
        GameObject playerObj = null;

        if (playerController != null)
        {
            playerObj = playerController.gameObject;
        }
        else
        {
            PlayerInteraction interaction = Object.FindFirstObjectByType<PlayerInteraction>();
            if (interaction != null)
                playerObj = interaction.gameObject;
        }

        if (playerObj == null)
        {
            Debug.LogWarning("[Stage2SetupBuilder] Об'єкт гравця не знайдено у сцені — додайте PlayerInventory вручну.");
            return null;
        }

        PlayerInventory inventory = playerObj.GetComponent<PlayerInventory>();
        if (inventory == null)
            inventory = Undo.AddComponent<PlayerInventory>(playerObj);

        SerializedObject invSo = new SerializedObject(inventory);
        SerializedProperty holdProp = invSo.FindProperty("itemHoldPoint");

        if (holdProp.objectReferenceValue == null)
        {
            Camera playerCamera = playerObj.GetComponentInChildren<Camera>();
            Transform holdParent = playerCamera != null ? playerCamera.transform : playerObj.transform;

            Transform existingHold = holdParent.Find("LootHoldPoint");
            if (existingHold == null)
            {
                GameObject holdObj = new GameObject("LootHoldPoint");
                Undo.RegisterCreatedObjectUndo(holdObj, "Create LootHoldPoint");
                holdObj.transform.SetParent(holdParent, false);
                holdObj.transform.localPosition = new Vector3(-0.36f, -0.30f, 0.72f);
                holdObj.transform.localRotation = Quaternion.identity;
                existingHold = holdObj.transform;
            }

            holdProp.objectReferenceValue = existingHold;
            invSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(inventory);
        }

        return inventory;
    }

    private static Canvas EnsureCanvas()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create Canvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
        }

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        return canvas;
    }

    private static GameHUD BuildMinimalHUD(
        Transform canvasTransform,
        TMP_FontAsset font,
        GameManager gameManager,
        DayNightCycle dayNightCycle,
        PlayerInventory playerInventory)
    {
        Transform existingHud = canvasTransform.Find(HudRootName);
        if (existingHud != null)
            Undo.DestroyObjectImmediate(existingHud.gameObject);

        GameObject hudObj = CreateUIObject(HudRootName, canvasTransform);
        Undo.RegisterCreatedObjectUndo(hudObj, "Create Stage2 HUD");
        StretchFull(hudObj.GetComponent<RectTransform>());

        // Full-Screen Red Damage Flash Overlay (non-blocking raycast, transparent by default)
        GameObject flashObj = CreatePanel("DamageFlashOverlay", hudObj.transform, new Color(0.72f, 0.04f, 0.06f, 0f));
        StretchFull(flashObj.GetComponent<RectTransform>());
        Image damageFlashOverlay = flashObj.GetComponent<Image>();
        damageFlashOverlay.raycastTarget = false;

        // Top-Left Panel: Day & Phase Timer
        GameObject topLeftPanel = CreatePanel("TopLeft_DayPanel", hudObj.transform, new Color(0.05f, 0.07f, 0.10f, 0.80f));
        RectTransform tlRect = topLeftPanel.GetComponent<RectTransform>();
        tlRect.anchorMin = new Vector2(0f, 1f);
        tlRect.anchorMax = new Vector2(0f, 1f);
        tlRect.pivot = new Vector2(0f, 1f);
        tlRect.anchoredPosition = new Vector2(24f, -24f);
        tlRect.sizeDelta = new Vector2(340f, 92f);

        TextMeshProUGUI dayPhaseText = CreateText("DayPhaseText", topLeftPanel.transform, font, "ДЕНЬ 1 / 6  —  ДЕНЬ", 24, FontStyles.Bold, TextAlignmentOptions.Left);
        RectTransform dptRect = dayPhaseText.GetComponent<RectTransform>();
        dptRect.anchorMin = new Vector2(0f, 0.5f);
        dptRect.anchorMax = new Vector2(1f, 1f);
        dptRect.offsetMin = new Vector2(16f, 2f);
        dptRect.offsetMax = new Vector2(-12f, -10f);

        TextMeshProUGUI phaseTimerText = CreateText("PhaseTimerText", topLeftPanel.transform, font, "До ночі: 03:30", 20, FontStyles.Normal, TextAlignmentOptions.Left);
        RectTransform pttRect = phaseTimerText.GetComponent<RectTransform>();
        pttRect.anchorMin = new Vector2(0f, 0f);
        pttRect.anchorMax = new Vector2(1f, 0.5f);
        pttRect.offsetMin = new Vector2(16f, 10f);
        pttRect.offsetMax = new Vector2(-12f, -2f);

        // Top-Left Sub-Panel: Base Generator Fuel Indicator
        GameObject genPanel = CreatePanel("TopLeft_GeneratorPanel", hudObj.transform, new Color(0.05f, 0.07f, 0.10f, 0.78f));
        RectTransform genRect = genPanel.GetComponent<RectTransform>();
        genRect.anchorMin = new Vector2(0f, 1f);
        genRect.anchorMax = new Vector2(0f, 1f);
        genRect.pivot = new Vector2(0f, 1f);
        genRect.anchoredPosition = new Vector2(24f, -124f);
        genRect.sizeDelta = new Vector2(340f, 52f);

        TextMeshProUGUI generatorStatusText = CreateText("GeneratorStatusText", genPanel.transform, font, "ГЕНЕРАТОР: ВИМК (35%)", 15, FontStyles.Bold, TextAlignmentOptions.Left);
        RectTransform gstRect = generatorStatusText.GetComponent<RectTransform>();
        gstRect.anchorMin = new Vector2(0f, 0.45f);
        gstRect.anchorMax = new Vector2(1f, 1f);
        gstRect.offsetMin = new Vector2(14f, 0f);
        gstRect.offsetMax = new Vector2(-12f, -4f);

        GameObject genBarBg = CreatePanel("GeneratorFuelBar_BG", genPanel.transform, new Color(0.16f, 0.18f, 0.22f, 0.9f));
        RectTransform genBgRect = genBarBg.GetComponent<RectTransform>();
        genBgRect.anchorMin = new Vector2(0f, 0f);
        genBgRect.anchorMax = new Vector2(1f, 0f);
        genBgRect.pivot = new Vector2(0.5f, 0f);
        genBgRect.anchoredPosition = new Vector2(0f, 8f);
        genBgRect.sizeDelta = new Vector2(-28f, 10f);

        GameObject genBarFillObj = CreatePanel("GeneratorFuelBar_Fill", genBarBg.transform, new Color(0.45f, 0.95f, 0.65f, 1f));
        StretchFull(genBarFillObj.GetComponent<RectTransform>());
        Image generatorFuelBarFill = genBarFillObj.GetComponent<Image>();
        generatorFuelBarFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        generatorFuelBarFill.type = Image.Type.Filled;
        generatorFuelBarFill.fillMethod = Image.FillMethod.Horizontal;
        generatorFuelBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        generatorFuelBarFill.fillAmount = 0.35f;

        // Top-Right Panel: Money / Target Debt
        GameObject topRightPanel = CreatePanel("TopRight_EconomyPanel", hudObj.transform, new Color(0.06f, 0.08f, 0.11f, 0.72f));
        RectTransform trRect = topRightPanel.GetComponent<RectTransform>();
        trRect.anchorMin = new Vector2(1f, 1f);
        trRect.anchorMax = new Vector2(1f, 1f);
        trRect.pivot = new Vector2(1f, 1f);
        trRect.anchoredPosition = new Vector2(-24f, -24f);
        trRect.sizeDelta = new Vector2(390f, 92f);

        TextMeshProUGUI economyText = CreateText("EconomyText", topRightPanel.transform, font, "$0 / $1000", 26, FontStyles.Bold, TextAlignmentOptions.Right);
        RectTransform etRect = economyText.GetComponent<RectTransform>();
        etRect.anchorMin = new Vector2(0f, 0.45f);
        etRect.anchorMax = new Vector2(1f, 1f);
        etRect.offsetMin = new Vector2(12f, 2f);
        etRect.offsetMax = new Vector2(-16f, -10f);

        TextMeshProUGUI statusText = CreateText("StatusText", topRightPanel.transform, font, "Збирайте лут і здавайте на базі", 15, FontStyles.Normal, TextAlignmentOptions.Right);
        RectTransform stRect = statusText.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0f, 0f);
        stRect.anchorMax = new Vector2(1f, 0.45f);
        stRect.offsetMin = new Vector2(12f, 10f);
        stRect.offsetMax = new Vector2(-16f, -2f);

        // Bottom-Center Panel: 4 Inventory Slots
        GameObject hotbar = CreateUIObject("BottomCenter_InventorySlots", hudObj.transform);
        RectTransform hbRect = hotbar.GetComponent<RectTransform>();
        hbRect.anchorMin = new Vector2(0.5f, 0f);
        hbRect.anchorMax = new Vector2(0.5f, 0f);
        hbRect.pivot = new Vector2(0.5f, 0f);
        hbRect.anchoredPosition = new Vector2(0f, 24f);
        hbRect.sizeDelta = new Vector2(616f, 92f);

        HorizontalLayoutGroup hlg = hotbar.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;

        Image[] slotBackgrounds = new Image[PlayerInventory.SlotCount];
        Image[] slotAccentBars = new Image[PlayerInventory.SlotCount];
        TextMeshProUGUI[] slotItemTexts = new TextMeshProUGUI[PlayerInventory.SlotCount];
        TextMeshProUGUI[] slotValueTexts = new TextMeshProUGUI[PlayerInventory.SlotCount];

        for (int i = 0; i < PlayerInventory.SlotCount; i++)
        {
            GameObject slotObj = CreatePanel($"Slot_{i + 1}", hotbar.transform, new Color(0.10f, 0.12f, 0.16f, 0.78f));
            slotBackgrounds[i] = slotObj.GetComponent<Image>();

            // Color-coded top category accent marker bar
            GameObject accentObj = CreatePanel("CategoryAccentBar", slotObj.transform, new Color(0.22f, 0.25f, 0.30f, 0.6f));
            RectTransform acRect = accentObj.GetComponent<RectTransform>();
            acRect.anchorMin = new Vector2(0f, 1f);
            acRect.anchorMax = new Vector2(1f, 1f);
            acRect.pivot = new Vector2(0.5f, 1f);
            acRect.anchoredPosition = Vector2.zero;
            acRect.sizeDelta = new Vector2(0f, 5f);
            slotAccentBars[i] = accentObj.GetComponent<Image>();

            // Slot number badge (1..4)
            TextMeshProUGUI keyBadge = CreateText("KeyNumber", slotObj.transform, font, $"{i + 1}", 14, FontStyles.Bold, TextAlignmentOptions.TopLeft);
            keyBadge.color = new Color(0.75f, 0.78f, 0.85f);
            RectTransform kbRect = keyBadge.GetComponent<RectTransform>();
            kbRect.anchorMin = new Vector2(0f, 0.7f);
            kbRect.anchorMax = new Vector2(0.4f, 1f);
            kbRect.offsetMin = new Vector2(8f, 0f);
            kbRect.offsetMax = new Vector2(0f, -6f);

            // Item name
            TextMeshProUGUI itemText = CreateText("ItemName", slotObj.transform, font, "—", 15, FontStyles.Bold, TextAlignmentOptions.Center);
            itemText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform itRect = itemText.GetComponent<RectTransform>();
            itRect.anchorMin = new Vector2(0f, 0.25f);
            itRect.anchorMax = new Vector2(1f, 0.8f);
            itRect.offsetMin = new Vector2(6f, 0f);
            itRect.offsetMax = new Vector2(-6f, 0f);
            slotItemTexts[i] = itemText;

            // Value label
            TextMeshProUGUI valueText = CreateText("ItemValue", slotObj.transform, font, "", 14, FontStyles.Normal, TextAlignmentOptions.Bottom);
            valueText.color = new Color(0.45f, 0.95f, 0.50f);
            RectTransform vtRect = valueText.GetComponent<RectTransform>();
            vtRect.anchorMin = new Vector2(0f, 0f);
            vtRect.anchorMax = new Vector2(1f, 0.3f);
            vtRect.offsetMin = new Vector2(6f, 6f);
            vtRect.offsetMax = new Vector2(-6f, 0f);
            slotValueTexts[i] = valueText;
        }

        // Controls hint under hotbar
        TextMeshProUGUI controlsHint = CreateText("ControlsHint", hudObj.transform, font, "[E] Взаєм.  |  [F] Ліхтарик  |  [Shift] Спринт  |  [Ctrl] Присід  |  [1-4] Слоти  |  [G / Shift+G] Викинути  |  [F9] Мережа", 13, FontStyles.Normal, TextAlignmentOptions.Center);
        controlsHint.color = new Color(0.8f, 0.82f, 0.86f, 0.78f);
        RectTransform chRect = controlsHint.GetComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0.5f, 0f);
        chRect.anchorMax = new Vector2(0.5f, 0f);
        chRect.pivot = new Vector2(0.5f, 0f);
        chRect.anchoredPosition = new Vector2(0f, 4f);
        chRect.sizeDelta = new Vector2(820f, 20f);

        GameHUD hud = hudObj.AddComponent<GameHUD>();
        SerializedObject hudSo = new SerializedObject(hud);
        hudSo.FindProperty("gameManager").objectReferenceValue = gameManager;
        hudSo.FindProperty("dayNightCycle").objectReferenceValue = dayNightCycle;
        hudSo.FindProperty("playerInventory").objectReferenceValue = playerInventory;
        hudSo.FindProperty("dayPhaseText").objectReferenceValue = dayPhaseText;
        hudSo.FindProperty("phaseTimerText").objectReferenceValue = phaseTimerText;
        hudSo.FindProperty("economyText").objectReferenceValue = economyText;
        hudSo.FindProperty("statusText").objectReferenceValue = statusText;
        hudSo.FindProperty("generatorStatusText").objectReferenceValue = generatorStatusText;
        hudSo.FindProperty("generatorFuelBarFill").objectReferenceValue = generatorFuelBarFill;
        hudSo.FindProperty("damageFlashOverlay").objectReferenceValue = damageFlashOverlay;

        AssignArray(hudSo.FindProperty("slotBackgrounds"), slotBackgrounds);
        AssignArray(hudSo.FindProperty("slotAccentBars"), slotAccentBars);
        AssignArray(hudSo.FindProperty("slotItemTexts"), slotItemTexts);
        AssignArray(hudSo.FindProperty("slotValueTexts"), slotValueTexts);

        hudSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hud);
        return hud;
    }

    private static DebtOutcomeUI BuildOutcomePanel(
        Transform canvasTransform,
        TMP_FontAsset font,
        GameManager gameManager,
        PlayerController playerController)
    {
        Transform existing = canvasTransform.Find(OutcomeRootName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject rootObj = CreateUIObject(OutcomeRootName, canvasTransform);
        Undo.RegisterCreatedObjectUndo(rootObj, "Create Stage2 Outcome Panel");
        StretchFull(rootObj.GetComponent<RectTransform>());

        // Modal dimmer + dialog card (disabled by default in Play mode via DebtOutcomeUI.Start)
        GameObject panelRoot = CreatePanel("DialogBackdrop", rootObj.transform, new Color(0f, 0f, 0f, 0.62f));
        StretchFull(panelRoot.GetComponent<RectTransform>());

        GameObject card = CreatePanel("DialogCard", panelRoot.transform, new Color(0.10f, 0.12f, 0.16f, 0.96f));
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(560f, 290f);

        TextMeshProUGUI titleText = CreateText("Title", card.transform, font, "БОРГ СПЛАЧЕНО!", 32, FontStyles.Bold, TextAlignmentOptions.Center);
        RectTransform tRect = titleText.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0.72f);
        tRect.anchorMax = new Vector2(1f, 0.96f);
        tRect.offsetMin = new Vector2(20f, 0f);
        tRect.offsetMax = new Vector2(-20f, 0f);

        TextMeshProUGUI descText = CreateText("Description", card.transform, font, "Оберіть подальшу дію:", 19, FontStyles.Normal, TextAlignmentOptions.Center);
        descText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform dRect = descText.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0f, 0.34f);
        dRect.anchorMax = new Vector2(1f, 0.72f);
        dRect.offsetMin = new Vector2(24f, 0f);
        dRect.offsetMax = new Vector2(-24f, 0f);

        Button evacuateBtn = CreateButton("Btn_Evacuate", card.transform, font, "Евакуюватися [F1]", new Color(0.18f, 0.58f, 0.28f));
        RectTransform ebRect = evacuateBtn.GetComponent<RectTransform>();
        ebRect.anchorMin = new Vector2(0.06f, 0.08f);
        ebRect.anchorMax = new Vector2(0.47f, 0.28f);
        ebRect.offsetMin = Vector2.zero;
        ebRect.offsetMax = Vector2.zero;

        Button stayBtn = CreateButton("Btn_Stay", card.transform, font, "Залишитися на полювання [F2]", new Color(0.62f, 0.40f, 0.14f));
        RectTransform sbRect = stayBtn.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.53f, 0.08f);
        sbRect.anchorMax = new Vector2(0.94f, 0.28f);
        sbRect.offsetMin = Vector2.zero;
        sbRect.offsetMax = Vector2.zero;

        panelRoot.SetActive(false);

        DebtOutcomeUI outcomeUI = rootObj.AddComponent<DebtOutcomeUI>();
        SerializedObject uiSo = new SerializedObject(outcomeUI);
        uiSo.FindProperty("gameManager").objectReferenceValue = gameManager;
        if (playerController != null)
            uiSo.FindProperty("playerController").objectReferenceValue = playerController;
        uiSo.FindProperty("panelRoot").objectReferenceValue = panelRoot;
        uiSo.FindProperty("titleText").objectReferenceValue = titleText;
        uiSo.FindProperty("descriptionText").objectReferenceValue = descText;
        uiSo.FindProperty("evacuateButton").objectReferenceValue = evacuateBtn;
        uiSo.FindProperty("stayButton").objectReferenceValue = stayBtn;
        uiSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(outcomeUI);

        return outcomeUI;
    }

    private static void WireSceneInteractablesAndSpawners(GameManager gameManager, DayNightCycle dayNightCycle, DebtOutcomeUI outcomeUI)
    {
        BaseTerminal[] terminals = Object.FindObjectsByType<BaseTerminal>(FindObjectsSortMode.None);
        for (int i = 0; i < terminals.Length; i++)
        {
            SerializedObject so = new SerializedObject(terminals[i]);
            so.FindProperty("gameManager").objectReferenceValue = gameManager;
            so.FindProperty("outcomeUI").objectReferenceValue = outcomeUI;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(terminals[i]);
        }

        LootDropZone[] dropZones = Object.FindObjectsByType<LootDropZone>(FindObjectsSortMode.None);
        for (int i = 0; i < dropZones.Length; i++)
        {
            SerializedObject so = new SerializedObject(dropZones[i]);
            so.FindProperty("gameManager").objectReferenceValue = gameManager;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dropZones[i]);
        }

        ResourceSpawner[] spawners = Object.FindObjectsByType<ResourceSpawner>(FindObjectsSortMode.None);
        for (int i = 0; i < spawners.Length; i++)
        {
            SerializedObject so = new SerializedObject(spawners[i]);
            so.FindProperty("dayNightCycle").objectReferenceValue = dayNightCycle;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawners[i]);
        }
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
        {
            dynamicFont.atlasTexture.name = "LiberationSans SDF Dynamic Atlas";
            AssetDatabase.AddObjectToAsset(dynamicFont.atlasTexture, dynamicFont);
        }

        if (dynamicFont.material != null)
        {
            dynamicFont.material.name = "LiberationSans SDF Dynamic Material";
            AssetDatabase.AddObjectToAsset(dynamicFont.material, dynamicFont);
        }

        AssetDatabase.SaveAssets();
        return dynamicFont;
    }

    private static void UpgradeExistingPromptsFont(Canvas canvas, TMP_FontAsset cyrillicFont)
    {
        if (canvas == null || cyrillicFont == null)
            return;

        TextMeshProUGUI[] existingTexts = canvas.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < existingTexts.Length; i++)
        {
            TextMeshProUGUI txt = existingTexts[i];
            if (txt.font == null || txt.font.name == "LiberationSans SDF")
            {
                Undo.RecordObject(txt, "Assign Cyrillic TMP Font");
                txt.font = cyrillicFont;
                EditorUtility.SetDirty(txt);
            }
        }
    }

    private static Light FindDirectionalLight()
    {
        if (RenderSettings.sun != null)
            return RenderSettings.sun;

        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
                return lights[i];
        }

        return null;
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

    private static Button CreateButton(string name, Transform parent, TMP_FontAsset font, string label, Color bgColor)
    {
        GameObject btnObj = CreatePanel(name, parent, bgColor);
        Button button = btnObj.AddComponent<Button>();

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        button.colors = colors;

        TextMeshProUGUI txt = CreateText("Label", btnObj.transform, font, label, 17, FontStyles.Bold, TextAlignmentOptions.Center);
        StretchFull(txt.GetComponent<RectTransform>());

        return button;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void AssignArray<T>(SerializedProperty prop, T[] items) where T : Object
    {
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
