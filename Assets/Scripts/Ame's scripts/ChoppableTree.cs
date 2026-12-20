using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// ChoppableTree
// ---------------------------------------------------------------------
// Put this on the ROOT of the ChristmasTree prefab
// (the root also has the Capsule Collider and is on the "Trees" layer).
//
// Every hit shakes the tree. After enough hits the tree falls away from
// the player, tells the LevelController, and disappears.
// =====================================================================
public class ChoppableTree : MonoBehaviour
{
    [Header("Chopping")]
    [SerializeField] int hitsToChop = 3;

    [Header("Effects")]
    [SerializeField] float shakeAmount = 0.08f;
    [SerializeField] float fallDuration = 0.7f;
    [SerializeField] GameObject hitVFX;           // optional particle prefab (like in the L2_5 slides)

    private int hitsTaken = 0;
    private bool isChopped = false;

    public void TakeHit(int power)
    {
        if (isChopped) return;

        hitsTaken += power;

        // Optional particles (e.g. wood chips / snow)
        if (hitVFX != null)
        {
            Instantiate(hitVFX, transform.position + Vector3.up, Quaternion.identity);
        }

        if (hitsTaken >= hitsToChop)
        {
            StartCoroutine(FallAndDisappear());
        }
        else
        {
            StartCoroutine(Shake());
        }
    }

    // Small shake to show the hit
    IEnumerator Shake()
    {
        Vector3 startPos = transform.position;
        for (int i = 0; i < 4; i++)
        {
            Vector3 offset = Random.insideUnitSphere * shakeAmount;
            offset.y = 0f;
            transform.position = startPos + offset;
            yield return new WaitForSeconds(0.03f);
        }
        transform.position = startPos;
    }

    // The tree tips over (away from the player), then is removed
    IEnumerator FallAndDisappear()
    {
        isChopped = true;

        // Count it right away (the LevelController handles the goal and the night)
        if (LevelController.Instance != null)
        {
            LevelController.Instance.RegisterTreeChopped();
        }

        // The fallen tree doesn't block anything anymore
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
        }
        NavMeshObstacle obstacle = GetComponent<NavMeshObstacle>();
        if (obstacle != null) obstacle.enabled = false;   // the monster can walk here again

        // Fall direction: away from the player
        Vector3 fallDirection = transform.forward;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            fallDirection = transform.position - player.transform.position;
            fallDirection.y = 0f;
            fallDirection.Normalize();
        }
        Vector3 fallAxis = Vector3.Cross(Vector3.up, fallDirection);   // the "hinge" at the bottom of the trunk

        Quaternion startRotation = transform.rotation;
        Quaternion endRotation = Quaternion.AngleAxis(85f, fallAxis) * startRotation;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / fallDuration;
            // t * t = starts slow and speeds up, like a real falling tree
            transform.rotation = Quaternion.Slerp(startRotation, endRotation, t * t);
            yield return null;
        }

        yield return new WaitForSeconds(0.6f);

        // Shrink away, then delete
        Vector3 startScale = transform.localScale;
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.3f;
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
            yield return null;
        }

        Destroy(gameObject);
    }
}