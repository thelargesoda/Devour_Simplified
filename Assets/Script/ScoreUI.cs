using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ScoreUI : MonoBehaviour
{
    public static ScoreUI Instance { get; private set; }

    [Header("UI Reference")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private string scoreObjectName = "Score";
    [SerializeField] private string prefix = "Kill Count : ";

    [Header("Count-Up Transition")]
    [Min(0.01f)][SerializeField] private float countDuration = 0.45f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Debug")]
    [SerializeField] private bool logTextUpdates = false;

    private int displayedScore;
    private Coroutine countRoutine;
    private bool isPrimaryInstance;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            isPrimaryInstance = false;
            enabled = false;
            return;
        }

        Instance = this;
        isPrimaryInstance = true;
        ResolveScoreText();
    }

    private void OnEnable()
    {
        if (Instance == null)
        {
            Instance = this;
            isPrimaryInstance = true;
        }
        else if (Instance != this)
        {
            isPrimaryInstance = false;
            enabled = false;
            return;
        }

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        ResolveScoreText();
        SyncSubscription(snapToCurrent: true);
    }

    private void Start()
    {
        if (!isPrimaryInstance || Instance != this) return;

        ResolveScoreText();
        SyncSubscription(snapToCurrent: countRoutine == null);
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (Score.Instance != null)
        {
            Score.Instance.OnScoreChanged -= HandleScoreChanged;
        }

        if (countRoutine != null)
        {
            StopCoroutine(countRoutine);
            countRoutine = null;
        }

        if (Instance == this)
        {
            Instance = null;
            isPrimaryInstance = false;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!isPrimaryInstance || Instance != this) return;

        // Clear stale reference from the previous scene if it was destroyed
        if (scoreText == null)
        {
            ResolveScoreText();
        }

        SyncSubscription(snapToCurrent: countRoutine == null);
    }

    private void SyncSubscription(bool snapToCurrent)
    {
        if (Score.Instance == null)
        {
            UpdateText(displayedScore);
            return;
        }

        Score.Instance.OnScoreChanged -= HandleScoreChanged;
        Score.Instance.OnScoreChanged += HandleScoreChanged;

        if (snapToCurrent)
        {
            displayedScore = Score.Instance.CurrentScore;
            UpdateText(displayedScore);
        }
    }

    private void ResolveScoreText()
    {
        if (scoreText != null) return;

        if (gameObject.name == scoreObjectName && TryGetComponent(out TMP_Text selfText))
        {
            scoreText = selfText;
            return;
        }

        // Prefer an active Score TMP_Text first so inactive panels don't hijack the reference
        TMP_Text[] activeTexts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (TMP_Text text in activeTexts)
        {
            if (text != null && text.gameObject.name == scoreObjectName)
            {
                scoreText = text;
                return;
            }
        }

        TMP_Text[] allTexts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (TMP_Text text in allTexts)
        {
            if (text != null && text.gameObject.name == scoreObjectName)
            {
                scoreText = text;
                return;
            }
        }
    }

    private void HandleScoreChanged(int newScore)
    {
        if (!isActiveAndEnabled || !isPrimaryInstance || Instance != this) return;

        if (scoreText == null)
        {
            ResolveScoreText();
            if (scoreText == null) return;
        }

        if (countRoutine != null)
        {
            StopCoroutine(countRoutine);
        }

        countRoutine = StartCoroutine(AnimateScoreTo(newScore));
    }

    private IEnumerator AnimateScoreTo(int targetScore)
    {
        int startScore = displayedScore;
        if (startScore == targetScore)
        {
            UpdateText(targetScore);
            countRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < countDuration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / countDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            displayedScore = Mathf.RoundToInt(Mathf.Lerp(startScore, targetScore, eased));
            UpdateText(displayedScore);
            yield return null;
        }

        displayedScore = targetScore;
        UpdateText(displayedScore);
        countRoutine = null;
    }

    private void UpdateText(int value)
    {
        if (scoreText == null) return;

        scoreText.text = $"{prefix}{value}";

        if (logTextUpdates)
        {
            Debug.Log($"[ScoreUI] '{scoreText.text}' -> {scoreText.gameObject.name} (id={scoreText.GetEntityId()})", scoreText);
        }
    }
}