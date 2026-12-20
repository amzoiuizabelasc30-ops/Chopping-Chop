using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Put this on a Spot Light that is a child of the player (so it points where the player faces).
/// F turns it on/off. The monster asks IsInBeam(...) to know if it's being lit up.
/// </summary>
[RequireComponent(typeof(Light))]
public class Flashlight : MonoBehaviour
{
    [Tooltip("Reads the F key here. Turn OFF if the player's Input Actions call Toggle() instead, or F will toggle twice.")]
    public bool readFKeyDirectly = true;
    public bool startOn = false;

    [Tooltip("Extra degrees of 'forgiveness' so the beam doesn't have to hit the monster perfectly.")]
    public float extraAngle = 5f;

    [Tooltip("Things that block the beam (e.g. trees, walls). 'Nothing' = the beam goes through everything.")]
    public LayerMask blockingLayers = 0;

    [Tooltip("Optional click sound.")]
    public AudioSource clickSound;

    Light beam;

    public bool IsOn => beam != null && beam.enabled;
    public float Range => beam.range;

    void Awake()
    {
        beam = GetComponent<Light>();
        if (beam.type != LightType.Spot)
            Debug.LogWarning("[Flashlight] The Light should be a Spot light.");
        beam.enabled = startOn;
    }

    void Update()
    {
        if (readFKeyDirectly && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle() => SetOn(!IsOn);

    public void SetOn(bool on)
    {
        beam.enabled = on;
        if (clickSound != null) clickSound.Play();
    }

    /// <summary>True if the flashlight is on and the point is inside the light cone.</summary>
    public bool IsInBeam(Vector3 point)
    {
        if (!IsOn) return false;

        Vector3 origin = transform.position;
        Vector3 toPoint = point - origin;
        if (toPoint.magnitude > beam.range) return false;

        // Compare directions "from above" (ignoring height), because the camera looks down
        // and the light is tilted towards the ground.
        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        Vector3 flatToPoint = Vector3.ProjectOnPlane(toPoint, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f || flatToPoint.sqrMagnitude < 0.0001f) return true;

        float halfAngle = beam.spotAngle * 0.5f + extraAngle;
        if (Vector3.Angle(flatForward, flatToPoint) > halfAngle) return false;

        if (blockingLayers != 0 && Physics.Linecast(origin, point, blockingLayers, QueryTriggerInteraction.Ignore))
            return false;

        return true;
    }

    void OnDrawGizmosSelected()
    {
        Light l = GetComponent<Light>();
        if (l == null) return;
        Gizmos.color = Color.yellow;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (fwd == Vector3.zero) return;
        float half = l.spotAngle * 0.5f + extraAngle;
        Vector3 left = Quaternion.Euler(0, -half, 0) * fwd * l.range;
        Vector3 right = Quaternion.Euler(0, half, 0) * fwd * l.range;
        Gizmos.DrawLine(transform.position, transform.position + left);
        Gizmos.DrawLine(transform.position, transform.position + right);
        Gizmos.DrawLine(transform.position + left, transform.position + right);
    }
}
