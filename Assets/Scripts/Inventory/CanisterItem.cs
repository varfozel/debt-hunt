using UnityEngine;

/// <summary>Half a tank for the generator, one shift of the sawmill or a full tank of the old truck.</summary>
public class CanisterItem : LootItem
{
    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Інвентар заповнений (4/4)";

        return "[E] Взяти каністру (генератор, пилорама або вантажівка)";
    }
}
