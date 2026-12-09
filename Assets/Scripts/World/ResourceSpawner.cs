using System.Collections.Generic;
using UnityEngine;

public class ResourceSpawner : MonoBehaviour
{
    [Header("Fuel Canister Prefab")]
    [SerializeField] private FuelCanister fuelCanisterPrefab;

    [Header("Spawn Settings")]
    [SerializeField] private int minCanistersToSpawn = 6;
    [SerializeField] private int maxCanistersToSpawn = 8;
    [SerializeField] private float spawnVerticalOffset = 0.275f;
    [SerializeField] private bool spawnOnStart = true;

    [Header("Spawn Points")]
    [SerializeField] private FuelSpawnPoint[] fuelSpawnPoints;

    private readonly List<FuelCanister> spawnedCanisters = new List<FuelCanister>();

    public IReadOnlyList<FuelCanister> SpawnedCanisters => spawnedCanisters;

    private void Start()
    {
        if (spawnOnStart)
            SpawnFuelCanisters();
    }

    public void SpawnFuelCanisters()
    {
        if (fuelCanisterPrefab == null)
        {
            Debug.LogError("[ResourceSpawner] Не призначено fuelCanisterPrefab!", this);
            return;
        }

        List<FuelSpawnPoint> candidates = CollectValidSpawnPoints();
        if (candidates.Count == 0)
        {
            Debug.LogWarning("[ResourceSpawner] Не знайдено жодної точки FuelSpawnPoint для спавну каністр.", this);
            return;
        }

        int minCount = Mathf.Clamp(minCanistersToSpawn, 0, candidates.Count);
        int maxCount = Mathf.Clamp(maxCanistersToSpawn, minCount, candidates.Count);
        int targetCount = Random.Range(minCount, maxCount + 1);

        Shuffle(candidates);

        Transform container = GetOrCreateSpawnedContainer();

        for (int i = 0; i < targetCount; i++)
        {
            FuelSpawnPoint point = candidates[i];
            Vector3 spawnPos = point.transform.position + Vector3.up * spawnVerticalOffset;
            Quaternion spawnRot = point.transform.rotation;

            FuelCanister canister = Instantiate(fuelCanisterPrefab, spawnPos, spawnRot, container);
            canister.name = $"FuelCanister_Spawned_{i + 1:00}";
            spawnedCanisters.Add(canister);
        }

        Debug.Log(
            $"[ResourceSpawner] Заспавнено {targetCount} каністр палива із {candidates.Count} доступних точок FuelSpawnPoint.",
            this);
    }

    private List<FuelSpawnPoint> CollectValidSpawnPoints()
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

    private Transform GetOrCreateSpawnedContainer()
    {
        Transform existing = transform.Find("SpawnedCanisters");
        if (existing != null)
            return existing;

        GameObject containerObj = new GameObject("SpawnedCanisters");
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

    private void OnValidate()
    {
        minCanistersToSpawn = Mathf.Max(0, minCanistersToSpawn);
        maxCanistersToSpawn = Mathf.Max(minCanistersToSpawn, maxCanistersToSpawn);
    }
}
