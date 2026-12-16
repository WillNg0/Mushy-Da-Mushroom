using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(RoundManager))]
public class GameDebugKeys : MonoBehaviour
{
    public bool enableDebugKeys;
    [Tooltip("Restore health below half while debug controls are enabled.")]
    public bool keepPlayerAlive;

    private RoundManager rounds;
    private InputAction skipRound;
    private InputAction killAll;
    private InputAction printStats;

    private void Awake()
    {
        rounds = GetComponent<RoundManager>();
        skipRound = new InputAction("Debug skip round", InputActionType.Button, "<Keyboard>/f1");
        killAll = new InputAction("Debug kill all", InputActionType.Button, "<Keyboard>/f3");
        printStats = new InputAction("Debug round stats", InputActionType.Button, "<Keyboard>/f6");
        skipRound.performed += context =>
        {
            if (enableDebugKeys)
            {
                rounds.SkipToNextRound();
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
        killAll.Enable();
        printStats.Enable();
    }

    private void OnDisable()
    {
        skipRound.Disable();
        killAll.Disable();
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
        killAll.Dispose();
        printStats.Dispose();
    }
}
