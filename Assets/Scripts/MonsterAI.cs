using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The forest monster.
/// - Hidden during the day; appears (jump animation) when night starts.
/// - Chases the player when they come within range (range + speed change per day).
/// - Attacks when close. If the hit lands, the day restarts.
/// - Freezes (like a statue) when the flashlight shines on it, then walks away for a moment.
///
/// Setup: Monster (this script + NavMeshAgent) → child: the monster model with an Animator.
/// Animator parameters used: Speed (Float), Fleeing (Bool), Attack (Trigger), Appear (Trigger),
/// and optionally AnimSpeed (Float).
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterAI : MonoBehaviour
{
    public enum State { Hidden, Appearing, Idle, Chasing, Attacking, Frozen, Fleeing, Returning }

    [Header("References (left empty = found automatically)")]
    public Transform player;
    public Flashlight flashlight;
    public Animator animator;
    [Tooltip("The visual model (hidden during the day). Usually the child with the Animator.")]
    public GameObject model;
    [Tooltip("Where the monster lives/appears. Left empty = where it is placed in the scene.")]
    public Transform homePoint;

    [Header("Attack")]
    public float attackDistance = 1.4f;
    [Tooltip("Seconds into the attack animation when the hit 'lands'.")]
    public float attackHitDelay = 0.5f;
    [Tooltip("Total length of the attack before it can do something else.")]
    public float attackDuration = 1.0f;

    [Header("Chasing")]
    [Tooltip("The monster gives up when the player is further than range × this.")]
    public float loseInterestMultiplier = 1.5f;

    [Header("Flashlight reaction")]
    [Tooltip("Seconds the monster stays frozen when the flashlight hits it.")]
    public float freezeDuration = 3f;
    [Tooltip("After the freeze: walk away for a bit (on), or go straight back to hunting (off).")]
    public bool walkAwayAfterFreeze = true;
    [Tooltip("Seconds after a freeze when the light can't freeze it again (so it can't be frozen forever).")]
    public float freezeImmunity = 1.5f;
    public float fleeDuration = 2.5f;
    public float fleeDistance = 8f;
    public float fleeSpeedMultiplier = 1.3f;

    [Header("Appearing at night")]
    [Tooltip("How long the jump/land animation takes before it starts hunting.")]
    public float appearDuration = 1.3f;
    public bool hideDuringDay = true;

    [Header("Animation")]
    [Tooltip("The movement speed at which the walk animation looks right. Used for AnimSpeed.")]
    public float animReferenceSpeed = 2f;

    [Header("Testing without LevelController")]
    public float testSpeed = 3f;
    public float testRange = 10f;

    [Header("Debug (just to look at)")]
    [SerializeField] State state = State.Hidden;
    [SerializeField] float chaseSpeed;
    [SerializeField] float detectRange;
    [SerializeField] bool activeToday;

    NavMeshAgent agent;
    Renderer[] modelRenderers;
    Vector3 homePosition;
    Quaternion homeRotation;
    float stateTimer;
    float immuneUntil;
    bool hitDone;
    bool warnedNoNavMesh;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int FleeingHash = Animator.StringToHash("Fleeing");
    static readonly int AttackHash = Animator.StringToHash("Attack");
    static readonly int AppearHash = Animator.StringToHash("Appear");
    static readonly int AnimSpeedHash = Animator.StringToHash("AnimSpeed");
    static readonly int FrozenHash = Animator.StringToHash("Frozen");
    bool hasSpeed, hasFleeing, hasAttack, hasAppear, hasAnimSpeed, hasFrozen;

    public State CurrentState => state;

    // ------------------------------------------------------------------

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (model == null && animator != null) model = animator.gameObject;
        if (model != null) modelRenderers = model.GetComponentsInChildren<Renderer>(true);

        homePosition = homePoint != null ? homePoint.position : transform.position;
        homeRotation = homePoint != null ? homePoint.rotation : transform.rotation;

        if (animator != null)
        {
            animator.applyRootMotion = false;   // the NavMeshAgent moves the monster, not the animation
            CacheAnimatorParameters();
        }
    }

    void OnEnable()
    {
        LevelController.OnDayStarted += HandleDayStarted;
        LevelController.OnNightStarted += HandleNightStarted;
    }

    void OnDisable()
    {
        LevelController.OnDayStarted -= HandleDayStarted;
        LevelController.OnNightStarted -= HandleNightStarted;
    }

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
            else Debug.LogWarning("[MonsterAI] No object tagged 'Player' found.");
        }
        if (flashlight == null) flashlight = FindFirstObjectByType<Flashlight>();

        // No LevelController in the scene (e.g. a quick test scene): just hunt straight away.
        if (LevelController.Instance == null)
        {
            activeToday = true;
            chaseSpeed = testSpeed;
            detectRange = testRange;
            SetVisible(true);
            ChangeState(State.Idle);
        }
    }

    // ------------------------------------------------------------------
    // Events from LevelController

    void HandleDayStarted(int day)
    {
        DayConfig config = LevelController.Instance.CurrentConfig;
        activeToday = config.monsterEnabled;
        chaseSpeed = config.monsterSpeed;
        detectRange = config.monsterRange;

        ResetToHome();

        if (!activeToday || hideDuringDay)
        {
            SetVisible(false);
            ChangeState(State.Hidden);
        }
        else
        {
            SetVisible(true);
            ChangeState(State.Idle);
        }
    }

    void HandleNightStarted()
    {
        if (!activeToday) return;

        SetVisible(true);
        ChangeState(State.Appearing);
    }

    // ------------------------------------------------------------------

    void Update()
    {
        if (state != State.Hidden && player != null)
            Think();

        UpdateAnimator();
    }

    void Think()
    {
        float distance = FlatDistance(transform.position, player.position);
        bool inBeam = Time.time >= immuneUntil
                      && flashlight != null
                      && flashlight.IsInBeam(transform.position + Vector3.up);
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Appearing:
                if (stateTimer >= appearDuration) ChangeState(State.Idle);
                break;

            case State.Idle:
                if (inBeam) ChangeState(State.Frozen);
                else if (distance <= detectRange) ChangeState(State.Chasing);
                break;

            case State.Chasing:
                if (inBeam) ChangeState(State.Frozen);
                else if (distance <= attackDistance) ChangeState(State.Attacking);
                else if (distance > detectRange * loseInterestMultiplier) ChangeState(State.Returning);
                else MoveTo(player.position, chaseSpeed);
                break;

            case State.Attacking:
                FacePlayer();
                if (inBeam && !hitDone)
                {
                    ChangeState(State.Frozen);   // saved by the flashlight just in time!
                    break;
                }
                if (!hitDone && stateTimer >= attackHitDelay)
                {
                    hitDone = true;
                    if (distance <= attackDistance * 1.3f)
                    {
                        HitPlayer();
                        return;   // the day restarts; don't do anything else this frame
                    }
                }
                if (stateTimer >= attackDuration) ChangeState(State.Chasing);
                break;

            case State.Frozen:
                if (stateTimer >= freezeDuration)
                {
                    immuneUntil = Time.time + freezeImmunity;
                    ChangeState(walkAwayAfterFreeze ? State.Fleeing : State.Idle);
                }
                break;

            case State.Fleeing:
                if (stateTimer >= fleeDuration) ChangeState(State.Idle);   // then it comes back for you...
                break;

            case State.Returning:
                if (inBeam) ChangeState(State.Frozen);
                else if (distance <= detectRange) ChangeState(State.Chasing);
                else if (agent.enabled && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)
                    ChangeState(State.Idle);
                break;
        }
    }

    void ChangeState(State newState)
    {
        state = newState;
        stateTimer = 0f;

        // Frozen = the animation itself stops too (like a statue). Every other state plays normally.
        if (animator != null) animator.speed = newState == State.Frozen ? 0f : 1f;

        switch (newState)
        {
            case State.Frozen:
                Stop();
                break;

            case State.Hidden:
            case State.Idle:
                Stop();
                break;

            case State.Appearing:
                Stop();
                if (hasAppear) animator.SetTrigger(AppearHash);
                break;

            case State.Chasing:
                MoveTo(player.position, chaseSpeed);
                break;

            case State.Attacking:
                Stop();
                hitDone = false;
                if (hasAttack) animator.SetTrigger(AttackHash);
                break;

            case State.Fleeing:
                RunAwayFromPlayer();
                break;

            case State.Returning:
                MoveTo(homePosition, chaseSpeed);
                break;
        }
    }

    void HitPlayer()
    {
        if (LevelController.Instance != null)
        {
            LevelController.Instance.PlayerCaught();   // restarts the day → HandleDayStarted resets us
        }
        else
        {
            Debug.Log("[MonsterAI] Caught the player! (no LevelController in this scene)");
            ChangeState(State.Fleeing);
        }
    }

    // ------------------------------------------------------------------
    // Movement helpers

    void MoveTo(Vector3 target, float speed)
    {
        if (!CanUseAgent()) return;
        agent.isStopped = false;
        agent.speed = speed;
        agent.SetDestination(target);
    }

    void Stop()
    {
        if (!CanUseAgent()) return;
        agent.isStopped = true;
        agent.ResetPath();
    }

    void RunAwayFromPlayer()
    {
        Vector3 away = transform.position - player.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        Vector3 target = transform.position + away.normalized * fleeDistance;

        if (NavMesh.SamplePosition(target, out NavMeshHit hit, fleeDistance, NavMesh.AllAreas))
            target = hit.position;

        MoveTo(target, Mathf.Max(chaseSpeed, 2f) * fleeSpeedMultiplier);
    }

    void ResetToHome()
    {
        if (agent.enabled && agent.isOnNavMesh) agent.Warp(homePosition);
        else transform.position = homePosition;
        transform.rotation = homeRotation;
        Stop();
    }

    void FacePlayer()
    {
        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
    }

    bool CanUseAgent()
    {
        if (agent.enabled && agent.isOnNavMesh) return true;
        if (!warnedNoNavMesh)
        {
            Debug.LogWarning("[MonsterAI] The monster is not on a NavMesh. Did you bake one? (AI Navigation → NavMesh Surface → Bake)");
            warnedNoNavMesh = true;
        }
        return false;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // ------------------------------------------------------------------
    // Visuals

    void SetVisible(bool visible)
    {
        if (modelRenderers == null) return;
        foreach (Renderer r in modelRenderers)
            if (r != null) r.enabled = visible;
    }

    void UpdateAnimator()
    {
        if (animator == null) return;

        float speed = agent.enabled ? agent.velocity.magnitude : 0f;
        if (hasSpeed) animator.SetFloat(SpeedHash, speed);
        if (hasFleeing) animator.SetBool(FleeingHash, state == State.Fleeing);
        if (hasFrozen) animator.SetBool(FrozenHash, state == State.Frozen);
        if (hasAnimSpeed)
        {
            float animSpeed = speed > 0.1f ? Mathf.Clamp(speed / animReferenceSpeed, 0.6f, 2f) : 1f;
            animator.SetFloat(AnimSpeedHash, animSpeed);
        }
    }

    void CacheAnimatorParameters()
    {
        if (animator.runtimeAnimatorController == null)
        {
            Debug.LogWarning("[MonsterAI] The Animator has no Animator Controller assigned.");
            return;
        }
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.nameHash == SpeedHash) hasSpeed = true;
            else if (p.nameHash == FleeingHash) hasFleeing = true;
            else if (p.nameHash == AttackHash) hasAttack = true;
            else if (p.nameHash == AppearHash) hasAppear = true;
            else if (p.nameHash == AnimSpeedHash) hasAnimSpeed = true;
            else if (p.nameHash == FrozenHash) hasFrozen = true;
        }
    }

    void OnDrawGizmosSelected()
    {
        float range = Application.isPlaying ? detectRange : testRange;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, range);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, attackDistance);
    }
}
