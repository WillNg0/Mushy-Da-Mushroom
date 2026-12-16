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

    [Serializable]
    public class SpecialRound
    {
        public string title;
        public string fallbackTitle;
        [Min(1)] public int firstRound = 5;
        [Min(1)] public int repeatEvery = 10;
        public GameObject[] enemies;
        public GameObject[] fallbackEnemies;
        [Min(0.1f)] public float countMultiplier = 1f;
        [Min(1)] public int countLimit = 18;
        [Min(1)] public int aliveLimit = 8;
        [Min(0.1f)] public float spawnPace = .3f;
        [Range(0f, 1f)] public float healthGrowthMultiplier = .5f;
        [Min(0)] public int completionPoints = 300;
    }

    [Header("Timing")]
    [Min(0f)] public float firstRoundDelay = 2f;
    [Min(0f)] public float breakDuration = 4f;
    [Tooltip("First round to play.")]
    [Min(1)] public int startingRound = 1;

    [Header("Round size")]
    [Min(1)] public int enemiesPerRound = 6;
    [Min(1)] public int maximumAlive = 6;
    [Min(0.1f)] public float spawnPace = 0.4f;

    [Header("Difficulty per round")]
    [Min(0)] public int additionalEnemiesPerRound = 1;
    [Min(0)] public int additionalAlivePerRound = 1;
    [Min(1)] public int aliveLimit = 14;
    [Min(0f)] public float spawnPaceReduction = 0.025f;
    [Min(0.1f)] public float minimumSpawnPace = 0.2f;
    [Min(0f)] public float healthIncreasePerRound = 0.15f;
    [Min(0f)] public float speedIncreasePerRound = 0.03f;
    [Min(1f)] public float maximumSpeedMultiplier = 1.3f;

    [Header("Special rounds")]
    public SpecialRound[] specialRounds = new SpecialRound[0];

    [Header("Enemy round unlocks")]
    public EnemyAreaSpawner.EnemyType[] enemyRoster = new EnemyAreaSpawner.EnemyType[0];

    public SpecialRound CurrentSpecialRound { get; private set; }
    public string SpecialRoundTitle { get; private set; }
    public bool IsSpecialRound => CurrentSpecialRound != null;

    public int CurrentRoundSize => IsSpecialRound
        ? Mathf.Clamp(Mathf.CeilToInt(GetRoundSize(Round) * CurrentSpecialRound.countMultiplier), 1, CurrentSpecialRound.countLimit)
        : GetRoundSize(Round);
    public int CurrentAliveLimit => IsSpecialRound ? Mathf.Min(GetAliveLimit(Round), CurrentSpecialRound.aliveLimit) : GetAliveLimit(Round);
    public float CurrentSpawnPace => IsSpecialRound ? CurrentSpecialRound.spawnPace : GetSpawnPace(Round);
    public float HealthMultiplier => IsSpecialRound
        ? 1f + (GetHealthMultiplier(Round) - 1f) * CurrentSpecialRound.healthGrowthMultiplier : GetHealthMultiplier(Round);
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

    public bool IsClearingEnemies { get; private set; }
    public bool IsSporeBurstActive { get; private set; }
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
    private readonly List<EnemyAreaSpawner.EnemyType> allEnemyTypes = new List<EnemyAreaSpawner.EnemyType>();
    private readonly List<EnemyAreaSpawner.EnemyType> spawnBag = new List<EnemyAreaSpawner.EnemyType>();
    private readonly List<EnemyAreaSpawner.EnemyType> spawnCandidates = new List<EnemyAreaSpawner.EnemyType>();
    private readonly HashSet<GameObject> introducedEnemies = new HashSet<GameObject>();
    private int enemiesToSpawn;
    private float breakEndsAt;
    private float nextSpawnAt;
    private PointsBank pointsBank;
    private readonly List<EnemyAreaSpawner.EnemyType> specialTypes = new List<EnemyAreaSpawner.EnemyType>();
    private readonly List<EnemyAreaSpawner.EnemyType> eligibleSpecialTypes = new List<EnemyAreaSpawner.EnemyType>();

    private void Start()
    {
        pointsBank = GetComponent<PointsBank>();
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

        if (enemyRoster.Length > 0)
        {
            foreach (EnemyAreaSpawner.EnemyType type in enemyRoster) AddEnemyType(type);
        }
        else
        {
            foreach (EnemyAreaSpawner area in spawners)
                foreach (EnemyAreaSpawner.EnemyType type in area.enemyTypes) AddEnemyType(type);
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
            nextSpawnAt = Time.time + (TrySpawnOne() ? CurrentSpawnPace : 0.15f);
        }

        if (enemiesToSpawn == 0 && livingEnemies.Count == 0)
        {
            CompleteRound();
        }
    }

    private void StartNextRound()
    {
        Round++;
        ConfigureSpecialRound();
        spawnBag.Clear();
        if (!IsSpecialRound) RefillSpawnBag();
        enemiesToSpawn = CurrentRoundSize;
        State = RoundState.Active;
        nextSpawnAt = Time.time;
        RoundStarted?.Invoke(Round);
    }

    private void CompleteRound()
    {
        if (IsSpecialRound && pointsBank != null)
        {
            pointsBank.Add(CurrentSpecialRound.completionPoints);
        }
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
        if (enemiesToSpawn <= 0 || livingEnemies.Count >= CurrentAliveLimit) return false;
        if (IsSpecialRound)
        {
            return TrySpawnSpecialEnemy();
        }
        if (spawnBag.Count == 0) RefillSpawnBag();
        CollectSpawnCandidates();
        if (spawnCandidates.Count == 0)
        {
            RefillSpawnBag();
            CollectSpawnCandidates();
        }
        while (spawnCandidates.Count > 0)
        {
            List<EnemyAreaSpawner.EnemyType> newTypes = spawnCandidates.FindAll(type => !introducedEnemies.Contains(type.prefab));
            EnemyAreaSpawner.EnemyType selected = PickWeightedType(newTypes.Count > 0 ? newTypes : spawnCandidates);
            if (TrySpawnTypeInOpenArea(selected)) return true;
            spawnCandidates.Remove(selected);
        }
        return false;
    }

    private void AddEnemyType(EnemyAreaSpawner.EnemyType type)
    {
        if (type != null && type.prefab != null && type.weight > 0f
            && !allEnemyTypes.Exists(existing => existing.prefab == type.prefab)) allEnemyTypes.Add(type);
    }

    private void RefillSpawnBag()
    {
        foreach (EnemyAreaSpawner.EnemyType type in allEnemyTypes)
        {
            if (type.firstRound <= Round && !spawnBag.Contains(type)) spawnBag.Add(type);
        }
    }

    private void CollectSpawnCandidates()
    {
        spawnCandidates.Clear();
        foreach (EnemyAreaSpawner.EnemyType type in spawnBag)
        {
            if (type.firstRound > Round) continue;
            CollectSpawnAreas(type);
            if (eligibleSpawners.Count > 0) spawnCandidates.Add(type);
        }
    }

    private EnemyAreaSpawner.EnemyType PickWeightedType(List<EnemyAreaSpawner.EnemyType> types)
    {
        float total = 0f;
        foreach (EnemyAreaSpawner.EnemyType type in types) total += type.weight;
        float roll = UnityEngine.Random.value * total;
        foreach (EnemyAreaSpawner.EnemyType type in types)
        {
            roll -= type.weight;
            if (roll <= 0f) return type;
        }
        return types[types.Count - 1];
    }

    private bool TrySpawnTypeInOpenArea(EnemyAreaSpawner.EnemyType type)
    {
        CollectSpawnAreas(type);
        if (eligibleSpawners.Count == 0) return false;
        int start = UnityEngine.Random.Range(0, eligibleSpawners.Count);
        for (int i = 0; i < eligibleSpawners.Count; i++)
        {
            EnemyAreaSpawner area = eligibleSpawners[(start + i) % eligibleSpawners.Count];
            if (area.TrySpawnType(type, out Health enemy, HealthMultiplier, SpeedMultiplier))
            {
                TrackEnemy(enemy, type);
                return true;
            }
        }
        return false;
    }

    public SpecialRound GetSpecialRound(int round)
    {
        foreach (SpecialRound special in specialRounds)
        {
            if (special != null && round >= special.firstRound
                && (round - special.firstRound) % Mathf.Max(1, special.repeatEvery) == 0)
            {
                return special;
            }
        }
        return null;
    }

    private void ConfigureSpecialRound()
    {
        CurrentSpecialRound = GetSpecialRound(Round);
        SpecialRoundTitle = "";
        specialTypes.Clear();
        if (!IsSpecialRound) return;

        CollectSpecialTypes(CurrentSpecialRound.enemies);
        SpecialRoundTitle = CurrentSpecialRound.title;
        if (specialTypes.Count == 0)
        {
            CollectSpecialTypes(CurrentSpecialRound.fallbackEnemies);
            SpecialRoundTitle = CurrentSpecialRound.fallbackTitle;
        }
        if (specialTypes.Count == 0)
        {
            Debug.LogWarning("No unlocked enemies for this special round; using an ordinary round.", this);
            CurrentSpecialRound = null;
            SpecialRoundTitle = "";
        }
    }

    private void CollectSpecialTypes(GameObject[] prefabs)
    {
        if (prefabs == null) return;
        foreach (EnemyAreaSpawner.EnemyType type in allEnemyTypes)
        {
            if (type.firstRound <= Round && Array.IndexOf(prefabs, type.prefab) >= 0) specialTypes.Add(type);
        }
    }

    private void CollectSpawnAreas(EnemyAreaSpawner.EnemyType type)
    {
        eligibleSpawners.Clear();
        int alive = 0;
        foreach (EnemyAreaSpawner.EnemyType living in livingEnemies.Values)
        {
            if (living.prefab == type.prefab) alive++;
        }
        if (alive >= type.maximumAlive) return;

        foreach (EnemyAreaSpawner area in spawners)
        {
            if (area != null && area.CanSpawnType(type)) eligibleSpawners.Add(area);
        }
    }

    private bool TrySpawnSpecialEnemy()
    {
        eligibleSpecialTypes.Clear();
        foreach (EnemyAreaSpawner.EnemyType type in specialTypes)
        {
            CollectSpawnAreas(type);
            if (eligibleSpawners.Count > 0) eligibleSpecialTypes.Add(type);
        }
        return eligibleSpecialTypes.Count > 0 && TrySpawnTypeInOpenArea(PickWeightedType(eligibleSpecialTypes));
    }
    private void TrackEnemy(Health enemy, EnemyAreaSpawner.EnemyType type)
    {
        spawnBag.Remove(type);
        introducedEnemies.Add(type.prefab);
        enemiesToSpawn--;
        livingEnemies.Add(enemy, type);
        enemy.Died += OnEnemyDied;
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

    public int CountNearbyEnemies(float radius)
    {
        if (Player == null) return 0;
        int count = 0;
        foreach (Health enemy in livingEnemies.Keys)
        {
            if (enemy != null && !enemy.IsDead
                && (enemy.transform.position - Player.transform.position).sqrMagnitude <= radius * radius)
            {
                count++;
            }
        }
        return count;
    }

    public void SporeBurst()
    {
        bool wasBursting = IsSporeBurstActive;
        IsSporeBurstActive = true;
        try
        {
            KillAllEnemies();
        }
        finally
        {
            IsSporeBurstActive = wasBursting;
        }
    }

    public void KillAllEnemies()
    {
        bool wasClearing = IsClearingEnemies;
        IsClearingEnemies = true;
        try
        {
            foreach (Health enemy in new List<Health>(livingEnemies.Keys))
            {
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(enemy.CurrentHealth);
                }
            }
        }
        finally
        {
            IsClearingEnemies = wasClearing;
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
        return "Round " + Round + (IsSpecialRound ? " - " + SpecialRoundTitle : "") + " (" + State + "): " + CurrentRoundSize + " enemies, max " + CurrentAliveLimit
            + " alive, one every " + CurrentSpawnPace.ToString("0.00") + "s. Remaining " + EnemiesRemaining
            + ", alive " + livingEnemies.Count + ". Health x" + HealthMultiplier.ToString("0.00")
            + ", speed x" + SpeedMultiplier.ToString("0.00") + ". Player health "
            + (Player != null ? Player.CurrentHealth + "/" + Player.maxHealth : "missing") + ".";
    }

    public void SkipToNextSpecialRound()
    {
        if (specialRounds.Length == 0) return;
        int next = int.MaxValue;
        foreach (SpecialRound special in specialRounds)
        {
            if (special == null) continue;
            int candidate = special.firstRound;
            if (candidate <= Round)
            {
                candidate += ((Round - candidate) / Mathf.Max(1, special.repeatEvery) + 1) * Mathf.Max(1, special.repeatEvery);
            }
            next = Mathf.Min(next, candidate);
        }
        if (next == int.MaxValue) return;
        SkipToNextRound();
        Round = next - 1;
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
