using UnityEngine;

[DefaultExecutionOrder(-1000)]
[RequireComponent(typeof(RoundManager), typeof(SlingshotUpgrades), typeof(DamageGlowcapDropper))]
public class DemoModeSettings : MonoBehaviour
{
    public static bool IsDemoMode { get; private set; }

    [Header("Rounds")]
    public float firstRoundDelay = 1f;
    public float breakDuration = 1f;
    public int enemiesPerRound = 6;
    public int maximumAlive = 6;
    public int additionalEnemiesPerRound;
    public int additionalAlivePerRound;
    public int aliveLimit = 8;
    public float spawnPace = .18f;
    public float spawnPaceReduction = .01f;
    public float minimumSpawnPace = .12f;
    public float healthIncreasePerRound = .05f;
    public float speedIncreasePerRound = .02f;
    public float maximumSpeedMultiplier = 1.2f;
    public RoundManager.SpecialRound[] specialRounds;
    public EnemyAreaSpawner.EnemyType[] enemyRoster;

    [Header("Upgrades")]
    public SlingshotUpgrades.UpgradeTier[] tiers =
    {
        new SlingshotUpgrades.UpgradeTier(35, 150),
        new SlingshotUpgrades.UpgradeTier(55, 300),
        new SlingshotUpgrades.UpgradeTier(85, 500)
    };
    public MapGate[] groveGates;
    public MapGate[] riseGates;
    public int groveCost = 150;
    public int riseCost = 300;

    [Header("Pickups")]
    public int firstDropRound = 1;
    public int minimumEnemiesRemaining;
    public int roundsBetweenDrops;
    public float dropCooldown = 3f;
    [Range(0f, 1f)] public float normalChance = .25f;
    [Range(0f, 1f)] public float pressureChance = .4f;
    [Range(0f, 1f)] public float chanceIncreasePerRound = .03f;
    [Range(0f, 1f)] public float maximumNormalChance = .45f;
    [Range(0f, 1f)] public float maximumPressureChance = .6f;

    public static void SelectMode(bool demo)
    {
        IsDemoMode = demo;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetMode()
    {
        IsDemoMode = false;
    }

    private void Awake()
    {
        if (!IsDemoMode) return;

        RoundManager rounds = GetComponent<RoundManager>();
        rounds.firstRoundDelay = firstRoundDelay;
        rounds.breakDuration = breakDuration;
        rounds.enemiesPerRound = enemiesPerRound;
        rounds.maximumAlive = maximumAlive;
        rounds.additionalEnemiesPerRound = additionalEnemiesPerRound;
        rounds.additionalAlivePerRound = additionalAlivePerRound;
        rounds.aliveLimit = aliveLimit;
        rounds.spawnPace = spawnPace;
        rounds.spawnPaceReduction = spawnPaceReduction;
        rounds.minimumSpawnPace = minimumSpawnPace;
        rounds.healthIncreasePerRound = healthIncreasePerRound;
        rounds.speedIncreasePerRound = speedIncreasePerRound;
        rounds.maximumSpeedMultiplier = maximumSpeedMultiplier;
        rounds.specialRounds = specialRounds;
        rounds.enemyRoster = enemyRoster;
        GetComponent<SlingshotUpgrades>().tiers = tiers;

        foreach (MapGate gate in groveGates) gate.cost = groveCost;
        foreach (MapGate gate in riseGates) gate.cost = riseCost;

        DamageGlowcapDropper dropper = GetComponent<DamageGlowcapDropper>();
        dropper.firstDropRound = firstDropRound;
        dropper.minimumEnemiesRemaining = minimumEnemiesRemaining;
        dropper.roundsBetweenDrops = roundsBetweenDrops;
        dropper.dropCooldown = dropCooldown;
        dropper.normalChance = normalChance;
        dropper.pressureChance = pressureChance;
        dropper.chanceIncreasePerRound = chanceIncreasePerRound;
        dropper.maximumNormalChance = maximumNormalChance;
        dropper.maximumPressureChance = maximumPressureChance;
    }
}
