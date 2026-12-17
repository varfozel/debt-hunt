using System.Collections.Generic;
using kcp2k;
using Mirror;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class Stage6MultiplayerBuilder
{
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string LootPrefabsFolder = "Assets/Prefabs/Loot";
    private const string MaterialsFolder = "Assets/Materials/Stage6";

    private const string PlayerNetworkedPrefabPath = "Assets/Prefabs/PlayerNetworked.prefab";
    private const string FuelCanisterPrefabPath = "Assets/Prefabs/FuelCanister.prefab";
    private const string DeathBackpackPrefabPath = "Assets/Prefabs/DeathBackpack.prefab";
    private const string WerewolfPrefabPath = "Assets/Prefabs/Werewolf.prefab";
    private const string BerryBushPrefabPath = "Assets/Prefabs/BerryBush.prefab";

    private const string MedkitPrefabPath = "Assets/Prefabs/Loot/Medkit.prefab";
    private const string DefibPrefabPath = "Assets/Prefabs/Loot/Defibrillator.prefab";
    private const string FlarePrefabPath = "Assets/Prefabs/Loot/Flare.prefab";
    private const string HuntingWeaponPrefabPath = "Assets/Prefabs/Loot/HuntingWeapon.prefab";
    private const string ForestMushroomPrefabPath = "Assets/Prefabs/Loot/ForestMushroom.prefab";
    private const string SwampMushroomPrefabPath = "Assets/Prefabs/Loot/SwampMushroom.prefab";
    private const string BerryClusterPrefabPath = "Assets/Prefabs/Loot/BerryCluster.prefab";

    private const string DynamicFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF Dynamic.asset";
    private const string SourceTtfPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";

    private const string NetworkManagerObjName = "NetworkManager";
    private const string LobbyUIRootName = "Stage6_LobbyUI";

    [MenuItem("DebtHunt/Setup Stage 6 (Co-op Mirror Networking)")]
    public static void SetupStage6Mirror()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Stage 6 (Co-op Mirror Networking)");
        int undoGroup = Undo.GetCurrentGroup();

        TMP_FontAsset font = EnsureDynamicCyrillicFont();

        // Ensure natural foraging prefabs (ForestMushroom, SwampMushroom, BerryCluster, BerryBush) exist
        ForestPrototypeBuilder.EnsureNaturalResourcePrefabs();

        // 1. Add Mirror NetworkIdentity (+ NetworkTransformReliable where needed) & clean any old missing scripts on prefabs
        List<GameObject> spawnablePrefabs = new List<GameObject>();

        GameObject deathBackpackPrefab = EnsureMirrorOnPrefab(DeathBackpackPrefabPath, addTransform: false, SyncDirection.ServerToClient);
        GameObject fuelCanisterPrefab = EnsureMirrorOnPrefab(FuelCanisterPrefabPath, addTransform: false, SyncDirection.ServerToClient);
        GameObject werewolfPrefab = EnsureMirrorOnPrefab(WerewolfPrefabPath, addTransform: true, SyncDirection.ServerToClient);
        GameObject berryBushPrefab = EnsureMirrorOnPrefab(BerryBushPrefabPath, addTransform: false, SyncDirection.ServerToClient);
        GameObject forestMushroomPrefab = EnsureMirrorOnPrefab(ForestMushroomPrefabPath, addTransform: false, SyncDirection.ServerToClient);
        GameObject swampMushroomPrefab = EnsureMirrorOnPrefab(SwampMushroomPrefabPath, addTransform: false, SyncDirection.ServerToClient);
        GameObject berryClusterPrefab = EnsureMirrorOnPrefab(BerryClusterPrefabPath, addTransform: false, SyncDirection.ServerToClient);

        if (deathBackpackPrefab != null) spawnablePrefabs.Add(deathBackpackPrefab);
        if (fuelCanisterPrefab != null) spawnablePrefabs.Add(fuelCanisterPrefab);
        if (werewolfPrefab != null) spawnablePrefabs.Add(werewolfPrefab);
        if (berryBushPrefab != null && !spawnablePrefabs.Contains(berryBushPrefab)) spawnablePrefabs.Add(berryBushPrefab);
        if (forestMushroomPrefab != null && !spawnablePrefabs.Contains(forestMushroomPrefab)) spawnablePrefabs.Add(forestMushroomPrefab);
        if (swampMushroomPrefab != null && !spawnablePrefabs.Contains(swampMushroomPrefab)) spawnablePrefabs.Add(swampMushroomPrefab);
        if (berryClusterPrefab != null && !spawnablePrefabs.Contains(berryClusterPrefab)) spawnablePrefabs.Add(berryClusterPrefab);

        if (AssetDatabase.IsValidFolder(LootPrefabsFolder))
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { LootPrefabsFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject prefab = EnsureMirrorOnPrefab(path, addTransform: false, SyncDirection.ServerToClient);
                if (prefab != null && !spawnablePrefabs.Contains(prefab))
                    spawnablePrefabs.Add(prefab);
            }
        }

        // 2. Build PlayerNetworked.prefab with Mirror NetworkIdentity + ClientToServer NetworkTransformReliable
        GameObject playerNetworkedPrefab = EnsurePlayerNetworkedPrefab(
            deathBackpackPrefab != null ? deathBackpackPrefab.GetComponent<DeathBackpack>() : null);

        // 3. Ensure NetworkIdentity on scene networked objects & clean any missing NGO components
        EnsureSceneNetworkIdentities();
        WireShopPrefabsToBaseTerminal();

        // 4. Configure DebtHuntNetworkManager + KcpTransport + NetworkSessionManager
        Transform[] spawnPoints = FindBaseSpawnPoints();
        NetworkSessionManager sessionManager = EnsureMirrorNetworkManagerInScene(playerNetworkedPrefab, spawnablePrefabs, spawnPoints);

        // 5. Disable legacy offline Player object so Mirror spawns PlayerNetworked on Host/Join
        DisableLegacyOfflinePlayers();

        // 6. Build startup Host/Join LobbyUI on Canvas
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        LobbyUI lobbyUI = null;
        if (canvas != null)
            lobbyUI = BuildLobbyUI(canvas.transform, font, sessionManager);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        if (sessionManager != null)
            Selection.activeGameObject = sessionManager.gameObject;

        Debug.Log(
            $"[Stage6MultiplayerBuilder] Mirror Networking налаштовано: створено {PlayerNetworkedPrefabPath}, " +
            $"зареєстровано {spawnablePrefabs.Count} спавн-префабів із NetworkIdentity, налаштовано DebtHuntNetworkManager + KcpTransport " +
            "(до 4 гравців) та стартове меню Host / Join!",
            lobbyUI);
    }

    #region Prefabs Setup

    private static GameObject EnsureMirrorOnPrefab(string prefabPath, bool addTransform, SyncDirection direction)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (asset == null)
            return null;

        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            RemoveMissingScriptsRecursive(contents);
            AssetLibraryUtility.EnsureRenderersUseURP(contents);

            if (contents.GetComponent<NetworkIdentity>() == null)
                contents.AddComponent<NetworkIdentity>();

            if (addTransform)
            {
                NetworkTransformReliable nt = contents.GetComponent<NetworkTransformReliable>();
                if (nt == null)
                    nt = contents.AddComponent<NetworkTransformReliable>();

                nt.syncDirection = direction;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
    }

    public static GameObject EnsurePlayerNetworkedPrefab(DeathBackpack deathBackpackPrefab)
    {
        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material coatMat = GetOrCreateMaterial("Mat_PlayerCoat", new Color(0.18f, 0.22f, 0.20f));
        StylizedTextureUtility.ApplyStylizedPBR(coatMat, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(2f, 2f), bumpScale: 0.35f, smoothness: 0.16f);
        Material gearMat = GetOrCreateMaterial("Mat_PlayerGear", new Color(0.22f, 0.17f, 0.13f));
        StylizedTextureUtility.ApplyStylizedPBR(gearMat, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(1.5f, 1.5f), bumpScale: 0.45f, smoothness: 0.26f);
        Material headMat = GetOrCreateMaterial("Mat_PlayerHat", new Color(0.15f, 0.16f, 0.15f));

        GameObject root = new GameObject("PlayerNetworked");

        // Mirror Networking components (ClientToServer NetworkTransformReliable for smooth local player movement)
        root.AddComponent<NetworkIdentity>();
        NetworkTransformReliable netTransform = root.AddComponent<NetworkTransformReliable>();
        netTransform.syncDirection = SyncDirection.ClientToServer;

        // CharacterController
        CharacterController cc = root.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.radius = 0.4f;
        cc.height = 1.8f;

        // Visible body avatar for remote teammates under Visual (auto-uses imported character model if present)
        GameObject bodyRoot = new GameObject("Visual");
        bodyRoot.transform.SetParent(root.transform, false);
        NetworkPlayerSetup.EnsureItemSocket(bodyRoot.transform);

        GameObject importedPlayerChar = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.PlayerCharacter);
        if (importedPlayerChar != null)
        {
            GameObject charInst = AssetLibraryUtility.InstantiateNormalizedVisual(
                importedPlayerChar,
                bodyRoot.transform,
                "Character_Model",
                new Vector3(0.85f, 1.80f, 0.85f),
                Vector3.zero,
                alignBottomToTargetY: true,
                stripInternalColliders: true);

            AssetLibraryUtility.ApplyGroupMaterials(charInst, coatMat, new Dictionary<string, Material>
            {
                { "coat", coatMat },
                { "boots", gearMat },
                { "gear", gearMat },
                { "head", headMat },
                { "hat", headMat }
            });
        }
        else
        {
            GameObject bodyMesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyMesh.name = "BodyCoat";
            bodyMesh.transform.SetParent(bodyRoot.transform, false);
            bodyMesh.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            bodyMesh.transform.localScale = new Vector3(0.68f, 0.92f, 0.68f);
            Object.DestroyImmediate(bodyMesh.GetComponent<Collider>());
            bodyMesh.GetComponent<Renderer>().sharedMaterial = coatMat;
        }

        // Camera + URP Post-Processing + AudioListener + Cool-White LED Flashlight + HandHoldPoint
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.SetParent(root.transform, false);
        camObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);

        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = new Color(0.075f, 0.161f, 0.200f); // #132933 dark teal fallback
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 350f;
        UniversalAdditionalCameraData urpCamData = camObj.GetComponent<UniversalAdditionalCameraData>();
        if (urpCamData == null)
            urpCamData = camObj.AddComponent<UniversalAdditionalCameraData>();
        urpCamData.renderPostProcessing = true;

        AudioListener listener = camObj.AddComponent<AudioListener>();
        camObj.AddComponent<PlayerCamera>();

        GameObject spotObj = new GameObject("PlayerFlashlight_SpotLight");
        spotObj.transform.SetParent(camObj.transform, false);
        spotObj.transform.localPosition = new Vector3(0.18f, -0.10f, 0.15f);
        Light spotLight = spotObj.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 38f;
        spotLight.spotAngle = 52f;
        spotLight.intensity = 30f;
        spotLight.color = new Color(0.867f, 0.949f, 1.0f); // #DDF2FF cold white-blue flashlight beam
        spotLight.shadows = LightShadows.Soft;
        spotLight.enabled = false;

        GameObject handHold = new GameObject("HandHoldPoint");
        handHold.transform.SetParent(camObj.transform, false);
        handHold.transform.localPosition = new Vector3(0f, -0.32f, 0.74f);

        GameObject canisterHold = new GameObject("CanisterHoldPoint");
        canisterHold.transform.SetParent(handHold.transform, false);
        canisterHold.transform.localPosition = new Vector3(0.45f, -0.03f, 0.01f);

        GameObject lootHold = new GameObject("LootHoldPoint");
        lootHold.transform.SetParent(handHold.transform, false);
        lootHold.transform.localPosition = new Vector3(-0.36f, 0.02f, -0.02f);

        // Player Gameplay Components
        root.AddComponent<PlayerController>();
        root.AddComponent<PlayerInteraction>();

        PlayerInventory inv = root.AddComponent<PlayerInventory>();
        inv.syncMode = SyncMode.Owner;
        SerializedObject invSo = new SerializedObject(inv);
        invSo.FindProperty("itemHoldPoint").objectReferenceValue = lootHold.transform;
        invSo.ApplyModifiedPropertiesWithoutUndo();

        FuelCarrier carrier = root.AddComponent<FuelCarrier>();
        SerializedObject carrierSo = new SerializedObject(carrier);
        carrierSo.FindProperty("holdPoint").objectReferenceValue = canisterHold.transform;
        carrierSo.ApplyModifiedPropertiesWithoutUndo();

        PlayerFlashlight flashlight = root.AddComponent<PlayerFlashlight>();
        SerializedObject flSo = new SerializedObject(flashlight);
        flSo.FindProperty("spotLight").objectReferenceValue = spotLight;
        flSo.FindProperty("toggleKey").intValue = (int)KeyCode.F;
        flSo.FindProperty("toggleNoiseRadius").floatValue = 3f;
        flSo.ApplyModifiedPropertiesWithoutUndo();

        PlayerHealth health = root.AddComponent<PlayerHealth>();
        SerializedObject healthSo = new SerializedObject(health);
        healthSo.FindProperty("maxHearts").intValue = 2;
        healthSo.FindProperty("currentHearts").intValue = 2;
        healthSo.FindProperty("deathBackpackPrefab").objectReferenceValue = deathBackpackPrefab;
        healthSo.FindProperty("enableDebugKeys").boolValue = true;
        healthSo.FindProperty("debugDamageKey").intValue = (int)KeyCode.K;
        healthSo.FindProperty("debugSoloBuybackKey").intValue = (int)KeyCode.B;
        healthSo.ApplyModifiedPropertiesWithoutUndo();

        NetworkPlayerSetup netSetup = root.AddComponent<NetworkPlayerSetup>();
        SerializedObject setupSo = new SerializedObject(netSetup);
        setupSo.FindProperty("playerCamera").objectReferenceValue = cam;
        setupSo.FindProperty("audioListener").objectReferenceValue = listener;
        setupSo.FindProperty("remoteBodyVisual").objectReferenceValue = bodyRoot;
        setupSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerNetworkedPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return savedPrefab;
    }

    #endregion

    #region Scene Network Objects & Mirror NetworkManager

    private static void EnsureSceneNetworkIdentities()
    {
        AddNetworkIdentityToComponent<GameManager>();
        AddNetworkIdentityToComponent<DayNightCycle>();
        AddNetworkIdentityToComponent<BaseGenerator>();
        AddNetworkIdentityToComponent<BaseTerminal>();
        AddNetworkIdentityToComponent<ResourceSpawner>();
        AddNetworkIdentityToComponent<FuelCanister>();
        AddNetworkIdentityToComponent<LootItem>();
        AddNetworkIdentityToComponent<BerryBush>();

        WerewolfAI[] werewolves = Object.FindObjectsByType<WerewolfAI>(FindObjectsSortMode.None);
        for (int i = 0; i < werewolves.Length; i++)
        {
            GameObject go = werewolves[i].gameObject;
            RemoveMissingScriptsRecursive(go);

            if (go.GetComponent<NetworkIdentity>() == null)
                Undo.AddComponent<NetworkIdentity>(go);

            NetworkTransformReliable nt = go.GetComponent<NetworkTransformReliable>();
            if (nt == null)
                nt = Undo.AddComponent<NetworkTransformReliable>(go);

            nt.syncDirection = SyncDirection.ServerToClient;
            EditorUtility.SetDirty(nt);
        }
    }

    private static void AddNetworkIdentityToComponent<T>() where T : Component
    {
        T[] instances = Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        for (int i = 0; i < instances.Length; i++)
        {
            GameObject go = instances[i].gameObject;
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);

            if (go.GetComponent<NetworkIdentity>() == null)
                Undo.AddComponent<NetworkIdentity>(go);
        }
    }

    private static void WireShopPrefabsToBaseTerminal()
    {
        BaseTerminal[] terminals = Object.FindObjectsByType<BaseTerminal>(FindObjectsSortMode.None);
        if (terminals.Length == 0)
            return;

        MedkitItem medkit = AssetDatabase.LoadAssetAtPath<MedkitItem>(MedkitPrefabPath);
        FuelCanister canister = AssetDatabase.LoadAssetAtPath<FuelCanister>(FuelCanisterPrefabPath);
        DefibrillatorItem defib = AssetDatabase.LoadAssetAtPath<DefibrillatorItem>(DefibPrefabPath);
        FlareItem flare = AssetDatabase.LoadAssetAtPath<FlareItem>(FlarePrefabPath);
        HuntingWeaponItem weapon = AssetDatabase.LoadAssetAtPath<HuntingWeaponItem>(HuntingWeaponPrefabPath);

        for (int i = 0; i < terminals.Length; i++)
        {
            SerializedObject so = new SerializedObject(terminals[i]);
            so.FindProperty("medkitPrefab").objectReferenceValue = medkit;
            so.FindProperty("fuelCanisterPrefab").objectReferenceValue = canister;
            so.FindProperty("defibrillatorPrefab").objectReferenceValue = defib;
            so.FindProperty("flarePrefab").objectReferenceValue = flare;
            so.FindProperty("huntingWeaponPrefab").objectReferenceValue = weapon;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(terminals[i]);
        }
    }

    private static NetworkSessionManager EnsureMirrorNetworkManagerInScene(
        GameObject playerPrefab,
        List<GameObject> spawnablePrefabs,
        Transform[] spawnPoints)
    {
        GameObject nmObj = GameObject.Find(NetworkManagerObjName);
        if (nmObj == null)
        {
            nmObj = new GameObject(NetworkManagerObjName);
            Undo.RegisterCreatedObjectUndo(nmObj, "Create Mirror NetworkManager");
        }
        else
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(nmObj);
        }

        // Remove any generic Mirror NetworkManager if a non-DebtHunt one exists
        NetworkManager baseNm = nmObj.GetComponent<NetworkManager>();
        if (baseNm != null && !(baseNm is DebtHuntNetworkManager))
            Undo.DestroyObjectImmediate(baseNm);

        KcpTransport kcp = nmObj.GetComponent<KcpTransport>();
        if (kcp == null)
            kcp = Undo.AddComponent<KcpTransport>(nmObj);
        kcp.port = 7777;

        DebtHuntNetworkManager nm = nmObj.GetComponent<DebtHuntNetworkManager>();
        if (nm == null)
            nm = Undo.AddComponent<DebtHuntNetworkManager>(nmObj);

        nm.transport = kcp;
        nm.networkAddress = "localhost";
        nm.maxConnections = 4;
        nm.playerPrefab = playerPrefab;
        nm.autoCreatePlayer = true;
        nm.spawnPrefabs.Clear();
        for (int i = 0; i < spawnablePrefabs.Count; i++)
        {
            if (spawnablePrefabs[i] != null && !nm.spawnPrefabs.Contains(spawnablePrefabs[i]))
                nm.spawnPrefabs.Add(spawnablePrefabs[i]);
        }

        SerializedObject nmSo = new SerializedObject(nm);
        SerializedProperty baseSpawnsProp = nmSo.FindProperty("baseSpawnPoints");
        if (baseSpawnsProp != null)
        {
            baseSpawnsProp.arraySize = spawnPoints.Length;
            for (int i = 0; i < spawnPoints.Length; i++)
                baseSpawnsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnPoints[i];
            nmSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(nm);
        EditorUtility.SetDirty(kcp);

        NetworkSessionManager sessionManager = nmObj.GetComponent<NetworkSessionManager>();
        if (sessionManager == null)
            sessionManager = Undo.AddComponent<NetworkSessionManager>(nmObj);

        SerializedObject smSo = new SerializedObject(sessionManager);
        smSo.FindProperty("defaultPort").intValue = 7777;
        smSo.FindProperty("maxPlayers").intValue = 4;

        SerializedProperty spawnsProp = smSo.FindProperty("spawnPoints");
        spawnsProp.arraySize = spawnPoints.Length;
        for (int i = 0; i < spawnPoints.Length; i++)
            spawnsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnPoints[i];

        smSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sessionManager);

        return sessionManager;
    }

    private static void DisableLegacyOfflinePlayers()
    {
        PlayerController[] scenePlayers = Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        for (int i = 0; i < scenePlayers.Length; i++)
        {
            GameObject go = scenePlayers[i].gameObject;
            if (go.activeSelf)
            {
                Undo.RecordObject(go, "Disable Offline Scene Player for Mirror Spawn");
                go.SetActive(false);
            }
        }
    }

    private static void RemoveMissingScriptsRecursive(GameObject root)
    {
        if (root == null)
            return;

        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
        for (int i = 0; i < root.transform.childCount; i++)
            RemoveMissingScriptsRecursive(root.transform.GetChild(i).gameObject);
    }

    #endregion

    #region Lobby UI Builder

    private static LobbyUI BuildLobbyUI(Transform canvasTransform, TMP_FontAsset font, NetworkSessionManager sessionManager)
    {
        Transform existing = canvasTransform.Find(LobbyUIRootName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject rootObj = CreateUIObject(LobbyUIRootName, canvasTransform);
        Undo.RegisterCreatedObjectUndo(rootObj, "Create Stage6 Mirror Lobby UI");
        StretchFull(rootObj.GetComponent<RectTransform>());

        // Always-available session status badge in bottom-right corner
        TextMeshProUGUI badgeText = CreateText("HUD_SessionBadge", rootObj.transform, font, "", 14, FontStyles.Bold, TextAlignmentOptions.Right);
        badgeText.color = new Color(0.75f, 0.90f, 1.0f, 0.85f);
        RectTransform br = badgeText.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(1f, 0f);
        br.anchorMax = new Vector2(1f, 0f);
        br.pivot = new Vector2(1f, 0f);
        br.anchoredPosition = new Vector2(-24f, 24f);
        br.sizeDelta = new Vector2(460f, 28f);
        badgeText.gameObject.SetActive(false);

        // Startup Connection Overlay
        GameObject backdrop = CreatePanel("LobbyBackdrop", rootObj.transform, new Color(0.03f, 0.04f, 0.06f, 0.82f), raycastTarget: true);
        StretchFull(backdrop.GetComponent<RectTransform>());

        GameObject card = CreatePanel("LobbyCard", backdrop.transform, new Color(0.09f, 0.11f, 0.16f, 0.98f), raycastTarget: true);
        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(540f, 360f);

        TextMeshProUGUI titleTxt = CreateText("Title", card.transform, font, "DEBT HUNT  —  MIRROR CO-OP (2–4)", 24, FontStyles.Bold, TextAlignmentOptions.Center);
        titleTxt.color = new Color(1.0f, 0.84f, 0.34f);
        SetTopAnchored(titleTxt.GetComponent<RectTransform>(), 20f, -22f, 500f, 36f);

        TextMeshProUGUI subtitleTxt = CreateText("Subtitle", card.transform, font, "Борг масштабується: 1 гр. — $1000 | 2 — $1500 | 3 — $2000 | 4 — $2500", 13, FontStyles.Normal, TextAlignmentOptions.Center);
        subtitleTxt.color = new Color(0.76f, 0.80f, 0.86f);
        SetTopAnchored(subtitleTxt.GetComponent<RectTransform>(), 20f, -62f, 500f, 24f);

        TextMeshProUGUI ipLabel = CreateText("IP_Label", card.transform, font, "IP-адреса сервера (Mirror / KCP):", 14, FontStyles.Bold, TextAlignmentOptions.Left);
        SetTopAnchored(ipLabel.GetComponent<RectTransform>(), 30f, -104f, 310f, 22f);

        TMP_InputField ipInput = CreateInputField("Input_IP", card.transform, font, "localhost");
        SetTopAnchored(ipInput.GetComponent<RectTransform>(), 30f, -130f, 310f, 42f);

        TextMeshProUGUI portLabel = CreateText("Port_Label", card.transform, font, "Порт:", 14, FontStyles.Bold, TextAlignmentOptions.Left);
        SetTopAnchored(portLabel.GetComponent<RectTransform>(), 356f, -104f, 154f, 22f);

        TMP_InputField portInput = CreateInputField("Input_Port", card.transform, font, "7777");
        SetTopAnchored(portInput.GetComponent<RectTransform>(), 356f, -130f, 154f, 42f);

        Button hostBtn = CreateButton("Btn_Host", card.transform, font, "Створити гру (Host)", new Color(0.18f, 0.56f, 0.30f), 17);
        SetTopAnchored(hostBtn.GetComponent<RectTransform>(), 30f, -196f, 232f, 54f);

        Button joinBtn = CreateButton("Btn_Join", card.transform, font, "Приєднатися (Join)", new Color(0.20f, 0.46f, 0.72f), 17);
        SetTopAnchored(joinBtn.GetComponent<RectTransform>(), 278f, -196f, 232f, 54f);

        TextMeshProUGUI statusTxt = CreateText("StatusText", card.transform, font, "Готовий до підключення ([F9] — відкрити/сховати меню)", 15, FontStyles.Normal, TextAlignmentOptions.Center);
        statusTxt.textWrappingMode = TextWrappingModes.Normal;
        statusTxt.color = new Color(0.84f, 0.88f, 0.94f);
        SetTopAnchored(statusTxt.GetComponent<RectTransform>(), 24f, -274f, 492f, 62f);

        LobbyUI lobbyUI = rootObj.AddComponent<LobbyUI>();
        SerializedObject so = new SerializedObject(lobbyUI);
        so.FindProperty("sessionManager").objectReferenceValue = sessionManager;
        so.FindProperty("lobbyPanelRoot").objectReferenceValue = backdrop;
        so.FindProperty("ipInputField").objectReferenceValue = ipInput;
        so.FindProperty("portInputField").objectReferenceValue = portInput;
        so.FindProperty("hostButton").objectReferenceValue = hostBtn;
        so.FindProperty("joinButton").objectReferenceValue = joinBtn;
        so.FindProperty("statusText").objectReferenceValue = statusTxt;
        so.FindProperty("hudSessionBadgeText").objectReferenceValue = badgeText;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(lobbyUI);

        return lobbyUI;
    }

    private static TMP_InputField CreateInputField(string name, Transform parent, TMP_FontAsset font, string defaultValue)
    {
        GameObject inputObj = CreatePanel(name, parent, new Color(0.16f, 0.19f, 0.25f, 1f), raycastTarget: true);
        TMP_InputField inputField = inputObj.AddComponent<TMP_InputField>();

        GameObject textArea = CreateUIObject("Text Area", inputObj.transform);
        RectTransform taRect = textArea.GetComponent<RectTransform>();
        taRect.anchorMin = Vector2.zero;
        taRect.anchorMax = Vector2.one;
        taRect.offsetMin = new Vector2(10f, 4f);
        taRect.offsetMax = new Vector2(-10f, -4f);
        textArea.AddComponent<RectMask2D>();

        TextMeshProUGUI textComp = CreateText("Text", textArea.transform, font, defaultValue, 17, FontStyles.Normal, TextAlignmentOptions.Left);
        StretchFull(textComp.GetComponent<RectTransform>());

        inputField.textViewport = taRect;
        inputField.textComponent = textComp;
        inputField.text = defaultValue;
        return inputField;
    }

    #endregion

    #region Helpers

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
        GameObject btnObj = CreatePanel(name, parent, bgColor, raycastTarget: true);
        Button button = btnObj.AddComponent<Button>();

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
        colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        button.colors = colors;

        TextMeshProUGUI labelText = CreateText("Label", btnObj.transform, font, label, fontSize, FontStyles.Bold, TextAlignmentOptions.Center);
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
