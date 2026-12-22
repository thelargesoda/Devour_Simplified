using UnityEngine;

[RequireComponent(typeof(Enemy))]
public class EnemyScoreHook : MonoBehaviour
{
    private Enemy enemy;
    private bool isRegistered;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
    }

    private void OnEnable()
    {
        TryRegister();
    }

    private void Start()
    {
        if (!isRegistered)
        {
            TryRegister();
        }
    }

    private void OnDisable()
    {
        if (enemy != null && Score.Instance != null)
        {
            Score.Instance.UnregisterEnemy(enemy);
        }
        isRegistered = false;
    }

    private void TryRegister()
    {
        if (enemy == null || Score.Instance == null) return;
        Score.Instance.RegisterEnemy(enemy);
        isRegistered = true;
    }
}