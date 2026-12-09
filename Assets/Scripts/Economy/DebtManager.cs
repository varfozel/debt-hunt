using System;
using UnityEngine;

public class DebtManager : MonoBehaviour
{
    [SerializeField] private int initialDebt = 10000;

    private int currentDebt;

    public event Action<int> OnDebtChanged;
    public int CurrentDebt => currentDebt;
    public bool IsDebtPaid => currentDebt <= 0;

    private void Awake()
    {
        currentDebt = initialDebt;
    }

    public void PayDebt(int amount)
    {
        if (amount <= 0) return;

        currentDebt = Mathf.Max(0, currentDebt - amount);
        OnDebtChanged?.Invoke(currentDebt);
    }
}
