using UnityEngine;

/// <summary>
/// Centralized release balance configuration for Debt Hunt (1-4 co-op players, 6-day / ~27 min run).
/// Stored as Assets/Settings/GameBalanceConfig.asset and referenced by GameManager, BaseGenerator,
/// WerewolfAI, PlayerController, SwampZone, and BaseTerminalUI.
/// </summary>
[CreateAssetMenu(fileName = "GameBalanceConfig", menuName = "DebtHunt/Game Balance Config")]
public class GameBalanceConfig : ScriptableObject
{
    public static GameBalanceConfig Active { get; set; }

    [Header("Economy & Debt Scaling (1-4 Players)")]
    [Min(100)] public int baseSinglePlayerDebt = 1000;
    [Min(0)] public int debtPerAdditionalPlayer = 500;
    [Min(0)] public int reviveCost = 150;

    [Header("Shop Prices ($)")]
    [Min(1)] public int medkitPrice = 60;
    [Min(1)] public int fuelCanisterPrice = 80;
    [Min(1)] public int flarePrice = 70;
    [Min(1)] public int huntingWeaponPrice = 150;
    [Min(1)] public int defibrillatorPrice = 200;

    [Header("Natural Resources & Stacking")]
    [Range(1, 50)] public int naturalResourceMaxStack = 20;
    [Min(1)] public int forestMushroomValue = 20;
    [Min(1)] public int berryClusterValue = 25;
    [Min(1)] public int swampMushroomValue = 50;

    [Header("Base Generator & Fuel Economy (~1.5-2 Nights per Canister)")]
    [Min(10f)] public float generatorMaxFuel = 100f;
    [Min(0f)] public float generatorStartingFuel = 35f;
    [Min(5f)] public float canisterFuelAmount = 50f;
    [Min(0.05f)] public float generatorFuelConsumptionPerSecond = 0.25f;
    [Min(5f)] public float generatorLowFuelWarningSeconds = 25f;

    [Header("Player Survival & Sprint Stamina")]
    [Range(1, 5)] public int playerMaxHearts = 2;
    [Min(10f)] public float maxStamina = 100f;
    [Min(1f)] public float sprintStaminaDrainPerSecond = 22f;
    [Min(1f)] public float staminaRegenPerSecond = 16f;
    [Min(0f)] public float staminaRegenDelay = 0.75f;
    [Min(0f)] public float exhaustedLockDuration = 1.6f;
    [Range(0.2f, 1f)] public float swampSlowMultiplier = 0.5f;

    [Header("Werewolf AI & Final Hunt Boss Scaling")]
    [Min(20f)] public float werewolfBaseHealth = 100f;
    [Min(0f)] public float werewolfHealthPerExtraPlayer = 40f;
    [Range(0.3f, 1.5f)] public float werewolfAlertDuration = 0.75f;
    [Range(2f, 8f)] public float werewolfSearchDuration = 4.5f;
    [Min(10f)] public float werewolfRetreatMinDistance = 25f;
    [Min(15f)] public float werewolfRetreatMaxDistance = 35f;

    public int CalculateDebtForPlayerCount(int playerCount)
    {
        int clamped = Mathf.Clamp(playerCount, 1, 4);
        return baseSinglePlayerDebt + (clamped - 1) * debtPerAdditionalPlayer;
    }

    public float CalculateWerewolfHealthForPlayerCount(int playerCount)
    {
        int clamped = Mathf.Clamp(playerCount, 1, 4);
        return werewolfBaseHealth + (clamped - 1) * werewolfHealthPerExtraPlayer;
    }

    public int GetShopPrice(int shopIndex)
    {
        switch (shopIndex)
        {
            case 0: return medkitPrice;
            case 1: return fuelCanisterPrice;
            case 2: return defibrillatorPrice;
            case 3: return flarePrice;
            case 4: return huntingWeaponPrice;
            default: return 0;
        }
    }
}
