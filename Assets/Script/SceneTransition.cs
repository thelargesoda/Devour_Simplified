using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    [Header("Transition UI")]
    [SerializeField] private RectTransform transitionPanel;
    [SerializeField] private CanvasGroup rootCanvasGroup;

    [Header("Separate Timers (Seconds)")]
    [SerializeField] private float slideInDuration = 0.45f;
    [SerializeField] private float holdBlackDuration = 0.35f;
    [SerializeField] private float slideOutDuration = 0.45f;
    [SerializeField] private float holdBlackOutDuration = 0.35f;

    [Header("Scene Entry Out Transition")]
    [SerializeField] private bool playOutOnAnySceneLoad = true;
    [SerializeField] private List<string> excludedOutScenes = new List<string>();

    private float screenWidth;
    private bool isTransitioning;
    private bool skipNextSceneLoadOut;

    public bool IsTransitioning => isTransitioning;

    // (Initializes singleton persistence, scene load listener, and off-screen panel parking)
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);

        RefreshScreenWidth();
        if (transitionPanel != null)
        {
            transitionPanel.anchoredPosition = new Vector2(-screenWidth, 0f);
        }

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }
    // --

    // (Cleans up singleton and sceneLoaded subscription)
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }
    // --

    // (Slides the panel out when entering a scene unless TransitionToScene already owns it)
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (skipNextSceneLoadOut)
        {
            skipNextSceneLoadOut = false;
            return;
        }

        if (!playOutOnAnySceneLoad || isTransitioning) return;
        if (excludedOutScenes != null && excludedOutScenes.Contains(scene.name)) return;

        StartCoroutine(PlaySceneEntryOutRoutine());
    }
    // --

    // (Starts the full slide-in, async scene load, hold, and slide-out transition)
    public void TransitionToScene(string sceneName)
    {
        if (isTransitioning || string.IsNullOrEmpty(sceneName)) return;
        StartCoroutine(TransitionRoutine(sceneName));
    }
    // --

    // (Runs slide-in before load, holds black, loads the scene, then slides out)
    private IEnumerator TransitionRoutine(string sceneName)
    {
        isTransitioning = true;
        RefreshScreenWidth();

        if (transitionPanel != null)
        {
            yield return StartCoroutine(SlidePanel(-screenWidth, 0f, slideInDuration));
        }

        if (holdBlackDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdBlackDuration);
        }

        skipNextSceneLoadOut = true;
        AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName);
        while (!loadOp.isDone)
        {
            yield return null;
        }

        yield return null;
        RefreshScreenWidth();

        if (holdBlackOutDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdBlackOutDuration);
        }

        if (transitionPanel != null)
        {
            yield return StartCoroutine(SlidePanel(0f, screenWidth, slideOutDuration));
            transitionPanel.anchoredPosition = new Vector2(-screenWidth, 0f);
        }

        isTransitioning = false;
    }
    // --

    // (Plays the hold-and-slide-out entrance transition when entering a scene directly)
    private IEnumerator PlaySceneEntryOutRoutine()
    {
        isTransitioning = true;
        RefreshScreenWidth();

        if (transitionPanel != null)
        {
            transitionPanel.anchoredPosition = Vector2.zero;
        }

        if (holdBlackOutDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdBlackOutDuration);
        }

        if (transitionPanel != null)
        {
            yield return StartCoroutine(SlidePanel(0f, screenWidth, slideOutDuration));
            transitionPanel.anchoredPosition = new Vector2(-screenWidth, 0f);
        }

        isTransitioning = false;
    }
    // --

    // (Updates horizontal travel distance from the parent Canvas rect)
    private void RefreshScreenWidth()
    {
        if (transitionPanel == null)
        {
            screenWidth = Screen.width;
            return;
        }

        Canvas parentCanvas = transitionPanel.GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform canvasRect = parentCanvas.GetComponent<RectTransform>();
            screenWidth = canvasRect.rect.width > 0f ? canvasRect.rect.width : Screen.width;
        }
        else
        {
            screenWidth = Screen.width;
        }
    }
    // --

    // (Smoothly slides transitionPanel horizontally in unscaled time)
    private IEnumerator SlidePanel(float fromX, float toX, float duration)
    {
        if (transitionPanel == null) yield break;

        if (duration <= 0f)
        {
            transitionPanel.anchoredPosition = new Vector2(toX, transitionPanel.anchoredPosition.y);
            yield break;
        }

        float elapsed = 0f;
        float y = transitionPanel.anchoredPosition.y;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = t * t * (3f - 2f * t);
            transitionPanel.anchoredPosition = new Vector2(Mathf.Lerp(fromX, toX, smoothT), y);
            yield return null;
        }

        transitionPanel.anchoredPosition = new Vector2(toX, y);
    }
    // --
}