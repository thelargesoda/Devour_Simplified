using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Rigidbody2D))]
public class BigMonster_Behaviour : MonoBehaviour
{
    [Header("Movement & Detection")]
    [Tooltip("Used if no Enemy stat component is attached.")]
    [SerializeField] private float moveSpeed = 3.5f;
    [Tooltip("Trigger collider used to detect and pursue the Player.")]
    [SerializeField] private Collider2D detectionCollider;
    [Tooltip("Distance at which the monster stops running and performs a normal attack.")]
    [SerializeField] private float attackRange = 3.2f;
    [Tooltip("Local X/Y offset for the attack range center (X flips with facing).")]
    [SerializeField] private Vector2 attackRangeOffset = Vector2.zero;
    [Tooltip("When enabled, the monster will not detect or aggro onto the Player (useful for tutorials).")]
    [SerializeField] private bool dontDetectPlayer = false;
    [SerializeField] private bool faceRightByDefault = false;
    [Tooltip("Enable this if the character visually faces backward when turning.")]
    [SerializeField] private bool mirrorFacing = false;
    [Tooltip("Extra facing flip toggle for PSB rigs whose default chase orientation is reversed.")]
    [SerializeField] private bool invertFacing = false;

    [Header("Collision Pass-Through")]
    [Tooltip("Ignores solid physics push between monster and Player colliders while keeping Ground collisions.")]
    [SerializeField] private bool passThroughPlayerColliders = true;
    [Tooltip("Ignores solid physics push between monster colliders sharing the enemy tag.")]
    [SerializeField] private bool passThroughEnemyColliders = true;
    [SerializeField] private string enemyTag = "Enemy";

    [Header("Normal Attack")]
    [Tooltip("Charge time before the attack is actually allowed to strike (no damage during this wind-up).")]
    [SerializeField] private float attackChargeDuration = 0.5f;
    [Tooltip("Delay after charging before damage is applied (align with impact frame).")]
    [SerializeField] private float attackHitDelay = 0.25f;
    [Tooltip("Total duration of the attack lock (charge + swing) before returning to idle/chase.")]
    [SerializeField] private float attackDuration = 1.1f;
    [SerializeField] private float attackCooldown = 1.5f;
    [Tooltip("Optional dedicated hitbox collider for normal attack damage. Falls back to attackRange check if empty.")]
    [SerializeField] private Collider2D attackHitbox;
    [Tooltip("Layer mask used when checking attackHitbox overlap. Leave as Everything to check all layers.")]
    [SerializeField] private LayerMask playerHitLayers = ~0;
    [Tooltip("Used if no Enemy stat component is attached.")]
    [SerializeField] private int attackDamage = 20;

    [Header("Magic Knockback & Hit Reaction")]
    [Tooltip("Optional body/hurtbox collider. If set, Damage/Magic must overlap its bounds (not just the wide detector trigger).")]
    [SerializeField] private Collider2D magicHurtboxCollider;
    [Tooltip("Layer name treated as incoming player damage (in addition to the Magic tag).")]
    [SerializeField] private string damageLayerName = "Damage";
    [Tooltip("Optional explicit layer mask for incoming damage. Auto-fills from Damage layer if left as 0.")]
    [SerializeField] private LayerMask damageLayerMask;
    [Tooltip("Seconds to ignore incoming Magic/Damage hits after taking a hit.")]
    [SerializeField][Range(0f, 5f)] private float magicInvulnDuration = 1f;
    [SerializeField] private float knockbackForce = 7f;
    [Tooltip("How long the monster stops walking/attacking when hit by Magic.")]
    [SerializeField] private float hitStunDuration = 0.35f;
    [Tooltip("How long child sprites stay tinted slight red on hit.")]
    [SerializeField] private float hitFlashDuration = 0.25f;
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.55f, 0.55f, 1f);

    [Header("Stun & Finisher Prompt (T Key)")]
    [Tooltip("Fallback if no Enemy component is attached. Synced from Enemy.CanBeStunned when present.")]
    [SerializeField] private bool canBeStunnedFallback = true;
    [Tooltip("Radius around the finisher center in which the Player can see the T prompt and execute the finisher.")]
    [SerializeField] private float finisherInteractRange = 3.2f;
    [Tooltip("Local X/Y offset for the finisher interaction center (X flips with facing).")]
    [SerializeField] private Vector2 finisherInteractOffset = Vector2.zero;
    [Tooltip("Key used to execute the stunned monster.")]
    [SerializeField] private KeyCode finisherKey = KeyCode.T;
    [Tooltip("SpriteRenderer or GameObject showing the 'T' button indicator when stunned and Player is in range.")]
    [SerializeField] private GameObject promptIndicatorObject;
    [Tooltip("Optional callback hook for future scene-load transitions when T is pressed.")]
    [SerializeField] private UnityEvent onFinisherExecuted;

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

    [Header("Animator State Names")]
    [SerializeField] private string attackStateName = "BigMonster_Attack";
    [SerializeField] private string impactStateName = "BigMonster_Impact";
    [SerializeField] private string fallingStateName = "BigMonster_Fall";

    private int attackStateHash;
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

    private bool isPlayerInDetection;
    private bool isAttacking;
    private bool hasChargedAttack;
    private bool isKnockedBack;
    private bool isStunned;
    private bool isFinisherExecuted;
    private bool isDying;
    private bool hasDealtDamageThisAttack;
    private bool isTouchingGroundLayer;
    private int groundLayerIndex;
    private float nextAllowedAttackTime;
    private float magicInvulnUntil;
    private float nextWalkSoundTime;
    private float nextEnemyPassThroughRefreshTime;
    private Coroutine attackRoutine;
    private Coroutine knockbackRoutine;
    private Coroutine flashRoutine;
    private Coroutine deathRoutine;

    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int OnGroundHash = Animator.StringToHash("OnGround");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int StunnedHash = Animator.StringToHash("Stunned");
    private static readonly int DeadHash = Animator.StringToHash("Dead");

    private void Awake()
    {
        enemyStats = GetComponent<Enemy>() ?? GetComponentInParent<Enemy>();
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        colliders = GetComponentsInChildren<Collider2D>(true);
        ResolveSfxAudioSource();

        groundLayerIndex = LayerMask.NameToLayer("Ground");
        if (groundLayer.value == 0 && groundLayerIndex != -1)
            groundLayer = 1 << groundLayerIndex;

        if (damageLayerMask.value == 0 && !string.IsNullOrEmpty(damageLayerName))
        {
            int dmgLayer = LayerMask.NameToLayer(damageLayerName);
            if (dmgLayer != -1) damageLayerMask = 1 << dmgLayer;
        }

        attackStateHash = !string.IsNullOrEmpty(attackStateName) ? Animator.StringToHash(attackStateName) : 0;
        impactStateHash = !string.IsNullOrEmpty(impactStateName) ? Animator.StringToHash(impactStateName) : 0;
        fallingStateHash = !string.IsNullOrEmpty(fallingStateName) ? Animator.StringToHash(fallingStateName) : 0;

        CacheChildSprites();
        ConfigureExistingPassThrough();
        SetPromptVisible(false);
    }

    private void ConfigureExistingPassThrough()
    {
        if (passThroughPlayerColliders) ConfigureTagPassThrough("Player", false);
        if (passThroughEnemyColliders && !string.IsNullOrEmpty(enemyTag)) ConfigureTagPassThrough(enemyTag, true);
    }

    private void ConfigureTagPassThrough(string targetTag, bool skipSelfRoot)
    {
        if (colliders == null || string.IsNullOrEmpty(targetTag)) return;

        GameObject[] targets = GameObject.FindGameObjectsWithTag(targetTag);
        foreach (GameObject targetObj in targets)
        {
            if (targetObj == null) continue;
            if (skipSelfRoot && targetObj.transform.root == transform.root) continue;
            IgnoreColliderPairs(targetObj.GetComponentsInChildren<Collider2D>(true));
        }
    }

    private void ConfigurePlayerPassThrough(Collider2D playerCollider)
    {
        if (!passThroughPlayerColliders || colliders == null || playerCollider == null) return;

        Transform playerRoot = playerCollider.attachedRigidbody != null
            ? playerCollider.attachedRigidbody.transform
            : playerCollider.transform.root;

        IgnoreColliderPairs(playerRoot.GetComponentsInChildren<Collider2D>(true));
    }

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
                ignoredCollisions.Add(new IgnoredCollisionPair { SelfCollider = enemyCol, OtherCollider = otherCol });
            }
        }
    }

    private bool IsInAttackState()
    {
        if (!isAttacking || animator == null || attackStateHash == 0) return false;

        if (animator.IsInTransition(0))
        {
            AnimatorTransitionInfo nextInfo = animator.GetAnimatorTransitionInfo(0);
            if (nextInfo.userNameHash == attackStateHash) return true;
        }

        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        return stateInfo.shortNameHash == attackStateHash && stateInfo.normalizedTime < 0.98f;
    }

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
            return stateInfo.loop || stateInfo.normalizedTime < 1f;

        return fallingStateHash != 0 && stateInfo.shortNameHash == fallingStateHash;
    }

    private void ResolveSfxAudioSource()
    {
        if (audioSource != null) return;

        if (!string.IsNullOrEmpty(sfxTag))
        {
            GameObject sfxObj = GameObject.FindWithTag(sfxTag);
            if (sfxObj != null)
            {
                audioSource = sfxObj.GetComponent<AudioSource>() ?? sfxObj.GetComponentInChildren<AudioSource>();
                if (audioSource != null) return;
            }
        }

        audioSource = GetComponent<AudioSource>() ?? GetComponentInChildren<AudioSource>();
    }

    private void CacheChildSprites()
    {
        childSprites.Clear();
        originalSpriteColors.Clear();

        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null) continue;
            childSprites.Add(sr);
            originalSpriteColors.Add(sr.color);
        }
    }

    private void OnEnable()
    {
        ResolveSfxAudioSource();
        ConfigureExistingPassThrough();

        if (enemyStats != null)
        {
            enemyStats.OnStunned -= EnterStunnedState;
            enemyStats.OnStunned += EnterStunnedState;
            enemyStats.OnDied -= HandleDirectEnemyDeath;
            enemyStats.OnDied += HandleDirectEnemyDeath;
            enemyStats.OnHealthChanged -= HandleEnemyHealthChanged;
            enemyStats.OnHealthChanged += HandleEnemyHealthChanged;
        }

        isPlayerInDetection = false;
        isAttacking = false;
        hasChargedAttack = false;
        isKnockedBack = false;
        isStunned = false;
        isFinisherExecuted = false;
        isDying = false;
        hasDealtDamageThisAttack = false;
        isTouchingGroundLayer = false;
        nextAllowedAttackTime = 0f;
        magicInvulnUntil = 0f;
        nextWalkSoundTime = 0f;
        nextEnemyPassThroughRefreshTime = 0f;
        RestoreSpriteColors();
        SetPromptVisible(false);

        if (animator != null)
        {
            animator.SetBool(StunnedHash, false);
            animator.SetBool(DeadHash, false);
            animator.ResetTrigger(AttackHash);
        }

        if (enemyStats != null && enemyStats.IsStunned)
            EnterStunnedState();
    }

    private bool CanBeStunned() => enemyStats != null ? enemyStats.CanBeStunned : canBeStunnedFallback;
    private float GetMoveSpeed() => enemyStats != null ? enemyStats.MoveSpeed : moveSpeed;
    private int GetAttackDamage() => enemyStats != null ? enemyStats.AttackDamage : attackDamage;
    private bool IsDeadState() => isDying || isFinisherExecuted;
    private bool IsAttackLocked() => isAttacking || attackRoutine != null || IsInAttackState();
    private bool IsMagicInvulnerable() => Time.time < magicInvulnUntil;

    private bool IsPlayerDetected()
    {
        if (dontDetectPlayer || playerTransform == null) return false;

        if (detectionCollider != null)
        {
            Collider2D playerCol = playerTransform.GetComponentInChildren<Collider2D>();
            bool touching = playerCol != null && detectionCollider.enabled && detectionCollider.IsTouching(playerCol);
            return isPlayerInDetection || touching;
        }

        return isPlayerInDetection;
    }

    private float GetFacingSign()
    {
        bool facingRight = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, 0f)) < 90f;
        if (!faceRightByDefault) facingRight = !facingRight;
        if (mirrorFacing) facingRight = !facingRight;
        if (invertFacing) facingRight = !facingRight;
        return facingRight ? 1f : -1f;
    }

    private Vector2 GetAttackRangeCenter()
    {
        float dir = GetFacingSign();
        return (Vector2)transform.position + new Vector2(attackRangeOffset.x * dir, attackRangeOffset.y);
    }

    private Vector2 GetFinisherInteractCenter()
    {
        float dir = GetFacingSign();
        return (Vector2)transform.position + new Vector2(finisherInteractOffset.x * dir, finisherInteractOffset.y);
    }

    private void LockHorizontalMovement()
    {
        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private void Update()
    {
        if (IsDeadState())
        {
            SetPromptVisible(false);
            SetRunning(false);
            return;
        }

        if (enemyStats != null && enemyStats.IsAtZeroHealth && CanBeStunned() && !isStunned)
            EnterStunnedState();

        if (isStunned)
        {
            SetRunning(false);
            HandleStunnedFinisherInput();
            return;
        }

        SetPromptVisible(false);

        if (passThroughEnemyColliders && Time.time >= nextEnemyPassThroughRefreshTime)
        {
            nextEnemyPassThroughRefreshTime = Time.time + 0.5f;
            ConfigureTagPassThrough(enemyTag, true);
        }

        bool grounded = CheckGrounded();
        if (animator != null)
            animator.SetBool(OnGroundHash, grounded);

        if (IsAttackLocked())
        {
            SetRunning(false);
            LockHorizontalMovement();
            return;
        }

        if (dontDetectPlayer || isKnockedBack)
        {
            SetRunning(false);
            return;
        }

        if (!grounded || IsInImpactOrFallState())
        {
            SetRunning(false);
            return;
        }

        EnsurePlayerReference();
        if (!IsPlayerDetected())
        {
            SetRunning(false);
            return;
        }

        FaceTarget(playerTransform.position.x);

        Vector2 rangeCenter = GetAttackRangeCenter();
        float distanceToAttack = Vector2.Distance(rangeCenter, playerTransform.position);

        if (distanceToAttack > attackRange)
        {
            SetRunning(true);
            HandleWalkSound(grounded);
        }
        else
        {
            SetRunning(false);
            if (Time.time >= nextAllowedAttackTime)
                attackRoutine = StartCoroutine(NormalAttackRoutine());
        }
    }

    private void HandleStunnedFinisherInput()
    {
        EnsurePlayerReference();

        Vector2 finisherCenter = GetFinisherInteractCenter();
        bool playerInRange = playerTransform != null &&
            Vector2.Distance(finisherCenter, playerTransform.position) <= finisherInteractRange;

        SetPromptVisible(playerInRange);

        if (playerInRange && Input.GetKeyDown(finisherKey))
            ExecuteFinisherKill();
    }

    private void EnsurePlayerReference()
    {
        if (playerTransform != null) return;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerCharacter = playerObj.GetComponentInParent<Character>() ?? playerObj.GetComponentInChildren<Character>();
        }
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptIndicatorObject != null && promptIndicatorObject.activeSelf != visible)
            promptIndicatorObject.SetActive(visible);
    }

    private void HandleWalkSound(bool grounded)
    {
        if (!grounded || walkSound == null || Time.time < nextWalkSoundTime) return;

        ResolveSfxAudioSource();
        if (audioSource == null) return;

        float effectiveInterval = Mathf.Max(0.05f, walkStepInterval * walkSoundInterval);
        nextWalkSoundTime = Time.time + effectiveInterval;
        audioSource.PlayOneShot(walkSound, sfxVolume);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        ResolveSfxAudioSource();
        if (audioSource != null) audioSource.PlayOneShot(clip, sfxVolume);
    }

    private void FixedUpdate()
    {
        if (rb == null) return;

        if (IsAttackLocked() || IsDeadState() || isStunned || dontDetectPlayer)
        {
            LockHorizontalMovement();
            return;
        }

        if (isKnockedBack) return;

        bool grounded = CheckGrounded();
        if (!grounded || IsInImpactOrFallState())
        {
            LockHorizontalMovement();
            return;
        }

        EnsurePlayerReference();
        if (IsPlayerDetected())
        {
            Vector2 rangeCenter = GetAttackRangeCenter();
            float distanceToAttack = Vector2.Distance(rangeCenter, playerTransform.position);
            if (distanceToAttack > attackRange)
            {
                float dirX = Mathf.Sign(playerTransform.position.x - transform.position.x);
                rb.linearVelocity = new Vector2(dirX * GetMoveSpeed(), rb.linearVelocity.y);
                return;
            }
        }

        LockHorizontalMovement();
    }

    private IEnumerator NormalAttackRoutine()
    {
        if (IsDeadState() || isStunned || dontDetectPlayer || !CheckGrounded() || isAttacking)
        {
            attackRoutine = null;
            yield break;
        }

        isAttacking = true;
        hasChargedAttack = false;
        hasDealtDamageThisAttack = false;
        SetRunning(false);
        LockHorizontalMovement();
        PlaySound(attackSound);

        if (playerTransform != null) FaceTarget(playerTransform.position.x);

        if (animator != null)
        {
            animator.SetBool(StunnedHash, false);
            animator.SetBool(OnGroundHash, true);
            animator.ResetTrigger(AttackHash);
            animator.SetTrigger(AttackHash);
        }

        yield return null;
        if (animator != null) animator.ResetTrigger(AttackHash);

        float elapsed = Time.deltaTime;
        float chargeTarget = Mathf.Max(0f, attackChargeDuration);
        while (elapsed < chargeTarget)
        {
            if (IsDeadState() || isStunned || isKnockedBack)
            {
                FinishAttackRoutine(false);
                yield break;
            }
            LockHorizontalMovement();
            elapsed += Time.deltaTime;
            yield return null;
        }

        hasChargedAttack = true;

        float hitTarget = Mathf.Max(chargeTarget, chargeTarget + Mathf.Max(0f, attackHitDelay));
        while (elapsed < hitTarget)
        {
            if (IsDeadState() || isStunned || isKnockedBack)
            {
                FinishAttackRoutine(false);
                yield break;
            }
            LockHorizontalMovement();
            elapsed += Time.deltaTime;
            yield return null;
        }

        ApplyNormalAttackDamage();

        float totalDuration = Mathf.Max(hitTarget, attackDuration);
        while (elapsed < totalDuration)
        {
            if (IsDeadState() || isStunned || isKnockedBack)
            {
                FinishAttackRoutine(false);
                yield break;
            }
            LockHorizontalMovement();
            elapsed += Time.deltaTime;
            yield return null;
        }

        FinishAttackRoutine(true);
    }

    private void FinishAttackRoutine(bool applyCooldown)
    {
        if (animator != null) animator.ResetTrigger(AttackHash);
        isAttacking = false;
        hasChargedAttack = false;
        attackRoutine = null;
        if (applyCooldown)
            nextAllowedAttackTime = Time.time + attackCooldown;
    }

    private void ApplyNormalAttackDamage()
    {
        if (!isAttacking || !hasChargedAttack || hasDealtDamageThisAttack) return;

        if (attackHitbox != null && attackHitbox.enabled)
        {
            Bounds b = attackHitbox.bounds;
            Collider2D[] hits = Physics2D.OverlapBoxAll(b.center, b.size, 0f, playerHitLayers);
            foreach (Collider2D hit in hits)
            {
                if (hit != null && hit.CompareTag("Player"))
                {
                    TryDealDamage(hit);
                    return;
                }
            }
            return;
        }

        Vector2 rangeCenter = GetAttackRangeCenter();
        if (playerTransform != null && Vector2.Distance(rangeCenter, playerTransform.position) <= attackRange * 1.15f)
        {
            Character target = playerCharacter ?? playerTransform.GetComponentInParent<Character>() ?? playerTransform.GetComponentInChildren<Character>();
            if (target != null)
            {
                hasDealtDamageThisAttack = true;
                target.TakeDamage(GetAttackDamage(), transform.position);
            }
        }
    }

    private bool IsDamageSource(Collider2D other)
    {
        if (other == null || other.transform.root == transform.root) return false;
        if (other.CompareTag("Magic")) return true;
        return damageLayerMask.value != 0 && (damageLayerMask.value & (1 << other.gameObject.layer)) != 0;
    }

    private bool IsMagicOverlappingHurtbox(Collider2D magicCollider)
    {
        if (magicHurtboxCollider == null || !magicHurtboxCollider.enabled) return true;
        return magicHurtboxCollider.bounds.Intersects(magicCollider.bounds);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsDeadState()) return;

        if (IsDamageSource(other))
        {
            if (!isStunned && !IsMagicInvulnerable() && IsMagicOverlappingHurtbox(other))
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
        playerTransform = other.transform;
        CachePlayerCharacter(other);

        if (dontDetectPlayer || isStunned) return;
        if (detectionCollider == null || other == detectionCollider)
            isPlayerInDetection = true;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (detectionCollider == null || other == detectionCollider)
            isPlayerInDetection = false;
    }

    private void HandleMagicHit(Collider2D magicCollider)
    {
        if (IsDeadState() || isStunned || IsMagicInvulnerable()) return;

        magicInvulnUntil = Time.time + Mathf.Max(0f, magicInvulnDuration);

        if (enemyStats != null)
        {
            enemyStats.TakeDamage(50);
            if (enemyStats.IsStunned)
            {
                EnterStunnedState();
                return;
            }
            if (enemyStats.IsDead) return;
        }

        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }

        isAttacking = false;
        hasChargedAttack = false;
        SetRunning(false);
        PlaySound(hitSound);

        if (animator != null) animator.ResetTrigger(AttackHash);

        float pushDirX = transform.position.x >= magicCollider.transform.position.x ? 1f : -1f;
        if (rb != null) rb.linearVelocity = new Vector2(pushDirX * knockbackForce, rb.linearVelocity.y);

        if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
        knockbackRoutine = StartCoroutine(KnockbackStunRoutine());

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());
    }

    private void HandleEnemyHealthChanged(int currentHp, int maxHp)
    {
        if (currentHp <= 0 && CanBeStunned() && !isStunned && !IsDeadState())
            EnterStunnedState();
    }

    private void HandleDirectEnemyDeath()
    {
        if (IsDeadState()) return;
        isDying = true;
        isStunned = false;
        SetPromptVisible(false);
        BeginDeathSequence();
    }

    private void EnterStunnedState()
    {
        if (isStunned || IsDeadState() || !CanBeStunned()) return;
        isStunned = true;

        if (attackRoutine != null) { StopCoroutine(attackRoutine); attackRoutine = null; }
        if (knockbackRoutine != null) { StopCoroutine(knockbackRoutine); knockbackRoutine = null; }
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }

        isAttacking = false;
        hasChargedAttack = false;
        isKnockedBack = false;
        isPlayerInDetection = false;
        SetRunning(false);
        RestoreSpriteColors();

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            rb.angularVelocity = 0f;
        }

        if (animator != null)
        {
            animator.ResetTrigger(AttackHash);
            animator.SetBool(StunnedHash, true);
        }
    }

    private void ExecuteFinisherKill()
    {
        if (!isStunned || isFinisherExecuted || isDying) return;

        isFinisherExecuted = true;
        isStunned = false;
        isDying = true;
        SetPromptVisible(false);

        if (enemyStats != null)
        {
            enemyStats.OnDied -= HandleDirectEnemyDeath;
            enemyStats.CompleteFinisher();
        }

        onFinisherExecuted?.Invoke();
        BeginDeathSequence();
    }

    private void BeginDeathSequence()
    {
        if (attackRoutine != null) { StopCoroutine(attackRoutine); attackRoutine = null; }
        if (knockbackRoutine != null) { StopCoroutine(knockbackRoutine); knockbackRoutine = null; }
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }

        if (animator != null)
        {
            animator.ResetTrigger(AttackHash);
            animator.SetBool(StunnedHash, false);
            animator.SetBool(DeadHash, true);
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        if (colliders != null)
        {
            foreach (Collider2D col in colliders)
                if (col != null && col.isTrigger) col.enabled = false;
        }

        if (deathRoutine != null) StopCoroutine(deathRoutine);
        deathRoutine = StartCoroutine(DeathAnimAndFadeRoutine());
    }

    private IEnumerator DeathAnimAndFadeRoutine()
    {
        if (deathAnimWaitDuration > 0f) yield return new WaitForSeconds(deathAnimWaitDuration);

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, fadeOutDuration);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            SetSpritesAlpha(1f - Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        SetSpritesAlpha(0f);
        deathRoutine = null;

        if (destroyOnVanish) Destroy(gameObject);
        else gameObject.SetActive(false);
    }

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

    private IEnumerator KnockbackStunRoutine()
    {
        isKnockedBack = true;
        yield return new WaitForSeconds(hitStunDuration);
        isKnockedBack = false;
        knockbackRoutine = null;
    }

    private IEnumerator HitFlashRoutine()
    {
        SetSpriteColors(hitFlashColor);
        yield return new WaitForSeconds(hitFlashDuration);
        RestoreSpriteColors();
        flashRoutine = null;
    }

    private void SetSpriteColors(Color color)
    {
        for (int i = 0; i < childSprites.Count; i++)
            if (childSprites[i] != null) childSprites[i].color = color;
    }

    private void RestoreSpriteColors()
    {
        for (int i = 0; i < childSprites.Count; i++)
            if (childSprites[i] != null && i < originalSpriteColors.Count) childSprites[i].color = originalSpriteColors[i];
    }

    private bool IsGroundObject(GameObject obj)
    {
        if (groundLayer.value != 0) return (groundLayer.value & (1 << obj.layer)) != 0;
        return groundLayerIndex != -1 && obj.layer == groundLayerIndex;
    }

    private void OnCollisionEnter2D(Collision2D collision) { if (IsGroundObject(collision.gameObject)) isTouchingGroundLayer = true; }
    private void OnCollisionStay2D(Collision2D collision) { if (IsGroundObject(collision.gameObject)) isTouchingGroundLayer = true; }
    private void OnCollisionExit2D(Collision2D collision) { if (IsGroundObject(collision.gameObject)) isTouchingGroundLayer = false; }

    private void TryDealDamage(Collider2D hitCollider)
    {
        if (!isAttacking || !hasChargedAttack || hasDealtDamageThisAttack || !hitCollider.CompareTag("Player")) return;

        Character targetChar = hitCollider.GetComponentInParent<Character>()
            ?? hitCollider.GetComponentInChildren<Character>()
            ?? playerCharacter;

        if (targetChar != null)
        {
            hasDealtDamageThisAttack = true;
            targetChar.TakeDamage(GetAttackDamage(), transform.position);
        }
    }

    private void CachePlayerCharacter(Collider2D other)
    {
        playerCharacter = other.GetComponentInParent<Character>() ?? other.GetComponentInChildren<Character>();
    }

    private void SetRunning(bool running)
    {
        if (animator != null) animator.SetBool(IsRunningHash, running);
    }

    private void FaceTarget(float targetX)
    {
        if (IsAttackLocked()) return;

        float diff = targetX - transform.position.x;
        if (Mathf.Abs(diff) < 0.01f) return;

        bool wantsRight = diff > 0f;
        if (!faceRightByDefault) wantsRight = !wantsRight;
        if (mirrorFacing) wantsRight = !wantsRight;
        if (invertFacing) wantsRight = !wantsRight;

        transform.rotation = Quaternion.Euler(0f, wantsRight ? 0f : 180f, 0f);
    }

    private bool CheckGrounded()
    {
        if (groundCheck != null)
            return Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer) != null;
        return isTouchingGroundLayer;
    }

    private void OnDisable()
    {
        SetPromptVisible(false);

        if (ignoredCollisions.Count > 0)
        {
            foreach (IgnoredCollisionPair pair in ignoredCollisions)
                if (pair.SelfCollider != null && pair.OtherCollider != null)
                    Physics2D.IgnoreCollision(pair.SelfCollider, pair.OtherCollider, false);
            ignoredCollisions.Clear();
        }

        if (enemyStats != null)
        {
            enemyStats.OnStunned -= EnterStunnedState;
            enemyStats.OnDied -= HandleDirectEnemyDeath;
            enemyStats.OnHealthChanged -= HandleEnemyHealthChanged;
        }
        if (attackRoutine != null) { StopCoroutine(attackRoutine); attackRoutine = null; }
        if (knockbackRoutine != null) { StopCoroutine(knockbackRoutine); knockbackRoutine = null; }
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }
        if (deathRoutine != null) { StopCoroutine(deathRoutine); deathRoutine = null; }

        if (animator != null) animator.ResetTrigger(AttackHash);

        isAttacking = false;
        hasChargedAttack = false;
        isKnockedBack = false;
        isStunned = false;
        isFinisherExecuted = false;
        isDying = false;
        isTouchingGroundLayer = false;
        RestoreSpriteColors();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(GetAttackRangeCenter(), attackRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(GetFinisherInteractCenter(), finisherInteractRange);

        if (groundCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
        }
    }
}