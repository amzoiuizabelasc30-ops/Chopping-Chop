using UnityEngine;
using UnityEngine.InputSystem;


// PlayerInputController

// Moves the player with WASD 
// and plays the idle / walk / die animations.
// (Chopping is in its own script, PlayerChop: one script = one job.)

// Works with LevelController:
//   - OnPlayerCaught -> plays the death animation
//   - OnDayStarted   -> player is alive again (LevelController moves him to the spawn point)

[RequireComponent(typeof(Rigidbody))]
public class PlayerInputController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] float speed = 5f;          
    [SerializeField] float turnSpeed = 720f;    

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

    // Listen to the LevelController events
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

    // Physics movement goes in FixedUpdate 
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

        // W/S  -> forward/back
        // A/D -> left/right
        // "Forward" = the way the camera looks ,
        // so W is always "up on the screen", no matter where the camera is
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

       
        if (direction.magnitude > 1f)
        {
            direction.Normalize();
        }

       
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

        // Tell the Animator: idle <-> walk 
        if (animator != null)
        {
            animator.SetBool("isWalking", isWalking);
        }
    }

    
    // Action "Move" (WASD) -> Unity calls OnMove
    public void OnMove(InputValue value)
    {
        move = value.Get<Vector2>();
    }

    //Death and new day 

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