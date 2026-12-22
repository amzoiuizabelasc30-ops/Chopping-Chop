using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Settings for one day (= one level).

[Serializable]
public class DayConfig
{
    public string title = "Day 1";
    [TextArea] public string message = "";
    [Min(1)] public int treeGoal = 6;

    [Header("Monster")]
    public bool monsterEnabled = false;
    [Tooltip("How fast the monster chases the player (NavMeshAgent speed).")]
    public float monsterSpeed = 2f;
    [Tooltip("How close the player must be before the monster starts chasing.")]
    public float monsterRange = 8f;
}

/// The "brain" of the game: which day it is, how many trees are chopped, when night starts, and when we can go to the next day.
///
/// Other scripts talk to it like this:
///   LevelController.Instance.RegisterTreeChopped(); // a tree fell (ChoppableTree)
///   LevelController.Instance.TryEnterSafeZone(); // player walked into the camp (SafeZone)
///   LevelController.Instance.PlayerCaught(); // monster caught the player (MonsterAI)
///
/// And they can listen to these events:
///   LevelController.OnDayStarted(int day)
///   LevelController.OnNightStarted()
///   LevelController.OnTreeCountChanged(int chopped, int goal)
///   LevelController.OnGoalReached()
///   LevelController.OnPlayerCaught()
///   LevelController.OnGameWon()

public class LevelController : MonoBehaviour
{
    public static LevelController Instance { get; private set; }

    // Static events: anyone can subscribe, even before this object's Awake runs.
    public static event Action<int> OnDayStarted;
    public static event Action OnNightStarted;
    public static event Action<int, int> OnTreeCountChanged;
    public static event Action OnGoalReached;
    public static event Action OnPlayerCaught;
    public static event Action OnGameWon;
    public static event Action<int> OnSafeZoneDenied; // trees still missing

    [Header("Days (one entry per level)")]
    public List<DayConfig> days = new List<DayConfig>
    {
        new DayConfig { title = "Day 1",    message = "WASD to move, F for flashlight, click to chop", treeGoal = 6,  monsterEnabled = false },
        new DayConfig { title = "Day 2",    message = "Beware of the monster!", treeGoal = 8,  monsterEnabled = true, monsterSpeed = 2.0f, monsterRange = 8f  },
        new DayConfig { title = "Day 3",    message = "",                       treeGoal = 10, monsterEnabled = true, monsterSpeed = 3.2f, monsterRange = 12f },
        new DayConfig { title = "Day 4",    message = "",                       treeGoal = 12, monsterEnabled = true, monsterSpeed = 4.2f, monsterRange = 16f },
        new DayConfig { title = "Last day", message = "",                       treeGoal = 16, monsterEnabled = true, monsterSpeed = 4.2f, monsterRange = 16f },
    };

    [Header("Player")]
    [Tooltip("Left empty = finds the object tagged 'Player'.")]
    public Transform player;
    [Tooltip("Where the player is placed at the start of every day (ex: the camp's spawn point).")]
    public Transform playerSpawnPoint;

    [Header("Caught by the monster")]
    [Tooltip("Seconds to wait after being caught (so the death animation can play) before the day restarts.")]
    public float caughtRestartDelay = 2f;

    [Header("Debug")]
    [Tooltip("Test keys: chop a tree / finish the day / restart the day. Turn OFF for the final build.")]
    public bool debugKeys = true;
    public Key debugChopKey = Key.Space;
    public Key debugNextDayKey = Key.N;
    public Key debugRestartKey = Key.R;

    // Read-only info for other scripts/UI
    public int CurrentDay { get; private set; } // 1, 2, 3, 4, 5
    public int TreesChopped { get; private set; }
    public bool IsNight { get; private set; }
    public bool GameWon { get; private set; }
    bool restartingDay;
    public bool IsRestartingDay => restartingDay;

    public DayConfig CurrentConfig => days[Mathf.Clamp(CurrentDay - 1, 0, days.Count - 1)];
    public int TreeGoal => CurrentConfig.treeGoal;
    public int TreesLeft => Mathf.Max(0, TreeGoal - TreesChopped);
    public int NightThreshold => Mathf.CeilToInt(TreeGoal / 2f); // night at half the goal
    public bool GoalReached => TreesChopped >= TreeGoal;
    public bool IsLastDay => CurrentDay >= days.Count;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("There are two LevelControllers in the scene. Removing the extra one.");
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        StartDay(1);
    }

    void Update()
    {
        if (!debugKeys || Keyboard.current == null) return;

        if (Keyboard.current[debugChopKey].wasPressedThisFrame) RegisterTreeChopped();
        if (Keyboard.current[debugRestartKey].wasPressedThisFrame) StartDay(CurrentDay);
        if (Keyboard.current[debugNextDayKey].wasPressedThisFrame)
        {
            while (!GoalReached) RegisterTreeChopped();
            TryEnterSafeZone();
        }
    }


    /// Starts (or restarts) a day: counter to 0, daylight, player back to spawn.
    public void StartDay(int day)
    {
        if (days.Count == 0)
        {
            Debug.LogError("LevelController has no days set up!");
            return;
        }

        StopAllCoroutines();
        restartingDay = false;

        CurrentDay = Mathf.Clamp(day, 1, days.Count);
        TreesChopped = 0;
        IsNight = false;

        MovePlayerToSpawn();

        Debug.Log($"[LevelController] {CurrentConfig.title} started. Goal: {TreeGoal} trees, night at {NightThreshold}.");
        OnDayStarted?.Invoke(CurrentDay);
        OnTreeCountChanged?.Invoke(TreesChopped, TreeGoal);
    }

    /// When a tree is chopped down.
    public void RegisterTreeChopped()
    {
        if (GameWon) return;

        bool wasReached = GoalReached;
        TreesChopped++;
        OnTreeCountChanged?.Invoke(TreesChopped, TreeGoal);

        if (!IsNight && TreesChopped >= NightThreshold)
        {
            IsNight = true;
            Debug.Log("[LevelController] Night has fallen...");
            OnNightStarted?.Invoke();
        }

        if (!wasReached && GoalReached)
        {
            Debug.Log("[LevelController] Goal reached! Go back to the camp.");
            OnGoalReached?.Invoke();
        }
    }
    
    /// Call this when the player walks into the camp/SafeZone.
    /// Returns true if they were allowed in (goal reached), false if not.
    public bool TryEnterSafeZone()
    {
        if (GameWon || restartingDay) return false;
        if (!GoalReached)
        {
            OnSafeZoneDenied?.Invoke(TreesLeft);
            return false;
        }

        if (IsLastDay)
        {
            GameWon = true;
            Debug.Log("[LevelController] All days done. You win!");
            OnGameWon?.Invoke();
        }
        else
        {
            StartDay(CurrentDay + 1);
        }
        return true;
    }

    /// Called by the monster when it catches the player: the day starts over.
    public void PlayerCaught()
    {
        if (GameWon || restartingDay) return;
        restartingDay = true;
        Debug.Log("[LevelController] The monster caught you! Restarting the day.");
        OnPlayerCaught?.Invoke();
        StartCoroutine(RestartDayAfterDelay());
    }

    IEnumerator RestartDayAfterDelay()
    {
        yield return new WaitForSeconds(caughtRestartDelay);
        StartDay(CurrentDay);
    }

    void MovePlayerToSpawn()
    {
        if (player == null || playerSpawnPoint == null) return;

        // A CharacterController ignores position changes unless it is turned off for a moment.
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        player.SetPositionAndRotation(playerSpawnPoint.position, playerSpawnPoint.rotation);

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.position = playerSpawnPoint.position;
        }

        if (cc != null) cc.enabled = true;
    }
}
