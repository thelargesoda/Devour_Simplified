using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Background Music")]
    [SerializeField] private AudioClip level1Bgm;
    [SerializeField] private AudioClip level2Bgm;
    [SerializeField] private float bgmFadeDuration = 0.5f;
    [SerializeField][Range(0f, 1f)] private float bgmVolume = 0.6f;

    [Header("SFX")]
    [SerializeField][Range(0f, 1f)] private float sfxVolume = 1f;

    private readonly Dictionary<string, AudioClip> sceneBgmMap = new Dictionary<string, AudioClip>();
    private Coroutine fadeRoutine;
    private AudioSource footstepLoopSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (bgmSource != null)
        {
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.volume = bgmVolume;
        }

        if (sfxSource != null)
        {
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.volume = sfxVolume;

            // Create a dedicated child AudioSource for looping footstep clips so they never overlap
            GameObject stepObj = new GameObject("FootstepLoopSource");
            stepObj.transform.SetParent(transform);
            footstepLoopSource = stepObj.AddComponent<AudioSource>();
            footstepLoopSource.loop = true;
            footstepLoopSource.playOnAwake = false;
            footstepLoopSource.spatialBlend = 0f;
            footstepLoopSource.volume = sfxVolume;
        }

        sceneBgmMap["Level1"] = level1Bgm;
        sceneBgmMap["Level2"] = level2Bgm;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        PlaySceneBgm(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StopFootstepLoop();
        PlaySceneBgm(scene.name);
    }

    public void PlaySceneBgm(string sceneName)
    {
        if (sceneBgmMap.TryGetValue(sceneName, out AudioClip clip) && clip != null)
        {
            PlayBGM(clip);
        }
    }

    public void PlayBGM(AudioClip clip, bool restartIfSame = false)
    {
        if (bgmSource == null || clip == null) return;

        if (!restartIfSame && bgmSource.clip == clip && bgmSource.isPlaying)
        {
            return;
        }

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(CrossfadeBgm(clip));
    }

    public void StopBGM()
    {
        if (bgmSource == null) return;

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        bgmSource.Stop();
        bgmSource.clip = null;
    }

    public void PlaySFX(AudioClip clip, float volumeScale = 1f, float pitchJitter = 0.05f)
    {
        if (sfxSource == null || clip == null) return;

        float originalPitch = sfxSource.pitch;
        sfxSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        sfxSource.PlayOneShot(clip, sfxVolume * volumeScale);
        sfxSource.pitch = originalPitch;
    }

    public void SetFootstepLoop(AudioClip clip, bool shouldPlay, float volumeScale = 0.7f)
    {
        if (footstepLoopSource == null || clip == null) return;

        footstepLoopSource.volume = sfxVolume * volumeScale;

        if (shouldPlay)
        {
            if (footstepLoopSource.clip != clip)
            {
                footstepLoopSource.clip = clip;
            }

            if (!footstepLoopSource.isPlaying)
            {
                footstepLoopSource.Play();
            }
        }
        else if (footstepLoopSource.isPlaying)
        {
            footstepLoopSource.Stop();
        }
    }

    public void StopFootstepLoop()
    {
        if (footstepLoopSource != null && footstepLoopSource.isPlaying)
        {
            footstepLoopSource.Stop();
        }
    }

    public void SetBgmVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        if (bgmSource != null && fadeRoutine == null)
        {
            bgmSource.volume = bgmVolume;
        }
    }

    public void SetSfxVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        if (sfxSource != null)
        {
            sfxSource.volume = sfxVolume;
        }
        if (footstepLoopSource != null)
        {
            footstepLoopSource.volume = sfxVolume;
        }
    }

    private IEnumerator CrossfadeBgm(AudioClip nextClip)
    {
        if (bgmFadeDuration <= 0f || !bgmSource.isPlaying)
        {
            bgmSource.clip = nextClip;
            bgmSource.volume = bgmVolume;
            bgmSource.Play();
            fadeRoutine = null;
            yield break;
        }

        float halfDuration = bgmFadeDuration * 0.5f;
        float elapsed = 0f;
        float startVolume = bgmSource.volume;

        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(startVolume, 0f, elapsed / halfDuration);
            yield return null;
        }

        bgmSource.clip = nextClip;
        bgmSource.Play();

        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(0f, bgmVolume, elapsed / halfDuration);
            yield return null;
        }

        bgmSource.volume = bgmVolume;
        fadeRoutine = null;
    }
}