using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class DeathBackpack : NetworkBehaviour, IInteractable
{
    [SerializeField] private string ownerName = "Гравець";

    [SyncVar]
    private uint syncedOwnerNetId;

    [SyncVar]
    private int syncedStoredCount;

    private readonly List<LootItem> storedItems = new List<LootItem>();
    private PlayerHealth ownerHealth;

    public bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    public string OwnerName => ownerName;
    public PlayerHealth OwnerHealth => ResolveOwnerHealth();
    public bool CanFieldRevive => OwnerHealth != null && OwnerHealth.IsDead;
    public int StoredItemCount => IsNetworkActive ? syncedStoredCount : storedItems.Count;

    public void Initialize(PlayerHealth owner, List<LootItem> items)
    {
        ownerHealth = owner;
        if (IsNetworkActive && isServer && owner != null)
            syncedOwnerNetId = owner.netId;

        Initialize(owner != null ? owner.name : "Гравець", items);
    }

    public void Initialize(string deadPlayerName, List<LootItem> items)
    {
        ownerName = string.IsNullOrEmpty(deadPlayerName) ? "Гравець" : deadPlayerName;
        storedItems.Clear();

        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                LootItem item = items[i];
                if (item == null)
                    continue;

                item.OnPickedUp(transform, visibleInHand: false);
                storedItems.Add(item);
            }
        }

        if (IsNetworkActive && isServer)
            syncedStoredCount = storedItems.Count;
    }

    public string GetInteractionPrompt()
    {
        CleanupNulls();

        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.SelectedItem is DefibrillatorItem && CanFieldRevive)
            return $"[E / ЛКМ] Воскресити {ownerName} дефібрилятором (1 серце, гучний розряд!)";

        int count = StoredItemCount;
        if (count == 0)
            return $"Рюкзак {ownerName} порожній";

        if (localInv != null && localInv.IsFull)
            return $"Рюкзак {ownerName} ({count} шт.) — інвентар заповнений";

        return $"[E] Забрати речі з рюкзака {ownerName} ({count} шт.)";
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

        if (inventory.SelectedItem is DefibrillatorItem defib && CanFieldRevive)
        {
            if (defib.TryReviveBackpack(this, interactor))
                inventory.ClearSelectedSlot();
            return;
        }

        if (storedItems.Count == 0 && (!IsNetworkActive || syncedStoredCount == 0))
        {
            DespawnBackpack();
            return;
        }

        TransferItemsTo(inventory);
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

        Vector3 flashPos = transform.position + Vector3.up * 0.8f;
        NoiseSystem.EmitNoise(flashPos, noiseRadius, "Defibrillator");

        if (IsNetworkActive && isServer)
            RpcBroadcastDefibNoise(flashPos, noiseRadius);
    }

    [ClientRpc]
    private void RpcBroadcastDefibNoise(Vector3 flashPos, float noiseRadius)
    {
        if (!isServer)
            NoiseSystem.EmitNoise(flashPos, noiseRadius, "Defibrillator");
    }

    public int TransferItemsTo(PlayerInventory targetInventory)
    {
        if (targetInventory == null)
            return 0;

        CleanupNulls();
        int transferred = 0;

        for (int i = storedItems.Count - 1; i >= 0; i--)
        {
            LootItem item = storedItems[i];
            if (item == null)
            {
                storedItems.RemoveAt(i);
                continue;
            }

            if (targetInventory.TryAddItem(item))
            {
                storedItems.RemoveAt(i);
                transferred++;
            }
            else
            {
                break;
            }
        }

        if (IsNetworkActive && isServer)
            syncedStoredCount = storedItems.Count;

        if (transferred > 0)
        {
            Debug.Log(
                $"[DeathBackpack] Забрано {transferred} предметів із рюкзака '{ownerName}'. Залишилось у рюкзаку: {storedItems.Count}.",
                this);
        }

        if (storedItems.Count == 0 && !CanFieldRevive)
            DespawnBackpack();

        return transferred;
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
