using UnityEngine;

/// <summary>Set on the ground it holds the wolf for a few seconds, or whoever does not look where he walks.</summary>
public class TrapItem : LootItem
{
    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Your pockets are full";

        return "[E] Take the bear trap. Left button: set it on the ground";
    }
}
