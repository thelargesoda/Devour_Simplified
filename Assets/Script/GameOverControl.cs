using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameOverControl : MonoBehaviour
{
    public static GameOverControl Instance { get; private set; }

    [Serializable]
    public struct DeathTextEntry
    {
        [TextArea(2, 5)] public string message;
        public bool useTypewriter;
        public float charactersPerSecondOverride;
        public float stayDuration;
    }

    [Header("Dead Point Threshold")]
    [Min(1)][SerializeField] private int requiredDeadPoints = 1;
    [SerializeField] private bool dontDestroyOnLoad = false;

    [Header("Auto-Found UI")]
    [SerializeField] private Graphic blackHoldGraphic;
    [SerializeField] private string blackHoldObjectName = "BlackHold";
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private List<string> gameOverPanelNames = new List<string> { "GameOver", "MainMenuPanel" };
    [SerializeField] private string textTransitionObjectName = "TextTransition";
    [SerializeField] private TMP_Text transitionText;
    [SerializeField] private Animator transitionAnimator;

    [Header("Fade & Hold Timing")]
    [SerializeField] private float fadeToBlackDuration = 1.5f;
    [SerializeField] private float textStartDelay = 0f;
    [SerializeField] private float holdAfterTextDuration = 0.35f;
    [SerializeField] private bool pauseTimeOnGameOver = false;
    [SerializeField] private bool hideGameOverPanelOnStart = true;

    [Header("Death Text Sequence")]
    [SerializeField] private bool playDeathTextSequence = true;
    [SerializeField]
    private List<DeathTextEntry> deathEntries = new List<DeathTextEntry>
    {
        new DeathTextEntry { message = "You fell...", useTypewriter = true }
    };
    [SerializeField] private float defaultCharactersPerSecond = 12f;
    [SerializeField] private float stayDuration = 2.2f;
    [SerializeField] private bool disableTextAfterSequence = true;

    [Header("Animator States & Parameters")]
    [SerializeField] private string entryStateName = "TransitionAnim";
    [SerializeField] private string fadeOutStateName = "FadeOutText";
    [SerializeField] private string offBoolName = "Off";
    [SerializeField] private string onTriggerName = "On";
    [SerializeField] private string nextTriggerName = "Next";

    [Header("Character Reset")]
    [SerializeField] private bool resetCharactersOnSceneChange = true;
    [SerializeField] private bool reenableMovementOnReset = true;
    [SerializeField] private bool playEntranceOnRestart = true;
    [SerializeField] private string entranceStateName = "Entrance_Nuel";
    [SerializeField] private float entranceStartDelay = 0.05f;
    [SerializeField] private float entranceUnlockPadding = 0.05f;
    [SerializeField] private float transitionWaitTimeout = 8f;

    [Header("Scene Navigation")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private bool useTransitionForRestart = true;
    [SerializeField] private bool useTransitionForMainMenu = true;

    [Header("Events")]
    [SerializeField] private UnityEvent onGameOverTriggered;

    private readonly HashSet<EntityId> countedDeadCharacters = new HashSet<EntityId>();
    private Coroutine sequenceRoutine;
    private Coroutine fadeRoutine;
    private Coroutine textRoutine;
    private Coroutine entranceRoutine;
    private bool pendingRestartEntrance;

    public int DeadPoints { get; private set; }
    public bool IsGameOver { get; private set; }

    public event Action<int, int> OnDeadPointsChanged;
    public event Action OnGameOver;

    // (Initializes singleton, scene load listeners, and reset/navigation lifecycle)
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (dontDestroyOnLoad) DontDestroyOnLoad(gameObject);

        ResolveReferences();
        ResetStateForScene(hidePanels: hideGameOverPanelOnStart);
    }

    private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        StopActiveRoutines();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResolveReferences();
        ResetStateForScene(hidePanels: true);

        if (resetCharactersOnSceneChange)
        {
            ResetAllCharacters(playEntrance: false);
        }

        bool shouldPlayEntrance = pendingRestartEntrance && playEntranceOnRestart;
        pendingRestartEntrance = false;

        if (shouldPlayEntrance)
        {
            if (entranceRoutine != null) StopCoroutine(entranceRoutine);
            entranceRoutine = StartCoroutine(PlayEntranceAfterTransitionRoutine());
        }
    }

    public void RegisterCharacterDied(Component character)
    {
        EntityId id = character != null ? character.GetEntityId() : default;
        if (character != null && !countedDeadCharacters.Add(id)) return;
        AddDeadPoint();
    }

    public void AddDeadPoint(int amount = 1)
    {
        if (amount <= 0 || IsGameOver) return;

        DeadPoints += amount;
        OnDeadPointsChanged?.Invoke(DeadPoints, requiredDeadPoints);

        if (DeadPoints >= requiredDeadPoints) TriggerGameOver();
    }

    public void TriggerGameOver()
    {
        if (IsGameOver) return;

        IsGameOver = true;
        ResolveReferences();
        StopActiveRoutines();
        sequenceRoutine = StartCoroutine(GameOverSequenceRoutine());
    }

    public void RestartLevel()
    {
        pendingRestartEntrance = playEntranceOnRestart;
        PrepareForSceneChange(playEntrance: false);
        LoadSceneWithOptionalTransition(SceneManager.GetActiveScene().name, useTransitionForRestart);
    }

    public void LoadMainMenu()
    {
        if (string.IsNullOrEmpty(mainMenuSceneName)) return;
        pendingRestartEntrance = false;
        PrepareForSceneChange(playEntrance: false);
        LoadSceneWithOptionalTransition(mainMenuSceneName, useTransitionForMainMenu);
    }

    public void ResetStateForScene(bool hidePanels = true)
    {
        StopActiveRoutines(stopEntrance: false);
        DeadPoints = 0;
        IsGameOver = false;
        countedDeadCharacters.Clear();

        if (!hidePanels) return;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        GameObject textObj = GetTransitionObject();
        if (textObj != null) textObj.SetActive(false);
        SetBlackHoldAlpha(0f, enable: false);
    }

    private void PrepareForSceneChange(bool playEntrance)
    {
        StopActiveRoutines(stopEntrance: false);
        DeadPoints = 0;
        IsGameOver = false;
        countedDeadCharacters.Clear();
        SetBlackHoldAlpha(0f, enable: false);

        Time.timeScale = 1f;
        if (GameManager.Instance != null) GameManager.Instance.ResetTimeScale();

        if (resetCharactersOnSceneChange) ResetAllCharacters(playEntrance: playEntrance);
    }

    private void LoadSceneWithOptionalTransition(string sceneName, bool useTransition)
    {
        if (useTransition && SceneTransitionManager.Instance != null)
        {
            SceneTransitionManager.Instance.TransitionToScene(sceneName);
            return;
        }

        if (PersistentSceneTransition.Instance != null)
        {
            if (useTransition) PersistentSceneTransition.Instance.TransitionToScene(sceneName);
            else PersistentSceneTransition.Instance.LoadSceneInstant(sceneName);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }
    // --

    // (Locks movement, resets facing via SimpleMovement, plays entrance after transition, then unlocks)
    private IEnumerator PlayEntranceAfterTransitionRoutine()
    {
        yield return null;

        float elapsed = 0f;
        while (IsAnyTransitionActive() && elapsed < transitionWaitTimeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (entranceStartDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(entranceStartDelay);
        }

        TriggerCharactersEntrance();
        entranceRoutine = null;
    }

    private bool IsAnyTransitionActive()
    {
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)
            return true;

        return false;
    }

    private void TriggerCharactersEntrance()
    {
        if (string.IsNullOrEmpty(entranceStateName)) return;

        int entranceHash = Animator.StringToHash(entranceStateName);
        Character[] characters = FindObjectsByType<Character>(FindObjectsInactive.Include);
        var processed = new HashSet<Character>();

        foreach (Character character in characters)
        {
            if (character == null || !processed.Add(character)) continue;

            FaceCharacterRight(character);

            SimpleMovement[] movements = character.GetComponentsInChildren<SimpleMovement>(true);
            foreach (SimpleMovement movement in movements)
            {
                if (movement != null) movement.enabled = false;
            }

            Animator anim = character.GetComponentInChildren<Animator>(true);
            float clipDuration = 0f;

            if (anim != null && anim.HasState(0, entranceHash))
            {
                anim.SetBool("Dead", false);
                anim.SetBool("IsWalking", false);
                anim.SetBool("Run", false);
                anim.SetBool("Jump", false);
                anim.SetBool("Fall", false);
                anim.Play(entranceHash, 0, 0f);
                anim.Update(0f);
                clipDuration = GetClipLength(anim, entranceStateName);
            }

            StartCoroutine(UnlockMovementAfterEntranceRoutine(movements, clipDuration));
        }
    }

    private static void FaceCharacterRight(Character character)
    {
        if (character == null) return;

        Transform target = character.transform;

        Rigidbody2D rb = target.GetComponent<Rigidbody2D>();
        if (rb == null) rb = target.GetComponentInParent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        Vector3 euler = target.localEulerAngles;
        euler.y = 0f;
        target.localEulerAngles = euler;
    }

    private IEnumerator UnlockMovementAfterEntranceRoutine(SimpleMovement[] movements, float clipDuration)
    {
        float waitTime = Mathf.Max(0f, clipDuration) + Mathf.Max(0f, entranceUnlockPadding);
        if (waitTime > 0f) yield return new WaitForSecondsRealtime(waitTime);

        if (!reenableMovementOnReset || movements == null) yield break;

        foreach (SimpleMovement movement in movements)
        {
            if (movement != null) movement.enabled = true;
        }
    }

    // (Restores persistent Character stats, clears Dead bool, and optionally triggers entrance state)
    private void ResetAllCharacters(bool playEntrance)
    {
        Character[] characters = FindObjectsByType<Character>(FindObjectsInactive.Include);
        var processed = new HashSet<Character>();

        foreach (Character character in characters)
        {
            if (character == null || !processed.Add(character)) continue;

            character.SendMessage("ResetForNewRun", SendMessageOptions.DontRequireReceiver);

            Animator anim = character.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.SetBool("Dead", false);
                anim.SetBool("IsWalking", false);
                anim.SetBool("Run", false);
                anim.SetBool("Jump", false);
                anim.SetBool("Fall", false);
                anim.Rebind();
                anim.Update(0f);

                if (playEntrance && !string.IsNullOrEmpty(entranceStateName))
                {
                    int entranceHash = Animator.StringToHash(entranceStateName);
                    if (anim.HasState(0, entranceHash))
                    {
                        anim.Play(entranceHash, 0, 0f);
                        anim.Update(0f);
                    }
                }
            }

            if (reenableMovementOnReset)
            {
                SimpleMovement[] movements = character.GetComponentsInChildren<SimpleMovement>(true);
                foreach (SimpleMovement movement in movements)
                {
                    if (movement != null) movement.enabled = true;
                }
            }
        }
    }
    // --

    // (Runs BlackHold fade and TextTransition in parallel before revealing the GameOver panel)
    private IEnumerator GameOverSequenceRoutine()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        fadeRoutine = StartCoroutine(FadeToBlackRoutine());
        if (playDeathTextSequence && deathEntries != null && deathEntries.Count > 0)
        {
            textRoutine = StartCoroutine(PlayDeathTextAfterDelay());
        }

        yield return fadeRoutine;
        fadeRoutine = null;

        if (textRoutine != null)
        {
            yield return textRoutine;
            textRoutine = null;
        }

        if (holdAfterTextDuration > 0f) yield return new WaitForSecondsRealtime(holdAfterTextDuration);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (pauseTimeOnGameOver) Time.timeScale = 0f;

        sequenceRoutine = null;
        OnGameOver?.Invoke();
        onGameOverTriggered?.Invoke();
    }

    private IEnumerator FadeToBlackRoutine()
    {
        SetBlackHoldAlpha(0f, enable: true);
        float elapsed = 0f;

        while (fadeToBlackDuration > 0f && elapsed < fadeToBlackDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetBlackHoldAlpha(Mathf.Clamp01(elapsed / fadeToBlackDuration), enable: true);
            yield return null;
        }

        SetBlackHoldAlpha(1f, enable: true);
    }

    private IEnumerator PlayDeathTextAfterDelay()
    {
        if (textStartDelay > 0f) yield return new WaitForSecondsRealtime(textStartDelay);

        GameObject textObj = GetTransitionObject();
        if (textObj == null || transitionText == null) yield break;

        for (int i = 0; i < deathEntries.Count; i++)
        {
            DeathTextEntry entry = deathEntries[i];
            if (!textObj.activeSelf) textObj.SetActive(true);

            if (transitionAnimator != null)
            {
                transitionAnimator.SetBool(offBoolName, false);
                transitionAnimator.ResetTrigger(onTriggerName);
                transitionAnimator.ResetTrigger(nextTriggerName);
                transitionAnimator.SetTrigger(i > 0 ? nextTriggerName : onTriggerName);
                transitionAnimator.Play(entryStateName, 0, 0f);
                transitionAnimator.Update(0f);
            }

            if (entry.useTypewriter) yield return StartCoroutine(TypeText(entry.message, entry.charactersPerSecondOverride));
            else
            {
                transitionText.maxVisibleCharacters = int.MaxValue;
                transitionText.text = entry.message;
            }

            float wait = entry.stayDuration > 0f ? entry.stayDuration : stayDuration;
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);

            if (transitionAnimator != null)
            {
                transitionAnimator.SetBool(offBoolName, true);
                transitionAnimator.Play(fadeOutStateName, 0, 0f);
                transitionAnimator.Update(0f);
                float fadeLen = GetClipLength(transitionAnimator, fadeOutStateName);
                if (fadeLen > 0f) yield return new WaitForSecondsRealtime(fadeLen);
                transitionAnimator.SetBool(offBoolName, false);
            }
        }

        if (disableTextAfterSequence) textObj.SetActive(false);
    }

    private IEnumerator TypeText(string message, float rateOverride)
    {
        transitionText.text = message;
        transitionText.ForceMeshUpdate();
        int total = transitionText.textInfo.characterCount;
        float rate = rateOverride > 0f ? rateOverride : defaultCharactersPerSecond;

        if (total <= 0 || rate <= 0f)
        {
            transitionText.maxVisibleCharacters = int.MaxValue;
            yield break;
        }

        transitionText.maxVisibleCharacters = 0;
        float timer = 0f;
        int shown = 0;

        while (shown < total)
        {
            timer += Time.unscaledDeltaTime * rate;
            int target = Mathf.Clamp(Mathf.FloorToInt(timer), 0, total);
            if (target != shown)
            {
                shown = target;
                transitionText.maxVisibleCharacters = shown;
            }
            yield return null;
        }

        transitionText.maxVisibleCharacters = int.MaxValue;
    }
    // --

    // (Handles coroutine cleanup, scene UI discovery, BlackHold alpha, and clip lookup)
    private void StopActiveRoutines(bool stopEntrance = true)
    {
        if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }
        if (textRoutine != null) { StopCoroutine(textRoutine); textRoutine = null; }
        if (sequenceRoutine != null) { StopCoroutine(sequenceRoutine); sequenceRoutine = null; }
        if (stopEntrance && entranceRoutine != null) { StopCoroutine(entranceRoutine); entranceRoutine = null; }
    }

    private void ResolveReferences()
    {
        if (blackHoldGraphic == null)
        {
            Transform match = FindSceneTransform(blackHoldObjectName);
            if (match != null) blackHoldGraphic = match.GetComponent<Graphic>();
        }

        if (gameOverPanel == null && gameOverPanelNames != null)
        {
            foreach (string candidate in gameOverPanelNames)
            {
                Transform match = FindSceneTransform(candidate);
                if (match != null) { gameOverPanel = match.gameObject; break; }
            }
        }

        if (transitionText == null || transitionAnimator == null)
        {
            Transform match = FindSceneTransform(textTransitionObjectName);
            if (match != null)
            {
                if (transitionText == null) transitionText = match.GetComponent<TMP_Text>();
                if (transitionAnimator == null) transitionAnimator = match.GetComponent<Animator>();
            }
        }
    }

    private static Transform FindSceneTransform(string targetName)
    {
        if (string.IsNullOrEmpty(targetName)) return null;
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t != null && t.gameObject.scene.name != null && t.name == targetName) return t;
        }
        return null;
    }

    private GameObject GetTransitionObject() => transitionAnimator != null ? transitionAnimator.gameObject : transitionText != null ? transitionText.gameObject : null;

    private void SetBlackHoldAlpha(float alpha, bool enable)
    {
        if (blackHoldGraphic == null) return;
        blackHoldGraphic.enabled = enable;
        blackHoldGraphic.raycastTarget = enable;
        Color c = blackHoldGraphic.color;
        c.r = 0f; c.g = 0f; c.b = 0f;
        c.a = Mathf.Clamp01(alpha);
        blackHoldGraphic.color = c;
    }

    private static float GetClipLength(Animator animator, string stateName)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 0f;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name == stateName) return clip.length / Mathf.Max(0.01f, animator.speed);
        }
        return 0f;
    }
    // --
}