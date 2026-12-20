using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
// PlayerInputController
// ---------------------------------------------------------------------
// Moves the player with WASD (Input System, like in the L2_2 slides)
// and plays the idle / walk / die animations.
// (Chopping is in its own script, PlayerChop: one script = one job.)
//
// Put this on the "Player" root object, together with:
//   - Player Input  (Actions = InputSystem_Actions, Behavior = Send Messages)
//   - Rigidbody
//   - Capsule Collider
// The 3D model (with the Animator) is a CHILD of Player.
//
// Works with LevelController:
//   - OnPlayerCaught -> plays the death animation
//   - OnDayStarted   -> player is alive again (LevelController moves him to the spawn point)
// =====================================================================
[RequireComponent(typeof(Rigidbody))]
public class PlayerInputController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float speed = 5f;          // units per second
    [SerializeField] float turnSpeed = 720f;    // degrees per second

    [Header("References")]
    [SerializeField] Animator animator;         // the Animator on the model (child)

    private Rigidbody rb;
    private Transform cameraTransform;          // used so W = "up on the screen"
    private Vector2 move;                       // WASD values, saved by OnMove
    private bool isDead = false;                // true after Die() -> no moving

    public bool IsDead { get { return isDead; } }   // PlayerChop checks this

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // If we forgot to drag the Animator in, look for it in the children (the model)
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        // The Main Camera (moved by Cinemachine)
        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    // Listen to the LevelController events (made by the teammate)
    void OnEnable()
    {
        LevelController.OnPlayerCaught += Die;
        LevelController.OnDayStarted += HandleDayStarted;
    }

    void OnDisable()
    {
        LevelController.OnPlayerCaught -= Die;
        LevelController.OnDayStarted -= HandleDayStarted;
    }

    // Physics movement goes in FixedUpdate (runs at a fixed rate, good for Rigidbody)
    void FixedUpdate()
    {
        Move();
    }

    private void Move()
    {
        // Dead players don't move (only gravity keeps working)
        if (isDead)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        // W/S give move.y = 1/-1 -> forward/back
        // A/D give move.x = -1/1 -> left/right
        // "Forward" = the way the camera looks (flat on the ground),
        // so W is always "up on the screen", no matter where the camera is.
        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;
        if (cameraTransform != null)
        {
            forward = cameraTransform.forward;
            forward.y = 0f;                 // ignore the camera looking down
            forward.Normalize();
            right = cameraTransform.right;
            right.y = 0f;
            right.Normalize();
        }

        Vector3 direction = right * move.x + forward * move.y;

        // Diagonals (W+D) would be faster without this
        if (direction.magnitude > 1f)
        {
            direction.Normalize();
        }

        // Set the speed on X and Z, but keep the current Y speed (so gravity still works)
        rb.linearVelocity = new Vector3(direction.x * speed, rb.linearVelocity.y, direction.z * speed);

        bool isWalking = direction.sqrMagnitude > 0.01f;

        // Turn smoothly toward the walking direction
        if (isWalking)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, targetRotation, turnSpeed * Time.fixedDeltaTime));
        }

        // Stop bumps against walls from making the player spin
        rb.angularVelocity = Vector3.zero;

        // Tell the Animator: idle <-> walk (like SetBool("Walk_Anim") in the L2_6 slides)
        if (animator != null)
        {
            animator.SetBool("isWalking", isWalking);
        }
    }

    // ---------- Input System message (from the Player Input component) ----------

    // Action "Move" (WASD) -> Unity calls OnMove
    public void OnMove(InputValue value)
    {
        move = value.Get<Vector2>();
    }

    // ---------- Death and new day ----------

    // Called when the monster catches the player (LevelController.OnPlayerCaught)
    public void Die()
    {
        if (isDead) return;    // can only die once

        isDead = true;
        move = Vector2.zero;

        if (animator != null)
        {
            animator.SetBool("isWalking", false);
            animator.SetTrigger("Die");
        }
    }

    // A new day (or the same day again after being caught): alive and standing again
    void HandleDayStarted(int day)
    {
        isDead = false;
        move = Vector2.zero;

        if (animator != null)
        {
            animator.Rebind();   // resets the Animator back to its default state (idle)
        }
    }
}