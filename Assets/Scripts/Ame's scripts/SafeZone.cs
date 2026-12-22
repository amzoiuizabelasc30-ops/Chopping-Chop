using UnityEngine;

// SafeZone

// When the player walks in, we ask the LevelController:
//   - goal reached -> next day (or the win screen on the last day)
//   - not reached  -> the UI shows "Chop X more tree(s) first!"


public class SafeZone : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        // Only the player counts (the Player object needs the tag "Player")
        if (!other.CompareTag("Player")) return;

        if (LevelController.Instance != null)
        {
            LevelController.Instance.TryEnterSafeZone();
        }
    }
}