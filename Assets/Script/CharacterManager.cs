using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PersistentCharacters : MonoBehaviour
{
    public static PersistentCharacters Instance { get; private set; }

    [Header("Naming & Duplicate Cleanup")]
    [Tooltip("Exact or base name used to identify Character root objects (e.g., Characters).")]
    public string characterRootName = "Characters";
    [Tooltip("Destroy any other Characters objects in newly loaded scenes so they do not clash.")]
    public bool destroyDuplicateCharacters = true;

    [Header("Spawn & Offset")]
    [Tooltip("Leave empty to auto-find child named Player, or assign Player directly.")]
    public Transform playerTransform;
    public string playerChildName = "Player";
    public string spawnTag = "SpawnPoint";
    public string spawnObjectName = "SpawnPoint";
    public float spawnOffsetX = -67.87f;
    public float spawnOffsetY = 7.01f;

    [Header("Physics & Movement Reset")]
    public bool resetPhysicsOnLoad = true;
    public bool reEnableMovementOnLoad = true;

    private Coroutine applyRoutine;

    private void Awake()
    {
        // Keep only the first surviving PersistentCharacters instance
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        gameObject.name = characterRootName;

        // Ensure Characters is a root object so DontDestroyOnLoad keeps all children, Rigidbody2Ds, and UI intact
        if (transform.parent != null)
        {
            transform.SetParent(null);
        }

        DontDestroyOnLoad(gameObject);
        ResolvePlayerTransform();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void ResolvePlayerTransform()
    {
        if (playerTransform != null) return;

        Transform byName = transform.Find(playerChildName);
        if (byName != null)
        {
            playerTransform = byName;
            return;
        }

        SimpleMovement movement = GetComponentInChildren<SimpleMovement>(true);
        if (movement != null)
        {
            playerTransform = movement.transform;
            return;
        }

        playerTransform = transform;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Time.timeScale == 0f)
        {
            Time.timeScale = 1f;
        }

        if (destroyDuplicateCharacters)
        {
            RemoveDuplicateCharacters();
        }

        if (applyRoutine != null)
        {
            StopCoroutine(applyRoutine);
        }

        applyRoutine = StartCoroutine(ApplyAfterSceneLoad());
    }

    private void RemoveDuplicateCharacters()
    {
        // 1. Destroy any other PersistentCharacters components/objects
        PersistentCharacters[] allPersistent = FindObjectsByType<PersistentCharacters>(FindObjectsSortMode.None);
        foreach (PersistentCharacters item in allPersistent)
        {
            if (item == null || item == this) continue;
            if (item.gameObject == gameObject) continue;
            Destroy(item.gameObject);
        }

        // 2. Also destroy any scene object named "Characters" (or starting with "Characters") that isn't this one
        List<GameObject> toDestroy = new List<GameObject>();
        GameObject[] allObjects = FindObjectsByType<GameObject>(FindObjectsSortMode.None);

        foreach (GameObject obj in allObjects)
        {
            if (obj == null || obj == gameObject) continue;
            if (obj.transform.IsChildOf(transform)) continue;

            bool isSameName = obj.name == characterRootName || obj.name.StartsWith(characterRootName + " ");
            bool hasPlayerChild = obj.transform.Find(playerChildName) != null;

            if (isSameName || hasPlayerChild)
            {
                toDestroy.Add(obj);
            }
        }

        foreach (GameObject duplicate in toDestroy)
        {
            Destroy(duplicate);
        }
    }

    private IEnumerator ApplyAfterSceneLoad()
    {
        // Wait one frame and one physics step so scene objects and colliders are ready
        yield return null;
        yield return new WaitForFixedUpdate();

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        ResolvePlayerTransform();
        Transform spawn = FindSpawnPoint();

        if (spawn != null && playerTransform != null)
        {
            if (!playerTransform.gameObject.activeSelf)
            {
                playerTransform.gameObject.SetActive(true);
            }

            Vector3 targetPos = spawn.position + new Vector3(spawnOffsetX, spawnOffsetY, 0f);

            Rigidbody2D rb2d = playerTransform.GetComponent<Rigidbody2D>();
            if (rb2d == null)
            {
                rb2d = playerTransform.GetComponentInChildren<Rigidbody2D>(true);
            }

            if (resetPhysicsOnLoad && rb2d != null)
            {
                rb2d.bodyType = RigidbodyType2D.Dynamic;
                rb2d.simulated = true;
                rb2d.position = new Vector2(targetPos.x, targetPos.y);
                rb2d.linearVelocity = Vector2.zero;
                rb2d.angularVelocity = 0f;
                rb2d.WakeUp();
            }

            playerTransform.position = new Vector3(targetPos.x, targetPos.y, playerTransform.position.z);

            if (reEnableMovementOnLoad)
            {
                SimpleMovement movement = playerTransform.GetComponent<SimpleMovement>();
                if (movement == null)
                {
                    movement = playerTransform.GetComponentInChildren<SimpleMovement>(true);
                }

                if (movement != null)
                {
                    movement.enabled = false;
                    movement.enabled = true;
                }
            }
        }

        applyRoutine = null;
    }

    private Transform FindSpawnPoint()
    {
        if (!string.IsNullOrEmpty(spawnTag))
        {
            try
            {
                GameObject tagged = GameObject.FindGameObjectWithTag(spawnTag);
                if (tagged != null)
                {
                    return tagged.transform;
                }
            }
            catch (UnityException)
            {
                // Tag not created yet; fall back to object name
            }
        }

        if (!string.IsNullOrEmpty(spawnObjectName))
        {
            GameObject named = GameObject.Find(spawnObjectName);
            if (named != null)
            {
                return named.transform;
            }
        }

        return null;
    }
}