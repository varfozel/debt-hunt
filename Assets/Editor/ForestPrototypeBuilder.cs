using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ForestPrototypeBuilder
{
    private const string RootObjectName = "Forest_Prototype";
    private const string TerrainFolder = "Assets/Terrain";
    private const string TerrainDataPath = "Assets/Terrain/DebtHunt_TerrainData.asset";
    private const string MaterialsFolder = "Assets/Materials/ForestPrototype";
    private const string BaseMaterialsFolder = "Assets/Materials/BasePrototype";
    private const string PrefabsFolder = "Assets/Prefabs";
    private const string LootPrefabsFolder = "Assets/Prefabs/Loot";
    private const string FuelCanisterPrefabPath = "Assets/Prefabs/FuelCanister.prefab";
    private const string BerryBushPrefabPath = "Assets/Prefabs/BerryBush.prefab";
    private const string ForestMushroomPrefabPath = "Assets/Prefabs/Loot/ForestMushroom.prefab";
    private const string SwampMushroomPrefabPath = "Assets/Prefabs/Loot/SwampMushroom.prefab";
    private const string BerryClusterPrefabPath = "Assets/Prefabs/Loot/BerryCluster.prefab";

    public const float MapSize = 320f;
    public const float TerrainMaxHeight = 40f;
    private const float HalfMapSize = MapSize * 0.5f; // 160m
    public const float BaseGroundY = 5.0f;
    public const float SwampWaterSurfaceY = 4.65f;
    private const float SwampFloorTargetY = 4.20f;
    private const float RangerElevationY = 8.2f;
    private const float BaseExclusionRadius = 22f;

    private const int TargetTreeCount = 920;
    private const int TargetRockCount = 165;
    private const int TargetBerryBushCount = 32;
    private const int TargetForestMushroomCount = 26;
    private const int TargetSwampMushroomCount = 10;
    private const float MinTreeSpacing = 2.65f;
    private const float TrailWidth = 3.2f;

    // Southern-edge center Base + 5 key locations + Northern Werewolf Lair
    public static readonly Vector3 BasePos = new Vector3(0f, BaseGroundY, -132f);
    public static readonly Vector3 SawmillPos = new Vector3(-105f, BaseGroundY, 10f);
    public static readonly Vector3 RangerPos = new Vector3(-75f, RangerElevationY, 95f);
    public static readonly Vector3 VillagePos = new Vector3(95f, BaseGroundY, -25f);
    public static readonly Vector3 SwampPos = new Vector3(-45f, BaseGroundY, -45f);
    public static readonly Vector3 BunkerPos = new Vector3(105f, BaseGroundY, 70f);
    public static readonly Vector2 WerewolfLairXZ = new Vector2(25f, 128f);

    private static readonly Vector2 BasePosXZ = new Vector2(BasePos.x, BasePos.z);

    // Exact stairwell opening cut via TerrainData.SetHoles inside Bunker concrete entrance walls (local X: [-1.8, 1.8], local Z: [-4, 6])
    private const float BunkerHoleMinX = 105f - 1.65f;
    private const float BunkerHoleMaxX = 105f + 1.65f;
    private const float BunkerHoleMinZ = 70f - 3.65f;
    private const float BunkerHoleMaxZ = 70f + 5.65f;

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

        // Ensure all imported ZNS3D materials (HDRP/Standard) are upgraded to URP Lit before instantiating assets
        AssetLibraryUtility.UpgradeAllImportedMaterialsToURP();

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

        BuildTrailSegments(trailSegments);
        Terrain terrain = BuildForestTerrain(root.transform, trailSegments);
        BuildOuterBoundaries(root.transform);

        // Keep Northern Werewolf Lair clearing free of dense trees
        locationExclusions.Add(new ExclusionCircle { Center = WerewolfLairXZ, Radius = 11f });

        Transform locationsRoot = CreateEmpty("Locations", root.transform);
        BuildSawmill(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildVillage(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildRangerStation(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildSwamp(locationsRoot, terrain, palette, allLootSpawns, locationExclusions);
        BuildBunker(locationsRoot, palette, allFuelSpawns, allLootSpawns, locationExclusions);
        BuildTrailSignposts(root.transform, terrain, palette, locationExclusions);

        BuildTreesAndRocks(
            root.transform,
            terrain,
            palette,
            trailSegments,
            locationExclusions,
            out List<Vector2> placedTrees,
            out List<Vector2> placedRocks,
            out Transform envRoot);

        // Seed dense GPU-instanced 3D ZNS3D grass & fern Terrain details across forest floor, concentrated around trees & trails
        ApplyTerrainGrassAndFernDetails(terrain, trailSegments, locationExclusions, placedTrees);

        int fernsCreated;
        int debrisCreated;
        BuildFernsAndDebris(
            envRoot,
            terrain,
            palette,
            trailSegments,
            locationExclusions,
            placedTrees,
            placedRocks,
            out fernsCreated,
            out debrisCreated);

        int berryBushesCreated = BuildBerryBushes(
            envRoot,
            terrain,
            berryBushPrefab,
            trailSegments,
            locationExclusions,
            placedTrees,
            placedRocks,
            out List<Vector2> placedBushes);

        BuildMushroomSpawnPoints(
            envRoot,
            terrain,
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
            $"[ForestPrototypeBuilder] Побудовано Unity Terrain 320×40×320 м ({TerrainDataPath}) у '{RootObjectName}': " +
            $"4 TerrainLayer (хвоя, мох, болото, стежки), отвір шахти бункера (SetHoles), " +
            $"база на півдні (0, 5, -132), 5 локацій, {allFuelSpawns.Count} FuelSpawnPoint, " +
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

    #region Unity Terrain (320x40x320), Relief, Holes & 4-Layer Splatmap

    private static Terrain BuildForestTerrain(Transform parent, List<TrailSegment> trails)
    {
        EnsureFolderExists(TerrainFolder);

        TerrainData terrainData = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
        if (terrainData == null)
        {
            terrainData = new TerrainData();
            AssetDatabase.CreateAsset(terrainData, TerrainDataPath);
        }

        const int heightRes = 513;
        const int alphaRes = 512;

        terrainData.heightmapResolution = heightRes;
        terrainData.alphamapResolution = alphaRes;
        terrainData.baseMapResolution = 512;
        terrainData.size = new Vector3(MapSize, TerrainMaxHeight, MapSize);

        // 1. Sculpt heightmap (SetHeights): forest hills, northern rocky lair slopes, flat plateaus & swamp basin
        float[,] heights = BuildTerrainHeights(heightRes, trails);
        terrainData.SetHeights(0, 0, heights);

        // 2. Cut opening in TerrainData.SetHoles for the Military Bunker stairwell shaft
        ApplyBunkerTerrainHole(terrainData);

        // 3. Configure 4 TerrainLayers & paint Splatmap (SetAlphamaps)
        TerrainLayer[] layers = EnsureTerrainLayers();
        terrainData.terrainLayers = layers;
        float[,,] alphamaps = BuildTerrainAlphamaps(alphaRes, heights, heightRes, trails);
        terrainData.SetAlphamaps(0, 0, alphamaps);

        EditorUtility.SetDirty(terrainData);
        AssetDatabase.SaveAssets();

        // 4. Create Terrain GameObject with TerrainCollider at (-160, 0, -160)
        GameObject terrainObj = Terrain.CreateTerrainGameObject(terrainData);
        terrainObj.name = "ForestTerrain";
        terrainObj.transform.SetParent(parent, false);
        terrainObj.transform.position = new Vector3(-HalfMapSize, 0f, -HalfMapSize);
        terrainObj.isStatic = true;

        Terrain terrain = terrainObj.GetComponent<Terrain>();
        terrain.drawInstanced = false; // Safe consistent URP rendering with Terrain Holes
        terrain.heightmapPixelError = 4f;
        terrain.basemapDistance = 400f;
        terrain.detailObjectDistance = 155f;
        terrain.detailObjectDensity = 1.0f;
        terrain.materialTemplate = GetOrCreateUrpTerrainMaterial();

        TerrainCollider terrainCol = terrainObj.GetComponent<TerrainCollider>();
        if (terrainCol != null)
            terrainCol.terrainData = terrainData;

        terrain.Flush();
        return terrain;
    }

    private static float[,] BuildTerrainHeights(int res, List<TrailSegment> trails)
    {
        float[,] heights = new float[res, res];

        Vector2 sawmillXZ = new Vector2(SawmillPos.x, SawmillPos.z);
        Vector2 rangerXZ = new Vector2(RangerPos.x, RangerPos.z);
        Vector2 villageXZ = new Vector2(VillagePos.x, VillagePos.z);
        Vector2 swampXZ = new Vector2(SwampPos.x, SwampPos.z);
        Vector2 bunkerEntranceXZ = new Vector2(BunkerPos.x, BunkerPos.z);
        Vector2 bunkerInteriorXZ = new Vector2(BunkerPos.x, BunkerPos.z + 15f);

        for (int z = 0; z < res; z++)
        {
            float worldZ = -HalfMapSize + (z / (float)(res - 1)) * MapSize;
            for (int x = 0; x < res; x++)
            {
                float worldX = -HalfMapSize + (x / (float)(res - 1)) * MapSize;
                Vector2 p = new Vector2(worldX, worldZ);

                // Base rolling forest relief around Y = 5.0m
                float broad = Mathf.PerlinNoise((worldX + 210f) * 0.011f, (worldZ + 170f) * 0.011f);
                float mid = Mathf.PerlinNoise((worldX + 540f) * 0.028f, (worldZ + 330f) * 0.028f);
                float detail = Mathf.PerlinNoise((worldX + 910f) * 0.070f, (worldZ + 770f) * 0.070f);
                float y = BaseGroundY + (broad - 0.35f) * 4.2f + (mid - 0.5f) * 1.4f + (detail - 0.5f) * 0.35f;

                // Soft perimeter hills along West, East, and far South edges (leaving Base plateau level)
                float edgeX = Mathf.Max(0f, (Mathf.Abs(worldX) - 118f) / 42f);
                float edgeSouth = Mathf.Max(0f, (-worldZ - 128f) / 32f);
                float baseClear = SmoothStep01(24f, 44f, Vector2.Distance(p, BasePosXZ));
                float rimBoost = (edgeX * edgeX * 7.5f + edgeSouth * edgeSouth * 5.0f * baseClear) * (0.7f + broad * 0.6f);
                y += rimBoost;

                // Higher rocky northern slopes (Werewolf Lair territory Z > 95)
                if (worldZ > 92f)
                {
                    float northT = Mathf.Clamp01((worldZ - 92f) / 68f);
                    float rockyNoise = Mathf.PerlinNoise((worldX + 123f) * 0.042f, (worldZ + 456f) * 0.042f);
                    float ridge = Mathf.Pow(northT, 1.45f) * (10.5f + rockyNoise * 9.5f);
                    y += ridge;
                }

                // Walkable rocky shelf around Northern Werewolf Lair (25, 128) + gentle southern descent
                float lairDist = Vector2.Distance(p, WerewolfLairXZ);
                if (lairDist < 26f)
                {
                    float lairBlend = 1f - SmoothStep01(9f, 26f, lairDist);
                    y = Mathf.Lerp(y, 9.8f + (mid - 0.5f) * 0.45f, lairBlend);
                }

                // Gently moderate slopes directly along trails so routes stay comfortably walkable
                float trailDist = MinDistanceToTrails(p, trails);
                if (trailDist < 9f)
                {
                    float trailSmooth = 1f - SmoothStep01(2.2f, 9f, trailDist);
                    float gentleTarget = Mathf.Clamp(y, BaseGroundY - 0.1f, BaseGroundY + 3.4f);
                    y = Mathf.Lerp(y, gentleTarget, trailSmooth * 0.65f);
                }

                // Carve Swamp depression at (-45, -45) below Y = 5.0m (floor ~4.20m under Y = 4.65m water surface)
                Vector2 relSwamp = new Vector2((worldX - swampXZ.x) / 16.5f, (worldZ - swampXZ.y) / 13.5f);
                float swampNormDist = relSwamp.magnitude;
                if (swampNormDist < 1.85f)
                {
                    float swampBlend = 1f - SmoothStep01(0.72f, 1.85f, swampNormDist);
                    float mudMicro = (detail - 0.5f) * 0.14f;
                    y = Mathf.Lerp(y, SwampFloorTargetY + mudMicro, swampBlend);
                }

                // Perfectly flattened plateaus for Base & key building locations
                y = ApplyFlatPlateau(y, p, BasePosXZ, BaseGroundY, innerRadius: 17.5f, outerRadius: 29f);
                y = ApplyFlatPlateau(y, p, sawmillXZ, BaseGroundY, innerRadius: 20.5f, outerRadius: 33f);
                y = ApplyFlatPlateau(y, p, villageXZ, BaseGroundY, innerRadius: 25.5f, outerRadius: 38f);
                y = ApplyFlatPlateau(y, p, rangerXZ, RangerElevationY, innerRadius: 18.5f, outerRadius: 37f);
                y = ApplyFlatPlateau(y, p, bunkerEntranceXZ, BaseGroundY, innerRadius: 17f, outerRadius: 29f);
                y = ApplyFlatPlateau(y, p, bunkerInteriorXZ, BaseGroundY, innerRadius: 17f, outerRadius: 28f);

                heights[z, x] = Mathf.Clamp01(y / TerrainMaxHeight);
            }
        }

        return heights;
    }

    private static float ApplyFlatPlateau(float currentY, Vector2 p, Vector2 center, float targetY, float innerRadius, float outerRadius)
    {
        float dist = Vector2.Distance(p, center);
        if (dist >= outerRadius)
            return currentY;

        if (dist <= innerRadius)
            return targetY;

        float t = SmoothStep01(innerRadius, outerRadius, dist);
        return Mathf.Lerp(targetY, currentY, t);
    }

    private static float SmoothStep01(float edge0, float edge1, float value)
    {
        float t = Mathf.Clamp01((value - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static void ApplyBunkerTerrainHole(TerrainData terrainData)
    {
        int holeRes = terrainData.holesResolution;
        bool[,] holes = new bool[holeRes, holeRes];
        float cellSize = MapSize / holeRes;

        for (int z = 0; z < holeRes; z++)
        {
            float cellZ = -HalfMapSize + (z + 0.5f) * cellSize;
            for (int x = 0; x < holeRes; x++)
            {
                float cellX = -HalfMapSize + (x + 0.5f) * cellSize;
                bool insideBunkerShaft =
                    cellX >= BunkerHoleMinX && cellX <= BunkerHoleMaxX &&
                    cellZ >= BunkerHoleMinZ && cellZ <= BunkerHoleMaxZ;

                // Unity TerrainData.SetHoles: true = solid terrain, false = cut hole
                holes[z, x] = !insideBunkerShaft;
            }
        }

        terrainData.SetHoles(0, 0, holes);
    }

    private static void ApplyTerrainGrassAndFernDetails(
        Terrain terrain,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions,
        List<Vector2> placedTrees)
    {
        if (terrain == null || terrain.terrainData == null)
            return;

        TerrainData td = terrain.terrainData;
        List<DetailPrototype> protos = BuildZns3dMeshDetailPrototypes();

        // Fallback to billboard textures only if no ZNS3D grass models exist
        if (protos.Count == 0)
        {
            Texture2D grassTex = ConfigureDetailTexture("Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/GRASS/Grass_Leaf.png")
                              ?? ConfigureDetailTexture("Assets/Art/Textures/Tex_Detail_ForestGrass.png");
            if (grassTex != null)
            {
                protos.Add(new DetailPrototype
                {
                    prototypeTexture = grassTex,
                    renderMode = DetailRenderMode.GrassBillboard,
                    usePrototypeMesh = false,
                    minWidth = 0.65f,
                    maxWidth = 1.15f,
                    minHeight = 0.45f,
                    maxHeight = 0.90f,
                    noiseSpread = 0.25f,
                    healthyColor = new Color(0.55f, 0.68f, 0.50f, 1f),
                    dryColor = new Color(0.42f, 0.52f, 0.38f, 1f)
                });
            }
        }

        if (protos.Count == 0)
            return;

        const int detailRes = 512; // 0.625m resolution cell across 320x320m map for lush continuous undergrowth underfoot
        td.detailPrototypes = protos.ToArray();
        td.SetDetailResolution(detailRes, 16);
        td.wavingGrassStrength = 0.26f;
        td.wavingGrassSpeed = 0.32f;
        td.wavingGrassAmount = 0.45f;
        td.wavingGrassTint = new Color(0.82f, 0.90f, 0.85f, 1f);

        int protoCount = protos.Count;
        int[][,] layers = new int[protoCount][,];
        for (int pIdx = 0; pIdx < protoCount; pIdx++)
            layers[pIdx] = new int[detailRes, detailRes];

        // Spatial bucket of tree coords (cell = 8m) so checking "near a tree" across 512x512 cells is O(1) instant!
        const int gridRes = 40;
        List<Vector2>[,] treeBuckets = new List<Vector2>[gridRes, gridRes];
        if (placedTrees != null)
        {
            for (int i = 0; i < placedTrees.Count; i++)
            {
                Vector2 tp = placedTrees[i];
                int gx = Mathf.Clamp(Mathf.FloorToInt(((tp.x + HalfMapSize) / MapSize) * gridRes), 0, gridRes - 1);
                int gz = Mathf.Clamp(Mathf.FloorToInt(((tp.y + HalfMapSize) / MapSize) * gridRes), 0, gridRes - 1);
                if (treeBuckets[gx, gz] == null)
                    treeBuckets[gx, gz] = new List<Vector2>(8);
                treeBuckets[gx, gz].Add(tp);
            }
        }

        for (int z = 0; z < detailRes; z++)
        {
            float worldZ = -HalfMapSize + ((z + 0.5f) / detailRes) * MapSize;
            int bgz = Mathf.Clamp(Mathf.FloorToInt(((worldZ + HalfMapSize) / MapSize) * gridRes), 0, gridRes - 1);

            for (int x = 0; x < detailRes; x++)
            {
                float worldX = -HalfMapSize + ((x + 0.5f) / detailRes) * MapSize;
                Vector2 p = new Vector2(worldX, worldZ);

                // Exclude inside Base_Prototype perimeter (25x25m centered at (0, -132) -> half-size 12.5m + margin)
                if (Mathf.Abs(worldX - BasePosXZ.x) < 13.8f && Mathf.Abs(worldZ - BasePosXZ.y) < 13.8f)
                    continue;

                // Exclude Swamp water
                float y = SampleTerrainY(terrain, p);
                if (y < SwampWaterSurfaceY + 0.06f)
                    continue;

                // Keep central worn tread of dirt trails walkable, but grow lush grass right up to trail shoulders!
                float trailDist = MinDistanceToTrails(p, trails);
                if (trailDist < TrailWidth * 0.36f)
                    continue;

                // Keep building interiors clear while allowing grass around outer yards
                bool insideCoreBuilding = false;
                for (int i = 0; i < locationExclusions.Count; i++)
                {
                    float coreR = Mathf.Max(3.5f, locationExclusions[i].Radius * 0.55f);
                    if ((p - locationExclusions[i].Center).sqrMagnitude < coreR * coreR)
                    {
                        insideCoreBuilding = true;
                        break;
                    }
                }
                if (insideCoreBuilding)
                    continue;

                // Check proximity to nearest tree for extra lush undergrowth around tree roots
                int bgx = Mathf.Clamp(Mathf.FloorToInt(((worldX + HalfMapSize) / MapSize) * gridRes), 0, gridRes - 1);
                float minTreeDistSq = 999f;
                for (int dz = -1; dz <= 1; dz++)
                {
                    int nz = bgz + dz;
                    if (nz < 0 || nz >= gridRes) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = bgx + dx;
                        if (nx < 0 || nx >= gridRes) continue;
                        List<Vector2> bucket = treeBuckets[nx, nz];
                        if (bucket == null) continue;
                        for (int b = 0; b < bucket.Count; b++)
                        {
                            float dSq = (p - bucket[b]).sqrMagnitude;
                            if (dSq < minTreeDistSq) minTreeDistSq = dSq;
                        }
                    }
                }

                bool nearTree = minTreeDistSq < 18f; // within ~4.2m of a tree
                bool nearTrailBorder = trailDist < TrailWidth * 0.5f + 4.5f;

                float n1 = Mathf.PerlinNoise((worldX + 180f) * 0.08f, (worldZ + 420f) * 0.08f);
                float n2 = Mathf.PerlinNoise((worldX + 710f) * 0.17f, (worldZ + 290f) * 0.17f);
                float n3 = Mathf.PerlinNoise((worldX - 310f) * 0.26f, (worldZ + 120f) * 0.26f);

                float boost = (nearTree ? 1.35f : 1.0f) * (nearTrailBorder ? 1.25f : 1.0f);

                // Continuous base grass carpet across the forest floor (eliminates bare flat ground!)
                int baseGrass = Mathf.Clamp(Mathf.RoundToInt((2.5f + n1 * 6.5f + n3 * 3.0f) * boost), 2, 14);
                layers[0][z, x] = baseGrass;

                if (protoCount >= 2 && (n2 > 0.28f || nearTree))
                    layers[1][z, x] = Mathf.Clamp(Mathf.RoundToInt((1.5f + n2 * 5.5f) * boost), 1, 10);

                if (protoCount >= 3 && (n1 > 0.36f || nearTrailBorder))
                    layers[2][z, x] = Mathf.Clamp(Mathf.RoundToInt((1.0f + n3 * 5.0f) * boost), 1, 9);

                if (protoCount >= 4 && n2 > 0.42f && n3 > 0.35f)
                    layers[3][z, x] = Mathf.Clamp(Mathf.RoundToInt((n2 + n3 - 0.5f) * 6.5f * boost), 1, 8);
            }
        }

        for (int pIdx = 0; pIdx < protoCount; pIdx++)
            td.SetDetailLayer(0, 0, pIdx, layers[pIdx]);

        EditorUtility.SetDirty(td);
        terrain.Flush();
    }

    /// <summary>
    /// Extracts single-root-MeshRenderer GPU-instanced detail prefabs directly from real ZNS3D Grass_1..4 prefabs
    /// so Unity 6 URP renders tens of thousands of authentic 3D grass & fern clumps via TerrainData.detailPrototypes.
    /// </summary>
    private static List<DetailPrototype> BuildZns3dMeshDetailPrototypes()
    {
        List<DetailPrototype> protos = new List<DetailPrototype>();
        List<GameObject> znsGrassPrefabs = AssetLibraryUtility.FindAllModelAssets(AssetLibraryUtility.AssetCategory.GrassFern);
        if (znsGrassPrefabs == null || znsGrassPrefabs.Count == 0)
            return protos;

        EnsureFolderExists(PrefabsFolder);
        const string envPrefabsFolder = "Assets/Prefabs/Environment";
        EnsureFolderExists(envPrefabsFolder);

        int created = 0;
        for (int i = 0; i < znsGrassPrefabs.Count && created < 4; i++)
        {
            GameObject src = znsGrassPrefabs[i];
            if (src == null)
                continue;

            MeshFilter[] mfs = src.GetComponentsInChildren<MeshFilter>(true);
            for (int m = 0; m < mfs.Length && created < 4; m++)
            {
                MeshFilter mf = mfs[m];
                MeshRenderer mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                if (mf == null || mf.sharedMesh == null || mr == null || mr.sharedMaterial == null)
                    continue;

                Material mat = mr.sharedMaterial;
                AssetLibraryUtility.EnsureMaterialIsURP(mat, AssetDatabase.GetAssetPath(mat));
                if (!mat.enableInstancing)
                {
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                }

                string detailPrefabPath = $"{envPrefabsFolder}/TerrainDetail_ZNS_Grass_{created + 1}.prefab";
                GameObject temp = new GameObject($"TerrainDetail_ZNS_Grass_{created + 1}");
                MeshFilter rootMf = temp.AddComponent<MeshFilter>();
                rootMf.sharedMesh = mf.sharedMesh;
                MeshRenderer rootMr = temp.AddComponent<MeshRenderer>();
                rootMr.sharedMaterial = mat;
                rootMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                GameObject savedDetailPrefab = PrefabUtility.SaveAsPrefabAsset(temp, detailPrefabPath);
                Object.DestroyImmediate(temp);
                if (savedDetailPrefab == null)
                    continue;

                Bounds mb = mf.sharedMesh.bounds;
                float nativeH = Mathf.Max(0.02f, mb.size.y);
                float nativeW = Mathf.Max(0.02f, Mathf.Max(mb.size.x, mb.size.z));

                float desiredMinH = created % 2 == 0 ? 0.38f : 0.52f;
                float desiredMaxH = created % 2 == 0 ? 0.78f : 1.02f;
                float desiredMinW = created % 2 == 0 ? 0.50f : 0.68f;
                float desiredMaxW = created % 2 == 0 ? 0.98f : 1.25f;

                protos.Add(new DetailPrototype
                {
                    prototype = savedDetailPrefab,
                    usePrototypeMesh = true,
                    useInstancing = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minHeight = desiredMinH / nativeH,
                    maxHeight = desiredMaxH / nativeH,
                    minWidth = desiredMinW / nativeW,
                    maxWidth = desiredMaxW / nativeW,
                    noiseSpread = 0.28f,
                    healthyColor = new Color(0.88f, 0.94f, 0.86f, 1f),
                    dryColor = new Color(0.72f, 0.78f, 0.68f, 1f)
                });
                created++;
            }
        }

        AssetDatabase.SaveAssets();
        return protos;
    }

    private static Texture2D ConfigureDetailTexture(string path)
    {
        if (!System.IO.File.Exists(path))
            return null;

        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null && (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp))
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static TerrainLayer[] EnsureTerrainLayers()
    {
        // Layer 0: Forest pine needles & grass (prefers real ZNS3D Grass PBR textures)
        TerrainLayer forestLayer = LoadOrCreateTerrainLayer(
            0,
            "TL_ForestFloor",
            StylizedTextureUtility.StylizedSurfaceType.ForestFloor,
            new[] { "forest", "pine", "grass" },
            new Vector2(8f, 8f),
            smoothness: 0.16f);

        // Layer 1: Damp forest earth & rocky moss (prefers real ZNS3D Rocky Ground PBR textures)
        TerrainLayer mossLayer = LoadOrCreateTerrainLayer(
            1,
            "TL_MossWetGround",
            StylizedTextureUtility.StylizedSurfaceType.WetMoss,
            new[] { "moss", "wetground", "wet_earth" },
            new Vector2(7f, 7f),
            smoothness: 0.24f);

        // Layer 2: Swamp mud
        TerrainLayer swampLayer = LoadOrCreateTerrainLayer(
            2,
            "TL_SwampMud",
            StylizedTextureUtility.StylizedSurfaceType.SwampMud,
            new[] { "swamp", "mud" },
            new Vector2(6f, 6f),
            smoothness: 0.68f);

        // Layer 3: Worn dirt trails (prefers real ZNS3D Soil Ground PBR textures)
        TerrainLayer trailLayer = LoadOrCreateTerrainLayer(
            3,
            "TL_TrailDirt",
            StylizedTextureUtility.StylizedSurfaceType.TrailDirt,
            new[] { "trail", "dirt", "path" },
            new Vector2(5f, 5f),
            smoothness: 0.14f);

        return new[] { forestLayer, mossLayer, swampLayer, trailLayer };
    }

    private static TerrainLayer LoadOrCreateTerrainLayer(
        int layerIndex,
        string assetName,
        StylizedTextureUtility.StylizedSurfaceType fallbackType,
        string[] customTextureHints,
        Vector2 tileSize,
        float smoothness)
    {
        string path = $"{TerrainFolder}/{assetName}.terrainlayer";
        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        bool isNew = layer == null;
        if (isNew)
            layer = new TerrainLayer { name = assetName };

        // Priority: 1) real ZNS3D terrain textures, 2) user-added Assets/Textures, 3) procedural Stylized PBR fallback
        Texture2D albedo = null;
        Texture2D normal = null;
        AssetLibraryUtility.TryFindZns3dTerrainTextures(layerIndex, out albedo, out normal);

        if (albedo == null)
            albedo = FindOptionalCustomTexture(customTextureHints, isNormal: false);
        if (normal == null)
            normal = FindOptionalCustomTexture(customTextureHints, isNormal: true);

        if (albedo == null || normal == null)
        {
            StylizedTextureUtility.GetOrCreateSurfaceTextures(fallbackType, out Texture2D procAlbedo, out Texture2D procNormal);
            if (albedo == null) albedo = procAlbedo;
            if (normal == null) normal = procNormal;
        }

        layer.diffuseTexture = albedo;
        layer.normalMapTexture = normal;
        layer.normalScale = 0.85f;
        layer.tileSize = tileSize;
        layer.smoothness = smoothness;
        layer.metallic = 0f;

        if (isNew)
            AssetDatabase.CreateAsset(layer, path);
        else
            EditorUtility.SetDirty(layer);

        return layer;
    }

    private static Texture2D FindOptionalCustomTexture(string[] keywords, bool isNormal)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Textures"))
            return null;

        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" });
        for (int i = 0; i < guids.Length; i++)
        {
            string texPath = AssetDatabase.GUIDToAssetPath(guids[i]);
            // Skip our own auto-generated procedural folder so user-dropped custom textures take priority
            if (texPath.StartsWith(StylizedTextureUtility.TexturesFolder))
                continue;

            string lower = texPath.ToLowerInvariant();
            bool looksNormal = lower.Contains("normal") || lower.Contains("_n.") || lower.Contains("_nrm");
            if (looksNormal != isNormal)
                continue;

            for (int k = 0; k < keywords.Length; k++)
            {
                if (lower.Contains(keywords[k]))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }
        }

        return null;
    }

    private static float[,,] BuildTerrainAlphamaps(int alphaRes, float[,] heights, int heightRes, List<TrailSegment> trails)
    {
        float[,,] maps = new float[alphaRes, alphaRes, 4];
        Vector2 swampXZ = new Vector2(SwampPos.x, SwampPos.z);

        for (int z = 0; z < alphaRes; z++)
        {
            float nz = (z + 0.5f) / alphaRes;
            float worldZ = -HalfMapSize + nz * MapSize;
            int hz = Mathf.Clamp(Mathf.RoundToInt(nz * (heightRes - 1)), 0, heightRes - 1);

            for (int x = 0; x < alphaRes; x++)
            {
                float nx = (x + 0.5f) / alphaRes;
                float worldX = -HalfMapSize + nx * MapSize;
                int hx = Mathf.Clamp(Mathf.RoundToInt(nx * (heightRes - 1)), 0, heightRes - 1);

                Vector2 p = new Vector2(worldX, worldZ);
                float worldY = heights[hz, hx] * TerrainMaxHeight;

                // Estimate local slope from heightmap neighbors
                int hxR = Mathf.Min(heightRes - 1, hx + 1);
                int hzU = Mathf.Min(heightRes - 1, hz + 1);
                float dhx = (heights[hz, hxR] - heights[hz, hx]) * TerrainMaxHeight;
                float dhz = (heights[hzU, hx] - heights[hz, hx]) * TerrainMaxHeight;
                float slope = Mathf.Sqrt(dhx * dhx + dhz * dhz);

                // Layer 0 (Pine/Grass) & Layer 1 (Wet Moss/Earth) organic forest floor mix
                float mossNoise = Mathf.PerlinNoise((worldX + 320f) * 0.045f, (worldZ + 610f) * 0.045f);
                float wMoss = Mathf.Clamp01(Mathf.SmoothStep(0.36f, 0.78f, mossNoise) * 0.72f + slope * 1.15f);
                float wForest = Mathf.Clamp01(1f - wMoss);

                // Layer 2: Swamp mud in & around the Swamp depression
                Vector2 relSwamp = new Vector2((worldX - swampXZ.x) / 18f, (worldZ - swampXZ.y) / 15f);
                float swampDist = relSwamp.magnitude;
                float swampNoise = (Mathf.PerlinNoise(worldX * 0.09f, worldZ * 0.09f) - 0.5f) * 0.35f;
                float wSwamp = 0f;
                if (swampDist + swampNoise < 1.55f || worldY < BaseGroundY - 0.08f)
                {
                    float distWeight = 1f - SmoothStep01(0.85f, 1.55f, swampDist + swampNoise);
                    float depthWeight = 1f - SmoothStep01(4.55f, 5.02f, worldY);
                    wSwamp = Mathf.Clamp01(Mathf.Max(distWeight, depthWeight));
                }

                // Layer 3: Worn dirt trails from Base North Gate to all 5 locations + courtyard aprons
                float trailDist = MinDistanceToTrails(p, trails);
                float edgeJitter = (Mathf.PerlinNoise(worldX * 0.22f, worldZ * 0.22f) - 0.5f) * 0.65f;
                float effectiveTrailDist = trailDist + edgeJitter;
                float wTrail = 1f - SmoothStep01(TrailWidth * 0.42f, TrailWidth * 0.5f + 1.45f, effectiveTrailDist);

                // Subtle worn dirt around Base north gate apron
                float gateApronDist = Vector2.Distance(p, new Vector2(0f, -118f));
                if (gateApronDist < 6.5f)
                    wTrail = Mathf.Max(wTrail, (1f - SmoothStep01(2.2f, 6.5f, gateApronDist)) * 0.85f);

                // Combine priorities: trails & swamp mud cleanly override base forest/moss
                float remaining = 1f;
                float finalTrail = Mathf.Clamp01(wTrail * (1f - wSwamp * 0.65f));
                remaining -= finalTrail;

                float finalSwamp = Mathf.Clamp01(wSwamp) * remaining;
                remaining -= finalSwamp;

                float baseSum = Mathf.Max(0.0001f, wForest + wMoss);
                float finalForest = (wForest / baseSum) * remaining;
                float finalMoss = (wMoss / baseSum) * remaining;

                maps[z, x, 0] = finalForest;
                maps[z, x, 1] = finalMoss;
                maps[z, x, 2] = finalSwamp;
                maps[z, x, 3] = finalTrail;
            }
        }

        return maps;
    }

    private static Material GetOrCreateUrpTerrainMaterial()
    {
        EnsureFolderExists(TerrainFolder);
        string path = $"{TerrainFolder}/Mat_DebtHuntTerrain.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        if (shader == null)
            shader = Shader.Find("Nature/Terrain/Standard");

        mat = new Material(shader) { name = "Mat_DebtHuntTerrain" };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static float SampleTerrainY(Terrain terrain, Vector2 xz)
    {
        if (terrain == null)
            return BaseGroundY;

        return terrain.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + terrain.transform.position.y;
    }

    private static float MinDistanceToTrails(Vector2 p, List<TrailSegment> trails)
    {
        float minSq = float.MaxValue;
        for (int i = 0; i < trails.Count; i++)
        {
            float dSq = DistancePointToSegmentSq(p, trails[i].A, trails[i].B);
            if (dSq < minSq)
                minSq = dSq;
        }
        return minSq < float.MaxValue ? Mathf.Sqrt(minSq) : float.MaxValue;
    }

    private static void BuildOuterBoundaries(Transform parent)
    {
        Transform boundsRoot = CreateEmpty("MapBoundaries", parent);
        const float wallHeight = 44f;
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

    #region Trails (Painted directly onto Terrain Alphamap)

    private static void BuildTrailSegments(List<TrailSegment> segments)
    {
        // Main stem from Base North Gate (0, -119.5) to Central Forest Crossroads (0, -34)
        AddTrailPolyline(segments, new[]
        {
            new Vector2(0f, -119.5f),
            new Vector2(2f, -78f),
            new Vector2(0f, -34f)
        });

        // Left branch -> Swamp (-45, -45)
        AddTrailPolyline(segments, new[]
        {
            new Vector2(0f, -34f),
            new Vector2(-20f, -40f),
            new Vector2(-30f, -43f)
        });

        // Left branch -> Old Sawmill (-105, 10)
        AddTrailPolyline(segments, new[]
        {
            new Vector2(0f, -34f),
            new Vector2(-36f, -14f),
            new Vector2(-72f, 0f),
            new Vector2(-91f, 8f)
        });

        // North-West branch -> Ranger Station (-75, 95)
        AddTrailPolyline(segments, new[]
        {
            new Vector2(-36f, -14f),
            new Vector2(-50f, 34f),
            new Vector2(-65f, 70f),
            new Vector2(-72f, 83f)
        });

        // Right branch -> Abandoned Village (95, -25)
        AddTrailPolyline(segments, new[]
        {
            new Vector2(0f, -34f),
            new Vector2(44f, -30f),
            new Vector2(76f, -26f)
        });

        // North-East branch -> Military Bunker (105, 70) entrance (south side Z ~ 63)
        AddTrailPolyline(segments, new[]
        {
            new Vector2(44f, -30f),
            new Vector2(68f, 16f),
            new Vector2(92f, 48f),
            new Vector2(105f, 64f)
        });
    }

    private static void AddTrailPolyline(List<TrailSegment> segments, Vector2[] waypoints)
    {
        for (int i = 0; i < waypoints.Length - 1; i++)
        {
            segments.Add(new TrailSegment
            {
                A = waypoints[i],
                B = waypoints[i + 1],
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

        // Foreman Tool Shack & lived-in props
        BuildSimpleBuilding("ForemanShack", root, new Vector3(4.5f, 0f, 9.5f), 180f, 4.6f, 3.2f, 4.0f, 1.6f, palette.WoodOld, palette.RoofRust, palette.WoodPlanks, palette, addInteriorCover: false, addChimneyAndWindows: true);
        PlaceLocationProp("Sawmill_Barrel_01", root, AssetLibraryUtility.AssetCategory.MetalBarrel, new Vector3(-5.2f, 0f, -2.5f), 15f, 0.96f, palette.RoofRust, palette.MetalDark, true);
        PlaceLocationProp("Sawmill_Barrel_02", root, AssetLibraryUtility.AssetCategory.MetalBarrel, new Vector3(-4.4f, 0f, -2.7f), -30f, 0.96f, palette.MetalDark, palette.RoofRust, true);
        PlaceLocationProp("Sawmill_Crate_01", root, AssetLibraryUtility.AssetCategory.WoodenCrate, new Vector3(5.6f, 0f, -2.6f), 12f, 0.92f, palette.WoodPlanks, palette.WoodOld, true);
        PlaceLocationProp("Sawmill_Lantern", root, AssetLibraryUtility.AssetCategory.CampLantern, new Vector3(5.6f, 0.92f, -2.6f), 0f, 0.36f, palette.MetalDark, palette.WindowAmberLit, false);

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
        PlaceLocationProp("Square_Crate_01", square, AssetLibraryUtility.AssetCategory.WoodenCrate, new Vector3(2.4f, 0f, -1.2f), 18f, 0.92f, palette.WoodPlanks, palette.WoodOld, true);
        PlaceLocationProp("Square_Barrel_01", square, AssetLibraryUtility.AssetCategory.MetalBarrel, new Vector3(-2.6f, 0f, 1.4f), 32f, 0.96f, palette.RoofRust, palette.MetalDark, true);
        PlaceLocationProp("Square_Lantern", square, AssetLibraryUtility.AssetCategory.CampLantern, new Vector3(0f, 1.12f, 0.55f), 0f, 0.36f, palette.MetalDark, palette.WindowAmberLit, false);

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

        // Storage crates & barrels beneath watchtower
        PlaceLocationProp("Tower_SupplyCrate", tower, AssetLibraryUtility.AssetCategory.WoodenCrate, new Vector3(-0.8f, 0f, 0.8f), 12f, 0.95f, palette.LootCrate, palette.WoodOld, true);
        PlaceLocationProp("Tower_Barrel", tower, AssetLibraryUtility.AssetCategory.MetalBarrel, new Vector3(1.1f, 0f, 1.0f), -25f, 0.96f, palette.RoofRust, palette.MetalDark, true);
        PlaceLocationProp("Tower_Lantern", tower, AssetLibraryUtility.AssetCategory.CampLantern, new Vector3(-0.8f, 0.95f, 0.8f), 0f, 0.36f, palette.MetalDark, palette.WindowAmberLit, false);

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
        Terrain terrain,
        ForestPalette palette,
        List<LootSpawnPoint> lootSpawns,
        List<ExclusionCircle> exclusions)
    {
        Transform root = CreateEmpty("Location_Swamp", parent);
        root.localPosition = SwampPos;
        exclusions.Add(new ExclusionCircle { Center = new Vector2(SwampPos.x, SwampPos.z), Radius = 25f });

        // Murky mud/water plane sitting at exact world Y = 4.65m inside the carved Terrain depression
        float waterLocalY = SwampWaterSurfaceY - SwampPos.y; // -0.35m -> world Y = 4.65m
        GameObject waterPlane = CreatePrimitive(
            PrimitiveType.Cube,
            "SwampWaterSurface",
            root,
            new Vector3(0f, waterLocalY, 0f),
            new Vector3(34f, 0.04f, 28f),
            palette.SwampMud,
            keepCollider: false);
        waterPlane.isStatic = true;

        // Debris, half-submerged wreckage, dead trunks, stepping logs sampled to Terrain basin floor
        Transform debris = CreateEmpty("SwampDebris", root);
        float SampleLocalY(float lx, float lz)
        {
            return SampleTerrainY(terrain, new Vector2(SwampPos.x + lx, SwampPos.z + lz)) - SwampPos.y;
        }

        GameObject wreckBody = CreatePrimitive(PrimitiveType.Cube, "SunkenWreck_Hull", debris, new Vector3(-5.5f, SampleLocalY(-5.5f, -3.0f) + 0.35f, -3.0f), new Vector3(4.2f, 1.4f, 2.2f), palette.RoofRust, true);
        wreckBody.transform.localRotation = Quaternion.Euler(11f, 32f, -9f);
        wreckBody.isStatic = true;

        GameObject sunkenShackWall = CreatePrimitive(PrimitiveType.Cube, "CollapsedShack_Wall", debris, new Vector3(7.5f, SampleLocalY(7.5f, 3.5f) + 0.28f, 3.5f), new Vector3(3.8f, 0.3f, 2.6f), palette.WoodOld, true);
        sunkenShackWall.transform.localRotation = Quaternion.Euler(-16f, -24f, 8f);
        sunkenShackWall.isStatic = true;

        GameObject fallenLog1 = CreatePrimitive(PrimitiveType.Cylinder, "FallenDeadTree_01", debris, new Vector3(1.5f, SampleLocalY(1.5f, -5.5f) + 0.22f, -5.5f), new Vector3(0.55f, 3.6f, 0.55f), palette.TreeTrunk, true);
        fallenLog1.transform.localRotation = Quaternion.Euler(84f, 28f, 0f);
        fallenLog1.isStatic = true;

        GameObject fallenLog2 = CreatePrimitive(PrimitiveType.Cylinder, "FallenDeadTree_02", debris, new Vector3(-8.0f, SampleLocalY(-8.0f, 5.0f) + 0.20f, 5.0f), new Vector3(0.45f, 3.0f, 0.45f), palette.TreeTrunk, true);
        fallenLog2.transform.localRotation = Quaternion.Euler(86f, -55f, 0f);
        fallenLog2.isStatic = true;

        CreateStaticCube("Swamp_Crate_01", debris, new Vector3(4.2f, SampleLocalY(4.2f, -1.5f) + 0.38f, -1.5f), new Vector3(1.1f, 0.8f, 1.1f), palette.WoodPlanks);
        CreateStaticCube("Swamp_Crate_02", debris, new Vector3(-2.0f, SampleLocalY(-2.0f, 4.2f) + 0.34f, 4.2f), new Vector3(0.95f, 0.7f, 0.95f), palette.MetalDark);

        // Eerie low-hanging swamp mist & drifting bioluminescent spore particles
        CreateSwampMistAndSporeParticles(root, waterLocalY + 0.35f);

        // SwampZone trigger volume (slows player & emits werewolf noise)
        GameObject triggerObj = new GameObject("SwampZone");
        triggerObj.transform.SetParent(root, false);
        triggerObj.transform.localPosition = new Vector3(0f, 1.4f, 0f);

        BoxCollider triggerBox = triggerObj.AddComponent<BoxCollider>();
        triggerBox.isTrigger = true;
        triggerBox.size = new Vector3(32f, 4.0f, 26f);

        SwampZone swampZone = triggerObj.AddComponent<SwampZone>();
        SerializedObject so = new SerializedObject(swampZone);
        so.FindProperty("playerSlowMultiplier").floatValue = 0.5f;
        so.FindProperty("noiseRadius").floatValue = 35f;
        so.FindProperty("noiseEmitInterval").floatValue = 1.25f;
        so.FindProperty("logNoiseEvents").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(swampZone);

        // 3 Rare Loot Spawn Points amid swamp debris (resting slightly above mud/water surface for visibility)
        float loot1Y = Mathf.Max(SampleLocalY(-3.5f, -2.2f), waterLocalY + 0.04f);
        float loot2Y = Mathf.Max(SampleLocalY(5.4f, 2.2f), waterLocalY + 0.04f);
        float loot3Y = Mathf.Max(SampleLocalY(-6.2f, 5.5f), waterLocalY + 0.04f);
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Swamp_01", root, new Vector3(-3.5f, loot1Y, -2.2f), 25f, LootRarity.Rare, "Swamp"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Swamp_02", root, new Vector3(5.4f, loot2Y, 2.2f), -40f, LootRarity.Rare, "Swamp"));
        lootSpawns.Add(CreateLootSpawnPoint("LootSpawn_Swamp_03", root, new Vector3(-6.2f, loot3Y, 5.5f), 110f, LootRarity.Rare, "Swamp"));
    }

    private static void CreateBank(string name, Transform parent, Vector3 pos, Vector3 scale, float yRot, Material mat)
    {
        GameObject bank = CreatePrimitive(PrimitiveType.Cube, name, parent, pos, scale, mat, true);
        bank.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        bank.isStatic = true;
    }

    private static void PlaceLocationProp(
        string name,
        Transform parent,
        AssetLibraryUtility.AssetCategory category,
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

        GameObject modelPrefab = AssetLibraryUtility.FindBestModelAsset(category);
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

    private static void CreateSwampMistAndSporeParticles(Transform parent, float localY)
    {
        // Low drifting swamp mist layer
        GameObject mistObj = new GameObject("SwampMistVFX");
        mistObj.transform.SetParent(parent, false);
        mistObj.transform.localPosition = new Vector3(0f, localY, 0f);

        ParticleSystem mistPs = mistObj.AddComponent<ParticleSystem>();
        var mMain = mistPs.main;
        mMain.loop = true;
        mMain.playOnAwake = true;
        mMain.duration = 6f;
        mMain.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        mMain.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        mMain.startSize = new ParticleSystem.MinMaxCurve(3.2f, 6.4f);
        mMain.startColor = new Color(0.24f, 0.44f, 0.42f, 0.16f);
        mMain.gravityModifier = -0.005f;
        mMain.maxParticles = 60;

        var mEm = mistPs.emission;
        mEm.rateOverTime = 7f;

        var mShape = mistPs.shape;
        mShape.shapeType = ParticleSystemShapeType.Box;
        mShape.scale = new Vector3(26f, 0.6f, 22f);

        ParticleSystemRenderer mRend = mistObj.GetComponent<ParticleSystemRenderer>();
        if (mRend != null)
        {
            mRend.sharedMaterial = StylizedTextureUtility.GetOrCreateParticleMaterial(
                "Mat_Particle_SwampMist",
                new Color(0.32f, 0.54f, 0.50f, 0.24f),
                additive: false);
        }

        // Eerie teal glowing spores rising from the swamp
        GameObject sporeObj = new GameObject("SwampSporesVFX");
        sporeObj.transform.SetParent(parent, false);
        sporeObj.transform.localPosition = new Vector3(0f, localY + 0.5f, 0f);

        ParticleSystem sporePs = sporeObj.AddComponent<ParticleSystem>();
        var sMain = sporePs.main;
        sMain.loop = true;
        sMain.playOnAwake = true;
        sMain.duration = 5f;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        sMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.22f, 0.92f, 0.78f, 0.75f),
            new Color(0.45f, 0.96f, 0.58f, 0.65f));
        sMain.gravityModifier = -0.02f;
        sMain.maxParticles = 90;

        var sEm = sporePs.emission;
        sEm.rateOverTime = 14f;

        var sShape = sporePs.shape;
        sShape.shapeType = ParticleSystemShapeType.Box;
        sShape.scale = new Vector3(28f, 1.4f, 24f);

        ParticleSystemRenderer sRend = sporeObj.GetComponent<ParticleSystemRenderer>();
        if (sRend != null)
        {
            sRend.sharedMaterial = StylizedTextureUtility.GetOrCreateParticleMaterial(
                "Mat_Particle_SwampSpore",
                new Color(0.25f, 0.95f, 0.80f, 0.9f),
                additive: true);
        }
    }

    private static void BuildTrailSignposts(
        Transform parent,
        Terrain terrain,
        ForestPalette palette,
        List<ExclusionCircle> exclusions)
    {
        Transform signsRoot = CreateEmpty("TrailSignposts", parent);

        CreateSignpost(
            "Signpost_BaseExit",
            signsRoot,
            terrain,
            new Vector2(3.8f, -114f),
            palette,
            exclusions,
            new[]
            {
                ("РОЗВИЛКА ЛІСУ", 0f),
                ("БАЗА", 180f)
            });

        CreateSignpost(
            "Signpost_CentralCrossroads",
            signsRoot,
            terrain,
            new Vector2(3.6f, -31.5f),
            palette,
            exclusions,
            new[]
            {
                ("БОЛОТО / ЛІСОПИЛКА", -75f),
                ("СЕЛИЩЕ / БУНКЕР", 82f),
                ("БАЗА", 180f)
            });

        CreateSignpost(
            "Signpost_WestFork",
            signsRoot,
            terrain,
            new Vector2(-33.5f, -11.5f),
            palette,
            exclusions,
            new[]
            {
                ("ЛІСОПИЛКА", -68f),
                ("СТАНЦІЯ ЛІСНИКА", -15f)
            });

        CreateSignpost(
            "Signpost_EastFork",
            signsRoot,
            terrain,
            new Vector2(42.5f, -26.5f),
            palette,
            exclusions,
            new[]
            {
                ("СЕЛИЩЕ", 85f),
                ("БУНКЕР", 28f)
            });
    }

    private static void CreateSignpost(
        string name,
        Transform parent,
        Terrain terrain,
        Vector2 xz,
        ForestPalette palette,
        List<ExclusionCircle> exclusions,
        (string label, float yawDeg)[] boards)
    {
        float y = SampleTerrainY(terrain, xz);
        Transform postRoot = CreateEmpty(name, parent);
        postRoot.position = new Vector3(xz.x, y, xz.y);
        exclusions.Add(new ExclusionCircle { Center = xz, Radius = 2.8f });

        // Vertical wooden post
        CreateStaticCube("Post", postRoot, new Vector3(0f, 1.35f, 0f), new Vector3(0.18f, 2.7f, 0.18f), palette.WoodOld);

        for (int i = 0; i < boards.Length; i++)
        {
            float boardY = 2.38f - i * 0.40f;
            Transform boardPivot = CreateEmpty($"SignBoard_{i + 1}", postRoot);
            boardPivot.localPosition = new Vector3(0f, boardY, 0f);
            boardPivot.localRotation = Quaternion.Euler(0f, boards[i].yawDeg, 0f);

            // Wooden plank pointing along local +Z
            CreatePrimitive(PrimitiveType.Cube, "Plank", boardPivot, new Vector3(0f, 0f, 0.42f), new Vector3(0.06f, 0.28f, 0.96f), palette.WoodPlanks, keepCollider: false).isStatic = true;

            // Readable 3D TMP labels on both sides of the wooden arrow plank
            CreateSignLabel(boardPivot, boards[i].label, new Vector3(0.036f, 0f, 0.42f), Quaternion.Euler(0f, 90f, 0f));
            CreateSignLabel(boardPivot, boards[i].label, new Vector3(-0.036f, 0f, 0.42f), Quaternion.Euler(0f, -90f, 0f));
        }
    }

    private static void CreateSignLabel(Transform parent, string text, Vector3 localPos, Quaternion localRot)
    {
        GameObject textObj = new GameObject("Label");
        textObj.transform.SetParent(parent, false);
        textObj.transform.localPosition = localPos;
        textObj.transform.localRotation = localRot;

        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 1.35f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.96f, 0.88f, 0.68f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(0.92f, 0.26f);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.6f;
        tmp.fontSizeMax = 1.4f;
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

        // Walkable concrete descent ramp from Terrain surface (local Y=0.02, Z=-4.0) down through Terrain Hole to underground floor (local Y=-4.0, Z=+6.0)
        Transform descent = CreateEmpty("BunkerDescent", root);
        CreateStaticCube("Entrance_ThresholdPad", descent, new Vector3(0f, -0.10f, -4.45f), new Vector3(4.2f, 0.24f, 1.2f), palette.ConcreteDark);
        CreateWalkableRamp("Descent_Ramp", descent, new Vector3(0f, 0.02f, -4.0f), new Vector3(0f, -4.0f, 6.0f), 3.6f, palette.ConcreteDark);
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
        Terrain terrain,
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

        List<GameObject> pineModels = AssetLibraryUtility.FindAllModelAssets(AssetLibraryUtility.AssetCategory.PineTree);
        List<GameObject> deciduousModels = AssetLibraryUtility.FindAllModelAssets(AssetLibraryUtility.AssetCategory.DeciduousTree);
        List<GameObject> rockModels = AssetLibraryUtility.FindAllModelAssets(AssetLibraryUtility.AssetCategory.Rock);

        // Prefer Plane_Tree (mottled light bark) for foreground birch/sycamore groves
        GameObject planeTreeModel = null;
        for (int i = 0; i < deciduousModels.Count; i++)
        {
            if (deciduousModels[i] != null && deciduousModels[i].name.IndexOf("Plane", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                planeTreeModel = deciduousModels[i];
                break;
            }
        }

        const float spawnLimit = HalfMapSize - 4f;

        // Pass 1: Dense Outer Perimeter Wall of Tall Dark Conifers (~185 real ZNS3D Pine_Tree prefabs)
        int perimeterTarget = 185;
        for (int attempt = 0; attempt < perimeterTarget * 20 && placedTrees.Count < perimeterTarget && pineModels.Count > 0; attempt++)
        {
            int edge = rng.Next(4);
            float x, z;
            switch (edge)
            {
                case 0: // North wall
                    x = NextRange(rng, -spawnLimit, spawnLimit);
                    z = NextRange(rng, 126f, spawnLimit);
                    break;
                case 1: // West wall
                    x = NextRange(rng, -spawnLimit, -126f);
                    z = NextRange(rng, -spawnLimit, spawnLimit);
                    break;
                case 2: // East wall
                    x = NextRange(rng, 126f, spawnLimit);
                    z = NextRange(rng, -spawnLimit, spawnLimit);
                    break;
                default: // South corners flanking Base
                    x = (rng.NextDouble() < 0.5 ? -1f : 1f) * NextRange(rng, 26f, spawnLimit);
                    z = NextRange(rng, -spawnLimit, -124f);
                    break;
            }

            Vector2 candidate = new Vector2(x, z);
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 2.0f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedTrees, 2.45f))
                continue;

            placedTrees.Add(candidate);
            float terrainY = SampleTerrainY(terrain, candidate);
            GameObject pinePrefab = pineModels[rng.Next(pineModels.Count)];
            CreateTree($"PerimeterPine_{placedTrees.Count:000}", treesRoot, candidate, terrainY, rng, isDeciduous: false, pinePrefab, tallBackdropSpruce: true, addTrunkCollider: false);
        }

        // Pass 2: Foreground Groves of Real 3D Deciduous Trees (ZNS3D Plane_Tree & Oak_Tree, ~175 trees) along Base approach & trails
        int birchTarget = placedTrees.Count + 175;
        int groveCenters = 34;
        for (int g = 0; g < groveCenters && placedTrees.Count < birchTarget && deciduousModels.Count > 0; g++)
        {
            Vector2 groveCenter;
            if (trails.Count > 0 && g < 26)
            {
                TrailSegment seg = trails[rng.Next(trails.Count)];
                Vector2 along = Vector2.Lerp(seg.A, seg.B, NextRange(rng, 0.06f, 0.94f));
                Vector2 dir = (seg.B - seg.A).normalized;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                groveCenter = along + perp * (side * NextRange(rng, 5.5f, 15.0f));
            }
            else
            {
                groveCenter = new Vector2(NextRange(rng, -48f, 48f), NextRange(rng, -110f, -40f));
            }

            int treesInGrove = rng.Next(4, 8);
            for (int k = 0; k < treesInGrove * 5 && treesInGrove > 0 && placedTrees.Count < birchTarget; k++)
            {
                float ang = NextRange(rng, 0f, Mathf.PI * 2f);
                float rad = NextRange(rng, 0.8f, 6.2f);
                Vector2 candidate = groveCenter + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;

                if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                    continue;
                if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius - 1.5f, 2.0f, trails, locationExclusions))
                    continue;
                if (IsTooCloseToExisting(candidate, placedTrees, 2.35f))
                    continue;

                placedTrees.Add(candidate);
                treesInGrove--;
                float terrainY = SampleTerrainY(terrain, candidate);
                GameObject modelToUse = (planeTreeModel != null && rng.NextDouble() < 0.78)
                    ? planeTreeModel
                    : deciduousModels[rng.Next(deciduousModels.Count)];
                CreateTree($"DeciduousTree_{placedTrees.Count:000}", treesRoot, candidate, terrainY, rng, isDeciduous: true, modelToUse, tallBackdropSpruce: false, addTrunkCollider: true);
            }
        }

        // Pass 3: Dense Mid-Forest Canopy (~560+ real ZNS3D Pine_Tree / Plane_Tree / Oak_Tree up to TargetTreeCount = 920)
        int maxTreeAttempts = TargetTreeCount * 18;
        for (int attempt = 0; attempt < maxTreeAttempts && placedTrees.Count < TargetTreeCount; attempt++)
        {
            float x = NextRange(rng, -spawnLimit, spawnLimit);
            float z = NextRange(rng, -spawnLimit, spawnLimit);
            Vector2 candidate = new Vector2(x, z);

            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 2.15f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, MinTreeSpacing))
                continue;

            bool useDeciduous = deciduousModels.Count > 0 && (pineModels.Count == 0 || rng.NextDouble() < 0.22);
            GameObject modelPrefab = useDeciduous
                ? deciduousModels[rng.Next(deciduousModels.Count)]
                : (pineModels.Count > 0 ? pineModels[rng.Next(pineModels.Count)] : null);

            if (modelPrefab == null)
                break;

            placedTrees.Add(candidate);
            float terrainY = SampleTerrainY(terrain, candidate);
            string treeLabel = useDeciduous ? $"DeciduousTree_{placedTrees.Count:000}" : $"PineTree_{placedTrees.Count:000}";
            CreateTree(treeLabel, treesRoot, candidate, terrainY, rng, useDeciduous, modelPrefab, tallBackdropSpruce: false, addTrunkCollider: true);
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
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 1.5f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) || IsTooCloseToExisting(candidate, placedRocks, 4.2f))
                continue;

            placedRocks.Add(candidate);
            CreateRockCluster($"RockCluster_{placedRocks.Count:00}", rocksRoot, candidate, SampleTerrainY(terrain, candidate), rng, palette.MossyRock, rockModels);
        }

        // Remaining mossy rock clusters scattered across forest floor & northern rocky slopes
        for (int attempt = 0; attempt < maxRockAttempts && placedRocks.Count < TargetRockCount; attempt++)
        {
            float x = NextRange(rng, -spawnLimit, spawnLimit);
            float z = NextRange(rng, -spawnLimit, spawnLimit);
            Vector2 candidate = new Vector2(x, z);

            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 1.6f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) || IsTooCloseToExisting(candidate, placedRocks, 3.8f))
                continue;

            placedRocks.Add(candidate);
            CreateRockCluster($"RockCluster_{placedRocks.Count:00}", rocksRoot, candidate, SampleTerrainY(terrain, candidate), rng, palette.MossyRock, rockModels);
        }
    }

    private static void BuildFernsAndDebris(
        Transform envRoot,
        Terrain terrain,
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

        List<GameObject> grassModels = AssetLibraryUtility.FindAllModelAssets(AssetLibraryUtility.AssetCategory.GrassFern);
        GameObject shrubModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.Shrub);
        GameObject fallenLogModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.FallenMossyLog);
        GameObject fenceModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.WoodenFence);
        GameObject cartModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.OldCart);

        // 1. Dense 3D ZNS3D fern & grass tufts (780 clusters lining every trail & around tree trunks, non-colliding)
        const int targetFerns = 780;
        List<Vector2> placedFerns = new List<Vector2>(targetFerns);

        int trailFernTarget = 320;
        for (int attempt = 0; attempt < trailFernTarget * 14 && placedFerns.Count < trailFernTarget && trails.Count > 0; attempt++)
        {
            TrailSegment seg = trails[rng.Next(trails.Count)];
            float t = NextRange(rng, 0.02f, 0.98f);
            Vector2 along = Vector2.Lerp(seg.A, seg.B, t);
            Vector2 dir = (seg.B - seg.A).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            float offset = seg.HalfWidth + NextRange(rng, 0.45f, 5.6f);
            Vector2 candidate = along + perp * (side * offset);

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius - 2f, 0.35f, trails, locationExclusions))
                continue;

            placedFerns.Add(candidate);
            CreateFernBush($"GrassFern_{placedFerns.Count:000}", fernsRoot, candidate, SampleTerrainY(terrain, candidate), rng, palette.FernGreen, grassModels);
        }

        for (int attempt = 0; attempt < targetFerns * 10 && placedFerns.Count < targetFerns; attempt++)
        {
            Vector2 candidate;
            if (placedTrees.Count > 0 && rng.NextDouble() < 0.76)
            {
                Vector2 tree = placedTrees[rng.Next(placedTrees.Count)];
                float ang = NextRange(rng, 0f, Mathf.PI * 2f);
                candidate = tree + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * NextRange(rng, 0.7f, 3.4f);
            }
            else
            {
                candidate = new Vector2(NextRange(rng, -spawnLimit, spawnLimit), NextRange(rng, -spawnLimit, spawnLimit));
            }

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius - 2f, 0.45f, trails, locationExclusions))
                continue;

            placedFerns.Add(candidate);
            CreateFernBush($"GrassFern_{placedFerns.Count:000}", fernsRoot, candidate, SampleTerrainY(terrain, candidate), rng, palette.FernGreen, grassModels);
        }

        // 2. Wild non-interactive ZNS3D undergrowth shrubs (210 low bushes around trees & trail shoulders, zero primitive spheres!)
        Transform wildShrubsRoot = CreateEmpty("UndergrowthShrubs", envRoot);
        const int targetWildShrubs = 210;
        List<Vector2> placedShrubs = new List<Vector2>(targetWildShrubs);
        for (int attempt = 0; attempt < targetWildShrubs * 16 && placedShrubs.Count < targetWildShrubs && shrubModel != null; attempt++)
        {
            Vector2 candidate;
            if (trails.Count > 0 && rng.NextDouble() < 0.42)
            {
                TrailSegment seg = trails[rng.Next(trails.Count)];
                Vector2 along = Vector2.Lerp(seg.A, seg.B, NextRange(rng, 0.04f, 0.96f));
                Vector2 dir = (seg.B - seg.A).normalized;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                candidate = along + perp * (side * (seg.HalfWidth + NextRange(rng, 1.4f, 6.2f)));
            }
            else if (placedTrees.Count > 0 && rng.NextDouble() < 0.65)
            {
                Vector2 tree = placedTrees[rng.Next(placedTrees.Count)];
                float ang = NextRange(rng, 0f, Mathf.PI * 2f);
                candidate = tree + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * NextRange(rng, 1.4f, 4.2f);
            }
            else
            {
                candidate = new Vector2(NextRange(rng, -spawnLimit, spawnLimit), NextRange(rng, -spawnLimit, spawnLimit));
            }

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius - 1.5f, 1.15f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedShrubs, 2.8f))
                continue;

            placedShrubs.Add(candidate);
            GameObject shrubObj = new GameObject($"WildShrub_{placedShrubs.Count:000}");
            shrubObj.transform.SetParent(wildShrubsRoot, false);
            shrubObj.transform.localPosition = new Vector3(candidate.x, SampleTerrainY(terrain, candidate) - 0.06f, candidate.y);
            shrubObj.transform.localRotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
            shrubObj.isStatic = true;

            float shHeight = NextRange(rng, 0.68f, 1.45f);
            AssetLibraryUtility.InstantiateNormalizedByHeight(shrubModel, shrubObj.transform, "Visual", shHeight, 0f, stripInternalColliders: true);
        }

        // 3. Fallen mossy logs & broken branches across the damp forest floor (125 logs/branches)
        Transform logsRoot = CreateEmpty("FallenMossyLogs", envRoot);
        const int targetLogs = 125;
        List<Vector2> placedLogs = new List<Vector2>(targetLogs);
        for (int attempt = 0; attempt < targetLogs * 20 && placedLogs.Count < targetLogs; attempt++)
        {
            Vector2 candidate;
            if (placedTrees.Count > 0 && rng.NextDouble() < 0.65)
            {
                Vector2 tree = placedTrees[rng.Next(placedTrees.Count)];
                float ang = NextRange(rng, 0f, Mathf.PI * 2f);
                candidate = tree + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * NextRange(rng, 1.6f, 4.8f);
            }
            else
            {
                candidate = new Vector2(NextRange(rng, -spawnLimit, spawnLimit), NextRange(rng, -spawnLimit, spawnLimit));
            }

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius + 1f, 2.2f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedTrees, 1.6f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.0f) ||
                IsTooCloseToExisting(candidate, placedLogs, 5.5f))
                continue;

            placedLogs.Add(candidate);
            CreateFallenMossyLog($"FallenLog_{placedLogs.Count:000}", logsRoot, candidate, SampleTerrainY(terrain, candidate), rng, palette, fallenLogModel);
        }

        fernsCreated = placedFerns.Count + placedShrubs.Count;

        // 2. Atmospheric debris: tilted wooden fences & old wooden carts along trails & location approaches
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
            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius + 2f, 2.2f, trails, locationExclusions))
                continue;
            if (IsTooCloseToExisting(candidate, placedTrees, 2.8f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.8f) ||
                IsTooCloseToExisting(candidate, placedDebris, 11.0f))
                continue;

            placedDebris.Add(candidate);
            float alignYaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + NextRange(rng, -22f, 22f);
            float terrainY = SampleTerrainY(terrain, candidate);

            if (placedDebris.Count % 3 == 0)
                CreateOldWoodenCart($"OldCart_{placedDebris.Count:00}", debrisRoot, candidate, terrainY, alignYaw, rng, palette, cartModel);
            else
                CreateTiltedWoodenFence($"TiltedFence_{placedDebris.Count:00}", debrisRoot, candidate, terrainY, alignYaw, rng, palette, fenceModel);
        }

        debrisCreated = placedDebris.Count + placedLogs.Count;
    }

    private static void CreateFallenMossyLog(
        string name,
        Transform parent,
        Vector2 xz,
        float groundY,
        System.Random rng,
        ForestPalette palette,
        GameObject logModel)
    {
        Transform logRoot = CreateEmpty(name, parent);
        logRoot.localPosition = new Vector3(xz.x, groundY - 0.08f, xz.y);
        logRoot.localRotation = Quaternion.Euler(NextRange(rng, -4f, 4f), NextRange(rng, 0f, 360f), NextRange(rng, -3f, 3f));
        logRoot.gameObject.isStatic = true;

        float scale = NextRange(rng, 0.85f, 1.35f);
        if (logModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(
                logModel,
                logRoot,
                "Visual",
                new Vector3(0.65f * scale, 0.55f * scale, 3.6f * scale),
                Vector3.zero,
                alignBottomToTargetY: true,
                stripInternalColliders: true);

            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.TreeTrunk, new Dictionary<string, Material>
            {
                { "bark", palette.TreeTrunk },
                { "moss", palette.MossyRock }
            });
        }
        else
        {
            GameObject log = CreatePrimitive(PrimitiveType.Cylinder, "Log", logRoot, new Vector3(0f, 0.22f, 0f), new Vector3(0.45f * scale, 1.7f * scale, 0.45f * scale), palette.TreeTrunk, keepCollider: false);
            log.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            log.isStatic = true;
        }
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

    private static void CreateFernBush(string name, Transform parent, Vector2 xz, float groundY, System.Random rng, Material fernMat, List<GameObject> grassModels)
    {
        Transform fernRoot = CreateEmpty(name, parent);
        fernRoot.localPosition = new Vector3(xz.x, groundY - 0.04f, xz.y);
        fernRoot.localRotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);

        if (grassModels != null && grassModels.Count > 0)
        {
            GameObject grassPrefab = grassModels[rng.Next(grassModels.Count)];
            float targetHeight = NextRange(rng, 0.50f, 1.05f);
            AssetLibraryUtility.InstantiateNormalizedByHeight(
                grassPrefab,
                fernRoot,
                "Visual",
                targetHeight,
                bottomOffsetY: 0f,
                stripInternalColliders: true);
            return;
        }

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

    private static void CreateTiltedWoodenFence(string name, Transform parent, Vector2 xz, float groundY, float yRot, System.Random rng, ForestPalette palette, GameObject fenceModel)
    {
        Transform fenceRoot = CreateEmpty(name, parent);
        fenceRoot.localPosition = new Vector3(xz.x, groundY - 0.06f, xz.y);
        fenceRoot.localRotation = Quaternion.Euler(NextRange(rng, -4f, 4f), yRot, NextRange(rng, -12f, 12f));

        if (fenceModel != null)
        {
            BoxCollider col = fenceRoot.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(0.35f, 1.1f, 2.6f);
            AssetLibraryUtility.InstantiateNormalizedVisual(fenceModel, fenceRoot, "Visual", new Vector3(0.45f, 1.15f, 2.7f), Vector3.zero, alignBottomToTargetY: true, stripInternalColliders: true);
            return;
        }

        CreateStaticCube("Post_A", fenceRoot, new Vector3(0f, 0.55f, -1.2f), new Vector3(0.16f, 1.15f, 0.16f), palette.WoodOld);
        CreateStaticCube("Post_B", fenceRoot, new Vector3(0f, 0.50f, 1.2f), new Vector3(0.16f, 1.05f, 0.16f), palette.WoodOld);

        GameObject topRail = CreatePrimitive(PrimitiveType.Cube, "Rail_Top", fenceRoot, new Vector3(0f, 0.86f, 0f), new Vector3(0.10f, 0.12f, 2.75f), palette.WoodPlanks, keepCollider: false);
        topRail.transform.localRotation = Quaternion.Euler(NextRange(rng, -6f, 6f), 0f, 0f);
        topRail.isStatic = true;

        GameObject botRail = CreatePrimitive(PrimitiveType.Cube, "Rail_Bottom", fenceRoot, new Vector3(0f, 0.44f, 0f), new Vector3(0.10f, 0.12f, 2.65f), palette.WoodOld, keepCollider: false);
        botRail.transform.localRotation = Quaternion.Euler(NextRange(rng, -5f, 5f), 0f, 0f);
        botRail.isStatic = true;
    }

    private static void CreateOldWoodenCart(string name, Transform parent, Vector2 xz, float groundY, float yRot, System.Random rng, ForestPalette palette, GameObject cartModel)
    {
        Transform cartRoot = CreateEmpty(name, parent);
        cartRoot.localPosition = new Vector3(xz.x, groundY - 0.04f, xz.y);
        cartRoot.localRotation = Quaternion.Euler(NextRange(rng, -5f, 5f), yRot, NextRange(rng, -8f, 8f));

        if (cartModel != null)
        {
            BoxCollider col = cartRoot.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(1.4f, 1.0f, 2.2f);
            AssetLibraryUtility.InstantiateNormalizedVisual(cartModel, cartRoot, "Visual", new Vector3(1.5f, 1.1f, 2.4f), Vector3.zero, alignBottomToTargetY: true, stripInternalColliders: true);
            return;
        }

        CreateStaticCube("Cart_Bed", cartRoot, new Vector3(0f, 0.52f, 0f), new Vector3(1.25f, 0.18f, 2.1f), palette.WoodOld);
        CreatePrimitive(PrimitiveType.Cube, "Cart_SideL", cartRoot, new Vector3(-0.60f, 0.82f, 0f), new Vector3(0.08f, 0.46f, 2.08f), palette.WoodPlanks, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Cart_SideR", cartRoot, new Vector3(0.60f, 0.82f, 0f), new Vector3(0.08f, 0.46f, 2.08f), palette.WoodPlanks, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Cart_Front", cartRoot, new Vector3(0f, 0.82f, 1.02f), new Vector3(1.24f, 0.46f, 0.08f), palette.WoodPlanks, false).isStatic = true;

        CreatePrimitive(PrimitiveType.Cube, "Shaft_L", cartRoot, new Vector3(-0.40f, 0.34f, 1.65f), new Vector3(0.09f, 0.09f, 1.35f), palette.WoodOld, false).isStatic = true;
        CreatePrimitive(PrimitiveType.Cube, "Shaft_R", cartRoot, new Vector3(0.40f, 0.34f, 1.65f), new Vector3(0.09f, 0.09f, 1.35f), palette.WoodOld, false).isStatic = true;

        GameObject wheelL = CreatePrimitive(PrimitiveType.Cylinder, "Wheel_Left", cartRoot, new Vector3(-0.72f, 0.46f, -0.15f), new Vector3(0.88f, 0.08f, 0.88f), palette.RoofRust, false);
        wheelL.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        wheelL.isStatic = true;

        GameObject wheelR = CreatePrimitive(PrimitiveType.Cylinder, "Wheel_Right", cartRoot, new Vector3(0.72f, 0.46f, -0.15f), new Vector3(0.88f, 0.08f, 0.88f), palette.RoofRust, false);
        wheelR.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        wheelR.isStatic = true;
    }

    private static int BuildBerryBushes(
        Transform envRoot,
        Terrain terrain,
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

            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 0.85f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.0f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.0f) ||
                IsTooCloseToExisting(candidate, placedBushes, 7.5f))
                continue;

            placedBushes.Add(candidate);
            SpawnBerryBushInstance(bushesRoot, berryBushPrefab, candidate, SampleTerrainY(terrain, candidate), placedBushes.Count, rng);
        }

        // 2. Place remaining berry bushes along forest edges & clearings
        int clearingAttempts = TargetBerryBushCount * 30;
        for (int attempt = 0; attempt < clearingAttempts && placedBushes.Count < TargetBerryBushCount; attempt++)
        {
            Vector2 candidate = new Vector2(NextRange(rng, -spawnLimit, spawnLimit), NextRange(rng, -spawnLimit, spawnLimit));

            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 1.1f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 2.2f) ||
                IsTooCloseToExisting(candidate, placedRocks, 2.2f) ||
                IsTooCloseToExisting(candidate, placedBushes, 8.5f))
                continue;

            placedBushes.Add(candidate);
            SpawnBerryBushInstance(bushesRoot, berryBushPrefab, candidate, SampleTerrainY(terrain, candidate), placedBushes.Count, rng);
        }

        return placedBushes.Count;
    }

    private static void SpawnBerryBushInstance(
        Transform parent,
        BerryBush prefab,
        Vector2 xz,
        float groundY,
        int index,
        System.Random rng)
    {
        GameObject bushObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
        bushObj.name = $"BerryBush_{index:00}";
        bushObj.transform.position = new Vector3(xz.x, groundY - 0.05f, xz.y);
        bushObj.transform.rotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
        float scale = NextRange(rng, 0.90f, 1.18f);
        bushObj.transform.localScale = Vector3.one * scale;
    }

    private static void BuildMushroomSpawnPoints(
        Transform envRoot,
        Terrain terrain,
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

        // 1. Forest mushrooms near placed trees (26 points, snapped to Terrain height)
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

            if (!IsValidPlacement(candidate, terrain, BaseExclusionRadius, 1.0f, trails, locationExclusions))
                continue;

            if (IsTooCloseToExisting(candidate, placedTrees, 1.15f) ||
                IsTooCloseToExisting(candidate, placedRocks, 1.7f) ||
                IsTooCloseToExisting(candidate, placedBushes, 1.8f) ||
                IsTooCloseToExisting(candidate, placedMushroomCoords, 6.2f))
                continue;

            placedMushroomCoords.Add(candidate);
            forestCreated++;
            float terrainY = SampleTerrainY(terrain, candidate);
            allMushroomSpawns.Add(CreateMushroomSpawnPoint(
                $"MushroomSpawn_Forest_{forestCreated:00}",
                mushroomsRoot,
                new Vector3(candidate.x, terrainY, candidate.y),
                MushroomBiomeType.Forest,
                "Forest"));
        }

        // 2. Swamp mushrooms along the damp shore & wet rim of Location_Swamp (10 points, kept above deep swamp water)
        Vector2 swampCenter = new Vector2(SwampPos.x, SwampPos.z);
        int swampCreated = 0;
        int swampAttempts = TargetSwampMushroomCount * 60;
        for (int attempt = 0; attempt < swampAttempts && swampCreated < TargetSwampMushroomCount; attempt++)
        {
            float angle = NextRange(rng, 0f, Mathf.PI * 2f);
            float radius = NextRange(rng, 17.5f, 29.5f);
            Vector2 candidate = swampCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            if (Mathf.Abs(candidate.x) > spawnLimit || Mathf.Abs(candidate.y) > spawnLimit)
                continue;

            if ((candidate - BasePosXZ).sqrMagnitude < BaseExclusionRadius * BaseExclusionRadius)
                continue;

            // Keep swamp mushrooms on damp muddy shoreline just above water surface (never submerged)
            float terrainY = SampleTerrainY(terrain, candidate);
            if (terrainY < SwampWaterSurfaceY + 0.06f)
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
                IsTooCloseToExisting(candidate, placedMushroomCoords, 5.0f))
                continue;

            placedMushroomCoords.Add(candidate);
            swampCreated++;
            allMushroomSpawns.Add(CreateMushroomSpawnPoint(
                $"MushroomSpawn_Swamp_{swampCreated:00}",
                mushroomsRoot,
                new Vector3(candidate.x, terrainY, candidate.y),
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
        Terrain terrain,
        float baseRadius,
        float trailPadding,
        List<TrailSegment> trails,
        List<ExclusionCircle> locationExclusions)
    {
        // Exclude Base_Prototype area centered at (0, -132)
        if ((point - BasePosXZ).sqrMagnitude < baseRadius * baseRadius)
            return false;

        // Exclude Swamp water surface (never spawn trees/rocks/bushes/mushrooms inside water)
        if (terrain != null && SampleTerrainY(terrain, point) < SwampWaterSurfaceY + 0.14f)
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

    private static void CreateTree(
        string name,
        Transform parent,
        Vector2 xz,
        float groundY,
        System.Random rng,
        bool isDeciduous,
        GameObject realModelPrefab,
        bool tallBackdropSpruce = false,
        bool addTrunkCollider = true)
    {
        // Strictly real 3D tree prefabs from Assets/ZNS3D — NO Sphere/Cylinder primitive trees!
        if (realModelPrefab == null)
            return;

        float yRot = NextRange(rng, 0f, 360f);
        float scaleMultiplier = NextRange(rng, 0.85f, 1.25f); // Requested 0.85-1.25 scale variation

        GameObject treeRoot = new GameObject(name);
        treeRoot.transform.SetParent(parent, false);
        // Slightly seat trunk root (-0.14m) into slope so tree base never floats on hills
        treeRoot.transform.localPosition = new Vector3(xz.x, groundY - 0.14f, xz.y);
        treeRoot.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
        treeRoot.isStatic = true;

        if (addTrunkCollider)
        {
            CapsuleCollider trunkCol = treeRoot.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 2.4f, 0f);
            trunkCol.radius = (isDeciduous ? 0.28f : 0.42f) * scaleMultiplier;
            trunkCol.height = 4.8f;
        }

        float baseReferenceHeight = tallBackdropSpruce ? 15.0f : (isDeciduous ? 10.6f : 13.0f);
        float targetHeight = baseReferenceHeight * scaleMultiplier;

        GameObject visual = AssetLibraryUtility.InstantiateNormalizedByHeight(
            realModelPrefab,
            treeRoot.transform,
            "Visual",
            targetHeight,
            bottomOffsetY: 0f,
            stripInternalColliders: true);

        if (visual != null && !tallBackdropSpruce)
        {
            WindSway sway = visual.AddComponent<WindSway>();
            SerializedObject swaySo = new SerializedObject(sway);
            swaySo.FindProperty("swayAngleDegrees").floatValue = isDeciduous ? 1.4f : 0.9f;
            swaySo.FindProperty("swaySpeed").floatValue = isDeciduous ? 1.2f : 0.9f;
            swaySo.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void CreateRockCluster(string name, Transform parent, Vector2 xz, float groundY, System.Random rng, Material mossyRockMat, List<GameObject> rockModels)
    {
        Transform cluster = CreateEmpty(name, parent);
        cluster.localPosition = new Vector3(xz.x, groundY - 0.08f, xz.y);
        cluster.localRotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);
        cluster.gameObject.isStatic = true;

        if (rockModels != null && rockModels.Count > 0)
        {
            float mainHeight = NextRange(rng, 0.75f, 1.65f);
            GameObject mainPrefab = rockModels[rng.Next(rockModels.Count)];
            GameObject mainVisual = AssetLibraryUtility.InstantiateNormalizedByHeight(
                mainPrefab,
                cluster,
                "Visual_MainRock",
                mainHeight,
                bottomOffsetY: 0f,
                stripInternalColliders: true);

            if (mainVisual != null)
            {
                SphereCollider col = cluster.gameObject.AddComponent<SphereCollider>();
                col.center = new Vector3(0f, mainHeight * 0.42f, 0f);
                col.radius = mainHeight * 0.62f;
            }

            int extraModelStones = rng.Next(1, 3);
            for (int i = 0; i < extraModelStones; i++)
            {
                float ang = NextRange(rng, 0f, Mathf.PI * 2f);
                float dist = mainHeight * NextRange(rng, 0.55f, 0.95f);
                float subHeight = mainHeight * NextRange(rng, 0.38f, 0.62f);

                Transform subHolder = CreateEmpty($"Visual_Stone_{i + 1}", cluster);
                subHolder.localPosition = new Vector3(Mathf.Cos(ang) * dist, -0.04f, Mathf.Sin(ang) * dist);
                subHolder.localRotation = Quaternion.Euler(0f, NextRange(rng, 0f, 360f), 0f);

                AssetLibraryUtility.InstantiateNormalizedByHeight(
                    rockModels[rng.Next(rockModels.Count)],
                    subHolder,
                    "Model",
                    subHeight,
                    bottomOffsetY: 0f,
                    stripInternalColliders: true);
            }

            return;
        }

        // Fallback mossy rock cluster if no 3D rock models exist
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
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.FuelCanister);

        FuelCanister existing = AssetDatabase.LoadAssetAtPath<FuelCanister>(FuelCanisterPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null && importedModel == null)
            return existing;

        // Build FuelCanister prefab: Root keeps BoxCollider + FuelCanister + NetworkIdentity; Visual holds 3D model or fallback
        GameObject tempRoot = new GameObject("FuelCanister");
        BoxCollider box = tempRoot.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.36f, 0.55f, 0.22f);

        tempRoot.AddComponent<NetworkIdentity>();

        Transform visual = CreateEmpty("Visual", tempRoot.transform);
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual, "Model", box.size, box.center, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, palette.CanisterRed, new Dictionary<string, Material>
            {
                { "cap", palette.MetalDark },
                { "handle", palette.MetalDark }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cube, "Body", visual, Vector3.zero, new Vector3(0.36f, 0.55f, 0.22f), palette.CanisterRed, keepCollider: false);
            CreatePrimitive(PrimitiveType.Cylinder, "Cap", visual, new Vector3(0.08f, 0.30f, 0f), new Vector3(0.09f, 0.055f, 0.08f), palette.MetalDark, keepCollider: false);
        }

        FuelCanister canister = tempRoot.AddComponent<FuelCanister>();
        SerializedObject so = new SerializedObject(canister);
        so.FindProperty("fuelAmount").floatValue = 50f;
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
        Material mat = GetOrCreateMaterial($"Mat_{prefabName}", color, emissionColor, smoothness: 0.38f, metallic: rarity == LootRarity.Rare ? 0.55f : 0.30f);
        StylizedTextureUtility.ApplyStylizedPBR(
            mat,
            prefabName.Contains("Crate") || prefabName.Contains("Tools")
                ? StylizedTextureUtility.StylizedSurfaceType.WoodPlanks
                : StylizedTextureUtility.StylizedSurfaceType.RustyMetal,
            new Vector2(1.5f, 1.5f),
            bumpScale: 0.65f,
            smoothness: rarity == LootRarity.Rare ? 0.48f : 0.28f,
            metallic: rarity == LootRarity.Rare ? 0.60f : 0.35f);

        // Root holds BoxCollider + LootItem (+ NetworkIdentity added in Stage 6); child Visual holds textured 3D geometry
        GameObject root = new GameObject(prefabName);
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = new Vector3(Mathf.Max(0.28f, scale.x), Mathf.Max(0.22f, scale.y), Mathf.Max(0.28f, scale.z));
        root.AddComponent<NetworkIdentity>();

        Transform visual = CreateEmpty("Visual", root.transform);
        GameObject crateModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.WoodenCrate);
        if (crateModel != null && (prefabName.Contains("MilitaryCase") || prefabName.Contains("OldTools")))
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(crateModel, visual, "Model", col.size, Vector3.zero, alignBottomToTargetY: false, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, mat);
        }
        else
        {
            CreatePrimitive(primitiveType, "Body", visual, Vector3.zero, scale, mat, keepCollider: false);
            if (primitiveType == PrimitiveType.Cube)
                CreatePrimitive(PrimitiveType.Cube, "TrimBand", visual, Vector3.zero, new Vector3(scale.x * 1.04f, scale.y * 0.35f, scale.z * 1.04f), mat, keepCollider: false);
        }

        LootItem lootComp = root.AddComponent<LootItem>();
        SerializedObject so = new SerializedObject(lootComp);
        so.FindProperty("itemName").stringValue = displayName;
        so.FindProperty("value").intValue = value;
        so.FindProperty("rarity").enumValueIndex = (int)rarity;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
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
            capEmission: null,
            AssetLibraryUtility.AssetCategory.ForestMushroom);

        swampMushroom = EnsureMushroomPrefab(
            SwampMushroomPrefabPath,
            "SwampMushroom",
            "Болотний гриб",
            "swamp_mushroom",
            50,
            LootRarity.Rare,
            new Color(0.68f, 0.86f, 0.82f),
            new Color(0.16f, 0.86f, 0.78f),
            capEmission: new Color(0.10f, 0.65f, 0.60f),
            AssetLibraryUtility.AssetCategory.SwampMushroom);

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
        Color? capEmission,
        AssetLibraryUtility.AssetCategory modelCategory)
    {
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(modelCategory);
        LootItem existing = AssetDatabase.LoadAssetAtPath<LootItem>(prefabPath);

        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null && importedModel == null)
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

        Transform visual = CreateEmpty("Visual", root.transform);
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual, "Model", new Vector3(0.36f, 0.32f, 0.36f), Vector3.zero, alignBottomToTargetY: true, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, capMat, new Dictionary<string, Material>
            {
                { "stem", stemMat },
                { "cap", capMat }
            });
        }
        else
        {
            CreatePrimitive(PrimitiveType.Cylinder, "Stem", visual, new Vector3(0f, 0.11f, 0f), new Vector3(0.10f, 0.11f, 0.10f), stemMat, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Cap", visual, new Vector3(0f, 0.23f, 0f), new Vector3(0.32f, 0.14f, 0.32f), capMat, keepCollider: false);
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<LootItem>() : null;
    }

    private static LootItem EnsureBerryClusterPrefab()
    {
        GameObject importedModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.BerryCluster);
        LootItem existing = AssetDatabase.LoadAssetAtPath<LootItem>(BerryClusterPrefabPath);
        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null && importedModel == null)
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
        if (importedModel != null)
        {
            GameObject inst = AssetLibraryUtility.InstantiateNormalizedVisual(importedModel, visual, "Model", new Vector3(0.28f, 0.22f, 0.28f), Vector3.zero, alignBottomToTargetY: true, stripInternalColliders: true);
            AssetLibraryUtility.ApplyGroupMaterials(inst, berryMat, new Dictionary<string, Material>
            {
                { "leaf", leafMat },
                { "leaves", leafMat },
                { "stem", leafMat },
                { "berr", berryMat }
            });
        }
        else
        {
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
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BerryClusterPrefabPath);
        Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<LootItem>() : null;
    }

    private static BerryBush EnsureBerryBushPrefab(LootItem berryClusterPrefab)
    {
        AssetLibraryUtility.UpgradeAllImportedMaterialsToURP();
        GameObject shrubModel = AssetLibraryUtility.FindBestModelAsset(AssetLibraryUtility.AssetCategory.Shrub);

        BerryBush existing = AssetDatabase.LoadAssetAtPath<BerryBush>(BerryBushPrefabPath);
        bool needsShrubUpgrade = shrubModel != null && (existing == null || existing.transform.Find("Visual/FoliageVisual/Shrub_Model") == null);

        if (existing != null && existing.transform.Find("Visual") != null && existing.GetComponent<NetworkIdentity>() != null && !needsShrubUpgrade)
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

                AssetLibraryUtility.EnsureRenderersUseURP(contents);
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
        Material berryMat = GetOrCreateMaterial("Mat_BerryRed", new Color(0.86f, 0.10f, 0.16f), new Color(0.24f, 0.03f, 0.04f), smoothness: 0.55f);

        // Root holds SphereCollider + BerryBush + NetworkIdentity; Visual holds real ZNS3D Shrub + BerriesVisual + WindSway
        GameObject root = new GameObject("BerryBush");
        SphereCollider rootCol = root.AddComponent<SphereCollider>();
        rootCol.center = new Vector3(0f, 0.55f, 0f);
        rootCol.radius = 0.72f;

        root.AddComponent<NetworkIdentity>();
        BerryBush bushComp = root.AddComponent<BerryBush>();

        Transform visual = CreateEmpty("Visual", root.transform);
        WindSway sway = visual.gameObject.AddComponent<WindSway>();
        SerializedObject swaySo = new SerializedObject(sway);
        swaySo.FindProperty("swayAngleDegrees").floatValue = 2.6f;
        swaySo.FindProperty("swaySpeed").floatValue = 1.45f;
        swaySo.ApplyModifiedPropertiesWithoutUndo();

        // Real ZNS3D Shrub inside Visual/FoliageVisual (normalized to fit SphereCollider), with safe primitive fallback
        Transform foliage = CreateEmpty("FoliageVisual", visual);
        if (shrubModel != null)
        {
            AssetLibraryUtility.InstantiateNormalizedVisual(
                shrubModel,
                foliage,
                "Shrub_Model",
                new Vector3(1.55f, 1.25f, 1.55f),
                Vector3.zero,
                alignBottomToTargetY: true,
                stripInternalColliders: true);
        }
        else
        {
            CreatePrimitive(PrimitiveType.Sphere, "Bush_Main", foliage, new Vector3(0f, 0.52f, 0f), new Vector3(1.35f, 1.05f, 1.35f), bushDarkMat, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Bush_SideA", foliage, new Vector3(0.38f, 0.44f, 0.25f), new Vector3(0.85f, 0.78f, 0.85f), bushLightMat, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Bush_SideB", foliage, new Vector3(-0.36f, 0.46f, -0.22f), new Vector3(0.88f, 0.80f, 0.88f), bushLightMat, keepCollider: false);
            CreatePrimitive(PrimitiveType.Sphere, "Bush_Top", foliage, new Vector3(0.04f, 0.88f, -0.05f), new Vector3(0.75f, 0.62f, 0.75f), bushLightMat, keepCollider: false);
        }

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
