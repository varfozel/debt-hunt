using UnityEngine;

/// <summary>Three quarters of a tank for the generator, one shift of the sawmill or a full tank of the old truck.</summary>
public class CanisterItem : LootItem
{
    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Your pockets are full";

        return "[E] Take the fuel can. For the generator, the sawmill or the truck";
    }
}
