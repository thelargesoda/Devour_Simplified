using System;
using UnityEngine;

public class Score : MonoBehaviour
{
    public static Score Instance { get; private set; }

    [SerializeField] private int currentScore = 0;

    public int CurrentScore => currentScore;
    public event Action<int> OnScoreChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        foreach (Enemy existingEnemy in FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            RegisterEnemy(existingEnemy);
        }
    }

    public void RegisterEnemy(Enemy enemy)
    {
        if (enemy == null) return;
        enemy.OnDiedWithInfo -= HandleEnemyDied;
        enemy.OnDiedWithInfo += HandleEnemyDied;
    }

    public void UnregisterEnemy(Enemy enemy)
    {
        if (enemy == null) return;
        enemy.OnDiedWithInfo -= HandleEnemyDied;
    }

    private void HandleEnemyDied(Enemy enemy)
    {
        if (enemy == null) return;
        AddScore(enemy.ScoreOnDied);
    }

    public void AddScore(int amount)
    {
        if (amount <= 0) return;
        currentScore += amount;
        OnScoreChanged?.Invoke(currentScore);
    }
}