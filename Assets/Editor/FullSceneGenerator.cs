using System.Text;
using kcp2k;
using Mirror;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class FullSceneGenerator
{
    private const string PlayerNetworkedPrefabPath = "Assets/Prefabs/PlayerNetworked.prefab";
    private const string SourceTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
    private const string DynamicFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF Dynamic.asset";

    private static readonly string[] GeneratedRootNames =
    {
        "Base_Prototype",
        "Forest_Prototype",
        "Navigation_NavMesh",
        "Werewolf_System",
        "TestMedkits",
        "TerminalDeliveryPoint"
    };

    private static readonly string[] GeneratedCanvasPanels =
    {
        "Stage2_HUD",
        "Stage2_OutcomePanel",
        "Stage5_TerminalUI",
        "Stage6_LobbyUI"
    };

    [MenuItem("DebtHunt/Generate Full Scene (One-Click)", priority = 0)]
    public static void GenerateFullScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        bool hasExistingGenerated = HasAnyPreviouslyGeneratedObjects(activeScene);

        string dialogMessage = hasExistingGenerated
            ? "У сцені вже знайдено раніше згенеровані об'єкти Debt Hunt.\n\n" +
              "Попередні згенеровані корені (Base_Prototype, Forest_Prototype, Navigation_NavMesh, Werewolf_System) " +
              "та UI-панелі будуть очищені й зібрані заново без дублікатів.\n\nПродовжити?"
            : "Буде згенеровано повну ігрову сцену Debt Hunt з нуля (база 25×25 м, ліс 320×320 м, цикл дня/ночі, " +
              "економіка, виживання, NavMesh, ШІ Вовкулака, магазин, дефібрилятор і Mirror Co-op).\n\nПродовжити?";

        if (!EditorUtility.DisplayDialog("Debt Hunt — Generate Full Scene", dialogMessage, "Згенерувати", "Скасувати"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("DebtHunt — Generate Full Scene (One-Click)");
        int undoGroup = Undo.GetCurrentGroup();

        try
        {
            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Очищення старих об'єктів та підготовка сцени...", 0.05f);

            // 1. Clean previous generated roots & UI panels for strict idempotency
            CleanupPreviousGeneratedObjects(activeScene);

            // 2. Ensure base environment & UI scaffold (works on a 100% empty scene)
            EnsureDirectionalLight();
            EnsureManagersRoot();
            RemoveStandaloneDefaultCameras();

            Canvas canvas = EnsureCanvasAndEventSystem();
            TMP_FontAsset font = EnsureDynamicCyrillicFont();
            InteractionUI interactionUI = EnsureInteractionPrompt(canvas.transform, font);

            // 3. Ensure PlayerNetworked.prefab exists & active Player template is ready for Stages 1-5
            EnsureActivePlayerTemplateForBuild(interactionUI);

            // 4. Sequentially execute all 7 stages
            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 1/7: Побудова Base_Prototype (25×25 м)...", 0.16f);
            BasePrototypeBuilder.BuildBasePrototype();

            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 2/7: Побудова Forest_Prototype (320×320 м)...", 0.30f);
            ForestPrototypeBuilder.BuildForestPrototype();

            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 3/7: Етап 2 — Цикл дня/ночі, економіка та HUD...", 0.45f);
            Stage2SetupBuilder.SetupStage2();

            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 4/7: Етап 3 — Виживання, світло, шум, аптечки...", 0.58f);
            Stage3SetupBuilder.SetupStage3();

            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 5/7: Етап 4 — Запікання NavMesh та ШІ Вовкулака...", 0.72f);
            Stage4SetupBuilder.SetupStage4();

            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 6/7: Етап 5 — Термінал магазину, дефібрилятор, фінальне полювання...", 0.85f);
            Stage5SetupBuilder.SetupStage5();

            EditorUtility.DisplayProgressBar("Debt Hunt Full Scene Generator", "Етап 7/7: Етап 6 — Mirror Networking, префаб гравця та LobbyUI...", 0.95f);
            Stage6MultiplayerBuilder.SetupStage6Mirror();

            // Final pass: make sure no standalone camera slipped in & template Player is disabled cleanly
            RemoveStandaloneDefaultCameras();
            EnsurePlayerTemplateDisabled();

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            LogValidationSummary();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    #region Cleanup & Idempotency

    private static bool HasAnyPreviouslyGeneratedObjects(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            string rootName = roots[i].name;
            for (int j = 0; j < GeneratedRootNames.Length; j++)
            {
                if (rootName == GeneratedRootNames[j])
                    return true;
            }
        }

        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas != null)
        {
            for (int i = 0; i < GeneratedCanvasPanels.Length; i++)
            {
                if (canvas.transform.Find(GeneratedCanvasPanels[i]) != null)
                    return true;
            }
        }

        return false;
    }

    private static void CleanupPreviousGeneratedObjects(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (root == null)
                continue;

            for (int j = 0; j < GeneratedRootNames.Length; j++)
            {
                if (root.name == GeneratedRootNames[j])
                {
                    Undo.DestroyObjectImmediate(root);
                    break;
                }
            }
        }

        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas != null)
        {
            for (int i = 0; i < GeneratedCanvasPanels.Length; i++)
            {
                Transform panel = canvas.transform.Find(GeneratedCanvasPanels[i]);
                if (panel != null)
                    Undo.DestroyObjectImmediate(panel.gameObject);
            }
        }
    }

    #endregion

    #region Base Environment, UI & Player Scaffold

    private static void EnsureDirectionalLight()
    {
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                lights[i].gameObject.SetActive(true);
                RenderSettings.sun = lights[i];
                return;
            }
        }

        GameObject lightObj = new GameObject("Directional Light");
        Undo.RegisterCreatedObjectUndo(lightObj, "Create Directional Light");
        lightObj.transform.position = new Vector3(0f, 15f, 0f);
        lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        Light dirLight = lightObj.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(1.0f, 0.95f, 0.85f);
        dirLight.intensity = 1.25f;
        dirLight.shadows = LightShadows.Soft;

        RenderSettings.sun = dirLight;
    }

    private static void EnsureManagersRoot()
    {
        GameObject managers = GameObject.Find("Managers");
        if (managers != null)
            return;

        GameManager existingGm = Object.FindFirstObjectByType<GameManager>();
        if (existingGm != null)
            return;

        managers = new GameObject("Managers");
        Undo.RegisterCreatedObjectUndo(managers, "Create Managers Root");
    }

    private static void RemoveStandaloneDefaultCameras()
    {
        Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera cam = cameras[i];
            if (cam == null)
                continue;

            // Keep cameras belonging to Player / PlayerController hierarchies; remove standalone scene cameras
            if (cam.GetComponentInParent<PlayerController>(true) != null)
                continue;

            Undo.DestroyObjectImmediate(cam.gameObject);
        }
    }

    private static Canvas EnsureCanvasAndEventSystem()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create Canvas");
            canvasObj.layer = LayerMask.NameToLayer("UI");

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

    private static InteractionUI EnsureInteractionPrompt(Transform canvasTransform, TMP_FontAsset font)
    {
        InteractionUI existing = Object.FindFirstObjectByType<InteractionUI>();
        if (existing != null)
            return existing;

        GameObject promptObj = new GameObject("InteractionPromt", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(promptObj, "Create InteractionPromt");
        promptObj.layer = LayerMask.NameToLayer("UI");
        promptObj.transform.SetParent(canvasTransform, false);

        RectTransform rect = promptObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -95f);
        rect.sizeDelta = new Vector2(680f, 52f);

        TextMeshProUGUI tmp = promptObj.AddComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.text = "";
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;

        InteractionUI interactionUI = promptObj.AddComponent<InteractionUI>();
        SerializedObject so = new SerializedObject(interactionUI);
        so.FindProperty("promptText").objectReferenceValue = tmp;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(interactionUI);

        return interactionUI;
    }

    private static void EnsureActivePlayerTemplateForBuild(InteractionUI interactionUI)
    {
        // Step A: Guarantee PlayerNetworked.prefab exists from scratch if missing
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerNetworkedPrefabPath);
        if (playerPrefab == null)
        {
            DeathBackpack existingBag = AssetDatabase.LoadAssetAtPath<DeathBackpack>("Assets/Prefabs/DeathBackpack.prefab");
            playerPrefab = Stage6MultiplayerBuilder.EnsurePlayerNetworkedPrefab(existingBag);
        }

        // Step B: Find existing scene Player (even if disabled by a previous Stage 6 run) or instantiate one
        PlayerController[] existingPlayers = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        GameObject playerObj = null;

        if (existingPlayers.Length > 0)
        {
            playerObj = existingPlayers[0].gameObject;
            Undo.RecordObject(playerObj, "Temporarily Enable Scene Player Template");
            playerObj.SetActive(true);
            playerObj.transform.position = new Vector3(-2f, 1.05f, -5f);
            playerObj.transform.rotation = Quaternion.identity;

            // Remove any extra duplicate offline Player templates if present
            for (int i = 1; i < existingPlayers.Length; i++)
                Undo.DestroyObjectImmediate(existingPlayers[i].gameObject);
        }
        else if (playerPrefab != null)
        {
            playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            Undo.RegisterCreatedObjectUndo(playerObj, "Create Scene Player Template");
            playerObj.name = "Player";
            playerObj.transform.position = new Vector3(-2f, 1.05f, -5f);
            playerObj.transform.rotation = Quaternion.identity;
        }

        // Wire InteractionUI onto PlayerInteraction
        if (playerObj != null && interactionUI != null)
        {
            PlayerInteraction interaction = playerObj.GetComponent<PlayerInteraction>();
            if (interaction != null)
            {
                SerializedObject so = new SerializedObject(interaction);
                so.FindProperty("interactionUI").objectReferenceValue = interactionUI;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(interaction);
            }
        }
    }

    private static void EnsurePlayerTemplateDisabled()
    {
        PlayerController[] scenePlayers = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scenePlayers.Length; i++)
        {
            GameObject go = scenePlayers[i].gameObject;
            if (go.activeSelf)
            {
                Undo.RecordObject(go, "Disable Player Template for Mirror Host/Join");
                go.SetActive(false);
            }
        }
    }

    #endregion

    #region Validation Summary

    private static void LogValidationSummary()
    {
        StringBuilder sb = new StringBuilder();
        int warnings = 0;

        sb.AppendLine("========== [FullSceneGenerator] ПІДСУМОК ГЕНЕРАЦІЇ ТА ПЕРЕВІРКИ ЗВ'ЯЗКІВ ==========");

        // 1. Directional Light & Managers
        Light sun = RenderSettings.sun;
        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        DayNightCycle cycle = Object.FindFirstObjectByType<DayNightCycle>();
        FinalHuntManager hunt = Object.FindFirstObjectByType<FinalHuntManager>();

        AppendCheck(sb, sun != null, $"Directional Light (Sun): {(sun != null ? sun.name : "ВІДСУТНІЙ")}", ref warnings);
        AppendCheck(sb, gm != null && gm.GetComponent<NetworkIdentity>() != null, "GameManager + NetworkIdentity", ref warnings);
        AppendCheck(sb, cycle != null && cycle.GetComponent<NetworkIdentity>() != null, "DayNightCycle (6 діб) + NetworkIdentity", ref warnings);
        AppendCheck(sb, hunt != null, "FinalHuntManager", ref warnings);

        // 2. Base Prototype
        BaseGenerator gen = Object.FindFirstObjectByType<BaseGenerator>();
        BaseTerminal term = Object.FindFirstObjectByType<BaseTerminal>();
        LootDropZone dropZone = Object.FindFirstObjectByType<LootDropZone>();
        ElectricFence[] fences = Object.FindObjectsByType<ElectricFence>(FindObjectsSortMode.None);
        GameObject spawnContainer = GameObject.Find("SpawnPoints");
        int spawnCount = spawnContainer != null ? spawnContainer.transform.childCount : 0;

        AppendCheck(sb, gen != null && gen.GetComponent<NetworkIdentity>() != null, $"BaseGenerator + NetworkIdentity (Електропарканів: {fences.Length})", ref warnings);
        AppendCheck(sb, term != null && term.GetComponent<NetworkIdentity>() != null, "BaseTerminal + NetworkIdentity", ref warnings);
        AppendCheck(sb, dropZone != null, "LootDropZone", ref warnings);
        AppendCheck(sb, spawnCount >= 4, $"SpawnPoints ({spawnCount} точок)", ref warnings);

        // 3. Forest Prototype & Spawners
        ResourceSpawner spawner = Object.FindFirstObjectByType<ResourceSpawner>();
        SwampZone swamp = Object.FindFirstObjectByType<SwampZone>();
        FuelSpawnPoint[] fuelPoints = Object.FindObjectsByType<FuelSpawnPoint>(FindObjectsSortMode.None);
        LootSpawnPoint[] lootPoints = Object.FindObjectsByType<LootSpawnPoint>(FindObjectsSortMode.None);

        AppendCheck(sb, spawner != null && spawner.GetComponent<NetworkIdentity>() != null,
            $"ResourceSpawner + NetworkIdentity (FuelSpawn: {fuelPoints.Length}, LootSpawn: {lootPoints.Length})", ref warnings);
        AppendCheck(sb, swamp != null, "SwampZone (болото)", ref warnings);

        // 4. NavMesh & Werewolf
        NavMeshSurface navSurface = Object.FindFirstObjectByType<NavMeshSurface>();
        WerewolfAI werewolf = Object.FindFirstObjectByType<WerewolfAI>();

        AppendCheck(sb, navSurface != null && navSurface.navMeshData != null,
            $"NavMeshSurface запечено ({(navSurface != null && navSurface.navMeshData != null ? "OK" : "НЕ ЗАПЕЧЕНО")})", ref warnings);
        AppendCheck(sb, werewolf != null && werewolf.GetComponent<NetworkIdentity>() != null && werewolf.GetComponent<NetworkTransformReliable>() != null,
            "WerewolfAI + NetworkIdentity + NetworkTransformReliable", ref warnings);

        // 5. UI & Canvas
        InteractionUI interactionUI = Object.FindFirstObjectByType<InteractionUI>();
        GameHUD hud = Object.FindFirstObjectByType<GameHUD>();
        DebtOutcomeUI outcomeUI = Object.FindFirstObjectByType<DebtOutcomeUI>();
        BaseTerminalUI terminalUI = Object.FindFirstObjectByType<BaseTerminalUI>();
        LobbyUI lobbyUI = Object.FindFirstObjectByType<LobbyUI>();

        AppendCheck(sb, interactionUI != null, "Canvas → InteractionPromt (InteractionUI)", ref warnings);
        AppendCheck(sb, hud != null && outcomeUI != null, "Canvas → Stage2_HUD + Stage2_OutcomePanel", ref warnings);
        AppendCheck(sb, terminalUI != null, "Canvas → Stage5_TerminalUI (Магазин + Борг + Викуп)", ref warnings);
        AppendCheck(sb, lobbyUI != null, "Canvas → Stage6_LobbyUI (Host / Join)", ref warnings);

        // 6. Mirror NetworkManager & PlayerNetworked Prefab
        DebtHuntNetworkManager nm = Object.FindFirstObjectByType<DebtHuntNetworkManager>();
        KcpTransport kcp = nm != null ? nm.GetComponent<KcpTransport>() : null;
        NetworkSessionManager sessionMgr = nm != null ? nm.GetComponent<NetworkSessionManager>() : null;
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerNetworkedPrefabPath);
        Transform prefabCam = playerPrefab != null ? playerPrefab.transform.Find("Main Camera") : null;
        bool prefabValid = playerPrefab != null
            && playerPrefab.GetComponent<CharacterController>() != null
            && playerPrefab.GetComponent<NetworkIdentity>() != null
            && playerPrefab.GetComponent<NetworkTransformReliable>() != null
            && playerPrefab.GetComponent<PlayerController>() != null
            && playerPrefab.GetComponent<PlayerInteraction>() != null
            && playerPrefab.GetComponent<PlayerHealth>() != null
            && playerPrefab.GetComponent<PlayerFlashlight>() != null
            && playerPrefab.GetComponent<PlayerInventory>() != null
            && playerPrefab.GetComponent<FuelCarrier>() != null
            && playerPrefab.GetComponent<NetworkPlayerSetup>() != null
            && prefabCam != null
            && prefabCam.GetComponent<PlayerCamera>() != null
            && prefabCam.GetComponent<AudioListener>() != null
            && prefabCam.GetComponentInChildren<Light>(true) != null
            && prefabCam.Find("HandHoldPoint") != null;

        AppendCheck(sb, nm != null && kcp != null && sessionMgr != null,
            $"NetworkManager (DebtHuntNetworkManager + KcpTransport:{(kcp != null ? kcp.port : 0)}, SpawnPrefabs: {(nm != null ? nm.spawnPrefabs.Count : 0)})", ref warnings);
        AppendCheck(sb, prefabValid && nm != null && nm.playerPrefab == playerPrefab,
            $"PlayerNetworked.prefab (усі компоненти + HandHoldPoint + призначено у playerPrefab)", ref warnings);

        // Verify disabled scene template Player
        PlayerController[] allScenePlayers = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool templateDisabled = allScenePlayers.Length > 0 && !allScenePlayers[0].gameObject.activeSelf;
        AppendCheck(sb, templateDisabled, $"Шаблон Player у сцені вимкнений (SetActive(false)) — не дублюється при Host", ref warnings);

        sb.AppendLine(warnings == 0
            ? ">>> ВСІ ПЕРЕВІРКИ ПРОЙДЕНО УСПІШНО! Збережіть сцену (Ctrl+S), натисніть Play та оберіть Host."
            : $">>> Генерацію завершено з {warnings} попередженнями — перевірте рядки [WARN] вище.");

        if (warnings == 0)
            Debug.Log(sb.ToString());
        else
            Debug.LogWarning(sb.ToString());
    }

    private static void AppendCheck(StringBuilder sb, bool ok, string label, ref int warnings)
    {
        if (ok)
            sb.AppendLine($"  [OK]   {label}");
        else
        {
            warnings++;
            sb.AppendLine($"  [WARN] {label}");
        }
    }

    #endregion

    #region Font Helper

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

    #endregion
}
