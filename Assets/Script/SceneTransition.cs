using System.Collections;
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

    private float screenWidth;
    private bool isTransitioning;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        RefreshScreenWidth();

        if (transitionPanel != null)
        {
            transitionPanel.anchoredPosition = new Vector2(-screenWidth, 0f);
        }
    }

    public void TransitionToScene(string sceneName)
    {
        if (isTransitioning) return;
        StartCoroutine(TransitionRoutine(sceneName));
    }

    private IEnumerator TransitionRoutine(string sceneName)
    {
        isTransitioning = true;
        RefreshScreenWidth();

        // 1. Slide IN from left to right (-screenWidth -> 0) to cover the current scene
        if (transitionPanel != null)
        {
            yield return StartCoroutine(SlidePanel(
                fromX: -screenWidth,
                toX: 0f,
                duration: slideInDuration
            ));
        }

        // 2. Hold the black screen before starting the scene transition / load
        if (holdBlackDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdBlackDuration);
        }

        // 3. Load the next scene while the screen is covered
        AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName);
        while (!loadOp.isDone)
        {
            yield return null;
        }

        yield return null;
        RefreshScreenWidth();

        // 4. Hold the black screen after the new scene finishes loading before sliding out
        if (holdBlackOutDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdBlackOutDuration);
        }

        // 5. Slide OUT to the right (0 -> +screenWidth) to reveal the new scene
        if (transitionPanel != null)
        {
            yield return StartCoroutine(SlidePanel(
                fromX: 0f,
                toX: screenWidth,
                duration: slideOutDuration
            ));

            // Park back on the left off-screen for the next transition
            transitionPanel.anchoredPosition = new Vector2(-screenWidth, 0f);
        }

        isTransitioning = false;
    }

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

    private IEnumerator SlidePanel(float fromX, float toX, float duration)
    {
        if (duration <= 0f)
        {
            Vector2 instantPos = transitionPanel.anchoredPosition;
            instantPos.x = toX;
            transitionPanel.anchoredPosition = instantPos;
            yield break;
        }

        float elapsed = 0f;
        Vector2 pos = transitionPanel.anchoredPosition;
        pos.x = fromX;
        transitionPanel.anchoredPosition = pos;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = t * t * (3f - 2f * t);

            pos.x = Mathf.Lerp(fromX, toX, smoothT);
            transitionPanel.anchoredPosition = pos;
            yield return null;
        }

        pos.x = toX;
        transitionPanel.anchoredPosition = pos;
    }
}