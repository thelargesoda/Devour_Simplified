using System.Collections;
using TMPro;
using UnityEngine;

public class TextAppearOnEnable : MonoBehaviour
{
    [SerializeField] private TMP_Text targetText;
    [TextArea(2, 5)][SerializeField] private string message = "";
    [SerializeField] private float charactersPerSecond = 12f;
    [SerializeField] private float stayDuration = 2f;
    [SerializeField] private bool disableSelfOnEnd = false;

    [Header("Typing SFX")]
    [SerializeField] private AudioClip typingClip;
    [SerializeField][Range(0f, 1f)] private float typingVolume = 0.6f;
    [SerializeField][Range(0f, 0.3f)] private float pitchJitter = 0.08f;
    [SerializeField] private float minSoundInterval = 0.045f;
    [SerializeField] private bool skipWhitespaceSound = true;

    private Coroutine routine;
    private AudioSource fallbackSource;

    // (Grabs TMP_Text and prepares a fallback AudioSource if not using SoundManager)
    private void Awake()
    {
        if (targetText == null) targetText = GetComponent<TMP_Text>();
        fallbackSource = GetComponent<AudioSource>();
    }
    // --

    // (Starts the typing animation whenever this object is activated)
    private void OnEnable()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(TypeRoutine());
    }
    // --

    // (Stops typing if disabled mid-run)
    private void OnDisable()
    {
        if (routine == null) return;
        StopCoroutine(routine);
        routine = null;
    }
    // --

    // (Types text character by character with per-key SFX, waits, then optionally disables)
    private IEnumerator TypeRoutine()
    {
        if (targetText == null) yield break;

        targetText.text = message;
        targetText.ForceMeshUpdate();
        int total = targetText.textInfo.characterCount;
        targetText.maxVisibleCharacters = 0;

        if (charactersPerSecond > 0f)
        {
            float timer = 0f;
            float soundCooldown = 0f;
            int shown = 0;

            while (shown < total)
            {
                float dt = Time.unscaledDeltaTime;
                timer += dt * charactersPerSecond;
                soundCooldown -= dt;

                int next = Mathf.Clamp(Mathf.FloorToInt(timer), 0, total);
                if (next != shown)
                {
                    for (int i = shown; i < next; i++)
                    {
                        char c = i < message.Length ? message[i] : '\0';
                        if (skipWhitespaceSound && char.IsWhiteSpace(c)) continue;
                        if (soundCooldown <= 0f)
                        {
                            PlayTypingSound();
                            soundCooldown = minSoundInterval;
                        }
                    }

                    shown = next;
                    targetText.maxVisibleCharacters = shown;
                }
                yield return null;
            }
        }

        targetText.maxVisibleCharacters = int.MaxValue;

        if (stayDuration > 0f) yield return new WaitForSecondsRealtime(stayDuration);

        routine = null;
        if (disableSelfOnEnd) gameObject.SetActive(false);
    }
    // --

    // (Plays one typing clip via SoundManager or a local AudioSource fallback)
    private void PlayTypingSound()
    {
        if (typingClip == null) return;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySFX(typingClip, volumeScale: typingVolume, pitchJitter: pitchJitter);
            return;
        }

        if (fallbackSource == null)
        {
            fallbackSource = gameObject.AddComponent<AudioSource>();
            fallbackSource.playOnAwake = false;
        }

        fallbackSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        fallbackSource.PlayOneShot(typingClip, typingVolume);
    }
    // --
}