using UnityEngine;

public class TriggerSceneTransition : MonoBehaviour
{
    [SerializeField] private string targetSceneName;
    [SerializeField] private bool lockPlayerDuringTransition = true;

    private bool triggered;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (triggered) return;

        if (collision.CompareTag("Player"))
        {
            triggered = true;

            if (lockPlayerDuringTransition)
            {
                Rigidbody2D rb = collision.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.simulated = false;
                }
            }

            if (SceneTransitionManager.Instance != null)
            {
                SceneTransitionManager.Instance.TransitionToScene(targetSceneName);
            }
            else
            {
                Debug.LogWarning("SceneTransitionManager not found in scene.");
            }
        }
    }
}