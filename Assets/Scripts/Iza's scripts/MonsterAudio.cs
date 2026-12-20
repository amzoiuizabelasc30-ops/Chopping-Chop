using UnityEngine;

/// The monster's own sounds.
/// The sound comes FROM the monster, so it gets louder when it's close.
/// - Appears at night: appear sound (or a growl)
/// - Starts chasing you: growl, then more growls every few seconds while it chases

[RequireComponent(typeof(AudioSource))]
public class MonsterAudio : MonoBehaviour
{
    public MonsterAI monster;

    [Header("Clips (all optional)")]
    public AudioClip[] growls;
    public AudioClip appearSound;
    public AudioClip attackSound;
    public AudioClip frozenSound;

    [Header("Settings")]
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Seconds between growls while it chases you (random between min and max).")]
    public float minGrowlInterval = 3f;
    public float maxGrowlInterval = 7f;
    [Tooltip("Closer than this = full volume.")]
    public float fullVolumeDistance = 4f;
    [Tooltip("Further than this = silent.")]
    public float maxHearDistance = 30f;

    AudioSource source;
    MonsterAI.State lastState;
    float growlTimer;

    void Awake()
    {
        if (monster == null) monster = GetComponent<MonsterAI>();

        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f; // 3D sound
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = fullVolumeDistance;
        source.maxDistance = maxHearDistance;
        source.dopplerLevel = 0f;
    }

    void Update()
    {
        if (monster == null) return;

        MonsterAI.State state = monster.CurrentState;
        if (state != lastState)
        {
            OnStateChanged(lastState, state);
            lastState = state;
        }

        if (state == MonsterAI.State.Chasing)
        {
            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                PlayRandom(growls);
                growlTimer = Random.Range(minGrowlInterval, maxGrowlInterval);
            }
        }
    }

    void OnStateChanged(MonsterAI.State from, MonsterAI.State to)
    {
        switch (to)
        {
            case MonsterAI.State.Hidden:
                source.Stop();
                break;

            case MonsterAI.State.Appearing:
                if (appearSound != null) Play(appearSound);
                else PlayRandom(growls);
                break;

            case MonsterAI.State.Chasing:
                // A growl when it first notices you (not every time it comes back from an attack).
                if (from != MonsterAI.State.Attacking) PlayRandom(growls);
                growlTimer = Random.Range(minGrowlInterval, maxGrowlInterval);
                break;

            case MonsterAI.State.Attacking:
                Play(attackSound);
                break;

            case MonsterAI.State.Frozen:
                Play(frozenSound);
                break;
        }
    }

    void Play(AudioClip clip)
    {
        if (clip == null) return;
        source.pitch = Random.Range(0.92f, 1.08f);
        source.PlayOneShot(clip, volume);
    }

    void PlayRandom(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return;
        Play(clips[Random.Range(0, clips.Length)]);
    }
}
