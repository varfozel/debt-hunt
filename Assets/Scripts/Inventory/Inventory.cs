using System;
using System.Collections.Generic;
using UnityEngine;

public class Inventory : MonoBehaviour
{
    [SerializeField] private float maxWeight = 20f;

    private List<ItemData> items = new List<ItemData>();
    private float currentWeight;

    public event Action OnInventoryChanged;

    public float CurrentWeight => currentWeight;
    public float MaxWeight => maxWeight;
    public int ItemCount => items.Count;

    public bool AddItem(ItemData item)
    {
        if (item == null) return false;

        if (currentWeight + item.weight > maxWeight)
            return false;

        items.Add(item);
        currentWeight += item.weight;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public void RemoveItem(ItemData item)
    {
        if (item == null) return;

        if (items.Remove(item))
        {
            currentWeight -= item.weight;
            OnInventoryChanged?.Invoke();
        }
    }

    public List<ItemData> GetItems()
    {
        return new List<ItemData>(items);
    }
}
