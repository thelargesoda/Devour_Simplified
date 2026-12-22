using System;
using System.Collections;
using UnityEngine;

public class EnemySpawn : MonoBehaviour
{
    public enum SpawnMode
    {
        FocusPoint,
        AreaPoint
    }

    [Serializable]
    public struct EnemySpawnEntry
    {
        public GameObject prefab;
        [Min(1)] public int count;
        [Min(0f)] public float intervalSeconds;
    }

    [Header("Spawn Mode")]
    [SerializeField] private SpawnMode defaultMode = SpawnMode.FocusPoint;
    [SerializeField] private bool spawnOnStart = false;

    [Header("Focus Point")]
    [SerializeField] private Transform focusPoint;
    [SerializeField] private GameObject focusPrefab;

    [Header("Area Point")]
    [SerializeField] private Collider2D areaCollider;
    [SerializeField] private EnemySpawnEntry[] enemyEntries;

    private Coroutine areaSpawnRoutine;

    // (Initializes optional startup spawning)
    private void Start()
    {
        if (spawnOnStart)
        {
            Spawn(defaultMode);
        }
    }
    // ---

    // (Triggers enemy spawning using the configured default mode; UnityEvent-friendly)
    public void SpawnDefault()
    {
        Spawn(defaultMode);
    }
    // ---

    public void SpawnFocusMode()
    {
        Spawn(SpawnMode.FocusPoint);
    }
    // ---

    // (UnityEvent wrapper to spawn area waves)
    public void SpawnAreaMode()
    {
        Spawn(SpawnMode.AreaPoint);
    }
    // ---

    // (Triggers either FocusPoint or AreaPoint spawning from another script or event)
    public void Spawn(SpawnMode mode)
    {
        if (mode == SpawnMode.FocusPoint)
        {
            SpawnAtFocusPoint();
            return;
        }

        SpawnAreaEnemies();
    }
    // ---

    // (Spawns one enemy at the exact focus point transform, or this object's transform)
    public void SpawnAtFocusPoint()
    {
        GameObject prefabToSpawn = focusPrefab != null
            ? focusPrefab
            : (enemyEntries != null && enemyEntries.Length > 0 ? enemyEntries[0].prefab : null);

        if (prefabToSpawn == null) return;

        Transform target = focusPoint != null ? focusPoint : transform;
        Instantiate(prefabToSpawn, target.position, target.rotation);
    }
    // ---

    // (Starts spawning all indexed enemy prefabs inside the shared area collider)
    public void SpawnAreaEnemies()
    {
        if (areaCollider == null || enemyEntries == null || enemyEntries.Length == 0) return;

        if (areaSpawnRoutine != null)
        {
            StopCoroutine(areaSpawnRoutine);
        }

        areaSpawnRoutine = StartCoroutine(SpawnAreaEnemiesRoutine());
    }
    // ---

    // (Spawns each prefab entry in order with immediate first spawn and per-entry interval)
    private IEnumerator SpawnAreaEnemiesRoutine()
    {
        bool spawnedAny = false;

        for (int e = 0; e < enemyEntries.Length; e++)
        {
            EnemySpawnEntry entry = enemyEntries[e];
            if (entry.prefab == null || entry.count <= 0) continue;

            for (int i = 0; i < entry.count; i++)
            {
                if (spawnedAny && entry.intervalSeconds > 0f)
                {
                    yield return new WaitForSeconds(entry.intervalSeconds);
                }

                Vector3 spawnPos = GetRandomPointInCollider(areaCollider);
                Instantiate(entry.prefab, spawnPos, Quaternion.identity);
                spawnedAny = true;
            }
        }

        areaSpawnRoutine = null;
    }
    // ---

    // (Returns a random point clamped inside the shared 2D area collider)
    private static Vector3 GetRandomPointInCollider(Collider2D col)
    {
        Bounds b = col.bounds;
        Vector2 randomPoint = new Vector2(
            UnityEngine.Random.Range(b.min.x, b.max.x),
            UnityEngine.Random.Range(b.min.y, b.max.y)
        );

        Vector2 clamped = col.ClosestPoint(randomPoint);
        return new Vector3(clamped.x, clamped.y, col.transform.position.z);
    }
    // ---

    // (Stops any running area-spawn coroutine when disabled)
    private void OnDisable()
    {
        if (areaSpawnRoutine != null)
        {
            StopCoroutine(areaSpawnRoutine);
            areaSpawnRoutine = null;
        }
    }
    // ---

    // (Draws a gizmo at the exact focus spawn transform)
    private void OnDrawGizmosSelected()
    {
        Transform target = focusPoint != null ? focusPoint : transform;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(target.position, 0.5f);
    }
    // ---
}