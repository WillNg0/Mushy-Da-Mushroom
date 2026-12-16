using System;
using UnityEngine;

public class PointsBank : MonoBehaviour
{
    [Min(1f)] public float doublePointsDuration = 12f;
    public float DoublePointsSecondsLeft { get; private set; }
    public bool DoublePointsActive => DoublePointsSecondsLeft > 0f;
    public int ActivePointsMultiplier => DoublePointsActive ? stackedMultiplier : 1;
    public event Action DoublePointsStarted;
    public int Points { get; private set; }
    public event Action<int> Changed;

    private RoundManager rounds;
    private int stackedMultiplier = 1;

    private void Awake()
    {
        rounds = GetComponent<RoundManager>();
    }

    private void Update()
    {
        if (DoublePointsActive && rounds != null && rounds.State == RoundManager.RoundState.Active
            && rounds.Player != null && !rounds.Player.IsDead)
        {
            DoublePointsSecondsLeft = Mathf.Max(0f, DoublePointsSecondsLeft - Time.deltaTime);
        }
    }

    public bool TryActivateDoublePoints()
    {
        if (rounds == null || rounds.Player == null || rounds.Player.IsDead) return false;
        stackedMultiplier = (int)Math.Min((long)ActivePointsMultiplier * 2, int.MaxValue);
        DoublePointsSecondsLeft = doublePointsDuration;
        DoublePointsStarted?.Invoke();
        return true;
    }

    public void AddCombatReward(int amount)
    {
        if (amount > 0) Add((int)Math.Min((long)amount * ActivePointsMultiplier, int.MaxValue));
    }

    public void Add(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        Points = (int)Math.Min((long)Points + amount, int.MaxValue);
        Changed?.Invoke(Points);
    }

    public bool TrySpend(int amount)
    {
        if (amount < 0 || Points < amount)
        {
            return false;
        }
        if (amount == 0)
        {
            return true;
        }

        Points -= amount;
        Changed?.Invoke(Points);
        return true;
    }
}
