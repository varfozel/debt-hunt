using System.Collections.Generic;
using Mirror;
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
    private const string BerryBushPrefabPath = "Assets/Prefabs/BerryBush.prefab";
    private const string ForestMushroomPrefabPath = "Assets/Prefabs/Loot/ForestMushroom.prefab";
    private const string SwampMushroomPrefabPath = "Assets/Prefabs/Loot/SwampMushroom.prefab";
    private const string BerryClusterPrefabPath = "Assets/Prefabs/Loot/BerryCluster.prefab";

    private const float MapSize = 320f;
    private const float HalfMapSize = MapSize * 0.5f; // 160m
    private const float GroundSurfaceY = -0.02f;
    private const float GroundThickness = 0.5f;
    private const float BaseExclusionRadius = 22f;

    private const int TargetTreeCount = 300;
    private const int TargetRockCount = 75;
    private const int TargetBerryBushCount = 30;
    private const int TargetForestMushroomCount = 26;
    private const int TargetSwampMushroomCount = 10;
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
        public Material BirchBark;
        public Material TreeFoliageDark;
        public Material TreeFoliageMid;
        public Material BirchFoliageWarm;
        public Material BirchFoliageOlive;
        public Material FernGreen;
        public Material Rock;
        public Material MossyRock;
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
        public Material WindowAmberLit;
        public Material WindowAmberDim;
        public Material WindowUnlit;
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
        EnsureNaturalResourcePrefabs(
            out LootItem forestMushroomPrefab,
            out LootItem swampMushroomPrefab,
            out LootItem berryClusterPrefab,
            out BerryBush berryBushPrefab);

        RemoveExistingForestRoot();

        GameObject root = new GameObject(RootObjectName);
        Undo.RegisterCreatedObjectUndo(root, "Create Forest Prototype Root");

        List<FuelSpawnPoint> allFuelSpawns = new List<FuelSpawnPoint>();
        List<LootSpawnPoint> allLootSpawns = new List<LootSpawnPoint>();
        List<MushroomSpawnPoint> allMushroomSpawns = new List<MushroomSpawnPoint>();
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

        BuildTreesAndRocks(
            root.transform,
            palette,
            trailSegments,
            locationExclusions,
            out List<Vector2> placedTrees,
            out List<Vector2> placedRocks,
            out Transform envRoot);

        int fernsCreated;
        int debrisCreated;
        BuildFernsAndDebris(
            envRoot,
            palette,
            trailSegments,
            locationExclusions,
            placedTrees,
            placedRocks,
            out fernsCreated,
            out debrisCreated);

        int berryBushesCreated = BuildBerryBushes(
            envRoot,
            berryBushPrefab,
            trailSegments,
            locationExclusions,
            placedTrees,
            placedRocks,
            out List<Vector2> placedBushes);

        BuildMushroomSpawnPoints(
            envRoot,
            trailSegments,
            locationExclusions,
            placedTrees,
            placedRocks,
            placedBushes,
            allMushroomSpawns);

        BuildResourceSpawner(
            root.transform,
            canisterPrefab,
            allFuelSpawns,
            commonLootPrefabs,
            rareLootPrefabs,
            allLootSpawns,
            forestMushroomPrefab,
            swampMushroomPrefab,
            berryClusterPrefab,
            allMushroomSpawns);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log(
            $"[ForestPrototypeBuilder] Побудовано Dark Stylized ліс 320×320 м у '{RootObjectName}': " +
            $"5 локацій із двосхилими дахами та бурштиновими вікнами, {allFuelSpawns.Count} FuelSpawnPoint, " +
            $"{allLootSpawns.Count} LootSpawnPoint, {berryBushesCreated} BerryBush, {allMushroomSpawns.Count} MushroomSpawnPoint, " +
            $"{placedTrees.Count} дерев (берези + ялини), {placedRocks.Count} мохових каменів, {fernsCreated} папоротей, {debrisCreated} уламків.",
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
        BuildSimpleBuilding("ForemanShack", root, new Vector3(4.5f, 0f, 9.5f), 180f, 4.6f, 3.2f, 4.0f, 1.6f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, palette, addInteriorCover: false, addChimneyAndWindows: true);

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

        // 3 Houses with open doorways, gabled roofs, stone chimneys & warm amber windows
        BuildSimpleBuilding("House_01", root, new Vector3(-11f, 0f, 8f), 145f, 7.2f, 3.4f, 6.0f, 1.8f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, palette, addInteriorCover: true, addChimneyAndWindows: true);
        BuildSimpleBuilding("House_02", root, new Vector3(11f, 0f, 9f), -145f, 6.8f, 3.4f, 5.8f, 1.8f, palette.Concrete, palette.RoofRust, palette.WoodPlanks, palette, addInteriorCover: true, addChimneyAndWindows: true);
        BuildSimpleBuilding("House_03", root, new Vector3(-10f, 0f, -9f), 35f, 7.0f, 3.4f, 6.0f, 1.8f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, palette, addInteriorCover: true, addChimneyAndWindows: true);

        // Garage / Barn with wider entrance
        BuildSimpleBuilding("Garage_Shed", root, new Vector3(11f, 0f, -8.5f), -35f, 8.6f, 3.9f, 6.6f, 3.4f, palette.Concrete, palette.RoofRust, palette.MetalDark, palette, addInteriorCover: true, addChimneyAndWindows: false);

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
        ForestPalette palette,
        bool addInteriorCover,
        bool addChimneyAndWindows)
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

        // Sloped Gabled Roof with overhanging eaves
        Transform roofGroup = CreateEmpty("GabledRoof", building);
        float roofDepth = depth + 1.3f; // overhanging eaves front & back
        float slopeWidth = halfW * 1.24f + 0.55f;
        float roofPitchDeg = 24f;
        float peakRise = Mathf.Tan(roofPitchDeg * Mathf.Deg2Rad) * halfW;

        GameObject leftSlope = CreatePrimitive(PrimitiveType.Cube, "RoofSlope_Left", roofGroup,
            new Vector3(-halfW * 0.55f, height + peakRise * 0.48f, 0f),
            new Vector3(slopeWidth, 0.22f, roofDepth), roofMat, keepCollider: true);
        leftSlope.transform.localRotation = Quaternion.Euler(0f, 0f, roofPitchDeg);
        leftSlope.isStatic = true;

        GameObject rightSlope = CreatePrimitive(PrimitiveType.Cube, "RoofSlope_Right", roofGroup,
            new Vector3(halfW * 0.55f, height + peakRise * 0.48f, 0f),
            new Vector3(slopeWidth, 0.22f, roofDepth), roofMat, keepCollider: true);
        rightSlope.transform.localRotation = Quaternion.Euler(0f, 0f, -roofPitchDeg);
        rightSlope.isStatic = true;

        CreatePrimitive(PrimitiveType.Cube, "RoofRidge", roofGroup,
            new Vector3(0f, height + peakRise + 0.08f, 0f),
            new Vector3(0.26f, 0.24f, roofDepth + 0.1f), palette.MetalDark, keepCollider: false).isStatic = true;

        // Stepped triangular gable end fillers (Front +Z and Back -Z)
        for (int step = 0; step < 3; step++)
        {
            float frac = (step + 0.5f) / 3f;
            float stepW = Mathf.Max(0.8f, width * (1f - frac * 0.85f));
            float stepH = peakRise / 3f + 0.06f;
            float stepY = height + frac * peakRise;
            CreatePrimitive(PrimitiveType.Cube, $"Gable_Front_{step}", roofGroup, new Vector3(0f, stepY, halfD), new Vector3(stepW, stepH, wallThick), wallMat, false).isStatic = true;
            CreatePrimitive(PrimitiveType.Cube, $"Gable_Back_{step}", roofGroup, new Vector3(0f, stepY, -halfD), new Vector3(stepW, stepH, wallThick), wallMat, false).isStatic = true;
        }

        // Doorway overhang eave
        GameObject awning = CreatePrimitive(PrimitiveType.Cube, "DoorAwning", roofGroup,
            new Vector3(0f, doorHeight + 0.35f, halfD + 0.55f),
            new Vector3(doorWidth + 0.9f, 0.14f, 1.2f), roofMat, keepCollider: false);
        awning.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
        awning.isStatic = true;

        if (addChimneyAndWindows)
        {
            // Stone Chimney rising through roof slope
            Transform chimney = CreateEmpty("StoneChimney", building);
            float chX = halfW * 0.55f;
            float chZ = -halfD * 0.55f;
            CreatePrimitive(PrimitiveType.Cube, "Chimney_Shaft", chimney, new Vector3(chX, height + peakRise * 0.65f, chZ), new Vector3(0.85f, 2.2f, 0.85f), palette.MossyRock, false).isStatic = true;
            CreatePrimitive(PrimitiveType.Cube, "Chimney_Cap", chimney, new Vector3(chX, height + peakRise * 0.65f + 1.15f, chZ), new Vector3(1.04f, 0.16f, 1.04f), palette.MetalDark, false).isStatic = true;

            // Small framed windows with warm amber emission (#FF9B3D) reacting to BaseGenerator
            Transform windowsRoot = CreateEmpty("AmberWindows", building);
            CreateForestAmberWindow("Window_Left", windowsRoot, new Vector3(-halfW - 0.14f, 1.85f, 0.2f), 90f, palette, addPointLight: true);
            CreateForestAmberWindow("Window_Right", windowsRoot, new Vector3(halfW + 0.14f, 1.85f, 0.2f), -90f, palette, addPointLight: false);
            if (sideWidth >= 1.6f)
            {
                CreateForestAmberWindow("Window_Front_L", windowsRoot, new Vector3(-sideOffsetX, 1.85f, halfD + 0.14f), 180f, palette, addPointLight: false);
                CreateForestAmberWindow("Window_Front_R", windowsRoot, new Vector3(sideOffsetX, 1.85f, halfD + 0.14f), 180f, palette, addPointLight: false);
            }
        }

        if (addInteriorCover)
        {
            // Interior divider / table / crates for hiding from enemies
            CreateStaticCube("Interior_CoverWall", building, new Vector3(-halfW * 0.35f, 1.05f, -halfD * 0.1f), new Vector3(width * 0.42f, 2.1f, 0.22f), wallMat);
            CreateStaticCube("Interior_Table", building, new Vector3(halfW * 0.42f, 0.45f, -halfD * 0.55f), new Vector3(1.6f, 0.9f, 0.9f), propMat);
            CreateStaticCube("Interior_Crate", building, new Vector3(-halfW * 0.65f, 0.45f, -halfD * 0.62f), new Vector3(0.9f, 0.9f, 0.9f), propMat);
        }
    }

    private static void CreateForestAmberWindow(
        string name,
        Transform parent,
        Vector3 localPos,
        float yRot,
        ForestPalette palette,
        bool addPointLight)
    {
        Transform winRoot = CreateEmpty(name, parent);
        winRoot.localPosition = localPos;
        winRoot.localRotation = Quaternion.Euler(0f, yRot, 0f);

        CreatePrimitive(PrimitiveType.Cube, "Frame_Top", winRoot, new Vector3(0f, 0.42f, 0f), new Vector3(0.96f, 0.08f, 0.12f), palette.MetalDark, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Frame_Bottom", winRoot, new Vector3(0f, -0.42f, 0f), new Vector3(1.04f, 0.10f, 0.16f), palette.MetalDark, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Frame_Left", winRoot, new Vector3(-0.44f, 0f, 0f), new Vector3(0.08f, 0.78f, 0.12f), palette.MetalDark, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Frame_Right", winRoot, new Vector3(0.44f, 0f, 0f), new Vector3(0.08f, 0.78f, 0.12f), palette.MetalDark, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Mullion_V", winRoot, new Vector3(0f, 0f, -0.02f), new Vector3(0.05f, 0.76f, 0.05f), palette.MetalDark, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Mullion_H", winRoot, new Vector3(0f, 0f, -0.02f), new Vector3(0.84f, 0.05f, 0.05f), palette.MetalDark, false).isStatic = true;

        GameObject glass = CreatePrimitive(PrimitiveType.Cube, "GlassPane", winRoot, new Vector3(0f, 0f, 0.01f), new Vector3(0.82f, 0.76f, 0.04f), palette.WindowAmberDim, false);
        PoweredWindow pw = glass.AddComponent<PoweredWindow>();

        Light glow = null;
        if (addPointLight)
        {
            GameObject lightObj = new GameObject("WindowAmberGlow");
            lightObj.transform.SetParent(winRoot, false);
            lightObj.transform.localPosition = new Vector3(0f, 0f, -0.55f);
            glow = lightObj.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 8.5f;
            glow.intensity = 2.6f;
            glow.color = new Color(1.0f, 0.608f, 0.239f); // #FF9B3D
            glow.shadows = LightShadows.None;
        }

        SerializedObject so = new SerializedObject(pw);
        so.FindProperty("targetRenderer").objectReferenceValue = glass.GetComponent<Renderer>();
        so.FindProperty("litMaterial").objectReferenceValue = palette.WindowAmberLit;
        so.FindProperty("dimEmberMaterial").objectReferenceValue = palette.WindowAmberDim;
        so.FindProperty("unlitMaterial").objectReferenceValue = palette.WindowUnlit;
        so.FindProperty("optionalWindowLight").objectReferenceValue = glow;
        so.FindProperty("keepDimEmberWhenUnpowered").boolValue = true; // Dim eerie ember glow until generator powers full #FF9B3D brightness
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pw);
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

        // Ranger Cabin beside Watchtower (gabled roof, stone chimney & warm amber windows)
        BuildSimpleBuilding("RangerCabin", root, new Vector3(6.2f, 0f, -2.5f), 180f, 7.0f, 3.4f, 5.6f, 1.8f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, palette, addInteriorCover: true, addChimneyAndWindows: true);

        // Landmark Beacon / Spotlight on Cabin & Watchtower (#FF9B3D warm amber)
        Color warmAmber = new Color(1.0f, 0.608f, 0.239f);
        Transform beacon = CreateEmpty("RangerBeacon", root);
        beacon.localPosition = new Vector3(6.2f, 4.35f, -5.0f);
        CreateStaticCube("Beacon_Pole", beacon, new Vector3(0f, 0.8f, 0f), new Vector3(0.16f, 1.6f, 0.16f), palette.MetalDark);
        CreatePrimitive(PrimitiveType.Cube, "Beacon_LampHead", beacon, new Vector3(0f, 1.7f, -0.15f), new Vector3(0.55f, 0.35f, 0.35f), palette.BeaconLight, keepCollider: false).isStatic = true;

        GameObject spotObj = new GameObject("Ranger_Spotlight");
        spotObj.transform.SetParent(beacon, false);
        spotObj.transform.localPosition = new Vector3(0f, 1.65f, -0.4f);
        spotObj.transform.localRotation = Quaternion.Euler(22f, 160f, 0f);
        Light spotLight = spotObj.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 60f;
        spotLight.spotAngle = 56f;
        spotLight.intensity = 26f;
        spotLight.color = warmAmber;

        GameObject pointObj = new GameObject("Ranger_BeaconGlow");
        pointObj.transform.SetParent(beacon, false);
        pointObj.transform.localPosition = new Vector3(0f, 1.8f, -0.3f);
        Light beaconPoint = pointObj.AddComponent<Light>();
        beaconPoint.type = LightType.Point;
        beaconPoint.range = 32f;
        beaconPoint.intensity = 9f;
        beaconPoint.color = warmAmber;

        // Tower top landmark lamp (#FF9B3D warm amber beacon visible through dark-blue fog)
        CreatePrimitive(PrimitiveType.Sphere, "Tower_BeaconBulb", tower, new Vector3(0f, deckY + 3.6f, 0f), new Vector3(0.48f, 0.48f, 0.48f), palette.BeaconLight, keepCollider: false).isStatic = true;
        GameObject towerGlow = new GameObject("Tower_BeaconLight");
        towerGlow.transform.SetParent(tower, false);
        towerGlow.transform.localPosition = new Vector3(0f, deckY + 3.9f, 0f);
        Light towerLight = towerGlow.AddComponent<Light>();
        towerLight.type = LightType.Point;
        towerLight.range = 30f;
        towerLight.intensity = 8.5f;
        towerLight.color = warmAmber;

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
        out List<Vector2> placedTrees,
        out List<Vector2> placedRocks,
        out Transform envRoot)
    {
        envRoot = CreateEmpty("Environment", parent);
        Transform treesRoot = CreateEmpty("Trees", envRoot);
        Transform rocksRoot = CreateEmpty("Rocks", envRoot);

        System.Random rng = new System.Random(133742);
        placedTrees = new List<Vector2>(TargetTreeCount);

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
            bool nearTrail = IsNearAnyTrail(candidate, trails, 16f);
            bool isBirch = nearTrail ? (rng.NextDouble() < 0.62) : (rng.NextDouble() < 0.34);
            CreateTree(isBirch ? $"Birch_{placedTrees.Count:000}" : $"Spruce_{placedTrees.Count:000}", treesRoot, candidate, rng, palette, isBirch);
        }

        placedRocks = new List<Vector2>(TargetRockCount);
        int maxRockAttempts = TargetRockCount * 16;

        // First ~40% mossy rock clusters beside trails & approaches to locations
        int trailRockTarget = Mathf.RoundToInt(TargetRockCount * 0.42f);
        for (int attempt = 0; attempt < trailRockTarget * 22 && placedRocks.Count < trailRockTarget && trails.Count > 0; attempt++)
        {
            TrailSegment seg = trails[rng.Next(trails.Count)];
            float t = NextRange(rng, 0.08f, 0.92f);
            Vector2 along = Vector2.Lerp(seg.A, seg.B, t);
            Vector2 dir = (seg.B - seg.A).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = seg.HalfWidth + NextRange(rng, 1.8f, 4.6f);
            Vector2 candidate = along + perp * (side * offset);

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, BaseExclusionRadius, 1.5f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) || IsTooCloseToExisting(candidate, placedRocks, 4.2f))
                continue;

            placedRocks.Add(candidate);
            CreateRockCluster($"MossyRockCluster_{placedRocks.Count:00}", rocksRoot, candidate, rng, palette.MossyRock);
        }

        // Remaining mossy rock clusters scattered across forest floor
        for (int attempt = 0; attempt < maxRockAttempts && placedRocks.Count < TargetRockCount; attempt++)
        {
            float x = NextRange(rng, -spawnLimit, spawnLimit);
            float z = NextRange(rng, -spawnLimit, spawnLimit);
            Vector2 candidate = new Vector2(x, z);

            if (!IsValidPlacement(candidate, BaseExclusionRadius, 1.6f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) || IsTooCloseToExisting(candidate, placedRocks, 3.8f))
                continue;

            placedRocks.Add(candidate);
            CreateRockCluster($"MossyRockCluster_{placedRocks.Count:00}", rocksRoot, candidate, rng, palette.MossyRock);
        }
    }

    private static void BuildFernsAndDebris(
        Transform envRoot,
        ForestPalette palette,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions,
        List<Vector2> placedTrees,
        List<Vector2> placedRocks,
        out int fernsCreated,
        out int debrisCreated)
    {
        Transform fernsRoot = CreateEmpty("Ferns", envRoot);
        Transform debrisRoot = CreateEmpty("ForestDebris", envRoot);
        System.Random rng = new System.Random(515253);
        const float spawnLimit = HalfMapSize - 8f;

        // 1. Low fern bushes (non-colliding so NavMeshAgent paths remain 100% unobstructed)
        const int targetFerns = 95;
        List<Vector2> placedFerns = new List<Vector2>(targetFerns);

        // ~55% near trails & mossy rocks
        int trailFernTarget = 52;
        for (int attempt = 0; attempt < trailFernTarget * 24 && placedFerns.Count < trailFernTarget && trails.Count > 0; attempt++)
        {
            TrailSegment seg = trails[rng.Next(trails.Count)];
            float t = NextRange(rng, 0.05f, 0.95f);
            Vector2 along = Vector2.Lerp(seg.A, seg.B, t);
            Vector2 dir = (seg.B - seg.A).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = seg.HalfWidth + NextRange(rng, 0.9f, 5.2f);
            Vector2 candidate = along + perp * (side * offset);

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, BaseExclusionRadius - 2f, 0.6f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedFerns, 3.0f))
                continue;

            placedFerns.Add(candidate);
            CreateFernBush($"Fern_{placedFerns.Count:000}", fernsRoot, candidate, rng, palette.FernGreen);
        }

        // Remaining ferns near trees & forest floor
        for (int attempt = 0; attempt < targetFerns * 18 && placedFerns.Count < targetFerns; attempt++)
        {
            Vector2 candidate;
            if (placedTrees.Count > 0 && rng.NextDouble() < 0.65)
            {
                Vector2 tree = placedTrees[rng.Next(placedTrees.Count)];
                float ang = NextRange(rng, 0f, Mathf.PI * 2f);
                candidate = tree + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * NextRange(rng, 1.0f, 3.0f);
            }
            else
            {
                candidate = new Vector2(NextRange(rng, -spawnLimit, spawnLimit), NextRange(rng, -spawnLimit, spawnLimit));
            }

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, BaseExclusionRadius, 0.8f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedFerns, 3.2f))
                continue;

            placedFerns.Add(candidate);
            CreateFernBush($"Fern_{placedFerns.Count:000}", fernsRoot, candidate, rng, palette.FernGreen);
        }

        fernsCreated = placedFerns.Count;

        // 2. Atmospheric debris: tilted wooden fences & old wooden carts along trails & location approaches
        // Strictly kept outside trail width (+2.2m padding) and location building exclusions so NavMeshAgent is never blocked.
        const int targetDebris = 24;
        List<Vector2> placedDebris = new List<Vector2>(targetDebris);

        for (int attempt = 0; attempt < targetDebris * 35 && placedDebris.Count < targetDebris && trails.Count > 0; attempt++)
        {
            TrailSegment seg = trails[rng.Next(trails.Count)];
            float t = NextRange(rng, 0.12f, 0.88f);
            Vector2 along = Vector2.Lerp(seg.A, seg.B, t);
            Vector2 dir = (seg.B - seg.A).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = seg.HalfWidth + NextRange(rng, 2.4f, 5.2f);
            Vector2 candidate = along + perp * (side * offset);

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, BaseExclusionRadius + 2f, 2.2f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedTrees, 2.8f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.8f) ||
                IsTooCloseToExisting(candidate, placedDebris, 11.0f))
                continue;

            placedDebris.Add(candidate);
            float alignYaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + NextRange(rng, -22f, 22f);

            if (placedDebris.Count % 3 == 0)
                CreateOldWoodenCart($"OldCart_{placedDebris.Count:00}", debrisRoot, candidate, alignYaw, rng, palette);
            else
                CreateTiltedWoodenFence($"TiltedFence_{placedDebris.Count:00}", debrisRoot, candidate, alignYaw, rng, palette);
        }

        debrisCreated = placedDebris.Count;
    }

    private static bool IsNearAnyTrail(Vector2 point, List<TrailSegment> trails, float maxDistance)
    {
        float maxSq = maxDistance * maxDistance;
        for (int i = 0; i < trails.Count; i++)
        {
            if (DistancePointToSegmentSq(point, trails[i].A, trails[i].B) <= maxSq)
                return true;
        }
        return false;
    }

    private static void CreateFernBush(string name, Transform parent, Vector2 xz, System.Random rng, Material fernMat)
    {
        Transform fernRoot = CreateEmpty(name, parent);
        fernRoot.localPosition = new Vector3(xz.x, GroundSurfaceY, xz.y);
        fernRoot.localRotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
        float scale = NextRange(rng, 0.75f, 1.35f);
        fernRoot.localScale = Vector3.one * scale;

        int fronds = 6;
        for (int i = 0; i < fronds; i++)
        {
            float yaw = i * (360f / fronds) + NextRange(rng, -15f, 15f);
            GameObject blade = CreatePrimitive(
                PrimitiveType.Cube,
                $"Frond_{i + 1}",
                fernRoot,
                Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.22f, 0.36f),
                new Vector3(0.24f, 0.03f, 0.82f),
                fernMat,
                keepCollider: false);
            blade.transform.localRotation = Quaternion.Euler(NextRange(rng, 22f, 36f), yaw, NextRange(rng, -8f, 8f));
            blade.isStatic = true;
        }
    }

    private static void CreateTiltedWoodenFence(string name, Transform parent, Vector2 xz, float yRot, System.Random rng, ForestPalette palette)
    {
        Transform fenceRoot = CreateEmpty(name, parent);
        fenceRoot.localPosition = new Vector3(xz.x, GroundSurfaceY, xz.y);
        fenceRoot.localRotation = Quaternion.Euler(NextRange(rng, -4f, 4f), yRot, NextRange(rng, -14f, 14f));

        // 2 posts + 2 sagging rails (compact low collider kept off trails so NavMeshAgent easily paths around)
        CreateStaticCube("Post_A", fenceRoot, new Vector3(0f, 0.55f, -1.2f), new Vector3(0.16f, 1.15f, 0.16f), palette.WoodOld);
        CreateStaticCube("Post_B", fenceRoot, new Vector3(0f, 0.50f, 1.2f), new Vector3(0.16f, 1.05f, 0.16f), palette.WoodOld);

        GameObject topRail = CreatePrimitive(PrimitiveType.Cube, "Rail_Top", fenceRoot, new Vector3(0f, 0.86f, 0f), new Vector3(0.10f, 0.12f, 2.75f), palette.WoodPlanks, keepCollider: false);
        topRail.transform.localRotation = Quaternion.Euler(NextRange(rng, -6f, 6f), 0f, 0f);
        topRail.isStatic = true;

        GameObject botRail = CreatePrimitive(PrimitiveType.Cube, "Rail_Bottom", fenceRoot, new Vector3(0f, 0.44f, 0f), new Vector3(0.10f, 0.12f, 2.65f), palette.WoodOld, keepCollider: false);
        botRail.transform.localRotation = Quaternion.Euler(NextRange(rng, -5f, 5f), 0f, 0f);
        botRail.isStatic = true;
    }

    private static void CreateOldWoodenCart(string name, Transform parent, Vector2 xz, float yRot, System.Random rng, ForestPalette palette)
    {
        Transform cartRoot = CreateEmpty(name, parent);
        cartRoot.localPosition = new Vector3(xz.x, GroundSurfaceY, xz.y);
        cartRoot.localRotation = Quaternion.Euler(NextRange(rng, -6f, 6f), yRot, NextRange(rng, -10f, 10f));

        // Main cart bed (single box collider)
        CreateStaticCube("Cart_Bed", cartRoot, new Vector3(0f, 0.52f, 0f), new Vector3(1.25f, 0.18f, 2.1f), palette.WoodOld);
        CreatePrimitive(PrimitiveType.Cube, "Cart_SideL", cartRoot, new Vector3(-0.60f, 0.82f, 0f), new Vector3(0.08f, 0.46f, 2.08f), palette.WoodPlanks, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Cart_SideR", cartRoot, new Vector3(0.60f, 0.82f, 0f), new Vector3(0.08f, 0.46f, 2.08f), palette.WoodPlanks, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Cart_Front", cartRoot, new Vector3(0f, 0.82f, 1.02f), new Vector3(1.24f, 0.46f, 0.08f), palette.WoodPlanks, false).isStatic = true;

        // Pull shafts resting on the ground
        CreatePrimitive(PrimitiveType.Cube, "Shaft_L", cartRoot, new Vector3(-0.40f, 0.34f, 1.65f), new Vector3(0.09f, 0.09f, 1.35f), palette.WoodOld, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Shaft_R", cartRoot, new Vector3(0.40f, 0.34f, 1.65f), new Vector3(0.09f, 0.09f, 1.35f), palette.WoodOld, false).isStatic = true;

        // 2 rustic wooden wheels (non-colliding)
        GameObject wheelL = CreatePrimitive(PrimitiveType.Cylinder, "Wheel_Left", cartRoot, new Vector3(-0.72f, 0.46f, -0.15f), new Vector3(0.88f, 0.08f, 0.88f), palette.RoofRust, false);
        wheelL.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        wheelL.isStatic = true;

        GameObject wheelR = CreatePrimitive(PrimitiveType.Cylinder, "Wheel_Right", cartRoot, new Vector3(0.72f, 0.46f, -0.15f), new Vector3(0.88f, 0.08f, 0.88f), palette.RoofRust, false);
        wheelR.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        wheelR.isStatic = true;
    }

    private static int BuildBerryBushes(
        Transform envRoot,
        BerryBush berryBushPrefab,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions,
        List<Vector2> placedTrees,
        List<Vector2> placedRocks,
        out List<Vector2> placedBushes)
    {
        placedBushes = new List<Vector2>(TargetBerryBushCount);
        if (berryBushPrefab == null)
            return 0;

        Transform bushesRoot = CreateEmpty("BerryBushes", envRoot);
        System.Random rng = new System.Random(771122);
        const float spawnLimit = HalfMapSize - 8f;

        // 1. Place ~60% of berry bushes alongside forest trails for easy visibility
        int trailTarget = Mathf.RoundToInt(TargetBerryBushCount * 0.6f);
        int trailAttempts = trailTarget * 28;
        for (int attempt = 0; attempt < trailAttempts && placedBushes.Count < trailTarget && trails.Count > 0; attempt++)
        {
            TrailSegment seg = trails[rng.Next(trails.Count)];
            float t = NextRange(rng, 0.08f, 0.92f);
            Vector2 along = Vector2.Lerp(seg.A, seg.B, t);
            Vector2 dir = (seg.B - seg.A).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = seg.HalfWidth + NextRange(rng, 1.35f, 3.6f);
            Vector2 candidate = along + perp * (side * offset);

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;

            if (!IsValidPlacement(candidate, BaseExclusionRadius, 0.85f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.0f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.0f) ||
                IsTooCloseToExisting(candidate, placedBushes, 7.5f))
                continue;

            placedBushes.Add(candidate);
            SpawnBerryBushInstance(bushesRoot, berryBushPrefab, candidate, placedBushes.Count, rng);
        }

        // 2. Place remaining berry bushes along forest edges & clearings
        int clearingAttempts = TargetBerryBushCount * 30;
        for (int attempt = 0; attempt < clearingAttempts && placedBushes.Count < TargetBerryBushCount; attempt++)
        {
            Vector2 candidate = new Vector2(NextRange(rng, -spawnLimit, spawnLimit), NextRange(rng, -spawnLimit, spawnLimit));

            if (!IsValidPlacement(candidate, BaseExclusionRadius, 1.1f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.2f) ||
                IsTooCloseToExisting(candidate, placedBushes, 8.5f))
                continue;

            placedBushes.Add(candidate);
            SpawnBerryBushInstance(bushesRoot, berryBushPrefab, candidate, placedBushes.Count, rng);
        }

        return placedBushes.Count;
    }

    private static void SpawnBerryBushInstance(
        Transform parent,
        BerryBush prefab,
        Vector2 xz,
        int index,
        System.Random rng)
    {
        GameObject bushObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
        bushObj.name = $"BerryBush_{index:00}";
        bushObj.transform.position = new Vector3(xz.x, GroundSurfaceY, xz.y);
        bushObj.transform.rotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
        float scale = NextRange(rng, 0.90f, 1.18f);
        bushObj.transform.localScale = Vector3.one * scale;
    }

    private static void BuildMushroomSpawnPoints(
        Transform envRoot,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions,
        List<Vector2> placedTrees,
        List<Vector2> placedRocks,
        List<Vector2> placedBushes,
        List<MushroomSpawnPoint> allMushroomSpawns)
    {
        Transform mushroomsRoot = CreateEmpty("MushroomSpawns", envRoot);
        System.Random rng = new System.Random(994433);
        const float spawnLimit = HalfMapSize - 7f;
        List<Vector2> placedMushroomCoords = new List<Vector2>(TargetForestMushroomCount + TargetSwampMushroomCount);

        // 1. Forest mushrooms near placed trees (26 points)
        int forestCreated = 0;
        int forestAttempts = TargetForestMushroomCount * 35;
        for (int attempt = 0; attempt < forestAttempts && forestCreated < TargetForestMushroomCount && placedTrees.Count > 0; attempt++)
        {
            Vector2 treePos = placedTrees[rng.Next(placedTrees.Count)];
            float angle = NextRange(rng, 0f, Mathf.PI * 2f);
            float dist = NextRange(rng, 1.45f, 2.95f);
            Vector2 candidate = treePos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;

            if (!IsValidPlacement(candidate, BaseExclusionRadius, 1.0f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 1.15f) ||
                IsTooCloseToExisting(candidate, placedRocks, 1.7f) ||
                IsTooCloseToExisting(candidate, placedBushes, 1.8f) ||
                IsTooCloseToExisting(candidate, placedMushroomCoords, 6.2f))
                continue;

            placedMushroomCoords.Add(candidate);
            forestCreated++;
            allMushroomSpawns.Add(CreateMushroomSpawnPoint(
                $"MushroomSpawn_Forest_{forestCreated:00}",
                mushroomsRoot,
                new Vector3(candidate.x, GroundSurfaceY, candidate.y),
                MushroomBiomeType.Forest,
                "Forest"));
        }

        // 2. Swamp mushrooms inside and around Location_Swamp (10 points)
        Vector2 swampCenter = new Vector2(SwampPos.x, SwampPos.z);
        int swampCreated = 0;

        // First 3 directly in open walkable spots inside the murky swamp basin
        Vector3[] innerSwampOffsets =
        {
            new Vector3(-9.5f, 0.03f, -5.5f),
            new Vector3(9.8f, 0.03f, -6.2f),
            new Vector3(2.4f, 0.03f, 8.2f)
        };

        for (int i = 0; i < innerSwampOffsets.Length && swampCreated < TargetSwampMushroomCount; i++)
        {
            Vector3 worldPos = SwampPos + innerSwampOffsets[i];
            Vector2 xz = new Vector2(worldPos.x, worldPos.z);
            placedMushroomCoords.Add(xz);
            swampCreated++;
            allMushroomSpawns.Add(CreateMushroomSpawnPoint(
                $"MushroomSpawn_Swamp_{swampCreated:00}",
                mushroomsRoot,
                worldPos,
                MushroomBiomeType.Swamp,
                "Swamp"));
        }

        // Remaining swamp mushrooms around the wet outer fringe of Location_Swamp
        int swampAttempts = TargetSwampMushroomCount * 40;
        for (int attempt = 0; attempt < swampAttempts && swampCreated < TargetSwampMushroomCount; attempt++)
        {
            float angle = NextRange(rng, 0f, Mathf.PI * 2f);
            float radius = NextRange(rng, 20.5f, 29.5f);
            Vector2 candidate = swampCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;

            // Keep clear of base, trails, trees, rocks, bushes, and other mushrooms (allow inside swamp outer rim)
            if (candidate.sqrMagnitude < BaseExclusionRadius * BaseExclusionRadius)
                continue;

            bool tooCloseToTrail = false;
            for (int t = 0; t < trails.Count; t++)
            {
                float clearance = trails[t].HalfWidth + 1.0f;
                if (DistancePointToSegmentSq(candidate, trails[t].A, trails[t].B) < clearance * clearance)
                {
                    tooCloseToTrail = true;
                    break;
                }
            }
            if (tooCloseToTrail)
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 1.3f) ||
                IsTooCloseToExisting(candidate, placedRocks, 1.7f) ||
                IsTooCloseToExisting(candidate, placedBushes, 1.8f) ||
                IsTooCloseToExisting(candidate, placedMushroomCoords, 5.2f))
                continue;

            placedMushroomCoords.Add(candidate);
            swampCreated++;
            allMushroomSpawns.Add(CreateMushroomSpawnPoint(
                $"MushroomSpawn_Swamp_{swampCreated:00}",
                mushroomsRoot,
                new Vector3(candidate.x, GroundSurfaceY, candidate.y),
                MushroomBiomeType.Swamp,
                "Swamp"));
        }
    }

    private static MushroomSpawnPoint CreateMushroomSpawnPoint(
        string name,
        Transform parent,
        Vector3 worldPos,
        MushroomBiomeType biomeType,
        string locationTag)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = worldPos;

        MushroomSpawnPoint point = obj.AddComponent<MushroomSpawnPoint>();
        SerializedObject so = new SerializedObject(point);
        so.FindProperty("biomeType").enumValueIndex = (int)biomeType;
        so.FindProperty("locationTag").stringValue = locationTag;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(point);

        string iconName = biomeType == MushroomBiomeType.Swamp ? "sv_label_2" : "sv_label_3";
        Texture2D icon = EditorGUIUtility.IconContent(iconName).image as Texture2D;
        if (icon != null)
            EditorGUIUtility.SetIconForObject(obj, icon);

        return point;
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

    private static void CreateTree(string name, Transform parent, Vector2 xz, System.Random rng, ForestPalette palette, bool isBirch)
    {
        float yRot = NextRange(rng, 0f, 360f);

        GameObject treeRoot = new GameObject(name);
        treeRoot.transform.SetParent(parent, false);
        treeRoot.transform.localPosition = new Vector3(xz.x, GroundSurfaceY, xz.y);
        treeRoot.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        treeRoot.isStatic = true;

        if (isBirch)
        {
            // Tall slender birch: contrasting white spotted bark + sparse warm yellow-olive crown high up
            float scale = NextRange(rng, 0.90f, 1.28f);
            treeRoot.transform.localScale = Vector3.one * scale;
            float trunkHeight = NextRange(rng, 6.8f, 9.4f);
            float trunkRadius = NextRange(rng, 0.22f, 0.32f);
            float leanX = NextRange(rng, -3.5f, 3.5f);
            float leanZ = NextRange(rng, -3.5f, 3.5f);

            GameObject trunk = CreatePrimitive(
                PrimitiveType.Cylinder,
                "BirchTrunk",
                treeRoot.transform,
                new Vector3(0f, trunkHeight * 0.5f, 0f),
                new Vector3(trunkRadius, trunkHeight * 0.5f, trunkRadius),
                palette.BirchBark,
                keepCollider: true);
            trunk.transform.localRotation = Quaternion.Euler(leanX, 0f, leanZ);
            trunk.isStatic = true;

            Transform canopyRoot = CreateEmpty("Canopy_Visual", treeRoot.transform);
            canopyRoot.localPosition = new Vector3(0f, trunkHeight * 0.72f, 0f);
            WindSway sway = canopyRoot.gameObject.AddComponent<WindSway>();
            SerializedObject swaySo = new SerializedObject(sway);
            swaySo.FindProperty("swayAngleDegrees").floatValue = 3.2f;
            swaySo.FindProperty("swaySpeed").floatValue = 1.45f;
            swaySo.ApplyModifiedPropertiesWithoutUndo();

            Material mainLeaf = rng.NextDouble() < 0.55 ? palette.BirchFoliageWarm : palette.BirchFoliageOlive;
            Material accentLeaf = mainLeaf == palette.BirchFoliageWarm ? palette.BirchFoliageOlive : palette.BirchFoliageWarm;

            // Sparse airy high-up birch leaf clusters catching cool overcast top light
            CreatePrimitive(PrimitiveType.Sphere, "Crown_Top", canopyRoot, new Vector3(0f, 2.35f, 0f), new Vector3(2.4f, 1.85f, 2.4f), mainLeaf, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Crown_SideA", canopyRoot, new Vector3(0.95f, 1.15f, 0.55f), new Vector3(1.85f, 1.45f, 1.75f), accentLeaf, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Crown_SideB", canopyRoot, new Vector3(-0.85f, 1.45f, -0.60f), new Vector3(1.95f, 1.50f, 1.85f), mainLeaf, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Crown_LowerTuft", canopyRoot, new Vector3(-0.35f, 0.35f, 0.85f), new Vector3(1.45f, 1.10f, 1.45f), accentLeaf, keepCollider: false);
        }
        else
        {
            // Massive tall dark spruce / pine silhouette: dark bark + 4-5 layered dark conifer needle tiers
            float scale = NextRange(rng, 0.92f, 1.42f);
            treeRoot.transform.localScale = Vector3.one * scale;
            float trunkHeight = NextRange(rng, 8.2f, 12.2f);
            float trunkRadius = NextRange(rng, 0.44f, 0.62f);

            GameObject trunk = CreatePrimitive(
                PrimitiveType.Cylinder,
                "SpruceTrunk",
                treeRoot.transform,
                new Vector3(0f, trunkHeight * 0.42f, 0f),
                new Vector3(trunkRadius, trunkHeight * 0.42f, trunkRadius),
                palette.TreeTrunk,
                keepCollider: true);
            trunk.isStatic = true;

            Material foliageMat = rng.NextDouble() > 0.35 ? palette.TreeFoliageDark : palette.TreeFoliageMid;
            Transform canopyRoot = CreateEmpty("Canopy_Visual", treeRoot.transform);
            canopyRoot.localPosition = new Vector3(0f, trunkHeight * 0.28f, 0f);
            WindSway sway = canopyRoot.gameObject.AddComponent<WindSway>();
            SerializedObject swaySo = new SerializedObject(sway);
            swaySo.FindProperty("swayAngleDegrees").floatValue = 1.6f;
            swaySo.FindProperty("swaySpeed").floatValue = 1.05f;
            swaySo.ApplyModifiedPropertiesWithoutUndo();

            // 5 tapered conifer tiers forming a tall dramatic dark pine silhouette
            const int tiers = 5;
            float tierSpan = trunkHeight * 0.78f;
            for (int t = 0; t < tiers; t++)
            {
                float frac = t / (float)(tiers - 1); // 0 bottom -> 1 spire tip
                float y = frac * tierSpan;
                float width = Mathf.Lerp(4.4f, 0.85f, frac);
                float height = Mathf.Lerp(1.65f, 1.45f, frac);
                CreatePrimitive(
                    PrimitiveType.Sphere,
                    $"SpruceTier_{t + 1}",
                    canopyRoot,
                    new Vector3(0f, y, 0f),
                    new Vector3(width, height, width),
                    foliageMat,
                    keepCollider: false);
            }
        }
    }

    private static void CreateRockCluster(string name, Transform parent, Vector2 xz, System.Random rng, Material mossyRockMat)
    {
        Transform cluster = CreateEmpty(name, parent);
        cluster.localPosition = new Vector3(xz.x, GroundSurfaceY, xz.y);
        cluster.localRotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
        cluster.gameObject.isStatic = true;

        // Main boulder (with collider)
        float sx = NextRange(rng, 1.05f, 2.25f);
        float sy = NextRange(rng, 0.60f, 1.35f);
        float sz = NextRange(rng, 0.95f, 2.05f);
        GameObject mainRock = CreatePrimitive(
            PrimitiveType.Sphere,
            "Boulder_Main",
            cluster,
            new Vector3(0f, sy * 0.30f, 0f),
            new Vector3(sx, sy, sz),
            mossyRockMat,
            keepCollider: true);
        mainRock.transform.localRotation = Quaternion.Euler(NextRange(rng, -12f, 12f), NextRange(rng, 0f, 360f), NextRange(rng, -12f, 12f));
        mainRock.isStatic = true;

        // 1-2 smaller companion mossy stones (non-colliding for smoother player & NavMesh movement)
        int extraStones = rng.Next(1, 3);
        for (int i = 0; i < extraStones; i++)
        {
            float ang = NextRange(rng, 0f, Mathf.PI * 2f);
            float dist = sx * NextRange(rng, 0.35f, 0.58f);
            float esx = sx * NextRange(rng, 0.38f, 0.62f);
            float esy = sy * NextRange(rng, 0.35f, 0.58f);
            float esz = sz * NextRange(rng, 0.38f, 0.62f);

            GameObject sub = CreatePrimitive(
                PrimitiveType.Sphere,
                $"Stone_{i + 1}",
                cluster,
                new Vector3(Mathf.Cos(ang) * dist, esy * 0.28f, Mathf.Sin(ang) * dist),
                new Vector3(esx, esy, esz),
                mossyRockMat,
                keepCollider: false);
            sub.transform.localRotation = Quaternion.Euler(NextRange(rng, -18f, 18f), NextRange(rng, 0f, 360f), NextRange(rng, -18f, 18f));
            sub.isStatic = true;
        }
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
        EnsureFolderExists(PrefabsFolder);

        FuelCanister existing = AssetDatabase.LoadAssetAtPath<FuelCanister>(FuelCanisterPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null)
            return existing;

        // Build FuelCanister prefab: Root keeps BoxCollider + FuelCanister + NetworkIdentity; Visual holds mesh geometry
        GameObject tempRoot = new GameObject("FuelCanister");
        BoxCollider box = tempRoot.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.36f, 0.55f, 0.22f);

        tempRoot.AddComponent<NetworkIdentity>();

        Transform visual = CreateEmpty("Visual", tempRoot.transform);
        CreatePrimitive(PrimitiveType.Cube, "Body", visual, Vector3.zero, new Vector3(0.36f, 0.55f, 0.22f), palette.CanisterRed, keepCollider: false);
        CreatePrimitive(PrimitiveType.Cylinder, "Cap", visual, new Vector3(0.08f, 0.30f, 0f), new Vector3(0.09f, 0.055f, 0.08f), palette.MetalDark, keepCollider: false);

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

    public static void EnsureNaturalResourcePrefabs()
    {
        EnsureNaturalResourcePrefabs(out _, out _, out _, out _);
    }

    public static void EnsureNaturalResourcePrefabs(
        out LootItem forestMushroom,
        out LootItem swampMushroom,
        out LootItem berryCluster,
        out BerryBush berryBush)
    {
        EnsureFolderExists("Assets/Materials");
        EnsureFolderExists(MaterialsFolder);
        EnsureFolderExists(PrefabsFolder);
        EnsureFolderExists(LootPrefabsFolder);

        forestMushroom = EnsureMushroomPrefab(
            ForestMushroomPrefabPath,
            "ForestMushroom",
            "Лісовий гриб",
            "forest_mushroom",
            20,
            LootRarity.Common,
            new Color(0.88f, 0.82f, 0.72f),
            new Color(0.56f, 0.30f, 0.14f),
            capEmission: null);

        swampMushroom = EnsureMushroomPrefab(
            SwampMushroomPrefabPath,
            "SwampMushroom",
            "Болотний гриб",
            "swamp_mushroom",
            50,
            LootRarity.Rare,
            new Color(0.68f, 0.86f, 0.82f),
            new Color(0.16f, 0.86f, 0.78f),
            capEmission: new Color(0.10f, 0.65f, 0.60f));

        berryCluster = EnsureBerryClusterPrefab();
        berryBush = EnsureBerryBushPrefab(berryCluster);

        AssetDatabase.SaveAssets();
    }

    private static LootItem EnsureMushroomPrefab(
        string prefabPath,
        string prefabName,
        string displayName,
        string typeId,
        int value,
        LootRarity rarity,
        Color stemColor,
        Color capColor,
        Color? capEmission)
    {
        LootItem existing = AssetDatabase.LoadAssetAtPath<LootItem>(prefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                LootItem loot = contents.GetComponent<LootItem>();
                ConfigureStackableLootItem(loot, displayName, typeId, value, 20, rarity);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            return AssetDatabase.LoadAssetAtPath<LootItem>(prefabPath);
        }

        Material stemMat = GetOrCreateMaterial($"Mat_{prefabName}_Stem", stemColor, smoothness: 0.15f);
        Material capMat = GetOrCreateMaterial($"Mat_{prefabName}_Cap", capColor, capEmission, smoothness: 0.35f);

        // Root GameObject holds SphereCollider, LootItem, and NetworkIdentity; geometry lives under Visual
        GameObject root = new GameObject(prefabName);
        SphereCollider rootCol = root.AddComponent<SphereCollider>();
        rootCol.center = new Vector3(0f, 0.16f, 0f);
        rootCol.radius = 0.24f;

        root.AddComponent<NetworkIdentity>();
        LootItem lootComp = root.AddComponent<LootItem>();
        ConfigureStackableLootItem(lootComp, displayName, typeId, value, 20, rarity);

        // Visual container (safe to swap with any 3D mesh without breaking Mirror/Collider)
        Transform visual = CreateEmpty("Visual", root.transform);
        CreatePrimitive(PrimitiveType.Cylinder, "Stem", visual, new Vector3(0f, 0.11f, 0f), new Vector3(0.10f, 0.11f, 0.10f), stemMat, keepCollider: false);
        CreatePrimitive(PrimitiveType.Sphere, "Cap", visual, new Vector3(0f, 0.23f, 0f), new Vector3(0.32f, 0.14f, 0.32f), capMat, keepCollider: false);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<LootItem>() : null;
    }

    private static LootItem EnsureBerryClusterPrefab()
    {
        LootItem existing = AssetDatabase.LoadAssetAtPath<LootItem>(BerryClusterPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(BerryClusterPrefabPath);
            try
            {
                LootItem loot = contents.GetComponent<LootItem>();
                ConfigureStackableLootItem(loot, "Лісові ягоди", "berry_cluster", 25, 20, LootRarity.Common);
                PrefabUtility.SaveAsPrefabAsset(contents, BerryClusterPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            return AssetDatabase.LoadAssetAtPath<LootItem>(BerryClusterPrefabPath);
        }

        Material berryMat = GetOrCreateMaterial("Mat_BerryRed", new Color(0.86f, 0.10f, 0.16f), new Color(0.18f, 0.02f, 0.03f), smoothness: 0.55f);
        Material leafMat = GetOrCreateMaterial("Mat_BerryBushLeaf", new Color(0.14f, 0.38f, 0.16f), smoothness: 0.15f);

        GameObject root = new GameObject("BerryCluster");
        SphereCollider rootCol = root.AddComponent<SphereCollider>();
        rootCol.center = new Vector3(0f, 0.10f, 0f);
        rootCol.radius = 0.20f;

        root.AddComponent<NetworkIdentity>();
        LootItem lootComp = root.AddComponent<LootItem>();
        ConfigureStackableLootItem(lootComp, "Лісові ягоди", "berry_cluster", 25, 20, LootRarity.Common);

        Transform visual = CreateEmpty("Visual", root.transform);
        Vector3[] berryOffsets =
        {
            new Vector3(0f, 0.08f, 0f),
            new Vector3(0.08f, 0.07f, 0.05f),
            new Vector3(-0.08f, 0.07f, 0.04f),
            new Vector3(0.03f, 0.07f, -0.08f),
            new Vector3(-0.04f, 0.13f, -0.02f)
        };

        for (int i = 0; i < berryOffsets.Length; i++)
            CreatePrimitive(PrimitiveType.Sphere, $"Berry_{i + 1}", visual, berryOffsets[i], Vector3.one * 0.11f, berryMat, keepCollider: false);

        GameObject leaf = CreatePrimitive(PrimitiveType.Cube, "Leaf", visual, new Vector3(0f, 0.16f, 0.06f), new Vector3(0.16f, 0.02f, 0.10f), leafMat, keepCollider: false);
        leaf.transform.localRotation = Quaternion.Euler(18f, 25f, -12f);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BerryClusterPrefabPath);
        Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<LootItem>() : null;
    }

    private static BerryBush EnsureBerryBushPrefab(LootItem berryClusterPrefab)
    {
        BerryBush existing = AssetDatabase.LoadAssetAtPath<BerryBush>(BerryBushPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(BerryBushPrefabPath);
            try
            {
                BerryBush bush = contents.GetComponent<BerryBush>();
                if (bush != null)
                {
                    SerializedObject so = new SerializedObject(bush);
                    Transform visualTr = contents.transform.Find("Visual/BerriesVisual");
                    if (visualTr != null)
                        so.FindProperty("berriesVisual").objectReferenceValue = visualTr.gameObject;
                    so.FindProperty("berryClusterPrefab").objectReferenceValue = berryClusterPrefab;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                Transform visRoot = contents.transform.Find("Visual");
                if (visRoot != null && visRoot.GetComponent<WindSway>() == null)
                    visRoot.gameObject.AddComponent<WindSway>();

                PrefabUtility.SaveAsPrefabAsset(contents, BerryBushPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            return AssetDatabase.LoadAssetAtPath<BerryBush>(BerryBushPrefabPath);
        }

        Material bushDarkMat = GetOrCreateMaterial("Mat_BerryBushDark", new Color(0.11f, 0.30f, 0.13f), smoothness: 0.12f);
        Material bushLightMat = GetOrCreateMaterial("Mat_BerryBushLight", new Color(0.17f, 0.42f, 0.19f), smoothness: 0.15f);
        Material berryMat = GetOrCreateMaterial("Mat_BerryRed", new Color(0.86f, 0.10f, 0.16f), new Color(0.18f, 0.02f, 0.03f), smoothness: 0.55f);

        // Root holds SphereCollider + BerryBush + NetworkIdentity; Visual holds Foliage + BerriesVisual + WindSway
        GameObject root = new GameObject("BerryBush");
        SphereCollider rootCol = root.AddComponent<SphereCollider>();
        rootCol.center = new Vector3(0f, 0.55f, 0f);
        rootCol.radius = 0.72f;

        root.AddComponent<NetworkIdentity>();
        BerryBush bushComp = root.AddComponent<BerryBush>();

        Transform visual = CreateEmpty("Visual", root.transform);
        WindSway sway = visual.gameObject.AddComponent<WindSway>();
        SerializedObject swaySo = new SerializedObject(sway);
        swaySo.FindProperty("swayAngleDegrees").floatValue = 3.2f;
        swaySo.FindProperty("swaySpeed").floatValue = 1.55f;
        swaySo.ApplyModifiedPropertiesWithoutUndo();

        // Green bush foliage (children without colliders)
        Transform foliage = CreateEmpty("FoliageVisual", visual);
        CreatePrimitive(PrimitiveType.Sphere, "Bush_Main", foliage, new Vector3(0f, 0.52f, 0f), new Vector3(1.35f, 1.05f, 1.35f), bushDarkMat, keepCollider: false);
        CreatePrimitive(PrimitiveType.Sphere, "Bush_SideA", foliage, new Vector3(0.38f, 0.44f, 0.25f), new Vector3(0.85f, 0.78f, 0.85f), bushLightMat, keepCollider: false);
        CreatePrimitive(PrimitiveType.Sphere, "Bush_SideB", foliage, new Vector3(-0.36f, 0.46f, -0.22f), new Vector3(0.88f, 0.80f, 0.88f), bushLightMat, keepCollider: false);
        CreatePrimitive(PrimitiveType.Sphere, "Bush_Top", foliage, new Vector3(0.04f, 0.88f, -0.05f), new Vector3(0.75f, 0.62f, 0.75f), bushLightMat, keepCollider: false);

        // Red berry spheres toggled by SyncVar hook
        Transform berriesVisual = CreateEmpty("BerriesVisual", visual);
        Vector3[] berryPos =
        {
            new Vector3(0.55f, 0.62f, 0.25f),
            new Vector3(0.42f, 0.82f, -0.28f),
            new Vector3(-0.54f, 0.60f, 0.28f),
            new Vector3(-0.46f, 0.76f, -0.34f),
            new Vector3(0.08f, 0.96f, 0.36f),
            new Vector3(-0.12f, 1.08f, -0.14f),
            new Vector3(0.24f, 0.50f, 0.62f),
            new Vector3(-0.18f, 0.52f, -0.60f)
        };

        for (int i = 0; i < berryPos.Length; i++)
            CreatePrimitive(PrimitiveType.Sphere, $"Berry_{i + 1}", berriesVisual, berryPos[i], Vector3.one * 0.14f, berryMat, keepCollider: false);

        SerializedObject bushSo = new SerializedObject(bushComp);
        bushSo.FindProperty("berriesVisual").objectReferenceValue = berriesVisual.gameObject;
        bushSo.FindProperty("berryClusterPrefab").objectReferenceValue = berryClusterPrefab;
        bushSo.FindProperty("minHarvestAmount").intValue = 1;
        bushSo.FindProperty("maxHarvestAmount").intValue = 2;
        bushSo.FindProperty("morningRegrowChance").floatValue = 0.7f;
        bushSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BerryBushPrefabPath);
        Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<BerryBush>() : null;
    }

    private static void ConfigureStackableLootItem(
        LootItem loot,
        string displayName,
        string typeId,
        int value,
        int maxStackSize,
        LootRarity rarity)
    {
        if (loot == null)
            return;

        SerializedObject so = new SerializedObject(loot);
        so.FindProperty("itemName").stringValue = displayName;
        so.FindProperty("value").intValue = value;
        so.FindProperty("rarity").enumValueIndex = (int)rarity;
        so.FindProperty("itemTypeId").stringValue = typeId;
        so.FindProperty("maxStackSize").intValue = maxStackSize;
        so.FindProperty("stackCount").intValue = 1;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildResourceSpawner(
        Transform parent,
        FuelCanister canisterPrefab,
        List<FuelSpawnPoint> allFuelSpawns,
        LootItem[] commonLootPrefabs,
        LootItem[] rareLootPrefabs,
        List<LootSpawnPoint> allLootSpawns,
        LootItem forestMushroomPrefab,
        LootItem swampMushroomPrefab,
        LootItem berryClusterPrefab,
        List<MushroomSpawnPoint> allMushroomSpawns)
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

        so.FindProperty("forestMushroomPrefab").objectReferenceValue = forestMushroomPrefab;
        so.FindProperty("swampMushroomPrefab").objectReferenceValue = swampMushroomPrefab;
        so.FindProperty("berryClusterPrefab").objectReferenceValue = berryClusterPrefab;

        SerializedProperty mushroomPointsProp = so.FindProperty("mushroomSpawnPoints");
        mushroomPointsProp.arraySize = allMushroomSpawns.Count;
        for (int i = 0; i < allMushroomSpawns.Count; i++)
            mushroomPointsProp.GetArrayElementAtIndex(i).objectReferenceValue = allMushroomSpawns[i];

        so.FindProperty("mushroomVerticalOffset").floatValue = 0.02f;
        so.FindProperty("mushroomInitialSpawnChance").floatValue = 0.85f;
        so.FindProperty("mushroomMorningRespawnChance").floatValue = 0.75f;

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
            ForestGround = GetOrCreateMaterial("Mat_ForestGround", new Color(0.15f, 0.22f, 0.15f), smoothness: 0.16f),
            TrailDirt = GetOrCreateMaterial("Mat_TrailDirt", new Color(0.36f, 0.29f, 0.21f), smoothness: 0.12f),
            TreeTrunk = GetOrCreateMaterial("Mat_TreeTrunk", new Color(0.22f, 0.16f, 0.12f), smoothness: 0.1f),
            BirchBark = GetOrCreateMaterial("Mat_BirchBark", new Color(0.92f, 0.93f, 0.90f), smoothness: 0.18f),
            TreeFoliageDark = GetOrCreateMaterial("Mat_TreeFoliageDark", new Color(0.06f, 0.13f, 0.11f), smoothness: 0.08f),
            TreeFoliageMid = GetOrCreateMaterial("Mat_TreeFoliageMid", new Color(0.09f, 0.18f, 0.15f), smoothness: 0.10f),
            BirchFoliageWarm = GetOrCreateMaterial("Mat_BirchFoliageWarm", new Color(0.64f, 0.66f, 0.26f), smoothness: 0.14f),
            BirchFoliageOlive = GetOrCreateMaterial("Mat_BirchFoliageOlive", new Color(0.46f, 0.55f, 0.23f), smoothness: 0.14f),
            FernGreen = GetOrCreateMaterial("Mat_FernGreen", new Color(0.13f, 0.28f, 0.15f), smoothness: 0.18f),
            Rock = GetOrCreateMaterial("Mat_Rock", new Color(0.30f, 0.34f, 0.35f), smoothness: 0.18f),
            MossyRock = GetOrCreateMaterial("Mat_MossyRock", new Color(0.32f, 0.38f, 0.34f), smoothness: 0.22f),
            WoodOld = GetOrCreateMaterial("Mat_WoodOld", new Color(0.38f, 0.28f, 0.19f), smoothness: 0.12f),
            WoodPlanks = GetOrCreateMaterial("Mat_WoodPlanks", new Color(0.50f, 0.38f, 0.24f), smoothness: 0.15f),
            RoofRust = GetOrCreateMaterial("Mat_RoofRust", new Color(0.24f, 0.20f, 0.19f), smoothness: 0.25f, metallic: 0.35f),
            Concrete = GetOrCreateMaterial("Mat_Concrete", new Color(0.46f, 0.48f, 0.48f), smoothness: 0.12f),
            ConcreteDark = GetOrCreateMaterial("Mat_ConcreteDark", new Color(0.26f, 0.29f, 0.30f), smoothness: 0.15f),
            MetalDark = GetOrCreateMaterial("Mat_MetalDark", new Color(0.17f, 0.19f, 0.21f), smoothness: 0.35f, metallic: 0.55f),
            SwampMud = GetOrCreateMaterial("Mat_SwampMud", new Color(0.11f, 0.16f, 0.11f), smoothness: 0.80f),
            SwampBank = GetOrCreateMaterial("Mat_SwampBank", new Color(0.18f, 0.23f, 0.15f), smoothness: 0.14f),
            BeaconLight = GetOrCreateMaterial("Mat_BeaconLight", new Color(1.0f, 0.608f, 0.239f), emissionColor: new Color(2.8f, 1.55f, 0.42f)),
            BunkerEmergency = GetOrCreateMaterial("Mat_BunkerEmergency", new Color(0.95f, 0.22f, 0.15f), emissionColor: new Color(1.8f, 0.28f, 0.16f)),
            LootCrate = GetOrCreateMaterial("Mat_LootCrate", new Color(0.46f, 0.48f, 0.22f), smoothness: 0.2f),
            CanisterRed = canisterMat,
            WindowAmberLit = GetOrCreateMaterial("Mat_ForestWindowAmberLit", new Color(1.0f, 0.608f, 0.239f), emissionColor: new Color(2.8f, 1.45f, 0.38f), smoothness: 0.65f),
            WindowAmberDim = GetOrCreateMaterial("Mat_ForestWindowAmberDim", new Color(0.65f, 0.36f, 0.14f), emissionColor: new Color(0.85f, 0.42f, 0.12f), smoothness: 0.55f),
            WindowUnlit = GetOrCreateMaterial("Mat_ForestWindowUnlit", new Color(0.08f, 0.13f, 0.16f), smoothness: 0.70f)
        };

        // Apply Stylized Realism PBR textures (Albedo + Normal Map + UV Tiling)
        StylizedTextureUtility.ApplyStylizedPBR(palette.ForestGround, StylizedTextureUtility.StylizedSurfaceType.ForestFloor, new Vector2(48f, 48f), bumpScale: 0.8f, smoothness: 0.22f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.TrailDirt, StylizedTextureUtility.StylizedSurfaceType.TrailDirt, new Vector2(1.5f, 8f), bumpScale: 0.75f, smoothness: 0.16f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.TreeTrunk, StylizedTextureUtility.StylizedSurfaceType.TreeBark, new Vector2(2f, 4f), bumpScale: 0.85f, smoothness: 0.12f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.BirchBark, StylizedTextureUtility.StylizedSurfaceType.BirchBark, new Vector2(1.5f, 4f), bumpScale: 0.55f, smoothness: 0.16f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.MossyRock, StylizedTextureUtility.StylizedSurfaceType.MossyStone, new Vector2(2f, 2f), bumpScale: 0.90f, smoothness: 0.24f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.WoodOld, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(2.5f, 2f), bumpScale: 0.75f, smoothness: 0.15f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.WoodPlanks, StylizedTextureUtility.StylizedSurfaceType.WoodPlanks, new Vector2(2f, 2f), bumpScale: 0.65f, smoothness: 0.18f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.RoofRust, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(3f, 3f), bumpScale: 0.85f, smoothness: 0.26f, metallic: 0.38f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.Concrete, StylizedTextureUtility.StylizedSurfaceType.WeatheredConcrete, new Vector2(3f, 3f), bumpScale: 0.7f, smoothness: 0.15f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.ConcreteDark, StylizedTextureUtility.StylizedSurfaceType.WeatheredConcrete, new Vector2(3f, 3f), bumpScale: 0.75f, smoothness: 0.18f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.MetalDark, StylizedTextureUtility.StylizedSurfaceType.RustyMetal, new Vector2(2f, 2f), bumpScale: 0.7f, smoothness: 0.36f, metallic: 0.55f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.SwampMud, StylizedTextureUtility.StylizedSurfaceType.SwampMud, new Vector2(8f, 8f), bumpScale: 0.65f, smoothness: 0.82f);
        StylizedTextureUtility.ApplyStylizedPBR(palette.SwampBank, StylizedTextureUtility.StylizedSurfaceType.ForestFloor, new Vector2(4f, 4f), bumpScale: 0.8f, smoothness: 0.24f);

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

    #endregion
}
