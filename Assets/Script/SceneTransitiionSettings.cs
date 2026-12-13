using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

public class PersistentSceneTransition : MonoBehaviour
{
    public static PersistentSceneTransition Instance { get; private set; }

    [Header("Mid-Transition Black Hold")]
    [Tooltip("Optional solid-black Image/RawImage placed on top during the hold. If empty, uses the active transition RawImage.")]
    public Graphic blackHoldGraphic;
    [Tooltip("Seconds to hold a solid black screen after the In video finishes and before loading the scene.")]
    public float midBlackHoldDuration = 0.5f;
    [Tooltip("Optional seconds to hold black on the new scene before the Out video starts.")]
    public float outBlackHoldDuration = 0f;

    [Header("In Transition (Before Leaving Scene)")]
    public VideoPlayer inVideoPlayer;
    public RawImage inRawImage;
    public VideoClip inVideoClip;
    [Tooltip("If > 0, waits this many seconds after starting the clip; if 0, waits until the clip finishes.")]
    public float inDuration = 0f;

    [Header("Out Transition (When Entering Allowed Scenes)")]
    public VideoPlayer outVideoPlayer;
    public RawImage outRawImage;
    public VideoClip outVideoClip;
    public bool playOutTransitionOnSceneLoad = true;
    [Tooltip("Only scenes listed here will play the out transition (e.g., MainMenu and your Play destination scene).")]
    public List<string> outTransitionScenes = new List<string> { "MainMenu" };
    [Tooltip("If checked, each allowed scene plays the out transition only once.")]
    public bool playOnlyOncePerScene = true;
    [Tooltip("If > 0, waits this many seconds after starting the out clip; if 0, waits until the out clip finishes.")]
    public float outDuration = 0f;
    [Tooltip("Optional smooth alpha fade-out after the reverse video finishes (set to 0 for instant hide on completion).")]
    public float postFadeOutDuration = 0f;

    [Header("Timing")]
    public float safetyTimeout = 10f;

    private bool isTransitioning = false;
    private bool skipNextSceneOutTransition = false;
    private bool inClipFinished = false;
    private bool outClipFinished = false;
    private readonly HashSet<string> playedOutScenes = new HashSet<string>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);

        if (inVideoPlayer != null)
        {
            if (inVideoClip == null)
                inVideoClip = inVideoPlayer.clip;
            inVideoPlayer.enabled = true;
            inVideoPlayer.playOnAwake = false;
            inVideoPlayer.isLooping = false;
            inVideoPlayer.playbackSpeed = 1f;
            inVideoPlayer.Stop();
            inVideoPlayer.loopPointReached += OnInVideoFinished;
        }

        if (outVideoPlayer != null)
        {
            if (outVideoClip == null)
                outVideoClip = outVideoPlayer.clip;
            outVideoPlayer.enabled = true;
            outVideoPlayer.playOnAwake = false;
            outVideoPlayer.isLooping = false;
            outVideoPlayer.playbackSpeed = 1f;
            outVideoPlayer.Stop();
            outVideoPlayer.loopPointReached += OnOutVideoFinished;
        }

        SetOverlay(inRawImage, false, 0f);
        SetOverlay(outRawImage, false, 0f);
        SetBlackHold(false);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (inVideoPlayer != null)
            inVideoPlayer.loopPointReached -= OnInVideoFinished;

        if (outVideoPlayer != null)
            outVideoPlayer.loopPointReached -= OnOutVideoFinished;

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnInVideoFinished(VideoPlayer vp)
    {
        inClipFinished = true;
    }

    private void OnOutVideoFinished(VideoPlayer vp)
    {
        outClipFinished = true;
    }

    public void TransitionToScene(string sceneName)
    {
        if (isTransitioning) return;
        skipNextSceneOutTransition = false;
        StartCoroutine(PlayInAndLoadSceneRoutine(sceneName));
    }

    public void LoadSceneInstant(string sceneName)
    {
        if (isTransitioning) return;
        isTransitioning = true;
        skipNextSceneOutTransition = true;
        SetOverlay(inRawImage, false, 0f);
        SetOverlay(outRawImage, false, 0f);
        SetBlackHold(false);
        SceneManager.LoadScene(sceneName);
    }

    private IEnumerator PlayInAndLoadSceneRoutine(string sceneName)
    {
        isTransitioning = true;
        inClipFinished = false;

        SetOverlay(outRawImage, false, 0f);
        SetOverlay(inRawImage, false, 0f);
        SetBlackHold(false);

        if (inVideoPlayer != null)
        {
            inVideoPlayer.enabled = true;
            inVideoPlayer.playOnAwake = false;
            inVideoPlayer.isLooping = false;
            inVideoPlayer.playbackSpeed = 1f;
            if (inVideoClip != null)
                inVideoPlayer.clip = inVideoClip;

            inVideoPlayer.Stop();
            if (inVideoPlayer.clip != null)
            {
                inVideoPlayer.Prepare();

                float prepTimer = 0f;
                while (!inVideoPlayer.isPrepared && prepTimer < safetyTimeout)
                {
                    prepTimer += Time.unscaledDeltaTime;
                    yield return null;
                }

                SetOverlay(inRawImage, true, 1f);
                inVideoPlayer.Play();
                yield return null;

                if (inDuration > 0f)
                {
                    yield return new WaitForSecondsRealtime(inDuration);
                }
                else
                {
                    float playTimer = 0f;
                    while (!inClipFinished && playTimer < safetyTimeout)
                    {
                        playTimer += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }
            else if (inDuration > 0f)
            {
                SetOverlay(inRawImage, true, 1f);
                yield return new WaitForSecondsRealtime(inDuration);
            }
        }
        else if (inDuration > 0f)
        {
            SetOverlay(inRawImage, true, 1f);
            yield return new WaitForSecondsRealtime(inDuration);
        }

        // Hold a solid black screen in the middle before loading the next scene
        if (midBlackHoldDuration > 0f)
        {
            SetBlackHold(true);
            yield return new WaitForSecondsRealtime(midBlackHoldDuration);
        }

        SceneManager.LoadScene(sceneName);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (inVideoPlayer != null)
            inVideoPlayer.Stop();
        SetOverlay(inRawImage, false, 0f);

        if (skipNextSceneOutTransition)
        {
            skipNextSceneOutTransition = false;
            SetOverlay(outRawImage, false, 0f);
            SetBlackHold(false);
            isTransitioning = false;
            return;
        }

        bool sceneAllowed = outTransitionScenes.Contains(scene.name);
        bool alreadyPlayed = playOnlyOncePerScene && playedOutScenes.Contains(scene.name);

        if (playOutTransitionOnSceneLoad && sceneAllowed && !alreadyPlayed)
        {
            playedOutScenes.Add(scene.name);
            StartCoroutine(PlayOutTransitionRoutine());
        }
        else
        {
            SetOverlay(outRawImage, false, 0f);
            SetBlackHold(false);
            isTransitioning = false;
        }
    }

    private IEnumerator PlayOutTransitionRoutine()
    {
        isTransitioning = true;
        outClipFinished = false;

        if (outBlackHoldDuration > 0f)
        {
            SetBlackHold(true);
            yield return new WaitForSecondsRealtime(outBlackHoldDuration);
        }

        if (outVideoPlayer != null)
        {
            outVideoPlayer.enabled = true;
            outVideoPlayer.playOnAwake = false;
            outVideoPlayer.isLooping = false;
            outVideoPlayer.playbackSpeed = 1f;
            if (outVideoClip != null)
                outVideoPlayer.clip = outVideoClip;

            outVideoPlayer.Stop();
            if (outVideoPlayer.clip != null)
            {
                outVideoPlayer.Prepare();

                float prepTimer = 0f;
                while (!outVideoPlayer.isPrepared && prepTimer < safetyTimeout)
                {
                    prepTimer += Time.unscaledDeltaTime;
                    yield return null;
                }

                SetOverlay(outRawImage, true, 1f);
                SetBlackHold(false);
                outVideoPlayer.Play();
                yield return null;

                if (outDuration > 0f)
                {
                    yield return new WaitForSecondsRealtime(outDuration);
                }
                else
                {
                    float playTimer = 0f;
                    while (!outClipFinished && playTimer < safetyTimeout)
                    {
                        playTimer += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }
        }

        SetBlackHold(false);

        if (outRawImage != null && postFadeOutDuration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < postFadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float alpha = Mathf.Clamp01(1f - (elapsed / postFadeOutDuration));
                SetRawImageAlpha(outRawImage, alpha);
                yield return null;
            }
        }

        if (outVideoPlayer != null)
            outVideoPlayer.Stop();

        SetOverlay(outRawImage, false, 0f);
        isTransitioning = false;
    }

    private void SetBlackHold(bool active)
    {
        if (blackHoldGraphic != null)
        {
            blackHoldGraphic.enabled = active;
            blackHoldGraphic.raycastTarget = active;
            Color c = blackHoldGraphic.color;
            c.r = 0f;
            c.g = 0f;
            c.b = 0f;
            c.a = active ? 1f : 0f;
            blackHoldGraphic.color = c;
        }
        else if (inRawImage != null)
        {
            if (active)
            {
                inRawImage.enabled = true;
                inRawImage.raycastTarget = true;
                inRawImage.texture = Texture2D.blackTexture;
                Color c = inRawImage.color;
                c.r = 1f;
                c.g = 1f;
                c.b = 1f;
                c.a = 1f;
                inRawImage.color = c;
            }
            else
            {
                inRawImage.raycastTarget = false;
            }
        }
    }

    private void SetOverlay(RawImage targetImage, bool active, float alpha)
    {
        if (targetImage == null) return;
        SetRawImageAlpha(targetImage, alpha);
        targetImage.raycastTarget = active;
        targetImage.enabled = active;
    }

    private void SetRawImageAlpha(RawImage targetImage, float alpha)
    {
        if (targetImage == null) return;
        Color c = targetImage.color;
        c.a = alpha;
        targetImage.color = c;
    }
}