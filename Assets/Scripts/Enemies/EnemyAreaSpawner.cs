using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyAreaSpawner : MonoBehaviour
{
    private const int HitPoints = 10;

    [Serializable]
    public class EnemyType
    {
        public GameObject prefab;
        [Tooltip("Relative spawn chance within this area.")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("First round this enemy can spawn.")]
        [Min(1)] public int firstRound = 1;
        [Min(1)] public int maximumAlive = 2;
        [Min(0)] public int killPoints = 50;
    }

    public Health player;
    public MapGate requiredGate;
    public Transform[] spawnPoints;
    public Transform enemyContainer;
    public EnemyType[] enemyTypes;
    [Min(1f)] public float minimumPlayerDistance = 6f;
    [Min(0f)] public float spawnSpread = 1.5f;

    public int AliveCount => livingEnemies.Count;
    public bool IsOpen
    {
        get
        {
            if (requiredGate == null || requiredGate.IsUnlocked) return true;
            if (string.IsNullOrEmpty(requiredGate.unlockGroup) || areaGates == null) return false;

            foreach (MapGate gate in areaGates)
            {
                if (gate != null && gate.gameObject.scene == gameObject.scene
                    && gate.unlockGroup == requiredGate.unlockGroup && gate.IsUnlocked)
                {
                    return true;
                }
            }
            return false;
        }
    }
    public bool IsConfigured { get; private set; }

    private class SpawnedEnemy
    {
        public Health health;
        public EnemyType type;
    }

    private PointsBank pointsBank;
    private RoundManager rounds;
    private MapGate[] areaGates;

    private readonly List<SpawnedEnemy> livingEnemies = new List<SpawnedEnemy>();
    private readonly List<int> candidates = new List<int>();

    private void Awake()
    {
        areaGates = FindObjectsByType<MapGate>();
        pointsBank = FindAnyObjectByType<PointsBank>();
        rounds = FindAnyObjectByType<RoundManager>();
        IsConfigured = player != null && enemyContainer != null && spawnPoints != null && spawnPoints.Length > 0
            && enemyTypes != null && enemyTypes.Length > 0;
        if (!IsConfigured)
        {
            Debug.LogError("Assign a player, enemy container, spawn points, and enemy types to " + name + ".", this);
        }
    }

    public bool HasEligibleType(int round)
    {
        RemoveMissingEnemies();
        return IsConfigured && IsOpen && CollectCandidates(round) > 0;
    }

    public bool TrySpawnEnemy(int round, out Health spawned, out EnemyType type,
        float healthMultiplier = 1f, float speedMultiplier = 1f)
    {
        spawned = null;
        type = null;
        RemoveMissingEnemies();
        if (!IsConfigured || !IsOpen || player == null || player.IsDead || CollectCandidates(round) == 0)
        {
            return false;
        }

        int typeIndex = PickEnemyType();
        type = enemyTypes[typeIndex];
        if (!TrySpawn(type.prefab, type, out spawned, healthMultiplier, speedMultiplier))
        {
            type = null;
            return false;
        }
        return true;
    }

    public bool CanSpawnType(EnemyType type)
    {
        RemoveMissingEnemies();
        return IsConfigured && IsOpen && type != null && type.prefab != null
            && CountEnemies(type.prefab) < type.maximumAlive;
    }

    public bool TrySpawnType(EnemyType type, out Health spawned, float healthMultiplier, float speedMultiplier)
    {
        spawned = null;
        return CanSpawnType(type) && player != null && !player.IsDead
            && TrySpawn(type.prefab, type, out spawned, healthMultiplier, speedMultiplier);
    }

    private int CollectCandidates(int round)
    {
        candidates.Clear();
        for (int i = 0; i < enemyTypes.Length; i++)
        {
            EnemyType type = enemyTypes[i];
            if (type.prefab != null && type.weight > 0f && type.firstRound <= round
                && CountEnemies(type.prefab) < type.maximumAlive)
            {
                candidates.Add(i);
            }
        }
        return candidates.Count;
    }

    private int PickEnemyType()
    {
        float total = 0f;
        foreach (int index in candidates)
        {
            total += enemyTypes[index].weight;
        }

        float roll = UnityEngine.Random.value * total;
        foreach (int index in candidates)
        {
            roll -= enemyTypes[index].weight;
            if (roll <= 0f)
            {
                return index;
            }
        }
        return candidates[candidates.Count - 1];
    }

    private int CountEnemies(GameObject prefab)
    {
        int count = 0;
        foreach (SpawnedEnemy enemy in livingEnemies)
        {
            if (enemy.type.prefab == prefab)
            {
                count++;
            }
        }
        return count;
    }

    private bool TrySpawn(GameObject prefab, EnemyType type, out Health health,
        float healthMultiplier, float speedMultiplier)
    {
        health = null;
        NavMeshAgent settings = prefab.GetComponent<NavMeshAgent>();
        if (settings == null || prefab.GetComponent<Health>() == null)
        {
            return false;
        }

        NavMeshPath spawnPath = new NavMeshPath();

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Transform point = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
            if (point == null)
            {
                continue;
            }

            Vector2 spread = UnityEngine.Random.insideUnitCircle * spawnSpread;
            Vector3 candidate = point.position + new Vector3(spread.x, 0, spread.y);
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit floor, 1f, settings.areaMask)
                || Vector3.Distance(candidate, floor.position) > 1f
                || Vector3.Distance(floor.position, player.transform.position) < minimumPlayerDistance)
            {
                continue;
            }

            // Keep the random offset on the same connected surface as its spawn point.
            if (!NavMesh.CalculatePath(point.position, floor.position, settings.areaMask, spawnPath)
                || spawnPath.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            // Keep the spawn volume clear of scenery and other enemies.
            float radius = Mathf.Max(0.2f, settings.radius);
            Vector3 bottom = floor.position + Vector3.up * (radius + 0.1f);
            Vector3 top = floor.position + Vector3.up * Mathf.Max(radius + 0.1f, settings.height - radius);
            if (Physics.CheckCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            Vector3 facing = Vector3.ProjectOnPlane(player.transform.position - floor.position, Vector3.up);
            Quaternion rotation = facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing) : point.rotation;
            GameObject instance = Instantiate(prefab, floor.position, rotation, enemyContainer);
            instance.name = prefab.name;
            health = instance.GetComponent<Health>();
            health.SetMaxHealth(Mathf.RoundToInt(health.maxHealth * Mathf.Max(1f, healthMultiplier)));
            ApplyMovementScale(instance, Mathf.Max(1f, speedMultiplier));
            if (!AssignTarget(instance))
            {
                Destroy(instance);
                health = null;
                return false;
            }

            if (instance.TryGetComponent(out FlyingEnemy flyer))
            {
                flyer.projectileContainer = enemyContainer;
            }

            livingEnemies.Add(new SpawnedEnemy { health = health, type = type });
            health.Damaged += OnEnemyDamaged;
            health.Died += OnEnemyDied;
            return true;
        }

        return false;
    }

    private void ApplyMovementScale(GameObject enemy, float multiplier)
    {
        if (enemy.TryGetComponent(out SlimeEnemy slime))
        {
            slime.moveSpeed *= multiplier;
        }
        else if (enemy.TryGetComponent(out FlyingEnemy flyer))
        {
            flyer.moveSpeed *= multiplier;
        }
        else if (enemy.TryGetComponent(out ChargingMushroom mushroom))
        {
            mushroom.moveSpeed *= multiplier;
            mushroom.chargeSpeed *= multiplier;
        }
        else if (enemy.TryGetComponent(out RockGolem golem))
        {
            golem.moveSpeed *= multiplier;
        }
    }

    private bool AssignTarget(GameObject enemy)
    {
        if (enemy.TryGetComponent(out SlimeEnemy slime))
        {
            slime.SetTarget(player);
        }
        else if (enemy.TryGetComponent(out FlyingEnemy flyer))
        {
            flyer.SetTarget(player);
        }
        else if (enemy.TryGetComponent(out ChargingMushroom mushroom))
        {
            mushroom.SetTarget(player);
        }
        else if (enemy.TryGetComponent(out RockGolem golem))
        {
            golem.SetTarget(player);
        }
        else
        {
            return false;
        }

        return true;
    }

    private void OnEnemyDamaged(Health source)
    {
        if (pointsBank != null && (rounds == null || !rounds.IsSporeBurstActive))
        {
            pointsBank.AddCombatReward(HitPoints);
        }
    }

    private void OnEnemyDied(Health source)
    {
        source.Damaged -= OnEnemyDamaged;
        source.Died -= OnEnemyDied;

        SpawnedEnemy enemy = livingEnemies.Find(entry => entry.health == source);
        if (enemy != null)
        {
            livingEnemies.Remove(enemy);
            if (pointsBank != null)
            {
                pointsBank.AddCombatReward(enemy.type.killPoints);
            }
        }
    }

    private void RemoveMissingEnemies()
    {
        for (int i = livingEnemies.Count - 1; i >= 0; i--)
        {
            Health health = livingEnemies[i].health;
            if (health == null || health.IsDead)
            {
                if (health != null)
                {
                    health.Damaged -= OnEnemyDamaged;
                    health.Died -= OnEnemyDied;
                }
                livingEnemies.RemoveAt(i);
            }
        }
    }

    private void OnDestroy()
    {
        foreach (SpawnedEnemy enemy in livingEnemies)
        {
            if (enemy.health != null)
            {
                enemy.health.Damaged -= OnEnemyDamaged;
                enemy.health.Died -= OnEnemyDied;
            }
        }
    }
}
