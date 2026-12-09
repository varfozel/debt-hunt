using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ForestPrototypeBuilder
{
    private const string RootObjectName = "Forest_Prototype";
    private const string MaterialsFolder = "Assets/Materials/ForestPrototype";
    private const string BaseMaterialsFolder = "Assets/Materials/BasePrototype";
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string LootPrefabsFolder = "Assets/Prefabs/Loot";
    private const string FuelCanisterPrefabPath = "Assets/Prefabs/FuelCanister.prefab";

    private const float MapSize = 320f;
    private const float HalfMapSize = MapSize * 0.5f; // 160m
    private const float GroundSurfaceY = -0.02f;
    private const float GroundThickness = 0.5f;
    private const float BaseExclusionRadius = 22f;

    private const int TargetTreeCount = 300;
    private const int TargetRockCount = 75;
    private const float MinTreeSpacing = 4.2f;
    private const float TrailWidth = 2.6f;

    // 5 key locations at 60-130m from Base_Prototype (0, 0, 0)
    private static readonly Vector3 SawmillPos = new Vector3(-72f, 0f, -54f);       // 90.0m
    private static readonly Vector3 VillagePos = new Vector3(82f, 0f, -48f);        // 95.0m
    private static readonly Vector3 RangerPos = new Vector3(-68f, 0f, 74f);         // 100.5m
    private static readonly Vector3 SwampPos = new Vector3(6f, 0f, -104f);          // 104.2m
    private static readonly Vector3 BunkerPos = new Vector3(74f, 0f, 82f);          // 110.5m

    // Exact stairwell opening in ForestGround for Bunker descent (local X: [-1.8, 1.8], local Z: [-4, 6])
    private const float BunkerHoleMinX = 74f - 1.8f; // 72.2
    private const float BunkerHoleMaxX = 74f + 1.8f; // 75.8
    private const float BunkerHoleMinZ = 82f - 4.0f; // 78.0
    private const float BunkerHoleMaxZ = 82f + 6.0f; // 88.0

    private struct ForestPalette
    {
        public Material ForestGround;
        public Material TrailDirt;
        public Material TreeTrunk;
        public Material TreeFoliageDark;
        public Material TreeFoliageMid;
        public Material Rock;
        public Material WoodOld;
        public Material WoodPlanks;
        public Material RoofRust;
        public Material Concrete;
        public Material ConcreteDark;
        public Material MetalDark;
        public Material SwampMud;
        public Material SwampBank;
        public Material BeaconLight;
        public Material BunkerEmergency;
        public Material LootCrate;
        public Material CanisterRed;
    }

    private struct TrailSegment
    {
        public Vector2 A;
        public Vector2 B;
        public float HalfWidth;
    }

    private struct ExclusionCircle
    {
        public Vector2 Center;
        public float Radius;
    }

    [MenuItem("DebtHunt/Build Forest Prototype")]
    public static void BuildForestPrototype()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Forest Prototype");
        int undoGroup = Undo.GetCurrentGroup();

        ForestPalette palette = LoadOrCreatePalette();
        FuelCanister canisterPrefab = EnsureFuelCanisterPrefab(palette);
        LootItem[] commonLootPrefabs = EnsureCommonLootPrefabs();
        LootItem[] rareLootPrefabs = EnsureRareLootPrefabs();

        RemoveExistingForestRoot();

        GameObject root = new GameObject(RootObjectName);
        Undo.RegisterCreatedObjectUndo(root, "Create Forest Prototype Root");

        List<FuelSpawnPoint> allFuelSpawns = new List<FuelSpawnPoint>();
        List<LootSpawnPoint> allLootSpawns = new List<LootSpawnPoint>();
        List<TrailSegment> trailSegments = new List<TrailSegment>();
        List<ExclusionCircle> locationExclusions = new List<ExclusionCircle>();

        BuildForestGround(root.transform, palette);
        BuildOuterBoundaries(root.transform);
        BuildTrails(root.transform, palette, trailSegments);

        Transform locationsRoot = CreateEmpty("Locations", root.transform);
        BuildSawmill(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildVillage(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildRangerStation(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildSwamp(locationsRoot, palette, allLootSpawns, locationExclusions);
        BuildBunker(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);

        int treesCreated;
        int rocksCreated;
        BuildTreesAndRocks(root.transform, palette, trailSegments, locationExclusions, out treesCreated, out rocksCreated);

        BuildResourceSpawner(root.transform, canisterPrefab, allFuelSpawns, commonLootPrefabs, rareLootPrefabs, allLootSpawns);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log(
            $"[ForestPrototypeBuilder] Побудовано карту лісу 320×320 м у '{RootObjectName}': " +
            $"5 ключових локацій, {allFuelSpawns.Count} точок FuelSpawnPoint, {allLootSpawns.Count} точок LootSpawnPoint, " +
            $"стежки від воріт бази, {treesCreated} дерев, {rocksCreated} каменів та налаштований ResourceSpawner.",
            root);
    }

    private static void RemoveExistingForestRoot()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject[] rootObjects = activeScene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            if (rootObjects[i].name == RootObjectName)
                Undo.DestroyObjectImmediate(rootObjects[i]);
        }
    }

    #region Ground & Boundaries

    private static void BuildForestGround(Transform parent, ForestPalette palette)
    {
        // Tile 4 seamless slabs at top Y = -0.02 around the exact Bunker stairwell opening so players can walk underground.
        Transform groundRoot = CreateEmpty("ForestGround", parent);
        float centerY = GroundSurfaceY - GroundThickness * 0.5f;

        CreateGroundSlab("ForestGround_West", groundRoot, -HalfMapSize, BunkerHoleMinX, -HalfMapSize, HalfMapSize, centerY, palette.ForestGround);
        CreateGroundSlab("ForestGround_East", groundRoot, BunkerHoleMaxX, HalfMapSize, -HalfMapSize, HalfMapSize, centerY, palette.ForestGround);
        CreateGroundSlab("ForestGround_South", groundRoot, BunkerHoleMinX, BunkerHoleMaxX, -HalfMapSize, BunkerHoleMinZ, centerY, palette.ForestGround);
        CreateGroundSlab("ForestGround_North", groundRoot, BunkerHoleMinX, BunkerHoleMaxX, BunkerHoleMaxZ, HalfMapSize, centerY, palette.ForestGround);
    }

    private static void CreateGroundSlab(
        string name,
        Transform parent,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float centerY,
        Material material)
    {
        float sizeX = maxX - minX;
        float sizeZ = maxZ - minZ;
        Vector3 pos = new Vector3((minX + maxX) * 0.5f, centerY, (minZ + maxZ) * 0.5f);
        Vector3 scale = new Vector3(sizeX, GroundThickness, sizeZ);

        GameObject slab = CreatePrimitive(PrimitiveType.Cube, name, parent, pos, scale, material, keepCollider: true);
        slab.isStatic = true;
    }

    private static void BuildOuterBoundaries(Transform parent)
    {
        Transform boundsRoot = CreateEmpty("MapBoundaries", parent);
        const float wallHeight = 16f;
        const float wallThickness = 2f;
        float wallLength = MapSize + wallThickness * 2f;

        CreateInvisibleWall("Boundary_North", boundsRoot, new Vector3(0f, wallHeight * 0.5f, HalfMapSize + wallThickness * 0.5f), new Vector3(wallLength, wallHeight, wallThickness));
        CreateInvisibleWall("Boundary_South", boundsRoot, new Vector3(0f, wallHeight * 0.5f, -HalfMapSize - wallThickness * 0.5f), new Vector3(wallLength, wallHeight, wallThickness));
        CreateInvisibleWall("Boundary_East", boundsRoot, new Vector3(HalfMapSize + wallThickness * 0.5f, wallHeight * 0.5f, 0f), new Vector3(wallThickness, wallHeight, wallLength));
        CreateInvisibleWall("Boundary_West", boundsRoot, new Vector3(-HalfMapSize - wallThickness * 0.5f, wallHeight * 0.5f, 0f), new Vector3(wallThickness, wallHeight, wallLength));
    }

    private static void CreateInvisibleWall(string name, Transform parent, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = position;
        wall.isStatic = true;

        BoxCollider collider = wall.AddComponent<BoxCollider>();
        collider.size = size;
    }

    #endregion

    #region Trails

    private static void BuildTrails(Transform parent, ForestPalette palette, List<TrailSegment> segments)
    {
        Transform trailsRoot = CreateEmpty("Trails", parent);

        // Main stem from Base_Prototype South Gate (0, -12.5) to Crossroads (0, -26)
        BuildTrailPolyline("Trail_BaseGateStem", trailsRoot, palette.TrailDirt, segments, new[]
        {
            new Vector2(0f, -12.8f),
            new Vector2(0f, -26f)
        });

        // South to Swamp
        BuildTrailPolyline("Trail_ToSwamp", trailsRoot, palette.TrailDirt, segments, new[]
        {
            new Vector2(0f, -26f),
            new Vector2(4f, -56f),
            new Vector2(6f, -88f)
        });

        // South-West to Sawmill
        BuildTrailPolyline("Trail_ToSawmill", trailsRoot, palette.TrailDirt, segments, new[]
        {
            new Vector2(0f, -26f),
            new Vector2(-34f, -35f),
            new Vector2(-61f, -47f)
        });

        // South-East to Village
        BuildTrailPolyline("Trail_ToVillage", trailsRoot, palette.TrailDirt, segments, new[]
        {
            new Vector2(0f, -26f),
            new Vector2(36f, -31f),
            new Vector2(68f, -42f)
        });

        // West around Base (outside 22m radius) to Ranger Station
        BuildTrailPolyline("Trail_ToRangerStation", trailsRoot, palette.TrailDirt, segments, new[]
        {
            new Vector2(0f, -26f),
            new Vector2(-26f, -23f),
            new Vector2(-32f, 2f),
            new Vector2(-39f, 38f),
            new Vector2(-59f, 64f)
        });

        // East around Base (outside 22m radius) to Bunker entrance
        BuildTrailPolyline("Trail_ToBunker", trailsRoot, palette.TrailDirt, segments, new[]
        {
            new Vector2(0f, -26f),
            new Vector2(26f, -23f),
            new Vector2(32f, 2f),
            new Vector2(42f, 40f),
            new Vector2(65f, 68f),
            new Vector2(74f, 77f)
        });
    }

    private static void BuildTrailPolyline(
        string name,
        Transform parent,
        Material trailMaterial,
        List<TrailSegment> segments,
        Vector2[] waypoints)
    {
        Transform polyRoot = CreateEmpty(name, parent);
        const float stripY = -0.005f;
        const float stripHeight = 0.02f;

        for (int i = 0; i < waypoints.Length - 1; i++)
        {
            Vector2 a = waypoints[i];
            Vector2 b = waypoints[i + 1];
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < 0.01f)
                continue;

            Vector2 mid = (a + b) * 0.5f;
            float angleDeg = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;

            GameObject strip = CreatePrimitive(
                PrimitiveType.Cube,
                $"Segment_{i + 1}",
                polyRoot,
                new Vector3(mid.x, stripY, mid.y),
                new Vector3(TrailWidth, stripHeight, length + TrailWidth * 0.35f),
                trailMaterial,
                keepCollider: false);

            strip.transform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
            strip.isStatic = true;

            segments.Add(new TrailSegment
            {
                A = a,
                B = b,
                HalfWidth = TrailWidth * 0.5f
            });
        }
    }

    #endregion

    #region 5 Key Locations

    private static void BuildSawmill(
        Transform parent,
        ForestPalette palette,
        List<FuelSpawnPoint> fuelSpawns,
        List<LootSpawnPoint> lootSpawns,
        List<ExclusionCircle> exclusions)
    {
        Transform root = CreateEmpty("Location_Sawmill", parent);
        root.localPosition = SawmillPos;
        exclusions.Add(new ExclusionCircle { Center = new Vector2(SawmillPos.x, SawmillPos.z), Radius = 21f });

        // Open timber canopy (14m x 8m, height 4.2m)
        Transform canopy = CreateEmpty("Canopy", root);
        float[] postX = { -6.5f, 0f, 6.5f };
        float[] postZ = { -3.5f, 3.5f };
        for (int ix = 0; ix < postX.Length; ix++)
        {
            for (int iz = 0; iz < postZ.Length; iz++)
            {
                CreateStaticCube($"Post_{ix}_{iz}", canopy, new Vector3(postX[ix], 2.1f, postZ[iz]), new Vector3(0.35f, 4.2f, 0.35f), palette.WoodOld);
            }
        }

        // Canopy roof & beams
        CreateStaticCube("Canopy_Roof", canopy, new Vector3(0f, 4.35f, 0f), new Vector3(14.6f, 0.28f, 8.6f), palette.RoofRust);
        CreateStaticCube("Canopy_BeamFront", canopy, new Vector3(0f, 4.05f, -3.5f), new Vector3(13.4f, 0.25f, 0.25f), palette.WoodOld);
        CreateStaticCube("Canopy_BeamBack", canopy, new Vector3(0f, 4.05f, 3.5f), new Vector3(13.4f, 0.25f, 0.25f), palette.WoodOld);

        // Saw Table + Saw Blade + Log on conveyor
        Transform sawTable = CreateEmpty("SawTable", root);
        CreateStaticCube("Table_Base", sawTable, new Vector3(0f, 0.55f, 0f), new Vector3(5.4f, 1.1f, 1.6f), palette.MetalDark);
        CreateStaticCube("Saw_Housing", sawTable, new Vector3(0.3f, 1.45f, 0f), new Vector3(0.8f, 0.9f, 1.8f), palette.RoofRust);
        CreateStaticCube("Saw_Blade", sawTable, new Vector3(0.3f, 1.4f, 0f), new Vector3(0.08f, 1.1f, 1.1f), palette.Concrete);
        GameObject conveyorLog = CreatePrimitive(PrimitiveType.Cylinder, "Log_OnTable", sawTable, new Vector3(-1.3f, 1.35f, 0f), new Vector3(0.45f, 1.6f, 0.45f), palette.TreeTrunk, true);
        conveyorLog.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        conveyorLog.isStatic = true;

        // Log Piles
        BuildLogPile("LogPile_West", root, new Vector3(-10.5f, 0f, -2.5f), 12f, palette.TreeTrunk);
        BuildLogPile("LogPile_North", root, new Vector3(-3.5f, 0f, 8.0f), 85f, palette.TreeTrunk);

        // Plank Stacks
        BuildPlankStack("PlankStack_01", root, new Vector3(9.5f, 0f, -2.0f), -8f, palette.WoodPlanks);
        BuildPlankStack("PlankStack_02", root, new Vector3(9.2f, 0f, 3.0f), 5f, palette.WoodPlanks);

        // Foreman Tool Shack
        BuildSimpleBuilding("ForemanShack", root, new Vector3(4.5f, 0f, 9.5f), 180f, 4.6f, 3.2f, 4.0f, 1.6f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, addInteriorCover: false);

        // 4 Fuel Spawn Points
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Sawmill_01", root, new Vector3(2.8f, 0f, -1.6f), 25f, "Sawmill"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Sawmill_02", root, new Vector3(-5.0f, 0f, 2.2f), -40f, "Sawmill"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Sawmill_03", root, new Vector3(7.4f, 0f, 0.4f), 90f, "Sawmill"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Sawmill_04", root, new Vector3(4.5f, 0f, 9.8f), 180f, "Sawmill"));

        // 4 Common Loot Spawn Points
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Sawmill_01", root, new Vector3(-3.8f, 0f, -2.1f), 15f, LootRarity.Common, "Sawmill"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Sawmill_02", root, new Vector3(5.2f, 0f, 2.6f), -30f, LootRarity.Common, "Sawmill"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Sawmill_03", root, new Vector3(3.4f, 0f, 8.8f), 70f, LootRarity.Common, "Sawmill"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Sawmill_04", root, new Vector3(-8.0f, 0f, 3.8f), 140f, LootRarity.Common, "Sawmill"));
    }

    private static void BuildLogPile(string name, Transform parent, Vector3 localPos, float yRot, Material barkMaterial)
    {
        Transform pile = CreateEmpty(name, parent);
        pile.localPosition = localPos;
        pile.localRotation = Quaternion.Euler(0f, yRot, 0f);

        Vector3[] offsets =
        {
            new Vector3(0f, 0.28f, -0.62f),
            new Vector3(0f, 0.28f, 0f),
            new Vector3(0f, 0.28f, 0.62f),
            new Vector3(0f, 0.78f, -0.31f),
            new Vector3(0f, 0.78f, 0.31f),
            new Vector3(0f, 1.26f, 0f)
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            GameObject log = CreatePrimitive(PrimitiveType.Cylinder, $"Log_{i + 1}", pile, offsets[i], new Vector3(0.56f, 2.3f, 0.56f), barkMaterial, true);
            log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            log.isStatic = true;
        }
    }

    private static void BuildPlankStack(string name, Transform parent, Vector3 localPos, float yRot, Material plankMaterial)
    {
        Transform stack = CreateEmpty(name, parent);
        stack.localPosition = localPos;
        stack.localRotation = Quaternion.Euler(0f, yRot, 0f);

        for (int layer = 0; layer < 4; layer++)
        {
            CreateStaticCube($"Planks_Layer_{layer + 1}", stack, new Vector3(0f, 0.16f + layer * 0.32f, 0f), new Vector3(3.8f, 0.26f, 1.5f), plankMaterial);
        }
    }

    private static void BuildVillage(
        Transform parent,
        ForestPalette palette,
        List<FuelSpawnPoint> fuelSpawns,
        List<LootSpawnPoint> lootSpawns,
        List<ExclusionCircle> exclusions)
    {
        Transform root = CreateEmpty("Location_Village", parent);
        root.localPosition = VillagePos;
        exclusions.Add(new ExclusionCircle { Center = new Vector2(VillagePos.x, VillagePos.z), Radius = 27f });

        // 3 Houses with open doorways and interior cover
        BuildSimpleBuilding("House_01", root, new Vector3(-11f, 0f, 8f), 145f, 7.2f, 3.4f, 6.0f, 1.8f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, addInteriorCover: true);
        BuildSimpleBuilding("House_02", root, new Vector3(11f, 0f, 9f), -145f, 6.8f, 3.4f, 5.8f, 1.8f, palette.Concrete, palette.RoofRust, palette.WoodPlanks, addInteriorCover: true);
        BuildSimpleBuilding("House_03", root, new Vector3(-10f, 0f, -9f), 35f, 7.0f, 3.4f, 6.0f, 1.8f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, addInteriorCover: true);

        // Garage / Barn with wider entrance
        BuildSimpleBuilding("Garage_Shed", root, new Vector3(11f, 0f, -8.5f), -35f, 8.6f, 3.9f, 6.6f, 3.4f, palette.Concrete, palette.RoofRust, palette.MetalDark, addInteriorCover: true);

        // Central Village Square Well & Crates
        Transform square = CreateEmpty("VillageSquare", root);
        CreateStaticCube("Well_Base", square, new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 1.1f, 1.8f), palette.Rock);
        CreateStaticCube("Well_PostL", square, new Vector3(-0.8f, 1.6f, 0f), new Vector3(0.16f, 2.2f, 0.16f), palette.WoodOld);
        CreateStaticCube("Well_PostR", square, new Vector3(0.8f, 1.6f, 0f), new Vector3(0.16f, 2.2f, 0.16f), palette.WoodOld);
        CreateStaticCube("Well_Roof", square, new Vector3(0f, 2.75f, 0f), new Vector3(2.2f, 0.22f, 1.8f), palette.RoofRust);
        CreateStaticCube("Square_Crate", square, new Vector3(2.4f, 0.45f, -1.2f), new Vector3(0.9f, 0.9f, 0.9f), palette.WoodPlanks);

        // 3 Fuel Spawn Points
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Village_01", root, new Vector3(-11.5f, 0f, 8.5f), 20f, "Village"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Village_02", root, new Vector3(-10.2f, 0f, -9.2f), -50f, "Village"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Village_03", root, new Vector3(11.6f, 0f, -9.0f), 110f, "Village"));

        // 4 Common Loot Spawn Points
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Village_01", root, new Vector3(-9.6f, 0f, 7.2f), 40f, LootRarity.Common, "Village"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Village_02", root, new Vector3(10.6f, 0f, 8.8f), -25f, LootRarity.Common, "Village"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Village_03", root, new Vector3(-8.8f, 0f, -8.2f), 115f, LootRarity.Common, "Village"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Village_04", root, new Vector3(9.4f, 0f, -7.2f), -80f, LootRarity.Common, "Village"));
    }

    private static void BuildSimpleBuilding(
        string name,
        Transform parent,
        Vector3 localPos,
        float yRotation,
        float width,
        float height,
        float depth,
        float doorWidth,
        Material wallMat,
        Material roofMat,
        Material propMat,
        bool addInteriorCover)
    {
        Transform building = CreateEmpty(name, parent);
        building.localPosition = localPos;
        building.localRotation = Quaternion.Euler(0f, yRotation, 0f);

        const float wallThick = 0.28f;
        const float doorHeight = 2.45f;
        float halfW = width * 0.5f;
        float halfD = depth * 0.5f;

        // Visual interior floor (non-colliding so walking inside is seamless)
        CreatePrimitive(PrimitiveType.Cube, "Floor_Visual", building, new Vector3(0f, 0.01f, 0f), new Vector3(width - 0.2f, 0.02f, depth - 0.2f), propMat, keepCollider: false).isStatic = true;

        // Back wall (-Z), Left wall (-X), Right wall (+X)
        CreateStaticCube("Wall_Back", building, new Vector3(0f, height * 0.5f, -halfD), new Vector3(width, height, wallThick), wallMat);
        CreateStaticCube("Wall_Left", building, new Vector3(-halfW, height * 0.5f, 0f), new Vector3(wallThick, height, depth), wallMat);
        CreateStaticCube("Wall_Right", building, new Vector3(halfW, height * 0.5f, 0f), new Vector3(wallThick, height, depth), wallMat);

        // Front wall (+Z) with centered open doorway
        float sideWidth = Mathf.Max(0.4f, (width - doorWidth) * 0.5f);
        float sideOffsetX = doorWidth * 0.5f + sideWidth * 0.5f;
        CreateStaticCube("Wall_Front_Left", building, new Vector3(-sideOffsetX, height * 0.5f, halfD), new Vector3(sideWidth, height, wallThick), wallMat);
        CreateStaticCube("Wall_Front_Right", building, new Vector3(sideOffsetX, height * 0.5f, halfD), new Vector3(sideWidth, height, wallThick), wallMat);

        float headerHeight = Mathf.Max(0.3f, height - doorHeight);
        CreateStaticCube("Wall_Front_Header", building, new Vector3(0f, doorHeight + headerHeight * 0.5f, halfD), new Vector3(doorWidth, headerHeight, wallThick), wallMat);

        // Roof slab
        CreateStaticCube("Roof", building, new Vector3(0f, height + 0.14f, 0f), new Vector3(width + 0.6f, 0.28f, depth + 0.6f), roofMat);

        if (addInteriorCover)
        {
            // Interior divider / table / crates for hiding from enemies
            CreateStaticCube("Interior_CoverWall", building, new Vector3(-halfW * 0.35f, 1.05f, -halfD * 0.1f), new Vector3(width * 0.42f, 2.1f, 0.22f), wallMat);
            CreateStaticCube("Interior_Table", building, new Vector3(halfW * 0.42f, 0.45f, -halfD * 0.55f), new Vector3(1.6f, 0.9f, 0.9f), propMat);
            CreateStaticCube("Interior_Crate", building, new Vector3(-halfW * 0.65f, 0.45f, -halfD * 0.62f), new Vector3(0.9f, 0.9f, 0.9f), propMat);
        }
    }

    private static void BuildRangerStation(
        Transform parent,
        ForestPalette palette,
        List<FuelSpawnPoint> fuelSpawns,
        List<LootSpawnPoint> lootSpawns,
        List<ExclusionCircle> exclusions)
    {
        Transform root = CreateEmpty("Location_RangerStation", parent);
        root.localPosition = RangerPos;
        exclusions.Add(new ExclusionCircle { Center = new Vector2(RangerPos.x, RangerPos.z), Radius = 21f });

        // Watchtower with walkable switchback ramp
        Transform tower = CreateEmpty("Watchtower", root);
        tower.localPosition = new Vector3(-4.5f, 0f, 3.0f);

        const float deckY = 8.0f;
        const float halfSpan = 2.2f;
        Vector2[] legs =
        {
            new Vector2(-halfSpan, -halfSpan),
            new Vector2(halfSpan, -halfSpan),
            new Vector2(-halfSpan, halfSpan),
            new Vector2(halfSpan, halfSpan)
        };

        for (int i = 0; i < legs.Length; i++)
        {
            CreateStaticCube($"TowerLeg_{i + 1}", tower, new Vector3(legs[i].x, deckY * 0.5f, legs[i].y), new Vector3(0.35f, deckY, 0.35f), palette.WoodOld);
            CreateStaticCube($"TowerUpperPost_{i + 1}", tower, new Vector3(legs[i].x, deckY + 1.6f, legs[i].y), new Vector3(0.24f, 3.2f, 0.24f), palette.WoodOld);
        }

        // Mid bracing & Observation Deck
        CreateStaticCube("Deck_Floor", tower, new Vector3(0f, deckY, 0f), new Vector3(5.2f, 0.25f, 5.2f), palette.WoodPlanks);
        CreateStaticCube("Deck_Roof", tower, new Vector3(0f, deckY + 3.25f, 0f), new Vector3(5.8f, 0.28f, 5.8f), palette.RoofRust);

        // Railings (leave opening on East side North half where TopLanding meets Deck)
        CreateStaticCube("Rail_North", tower, new Vector3(0f, deckY + 0.6f, 2.45f), new Vector3(4.9f, 1.0f, 0.15f), palette.WoodOld);
        CreateStaticCube("Rail_South", tower, new Vector3(0f, deckY + 0.6f, -2.45f), new Vector3(4.9f, 1.0f, 0.15f), palette.WoodOld);
        CreateStaticCube("Rail_West", tower, new Vector3(-2.45f, deckY + 0.6f, 0f), new Vector3(0.15f, 1.0f, 4.9f), palette.WoodOld);
        CreateStaticCube("Rail_East_SouthHalf", tower, new Vector3(2.45f, deckY + 0.6f, -1.0f), new Vector3(0.15f, 1.0f, 2.8f), palette.WoodOld);

        // Walkable switchback ramp (Ground Y=0 -> Mid Landing top Y=4.125 -> Top Landing & Deck top Y=8.125)
        CreateStaticCube("Ramp_MidLanding", tower, new Vector3(3.4f, 4.0f, -5.6f), new Vector3(2.2f, 0.25f, 2.2f), palette.WoodPlanks);
        CreateStaticCube("Ramp_LandingPost1", tower, new Vector3(4.3f, 2.0f, -6.5f), new Vector3(0.25f, 4.0f, 0.25f), palette.WoodOld);
        CreateStaticCube("Ramp_LandingPost2", tower, new Vector3(2.5f, 2.0f, -6.5f), new Vector3(0.25f, 4.0f, 0.25f), palette.WoodOld);

        CreateStaticCube("Ramp_TopLanding", tower, new Vector3(3.4f, 8.0f, 2.2f), new Vector3(2.0f, 0.25f, 2.2f), palette.WoodPlanks);
        CreateStaticCube("Ramp_TopPost1", tower, new Vector3(4.25f, 4.0f, 3.1f), new Vector3(0.25f, 8.0f, 0.25f), palette.WoodOld);
        CreateStaticCube("Ramp_TopPost2", tower, new Vector3(4.25f, 4.0f, 1.3f), new Vector3(0.25f, 8.0f, 0.25f), palette.WoodOld);

        // Flight 1 (~30 deg): from (-4.5, 0, -5.6) up to MidLanding West edge (2.3, 4.125, -5.6)
        CreateWalkableRamp("Ramp_Flight1", tower, new Vector3(-4.5f, -0.02f, -5.6f), new Vector3(2.3f, 4.125f, -5.6f), 1.6f, palette.WoodPlanks);
        // Flight 2 (~34 deg): from MidLanding North edge (3.4, 4.125, -4.5) up to TopLanding South edge (3.4, 8.125, 1.1)
        CreateWalkableRamp("Ramp_Flight2", tower, new Vector3(3.4f, 4.125f, -4.5f), new Vector3(3.4f, 8.125f, 1.1f), 1.6f, palette.WoodPlanks);

        // Storage crates beneath watchtower
        CreateStaticCube("Tower_SupplyCrate", tower, new Vector3(-0.8f, 0.45f, 0.8f), new Vector3(1.1f, 0.9f, 1.1f), palette.LootCrate);

        // Ranger Cabin beside Watchtower
        BuildSimpleBuilding("RangerCabin", root, new Vector3(6.2f, 0f, -2.5f), 180f, 7.0f, 3.4f, 5.6f, 1.8f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, addInteriorCover: true);

        // Landmark Beacon / Spotlight on Cabin & Watchtower
        Transform beacon = CreateEmpty("RangerBeacon", root);
        beacon.localPosition = new Vector3(6.2f, 3.65f, -5.0f);
        CreateStaticCube("Beacon_Pole", beacon, new Vector3(0f, 0.8f, 0f), new Vector3(0.16f, 1.6f, 0.16f), palette.MetalDark);
        CreatePrimitive(PrimitiveType.Cube, "Beacon_LampHead", beacon, new Vector3(0f, 1.7f, -0.15f), new Vector3(0.55f, 0.35f, 0.35f), palette.BeaconLight, keepCollider: false).isStatic = true;

        GameObject spotObj = new GameObject("Ranger_Spotlight");
        spotObj.transform.SetParent(beacon, false);
        spotObj.transform.localPosition = new Vector3(0f, 1.65f, -0.4f);
        spotObj.transform.localRotation = Quaternion.Euler(22f, 160f, 0f);
        Light spotLight = spotObj.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 55f;
        spotLight.spotAngle = 58f;
        spotLight.intensity = 20f;
        spotLight.color = new Color(1f, 0.88f, 0.62f);

        GameObject pointObj = new GameObject("Ranger_BeaconGlow");
        pointObj.transform.SetParent(beacon, false);
        pointObj.transform.localPosition = new Vector3(0f, 1.8f, -0.3f);
        Light beaconPoint = pointObj.AddComponent<Light>();
        beaconPoint.type = LightType.Point;
        beaconPoint.range = 28f;
        beaconPoint.intensity = 7f;
        beaconPoint.color = new Color(1f, 0.84f, 0.52f);

        // Tower top landmark lamp
        CreatePrimitive(PrimitiveType.Sphere, "Tower_BeaconBulb", tower, new Vector3(0f, deckY + 3.6f, 0f), new Vector3(0.45f, 0.45f, 0.45f), palette.BeaconLight, keepCollider: false).isStatic = true;
        GameObject towerGlow = new GameObject("Tower_BeaconLight");
        towerGlow.transform.SetParent(tower, false);
        towerGlow.transform.localPosition = new Vector3(0f, deckY + 3.9f, 0f);
        Light towerLight = towerGlow.AddComponent<Light>();
        towerLight.type = LightType.Point;
        towerLight.range = 24f;
        towerLight.intensity = 6f;
        towerLight.color = new Color(1f, 0.78f, 0.42f);

        // 2 Fuel Spawn Points
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Ranger_01", root, new Vector3(6.5f, 0f, -2.0f), 40f, "RangerStation"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Ranger_02", root, new Vector3(-4.0f, 0f, 2.4f), -15f, "RangerStation"));

        // 3 Loot Spawn Points (2 Common at cabin/ground, 1 Rare atop watchtower deck)
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Ranger_01", root, new Vector3(5.0f, 0f, -1.6f), 20f, LootRarity.Common, "RangerStation"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Ranger_02", root, new Vector3(-3.0f, 0f, 4.4f), -45f, LootRarity.Common, "RangerStation"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Ranger_03_Tower", root, new Vector3(-4.5f, deckY + 0.125f, 3.0f), 90f, LootRarity.Rare, "RangerStation"));
    }

    private static void BuildSwamp(
        Transform parent,
        ForestPalette palette,
        List<LootSpawnPoint> lootSpawns,
        List<ExclusionCircle> exclusions)
    {
        Transform root = CreateEmpty("Location_Swamp", parent);
        root.localPosition = SwampPos;
        exclusions.Add(new ExclusionCircle { Center = new Vector2(SwampPos.x, SwampPos.z), Radius = 25f });

        // Murky mud/water plane (no collider so player wades right through it)
        GameObject waterPlane = CreatePrimitive(
            PrimitiveType.Cube,
            "SwampWaterSurface",
            root,
            new Vector3(0f, 0.01f, 0f),
            new Vector3(32f, 0.04f, 26f),
            palette.SwampMud,
            keepCollider: false);
        waterPlane.isStatic = true;

        // Low earth banks framing the sunken swamp basin (opening on North for trail entry)
        Transform banks = CreateEmpty("SwampBanks", root);
        CreateBank("Bank_South", banks, new Vector3(0f, 0.35f, -14.2f), new Vector3(34f, 0.9f, 3.6f), 0f, palette.SwampBank);
        CreateBank("Bank_West", banks, new Vector3(-17.2f, 0.35f, 0f), new Vector3(3.8f, 0.9f, 28f), 0f, palette.SwampBank);
        CreateBank("Bank_East", banks, new Vector3(17.2f, 0.35f, 0f), new Vector3(3.8f, 0.9f, 28f), 0f, palette.SwampBank);
        CreateBank("Bank_North_West", banks, new Vector3(-10.5f, 0.3f, 14.0f), new Vector3(13f, 0.75f, 3.2f), 6f, palette.SwampBank);
        CreateBank("Bank_North_East", banks, new Vector3(10.5f, 0.3f, 14.0f), new Vector3(13f, 0.75f, 3.2f), -6f, palette.SwampBank);

        // Debris, half-submerged wreckage, dead trunks, stepping logs
        Transform debris = CreateEmpty("SwampDebris", root);
        GameObject wreckBody = CreatePrimitive(PrimitiveType.Cube, "SunkenWreck_Hull", debris, new Vector3(-5.5f, 0.45f, -3.0f), new Vector3(4.2f, 1.4f, 2.2f), palette.RoofRust, true);
        wreckBody.transform.localRotation = Quaternion.Euler(11f, 32f, -9f);
        wreckBody.isStatic = true;

        GameObject sunkenShackWall = CreatePrimitive(PrimitiveType.Cube, "CollapsedShack_Wall", debris, new Vector3(7.5f, 0.35f, 3.5f), new Vector3(3.8f, 0.3f, 2.6f), palette.WoodOld, true);
        sunkenShackWall.transform.localRotation = Quaternion.Euler(-16f, -24f, 8f);
        sunkenShackWall.isStatic = true;

        GameObject fallenLog1 = CreatePrimitive(PrimitiveType.Cylinder, "FallenDeadTree_01", debris, new Vector3(1.5f, 0.25f, -5.5f), new Vector3(0.55f, 3.6f, 0.55f), palette.TreeTrunk, true);
        fallenLog1.transform.localRotation = Quaternion.Euler(84f, 28f, 0f);
        fallenLog1.isStatic = true;

        GameObject fallenLog2 = CreatePrimitive(PrimitiveType.Cylinder, "FallenDeadTree_02", debris, new Vector3(-8.0f, 0.22f, 5.0f), new Vector3(0.45f, 3.0f, 0.45f), palette.TreeTrunk, true);
        fallenLog2.transform.localRotation = Quaternion.Euler(86f, -55f, 0f);
        fallenLog2.isStatic = true;

        CreateStaticCube("Swamp_Crate_01", debris, new Vector3(4.2f, 0.35f, -1.5f), new Vector3(1.1f, 0.8f, 1.1f), palette.WoodPlanks);
        CreateStaticCube("Swamp_Crate_02", debris, new Vector3(-2.0f, 0.3f, 4.2f), new Vector3(0.95f, 0.7f, 0.95f), palette.MetalDark);

        // SwampZone trigger volume (slows player & emits werewolf noise)
        GameObject triggerObj = new GameObject("SwampZone");
        triggerObj.transform.SetParent(root, false);
        triggerObj.transform.localPosition = new Vector3(0f, 1.9f, 0f);

        BoxCollider triggerBox = triggerObj.AddComponent<BoxCollider>();
        triggerBox.isTrigger = true;
        triggerBox.size = new Vector3(30f, 4.0f, 24f);

        SwampZone swampZone = triggerObj.AddComponent<SwampZone>();
        SerializedObject so = new SerializedObject(swampZone);
        so.FindProperty("playerSlowMultiplier").floatValue = 0.5f;
        so.FindProperty("noiseRadius").floatValue = 35f;
        so.FindProperty("noiseEmitInterval").floatValue = 1.25f;
        so.FindProperty("logNoiseEvents").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(swampZone);

        // 3 Rare Loot Spawn Points amid swamp debris (high risk, high reward)
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Swamp_01", root, new Vector3(-3.5f, 0.04f, -2.2f), 25f, LootRarity.Rare, "Swamp"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Swamp_02", root, new Vector3(5.4f, 0.04f, 2.2f), -40f, LootRarity.Rare, "Swamp"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Swamp_03", root, new Vector3(-6.2f, 0.04f, 5.5f), 110f, LootRarity.Rare, "Swamp"));
    }

    private static void CreateBank(string name, Transform parent, Vector3 pos, Vector3 scale, float yRot, Material mat)
    {
        GameObject bank = CreatePrimitive(PrimitiveType.Cube, name, parent, pos, scale, mat, true);
        bank.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        bank.isStatic = true;
    }

    private static void BuildBunker(
        Transform parent,
        ForestPalette palette,
        List<FuelSpawnPoint> fuelSpawns,
        List<LootSpawnPoint> lootSpawns,
        List<ExclusionCircle> exclusions)
    {
        Transform root = CreateEmpty("Location_Bunker", parent);
        root.localPosition = BunkerPos;
        // Cover both surface entrance and underground footprint so no trees spawn on top of the bunker entrance
        exclusions.Add(new ExclusionCircle { Center = new Vector2(BunkerPos.x, BunkerPos.z), Radius = 18f });
        exclusions.Add(new ExclusionCircle { Center = new Vector2(BunkerPos.x, BunkerPos.z + 15f), Radius = 15f });

        // Surface concrete entrance portal around opening X in [-1.8, 1.8], Z in [-4.0, 6.0]
        Transform entrance = CreateEmpty("BunkerEntrance", root);
        CreateStaticCube("Entrance_WallWest", entrance, new Vector3(-2.1f, 1.4f, 0.5f), new Vector3(0.6f, 3.0f, 10.2f), palette.Concrete);
        CreateStaticCube("Entrance_WallEast", entrance, new Vector3(2.1f, 1.4f, 0.5f), new Vector3(0.6f, 3.0f, 10.2f), palette.Concrete);
        CreateStaticCube("Entrance_RoofHood", entrance, new Vector3(0f, 2.95f, 0.6f), new Vector3(5.0f, 0.45f, 10.4f), palette.Concrete);
        CreateStaticCube("Entrance_BackCap", entrance, new Vector3(0f, 1.4f, 5.8f), new Vector3(4.8f, 3.0f, 0.5f), palette.Concrete);

        // Emergency beacon over entrance
        CreatePrimitive(PrimitiveType.Cube, "Entrance_WarningLamp", entrance, new Vector3(0f, 2.55f, -4.65f), new Vector3(0.45f, 0.18f, 0.18f), palette.BunkerEmergency, keepCollider: false).isStatic = true;
        CreateBunkerPointLight("Light_Entrance", entrance, new Vector3(0f, 2.3f, -5.0f), 14f, 4.5f, new Color(1f, 0.35f, 0.2f));

        // Walkable concrete descent ramp from local Z=-4.0 (Y=-0.02) down to Z=+6.0 (Y=-4.0)
        Transform descent = CreateEmpty("BunkerDescent", root);
        CreateWalkableRamp("Descent_Ramp", descent, new Vector3(0f, -0.02f, -4.0f), new Vector3(0f, -4.0f, 6.0f), 3.6f, palette.ConcreteDark);
        // Underground stairwell shaft retaining walls
        CreateStaticCube("Shaft_WallWest", descent, new Vector3(-2.0f, -2.0f, 1.0f), new Vector3(0.4f, 4.2f, 10.4f), palette.ConcreteDark);
        CreateStaticCube("Shaft_WallEast", descent, new Vector3(2.0f, -2.0f, 1.0f), new Vector3(0.4f, 4.2f, 10.4f), palette.ConcreteDark);

        // Underground Bunker Complex: floor top Y = -4.0, ceiling bottom Y = -1.0 (3.0m height)
        Transform interior = CreateEmpty("BunkerInterior", root);
        const float floorTopY = -4.0f;
        const float roomHeight = 3.0f;
        const float wallMidY = floorTopY + roomHeight * 0.5f; // -2.5
        const float wallT = 0.35f;

        // Main Corridor: X in [-1.8, 1.8], Z in [6.0, 22.0]
        CreateStaticCube("Corridor_Floor", interior, new Vector3(0f, floorTopY - 0.2f, 14.0f), new Vector3(4.0f, 0.4f, 16.4f), palette.ConcreteDark);
        CreateStaticCube("Corridor_Ceiling", interior, new Vector3(0f, floorTopY + roomHeight + 0.2f, 14.0f), new Vector3(4.0f, 0.4f, 16.4f), palette.ConcreteDark);

        // Corridor West wall with 2.0m doorway into Storage Room at Z in [10.0, 12.0]
        CreateStaticCube("Corridor_WallWest_A", interior, new Vector3(-1.8f, wallMidY, 8.0f), new Vector3(wallT, roomHeight, 4.0f), palette.ConcreteDark);
        CreateStaticCube("Corridor_WallWest_B", interior, new Vector3(-1.8f, wallMidY, 17.0f), new Vector3(wallT, roomHeight, 10.0f), palette.ConcreteDark);
        CreateStaticCube("Corridor_DoorHeaderWest", interior, new Vector3(-1.8f, floorTopY + 2.7f, 11.0f), new Vector3(wallT, 0.6f, 2.0f), palette.ConcreteDark);

        // Corridor East wall with 2.0m doorway into Server Room at Z in [13.5, 15.5]
        CreateStaticCube("Corridor_WallEast_A", interior, new Vector3(1.8f, wallMidY, 9.75f), new Vector3(wallT, roomHeight, 7.5f), palette.ConcreteDark);
        CreateStaticCube("Corridor_WallEast_B", interior, new Vector3(1.8f, wallMidY, 18.75f), new Vector3(wallT, roomHeight, 6.5f), palette.ConcreteDark);
        CreateStaticCube("Corridor_DoorHeaderEast", interior, new Vector3(1.8f, floorTopY + 2.7f, 14.5f), new Vector3(wallT, 0.6f, 2.0f), palette.ConcreteDark);

        // West Room: Storage Room (X in [-8.2, -1.8], Z in [7.5, 14.5])
        Transform storageRoom = CreateEmpty("BunkerRoom_Storage", interior);
        CreateStaticCube("Floor", storageRoom, new Vector3(-5.0f, floorTopY - 0.2f, 11.0f), new Vector3(6.8f, 0.4f, 7.4f), palette.ConcreteDark);
        CreateStaticCube("Ceiling", storageRoom, new Vector3(-5.0f, floorTopY + roomHeight + 0.2f, 11.0f), new Vector3(6.8f, 0.4f, 7.4f), palette.ConcreteDark);
        CreateStaticCube("Wall_West", storageRoom, new Vector3(-8.2f, wallMidY, 11.0f), new Vector3(wallT, roomHeight, 7.2f), palette.ConcreteDark);
        CreateStaticCube("Wall_South", storageRoom, new Vector3(-5.0f, wallMidY, 7.5f), new Vector3(6.6f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("Wall_North", storageRoom, new Vector3(-5.0f, wallMidY, 14.5f), new Vector3(6.6f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("RareLootShelf_01", storageRoom, new Vector3(-6.8f, floorTopY + 0.55f, 12.8f), new Vector3(1.8f, 1.1f, 0.9f), palette.LootCrate);
        CreateStaticCube("RareLootCrate_01", storageRoom, new Vector3(-6.6f, floorTopY + 0.45f, 9.2f), new Vector3(1.1f, 0.9f, 1.1f), palette.LootCrate);

        // East Room: Server / Control Room (X in [1.8, 8.2], Z in [11.0, 18.0])
        Transform serverRoom = CreateEmpty("BunkerRoom_Server", interior);
        CreateStaticCube("Floor", serverRoom, new Vector3(5.0f, floorTopY - 0.2f, 14.5f), new Vector3(6.8f, 0.4f, 7.4f), palette.ConcreteDark);
        CreateStaticCube("Ceiling", serverRoom, new Vector3(5.0f, floorTopY + roomHeight + 0.2f, 14.5f), new Vector3(6.8f, 0.4f, 7.4f), palette.ConcreteDark);
        CreateStaticCube("Wall_East", serverRoom, new Vector3(8.2f, wallMidY, 14.5f), new Vector3(wallT, roomHeight, 7.2f), palette.ConcreteDark);
        CreateStaticCube("Wall_South", serverRoom, new Vector3(5.0f, wallMidY, 11.0f), new Vector3(6.6f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("Wall_North", serverRoom, new Vector3(5.0f, wallMidY, 18.0f), new Vector3(6.6f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("ServerRack_01", serverRoom, new Vector3(6.6f, floorTopY + 1.1f, 12.6f), new Vector3(1.2f, 2.2f, 0.8f), palette.MetalDark);
        CreateStaticCube("ServerRack_02", serverRoom, new Vector3(6.6f, floorTopY + 1.1f, 16.0f), new Vector3(1.2f, 2.2f, 0.8f), palette.MetalDark);
        CreateStaticCube("RareLootCrate_02", serverRoom, new Vector3(4.5f, floorTopY + 0.45f, 16.8f), new Vector3(1.2f, 0.9f, 0.9f), palette.LootCrate);

        // End Room: Vault Room (X in [-4.5, 4.5], Z in [22.0, 28.0])
        Transform vaultRoom = CreateEmpty("BunkerRoom_Vault", interior);
        CreateStaticCube("Floor", vaultRoom, new Vector3(0f, floorTopY - 0.2f, 25.0f), new Vector3(9.4f, 0.4f, 6.4f), palette.ConcreteDark);
        CreateStaticCube("Ceiling", vaultRoom, new Vector3(0f, floorTopY + roomHeight + 0.2f, 25.0f), new Vector3(9.4f, 0.4f, 6.4f), palette.ConcreteDark);
        CreateStaticCube("Wall_North", vaultRoom, new Vector3(0f, wallMidY, 28.0f), new Vector3(9.2f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("Wall_West", vaultRoom, new Vector3(-4.5f, wallMidY, 25.0f), new Vector3(wallT, roomHeight, 6.2f), palette.ConcreteDark);
        CreateStaticCube("Wall_East", vaultRoom, new Vector3(4.5f, wallMidY, 25.0f), new Vector3(wallT, roomHeight, 6.2f), palette.ConcreteDark);
        CreateStaticCube("Wall_South_Left", vaultRoom, new Vector3(-3.15f, wallMidY, 22.0f), new Vector3(2.7f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("Wall_South_Right", vaultRoom, new Vector3(3.15f, wallMidY, 22.0f), new Vector3(2.7f, roomHeight, wallT), palette.ConcreteDark);
        CreateStaticCube("Vault_RareLootTable", vaultRoom, new Vector3(0f, floorTopY + 0.5f, 26.2f), new Vector3(2.8f, 1.0f, 1.2f), palette.LootCrate);

        // Underground emergency lights
        CreateBunkerPointLight("Light_Corridor", interior, new Vector3(0f, floorTopY + 2.65f, 12.5f), 14f, 3.5f, new Color(1f, 0.45f, 0.28f));
        CreateBunkerPointLight("Light_Storage", storageRoom, new Vector3(-5.0f, floorTopY + 2.65f, 11.0f), 11f, 3.0f, new Color(1f, 0.72f, 0.45f));
        CreateBunkerPointLight("Light_Server", serverRoom, new Vector3(5.0f, floorTopY + 2.65f, 14.5f), 11f, 3.0f, new Color(0.55f, 0.85f, 1f));
        CreateBunkerPointLight("Light_Vault", vaultRoom, new Vector3(0f, floorTopY + 2.65f, 25.0f), 12f, 3.5f, new Color(1f, 0.35f, 0.25f));

        // 2 Fuel Spawn Points inside the underground bunker
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Bunker_01", root, new Vector3(-4.8f, floorTopY, 12.5f), 35f, "Bunker"));
        fuelSpawns.Add(CreateFuelSpawnPoint("FuelSpawn_Bunker_02", root, new Vector3(2.6f, floorTopY, 25.4f), -70f, "Bunker"));

        // 4 Rare Loot Spawn Points inside underground bunker rooms
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Bunker_01", root, new Vector3(-5.8f, floorTopY, 10.6f), 20f, LootRarity.Rare, "Bunker"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Bunker_02", root, new Vector3(4.8f, floorTopY, 13.8f), -35f, LootRarity.Rare, "Bunker"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Bunker_03", root, new Vector3(-1.8f, floorTopY, 25.0f), 65f, LootRarity.Rare, "Bunker"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Bunker_04", root, new Vector3(0.0f, floorTopY + 1.0f, 26.2f), 0f, LootRarity.Rare, "Bunker"));
    }

    private static void CreateBunkerPointLight(string name, Transform parent, Vector3 localPos, float range, float intensity, Color color)
    {
        GameObject lightObj = new GameObject(name);
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = localPos;

        Light lightComp = lightObj.AddComponent<Light>();
        lightComp.type = LightType.Point;
        lightComp.range = range;
        lightComp.intensity = intensity;
        lightComp.color = color;
        lightComp.shadows = LightShadows.None;
    }

    private static void CreateWalkableRamp(string name, Transform parent, Vector3 startTop, Vector3 endTop, float width, Material mat)
    {
        const float thickness = 0.28f;
        Vector3 delta = endTop - startTop;
        float length = delta.magnitude;
        if (length < 0.01f)
            return;

        Vector3 midTop = (startTop + endTop) * 0.5f;
        Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);
        Vector3 surfaceNormal = rot * Vector3.up;
        Vector3 centerPos = midTop - surfaceNormal * (thickness * 0.5f);

        GameObject ramp = CreatePrimitive(PrimitiveType.Cube, name, parent, centerPos, new Vector3(width, thickness, length), mat, keepCollider: true);
        ramp.transform.localRotation = rot;
        ramp.isStatic = true;
    }

    #endregion

    #region Procedural Trees & Rocks

    private static void BuildTreesAndRocks(
        Transform parent,
        ForestPalette palette,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions,
        out int treesCreated,
        out int rocksCreated)
    {
        Transform envRoot = CreateEmpty("Environment", parent);
        Transform treesRoot = CreateEmpty("Trees", envRoot);
        Transform rocksRoot = CreateEmpty("Rocks", envRoot);

        System.Random rng = new System.Random(133742);
        List<Vector2> placedTrees = new List<Vector2>(TargetTreeCount);

        const float spawnLimit = HalfMapSize - 5f;
        int maxTreeAttempts = TargetTreeCount * 16;

        for (int attempt = 0; attempt < maxTreeAttempts && placedTrees.Count < TargetTreeCount; attempt++)
        {
            float x = NextRange(rng, -spawnLimit, spawnLimit);
            float z = NextRange(rng, -spawnLimit, spawnLimit);
            Vector2 candidate = new Vector2(x, z);

            if (!IsValidPlacement(candidate, BaseExclusionRadius, 2.4f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, MinTreeSpacing))
                continue;

            placedTrees.Add(candidate);
            CreateTree($"Tree_{placedTrees.Count:000}", treesRoot, candidate, rng, palette);
        }

        treesCreated = placedTrees.Count;

        List<Vector2> placedRocks = new List<Vector2>(TargetRockCount);
        int maxRockAttempts = TargetRockCount * 14;

        for (int attempt = 0; attempt < maxRockAttempts && placedRocks.Count < TargetRockCount; attempt++)
        {
            float x = NextRange(rng, -spawnLimit, spawnLimit);
            float z = NextRange(rng, -spawnLimit, spawnLimit);
            Vector2 candidate = new Vector2(x, z);

            if (!IsValidPlacement(candidate, BaseExclusionRadius, 1.5f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) || IsTooCloseToExisting(candidate, placedRocks, 3.5f))
                continue;

            placedRocks.Add(candidate);
            CreateRock($"Rock_{placedRocks.Count:00}", rocksRoot, candidate, rng, palette.Rock);
        }

        rocksCreated = placedRocks.Count;
    }

    private static bool IsValidPlacement(
        Vector2 point,
        float baseRadius,
        float trailPadding,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions)
    {
        if (point.sqrMagnitude < baseRadius * baseRadius)
            return false;

        for (int i = 0; i < locationExclusions.Count; i++)
        {
            ExclusionCircle zone = locationExclusions[i];
            if ((point - zone.Center).sqrMagnitude < zone.Radius * zone.Radius)
                return false;
        }

        for (int i = 0; i < trails.Count; i++)
        {
            TrailSegment seg = trails[i];
            float minClearance = seg.HalfWidth + trailPadding;
            if (DistancePointToSegmentSq(point, seg.A, seg.B) < minClearance * minClearance)
                return false;
        }

        return true;
    }

    private static bool IsTooCloseToExisting(Vector2 candidate, List<Vector2> existing, float minDistance)
    {
        float minSq = minDistance * minDistance;
        for (int i = 0; i < existing.Count; i++)
        {
            if ((candidate - existing[i]).sqrMagnitude < minSq)
                return true;
        }

        return false;
    }

    private static float DistancePointToSegmentSq(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f)
            return (p - a).sqrMagnitude;

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        Vector2 projection = a + ab * t;
        return (p - projection).sqrMagnitude;
    }

    private static void CreateTree(string name, Transform parent, Vector2 xz, System.Random rng, ForestPalette palette)
    {
        float scale = NextRange(rng, 0.85f, 1.38f);
        float yRot = NextRange(rng, 0f, 360f);

        GameObject treeRoot = new GameObject(name);
        treeRoot.transform.SetParent(parent, false);
        treeRoot.transform.localPosition = new Vector3(xz.x, GroundSurfaceY, xz.y);
        treeRoot.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        treeRoot.transform.localScale = Vector3.one * scale;
        treeRoot.isStatic = true;

        float trunkHeight = NextRange(rng, 4.4f, 6.4f);
        float trunkRadius = NextRange(rng, 0.42f, 0.62f);

        // Trunk keeps collider so player can't walk through trees
        GameObject trunk = CreatePrimitive(
            PrimitiveType.Cylinder,
            "Trunk",
            treeRoot.transform,
            new Vector3(0f, trunkHeight * 0.5f, 0f),
            new Vector3(trunkRadius, trunkHeight * 0.5f, trunkRadius),
            palette.TreeTrunk,
            keepCollider: true);
        trunk.isStatic = true;

        // 2 foliage crown layers (no colliders)
        Material foliageMat = rng.NextDouble() > 0.45 ? palette.TreeFoliageDark : palette.TreeFoliageMid;

        GameObject lowerCrown = CreatePrimitive(
            PrimitiveType.Sphere,
            "Crown_Lower",
            treeRoot.transform,
            new Vector3(0f, trunkHeight * 0.82f, 0f),
            new Vector3(3.1f, 2.7f, 3.1f),
            foliageMat,
            keepCollider: false);
        lowerCrown.isStatic = true;

        GameObject upperCrown = CreatePrimitive(
            PrimitiveType.Sphere,
            "Crown_Upper",
            treeRoot.transform,
            new Vector3(0f, trunkHeight * 0.82f + 1.8f, 0f),
            new Vector3(2.1f, 2.2f, 2.1f),
            foliageMat,
            keepCollider: false);
        upperCrown.isStatic = true;
    }

    private static void CreateRock(string name, Transform parent, Vector2 xz, System.Random rng, Material rockMat)
    {
        float sx = NextRange(rng, 0.9f, 2.3f);
        float sy = NextRange(rng, 0.55f, 1.35f);
        float sz = NextRange(rng, 0.9f, 2.1f);

        GameObject rock = CreatePrimitive(
            PrimitiveType.Sphere,
            name,
            parent,
            new Vector3(xz.x, GroundSurfaceY + sy * 0.32f, xz.y),
            new Vector3(sx, sy, sz),
            rockMat,
            keepCollider: true);

        rock.transform.localRotation = Quaternion.Euler(
            NextRange(rng, -15f, 15f),
            NextRange(rng, 0f, 360f),
            NextRange(rng, -15f, 15f));
        rock.isStatic = true;
    }

    private static float NextRange(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    #endregion

    #region Fuel Spawn Points, Prefab & ResourceSpawner

    private static FuelSpawnPoint CreateFuelSpawnPoint(
        string name,
        Transform parent,
        Vector3 localPos,
        float yRotation,
        string locationTag)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);

        FuelSpawnPoint spawnPoint = obj.AddComponent<FuelSpawnPoint>();
        SerializedObject so = new SerializedObject(spawnPoint);
        so.FindProperty("locationTag").stringValue = locationTag;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spawnPoint);

        Texture2D icon = EditorGUIUtility.IconContent("sv_label_5").image as Texture2D;
        if (icon != null)
            EditorGUIUtility.SetIconForObject(obj, icon);

        return spawnPoint;
    }

    private static FuelCanister EnsureFuelCanisterPrefab(ForestPalette palette)
    {
        FuelCanister existing = AssetDatabase.LoadAssetAtPath<FuelCanister>(FuelCanisterPrefabPath);
        if (existing != null)
            return existing;

        EnsureFolderExists(PrefabsFolder);

        // Build FuelCanister prefab with BoxCollider and FuelCanister script on the SAME root GameObject
        GameObject tempRoot = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tempRoot.name = "FuelCanister";
        tempRoot.transform.localScale = new Vector3(0.36f, 0.55f, 0.22f);

        Renderer bodyRenderer = tempRoot.GetComponent<Renderer>();
        if (bodyRenderer != null)
            bodyRenderer.sharedMaterial = palette.CanisterRed;

        // Decorative cap child without collider
        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = "Cap";
        cap.transform.SetParent(tempRoot.transform, false);
        cap.transform.localPosition = new Vector3(0.22f, 0.56f, 0f);
        cap.transform.localScale = new Vector3(0.24f, 0.1f, 0.36f);
        Collider capCollider = cap.GetComponent<Collider>();
        if (capCollider != null)
            Object.DestroyImmediate(capCollider);
        Renderer capRenderer = cap.GetComponent<Renderer>();
        if (capRenderer != null)
            capRenderer.sharedMaterial = palette.MetalDark;

        FuelCanister canister = tempRoot.AddComponent<FuelCanister>();
        SerializedObject so = new SerializedObject(canister);
        so.FindProperty("fuelAmount").floatValue = 40f;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, FuelCanisterPrefabPath);
        Object.DestroyImmediate(tempRoot);

        return savedPrefab != null ? savedPrefab.GetComponent<FuelCanister>() : null;
    }

    private static LootSpawnPoint CreateLootSpawnPoint(
        string name,
        Transform parent,
        Vector3 localPos,
        float yRotation,
        LootRarity rarity,
        string locationTag)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);

        LootSpawnPoint spawnPoint = obj.AddComponent<LootSpawnPoint>();
        SerializedObject so = new SerializedObject(spawnPoint);
        so.FindProperty("spawnRarity").enumValueIndex = (int)rarity;
        so.FindProperty("locationTag").stringValue = locationTag;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spawnPoint);

        string iconName = rarity == LootRarity.Rare ? "sv_label_4" : "sv_label_1";
        Texture2D icon = EditorGUIUtility.IconContent(iconName).image as Texture2D;
        if (icon != null)
            EditorGUIUtility.SetIconForObject(obj, icon);

        return spawnPoint;
    }

    private static LootItem[] EnsureCommonLootPrefabs()
    {
        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);

        return new[]
        {
            EnsureLootPrefab(
                "Loot_ScrapMetal",
                "Металобрухт",
                50,
                LootRarity.Common,
                PrimitiveType.Cube,
                new Vector3(0.36f, 0.24f, 0.36f),
                new Color(0.55f, 0.60f, 0.64f)),
            EnsureLootPrefab(
                "Loot_OldTools",
                "Старі інструменти",
                85,
                LootRarity.Common,
                PrimitiveType.Cube,
                new Vector3(0.45f, 0.20f, 0.26f),
                new Color(0.84f, 0.45f, 0.16f)),
            EnsureLootPrefab(
                "Loot_CopperCoil",
                "Мідна котушка",
                120,
                LootRarity.Common,
                PrimitiveType.Cylinder,
                new Vector3(0.32f, 0.22f, 0.32f),
                new Color(0.78f, 0.42f, 0.22f))
        };
    }

    private static LootItem[] EnsureRareLootPrefabs()
    {
        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);

        return new[]
        {
            EnsureLootPrefab(
                "Loot_SwampArtifact",
                "Болотний артефакт",
                220,
                LootRarity.Rare,
                PrimitiveType.Sphere,
                new Vector3(0.34f, 0.34f, 0.34f),
                new Color(0.16f, 0.92f, 0.56f),
                emissionColor: new Color(0.12f, 0.85f, 0.48f)),
            EnsureLootPrefab(
                "Loot_MilitaryCase",
                "Військовий кейс",
                300,
                LootRarity.Rare,
                PrimitiveType.Cube,
                new Vector3(0.48f, 0.22f, 0.34f),
                new Color(0.18f, 0.68f, 0.95f),
                emissionColor: new Color(0.08f, 0.35f, 0.55f)),
            EnsureLootPrefab(
                "Loot_GoldBar",
                "Золотий злиток",
                420,
                LootRarity.Rare,
                PrimitiveType.Cube,
                new Vector3(0.38f, 0.18f, 0.22f),
                new Color(1.0f, 0.82f, 0.18f),
                emissionColor: new Color(0.75f, 0.55f, 0.08f))
        };
    }

    private static LootItem EnsureLootPrefab(
        string prefabName,
        string displayName,
        int value,
        LootRarity rarity,
        PrimitiveType primitiveType,
        Vector3 scale,
        Color color,
        Color? emissionColor = null)
    {
        string prefabPath = $"{LootPrefabsFolder}/{prefabName}.prefab";
        LootItem existing = AssetDatabase.LoadAssetAtPath<LootItem>(prefabPath);
        if (existing != null)
            return existing;

        Material mat = GetOrCreateMaterial($"Mat_{prefabName}", color, emissionColor, smoothness: 0.45f, metallic: rarity == LootRarity.Rare ? 0.5f : 0.25f);

        // Collider and LootItem MUST be on the same root GameObject for PlayerInteraction Raycast
        GameObject tempObj = GameObject.CreatePrimitive(primitiveType);
        tempObj.name = prefabName;
        tempObj.transform.localScale = scale;

        Renderer rend = tempObj.GetComponent<Renderer>();
        if (rend != null)
            rend.sharedMaterial = mat;

        LootItem lootComp = tempObj.AddComponent<LootItem>();
        SerializedObject so = new SerializedObject(lootComp);
        so.FindProperty("itemName").stringValue = displayName;
        so.FindProperty("value").intValue = value;
        so.FindProperty("rarity").enumValueIndex = (int)rarity;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempObj, prefabPath);
        Object.DestroyImmediate(tempObj);
        AssetDatabase.SaveAssets();

        return savedPrefab != null ? savedPrefab.GetComponent<LootItem>() : null;
    }

    private static void BuildResourceSpawner(
        Transform parent,
        FuelCanister canisterPrefab,
        List<FuelSpawnPoint> allFuelSpawns,
        LootItem[] commonLootPrefabs,
        LootItem[] rareLootPrefabs,
        List<LootSpawnPoint> allLootSpawns)
    {
        GameObject spawnerObj = new GameObject("ResourceSpawner");
        spawnerObj.transform.SetParent(parent, false);

        ResourceSpawner spawner = spawnerObj.AddComponent<ResourceSpawner>();
        SerializedObject so = new SerializedObject(spawner);
        so.FindProperty("fuelCanisterPrefab").objectReferenceValue = canisterPrefab;
        so.FindProperty("minCanistersToSpawn").intValue = 6;
        so.FindProperty("maxCanistersToSpawn").intValue = 8;
        so.FindProperty("spawnVerticalOffset").floatValue = 0.275f;
        so.FindProperty("spawnOnStart").boolValue = true;

        SerializedProperty fuelPointsProp = so.FindProperty("fuelSpawnPoints");
        fuelPointsProp.arraySize = allFuelSpawns.Count;
        for (int i = 0; i < allFuelSpawns.Count; i++)
            fuelPointsProp.GetArrayElementAtIndex(i).objectReferenceValue = allFuelSpawns[i];

        DayNightCycle existingCycle = Object.FindFirstObjectByType<DayNightCycle>();
        if (existingCycle != null)
            so.FindProperty("dayNightCycle").objectReferenceValue = existingCycle;

        SerializedProperty commonProp = so.FindProperty("commonLootPrefabs");
        commonProp.arraySize = commonLootPrefabs.Length;
        for (int i = 0; i < commonLootPrefabs.Length; i++)
            commonProp.GetArrayElementAtIndex(i).objectReferenceValue = commonLootPrefabs[i];

        SerializedProperty rareProp = so.FindProperty("rareLootPrefabs");
        rareProp.arraySize = rareLootPrefabs.Length;
        for (int i = 0; i < rareLootPrefabs.Length; i++)
            rareProp.GetArrayElementAtIndex(i).objectReferenceValue = rareLootPrefabs[i];

        SerializedProperty lootPointsProp = so.FindProperty("lootSpawnPoints");
        lootPointsProp.arraySize = allLootSpawns.Count;
        for (int i = 0; i < allLootSpawns.Count; i++)
            lootPointsProp.GetArrayElementAtIndex(i).objectReferenceValue = allLootSpawns[i];

        so.FindProperty("lootVerticalOffset").floatValue = 0.2f;
        so.FindProperty("morningRespawnChance").floatValue = 0.9f;

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spawner);
    }

    #endregion

    #region Helpers & Materials

    private static Transform CreateEmpty(string name, Transform parent)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        return obj.transform;
    }

    private static GameObject CreateStaticCube(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material)
    {
        GameObject cube = CreatePrimitive(PrimitiveType.Cube, name, parent, localPos, localScale, material, keepCollider: true);
        cube.isStatic = true;
        return cube;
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

    private static ForestPalette LoadOrCreatePalette()
    {
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);

        // Reuse Mat_FuelCanister from BasePrototype if it exists, otherwise create one in ForestPrototype
        Material canisterMat = AssetDatabase.LoadAssetAtPath<Material>($"{BaseMaterialsFolder}/Mat_FuelCanister.mat");
        if (canisterMat == null)
            canisterMat = GetOrCreateMaterial("Mat_FuelCanister", new Color(0.82f, 0.16f, 0.14f));

        ForestPalette palette = new ForestPalette
        {
            ForestGround = GetOrCreateMaterial("Mat_ForestGround", new Color(0.17f, 0.24f, 0.14f), smoothness: 0.1f),
            TrailDirt = GetOrCreateMaterial("Mat_TrailDirt", new Color(0.42f, 0.34f, 0.24f), smoothness: 0.08f),
            TreeTrunk = GetOrCreateMaterial("Mat_TreeTrunk", new Color(0.28f, 0.19f, 0.12f), smoothness: 0.1f),
            TreeFoliageDark = GetOrCreateMaterial("Mat_TreeFoliageDark", new Color(0.10f, 0.24f, 0.12f), smoothness: 0.12f),
            TreeFoliageMid = GetOrCreateMaterial("Mat_TreeFoliageMid", new Color(0.15f, 0.31f, 0.16f), smoothness: 0.12f),
            Rock = GetOrCreateMaterial("Mat_Rock", new Color(0.38f, 0.39f, 0.40f), smoothness: 0.15f),
            WoodOld = GetOrCreateMaterial("Mat_WoodOld", new Color(0.42f, 0.31f, 0.20f), smoothness: 0.12f),
            WoodPlanks = GetOrCreateMaterial("Mat_WoodPlanks", new Color(0.58f, 0.44f, 0.27f), smoothness: 0.15f),
            RoofRust = GetOrCreateMaterial("Mat_RoofRust", new Color(0.27f, 0.22f, 0.20f), smoothness: 0.25f, metallic: 0.35f),
            Concrete = GetOrCreateMaterial("Mat_Concrete", new Color(0.50f, 0.51f, 0.50f), smoothness: 0.12f),
            ConcreteDark = GetOrCreateMaterial("Mat_ConcreteDark", new Color(0.30f, 0.32f, 0.33f), smoothness: 0.15f),
            MetalDark = GetOrCreateMaterial("Mat_MetalDark", new Color(0.19f, 0.20f, 0.22f), smoothness: 0.35f, metallic: 0.55f),
            SwampMud = GetOrCreateMaterial("Mat_SwampMud", new Color(0.13f, 0.18f, 0.11f), smoothness: 0.78f),
            SwampBank = GetOrCreateMaterial("Mat_SwampBank", new Color(0.20f, 0.24f, 0.14f), smoothness: 0.12f),
            BeaconLight = GetOrCreateMaterial("Mat_BeaconLight", new Color(1.0f, 0.85f, 0.45f), emissionColor: new Color(2.2f, 1.6f, 0.7f)),
            BunkerEmergency = GetOrCreateMaterial("Mat_BunkerEmergency", new Color(0.95f, 0.22f, 0.15f), emissionColor: new Color(1.6f, 0.25f, 0.15f)),
            LootCrate = GetOrCreateMaterial("Mat_LootCrate", new Color(0.46f, 0.48f, 0.22f), smoothness: 0.2f),
            CanisterRed = canisterMat
        };

        AssetDatabase.SaveAssets();
        return palette;
    }

    private static Material GetOrCreateMaterial(
        string materialName,
        Color baseColor,
        Color? emissionColor = null,
        float smoothness = 0.2f,
        float metallic = 0f)
    {
        string assetPath = $"{MaterialsFolder}/{materialName}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (existing != null)
            return existing;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        Material mat = new Material(shader)
        {
            name = materialName
        };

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

        AssetDatabase.CreateAsset(mat, assetPath);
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

    #endregion
}
