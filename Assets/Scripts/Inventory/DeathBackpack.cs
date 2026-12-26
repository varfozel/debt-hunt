using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class DeathBackpack : NetworkBehaviour, IInteractable
{
    [SerializeField] private string ownerName = "Player";

    [SyncVar]
    private uint syncedOwnerNetId;

    // Total number of item units across all stored stacks (preserving stackCount)
    [SyncVar]
    private int syncedStoredUnitCount;

    // He has stood up again since this bag fell. From then on it is only a bag.
    [SyncVar]
    private bool spent;

    private readonly List<LootItem> storedItems = new List<LootItem>();
    private PlayerHealth ownerHealth;

    public bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    public string OwnerName => DebtHunt.World.CampaignState.Active != null
        ? DebtHunt.World.CampaignState.Active.NameOf(syncedOwnerNetId) : ownerName;
    public PlayerHealth OwnerHealth => ResolveOwnerHealth();
    public bool CanFieldRevive => !spent && OwnerHealth != null && OwnerHealth.IsDead;
    public int StoredItemCount => IsNetworkActive ? syncedStoredUnitCount : CalculateLocalUnitCount();

    // Whoever dies in a doorway leaves the way open for the others. The bag is looked at and taken as before, but nobody runs into it.
    private void Awake()
    {
        foreach (Collider part in GetComponentsInChildren<Collider>(true))
            part.isTrigger = true;
    }

    public void Initialize(PlayerHealth owner, List<LootItem> items)
    {
        ownerHealth = owner;
        if (owner != null)
            owner.OnPlayerRespawned += OwnerStands;
        if (IsNetworkActive && isServer && owner != null)
            syncedOwnerNetId = owner.netId;

        Initialize(owner != null ? owner.name : "Player", items);
    }

    public void Initialize(string deadPlayerName, List<LootItem> items)
    {
        ownerName = string.IsNullOrEmpty(deadPlayerName) ? "Player" : deadPlayerName;
        storedItems.Clear();

        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                LootItem item = items[i];
                if (item == null)
                    continue;

                // Keep exact stackCount intact and hide item inside backpack
                item.DetachFromLocalHolder();
                item.transform.SetParent(transform, false);
                item.transform.localPosition = Vector3.zero;
                item.SetInInventoryAuthoritative(true, 0u);
                storedItems.Add(item);
            }
        }

        SyncStoredCount();
    }

    // A copy: whoever asks wants to take things out.
    internal LootItem[] Contents()
    {
        CleanupNulls();
        return storedItems.ToArray();
    }

    // He left the game and is back. The dead can be raised here again.
    internal void Link(PlayerHealth owner)
    {
        if (ownerHealth != null)
            ownerHealth.OnPlayerRespawned -= OwnerStands;
        ownerHealth = owner;
        owner.OnPlayerRespawned += OwnerStands;
        spent = false;
        if (IsNetworkActive && isServer)
            syncedOwnerNetId = owner.netId;
    }

    // Dawn or a friend has raised him. After his next death only the new bag may raise him.
    private void OwnerStands()
    {
        spent = true;
        ownerHealth.OnPlayerRespawned -= OwnerStands;
        CleanupNulls();
        if (storedItems.Count == 0)
            DespawnBackpack();
    }

    private void OnDestroy()
    {
        if (ownerHealth != null)
            ownerHealth.OnPlayerRespawned -= OwnerStands;
    }

    public string GetInteractionPrompt()
    {
        CleanupNulls();

        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.SelectedItem is DefibrillatorItem && CanFieldRevive)
            return $"[E / LMB] Bring back {OwnerName}. The shock will be loud";

        int count = StoredItemCount;
        if (count == 0)
            return $"Empty backpack of {OwnerName}";

        return $"[E] Take the things out of the backpack of {OwnerName} ({count})";
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null)
            return;

        CleanupNulls();

        PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
        if (inventory == null)
            inventory = interactor.GetComponentInParent<PlayerInventory>();

        if (inventory == null)
        {
            Debug.LogWarning("[DeathBackpack] На гравці відсутній компонент PlayerInventory!", interactor);
            return;
        }

        if (inventory.SelectedItem is DefibrillatorItem && CanFieldRevive && DebtHunt.World.CampaignState.Active != null)
        {
            DebtHunt.World.CampaignState.Active.UseHeld(inventory);
            return;
        }

        if (inventory.SelectedItem is DefibrillatorItem defib && CanFieldRevive)
        {
            if (defib.TryReviveBackpack(this, interactor))
                inventory.ClearSelectedSlot();
            return;
        }

        if (IsNetworkActive && !isServer)
        {
            if (syncedStoredUnitCount <= 0)
            {
                DespawnBackpack();
                return;
            }

            NetworkIdentity playerId = inventory.netIdentity;
            if (playerId != null)
                CmdTransferItemsToPlayer(playerId);
            return;
        }

        if (storedItems.Count == 0)
        {
            // The empty bag of a fallen friend is still the place to raise him.
            if (!CanFieldRevive) DespawnBackpack();
            return;
        }

        TransferItemsTo(inventory);
    }

    [Command(requiresAuthority = false)]
    private void CmdTransferItemsToPlayer(NetworkIdentity playerIdentity, NetworkConnectionToClient sender = null)
    {
        if (playerIdentity == null || sender?.identity != playerIdentity ||
            Vector3.Distance(playerIdentity.transform.position,transform.position)>4 ||
            playerIdentity.GetComponent<PlayerHealth>().IsDead)
            return;

        PlayerInventory inv = playerIdentity.GetComponent<PlayerInventory>();
        if (inv != null)
            TransferItemsTo(inv);
    }

    public void RequestServerFieldRevive(int reviveHearts, float noiseRadius)
    {
        if (IsNetworkActive && !isServer)
        {
            CmdFieldRevive(reviveHearts, noiseRadius);
            return;
        }

        ExecuteServerFieldRevive(reviveHearts, noiseRadius);
    }

    [Command(requiresAuthority = false)]
    private void CmdFieldRevive(int reviveHearts, float noiseRadius)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ExecuteServerFieldRevive(reviveHearts, noiseRadius);
    }

    private void ExecuteServerFieldRevive(int reviveHearts, float noiseRadius)
    {
        PlayerHealth fallen = ResolveOwnerHealth();
        if (fallen == null || !fallen.IsDead)
            return;

        Vector3 revivePos = transform.position + Vector3.up * 0.9f;
        fallen.RespawnWithHearts(revivePos, Quaternion.identity, reviveHearts);

        if (GameManager.Instance != null)
            GameManager.Instance.NotifyPlayerRevivedInField(fallen);

        // Return stored items (preserving stackCount) back to the revived player on server
        PlayerInventory revivedInventory = fallen.GetComponent<PlayerInventory>();
        if (revivedInventory != null)
            TransferItemsTo(revivedInventory);

        Vector3 flashPos = transform.position + Vector3.up * 0.8f;
        NoiseSystem.EmitNoise(flashPos, noiseRadius, "Defibrillator");

        if (IsNetworkActive && isServer)
            RpcBroadcastDefibNoise(flashPos, noiseRadius);
    }

    [ClientRpc]
    private void RpcBroadcastDefibNoise(Vector3 flashPos, float noiseRadius)
    {
        if (!isServer)
        {
            NoiseSystem.EmitNoise(flashPos, noiseRadius, "Defibrillator");
            if (GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.defibZapClip != null)
                GameAudioLibrary.Play3D(GameAudioLibrary.Instance.defibZapClip, flashPos, 0.85f, 32f);
        }
    }

    public int TransferItemsTo(PlayerInventory targetInventory)
    {
        if (targetInventory == null)
            return 0;

        CleanupNulls();
        int transferredUnits = 0;

        for (int i = storedItems.Count - 1; i >= 0; i--)
        {
            LootItem item = storedItems[i];
            if (item == null)
            {
                storedItems.RemoveAt(i);
                continue;
            }

            int unitsBefore = item.StackCount;
            bool addedAny = targetInventory.ServerTryAddItem(item, targetInventory.SelectedSlotIndex, out bool fullyConsumed);

            if (fullyConsumed)
            {
                storedItems.RemoveAt(i);
                transferredUnits += unitsBefore;
            }
            else if (addedAny)
            {
                // Partially merged into an existing stack; remaining stack stays in backpack
                int unitsAfter = item != null ? item.StackCount : 0;
                transferredUnits += Mathf.Max(0, unitsBefore - unitsAfter);
            }
        }

        SyncStoredCount();

        if (transferredUnits > 0)
        {
            Debug.Log(
                $"[DeathBackpack] Забрано {transferredUnits} од. луту із рюкзака '{ownerName}'. Залишилось у рюкзаку: {CalculateLocalUnitCount()} од.",
                this);
        }

        if (storedItems.Count == 0 && !CanFieldRevive)
            DespawnBackpack();

        return transferredUnits;
    }

    // Gone without anybody having taken it out: a relic at dawn.
    public void Discard(LootItem item)
    {
        if (!storedItems.Remove(item))
            return;
        SyncStoredCount();
        if (storedItems.Count == 0 && !CanFieldRevive)
            DespawnBackpack();
    }

    private void SyncStoredCount()
    {
        int totalUnits = CalculateLocalUnitCount();
        if (IsNetworkActive && isServer)
            syncedStoredUnitCount = totalUnits;
    }

    private int CalculateLocalUnitCount()
    {
        int total = 0;
        for (int i = 0; i < storedItems.Count; i++)
        {
            if (storedItems[i] != null)
                total += storedItems[i].StackCount;
        }

        return total;
    }

    private void DespawnBackpack()
    {
        if (IsNetworkActive)
        {
            if (isServer)
                NetworkServer.Destroy(gameObject);
            else
                CmdDespawnBackpack();
            return;
        }

        Destroy(gameObject);
    }

    [Command(requiresAuthority = false)]
    private void CmdDespawnBackpack()
    {
        if (storedItems.Count != 0 || CanFieldRevive) return;
        if (NetworkServer.active)
            NetworkServer.Destroy(gameObject);
    }

    private PlayerHealth ResolveOwnerHealth()
    {
        if (ownerHealth != null)
            return ownerHealth;

        if (IsNetworkActive && syncedOwnerNetId != 0)
        {
            for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
            {
                PlayerHealth candidate = PlayerHealth.AllPlayers[i];
                if (candidate != null && candidate.netId == syncedOwnerNetId)
                {
                    ownerHealth = candidate;
                    ownerName = candidate.name;
                    break;
                }
            }
        }

        return ownerHealth;
    }

    private void CleanupNulls()
    {
        for (int i = storedItems.Count - 1; i >= 0; i--)
        {
            if (storedItems[i] == null)
                storedItems.RemoveAt(i);
        }
    }
}
