using UnityEngine;

public class MedkitItem : LootItem
{
    [Header("Medkit Settings")]
    [SerializeField] private int healAmount = 1;
    [SerializeField] private float useNoiseRadius = 4f;

    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Інвентар заповнений (4/4)";

        return $"[E] Підібрати {ItemName} (+{healAmount} серце, ЛКМ для лікування)";
    }

    public override bool TryUse(GameObject user)
    {
        if (user == null)
            return false;

        PlayerHealth health = user.GetComponent<PlayerHealth>();
        if (health == null)
            health = user.GetComponentInParent<PlayerHealth>();

        if (health == null)
        {
            Debug.LogWarning("[MedkitItem] На гравці відсутній компонент PlayerHealth!", user);
            return false;
        }

        if (health.IsDead)
            return false;

        if (health.CurrentHearts >= health.MaxHearts)
        {
            Debug.Log($"[MedkitItem] Здоров'я вже повне ({health.CurrentHearts}/{health.MaxHearts}) — аптечку збережено.", this);
            return false;
        }

        if (health.Heal(healAmount))
        {
            NoiseSystem.EmitNoise(user.transform.position, useNoiseRadius, "MedkitUse");
            Debug.Log($"[MedkitItem] Використано '{ItemName}' (+{healAmount} серце). Поточне здоров'я: {health.CurrentHearts}/{health.MaxHearts}.", user);
            if (IsNetworkActive) DespawnAuthoritative();
            else Destroy(gameObject);
            return true;
        }

        return false;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        healAmount = Mathf.Max(1, healAmount);
    }
}
