using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class MenuButtonEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("Text Materials")]
    public Material normalMaterial;
    public Material hoverMaterial;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip hoverSound;
    public AudioClip clickSound;

    private Image buttonImage;
    private TextMeshProUGUI buttonText;

    private void Awake()
    {
        buttonImage = GetComponent<Image>();
        buttonText = GetComponentInChildren<TextMeshProUGUI>();
    }

    private void Start()
    {
        SetButtonAlpha(0f);

        if (buttonText != null && normalMaterial != null)
            buttonText.fontSharedMaterial = normalMaterial;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetButtonAlpha(1f);

        if (buttonText != null && hoverMaterial != null)
            buttonText.fontSharedMaterial = hoverMaterial;

        if (audioSource != null && hoverSound != null)
            audioSource.PlayOneShot(hoverSound);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetButtonAlpha(0f);

        if (buttonText != null && normalMaterial != null)
            buttonText.fontSharedMaterial = normalMaterial;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (audioSource != null && clickSound != null)
            audioSource.PlayOneShot(clickSound);
    }

    // Hook these up in Button -> On Click ()
    public void GoToSceneWithTransition(string sceneName)
    {
        if (PersistentSceneTransition.Instance != null)
            PersistentSceneTransition.Instance.TransitionToScene(sceneName);
    }

    public void GoToSceneInstant(string sceneName)
    {
        if (PersistentSceneTransition.Instance != null)
            PersistentSceneTransition.Instance.LoadSceneInstant(sceneName);
    }

    private void SetButtonAlpha(float alpha)
    {
        if (buttonImage != null)
        {
            Color color = buttonImage.color;
            color.a = alpha;
            buttonImage.color = color;
        }
    }
}