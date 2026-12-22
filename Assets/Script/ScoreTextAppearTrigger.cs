using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class ScoreTextAppearTrigger : MonoBehaviour
{
    [Serializable]
    public struct TextEntry
    {
        [TextArea(2, 5)]
        public string message;
        public bool useTypewriter;
        [Tooltip("0 = use Default Characters Per Second")]
        public float charactersPerSecondOverride;
        [Tooltip("How long this line stays (and acts as the interval before the next line). 0 = use Stay Duration")]
        public float stayDuration;
    }

    public enum TriggerMode
    {
        ExactScore,
        AtOrAboveScore
    }

    [Header("Score Trigger Settings")]
    [Min(1)][SerializeField] private int targetScore = 100;
    [SerializeField] private TriggerMode triggerMode = TriggerMode.AtOrAboveScore;
    [SerializeField] private bool triggerOnlyOnce = true;

    [Header("Auto-Found UI (Optional Override)")]
    [SerializeField] private string targetObjectName = "TextTransition";
    [SerializeField] private bool disableTargetOnStart = true;
    [SerializeField] private TMP_Text targetText;
    [SerializeField] private Animator textAnimator;

    [Header("Text Queue & Timing")]
    [SerializeField]
    private List<TextEntry> entries = new List<TextEntry>
    {
        new TextEntry { message = "Enter your text here...", useTypewriter = false }
    };
    [SerializeField] private float defaultCharactersPerSecond = 10f;
    [SerializeField] private bool useSecondsPerCharacter = false;
    [Tooltip("Fallback stay/interval duration if an entry's Stay Duration is 0")]
    [SerializeField] private float stayDuration = 2.5f;
    [SerializeField] private bool disableTargetOnComplete = true;

    [Header("Animator States & Parameters")]
    [SerializeField] private string entryStateName = "TransitionAnim";
    [SerializeField] private string fadeOutStateName = "FadeOutText";
    [SerializeField] private string offBoolName = "Off";
    [SerializeField] private string onTriggerName = "On";
    [SerializeField] private string nextTriggerName = "Next";

    [Header("Events")]
    [SerializeField] private UnityEvent onSequenceComplete;

    private bool _hasTriggered;
    private bool _isSubscribed;
    private Coroutine _activeRoutine;

    public bool IsPlaying => _activeRoutine != null;

    private void Awake()
    {
        ResolveTargetReferences();

        if (disableTargetOnStart)
        {
            GameObject targetObj = GetTargetGameObject();
            if (targetObj != null && targetObj.activeSelf)
            {
                targetObj.SetActive(false);
            }
        }
    }

    private void OnEnable()
    {
        TrySubscribeToScore();
        EvaluateScore(Score.Instance != null ? Score.Instance.CurrentScore : 0);
    }

    private void Start()
    {
        if (!_isSubscribed)
        {
            TrySubscribeToScore();
        }
        EvaluateScore(Score.Instance != null ? Score.Instance.CurrentScore : 0);
    }

    private void OnDisable()
    {
        UnsubscribeFromScore();

        if (_activeRoutine != null)
        {
            StopCoroutine(_activeRoutine);
            _activeRoutine = null;
        }
    }

    private void TrySubscribeToScore()
    {
        if (Score.Instance == null)
            return;

        Score.Instance.OnScoreChanged -= HandleScoreChanged;
        Score.Instance.OnScoreChanged += HandleScoreChanged;
        _isSubscribed = true;
    }

    private void UnsubscribeFromScore()
    {
        if (Score.Instance != null)
        {
            Score.Instance.OnScoreChanged -= HandleScoreChanged;
        }
        _isSubscribed = false;
    }

    private void HandleScoreChanged(int currentScore)
    {
        EvaluateScore(currentScore);
    }

    private void EvaluateScore(int currentScore)
    {
        if (triggerOnlyOnce && _hasTriggered)
            return;

        bool conditionMet = triggerMode == TriggerMode.ExactScore
            ? currentScore == targetScore
            : currentScore >= targetScore;

        if (conditionMet)
        {
            TriggerText();
        }
    }

    public void TriggerText()
    {
        if (triggerOnlyOnce && _hasTriggered)
            return;

        ResolveTargetReferences();

        if (targetText == null || textAnimator == null)
        {
            Debug.LogWarning($"{nameof(ScoreTextAppearTrigger)} on '{name}' could not find '{targetObjectName}' with TMP_Text and Animator.", this);
            return;
        }

        if (entries == null || entries.Count == 0)
        {
            Debug.LogWarning($"{nameof(ScoreTextAppearTrigger)} on '{name}' has no entries configured.", this);
            return;
        }

        _hasTriggered = true;

        if (_activeRoutine != null)
        {
            StopCoroutine(_activeRoutine);
        }

        _activeRoutine = StartCoroutine(PlayTextSequence());
    }

    private GameObject GetTargetGameObject()
    {
        if (textAnimator != null)
            return textAnimator.gameObject;
        if (targetText != null)
            return targetText.gameObject;
        return null;
    }

    private void ResolveTargetReferences()
    {
        if (targetText != null && textAnimator != null)
            return;

        GameObject foundObject = null;

        Transform childMatch = transform.Find(targetObjectName);
        if (childMatch != null)
        {
            foundObject = childMatch.gameObject;
        }

        if (foundObject == null)
        {
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Transform t in allTransforms)
            {
                if (t.name == targetObjectName)
                {
                    foundObject = t.gameObject;
                    break;
                }
            }
        }

        if (foundObject == null)
            return;

        if (targetText == null)
            targetText = foundObject.GetComponent<TMP_Text>();

        if (textAnimator == null)
            textAnimator = foundObject.GetComponent<Animator>();
    }

    private IEnumerator PlayTextSequence()
    {
        GameObject targetObj = GetTargetGameObject();

        for (int i = 0; i < entries.Count; i++)
        {
            TextEntry entry = entries[i];

            if (targetObj != null && !targetObj.activeSelf)
            {
                targetObj.SetActive(true);
            }

            SetBoolSafe(textAnimator, offBoolName, false);
            ResetTriggerSafe(textAnimator, nextTriggerName);
            ResetTriggerSafe(textAnimator, onTriggerName);

            if (i > 0)
            {
                TriggerSafe(textAnimator, nextTriggerName);
            }
            else
            {
                TriggerSafe(textAnimator, onTriggerName);
            }

            textAnimator.Play(entryStateName, 0, 0f);
            textAnimator.Update(0f);

            if (entry.useTypewriter)
            {
                yield return StartCoroutine(TypeText(entry.message, entry.charactersPerSecondOverride));
            }
            else
            {
                targetText.maxVisibleCharacters = int.MaxValue;
                targetText.text = entry.message;
            }

            float waitDuration = entry.stayDuration > 0f ? entry.stayDuration : stayDuration;
            if (waitDuration > 0f)
            {
                yield return new WaitForSeconds(waitDuration);
            }

            SetBoolSafe(textAnimator, offBoolName, true);
            float fadeLength = GetClipLength(textAnimator, fadeOutStateName);

            if (!string.IsNullOrEmpty(fadeOutStateName) && HasState(textAnimator, fadeOutStateName))
            {
                textAnimator.Play(fadeOutStateName, 0, 0f);
                textAnimator.Update(0f);
            }

            if (fadeLength > 0f)
            {
                yield return new WaitForSeconds(fadeLength);
            }

            SetBoolSafe(textAnimator, offBoolName, false);
        }

        targetText.maxVisibleCharacters = int.MaxValue;
        ResetTriggerSafe(textAnimator, nextTriggerName);
        ResetTriggerSafe(textAnimator, onTriggerName);

        if (disableTargetOnComplete && targetObj != null && targetObj.activeSelf)
        {
            targetObj.SetActive(false);
        }

        _activeRoutine = null;
        onSequenceComplete?.Invoke();
    }

    private IEnumerator TypeText(string fullText, float overrideValue)
    {
        targetText.text = fullText;
        targetText.ForceMeshUpdate();

        int totalCharacters = targetText.textInfo.characterCount;
        if (totalCharacters <= 0)
        {
            targetText.maxVisibleCharacters = int.MaxValue;
            yield break;
        }

        float rate = overrideValue > 0f ? overrideValue : defaultCharactersPerSecond;
        if (rate <= 0f)
        {
            targetText.maxVisibleCharacters = int.MaxValue;
            yield break;
        }

        targetText.maxVisibleCharacters = 0;

        if (useSecondsPerCharacter)
        {
            for (int i = 1; i <= totalCharacters; i++)
            {
                targetText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(rate);
            }
        }
        else
        {
            float timer = 0f;
            int visible = 0;

            while (visible < totalCharacters)
            {
                timer += Time.deltaTime * rate;
                int targetVisible = Mathf.Clamp(Mathf.FloorToInt(timer), 0, totalCharacters);

                if (targetVisible != visible)
                {
                    visible = targetVisible;
                    targetText.maxVisibleCharacters = visible;
                }

                yield return null;
            }
        }

        targetText.maxVisibleCharacters = int.MaxValue;
    }

    private static bool HasState(Animator animator, string stateName)
    {
        if (animator == null || string.IsNullOrEmpty(stateName))
            return false;

        int hash = Animator.StringToHash(stateName);
        return animator.HasState(0, hash);
    }

    private static float GetClipLength(Animator animator, string stateName)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return 0f;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name == stateName)
            {
                return clip.length / Mathf.Max(0.01f, animator.speed);
            }
        }

        return 0f;
    }

    private static void SetBoolSafe(Animator animator, string paramName, bool value)
    {
        if (animator == null || string.IsNullOrEmpty(paramName))
            return;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == paramName && param.type == AnimatorControllerParameterType.Bool)
            {
                animator.SetBool(paramName, value);
                return;
            }
        }
    }

    private static void TriggerSafe(Animator animator, string paramName)
    {
        if (animator == null || string.IsNullOrEmpty(paramName))
            return;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == paramName && param.type == AnimatorControllerParameterType.Trigger)
            {
                animator.ResetTrigger(paramName);
                animator.SetTrigger(paramName);
                return;
            }
        }
    }

    private static void ResetTriggerSafe(Animator animator, string paramName)
    {
        if (animator == null || string.IsNullOrEmpty(paramName))
            return;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == paramName && param.type == AnimatorControllerParameterType.Trigger)
            {
                animator.ResetTrigger(paramName);
                return;
            }
        }
    }
}