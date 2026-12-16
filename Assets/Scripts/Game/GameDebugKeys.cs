using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(RoundManager))]
public class GameDebugKeys : MonoBehaviour
{
    public bool enableDebugKeys;
    [Tooltip("Restore health below half while debug controls are enabled.")]
    public bool keepPlayerAlive;

    private RoundManager rounds;
    private PointsBank pointsBank;
    private DamageGlowcapDropper dropper;
    private InputAction forceDrop;
    private InputAction skipSpecial;
    private InputAction skipRound;
    private InputAction killAll;
    private InputAction addPoints;
    private InputAction printStats;

    private void Awake()
    {
        rounds = GetComponent<RoundManager>();
        pointsBank = GetComponent<PointsBank>();
        dropper = GetComponent<DamageGlowcapDropper>();
        forceDrop = new InputAction("Debug force damage drop", InputActionType.Button, "<Keyboard>/f4");
        skipSpecial = new InputAction("Debug next special round", InputActionType.Button, "<Keyboard>/f5");
        skipRound = new InputAction("Debug skip round", InputActionType.Button, "<Keyboard>/f1");
        addPoints = new InputAction("Debug add points", InputActionType.Button, "<Keyboard>/f2");
        killAll = new InputAction("Debug kill all", InputActionType.Button, "<Keyboard>/f3");
        printStats = new InputAction("Debug round stats", InputActionType.Button, "<Keyboard>/f6");
        forceDrop.performed += context =>
        {
            if (enableDebugKeys && dropper != null)
            {
                dropper.ForceNextDrop();
            }
        };
        skipSpecial.performed += context =>
        {
            if (enableDebugKeys)
            {
                rounds.SkipToNextSpecialRound();
            }
        };
        skipRound.performed += context =>
        {
            if (enableDebugKeys)
            {
                rounds.SkipToNextRound();
            }
        };
        addPoints.performed += context =>
        {
            if (enableDebugKeys && pointsBank != null)
            {
                pointsBank.Add(1000);
            }
        };
        killAll.performed += context =>
        {
            if (enableDebugKeys)
            {
                rounds.KillAllEnemies();
            }
        };
        printStats.performed += context =>
        {
            if (enableDebugKeys)
            {
                Debug.Log(rounds.DescribeRound(), this);
            }
        };
    }

    private void OnEnable()
    {
        skipRound.Enable();
        forceDrop.Enable();
        skipSpecial.Enable();
        killAll.Enable();
        addPoints.Enable();
        printStats.Enable();
    }

    private void OnDisable()
    {
        skipRound.Disable();
        forceDrop.Disable();
        skipSpecial.Disable();
        killAll.Disable();
        addPoints.Disable();
        printStats.Disable();
    }

    private void Update()
    {
        Health player = rounds.Player;
        if (enableDebugKeys && keepPlayerAlive && player != null && !player.IsDead
            && player.CurrentHealth < player.maxHealth / 2)
        {
            player.ResetHealth();
        }
    }

    private void OnDestroy()
    {
        skipRound.Dispose();
        forceDrop.Dispose();
        skipSpecial.Dispose();
        killAll.Dispose();
        addPoints.Dispose();
        printStats.Dispose();
    }
}
