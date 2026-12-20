using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// TreeSpawner
// ---------------------------------------------------------------------
// At the start of every day (LevelController.OnDayStarted) it removes the
// old trees and places new ones at random spots on the ground:
//   amount = today's tree goal + extraTrees
//
// It avoids: the camp, other trees, and anything with a collider
// (borders, tent, rocks...).
//
// Put it on an empty GameObject "TreeSpawner" in the MIDDLE of the forest.
// =====================================================================
public class TreeSpawner : MonoBehaviour
{
    [Header("What to spawn")]
    [SerializeField] GameObject[] treePrefabs;          // one or more ChristmasTree prefabs

    [Header("How many")]
    [SerializeField] int extraTrees = 4;                // trees = goal + extraTrees

    [Header("Where (a rectangle around this object)")]
    [SerializeField] float areaWidth = 60f;             // X size
    [SerializeField] float areaLength = 60f;            // Z size
    [SerializeField] float minDistanceBetweenTrees = 3f;
    [SerializeField] LayerMask groundLayer;             // set to "Ground"

    [Header("Keep free")]
    [SerializeField] Transform camp;                    // the Camp / Tent object
    [SerializeField] float campClearRadius = 8f;
    [SerializeField] float obstacleCheckRadius = 1f;    // free space needed around each tree

    [Header("Random look")]
    [SerializeField] float minScale = 0.85f;
    [SerializeField] float maxScale = 1.2f;

    private List<GameObject> spawnedTrees = new List<GameObject>();

    void OnEnable()
    {
        LevelController.OnDayStarted += HandleDayStarted;
    }

    void OnDisable()
    {
        LevelController.OnDayStarted -= HandleDayStarted;
    }

    void HandleDayStarted(int day)
    {
        int goal = LevelController.Instance != null ? LevelController.Instance.TreeGoal : 6;
        SpawnTrees(goal + extraTrees);
    }

    public void SpawnTrees(int amount)
    {
        ClearTrees();

        if (treePrefabs == null || treePrefabs.Length == 0)
        {
            Debug.LogWarning("[TreeSpawner] No tree prefabs assigned!");
            return;
        }

        int attempts = 0;
        // Try random spots until we have enough trees
        // (the attempts limit stops an endless loop if the area is too full)
        while (spawnedTrees.Count < amount && attempts < amount * 50)
        {
            attempts++;

            Vector3 position;
            if (!TryGetRandomGroundPoint(out position)) continue;
            if (!IsGoodSpot(position)) continue;

            GameObject prefab = treePrefabs[Random.Range(0, treePrefabs.Length)];
            Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            GameObject tree = Instantiate(prefab, position, rotation, transform);
            tree.transform.localScale *= Random.Range(minScale, maxScale);

            spawnedTrees.Add(tree);
        }

        if (spawnedTrees.Count < amount)
        {
            Debug.LogWarning("[TreeSpawner] Only placed " + spawnedTrees.Count + " of " + amount +
                             " trees. Make the area bigger or minDistanceBetweenTrees smaller.");
        }
    }

    void ClearTrees()
    {
        foreach (GameObject tree in spawnedTrees)
        {
            if (tree != null) Destroy(tree);   // chopped trees are already gone
        }
        spawnedTrees.Clear();
    }

    // Picks a random X/Z and finds the ground height with a Raycast from above
    bool TryGetRandomGroundPoint(out Vector3 point)
    {
        float x = transform.position.x + Random.Range(-areaWidth / 2f, areaWidth / 2f);
        float z = transform.position.z + Random.Range(-areaLength / 2f, areaLength / 2f);

        Vector3 skyPoint = new Vector3(x, transform.position.y + 50f, z);
        RaycastHit hit;
        if (Physics.Raycast(skyPoint, Vector3.down, out hit, 200f, groundLayer))
        {
            point = hit.point;
            return true;
        }

        point = Vector3.zero;
        return false;   // missed the ground (outside the platform)
    }

    bool IsGoodSpot(Vector3 position)
    {
        // 1) Not in the camp area
        if (camp != null)
        {
            Vector3 flatCamp = new Vector3(camp.position.x, position.y, camp.position.z);
            if (Vector3.Distance(position, flatCamp) < campClearRadius) return false;
        }

        // 2) Not too close to another tree
        foreach (GameObject other in spawnedTrees)
        {
            if (Vector3.Distance(position, other.transform.position) < minDistanceBetweenTrees) return false;
        }

        // 3) No other collider there (borders, tent, rocks...). The ground itself is ignored.
        Vector3 checkCenter = position + Vector3.up * (obstacleCheckRadius + 0.2f);
        if (Physics.CheckSphere(checkCenter, obstacleCheckRadius, ~groundLayer, QueryTriggerInteraction.Ignore))
            return false;

        return true;
    }

    // Green rectangle = spawn area, cyan circle = camp free zone (Scene view)
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(transform.position, new Vector3(areaWidth, 1f, areaLength));

        if (camp != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(camp.position, campClearRadius);
        }
    }
}