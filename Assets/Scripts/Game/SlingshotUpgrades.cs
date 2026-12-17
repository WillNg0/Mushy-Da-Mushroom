using System;
using UnityEngine;

[RequireComponent(typeof(PointsBank))]
public class SlingshotUpgrades : MonoBehaviour
{
    [Serializable]
    public class UpgradeTier
    {
        [Min(1)] public int damage;
        [Min(0)] public int cost;

        public UpgradeTier(int damage, int cost)
        {
            this.damage = damage;
            this.cost = cost;
        }
    }

    [Min(1)] public int startingDamage = 20;
    public UpgradeTier[] tiers =
    {
        new UpgradeTier(30, 400),
        new UpgradeTier(45, 900),
        new UpgradeTier(65, 1600)
    };

    [Header("Further upgrades")]
    [Min(1.01f)] public float damageGrowthMultiplier = 1.25f;
    [Min(1.01f)] public float priceGrowthMultiplier = 1.5f;

    [Min(1f)] public float boostMultiplier = 2f;
    [Min(1f)] public float boostDuration = 8f;

    public float BoostSecondsLeft { get; private set; }
    public bool BoostActive => BoostSecondsLeft > 0f;
    public float ActiveBoostMultiplier => BoostActive ? stackedMultiplier : 1f;
    public event Action BoostStarted;

    public int Tier { get; private set; }
    public bool FullyUpgraded => CurrentDamage == int.MaxValue;
    public int CurrentDamage => GetTierDamage(Tier);
    public int NextCost => GetTierCost(Tier + 1);
    public int NextDamage => GetTierDamage(Tier + 1);
    public event Action Changed;

    private PointsBank pointsBank;
    private RoundManager rounds;
    private float stackedMultiplier = 1f;

    private int GetTierDamage(int tier)
    {
        if (tier == 0) return startingDamage;
        if (tier <= tiers.Length) return tiers[tier - 1].damage;
        int lastDamage = tiers.Length > 0 ? tiers[tiers.Length - 1].damage : startingDamage;
        return ScaleUpgrade(lastDamage, damageGrowthMultiplier, tier - tiers.Length);
    }

    private int GetTierCost(int tier)
    {
        if (tier <= tiers.Length) return tiers[tier - 1].cost;
        int lastCost = tiers.Length > 0 ? tiers[tiers.Length - 1].cost : 400;
        int steps = tiers.Length > 0 ? tier - tiers.Length : tier - 1;
        return ScaleUpgrade(lastCost, priceGrowthMultiplier, steps);
    }

    private static int ScaleUpgrade(int value, float multiplier, int steps)
    {
        return (int)Math.Min(int.MaxValue, Math.Ceiling(Math.Max(1, value) * Math.Pow(Math.Max(1.01f, multiplier), steps)));
    }

    private void Awake()
    {
        pointsBank = GetComponent<PointsBank>();
        rounds = GetComponent<RoundManager>();
    }

    private void Update()
    {
        if (!BoostActive || rounds == null || rounds.State != RoundManager.RoundState.Active
            || rounds.Player == null || rounds.Player.IsDead)
        {
            return;
        }

        BoostSecondsLeft = Mathf.Max(0f, BoostSecondsLeft - Time.deltaTime);
        if (!BoostActive)
        {
            Changed?.Invoke();
        }
    }

    public bool TryActivateDamageBoost()
    {
        if (rounds == null || rounds.Player == null || rounds.Player.IsDead)
        {
            return false;
        }

        stackedMultiplier = BoostActive ? Mathf.Min(stackedMultiplier * boostMultiplier, float.MaxValue) : boostMultiplier;
        BoostSecondsLeft = boostDuration;
        BoostStarted?.Invoke();
        return true;
    }

    public bool TryPurchaseUpgrade()
    {
        if (FullyUpgraded || !pointsBank.TrySpend(NextCost))
        {
            return false;
        }

        Tier++;
        Changed?.Invoke();
        return true;
    }

    public int GetShotDamage(int baseDamage)
    {
        int shotDamage = Tier == 0 ? baseDamage : CurrentDamage;
        return ApplyDamageBoost(shotDamage);
    }

    internal int ApplyDamageBoost(int damage) =>
        (int)Math.Min(int.MaxValue, Math.Round((double)damage * ActiveBoostMultiplier));
}
