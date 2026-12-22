using UnityEngine;
using UnityEngine.InputSystem;

/// On a Spot Light that is a child of the player (so it moves with the player).
/// It points towards the mouse cursor. F turns it on/off.
/// The monster asks IsInBeam(...) to know if it's being lit up.

[RequireComponent(typeof(Light))]
public class Flashlight : MonoBehaviour
{
    [Tooltip("Reads the F key here. Turn OFF if the player's Input Actions call Toggle() instead, or F will toggle twice.")]
    public bool readFKeyDirectly = true;
    public bool startOn = false;

    [Header("Aim at the mouse")]
    [Tooltip("On = the beam points towards the mouse cursor. Off = it points where the player faces.")]
    public bool followMouse = true;
    [Tooltip("Left empty = uses the Main Camera.")]
    public Camera aimCamera;
    [Tooltip("Height of the ground the cursor is 'pointing at' (usually 0).")]
    public float groundHeight = 0f;
    [Tooltip("How much the beam tilts down towards the ground, in degrees.")]
    public float tiltDown = 15f;
    [Tooltip("How fast the beam turns towards the mouse. 0 = instantly.")]
    public float turnSpeed = 20f;

    [Tooltip("Extra degrees of 'forgiveness' so the beam doesn't have to hit the monster perfectly.")]
    public float extraAngle = 5f;

    [Tooltip("Things that block the beam (ex: trees, walls). 'Nothing' = the beam goes through everything.")]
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

    // LateUpdate runs after the player has moved and turned, so the beam always wins.
    void LateUpdate()
    {
        if (!followMouse || Mouse.current == null) return;

        Camera cam = aimCamera != null ? aimCamera : Camera.main;
        if (cam == null) return;

        // Where does the mouse touch the ground?
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        Plane ground = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));
        if (!ground.Raycast(ray, out float enter)) return;
        Vector3 mousePoint = ray.GetPoint(enter);

        Vector3 flatDir = mousePoint - transform.position;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude < 0.01f) return; // mouse right on the player: keep the old direction

        // The flashlight's aim at the mouse
        Quaternion target = Quaternion.LookRotation(flatDir) * Quaternion.Euler(tiltDown, 0f, 0f); // where the light should point
        transform.rotation = turnSpeed <= 0f
            ? target
            : Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime); // turn on the light
    }

    public void Toggle() => SetOn(!IsOn);

    public void SetOn(bool on)
    {
        beam.enabled = on;
        if (clickSound != null) clickSound.Play();
    }

    /// True if the flashlight is on and the point is inside the light cone.
    public bool IsInBeam(Vector3 point)
    {
        if (!IsOn) return false;

        Vector3 origin = transform.position;
        Vector3 toPoint = point - origin;
        if (toPoint.magnitude > beam.range) return false;

        // Compare directions "from above" (ignoring height), because the camera looks down and the light is tilted towards the ground.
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
