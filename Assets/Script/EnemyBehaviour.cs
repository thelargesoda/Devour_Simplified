using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyBehaviour : MonoBehaviour
{
    [Header("Movement & Detection")]
    [Tooltip("Used if no Enemy stat component is attached.")]
    [SerializeField] private float moveSpeed = 3.5f;
    [Tooltip("Distance at which the enemy stops running and starts the plunge charge-up.")]
    [SerializeField] private float plungeStartRange = 4.5f;
    [Tooltip("When enabled, the enemy will not detect or aggro onto the Player (useful for tutorials).")]
    [SerializeField] private bool dontDetectPlayer = false;
    [SerializeField] private bool faceRightByDefault = true;
    [Tooltip("Enable this if the character visually faces backward when turning.")]
    [SerializeField] private bool mirrorFacing = false;

    [Header("Collision Pass-Through")]
    [Tooltip("Ignores solid physics push between enemy and Player colliders while keeping Ground collisions.")]
    [SerializeField] private bool passThroughPlayerColliders = true;
    [Tooltip("Ignores solid physics push between enemy colliders sharing the enemy tag.")]
    [SerializeField] private bool passThroughEnemyColliders = true;
    [SerializeField] private string enemyTag = "Enemy";

    [Header("Damage Hit Range")]
    [Tooltip("Optional dedicated collider for plunge damage. If left empty, only non-trigger body bounds are checked while plunging.")]
    [SerializeField] private Collider2D plungeDamageCollider;

    [Header("Plunge Attack (Charge -> Plunge)")]
    [Tooltip("Seconds to stay still and charge right after the Attack trigger fires.")]
    [SerializeField] private float plungeDelay = 3f;
    [Tooltip("Used if no Enemy stat component is attached.")]
    [SerializeField] private float plungeSpeed = 14f;
    [SerializeField] private float plungeDuration = 0.45f;
    [Tooltip("Delay after finishing a plunge before the enemy can attack again.")]
    [SerializeField] private float attackCooldown = 2f;
    [Tooltip("Used if no Enemy stat component is attached.")]
    [SerializeField] private int attackDamage = 20;

    [Header("Magic Knockback & Hit Reaction")]
    [SerializeField] private float knockbackForce = 7f;
    [Tooltip("How long the enemy stops walking/attacking when hit by Magic.")]
    [SerializeField] private float hitStunDuration = 0.35f;
    [Tooltip("How long child sprites stay tinted slight red on hit.")]
    [SerializeField] private float hitFlashDuration = 0.25f;
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.55f, 0.55f, 1f);

    [Header("Death & Fade Out")]
    [Tooltip("Seconds to wait for the Death animation to finish before fading out.")]
    [SerializeField] private float deathAnimWaitDuration = 1.2f;
    [Tooltip("How long child sprites take to fade out slowly before vanishing.")]
    [SerializeField] private float fadeOutDuration = 1.5f;
    [SerializeField] private bool destroyOnVanish = true;
    [Tooltip("Optional sprite indices to skip during fade-out.")]
    [SerializeField] private List<int> excludedFadeSpriteIndices = new List<int>();

    [Header("Audio")]
    [Tooltip("Optional override. If left empty, automatically finds the AudioSource on the object tagged 'SFX'.")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private string sfxTag = "SFX";
    [SerializeField] private AudioClip walkSound;
    [Tooltip("Base seconds between walk/footstep sounds while running on the ground.")]
    [SerializeField] private float walkStepInterval = 0.35f;
    [Tooltip("Adjusts/scales the walk sound interval (e.g. 0.5 = twice as often, 1.5 = slower).")]
    [SerializeField][Min(0.05f)] private float walkSoundInterval = 1f;
    [SerializeField] private AudioClip attackSound;
    [SerializeField] private AudioClip hitSound;
    [SerializeField][Range(0f, 1f)] private float sfxVolume = 1f;

    [Header("Ground Check (Optional)")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.4f, 0.12f);
    [SerializeField] private LayerMask groundLayer;

    [Header("Impact & Fall Lock")]
    [SerializeField] private string impactStateName = "Fall_Impact_Kroco";
    [SerializeField] private string fallingStateName = "Falling_Kroco";

    private int impactStateHash;
    private int fallingStateHash;

    private Enemy enemyStats;
    private Rigidbody2D rb;
    private Animator animator;
    private Collider2D[] colliders;
    private Transform playerTransform;
    private Character playerCharacter;

    private readonly List<SpriteRenderer> childSprites = new List<SpriteRenderer>();
    private readonly List<Color> originalSpriteColors = new List<Color>();
    private readonly List<IgnoredCollisionPair> ignoredCollisions = new List<IgnoredCollisionPair>();

    private struct IgnoredCollisionPair
    {
        public Collider2D SelfCollider;
        public Collider2D OtherCollider;
    }

    private bool isPlayerInTrigger;
    private bool isChargingOrAttacking;
    private bool isPlunging;
    private bool isKnockedBack;
    private bool isDying;
    private bool hasDealtDamageThisAttack;
    private bool isTouchingGroundLayer;
    private int groundLayerIndex;
    private float nextAllowedAttackTime;
    private float nextWalkSoundTime;
    private float nextEnemyPassThroughRefreshTime;
    private Coroutine attackRoutine;
    private Coroutine knockbackRoutine;
    private Coroutine flashRoutine;
    private Coroutine deathRoutine;

    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int OnGroundHash = Animator.StringToHash("OnGround");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int DeadHash = Animator.StringToHash("Dead");

    // (Initializes component references, ground layer mask, animator hashes, sprite cache, and pass-through)
    private void Awake()
    {
        enemyStats = GetComponent<Enemy>();
        if (enemyStats == null)
        {
            enemyStats = GetComponentInParent<Enemy>();
        }

        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        colliders = GetComponentsInChildren<Collider2D>(true);
        ResolveSfxAudioSource();

        groundLayerIndex = LayerMask.NameToLayer("Ground");
        if (groundLayer.value == 0 && groundLayerIndex != -1)
        {
            groundLayer = 1 << groundLayerIndex;
        }

        impactStateHash = !string.IsNullOrEmpty(impactStateName)
            ? Animator.StringToHash(impactStateName)
            : 0;

        fallingStateHash = !string.IsNullOrEmpty(fallingStateName)
            ? Animator.StringToHash(fallingStateName)
            : 0;

        CacheChildSprites();
        ConfigureExistingPassThrough();
    }
    // --

    // (Ignores solid collisions with existing Player and Enemy objects in the scene)
    private void ConfigureExistingPassThrough()
    {
        if (passThroughPlayerColliders)
        {
            ConfigureTagPassThrough("Player", false);
        }

        if (passThroughEnemyColliders && !string.IsNullOrEmpty(enemyTag))
        {
            ConfigureTagPassThrough(enemyTag, true);
        }
    }
    // --

    // (Finds objects by tag and ignores solid collider pairs with this enemy)
    private void ConfigureTagPassThrough(string targetTag, bool skipSelfRoot)
    {
        if (colliders == null || string.IsNullOrEmpty(targetTag)) return;

        GameObject[] targets = GameObject.FindGameObjectsWithTag(targetTag);
        foreach (GameObject targetObj in targets)
        {
            if (targetObj == null) continue;
            if (skipSelfRoot && targetObj.transform.root == transform.root) continue;

            Collider2D[] targetCols = targetObj.GetComponentsInChildren<Collider2D>(true);
            IgnoreColliderPairs(targetCols);
        }
    }
    // --

    // (Ignores solid collision pairs between this enemy and a Player root so they pass through)
    private void ConfigurePlayerPassThrough(Collider2D playerCollider)
    {
        if (!passThroughPlayerColliders || colliders == null || playerCollider == null) return;

        Transform playerRoot = playerCollider.attachedRigidbody != null
            ? playerCollider.attachedRigidbody.transform
            : playerCollider.transform.root;

        Collider2D[] playerCols = playerRoot.GetComponentsInChildren<Collider2D>(true);
        IgnoreColliderPairs(playerCols);
    }
    // --

    // (Applies and records Physics2D.IgnoreCollision for non-trigger collider pairs)
    private void IgnoreColliderPairs(Collider2D[] otherCols)
    {
        if (colliders == null || otherCols == null) return;

        foreach (Collider2D enemyCol in colliders)
        {
            if (enemyCol == null || enemyCol.isTrigger) continue;

            foreach (Collider2D otherCol in otherCols)
            {
                if (otherCol == null || otherCol.isTrigger || otherCol == enemyCol) continue;
                if (otherCol.transform.root == transform.root) continue;

                Physics2D.IgnoreCollision(enemyCol, otherCol, true);
                ignoredCollisions.Add(new IgnoredCollisionPair
                {
                    SelfCollider = enemyCol,
                    OtherCollider = otherCol
                });
            }
        }
    }
    // --

    // (Checks if the animator is currently transitioning into or playing the impact or fall state)
    private bool IsInImpactOrFallState()
    {
        if (animator == null) return false;

        if (animator.IsInTransition(0))
        {
            AnimatorTransitionInfo nextInfo = animator.GetAnimatorTransitionInfo(0);
            if (impactStateHash != 0 && nextInfo.userNameHash == impactStateHash) return true;
        }

        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        if (impactStateHash != 0 && stateInfo.shortNameHash == impactStateHash)
        {
            return stateInfo.loop || stateInfo.normalizedTime < 1f;
        }

        if (fallingStateHash != 0 && stateInfo.shortNameHash == fallingStateHash)
        {
            return true;
        }

        return false;
    }
    // --

    // (Finds and caches the SFX AudioSource from override, tag, or local hierarchy)
    private void ResolveSfxAudioSource()
    {
        if (audioSource != null) return;

        if (!string.IsNullOrEmpty(sfxTag))
        {
            GameObject sfxObj = GameObject.FindWithTag(sfxTag);
            if (sfxObj != null)
            {
                audioSource = sfxObj.GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = sfxObj.GetComponentInChildren<AudioSource>();
                }
                if (audioSource != null) return;
            }
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = GetComponentInChildren<AudioSource>();
        }
    }
    // --

    // (Collects child SpriteRenderers and their original colors for tint and fade effects)
    private void CacheChildSprites()
    {
        childSprites.Clear();
        originalSpriteColors.Clear();

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null) continue;
            childSprites.Add(sr);
            originalSpriteColors.Add(sr.color);
        }
    }
    // --

    // (Subscribes to death events, restores pass-through, and resets combat/visual states when enabled)
    private void OnEnable()
    {
        ResolveSfxAudioSource();
        ConfigureExistingPassThrough();

        if (enemyStats != null)
        {
            enemyStats.OnDied -= HandleEnemyDied;
            enemyStats.OnDied += HandleEnemyDied;
        }

        isPlayerInTrigger = false;
        isChargingOrAttacking = false;
        isPlunging = false;
        isKnockedBack = false;
        isDying = false;
        hasDealtDamageThisAttack = false;
        isTouchingGroundLayer = false;
        nextAllowedAttackTime = 0f;
        nextWalkSoundTime = 0f;
        nextEnemyPassThroughRefreshTime = 0f;
        RestoreSpriteColors();

        if (animator != null)
        {
            animator.ResetTrigger(DeadHash);
        }
    }
    // --

    // (Resolves active stat values with fallback to local serialized defaults)
    private float GetMoveSpeed() => enemyStats != null ? enemyStats.MoveSpeed : moveSpeed;
    private float GetPlungeSpeed() => enemyStats != null ? enemyStats.PlungeSpeed : plungeSpeed;
    private int GetAttackDamage() => enemyStats != null ? enemyStats.AttackDamage : attackDamage;
    private bool IsDeadState() => isDying || (enemyStats != null && enemyStats.IsDead);
    // --

    // (Evaluates grounding, pass-through refresh, detection toggles, impact/air locks, and attacks)
    private void Update()
    {
        if (IsDeadState())
        {
            SetRunning(false);
            return;
        }

        if (passThroughEnemyColliders && Time.time >= nextEnemyPassThroughRefreshTime)
        {
            nextEnemyPassThroughRefreshTime = Time.time + 0.5f;
            ConfigureTagPassThrough(enemyTag, true);
        }

        bool grounded = CheckGrounded();
        if (animator != null)
        {
            animator.SetBool(OnGroundHash, grounded);
        }

        if (dontDetectPlayer)
        {
            SetRunning(false);
            return;
        }

        if (!isPlunging && (!grounded || IsInImpactOrFallState()))
        {
            SetRunning(false);
            return;
        }

        if (isKnockedBack || isChargingOrAttacking || isPlunging)
        {
            SetRunning(false);
            return;
        }

        if (!isPlayerInTrigger || playerTransform == null)
        {
            SetRunning(false);
            return;
        }

        float distanceToPlayer = Vector2.Distance(transform.position, playerTransform.position);
        FaceTarget(playerTransform.position.x);

        if (distanceToPlayer > plungeStartRange)
        {
            SetRunning(true);
            HandleWalkSound(grounded);
        }
        else
        {
            SetRunning(false);

            if (grounded && Time.time >= nextAllowedAttackTime)
            {
                attackRoutine = StartCoroutine(TriggerAndPlungeRoutine());
            }
        }
    }
    // --

    // (Plays footstep audio on a scaled interval while grounded and pursuing)
    private void HandleWalkSound(bool grounded)
    {
        if (!grounded || walkSound == null) return;
        if (Time.time < nextWalkSoundTime) return;

        ResolveSfxAudioSource();
        if (audioSource == null) return;

        float effectiveInterval = Mathf.Max(0.05f, walkStepInterval * walkSoundInterval);
        nextWalkSoundTime = Time.time + effectiveInterval;
        audioSource.PlayOneShot(walkSound, sfxVolume);
    }
    // --

    // (Plays a one-shot SFX clip through the resolved AudioSource)
    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        ResolveSfxAudioSource();
        if (audioSource == null) return;

        audioSource.PlayOneShot(clip, sfxVolume);
    }
    // --

    // (Applies physics movement for grounded pursuit while preserving plunge and knockback velocity)
    private void FixedUpdate()
    {
        if (rb == null) return;

        if (IsDeadState())
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (isPlunging)
        {
            CheckPlungeOverlapDamage();
            return;
        }

        if (isKnockedBack)
        {
            return;
        }

        if (dontDetectPlayer)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        bool grounded = CheckGrounded();
        if (!grounded || IsInImpactOrFallState() || isChargingOrAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (isPlayerInTrigger && playerTransform != null)
        {
            float distanceToPlayer = Vector2.Distance(transform.position, playerTransform.position);
            if (distanceToPlayer > plungeStartRange)
            {
                float dirX = Mathf.Sign(playerTransform.position.x - transform.position.x);
                rb.linearVelocity = new Vector2(dirX * GetMoveSpeed(), rb.linearVelocity.y);
                return;
            }
        }

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }
    // --

    // (Checks dedicated plunge damage range or non-trigger body bounds during a plunge)
    private void CheckPlungeOverlapDamage()
    {
        if (!isPlunging || hasDealtDamageThisAttack) return;

        if (plungeDamageCollider != null)
        {
            if (!plungeDamageCollider.enabled) return;

            Bounds b = plungeDamageCollider.bounds;
            Collider2D[] hits = Physics2D.OverlapBoxAll(b.center, b.size, 0f);
            foreach (Collider2D hit in hits)
            {
                if (hit != null && hit.CompareTag("Player"))
                {
                    ConfigurePlayerPassThrough(hit);
                    TryDealDamage(hit);
                    return;
                }
            }
            return;
        }

        if (colliders == null) return;

        foreach (Collider2D col in colliders)
        {
            if (col == null || !col.enabled || col.isTrigger) continue;

            Bounds b = col.bounds;
            Collider2D[] hits = Physics2D.OverlapBoxAll(b.center, b.size, 0f);
            foreach (Collider2D hit in hits)
            {
                if (hit != null && hit.CompareTag("Player"))
                {
                    ConfigurePlayerPassThrough(hit);
                    TryDealDamage(hit);
                    return;
                }
            }
        }
    }
    // --

    // (Runs the charge delay, directional lunge, cooldown, and state cleanup for a plunge attack)
    private IEnumerator TriggerAndPlungeRoutine()
    {
        if (IsDeadState() || dontDetectPlayer || !CheckGrounded()) yield break;

        isChargingOrAttacking = true;
        isPlunging = false;
        hasDealtDamageThisAttack = false;
        SetRunning(false);
        PlaySound(attackSound);

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        if (playerTransform != null)
        {
            FaceTarget(playerTransform.position.x);
        }

        if (animator != null)
        {
            animator.ResetTrigger(AttackHash);
            animator.SetTrigger(AttackHash);
        }

        float elapsed = 0f;
        while (elapsed < plungeDelay)
        {
            if (IsDeadState() || isKnockedBack || dontDetectPlayer)
            {
                isChargingOrAttacking = false;
                attackRoutine = null;
                yield break;
            }

            if (rb != null)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (IsDeadState() || isKnockedBack || dontDetectPlayer || !CheckGrounded())
        {
            isChargingOrAttacking = false;
            attackRoutine = null;
            yield break;
        }

        Vector2 targetPos = playerTransform != null
            ? (Vector2)playerTransform.position
            : (Vector2)transform.position + (GetCurrentLookDirection() * 3f);

        Vector2 plungeDir = (targetPos - (Vector2)transform.position).normalized;
        if (plungeDir.sqrMagnitude < 0.001f)
        {
            plungeDir = GetCurrentLookDirection();
        }

        FaceTarget(targetPos.x);
        isPlunging = true;

        float plungeTimer = 0f;
        while (plungeTimer < plungeDuration)
        {
            if (IsDeadState() || isKnockedBack)
            {
                isPlunging = false;
                isChargingOrAttacking = false;
                attackRoutine = null;
                yield break;
            }

            if (rb != null)
            {
                rb.linearVelocity = plungeDir * GetPlungeSpeed();
            }
            plungeTimer += Time.deltaTime;
            yield return null;
        }

        isPlunging = false;
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        nextAllowedAttackTime = Time.time + attackCooldown;
        isChargingOrAttacking = false;
        attackRoutine = null;
    }
    // --

    // (Handles trigger entry for Magic hits, pass-through setup, and Player detection when enabled)
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsDeadState()) return;

        if (other.CompareTag("Magic"))
        {
            HandleMagicHit(other);
            return;
        }

        if (passThroughEnemyColliders && !string.IsNullOrEmpty(enemyTag) && other.CompareTag(enemyTag))
        {
            IgnoreColliderPairs(new[] { other });
            return;
        }

        if (!other.CompareTag("Player")) return;

        ConfigurePlayerPassThrough(other);
        if (dontDetectPlayer) return;

        isPlayerInTrigger = true;
        playerTransform = other.transform;
        CachePlayerCharacter(other);
    }
    // --

    // (Applies damage, cancels attacks, triggers knockback, and flashes sprites on Magic hits)
    private void HandleMagicHit(Collider2D magicCollider)
    {
        if (IsDeadState()) return;

        if (enemyStats != null)
        {
            enemyStats.TakeDamage(50);
            if (enemyStats.IsDead)
            {
                return;
            }
        }

        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }

        isChargingOrAttacking = false;
        isPlunging = false;
        SetRunning(false);
        PlaySound(hitSound);

        if (animator != null)
        {
            animator.ResetTrigger(AttackHash);
        }

        float pushDirX = transform.position.x >= magicCollider.transform.position.x ? 1f : -1f;

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(pushDirX * knockbackForce, rb.linearVelocity.y);
        }

        if (knockbackRoutine != null)
        {
            StopCoroutine(knockbackRoutine);
        }
        knockbackRoutine = StartCoroutine(KnockbackStunRoutine());

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(HitFlashRoutine());
    }
    // --

    // (Locks combat, triggers the death animation, disables triggers, and starts fade-out)
    private void HandleEnemyDied()
    {
        if (isDying) return;
        isDying = true;

        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }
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

        isChargingOrAttacking = false;
        isPlunging = false;
        isKnockedBack = false;
        SetRunning(false);
        RestoreSpriteColors();

        if (animator != null)
        {
            animator.ResetTrigger(AttackHash);
            animator.ResetTrigger(DeadHash);
            animator.SetTrigger(DeadHash);
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        if (colliders != null)
        {
            foreach (Collider2D col in colliders)
            {
                if (col != null && col.isTrigger) col.enabled = false;
            }
        }

        deathRoutine = StartCoroutine(DeathAnimAndFadeRoutine());
    }
    // --

    // (Waits for death animation timing, fades eligible sprites, and destroys or disables the enemy)
    private IEnumerator DeathAnimAndFadeRoutine()
    {
        if (deathAnimWaitDuration > 0f)
        {
            yield return new WaitForSeconds(deathAnimWaitDuration);
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, fadeOutDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alphaMultiplier = 1f - Mathf.Clamp01(elapsed / duration);
            SetSpritesAlpha(alphaMultiplier);
            yield return null;
        }

        SetSpritesAlpha(0f);
        deathRoutine = null;

        if (destroyOnVanish)
        {
            Destroy(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }
    // --

    // (Scales alpha across cached child sprites while skipping excluded indices)
    private void SetSpritesAlpha(float alphaMultiplier)
    {
        for (int i = 0; i < childSprites.Count; i++)
        {
            SpriteRenderer sr = childSprites[i];
            if (sr == null) continue;
            if (excludedFadeSpriteIndices != null && excludedFadeSpriteIndices.Contains(i)) continue;

            Color c = sr.color;
            float baseAlpha = i < originalSpriteColors.Count ? originalSpriteColors[i].a : 1f;
            c.a = baseAlpha * alphaMultiplier;
            sr.color = c;
        }
    }
    // --

    // (Temporarily blocks pursuit and attacks during knockback stun)
    private IEnumerator KnockbackStunRoutine()
    {
        isKnockedBack = true;
        yield return new WaitForSeconds(hitStunDuration);
        isKnockedBack = false;
        knockbackRoutine = null;
    }
    // --

    // (Applies and later clears the hit flash tint on child sprites)
    private IEnumerator HitFlashRoutine()
    {
        SetSpriteColors(hitFlashColor);
        yield return new WaitForSeconds(hitFlashDuration);
        RestoreSpriteColors();
        flashRoutine = null;
    }
    // --

    // (Sets or restores colors on all cached child SpriteRenderers)
    private void SetSpriteColors(Color color)
    {
        for (int i = 0; i < childSprites.Count; i++)
        {
            if (childSprites[i] != null)
            {
                childSprites[i].color = color;
            }
        }
    }

    private void RestoreSpriteColors()
    {
        for (int i = 0; i < childSprites.Count; i++)
        {
            if (childSprites[i] != null && i < originalSpriteColors.Count)
            {
                childSprites[i].color = originalSpriteColors[i];
            }
        }
    }
    // --

    // (Maintains pass-through and tracks ongoing Player trigger overlap when detection is enabled)
    private void OnTriggerStay2D(Collider2D other)
    {
        if (IsDeadState()) return;

        if (passThroughEnemyColliders && !string.IsNullOrEmpty(enemyTag) && other.CompareTag(enemyTag))
        {
            IgnoreColliderPairs(new[] { other });
            return;
        }

        if (!other.CompareTag("Player")) return;

        ConfigurePlayerPassThrough(other);
        if (dontDetectPlayer) return;

        isPlayerInTrigger = true;
        if (playerTransform == null) playerTransform = other.transform;
        if (playerCharacter == null) CachePlayerCharacter(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        isPlayerInTrigger = false;
    }
    // --

    // (Checks whether a GameObject belongs to the configured Ground layer)
    private bool IsGroundObject(GameObject obj)
    {
        if (groundLayer.value != 0)
        {
            return (groundLayer.value & (1 << obj.layer)) != 0;
        }
        return groundLayerIndex != -1 && obj.layer == groundLayerIndex;
    }
    // --

    // (Updates ground collision tracking without dealing damage from solid body contact)
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (IsGroundObject(collision.gameObject))
        {
            isTouchingGroundLayer = true;
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (IsGroundObject(collision.gameObject))
        {
            isTouchingGroundLayer = true;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (IsGroundObject(collision.gameObject))
        {
            isTouchingGroundLayer = false;
        }
    }
    // --

    // (Deals plunge attack damage once per attack to a colliding Player)
    private void TryDealDamage(Collider2D hitCollider)
    {
        if (!isPlunging || hasDealtDamageThisAttack) return;
        if (!hitCollider.CompareTag("Player")) return;

        Character targetChar = hitCollider.GetComponentInParent<Character>();
        if (targetChar == null) targetChar = hitCollider.GetComponentInChildren<Character>();
        if (targetChar == null) targetChar = playerCharacter;

        if (targetChar != null)
        {
            hasDealtDamageThisAttack = true;
            targetChar.TakeDamage(GetAttackDamage(), transform.position);
        }
    }
    // --

    // (Caches the Character component from the detected Player collider)
    private void CachePlayerCharacter(Collider2D other)
    {
        playerCharacter = other.GetComponentInParent<Character>();
        if (playerCharacter == null)
        {
            playerCharacter = other.GetComponentInChildren<Character>();
        }
    }
    // --

    // (Updates the Animator IsRunning parameter)
    private void SetRunning(bool running)
    {
        if (animator != null)
        {
            animator.SetBool(IsRunningHash, running);
        }
    }
    // --

    // (Rotates the enemy to face a target X position using facing and mirror settings)
    private void FaceTarget(float targetX)
    {
        float diff = targetX - transform.position.x;
        if (Mathf.Abs(diff) < 0.01f) return;

        bool faceRight = diff > 0f;
        if (!faceRightByDefault) faceRight = !faceRight;
        if (mirrorFacing) faceRight = !faceRight;

        float yRot = faceRight ? 0f : 180f;
        transform.rotation = Quaternion.Euler(0f, yRot, 0f);
    }
    // --

    // (Returns the current horizontal look direction vector)
    private Vector2 GetCurrentLookDirection()
    {
        bool facingRight = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, 0f)) < 90f;
        if (!faceRightByDefault) facingRight = !facingRight;
        if (mirrorFacing) facingRight = !facingRight;
        return facingRight ? Vector2.right : Vector2.left;
    }
    // --

    // (Checks grounding via the GroundCheck overlap box, falling back to collision tracking)
    private bool CheckGrounded()
    {
        if (groundCheck != null)
        {
            Collider2D hit = Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer);
            return hit != null;
        }
        return isTouchingGroundLayer;
    }
    // --

    // (Restores ignored collisions, unsubscribes events, stops coroutines, and resets flags on disable)
    private void OnDisable()
    {
        if (ignoredCollisions.Count > 0)
        {
            foreach (IgnoredCollisionPair pair in ignoredCollisions)
            {
                if (pair.SelfCollider != null && pair.OtherCollider != null)
                {
                    Physics2D.IgnoreCollision(pair.SelfCollider, pair.OtherCollider, false);
                }
            }
            ignoredCollisions.Clear();
        }

        if (enemyStats != null)
        {
            enemyStats.OnDied -= HandleEnemyDied;
        }
        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }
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
        if (deathRoutine != null)
        {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }
        isChargingOrAttacking = false;
        isPlunging = false;
        isKnockedBack = false;
        isDying = false;
        isTouchingGroundLayer = false;
        RestoreSpriteColors();
    }
    // --

    // (Draws plunge range and ground check gizmos when selected in the editor)
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, plungeStartRange);

        if (groundCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
        }
    }
    // --
}