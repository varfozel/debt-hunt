using Mirror;
using UnityEngine;

public class BerryBush : NetworkBehaviour, IInteractable
{
    [Header("Visuals")]
    [SerializeField] private GameObject berriesVisual;

    [Header("Harvest Settings")]
    [SerializeField] private LootItem berryClusterPrefab;
    [SerializeField] private int minHarvestAmount = 1;
    [SerializeField] private int maxHarvestAmount = 2;
    [SerializeField] [Range(0f, 1f)] private float morningRegrowChance = 0.7f;
    [SerializeField] private float harvestNoiseRadius = 2.5f;

    [SyncVar(hook = nameof(OnHasBerriesChanged))]
    private bool hasBerries = true;

    private DayNightCycle subscribedCycle;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool IsAuthoritative => !IsNetworkActive || isServer;

    public bool HasBerries => hasBerries;

    private void Start()
    {
        ApplyBerriesVisual(hasBerries);

        if (!IsNetworkActive)
            SubscribeToDayNightCycle();
    }

    private void OnEnable()
    {
        if (!IsNetworkActive)
            SubscribeToDayNightCycle();
    }

    private void OnDisable()
    {
        UnsubscribeFromDayNightCycle();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        ApplyBerriesVisual(hasBerries);
        SubscribeToDayNightCycle();
    }

    public override void OnStopServer()
    {
        UnsubscribeFromDayNightCycle();
        base.OnStopServer();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        ApplyBerriesVisual(hasBerries);
    }

    public string GetInteractionPrompt()
    {
        if (!hasBerries)
            return "Кущ ягід (порожній — виростуть уранці)";

        int unitValue = berryClusterPrefab != null ? berryClusterPrefab.Value : 25;
        return $"[E] Зібрати лісові ягоди (${unitValue}/шт)";
    }

    public void Interact(GameObject interactor)
    {
        if (!hasBerries || interactor == null)
            return;

        if (IsNetworkActive)
        {
            NetworkIdentity playerIdentity = interactor.GetComponent<NetworkIdentity>();
            if (playerIdentity == null)
                playerIdentity = interactor.GetComponentInParent<NetworkIdentity>();

            if (isServer)
                ExecuteHarvestAuthoritative(playerIdentity, interactor.transform.position);
            else
                CmdHarvest(playerIdentity);

            return;
        }

        PlayerInventory offlineInv = interactor.GetComponent<PlayerInventory>();
        if (offlineInv == null)
            offlineInv = interactor.GetComponentInParent<PlayerInventory>();

        ExecuteHarvestForInventory(offlineInv, interactor.transform.position);
    }

    [Command(requiresAuthority = false)]
    public void CmdHarvest(NetworkIdentity playerIdentity)
    {
        Vector3 fallbackPos = playerIdentity != null ? playerIdentity.transform.position : transform.position + Vector3.forward;
        ExecuteHarvestAuthoritative(playerIdentity, fallbackPos);
    }

    private void ExecuteHarvestAuthoritative(NetworkIdentity playerIdentity, Vector3 interactorPos)
    {
        if (!IsAuthoritative || !hasBerries)
            return;

        PlayerInventory inv = playerIdentity != null ? playerIdentity.GetComponent<PlayerInventory>() : null;
        ExecuteHarvestForInventory(inv, interactorPos);
    }

    private void ExecuteHarvestForInventory(PlayerInventory inventory, Vector3 interactorPos)
    {
        if (!hasBerries)
            return;

        LootItem prefab = ResolveBerryPrefab();
        if (prefab == null)
        {
            Debug.LogError("[BerryBush] Не призначено berryClusterPrefab (BerryCluster.prefab)!", this);
            return;
        }

        hasBerries = false;
        ApplyBerriesVisual(false);

        int minAmt = Mathf.Max(1, minHarvestAmount);
        int maxAmt = Mathf.Max(minAmt, maxHarvestAmount);
        int harvestAmount = Random.Range(minAmt, maxAmt + 1);

        Vector3 dropPos = CalculateOverflowDropPosition(interactorPos);

        if (inventory != null)
        {
            inventory.ServerAddResourceByPrefab(prefab, harvestAmount, dropPos, out int added, out int dropped);
            Debug.Log(
                $"[BerryBush] Зібрано {harvestAmount} шт. ягід (в інвентар: {added}, на землю: {dropped}).",
                this);
        }
        else
        {
            LootItem droppedCluster = Instantiate(prefab, dropPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            droppedCluster.name = $"{prefab.name}_Harvested";
            droppedCluster.stackCount = harvestAmount;
            if (IsNetworkActive && isServer && droppedCluster.GetComponent<NetworkIdentity>() != null)
                NetworkServer.Spawn(droppedCluster.gameObject);
        }

        NoiseSystem.EmitNoise(transform.position, harvestNoiseRadius, "BerryBush");
        if (GameAudioLibrary.Instance != null)
            GameAudioLibrary.Play3D(GameAudioLibrary.Instance.pickupForageClip, transform.position, 0.65f, 12f);
    }

    private void HandleDayStarted(int dayNumber)
    {
        if (!IsAuthoritative || dayNumber <= 1)
            return;

        if (hasBerries)
            return;

        if (Random.value <= morningRegrowChance)
        {
            hasBerries = true;
            ApplyBerriesVisual(true);
        }
    }

    private void OnHasBerriesChanged(bool oldValue, bool newValue)
    {
        ApplyBerriesVisual(newValue);
        if (oldValue && !newValue && !isServer && GameAudioLibrary.Instance != null)
            GameAudioLibrary.Play3D(GameAudioLibrary.Instance.pickupForageClip, transform.position, 0.6f, 12f);
    }

    private void ApplyBerriesVisual(bool show)
    {
        if (berriesVisual == null)
        {
            Transform found = transform.Find("Visual/BerriesVisual");
            if (found == null)
                found = transform.Find("BerriesVisual");
            if (found != null)
                berriesVisual = found.gameObject;
        }

        if (berriesVisual != null)
            berriesVisual.SetActive(show);
    }

    private LootItem ResolveBerryPrefab()
    {
        if (berryClusterPrefab != null)
            return berryClusterPrefab;

        if (NetworkManager.singleton != null && NetworkManager.singleton.spawnPrefabs != null)
        {
            var prefabs = NetworkManager.singleton.spawnPrefabs;
            for (int i = 0; i < prefabs.Count; i++)
            {
                if (prefabs[i] == null)
                    continue;

                LootItem candidate = prefabs[i].GetComponent<LootItem>();
                if (candidate != null && candidate.ItemTypeId == "berry_cluster")
                {
                    berryClusterPrefab = candidate;
                    return berryClusterPrefab;
                }
            }
        }

        return null;
    }

    private Vector3 CalculateOverflowDropPosition(Vector3 interactorPos)
    {
        Vector3 dir = interactorPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
            dir = transform.forward;
        dir.Normalize();

        Vector3 candidate = transform.position + dir * 0.95f + Vector3.up * 0.8f;
        if (Physics.Raycast(candidate, Vector3.down, out RaycastHit hit, 3f))
            return hit.point + Vector3.up * 0.14f;

        return transform.position + dir * 0.95f + Vector3.up * 0.14f;
    }

    private void SubscribeToDayNightCycle()
    {
        DayNightCycle cycle = DayNightCycle.Active != null ? DayNightCycle.Active : FindFirstObjectByType<DayNightCycle>();
        if (cycle == null || subscribedCycle == cycle)
            return;

        UnsubscribeFromDayNightCycle();
        subscribedCycle = cycle;
        subscribedCycle.OnDayStarted += HandleDayStarted;
    }

    private void UnsubscribeFromDayNightCycle()
    {
        if (subscribedCycle != null)
        {
            subscribedCycle.OnDayStarted -= HandleDayStarted;
            subscribedCycle = null;
        }
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        minHarvestAmount = Mathf.Max(1, minHarvestAmount);
        maxHarvestAmount = Mathf.Max(minHarvestAmount, maxHarvestAmount);
    }
}
