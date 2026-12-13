using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine; // Use "using Cinemachine;" if using Cinemachine 2.x

public class PersistentCmCam : MonoBehaviour
{
    public static PersistentCmCam Instance { get; private set; }

    [Header("Target Follow")]
    public Transform customFollowTarget;
    public string targetObjectName = "CameraIndicator";

    [Header("Camera Bounds (Confiner 2D)")]
    public string boundObjectName = "CameraBound";
    [Tooltip("If true, invalidates the Confiner 2D cache after updating BoundingShape2D.")]
    public bool invalidateConfinerCache = true;

    [Header("Duplicate Cleanup")]
    [Tooltip("If true, destroys other Cinemachine cameras in newly loaded scenes.")]
    public bool destroyOtherCinemachineCameras = true;
    [Tooltip("If true, also destroys scene Camera objects other than Main Camera when using a persistent camera setup.")]
    public bool destroyExtraSceneCameras = false;

    private CinemachineCamera cmCam; // Use CinemachineVirtualCamera if using Cinemachine 2.x
    private CinemachineConfiner2D confiner2D;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);

        cmCam = GetComponent<CinemachineCamera>();
        confiner2D = GetComponent<CinemachineConfiner2D>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (destroyOtherCinemachineCameras)
            CleanupOtherCinemachineCameras();

        if (destroyExtraSceneCameras)
            CleanupExtraSceneCameras();

        AssignFollowTarget();
        AssignCameraBound();
    }

    private void CleanupOtherCinemachineCameras()
    {
        // Use FindObjectsByType<CinemachineVirtualCamera>(FindObjectsSortMode.None) for Cinemachine 2.x
        CinemachineCamera[] allCmCams = FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None);

        foreach (CinemachineCamera cam in allCmCams)
        {
            if (cam == null) continue;
            if (cam.gameObject == gameObject) continue;

            Destroy(cam.gameObject);
        }
    }

    private void CleanupExtraSceneCameras()
    {
        Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);

        foreach (Camera cam in allCameras)
        {
            if (cam == null) continue;
            if (cam.gameObject == gameObject) continue;
            if (cam.CompareTag("MainCamera")) continue;

            Destroy(cam.gameObject);
        }
    }

    private void AssignFollowTarget()
    {
        if (cmCam == null)
            cmCam = GetComponent<CinemachineCamera>();

        if (cmCam == null) return;

        if (customFollowTarget != null)
        {
            cmCam.Follow = customFollowTarget;
            return;
        }

        GameObject targetObj = GameObject.Find(targetObjectName);
        if (targetObj != null)
        {
            cmCam.Follow = targetObj.transform;
        }
    }

    private void AssignCameraBound()
    {
        if (string.IsNullOrEmpty(boundObjectName)) return;

        if (confiner2D == null)
            confiner2D = GetComponent<CinemachineConfiner2D>();

        if (confiner2D == null) return;

        GameObject boundObj = GameObject.Find(boundObjectName);
        if (boundObj == null) return;

        Collider2D boundCollider = boundObj.GetComponent<Collider2D>();
        if (boundCollider == null)
            boundCollider = boundObj.GetComponentInChildren<Collider2D>();

        if (boundCollider != null)
        {
            confiner2D.BoundingShape2D = boundCollider;

            if (invalidateConfinerCache)
                confiner2D.InvalidateBoundingShapeCache();
        }
    }
}