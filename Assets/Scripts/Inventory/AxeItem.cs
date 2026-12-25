using UnityEngine;

/// <summary>Opens one sealed container or drives the wolf away once.</summary>
public class AxeItem : LootItem
{
    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Інвентар заповнений (4/4)";

        return "[E] Взяти сокиру (контейнер або один удар по вовку)";
    }
}
