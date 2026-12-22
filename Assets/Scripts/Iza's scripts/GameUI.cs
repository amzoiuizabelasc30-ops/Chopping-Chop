using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.InputSystem;

/// All the on-screen UI for the game.
/// It only LISTENS to LevelController, so nobody else has to call it.
///
/// - HUD: day name + tree counter + short hints ("Night has fallen...", "Goal reached!")
/// - Day screen: shown at the start of every day ("Day 1 complete!"/"The monster got you!" + "Day 2" + message)
/// - Win screen: after the last day, with Restart/Quit buttons

public class GameUI : MonoBehaviour
{
    [Header("HUD (always on screen)")]
    public TMP_Text dayText;
    public TMP_Text treeCounterText;
    public TMP_Text hintText;

    [Header("Day screen (start of every day)")]
    public CanvasGroup dayScreen;
    [Tooltip("Small line above the title: 'Day 1 complete!' or 'The monster got you!'")]
    public TMP_Text dayScreenTopText;
    public TMP_Text dayScreenTitleText;
    public TMP_Text dayScreenMessageText;
    [Tooltip("How long the day screen stays fully visible (seconds).")]
    public float dayScreenDuration = 3f;
    public float fadeDuration = 0.5f;
    [Tooltip("Stops the game (monster, player...) while the day screen is showing.")]
    public bool pauseDuringDayScreen = true;

    [Header("Win screen")]
    public CanvasGroup winScreen;
    public TMP_Text winMessageText;

    [Header("Texts (change them freely)")]
    public string treeCounterFormat = "Trees: {0} / {1}";
    public string nightText = "Night has fallen...";
    public string nightWithMonsterText = "Night has fallen... the monster is awake!";
    public string goalReachedText = "Goal reached! Go back to the camp.";
    public string safeZoneDeniedText = "Chop {0} more tree(s) first!";
    public string caughtText = "The monster got you!";
    public string dayCompleteText = "{0} complete!";
    [TextArea] public string winText = "You survived every night and chopped all the Christmas trees!";
    [Tooltip("How long short hints stay on screen (seconds).")]
    public float hintDuration = 3f;

    int previousDay;
    string previousDayTitle = "";
    bool wasCaught;
    Coroutine dayScreenRoutine;
    Coroutine hintRoutine;

    void Awake()
    {
        SetScreen(dayScreen, 0f);
        SetScreen(winScreen, 0f);
        if (hintText != null) hintText.text = "";
    }

    void OnEnable()
    {
        LevelController.OnDayStarted += HandleDayStarted;
        LevelController.OnNightStarted += HandleNightStarted;
        LevelController.OnTreeCountChanged += HandleTreeCountChanged;
        LevelController.OnGoalReached += HandleGoalReached;
        LevelController.OnPlayerCaught += HandlePlayerCaught;
        LevelController.OnGameWon += HandleGameWon;
        LevelController.OnSafeZoneDenied += HandleSafeZoneDenied;
    }

    void OnDisable()
    {
        LevelController.OnDayStarted -= HandleDayStarted;
        LevelController.OnNightStarted -= HandleNightStarted;
        LevelController.OnTreeCountChanged -= HandleTreeCountChanged;
        LevelController.OnGoalReached -= HandleGoalReached;
        LevelController.OnPlayerCaught -= HandlePlayerCaught;
        LevelController.OnGameWon -= HandleGameWon;
        LevelController.OnSafeZoneDenied -= HandleSafeZoneDenied;
        Time.timeScale = 1f; // never leave the game paused by accident
    }

    
    // Events from LevelController

    void HandleDayStarted(int day)
    {
        DayConfig config = LevelController.Instance.CurrentConfig;

        // What goes in the small line above the title?
        string top = "";
        if (wasCaught) top = caughtText;
        else if (previousDay > 0 && day > previousDay) top = string.Format(dayCompleteText, previousDayTitle);

        wasCaught = false;
        previousDay = day;
        previousDayTitle = config.title;

        if (dayText != null) dayText.text = config.title;
        ClearHint();

        if (dayScreenRoutine != null) StopCoroutine(dayScreenRoutine);
        dayScreenRoutine = StartCoroutine(ShowDayScreen(top, config.title, config.message));
    }

    void HandleTreeCountChanged(int chopped, int goal)
    {
        if (treeCounterText != null) treeCounterText.text = string.Format(treeCounterFormat, chopped, goal);
    }

    void HandleNightStarted()
    {
        bool monster = LevelController.Instance != null && LevelController.Instance.CurrentConfig.monsterEnabled;
        ShowHint(monster ? nightWithMonsterText : nightText, hintDuration);
    }

    void HandleGoalReached()
    {
        ShowHint(goalReachedText, 0f); // 0 = stays until the day ends
    }

    void HandleSafeZoneDenied(int treesLeft)
    {
        ShowHint(string.Format(safeZoneDeniedText, treesLeft), hintDuration);
    }

    void HandlePlayerCaught()
    {
        // The day restarts right after this, so the day screen will say "The monster got you!".
        wasCaught = true;
    }

    void HandleGameWon()
    {
        if (dayScreenRoutine != null) StopCoroutine(dayScreenRoutine);
        SetScreen(dayScreen, 0f);
        ClearHint();

        if (winMessageText != null) winMessageText.text = winText;
        SetScreen(winScreen, 1f);

        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    
    // Buttons (hook these up in the Button's On Click list)

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            QuitGame();
    }
    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    
    // Helpers

    IEnumerator ShowDayScreen(string top, string title, string message)
    {
        if (dayScreen == null) yield break;

        if (dayScreenTopText != null) dayScreenTopText.text = top;
        if (dayScreenTitleText != null) dayScreenTitleText.text = title;
        if (dayScreenMessageText != null) dayScreenMessageText.text = message;

        if (pauseDuringDayScreen) Time.timeScale = 0f;

        yield return Fade(dayScreen, 0f, 1f);
        yield return new WaitForSecondsRealtime(dayScreenDuration);
        yield return Fade(dayScreen, 1f, 0f);

        if (pauseDuringDayScreen) Time.timeScale = 1f;
        dayScreenRoutine = null;
    }

    IEnumerator Fade(CanvasGroup group, float from, float to)
    {
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;   // works even while the game is paused
            SetScreen(group, Mathf.Lerp(from, to, t / fadeDuration));
            yield return null;
        }
        SetScreen(group, to);
    }

    void ShowHint(string text, float seconds)
    {
        if (hintText == null) return;
        if (hintRoutine != null) StopCoroutine(hintRoutine);
        hintText.text = text;
        if (seconds > 0f) hintRoutine = StartCoroutine(ClearHintLater(seconds));
    }

    IEnumerator ClearHintLater(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        hintText.text = "";
        hintRoutine = null;
    }

    void ClearHint()
    {
        if (hintRoutine != null) StopCoroutine(hintRoutine);
        hintRoutine = null;
        if (hintText != null) hintText.text = "";
    }

    static void SetScreen(CanvasGroup group, float alpha)
    {
        if (group == null) return;
        group.alpha = alpha;
        bool visible = alpha > 0.99f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }
}
