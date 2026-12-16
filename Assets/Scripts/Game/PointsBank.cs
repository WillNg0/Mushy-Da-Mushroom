using System;
using UnityEngine;

public class PointsBank : MonoBehaviour
{
    public int Points { get; private set; }
    public event Action<int> Changed;

    public void Add(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        Points += amount;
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
