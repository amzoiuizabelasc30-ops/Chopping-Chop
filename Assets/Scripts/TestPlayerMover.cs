using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// TEMPORARY test player for Iza's test scene, until the real player from the other branch exists.
/// Put it on a Capsule tagged "Player" (it adds a CharacterController). WASD to move.
/// Do NOT use this in ForestLevel.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class TestPlayerMover : MonoBehaviour
{
    public float speed = 5f;
    public float turnSpeed = 12f;
    public float gravity = -20f;

    CharacterController controller;
    float verticalVelocity;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Update()
    {
        Vector2 input = Vector2.zero;
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.wKey.isPressed) input.y += 1;
            if (k.sKey.isPressed) input.y -= 1;
            if (k.dKey.isPressed) input.x += 1;
            if (k.aKey.isPressed) input.x -= 1;
        }

        Vector3 move = new Vector3(input.x, 0f, input.y);
        if (move.sqrMagnitude > 1f) move.Normalize();

        if (move.sqrMagnitude > 0.01f)
        {
            Quaternion target = Quaternion.LookRotation(move);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = move * speed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }
}
