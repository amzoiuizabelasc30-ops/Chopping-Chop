using UnityEngine;

// =====================================================================
// FlashlightOrbit
// ---------------------------------------------------------------------
// Keeps the flashlight on the side of the player it is pointing to,
// like a hand holding it out. This way the beam never starts INSIDE the
// player's body, so the player doesn't block the light with his shadow.
//
// Put this on the same object as the Flashlight script (the Spot Light,
// child of Player). It doesn't change the Flashlight script at all:
// Flashlight decides WHERE to point (the mouse), this script only moves
// the light around the player to match that direction.
// =====================================================================

// Runs AFTER the other scripts (higher number = later), so we use the
// direction the Flashlight script has just chosen this frame.
[DefaultExecutionOrder(100)]
public class FlashlightOrbit : MonoBehaviour
{
    [SerializeField] Transform player;      // left empty = the parent (Player)
    [SerializeField] float height = 1.5f;   // hand height above the player's feet
    [SerializeField] float distance = 0.8f; // how far from the player's center (bigger than the body)

    void Awake()
    {
        if (player == null)
        {
            player = transform.parent;
        }
    }

    void LateUpdate()
    {
        if (player == null) return;

        // The direction the beam points, flat on the ground
        Vector3 direction = transform.forward;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;   // pointing straight down: keep the old position
        direction.Normalize();

        // Put the light a little away from the player, in that direction
        transform.position = player.position + Vector3.up * height + direction * distance;
    }

    // Yellow circle in the Scene view = where the flashlight can be around the player
    void OnDrawGizmosSelected()
    {
        Transform center = player != null ? player : transform.parent;
        if (center == null) return;

        Gizmos.color = Color.yellow;
        Vector3 middle = center.position + Vector3.up * height;
        Vector3 previous = middle + Vector3.forward * distance;
        for (int i = 1; i <= 32; i++)
        {
            float angle = i / 32f * Mathf.PI * 2f;
            Vector3 next = middle + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
}