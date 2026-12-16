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

    public int Tier { get; private set; }
    public bool FullyUpgraded => Tier >= tiers.Length;
    public int CurrentDamage => Tier == 0 ? startingDamage : tiers[Tier - 1].damage;
    public int NextCost => FullyUpgraded ? 0 : tiers[Tier].cost;
    public int NextDamage => FullyUpgraded ? CurrentDamage : tiers[Tier].damage;
    public event Action Changed;

    private PointsBank pointsBank;

    private void Awake()
    {
        pointsBank = GetComponent<PointsBank>();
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
        return Tier == 0 ? baseDamage : CurrentDamage;
    }
}
