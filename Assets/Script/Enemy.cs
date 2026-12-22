using System;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    [Header("Stats")]
    [Min(1)][SerializeField] private int maxHealth = 100;
    [SerializeField] private int currentHealth = 100;
    [SerializeField] private int attackDamage = 20;
    [Min(0)][SerializeField] private int scoreOnDied = 1;

    [Header("Stun State")]
    [Tooltip("When enabled, reaching 0 HP puts the enemy into Stunned until a finisher is executed.")]
    [SerializeField] private bool canBeStunned = true;

    [Header("Speeds")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float plungeSpeed = 14f;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public int AttackDamage => attackDamage;
    public int ScoreOnDied => scoreOnDied;
    public bool CanBeStunned => canBeStunned;
    public bool IsStunned { get; private set; }
    public float MoveSpeed => moveSpeed;
    public float PlungeSpeed => plungeSpeed;
    public bool IsDead => currentHealth <= 0 && !IsStunned;
    public bool IsAtZeroHealth => currentHealth <= 0;

    public event Action<int, int> OnHealthChanged;
    public event Action OnStunned;
    public event Action OnDied;
    public event Action<Enemy> OnDiedWithInfo;

    private bool deathEventFired;

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        scoreOnDied = Mathf.Max(0, scoreOnDied);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        plungeSpeed = Mathf.Max(0f, plungeSpeed);
    }

    private void Awake()
    {
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        if (currentHealth <= 0 && canBeStunned)
        {
            IsStunned = true;
        }
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || deathEventFired || IsStunned) return;
        if (currentHealth <= 0 && !canBeStunned) return;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            if (canBeStunned)
            {
                EnterStunned();
            }
            else
            {
                FireDeathEvents();
            }
        }
    }

    public void EnterStunned()
    {
        if (!canBeStunned || deathEventFired || IsStunned) return;

        currentHealth = 0;
        IsStunned = true;
        OnStunned?.Invoke();
    }

    public void CompleteFinisher()
    {
        if (deathEventFired) return;
        IsStunned = false;
        FireDeathEvents();
    }

    private void FireDeathEvents()
    {
        if (deathEventFired) return;
        deathEventFired = true;
        IsStunned = false;
        OnDied?.Invoke();
        OnDiedWithInfo?.Invoke(this);
    }

    public void ResetStats()
    {
        deathEventFired = false;
        IsStunned = false;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }
}