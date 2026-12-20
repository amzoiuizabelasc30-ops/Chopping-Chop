using System.Collections;
using UnityEngine;

/// All the game's music and general sounds. It listens to LevelController, so it reacts by itself:
/// - Day: jingle music.
/// - Night: eerie music + owls every now and then.
/// - Night starts on a monster day: a growl.
/// - A tree falls: tree-falling sound (automatic, whenever the tree counter goes up).
/// - New day/goal reached/caught/win: short sounds.
///
/// Chop hits come from the player's chopping code, with one line:
///     if (AudioManager.Instance != null) AudioManager.Instance.PlayChop();

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Music (loops)")]
    public AudioClip dayMusic;
    public AudioClip nightMusic;
    [Range(0f, 1f)] public float musicVolume = 0.4f;

    [Header("Ambience (loops)")]
    [Tooltip("Birds chirping.")]
    public AudioClip dayAmbience;
    [Tooltip("Optional: wind, crickets...")]
    public AudioClip nightAmbience;
    [Range(0f, 1f)] public float ambienceVolume = 0.6f;

    [Tooltip("Seconds to blend from day sounds to night sounds.")]
    public float crossfadeTime = 3f;

    [Header("Night: owls")]
    public AudioClip[] owlSounds;
    [Range(0f, 1f)] public float owlVolume = 0.6f;
    public float owlMinDelay = 8f;
    public float owlMaxDelay = 20f;

    [Header("Monster")]
    [Tooltip("Played when night begins on days with the monster.")]
    public AudioClip nightStartGrowl;
    [Range(0f, 1f)] public float growlVolume = 1f;
    [Tooltip("Played when the monster catches the player.")]
    public AudioClip caughtSound;

    [Header("Trees")]
    public AudioClip[] chopSounds;
    public AudioClip[] treeFallSounds;
    [Range(0f, 1f)] public float treeVolume = 0.9f;
    [Tooltip("Play the falling sound automatically whenever the tree counter goes up.")]
    public bool autoTreeFallSound = true;

    [Header("Level sounds")]
    public AudioClip newDaySound;
    public AudioClip goalReachedSound;
    public AudioClip winSound;
    [Range(0f, 1f)] public float levelSoundVolume = 0.8f;

    class Channel
    {
        public AudioSource a, b;
        public bool usingA = true;
        public Coroutine fade;
        public AudioSource Current => usingA ? a : b;
        public AudioSource Other => usingA ? b : a;
    }

    Channel music, ambience;
    AudioSource sfx; // general one-shots
    AudioSource varied; // one-shots with random pitch (owls, chops, tree falls)
    bool isNight;
    float owlTimer;
    int lastTreeCount;
    float lastTreeFallTime = -10f;

    
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        music = new Channel { a = NewSource(true), b = NewSource(true) };
        ambience = new Channel { a = NewSource(true), b = NewSource(true) };
        sfx = NewSource(false);
        varied = NewSource(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        LevelController.OnDayStarted += HandleDayStarted;
        LevelController.OnNightStarted += HandleNightStarted;
        LevelController.OnTreeCountChanged += HandleTreeCountChanged;
        LevelController.OnGoalReached += HandleGoalReached;
        LevelController.OnPlayerCaught += HandlePlayerCaught;
        LevelController.OnGameWon += HandleGameWon;
    }

    void OnDisable()
    {
        LevelController.OnDayStarted -= HandleDayStarted;
        LevelController.OnNightStarted -= HandleNightStarted;
        LevelController.OnTreeCountChanged -= HandleTreeCountChanged;
        LevelController.OnGoalReached -= HandleGoalReached;
        LevelController.OnPlayerCaught -= HandlePlayerCaught;
        LevelController.OnGameWon -= HandleGameWon;
    }

    void Start()
    {
        // Test scene without a LevelController: just play the day sounds.
        if (LevelController.Instance == null)
        {
            PlayLoop(music, dayMusic, musicVolume);
            PlayLoop(ambience, dayAmbience, ambienceVolume);
        }
    }

    void Update()
    {
        if (!isNight || owlSounds == null || owlSounds.Length == 0) return;

        owlTimer -= Time.deltaTime;
        if (owlTimer <= 0f)
        {
            PlayVaried(owlSounds, owlVolume);
            owlTimer = Random.Range(owlMinDelay, owlMaxDelay);
        }
    }

    
    // Public: for other scripts

    /// Call this every time the axe hits a tree.
    public void PlayChop() => PlayVaried(chopSounds, treeVolume);

    /// Only needed if autoTreeFallSound is off.
    public void PlayTreeFall() => PlayVaried(treeFallSounds, treeVolume);

    
    // Events from LevelController

    void HandleDayStarted(int day)
    {
        isNight = false;
        lastTreeCount = 0;
        PlayLoop(music, dayMusic, musicVolume);
        PlayLoop(ambience, dayAmbience, ambienceVolume);
        PlayOnce(newDaySound, levelSoundVolume);
    }

    void HandleNightStarted()
    {
        isNight = true;
        owlTimer = Random.Range(owlMinDelay, owlMaxDelay) * 0.5f;   // first owl a bit sooner
        PlayLoop(music, nightMusic, musicVolume);
        PlayLoop(ambience, nightAmbience, ambienceVolume);

        if (LevelController.Instance != null && LevelController.Instance.CurrentConfig.monsterEnabled)
            PlayOnce(nightStartGrowl, growlVolume);
    }

    void HandleTreeCountChanged(int chopped, int goal)
    {
        if (autoTreeFallSound && chopped > lastTreeCount && Time.unscaledTime - lastTreeFallTime > 0.3f)
        {
            PlayTreeFall();
            lastTreeFallTime = Time.unscaledTime;
        }
        lastTreeCount = chopped;
    }

    void HandleGoalReached() => PlayOnce(goalReachedSound, levelSoundVolume);

    void HandlePlayerCaught() => PlayOnce(caughtSound, growlVolume);

    void HandleGameWon()
    {
        isNight = false;
        PlayLoop(music, dayMusic, musicVolume);
        PlayLoop(ambience, dayAmbience, ambienceVolume);
        PlayOnce(winSound, levelSoundVolume);
    }

    
    // Helpers

    AudioSource NewSource(bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f; // 2D: same volume everywhere
        return s;
    }

    void PlayOnce(AudioClip clip, float volume)
    {
        if (clip != null) sfx.PlayOneShot(clip, volume);
    }

    void PlayVaried(AudioClip[] clips, float volume)
    {
        if (clips == null || clips.Length == 0) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;
        varied.pitch = Random.Range(0.9f, 1.1f); // small variation so it never sounds copy-pasted
        varied.PlayOneShot(clip, volume);
    }

    /// Smoothly switches a looping channel (music or ambience) to another clip.
    void PlayLoop(Channel ch, AudioClip clip, float volume)
    {
        if (ch.Current.clip == clip && ch.Current.isPlaying) return; // already playing it

        if (ch.fade != null) StopCoroutine(ch.fade);

        AudioSource from = ch.Current;
        AudioSource to = ch.Other;
        ch.usingA = !ch.usingA;

        to.clip = clip;
        to.volume = 0f;
        if (clip != null) to.Play();

        ch.fade = StartCoroutine(Crossfade(from, to, volume));
    }

    IEnumerator Crossfade(AudioSource from, AudioSource to, float targetVolume)
    {
        float startFrom = from.volume;
        float t = 0f;
        while (t < crossfadeTime)
        {
            t += Time.unscaledDeltaTime; // keeps working while the day screen pauses the game
            float k = t / crossfadeTime;
            from.volume = Mathf.Lerp(startFrom, 0f, k);
            to.volume = Mathf.Lerp(0f, targetVolume, k);
            yield return null;
        }
        from.volume = 0f;
        from.Stop();
        to.volume = targetVolume;
    }
}
