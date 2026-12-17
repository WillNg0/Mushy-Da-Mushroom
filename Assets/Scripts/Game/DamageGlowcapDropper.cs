using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(RoundManager), typeof(SlingshotUpgrades))]
public class DamageGlowcapDropper : MonoBehaviour
{
    public DamageGlowcap pickupPrefab;
    public DamageGlowcap doublePointsPrefab;
    [Range(0f, 1f)] public float doublePointsChance = .5f;
    public DamageGlowcap fullHealPrefab;
    [Range(0f, 1f)] public float fullHealChance = .25f;
    public DamageGlowcap sporeBurstPrefab;
    [Range(0f, 1f)] public float sporeBurstChance = .15f;
    [Min(1)] public int firstDropRound = 2;
    [Min(0)] public int roundsBetweenDrops = 0;
    [Min(0f)] public float dropCooldown = 5f;
    [Range(0f, 1f)] public float normalChance = 0.08f;
    [Range(0f, 1f)] public float pressureChance = 0.18f;
    [Range(0f, 1f)] public float chanceIncreasePerRound = .015f;
    [Range(0f, 1f)] public float maximumNormalChance = .25f;
    [Range(0f, 1f)] public float maximumPressureChance = .4f;
    [Range(0f, 1f)] public float lowHealthThreshold = 0.4f;
    [Min(1)] public int nearbyEnemyThreshold = 3;
    [Min(1f)] public float pressureRadius = 8f;
    [Min(1)] public int minimumEnemiesRemaining = 3;

    [Header("Pickup Audio")]
    [SerializeField] private AudioClip pickupClip;
    [SerializeField, Min(0f)] private float pickupClipStart = 0.06f;
    [SerializeField, Range(0f, 1f)] private float pickupVolume = 0.032f;
    [SerializeField, Range(0.5f, 2f)] private float pickupPitch = 1.16f;

    public DamageGlowcap WaitingPickup { get; private set; }

    private RoundManager rounds;
    private SlingshotUpgrades upgrades;
    private AudioSource pickupAudio;
    private int nextDropRound;
    private float nextDropAt;
    private bool forceNextDrop;

    private void Awake()
    {
        rounds = GetComponent<RoundManager>();
        upgrades = GetComponent<SlingshotUpgrades>();
        nextDropRound = firstDropRound;

        if (pickupClip != null)
        {
            pickupClip.LoadAudioData();
            pickupAudio = gameObject.AddComponent<AudioSource>();
            pickupAudio.playOnAwake = false;
            pickupAudio.clip = pickupClip;
        }
    }

    internal void PlayPickupSound(DamageGlowcap.PickupType type)
    {
        if (pickupAudio == null)
            return;

        // One voice survives the pickup's destruction and restarts on rapid collections.
        pickupAudio.Stop();
        pickupAudio.timeSamples = Mathf.Clamp(
            Mathf.RoundToInt(pickupClipStart * pickupClip.frequency), 0, pickupClip.samples - 1);
        pickupAudio.volume = pickupVolume;
        pickupAudio.pitch = Mathf.Clamp(pickupPitch + ((int)type - 1.5f) * 0.02f, 0.5f, 2f);
        pickupAudio.Play();
    }

    private void OnEnable()
    {
        rounds.EnemyKilled += OnEnemyKilled;
    }

    private void OnDisable()
    {
        rounds.EnemyKilled -= OnEnemyKilled;
    }

    public void ForceNextDrop()
    {
        forceNextDrop = true;
    }

    public float GetDropChance(int round, bool underPressure)
    {
        if (round < firstDropRound) return 0f;
        float startingChance = underPressure ? pressureChance : normalChance;
        float limit = underPressure ? maximumPressureChance : maximumNormalChance;
        return Mathf.Min(limit, startingChance + (round - firstDropRound) * chanceIncreasePerRound);
    }

    private void OnEnemyKilled(Health enemy, EnemyAreaSpawner.EnemyType type)
    {
        if (pickupPrefab == null || rounds.IsClearingEnemies || rounds.State != RoundManager.RoundState.Active
            || rounds.Player == null || rounds.Player.IsDead || rounds.Round < Mathf.Max(firstDropRound, nextDropRound)
            || Time.time < nextDropAt || rounds.EnemiesRemaining < minimumEnemiesRemaining)
        {
            return;
        }

        bool lowHealth = rounds.Player.CurrentHealth <= rounds.Player.maxHealth * lowHealthThreshold;
        bool surrounded = rounds.CountNearbyEnemies(pressureRadius) >= nearbyEnemyThreshold;
        if (!forceNextDrop && Random.value >= GetDropChance(rounds.Round, lowHealth || surrounded))
        {
            return;
        }

        if (!TryFindDropPosition(enemy.transform.position, out Vector3 position))
        {
            return;
        }

        DamageGlowcap selected = doublePointsPrefab != null && Random.value < doublePointsChance ? doublePointsPrefab : pickupPrefab;
        if (fullHealPrefab != null && Random.value < fullHealChance) selected = fullHealPrefab;
        if (sporeBurstPrefab != null && Random.value < sporeBurstChance) selected = sporeBurstPrefab;
        WaitingPickup = Instantiate(selected, position, Quaternion.identity, transform);
        WaitingPickup.Initialize(rounds.Player, upgrades);
        forceNextDrop = false;
        nextDropRound = rounds.Round + roundsBetweenDrops;
        nextDropAt = Time.time + dropCooldown;
    }

    private bool TryFindDropPosition(Vector3 origin, out Vector3 position)
    {
        position = Vector3.zero;
        if (!NavMesh.SamplePosition(rounds.Player.transform.position, out NavMeshHit playerFloor, 1.6f, NavMesh.AllAreas))
        {
            return false;
        }

        NavMeshPath path = new NavMeshPath();
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 spread = Random.insideUnitCircle * 1.5f;
            Vector3 candidate = origin + new Vector3(spread.x, 0f, spread.y);
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit floor, 1f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(playerFloor.position, floor.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            if (Physics.CheckCapsule(floor.position + Vector3.up * .4f, floor.position + Vector3.up * .85f,
                .35f, ~0, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            position = floor.position;
            return true;
        }
        return false;
    }
}
