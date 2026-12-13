using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class Stage4SetupBuilder
{
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string MaterialsFolder = "Assets/Materials/Stage4";
    private const string AnimationsFolder = "Assets/Animations";
    private const string WerewolfPrefabPath = "Assets/Prefabs/Werewolf.prefab";
    private const string WerewolfControllerPath = "Assets/Animations/Werewolf_Animator.controller";
    private const string NavSurfaceObjectName = "Navigation_NavMesh";
    private const string WerewolfRootName = "Werewolf_System";

    private static readonly Vector3 LairPosition = new Vector3(25f, 10f, 128f);

    [MenuItem("DebtHunt/Setup Stage 4 (Werewolf AI & NavMesh)")]
    public static void SetupStage4()
    {
        // Ensure Stage 2 & 3 components exist if not yet configured
        if (Object.FindFirstObjectByType<DayNightCycle>() == null)
            Stage2SetupBuilder.SetupStage2();

        if (Object.FindFirstObjectByType<PlayerHealth>() == null)
            Stage3SetupBuilder.SetupStage3();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Stage 4 (Werewolf AI & NavMesh)");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Create or load Werewolf prefab (~2.4m dark silhouette with glowing red eyes)
        WerewolfAI werewolfPrefab = EnsureWerewolfPrefab();

        // 2. Configure NavMeshObstacle (Carving = true) on all ElectricFence segments
        ElectricFence[] fences = Object.FindObjectsByType<ElectricFence>(FindObjectsSortMode.None);
        ConfigureElectricFenceObstacles(fences);

        // 3. Setup and bake NavMeshSurface across Forest_Prototype & Base_Prototype
        NavMeshSurface navSurface = BuildAndBakeNavMesh(fences);

        // 4. Spawn Werewolf & Patrol/Perimeter Waypoints and wire all references
        DayNightCycle dayNightCycle = Object.FindFirstObjectByType<DayNightCycle>();
        BaseGenerator baseGenerator = Object.FindFirstObjectByType<BaseGenerator>();
        PlayerHealth playerHealth = Object.FindFirstObjectByType<PlayerHealth>();
        PlayerFlashlight playerFlashlight = Object.FindFirstObjectByType<PlayerFlashlight>();
        PlayerController playerController = Object.FindFirstObjectByType<PlayerController>();

        WerewolfAI sceneWerewolf = BuildWerewolfSystem(
            werewolfPrefab,
            dayNightCycle,
            baseGenerator,
            playerHealth,
            playerFlashlight,
            playerController);

        // 5. Wire BaseGenerator -> WerewolfAI & enable DayNightCycle debug hotkeys (N = Night, M = Next Day)
        if (baseGenerator != null && sceneWerewolf != null)
        {
            SerializedObject genSo = new SerializedObject(baseGenerator);
            genSo.FindProperty("werewolf").objectReferenceValue = sceneWerewolf;
            genSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(baseGenerator);
        }

        if (dayNightCycle != null)
        {
            SerializedObject cycleSo = new SerializedObject(dayNightCycle);
            cycleSo.FindProperty("enableDebugHotkeys").boolValue = true;
            cycleSo.FindProperty("forceNightKey").intValue = (int)KeyCode.N;
            cycleSo.FindProperty("forceNextDayKey").intValue = (int)KeyCode.M;
            cycleSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dayNightCycle);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        if (sceneWerewolf != null)
            Selection.activeGameObject = sceneWerewolf.gameObject;

        Debug.Log(
            $"[Stage4SetupBuilder] Етап 4 успішно налаштовано: NavMesh запечено ({navSurface.name}), " +
            $"{fences.Length} секцій електропаркана оснащено NavMeshObstacle (Carving=true), створено {WerewolfPrefabPath} " +
            "і зв'язано BaseGenerator ↔ WerewolfAI. У Play Mode натисніть [N] для примусової ночі або [M] для наступного дня!",
            sceneWerewolf);
    }

    [MenuItem("DebtHunt/Debug/Force Night (Play Mode)")]
    public static void DebugForceNight()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Stage4SetupBuilder] Запустіть Play Mode, щоб примусово викликати ніч (або натисніть [N] у грі).");
            return;
        }

        DayNightCycle cycle = DayNightCycle.Active != null ? DayNightCycle.Active : Object.FindFirstObjectByType<DayNightCycle>();
        if (cycle != null)
            cycle.ForceStartNight();
        else
            Debug.LogWarning("[Stage4SetupBuilder] DayNightCycle не знайдено у сцені!");
    }

    [MenuItem("DebtHunt/Debug/Force Next Day (Play Mode)")]
    public static void DebugForceNextDay()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Stage4SetupBuilder] Запустіть Play Mode, щоб примусово викликати наступний день (або натисніть [M] у грі).");
            return;
        }

        DayNightCycle cycle = DayNightCycle.Active != null ? DayNightCycle.Active : Object.FindFirstObjectByType<DayNightCycle>();
        if (cycle != null)
            cycle.ForceStartNextDay();
        else
            Debug.LogWarning("[Stage4SetupBuilder] DayNightCycle не знайдено у сцені!");
    }

    private static void ConfigureElectricFenceObstacles(ElectricFence[] fences)
    {
        for (int i = 0; i < fences.Length; i++)
        {
            ElectricFence fence = fences[i];
            if (fence == null)
                continue;

            NavMeshObstacle obstacle = fence.GetComponent<NavMeshObstacle>();
            if (obstacle == null)
                obstacle = Undo.AddComponent<NavMeshObstacle>(fence.gameObject);

            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            obstacle.carvingMoveThreshold = 0.1f;

            BoxCollider box = fence.GetComponent<BoxCollider>();
            if (box != null)
            {
                obstacle.center = box.center;
                // Slightly widen thickness to ensure NavMesh cleanly carves across the entire fence strip
                obstacle.size = new Vector3(box.size.x, box.size.y, Mathf.Max(box.size.z, 0.65f));
            }

            SerializedObject fenceSo = new SerializedObject(fence);
            fenceSo.FindProperty("navMeshObstacle").objectReferenceValue = obstacle;
            fenceSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fence);
            EditorUtility.SetDirty(obstacle);
        }
    }

    private static NavMeshSurface BuildAndBakeNavMesh(ElectricFence[] fences)
    {
        NavMeshSurface navSurface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (navSurface == null)
        {
            GameObject navObj = GameObject.Find(NavSurfaceObjectName);
            if (navObj == null)
            {
                navObj = new GameObject(NavSurfaceObjectName);
                Undo.RegisterCreatedObjectUndo(navObj, "Create Navigation NavMeshSurface");
            }

            navSurface = Undo.AddComponent<NavMeshSurface>(navObj);
        }

        navSurface.collectObjects = CollectObjects.All;
        navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        navSurface.overrideVoxelSize = true;
        navSurface.voxelSize = 0.20f; // Crisp detail for TerrainCollider, Bunker hole/ramp & 1.8m doorways

        // Make sure active TerrainCollider is flushed & enabled so NavMesh bakes cleanly over Terrain + Holes
        Terrain activeTerrain = Object.FindFirstObjectByType<Terrain>();
        if (activeTerrain != null)
        {
            TerrainCollider tCol = activeTerrain.GetComponent<TerrainCollider>();
            if (tCol != null)
                tCol.enabled = true;
            activeTerrain.Flush();
        }

        // Temporarily disable ElectricFence colliders & NavMeshObstacles during baking
        // so the baked NavMesh stays continuous through the base gate when power is OFF.
        bool[] prevColliderStates = new bool[fences.Length];
        bool[] prevObstacleStates = new bool[fences.Length];

        for (int i = 0; i < fences.Length; i++)
        {
            Collider col = fences[i].GetComponent<Collider>();
            if (col != null)
            {
                prevColliderStates[i] = col.enabled;
                col.enabled = false;
            }

            NavMeshObstacle obs = fences[i].GetComponent<NavMeshObstacle>();
            if (obs != null)
            {
                prevObstacleStates[i] = obs.enabled;
                obs.enabled = false;
            }
        }

        try
        {
            navSurface.BuildNavMesh();
        }
        finally
        {
            for (int i = 0; i < fences.Length; i++)
            {
                Collider col = fences[i].GetComponent<Collider>();
                if (col != null)
                    col.enabled = prevColliderStates[i];

                NavMeshObstacle obs = fences[i].GetComponent<NavMeshObstacle>();
                if (obs != null)
                    obs.enabled = prevObstacleStates[i];
            }

            BaseGenerator gen = Object.FindFirstObjectByType<BaseGenerator>();
            if (gen != null)
                gen.ApplyPowerState();
        }

        EditorUtility.SetDirty(navSurface);
        return navSurface;
    }

    private static WerewolfAI EnsureWerewolfPrefab()
    {
        AnimatorController animController = EnsureWerewolfAnimatorController();
        GameObject importedWerewolf = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.Werewolf);

        WerewolfAI existing = AssetDatabase.LoadAssetAtPath<WerewolfAI>(WerewolfPrefabPath);
        if (existing != null &&
            existing.transform.Find("Visual") != null &&
            existing.transform.Find("ShadowSmokeTrail") != null &&
            existing.GetComponentInChildren<Animator>(true) != null &&
            importedWerewolf == null)
        {
            return existing;
        }

        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        Material bodyMat = GetOrCreateMaterial("Mat_WerewolfBody", new Color(0.07f, 0.07f, 0.09f), smoothness: 0.12f);
        Material furAccentMat = GetOrCreateMaterial("Mat_WerewolfMane", new Color(0.12f, 0.11f, 0.13f), smoothness: 0.08f);
        Material eyeGlowMat = GetOrCreateMaterial("Mat_WerewolfEyes", new Color(1.0f, 0.12f, 0.10f), emissionColor: new Color(4.5f, 0.25f, 0.2f));

        GameObject root = new GameObject("Werewolf");

        // Root CapsuleCollider (single collider on Werewolf; visual limbs have colliders removed)
        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.18f, 0f);
        col.radius = 0.45f;
        col.height = 2.35f;

        // NavMeshAgent sized to pass cleanly through 1.8m house doorways & bunker corridor
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.5f;
        agent.height = 2.0f;
        agent.speed = 4.2f;
        agent.angularSpeed = 360f;
        agent.acceleration = 14f;
        agent.stoppingDistance = 0.4f;
        agent.autoBraking = true;

        // 3D Spatial AudioSource for growls & footsteps
        AudioSource audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.minDistance = 4f;
        audio.maxDistance = 36f;
        audio.rolloffMode = AudioRolloffMode.Linear;

        // Tall ~2.4m hunched dark silhouette under Visual (auto-replaces with imported 3D Werewolf model when present)
        GameObject visualRoot = new GameObject("Visual");
        visualRoot.transform.SetParent(root.transform, false);

        Animator animator = visualRoot.AddComponent<Animator>();
        animator.runtimeAnimatorController = animController;
        animator.applyRootMotion = false;

        if (importedWerewolf != null)
        {
            GameObject modelInst = AssetLibraryUtility.InstantiateNormalizedVisual(
                importedWerewolf,
                visualRoot.transform,
                "Werewolf_Model",
                new Vector3(1.4f, 2.35f, 1.4f),
                Vector3.zero,
                alignBottomToTargetY: true,
                stripInternalColliders: true);

            AssetLibraryUtility.ApplyGroupMaterials(modelInst, bodyMat);

            // Keep menacing glowing crimson eyes visible in pitch darkness & Bloom
            CreateLimb(visualRoot.transform, PrimitiveType.Sphere, "Eye_Left", new Vector3(-0.10f, 2.08f, 0.44f), new Vector3(0.07f, 0.06f, 0.06f), Vector3.zero, eyeGlowMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Sphere, "Eye_Right", new Vector3(0.10f, 2.08f, 0.44f), new Vector3(0.07f, 0.06f, 0.06f), Vector3.zero, eyeGlowMat);

            Animator modelAnim = modelInst != null ? modelInst.GetComponentInChildren<Animator>(true) : null;
            if (modelAnim != null)
            {
                modelAnim.runtimeAnimatorController = animController;
                animator = modelAnim;
            }
        }
        else
        {
            // Legs
            CreateLimb(visualRoot.transform, PrimitiveType.Capsule, "Leg_Left", new Vector3(-0.24f, 0.55f, -0.04f), new Vector3(0.24f, 0.58f, 0.26f), Vector3.zero, bodyMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Capsule, "Leg_Right", new Vector3(0.24f, 0.55f, -0.04f), new Vector3(0.24f, 0.58f, 0.26f), Vector3.zero, bodyMat);

            // Torso & broad hunched shoulders
            CreateLimb(visualRoot.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.42f, 0.04f), new Vector3(0.68f, 0.58f, 0.48f), new Vector3(12f, 0f, 0f), bodyMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Sphere, "HunchedShoulders", new Vector3(0f, 1.88f, 0.06f), new Vector3(0.95f, 0.56f, 0.62f), Vector3.zero, furAccentMat);

            // Long clawed arms reaching slightly forward
            CreateLimb(visualRoot.transform, PrimitiveType.Capsule, "Arm_Left", new Vector3(-0.56f, 1.30f, 0.20f), new Vector3(0.20f, 0.64f, 0.20f), new Vector3(18f, 0f, 6f), bodyMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Capsule, "Arm_Right", new Vector3(0.56f, 1.30f, 0.20f), new Vector3(0.20f, 0.64f, 0.20f), new Vector3(18f, 0f, -6f), bodyMat);

            // Wolf Head, Snout, and Pointed Ears (~2.4m total height)
            CreateLimb(visualRoot.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 2.12f, 0.24f), new Vector3(0.46f, 0.42f, 0.50f), Vector3.zero, bodyMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Cube, "Snout", new Vector3(0f, 2.04f, 0.54f), new Vector3(0.22f, 0.20f, 0.34f), new Vector3(8f, 0f, 0f), bodyMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Cube, "Ear_Left", new Vector3(-0.16f, 2.36f, 0.20f), new Vector3(0.09f, 0.24f, 0.10f), new Vector3(-10f, 0f, 14f), furAccentMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Cube, "Ear_Right", new Vector3(0.16f, 2.36f, 0.20f), new Vector3(0.09f, 0.24f, 0.10f), new Vector3(-10f, 0f, -14f), furAccentMat);

            // Two glowing red eyes visible in pitch darkness & Bloom
            CreateLimb(visualRoot.transform, PrimitiveType.Sphere, "Eye_Left", new Vector3(-0.11f, 2.17f, 0.46f), new Vector3(0.075f, 0.065f, 0.065f), Vector3.zero, eyeGlowMat);
            CreateLimb(visualRoot.transform, PrimitiveType.Sphere, "Eye_Right", new Vector3(0.11f, 2.17f, 0.46f), new Vector3(0.075f, 0.065f, 0.065f), Vector3.zero, eyeGlowMat);
        }

        // Subtle red glow light near the eyes
        GameObject eyeLightObj = new GameObject("Eyes_RedGlow");
        eyeLightObj.transform.SetParent(visualRoot.transform, false);
        eyeLightObj.transform.localPosition = new Vector3(0f, 2.17f, 0.58f);
        Light eyeLight = eyeLightObj.AddComponent<Light>();
        eyeLight.type = LightType.Point;
        eyeLight.range = 2.8f;
        eyeLight.intensity = 1.6f;
        eyeLight.color = new Color(1.0f, 0.12f, 0.10f);
        eyeLight.shadows = LightShadows.None;

        // Shadow / Dark Smoke Trail VFX on root
        ParticleSystem shadowTrail = CreateWerewolfShadowTrail(root.transform);

        WerewolfAI ai = root.AddComponent<WerewolfAI>();
        SerializedObject aiSo = new SerializedObject(ai);
        aiSo.FindProperty("visualRoot").objectReferenceValue = visualRoot;
        aiSo.FindProperty("animator").objectReferenceValue = animator;
        aiSo.FindProperty("shadowTrailParticles").objectReferenceValue = shadowTrail;
        aiSo.FindProperty("lairPosition").vector3Value = LairPosition;
        aiSo.FindProperty("audioSource").objectReferenceValue = audio;
        AudioClip growlWav = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Werewolf_Growl.wav");
        AudioClip stepWav = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Werewolf_Step.wav");
        AudioClip roarWav = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Werewolf_Roar.wav");
        AudioClip stunWav = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SFX_Werewolf_Stun.wav");
        if (growlWav != null) aiSo.FindProperty("growlClip").objectReferenceValue = growlWav;
        if (stepWav != null) aiSo.FindProperty("footstepClip").objectReferenceValue = stepWav;
        if (roarWav != null) aiSo.FindProperty("roarClip").objectReferenceValue = roarWav;
        if (stunWav != null) aiSo.FindProperty("stunClip").objectReferenceValue = stunWav;
        aiSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, WerewolfPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        return savedPrefab != null ? savedPrefab.GetComponent<WerewolfAI>() : null;
    }

    private static AnimatorController EnsureWerewolfAnimatorController()
    {
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(WerewolfControllerPath);
        if (existing != null)
            return existing;

        EnsureFolderExists(AnimationsFolder);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(WerewolfControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsStunned", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        AnimatorState walkState = sm.AddState("Walk");
        AnimatorState runState = sm.AddState("Run");
        AnimatorState attackState = sm.AddState("Attack");
        AnimatorState stunnedState = sm.AddState("Stunned");
        AnimatorState deadState = sm.AddState("Dead");

        sm.defaultState = idleState;

        // Idle <-> Walk
        AnimatorStateTransition idleToWalk = idleState.AddTransition(walkState);
        idleToWalk.hasExitTime = false;
        idleToWalk.duration = 0.18f;
        idleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");

        AnimatorStateTransition walkToIdle = walkState.AddTransition(idleState);
        walkToIdle.hasExitTime = false;
        walkToIdle.duration = 0.20f;
        walkToIdle.AddCondition(AnimatorConditionMode.Less, 0.20f, "Speed");

        // Walk <-> Run
        AnimatorStateTransition walkToRun = walkState.AddTransition(runState);
        walkToRun.hasExitTime = false;
        walkToRun.duration = 0.14f;
        walkToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsChasing");

        AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
        idleToRun.hasExitTime = false;
        idleToRun.duration = 0.14f;
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsChasing");

        AnimatorStateTransition runToWalk = runState.AddTransition(walkState);
        runToWalk.hasExitTime = false;
        runToWalk.duration = 0.20f;
        runToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsChasing");

        // AnyState -> Attack -> Idle
        AnimatorStateTransition anyToAttack = sm.AddAnyStateTransition(attackState);
        anyToAttack.hasExitTime = false;
        anyToAttack.duration = 0.08f;
        anyToAttack.AddCondition(AnimatorConditionMode.If, 0f, "AttackTrigger");

        AnimatorStateTransition attackToIdle = attackState.AddTransition(idleState);
        attackToIdle.hasExitTime = true;
        attackToIdle.exitTime = 0.9f;
        attackToIdle.duration = 0.15f;

        // AnyState -> Stunned -> Idle
        AnimatorStateTransition anyToStunned = sm.AddAnyStateTransition(stunnedState);
        anyToStunned.hasExitTime = false;
        anyToStunned.canTransitionToSelf = false;
        anyToStunned.duration = 0.10f;
        anyToStunned.AddCondition(AnimatorConditionMode.If, 0f, "IsStunned");

        AnimatorStateTransition stunnedToIdle = stunnedState.AddTransition(idleState);
        stunnedToIdle.hasExitTime = false;
        stunnedToIdle.duration = 0.18f;
        stunnedToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsStunned");

        // AnyState -> Dead
        AnimatorStateTransition anyToDead = sm.AddAnyStateTransition(deadState);
        anyToDead.hasExitTime = false;
        anyToDead.canTransitionToSelf = false;
        anyToDead.duration = 0.12f;
        anyToDead.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static ParticleSystem CreateWerewolfShadowTrail(Transform parent)
    {
        GameObject trailObj = new GameObject("ShadowSmokeTrail");
        trailObj.transform.SetParent(parent, false);
        trailObj.transform.localPosition = new Vector3(0f, 1.15f, -0.15f);

        ParticleSystem ps = trailObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.03f, 0.04f, 0.08f, 0.65f),
            new Color(0.08f, 0.05f, 0.12f, 0.45f));
        main.gravityModifier = -0.06f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.enabled = false;
        emission.rateOverTime = 16f;
        emission.rateOverDistance = 2.5f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.42f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.5f, 1.0f), new Keyframe(1f, 1.45f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.05f, 0.05f, 0.09f), 0f), new GradientColorKey(new Color(0.02f, 0.02f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = grad;

        ParticleSystemRenderer psRend = trailObj.GetComponent<ParticleSystemRenderer>();
        if (psRend != null)
        {
            psRend.sharedMaterial = StylizedTextureUtility.GetOrCreateParticleMaterial(
                "Mat_Particle_ShadowSmoke",
                new Color(0.06f, 0.06f, 0.10f, 0.72f),
                additive: false);
            psRend.renderMode = ParticleSystemRenderMode.Billboard;
        }

        return ps;
    }

    private static WerewolfAI BuildWerewolfSystem(
        WerewolfAI werewolfPrefab,
        DayNightCycle dayNightCycle,
        BaseGenerator baseGenerator,
        PlayerHealth playerHealth,
        PlayerFlashlight playerFlashlight,
        PlayerController playerController)
    {
        GameObject existingRoot = GameObject.Find(WerewolfRootName);
        if (existingRoot != null)
            Undo.DestroyObjectImmediate(existingRoot);

        GameObject systemRoot = new GameObject(WerewolfRootName);
        Undo.RegisterCreatedObjectUndo(systemRoot, "Create Werewolf System");

        // Build Patrol & Base Perimeter Waypoints
        Transform waypointsRoot = new GameObject("WerewolfWaypoints").transform;
        waypointsRoot.SetParent(systemRoot.transform, false);

        List<Transform> patrolList = new List<Transform>();
        List<Transform> perimeterList = new List<Transform>();
        Terrain activeTerrain = Object.FindFirstObjectByType<Terrain>();

        GameObject baseObj = GameObject.Find("Base_Prototype");
        Vector3 baseCenter = baseObj != null ? baseObj.transform.position : BasePrototypeBuilder.BaseWorldPosition;

        // 4 outer Base perimeter points around southern Base (0, 5, -132), snapped to Terrain height
        Vector3[] basePerimeterOffsets =
        {
            new Vector3(0f, 0f, 17.5f),   // North gate approach
            new Vector3(-17.5f, 0f, 0f),  // West perimeter
            new Vector3(17.5f, 0f, 0f),   // East perimeter
            new Vector3(0f, 0f, -17.5f)   // South perimeter
        };

        for (int i = 0; i < basePerimeterOffsets.Length; i++)
        {
            Vector3 worldPt = SnapToTerrain(activeTerrain, baseCenter + basePerimeterOffsets[i]);
            Transform pt = CreateWaypoint($"BasePerimeter_{i + 1:00}", waypointsRoot, worldPt);
            perimeterList.Add(pt);
            patrolList.Add(pt);
        }

        // Central forest crossroads patrol point
        patrolList.Add(CreateWaypoint("Patrol_ForestCrossroads", waypointsRoot, SnapToTerrain(activeTerrain, new Vector3(0f, 5f, -34f))));

        // 5 Forest Location patrol waypoints (auto-matched to scene locations, snapped to Terrain height)
        (string name, Vector3 fallbackPos)[] locationSpecs =
        {
            ("Location_Sawmill", ForestPrototypeBuilder.SawmillPos),
            ("Location_Village", ForestPrototypeBuilder.VillagePos),
            ("Location_RangerStation", ForestPrototypeBuilder.RangerPos),
            ("Location_Swamp", ForestPrototypeBuilder.SwampPos),
            ("Location_Bunker", ForestPrototypeBuilder.BunkerPos + new Vector3(0f, 0f, -6f))
        };

        for (int i = 0; i < locationSpecs.Length; i++)
        {
            GameObject foundLoc = GameObject.Find(locationSpecs[i].name);
            Vector3 pos = foundLoc != null ? foundLoc.transform.position : locationSpecs[i].fallbackPos;
            // Offset Bunker waypoint slightly to entrance approach so patrolling stays smooth
            if (locationSpecs[i].name == "Location_Bunker" && foundLoc != null)
                pos += new Vector3(0f, 0f, -6f);

            pos = SnapToTerrain(activeTerrain, pos);
            Transform pt = CreateWaypoint($"Patrol_{locationSpecs[i].name}", waypointsRoot, pos);
            patrolList.Add(pt);
        }

        // Northern rocky lair position (X = 25, Z = 128) snapped onto Terrain surface
        Vector3 sampledLairPos = SnapToTerrain(activeTerrain, LairPosition);

        // Instantiate Werewolf prefab
        GameObject werewolfObj = (GameObject)PrefabUtility.InstantiatePrefab(werewolfPrefab.gameObject, systemRoot.transform);
        werewolfObj.name = "Werewolf";
        werewolfObj.transform.position = sampledLairPos;

        WerewolfAI ai = werewolfObj.GetComponent<WerewolfAI>();
        SerializedObject aiSo = new SerializedObject(ai);
        aiSo.FindProperty("dayNightCycle").objectReferenceValue = dayNightCycle;
        aiSo.FindProperty("baseGenerator").objectReferenceValue = baseGenerator;
        aiSo.FindProperty("targetPlayerHealth").objectReferenceValue = playerHealth;
        aiSo.FindProperty("targetFlashlight").objectReferenceValue = playerFlashlight;
        aiSo.FindProperty("targetPlayerController").objectReferenceValue = playerController;
        aiSo.FindProperty("lairPosition").vector3Value = sampledLairPos;

        AssignTransformList(aiSo.FindProperty("patrolPoints"), patrolList);
        AssignTransformList(aiSo.FindProperty("basePerimeterPoints"), perimeterList);

        aiSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ai);

        return ai;
    }

    private static Vector3 SnapToTerrain(Terrain terrain, Vector3 pos)
    {
        if (terrain == null)
            return pos;

        float y = terrain.SampleHeight(pos) + terrain.transform.position.y;
        return new Vector3(pos.x, y, pos.z);
    }

    private static Transform CreateWaypoint(string name, Transform parent, Vector3 worldPos)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = worldPos;

        Texture2D icon = EditorGUIUtility.IconContent("sv_label_6").image as Texture2D;
        if (icon != null)
            EditorGUIUtility.SetIconForObject(obj, icon);

        return obj.transform;
    }

    private static void CreateLimb(
        Transform parent,
        PrimitiveType type,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Vector3 localEuler,
        Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;
        obj.transform.localRotation = Quaternion.Euler(localEuler);

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
            Object.DestroyImmediate(col);

        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null)
            rend.sharedMaterial = mat;
    }

    private static Material GetOrCreateMaterial(
        string name,
        Color baseColor,
        Color? emissionColor = null,
        float smoothness = 0.2f)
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

        if (emissionColor.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emissionColor.Value);
        }

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void AssignTransformList(SerializedProperty prop, List<Transform> list)
    {
        prop.arraySize = list.Count;
        for (int i = 0; i < list.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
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
