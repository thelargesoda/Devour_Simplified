using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Character : MonoBehaviour
{
    [Header("Health (HP)")]
    [Min(1)][SerializeField] private int maxHealth = 100;
    [SerializeField] private int currentHealth = 100;

    [Header("SP")]
    [Min(1)][SerializeField] private int maxSP = 100;
    [SerializeField] private int currentSP = 100;

    [Header("UI Bars & Smoothness")]
    [SerializeField] private Image healthFillImage;
    [SerializeField] private Image spFillImage;
    [SerializeField] private TMP_Text healthValueText;
    [SerializeField] private TMP_Text spValueText;
    [SerializeField] private float barSmoothSpeed = 8f;

    [Header("Hit Feedback (Optional)")]
    [SerializeField] private float invulnerabilityDuration = 0.4f;
    [SerializeField] private float knockbackForce = 6f;
    [SerializeField] private float knockbackDuration = 0.18f;
    [SerializeField] private float hitFlashDuration = 0.25f;
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.55f, 0.55f, 1f);
    [Tooltip("Indices of cached SpriteRenderers to skip when flashing red on hit.")]
    [SerializeField] private List<int> excludedSpriteIndices = new List<int>();

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public int CurrentSP => currentSP;
    public int MaxSP => maxSP;
    public bool IsDead => currentHealth <= 0;
    public bool IsKnockedBack => isKnockedBack;

    public event Action<int, int> OnHealthChanged;
    public event Action<int, int> OnSPChanged;
    public event Action OnDied;

    private Rigidbody2D rb;
    private readonly List<SpriteRenderer> spriteRenderers = new List<SpriteRenderer>();
    private readonly List<Color> originalSpriteColors = new List<Color>();

    private float targetHealthFill = 1f;
    private float targetSPFill = 1f;
    private float lastDamageTime = -999f;
    private bool isKnockedBack;
    private Coroutine knockbackRoutine;
    private Coroutine flashRoutine;

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        maxSP = Mathf.Max(1, maxSP);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        currentSP = Mathf.Clamp(currentSP, 0, maxSP);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = GetComponentInParent<Rigidbody2D>();
        }

        CacheSpriteRenderers();

        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        currentSP = Mathf.Clamp(currentSP, 0, maxSP);

        targetHealthFill = (float)currentHealth / maxHealth;
        targetSPFill = (float)currentSP / maxSP;

        if (healthFillImage != null) healthFillImage.fillAmount = targetHealthFill;
        if (spFillImage != null) spFillImage.fillAmount = targetSPFill;

        RefreshStatTexts();
    }

    private void CacheSpriteRenderers()
    {
        spriteRenderers.Clear();
        originalSpriteColors.Clear();

        SpriteRenderer[] found = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in found)
        {
            if (sr == null) continue;
            spriteRenderers.Add(sr);
            originalSpriteColors.Add(sr.color);
        }
    }

    private void OnDisable()
    {
        if (knockbackRoutine != null)
        {
            StopCoroutine(knockbackRoutine);
            knockbackRoutine = null;
        }
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }
        isKnockedBack = false;
        RestoreSpriteColors();
    }

    private void Update()
    {
        if (healthFillImage != null && !Mathf.Approximately(healthFillImage.fillAmount, targetHealthFill))
        {
            healthFillImage.fillAmount = Mathf.MoveTowards(
                healthFillImage.fillAmount,
                targetHealthFill,
                barSmoothSpeed * Time.deltaTime
            );
        }

        if (spFillImage != null && !Mathf.Approximately(spFillImage.fillAmount, targetSPFill))
        {
            spFillImage.fillAmount = Mathf.MoveTowards(
                spFillImage.fillAmount,
                targetSPFill,
                barSmoothSpeed * Time.deltaTime
            );
        }
    }

    public void TakeDamage(int amount)
    {
        TakeDamage(amount, null);
    }

    public void TakeDamage(int amount, Vector2? hitSourcePosition)
    {
        if (IsDead || amount <= 0) return;
        if (Time.time - lastDamageTime < invulnerabilityDuration) return;

        lastDamageTime = Time.time;
        SetHealth(currentHealth - amount);

        ApplyKnockback(hitSourcePosition);
        TriggerHitFlash();
    }

    private void ApplyKnockback(Vector2? hitSourcePosition)
    {
        if (rb == null || knockbackForce <= 0f) return;

        float pushDirX;
        if (hitSourcePosition.HasValue)
        {
            float diff = transform.position.x - hitSourcePosition.Value.x;
            pushDirX = Mathf.Abs(diff) > 0.001f ? Mathf.Sign(diff) : 1f;
        }
        else
        {
            pushDirX = transform.lossyScale.x >= 0f ? -1f : 1f;
        }

        rb.linearVelocity = new Vector2(pushDirX * knockbackForce, rb.linearVelocity.y);

        if (knockbackRoutine != null)
        {
            StopCoroutine(knockbackRoutine);
        }
        knockbackRoutine = StartCoroutine(KnockbackRoutine());
    }

    private IEnumerator KnockbackRoutine()
    {
        isKnockedBack = true;
        yield return new WaitForSeconds(Mathf.Max(0.02f, knockbackDuration));
        isKnockedBack = false;
        knockbackRoutine = null;
    }

    private void TriggerHitFlash()
    {
        if (hitFlashDuration <= 0f || spriteRenderers.Count == 0) return;

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        SetFlashColors();
        yield return new WaitForSeconds(hitFlashDuration);
        RestoreSpriteColors();
        flashRoutine = null;
    }

    private bool IsExcludedIndex(int index)
    {
        return excludedSpriteIndices != null && excludedSpriteIndices.Contains(index);
    }

    private void SetFlashColors()
    {
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] == null || IsExcludedIndex(i)) continue;
            spriteRenderers[i].color = hitFlashColor;
        }
    }

    private void RestoreSpriteColors()
    {
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] == null || IsExcludedIndex(i)) continue;
            if (i < originalSpriteColors.Count)
            {
                spriteRenderers[i].color = originalSpriteColors[i];
            }
        }
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;
        SetHealth(currentHealth + amount);
    }

    public void UseSP(int amount)
    {
        if (amount <= 0) return;
        SetSP(currentSP - amount);
    }

    public void RestoreSP(int amount)
    {
        if (amount <= 0) return;
        SetSP(currentSP + amount);
    }

    public void SetHealth(int newValue)
    {
        currentHealth = Mathf.Clamp(newValue, 0, maxHealth);
        targetHealthFill = (float)currentHealth / maxHealth;
        RefreshStatTexts();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            OnDied?.Invoke();
        }
    }

    public void SetSP(int newValue)
    {
        currentSP = Mathf.Clamp(newValue, 0, maxSP);
        targetSPFill = (float)currentSP / maxSP;
        RefreshStatTexts();
        OnSPChanged?.Invoke(currentSP, maxSP);
    }

    private void RefreshStatTexts()
    {
        if (healthValueText != null)
            healthValueText.text = $"{currentHealth}/{maxHealth}";

        if (spValueText != null)
            spValueText.text = $"{currentSP}/{maxSP}";
    }

    public void ResetForNewRun()
    {
        if (knockbackRoutine != null)
        {
            StopCoroutine(knockbackRoutine);
            knockbackRoutine = null;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        isKnockedBack = false;
        lastDamageTime = -999f;
        RestoreSpriteColors();

        currentHealth = maxHealth;
        currentSP = maxSP;

        targetHealthFill = 1f;
        targetSPFill = 1f;

        if (healthFillImage != null) healthFillImage.fillAmount = 1f;
        if (spFillImage != null) spFillImage.fillAmount = 1f;

        RefreshStatTexts();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnSPChanged?.Invoke(currentSP, maxSP);
    }
}