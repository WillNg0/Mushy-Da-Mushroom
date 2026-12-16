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

    [Min(1f)] public float boostMultiplier = 2f;
    [Min(1f)] public float boostDuration = 8f;

    public float BoostSecondsLeft { get; private set; }
    public bool BoostActive => BoostSecondsLeft > 0f;
    public float ActiveBoostMultiplier => BoostActive ? stackedMultiplier : 1f;
    public event Action BoostStarted;

    public int Tier { get; private set; }
    public bool FullyUpgraded => Tier >= tiers.Length;
    public int CurrentDamage => Tier == 0 ? startingDamage : tiers[Tier - 1].damage;
    public int NextCost => FullyUpgraded ? 0 : tiers[Tier].cost;
    public int NextDamage => FullyUpgraded ? CurrentDamage : tiers[Tier].damage;
    public event Action Changed;

    private PointsBank pointsBank;
    private RoundManager rounds;
    private float stackedMultiplier = 1f;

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
        return (int)Math.Min(int.MaxValue, Math.Round((double)shotDamage * ActiveBoostMultiplier));
    }
}
