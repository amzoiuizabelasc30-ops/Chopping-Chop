using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
// PlayerChop
// ---------------------------------------------------------------------
// Left click (action "Attack") = swing the axe.
// Plays the "Chop" animation, and a moment later (when the axe "lands")
// hits the closest tree in front of the player.
//
// Put this on the "Player" root object (next to PlayerInputController).
// The Player Input component (Send Messages) calls OnAttack here.
// =====================================================================
public class PlayerChop : MonoBehaviour
{
    [Header("Chopping")]
    [SerializeField] float chopDistance = 1.2f;   // how far in front of the player we look for trees
    [SerializeField] float chopRadius = 1.2f;     // size of the "hit area"
    [SerializeField] float chopCooldown = 0.6f;   // seconds between two swings
    [SerializeField] float hitDelay = 0.25f;      // seconds into the animation when the axe hits
    [SerializeField] int axePower = 1;            // damage per hit
    [SerializeField] LayerMask treeLayers;        // set this to "Trees" in the Inspector

    [Header("References")]
    [SerializeField] Animator animator;           // the Animator on the model (child)

    private float nextChopTime = 0f;
    private PlayerInputController playerController;

    void Awake()
    {
        playerController = GetComponent<PlayerInputController>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
    }

    // Action "Attack" (left mouse click) -> Unity calls OnAttack
    public void OnAttack(InputValue value)
    {
        if (!value.isPressed) return;                                   // only on press
        if (Time.time < nextChopTime) return;                           // still swinging
        if (playerController != null && playerController.IsDead) return; // dead players don't chop

        nextChopTime = Time.time + chopCooldown;

        if (animator != null)
        {
            animator.SetTrigger("Chop");
        }

        // Wait a little so the tree reacts when the axe actually touches it
        // (Invoke, like the LevelController in the collisions slides)
        Invoke(nameof(HitTree), hitDelay);
    }

    void HitTree()
    {
        ChoppableTree tree = FindTreeInFront();
        if (tree != null)
        {
            tree.TakeHit(axePower);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayChop();
        }
    }


    ChoppableTree FindTreeInFront()
    {
        // All tree colliders inside a sphere in front of the player
        Collider[] hits = Physics.OverlapSphere(GetChopCenter(), chopRadius, treeLayers);

        ChoppableTree closest = null;
        float closestDistance = Mathf.Infinity;

        foreach (Collider hit in hits)
        {
            // The collider can be on a child, so we also look in the parents
            ChoppableTree tree = hit.GetComponentInParent<ChoppableTree>();
            if (tree == null) continue;

            float distance = Vector3.Distance(transform.position, tree.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = tree;
            }
        }

        return closest;
    }

    // A point in front of the player, at about chest height
    Vector3 GetChopCenter()
    {
        return transform.position + transform.forward * chopDistance + Vector3.up;
    }

    // Red sphere in the Scene view = the area where trees can be hit
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(GetChopCenter(), chopRadius);
    }
}