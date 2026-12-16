using System;
using System.Collections.Generic;
using UnityEngine;

public class RoundManager : MonoBehaviour
{
    public enum RoundState
    {
        Intermission,
        Active
    }

    [Header("Timing")]
    [Min(0f)] public float firstRoundDelay = 2f;
    [Min(0f)] public float breakDuration = 4f;
    [Tooltip("First round to play.")]
    [Min(1)] public int startingRound = 1;

    [Header("Round size")]
    [Min(1)] public int enemiesPerRound = 6;
    [Min(1)] public int maximumAlive = 6;
    [Min(0.1f)] public float spawnPace = 0.75f;

    [Header("Difficulty per round")]
    [Min(0)] public int additionalEnemiesPerRound = 1;
    [Min(0)] public int additionalAlivePerRound = 1;
    [Min(1)] public int aliveLimit = 14;
    [Min(0f)] public float spawnPaceReduction = 0.05f;
    [Min(0.1f)] public float minimumSpawnPace = 0.4f;
    [Min(0f)] public float healthIncreasePerRound = 0.15f;
    [Min(0f)] public float speedIncreasePerRound = 0.03f;
    [Min(1f)] public float maximumSpeedMultiplier = 1.3f;

    public int CurrentRoundSize => GetRoundSize(Round);
    public int CurrentAliveLimit => GetAliveLimit(Round);
    public float CurrentSpawnPace => GetSpawnPace(Round);
    public float HealthMultiplier => GetHealthMultiplier(Round);
    public float SpeedMultiplier => GetSpeedMultiplier(Round);

    public int GetRoundSize(int round)
    {
        return enemiesPerRound + additionalEnemiesPerRound * Mathf.Max(0, round - 1);
    }

    public int GetAliveLimit(int round)
    {
        return Mathf.Min(maximumAlive + additionalAlivePerRound * Mathf.Max(0, round - 1), aliveLimit);
    }

    public float GetSpawnPace(int round)
    {
        return Mathf.Max(minimumSpawnPace, spawnPace - spawnPaceReduction * Mathf.Max(0, round - 1));
    }

    public float GetHealthMultiplier(int round)
    {
        return 1f + healthIncreasePerRound * Mathf.Max(0, round - 1);
    }

    public float GetSpeedMultiplier(int round)
    {
        return Mathf.Min(1f + speedIncreasePerRound * Mathf.Max(0, round - 1), maximumSpeedMultiplier);
    }

    public int Round { get; private set; }
    public RoundState State { get; private set; } = RoundState.Intermission;
    public float BreakTimeLeft => Mathf.Max(0f, breakEndsAt - Time.time);
    public int AliveCount => livingEnemies.Count;
    // Includes enemies that have not spawned yet.
    public int EnemiesRemaining => enemiesToSpawn + livingEnemies.Count;
    public Health Player { get; private set; }

    public event Action<int> RoundStarted;
    public event Action<int> RoundCompleted;
    public event Action<Health, EnemyAreaSpawner.EnemyType> EnemyKilled;

    private readonly List<EnemyAreaSpawner> spawners = new List<EnemyAreaSpawner>();
    private readonly List<EnemyAreaSpawner> eligibleSpawners = new List<EnemyAreaSpawner>();
    private readonly Dictionary<Health, EnemyAreaSpawner.EnemyType> livingEnemies =
        new Dictionary<Health, EnemyAreaSpawner.EnemyType>();
    private readonly List<Health> missingEnemies = new List<Health>();
    private int enemiesToSpawn;
    private float breakEndsAt;
    private float nextSpawnAt;

    private void Start()
    {
        foreach (EnemyAreaSpawner spawner in FindObjectsByType<EnemyAreaSpawner>())
        {
            if (spawner.IsConfigured)
            {
                spawners.Add(spawner);
                if (Player == null)
                {
                    Player = spawner.player;
                }
            }
        }

        if (spawners.Count == 0)
        {
            Debug.LogError("RoundManager found no configured EnemyAreaSpawner in the scene.", this);
            enabled = false;
            return;
        }

        Round = startingRound - 1;
        BeginBreak(firstRoundDelay);
    }

    private void Update()
    {
        if (Player != null && Player.IsDead)
        {
            // Pause the spawn and break timers while the player is dead.
            breakEndsAt += Time.deltaTime;
            nextSpawnAt += Time.deltaTime;
            return;
        }

        RemoveMissingEnemies();

        if (State == RoundState.Intermission)
        {
            if (Time.time >= breakEndsAt)
            {
                StartNextRound();
            }
            return;
        }

        if (enemiesToSpawn > 0 && livingEnemies.Count < CurrentAliveLimit && Time.time >= nextSpawnAt)
        {
            nextSpawnAt = Time.time + (TrySpawnOne() ? CurrentSpawnPace : 0.5f);
        }

        if (enemiesToSpawn == 0 && livingEnemies.Count == 0)
        {
            CompleteRound();
        }
    }

    private void StartNextRound()
    {
        Round++;
        enemiesToSpawn = CurrentRoundSize;
        State = RoundState.Active;
        nextSpawnAt = Time.time;
        RoundStarted?.Invoke(Round);
    }

    private void CompleteRound()
    {
        RoundCompleted?.Invoke(Round);
        BeginBreak(breakDuration);
    }

    private void BeginBreak(float duration)
    {
        State = RoundState.Intermission;
        breakEndsAt = Time.time + duration;
    }

    private bool TrySpawnOne()
    {
        eligibleSpawners.Clear();
        foreach (EnemyAreaSpawner spawner in spawners)
        {
            if (spawner != null && spawner.HasEligibleType(Round))
            {
                eligibleSpawners.Add(spawner);
            }
        }

        if (eligibleSpawners.Count == 0)
        {
            return false;
        }

        EnemyAreaSpawner area = eligibleSpawners[UnityEngine.Random.Range(0, eligibleSpawners.Count)];
        if (!area.TrySpawnEnemy(Round, out Health enemy, out EnemyAreaSpawner.EnemyType type, HealthMultiplier, SpeedMultiplier))
        {
            return false;
        }

        enemiesToSpawn--;
        livingEnemies.Add(enemy, type);
        enemy.Died += OnEnemyDied;
        return true;
    }

    private void OnEnemyDied(Health enemy)
    {
        enemy.Died -= OnEnemyDied;
        if (livingEnemies.TryGetValue(enemy, out EnemyAreaSpawner.EnemyType type))
        {
            livingEnemies.Remove(enemy);
            EnemyKilled?.Invoke(enemy, type);
        }
    }

    // Replace enemies removed without a death event so the round can still finish.
    private void RemoveMissingEnemies()
    {
        missingEnemies.Clear();
        foreach (Health enemy in livingEnemies.Keys)
        {
            if (enemy == null)
            {
                missingEnemies.Add(enemy);
            }
        }

        foreach (Health enemy in missingEnemies)
        {
            livingEnemies.Remove(enemy);
            enemiesToSpawn++;
        }
    }

    public void KillAllEnemies()
    {
        foreach (Health enemy in new List<Health>(livingEnemies.Keys))
        {
            if (enemy != null && !enemy.IsDead)
            {
                enemy.TakeDamage(enemy.CurrentHealth);
            }
        }
    }

    public void SkipToNextRound()
    {
        if (State == RoundState.Active)
        {
            enemiesToSpawn = 0;
            KillAllEnemies();
            RemoveMissingEnemies();
            enemiesToSpawn = 0;
            RoundCompleted?.Invoke(Round);
        }
        BeginBreak(0f);
    }

    public string DescribeRound()
    {
        return "Round " + Round + " (" + State + "): " + CurrentRoundSize + " enemies, max " + CurrentAliveLimit
            + " alive, one every " + CurrentSpawnPace.ToString("0.00") + "s. Remaining " + EnemiesRemaining
            + ", alive " + livingEnemies.Count + ". Health x" + HealthMultiplier.ToString("0.00")
            + ", speed x" + SpeedMultiplier.ToString("0.00") + ". Player health "
            + (Player != null ? Player.CurrentHealth + "/" + Player.maxHealth : "missing") + ".";
    }

    private void OnDestroy()
    {
        foreach (Health enemy in livingEnemies.Keys)
        {
            if (enemy != null)
            {
                enemy.Died -= OnEnemyDied;
            }
        }
    }
}
