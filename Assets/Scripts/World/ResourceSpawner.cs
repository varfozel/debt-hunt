using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class ResourceSpawner : NetworkBehaviour
{
    [Header("Fuel Canister Spawning")]
    [SerializeField] private FuelCanister fuelCanisterPrefab;
    [SerializeField] private int minCanistersToSpawn = 6;
    [SerializeField] private int maxCanistersToSpawn = 8;
    [SerializeField] private float spawnVerticalOffset = 0.275f;
    [SerializeField] private bool spawnOnStart = true;
    [SerializeField] private FuelSpawnPoint[] fuelSpawnPoints;

    [Header("Loot Spawning (Morning Respawn)")]
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private LootItem[] commonLootPrefabs;
    [SerializeField] private LootItem[] rareLootPrefabs;
    [SerializeField] private MedkitItem medkitPrefab;
    [SerializeField] [Range(0f, 0.5f)] private float medkitSpawnChance = 0.15f;
    [SerializeField] private LootSpawnPoint[] lootSpawnPoints;
    [SerializeField] private float lootVerticalOffset = 0.2f;
    [SerializeField] [Range(0.1f, 1f)] private float morningRespawnChance = 0.9f;

    [Header("Mushroom Spawning (Start & Morning Respawn)")]
    [SerializeField] private LootItem forestMushroomPrefab;
    [SerializeField] private LootItem swampMushroomPrefab;
    [SerializeField] private LootItem berryClusterPrefab;
    [SerializeField] private MushroomSpawnPoint[] mushroomSpawnPoints;
    [SerializeField] private float mushroomVerticalOffset = 0.02f;
    [SerializeField] [Range(0.1f, 1f)] private float mushroomInitialSpawnChance = 0.85f;
    [SerializeField] [Range(0.1f, 1f)] private float mushroomMorningRespawnChance = 0.75f;

    private readonly List<FuelCanister> spawnedCanisters = new List<FuelCanister>();
    private readonly List<LootItem> spawnedLoot = new List<LootItem>();
    private readonly List<LootItem> spawnedMushrooms = new List<LootItem>();
    private int lastLootSpawnDay = -1;
    private int lastMushroomSpawnDay = -1;
    private bool canistersSpawned;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool IsAuthoritative => !IsNetworkActive || isServer;

    public IReadOnlyList<FuelCanister> SpawnedCanisters => spawnedCanisters;
    public IReadOnlyList<LootItem> SpawnedLoot => spawnedLoot;
    public IReadOnlyList<LootItem> SpawnedMushrooms => spawnedMushrooms;

    private void OnEnable()
    {
        DayNightCycle cycle = ResolveDayNightCycle();
        if (cycle != null)
            cycle.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        DayNightCycle cycle = ResolveDayNightCycle();
        if (cycle != null)
            cycle.OnDayStarted -= HandleDayStarted;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        if (spawnOnStart && !canistersSpawned)
            SpawnFuelCanisters();

        DayNightCycle cycle = ResolveDayNightCycle();
        int day = cycle != null ? cycle.CurrentDay : 1;
        SpawnLootOnEmptyPoints(day, forceAllPoints: day == 1);
        SpawnMushroomsOnEmptyPoints(day, isInitialStart: day == 1);
    }

    private void Start()
    {
        if (IsNetworkActive)
            return;

        if (spawnOnStart && !canistersSpawned)
            SpawnFuelCanisters();

        DayNightCycle cycle = ResolveDayNightCycle();
        if (cycle == null)
        {
            SpawnLootOnEmptyPoints(1, forceAllPoints: true);
            SpawnMushroomsOnEmptyPoints(1, isInitialStart: true);
        }
        else if (!cycle.IsNight)
        {
            if (lastLootSpawnDay < cycle.CurrentDay)
                SpawnLootOnEmptyPoints(cycle.CurrentDay, forceAllPoints: cycle.CurrentDay == 1);
            if (lastMushroomSpawnDay < cycle.CurrentDay)
                SpawnMushroomsOnEmptyPoints(cycle.CurrentDay, isInitialStart: cycle.CurrentDay == 1);
        }
    }

    private void HandleDayStarted(int dayNumber)
    {
        if (!IsAuthoritative)
            return;

        SpawnLootOnEmptyPoints(dayNumber, forceAllPoints: dayNumber == 1);
        SpawnMushroomsOnEmptyPoints(dayNumber, isInitialStart: dayNumber == 1);
    }

    public LootItem FindStackablePrefabByTypeId(string itemTypeId)
    {
        if (string.IsNullOrEmpty(itemTypeId))
            return null;

        if (forestMushroomPrefab != null && forestMushroomPrefab.ItemTypeId == itemTypeId)
            return forestMushroomPrefab;
        if (swampMushroomPrefab != null && swampMushroomPrefab.ItemTypeId == itemTypeId)
            return swampMushroomPrefab;
        if (berryClusterPrefab != null && berryClusterPrefab.ItemTypeId == itemTypeId)
            return berryClusterPrefab;

        return null;
    }

    public void SpawnFuelCanisters()
    {
        if (!IsAuthoritative)
            return;

        if (fuelCanisterPrefab == null)
        {
            Debug.LogError("[ResourceSpawner] Не призначено fuelCanisterPrefab!", this);
            return;
        }

        List<FuelSpawnPoint> candidates = CollectValidFuelSpawnPoints();
        if (candidates.Count == 0)
        {
            Debug.LogWarning("[ResourceSpawner] Не знайдено жодної точки FuelSpawnPoint для спавну каністр.", this);
            return;
        }

        canistersSpawned = true;
        int minCount = Mathf.Clamp(minCanistersToSpawn, 0, candidates.Count);
        int maxCount = Mathf.Clamp(maxCanistersToSpawn, minCount, candidates.Count);
        int targetCount = Random.Range(minCount, maxCount + 1);

        Shuffle(candidates);

        Transform container = IsNetworkActive ? null : GetOrCreateChildContainer("SpawnedCanisters");

        for (int i = 0; i < targetCount; i++)
        {
            FuelSpawnPoint point = candidates[i];
            Vector3 spawnPos = point.transform.position + Vector3.up * spawnVerticalOffset;
            Quaternion spawnRot = point.transform.rotation;

            FuelCanister canister = Instantiate(fuelCanisterPrefab, spawnPos, spawnRot, container);
            canister.name = $"FuelCanister_Spawned_{i + 1:00}";
            SpawnIfNetworked(canister.gameObject);
            spawnedCanisters.Add(canister);
        }

        Debug.Log(
            $"[ResourceSpawner] Заспавнено {targetCount} каністр палива із {candidates.Count} доступних точок FuelSpawnPoint.",
            this);
    }

    public void SpawnLootOnEmptyPoints(int dayNumber, bool forceAllPoints = false)
    {
        if (!IsAuthoritative || lastLootSpawnDay == dayNumber)
            return;

        List<LootSpawnPoint> points = CollectValidLootSpawnPoints();
        if (points.Count == 0)
            return;

        bool hasCommon = commonLootPrefabs != null && commonLootPrefabs.Length > 0;
        bool hasRare = rareLootPrefabs != null && rareLootPrefabs.Length > 0;
        if (!hasCommon && !hasRare)
        {
            Debug.LogWarning("[ResourceSpawner] Не призначено префаби луту (commonLootPrefabs / rareLootPrefabs)!", this);
            return;
        }

        lastLootSpawnDay = dayNumber;
        Transform container = IsNetworkActive ? null : GetOrCreateChildContainer("SpawnedLoot");
        int newlySpawned = 0;

        for (int i = 0; i < points.Count; i++)
        {
            LootSpawnPoint point = points[i];
            if (!point.IsEmpty)
                continue;

            if (!forceAllPoints && Random.value > morningRespawnChance)
                continue;

            LootItem prefab = PickLootPrefab(point.SpawnRarity);
            if (prefab == null)
                continue;

            Vector3 spawnPos = point.transform.position + Vector3.up * lootVerticalOffset;
            Quaternion spawnRot = point.transform.rotation;

            LootItem instance = Instantiate(prefab, spawnPos, spawnRot, container);
            instance.name = $"{prefab.name}_D{dayNumber}_{i + 1:00}";
            SpawnIfNetworked(instance.gameObject);
            point.AssignSpawnedLoot(instance);
            spawnedLoot.Add(instance);
            newlySpawned++;
        }

        Debug.Log(
            $"[ResourceSpawner] Ранок Дня {dayNumber}: згенеровано {newlySpawned} предметів луту на порожніх точках (усього точок: {points.Count}).",
            this);
    }

    public void SpawnMushroomsOnEmptyPoints(int dayNumber, bool isInitialStart = false)
    {
        if (!IsAuthoritative || lastMushroomSpawnDay == dayNumber)
            return;

        List<MushroomSpawnPoint> points = CollectValidMushroomSpawnPoints();
        if (points.Count == 0)
            return;

        if (forestMushroomPrefab == null && swampMushroomPrefab == null)
        {
            Debug.LogWarning("[ResourceSpawner] Не призначено префаби грибів (forestMushroomPrefab / swampMushroomPrefab)!", this);
            return;
        }

        lastMushroomSpawnDay = dayNumber;
        Transform container = IsNetworkActive ? null : GetOrCreateChildContainer("SpawnedMushrooms");
        float chance = isInitialStart ? mushroomInitialSpawnChance : mushroomMorningRespawnChance;
        int forestSpawned = 0;
        int swampSpawned = 0;

        for (int i = 0; i < points.Count; i++)
        {
            MushroomSpawnPoint point = points[i];
            if (!point.IsEmpty)
                continue;

            if (Random.value > chance)
                continue;

            bool isSwamp = point.BiomeType == MushroomBiomeType.Swamp;
            LootItem prefab = isSwamp
                ? (swampMushroomPrefab != null ? swampMushroomPrefab : forestMushroomPrefab)
                : (forestMushroomPrefab != null ? forestMushroomPrefab : swampMushroomPrefab);

            if (prefab == null)
                continue;

            Vector3 spawnPos = point.transform.position + Vector3.up * mushroomVerticalOffset;
            Quaternion spawnRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            LootItem mushroom = Instantiate(prefab, spawnPos, spawnRot, container);
            mushroom.name = $"{prefab.name}_D{dayNumber}_{i + 1:00}";
            mushroom.stackCount = 1;
            SpawnIfNetworked(mushroom.gameObject);
            point.AssignSpawnedMushroom(mushroom);
            spawnedMushrooms.Add(mushroom);

            if (isSwamp)
                swampSpawned++;
            else
                forestSpawned++;
        }

        Debug.Log(
            $"[ResourceSpawner] Ранок Дня {dayNumber}: заспавнено {forestSpawned} лісових та {swampSpawned} болотних грибів (точок: {points.Count}).",
            this);
    }

    private void SpawnIfNetworked(GameObject obj)
    {
        if (!IsNetworkActive || !isServer || obj == null)
            return;

        if (obj.GetComponent<NetworkIdentity>() != null)
            NetworkServer.Spawn(obj);
    }

    private LootItem PickLootPrefab(LootRarity rarity)
    {
        if (medkitPrefab != null && Random.value < medkitSpawnChance)
            return medkitPrefab;

        LootItem[] primary = rarity == LootRarity.Rare ? rareLootPrefabs : commonLootPrefabs;
        LootItem[] fallback = rarity == LootRarity.Rare ? commonLootPrefabs : rareLootPrefabs;

        LootItem picked = PickRandomNonNull(primary);
        if (picked != null)
            return picked;

        return PickRandomNonNull(fallback);
    }

    private static LootItem PickRandomNonNull(LootItem[] array)
    {
        if (array == null || array.Length == 0)
            return null;

        int start = Random.Range(0, array.Length);
        for (int offset = 0; offset < array.Length; offset++)
        {
            LootItem candidate = array[(start + offset) % array.Length];
            if (candidate != null)
                return candidate;
        }

        return null;
    }

    private DayNightCycle ResolveDayNightCycle()
    {
        if (dayNightCycle != null)
            return dayNightCycle;

        dayNightCycle = DayNightCycle.Active;
        if (dayNightCycle == null)
            dayNightCycle = FindFirstObjectByType<DayNightCycle>();

        return dayNightCycle;
    }

    private List<FuelSpawnPoint> CollectValidFuelSpawnPoints()
    {
        List<FuelSpawnPoint> validPoints = new List<FuelSpawnPoint>();

        if (fuelSpawnPoints != null && fuelSpawnPoints.Length > 0)
        {
            for (int i = 0; i < fuelSpawnPoints.Length; i++)
            {
                if (fuelSpawnPoints[i] != null)
                    validPoints.Add(fuelSpawnPoints[i]);
            }
        }
        else
        {
            FuelSpawnPoint[] found = FindObjectsByType<FuelSpawnPoint>(FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                    validPoints.Add(found[i]);
            }
        }

        return validPoints;
    }

    private List<LootSpawnPoint> CollectValidLootSpawnPoints()
    {
        List<LootSpawnPoint> validPoints = new List<LootSpawnPoint>();

        if (lootSpawnPoints != null && lootSpawnPoints.Length > 0)
        {
            for (int i = 0; i < lootSpawnPoints.Length; i++)
            {
                if (lootSpawnPoints[i] != null)
                    validPoints.Add(lootSpawnPoints[i]);
            }
        }
        else
        {
            LootSpawnPoint[] found = FindObjectsByType<LootSpawnPoint>(FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                    validPoints.Add(found[i]);
            }
        }

        return validPoints;
    }

    private List<MushroomSpawnPoint> CollectValidMushroomSpawnPoints()
    {
        List<MushroomSpawnPoint> validPoints = new List<MushroomSpawnPoint>();

        if (mushroomSpawnPoints != null && mushroomSpawnPoints.Length > 0)
        {
            for (int i = 0; i < mushroomSpawnPoints.Length; i++)
            {
                if (mushroomSpawnPoints[i] != null)
                    validPoints.Add(mushroomSpawnPoints[i]);
            }
        }
        else
        {
            MushroomSpawnPoint[] found = FindObjectsByType<MushroomSpawnPoint>(FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null)
                    validPoints.Add(found[i]);
            }
        }

        return validPoints;
    }

    private Transform GetOrCreateChildContainer(string containerName)
    {
        Transform existing = transform.Find(containerName);
        if (existing != null)
            return existing;

        GameObject containerObj = new GameObject(containerName);
        containerObj.transform.SetParent(transform, false);
        return containerObj.transform;
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[swapIndex];
            list[swapIndex] = temp;
        }
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        minCanistersToSpawn = Mathf.Max(0, minCanistersToSpawn);
        maxCanistersToSpawn = Mathf.Max(minCanistersToSpawn, maxCanistersToSpawn);
    }
}
