using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Pause UI")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private string pausePanelObjectName = "PausePanel";

    [Header("EventSystem Fail-Safe")]
    [SerializeField] private bool deduplicateEventSystems = true;
    [SerializeField] private bool destroyDuplicateEventSystems = false;
    [SerializeField] private bool keepPersistentEventSystem = true;

    public bool IsPaused { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        ResetPauseState(hidePanel: true);
        EnsureSingleEventSystem();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Always restore normal time and clear pause state when entering a new scene
        ResetPauseState(hidePanel: true);

        // If pausePanel was a scene object that got destroyed or wasn't assigned, try rebinding by name
        if (pausePanel == null && !string.IsNullOrEmpty(pausePanelObjectName))
        {
            GameObject found = GameObject.Find(pausePanelObjectName);
            if (found != null)
            {
                pausePanel = found;
                pausePanel.SetActive(false);
            }
        }

        EnsureSingleEventSystem();
    }

    public void EnsureSingleEventSystem()
    {
        if (!deduplicateEventSystems) return;

        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (systems == null || systems.Length <= 1) return;

        EventSystem keeper = EventSystem.current;

        if (keepPersistentEventSystem)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null && systems[i].gameObject.scene.name == "DontDestroyOnLoad")
                {
                    keeper = systems[i];
                    break;
                }
            }
        }

        if (keeper == null)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null && systems[i].gameObject.activeInHierarchy && systems[i].enabled)
                {
                    keeper = systems[i];
                    break;
                }
            }
        }

        if (keeper == null)
        {
            keeper = systems[0];
        }

        if (keeper == null) return;

        if (!keeper.gameObject.activeSelf)
            keeper.gameObject.SetActive(true);
        keeper.enabled = true;

        List<EventSystem> toRemove = new List<EventSystem>();

        for (int i = 0; i < systems.Length; i++)
        {
            EventSystem current = systems[i];
            if (current == null || current == keeper) continue;

            current.enabled = false;
            if (destroyDuplicateEventSystems)
            {
                toRemove.Add(current);
            }
            else
            {
                current.gameObject.SetActive(false);
            }
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            Destroy(toRemove[i].gameObject);
        }
    }

    public void PauseGame()
    {
        if (IsPaused) return;

        IsPaused = true;
        Time.timeScale = 0f;

        if (pausePanel != null)
            pausePanel.SetActive(true);
    }

    public void ResumeGame()
    {
        if (!IsPaused) return;

        IsPaused = false;
        Time.timeScale = 1f;

        if (pausePanel != null)
            pausePanel.SetActive(false);
    }

    public void TogglePause()
    {
        if (IsPaused)
            ResumeGame();
        else
            PauseGame();
    }

    public void RegisterPausePanel(GameObject panel)
    {
        pausePanel = panel;
        if (pausePanel != null)
            pausePanel.SetActive(IsPaused);
    }

    public void ResetTimeScale()
    {
        ResetPauseState(hidePanel: false);
    }

    private void ResetPauseState(bool hidePanel)
    {
        IsPaused = false;
        Time.timeScale = 1f;

        if (hidePanel && pausePanel != null)
            pausePanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Time.timeScale = 1f;
            Instance = null;
        }
    }

    public void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            PauseGame();
        }
    }
}