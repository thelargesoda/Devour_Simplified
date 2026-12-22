using System.Collections;
using UnityEngine;

public class SimpleMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 7f;

    [Header("Sprint / Fly")]
    [SerializeField] private float runSpeedMultiplier = 1.6f;
    [SerializeField] private bool forceOnGroundFalseWhileRunning = true;
    [SerializeField] private bool enableVerticalFlightWhileRunning = false;
    [SerializeField] private float flyVerticalSpeed = 3f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.4f, 0.12f);
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float coyoteTime = 0.08f;

    [Header("Character SFX")]
    [SerializeField] private AudioClip jumpSfx;
    [SerializeField] private AudioClip landSfx;
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private AudioClip[] waterFootstepClips;
    [SerializeField] private string waterTag = "Water";
    [SerializeField] private float footstepInterval = 0.36f;
    [SerializeField] private float waterFootstepInterval = 0.36f;
    [SerializeField][Range(0f, 1f)] private float footstepVolume = 0.7f;
    [SerializeField][Range(0f, 1f)] private float waterFootstepVolume = 0.7f;
    [SerializeField][Range(0f, 0.4f)] private float footstepPitchVariation = 0.16f;
    [SerializeField][Range(0f, 0.4f)] private float waterFootstepPitchVariation = 0.16f;
    [SerializeField][Range(0f, 0.3f)] private float footstepVolumeVariation = 0.12f;

    [Header("Attack Charge & Release SFX")]
    [SerializeField] private AudioClip attackChargeSfx;
    [SerializeField] private AudioClip attackReleaseSfx;
    [SerializeField] private float attackChargeDuration = 4.5f;
    [SerializeField] private float releaseAfterChargeDelay = 0f;
    [SerializeField][Range(0f, 1f)] private float chargeVolume = 1f;
    [SerializeField][Range(0f, 1f)] private float releaseVolume = 1f;
    [SerializeField] private bool preventRetriggerWhileCharging = true;

    [Header("Death")]
    [Tooltip("Optional override. If left empty, searches this object and parents for Character.")]
    [SerializeField] private Character characterStats;
    [SerializeField] private bool stopHorizontalVelocityOnDeath = true;
    [SerializeField] private bool disableComponentOnDeath = true;

    private Rigidbody2D rb;
    private Animator animator;
    private AudioSource attackChargeSource;
    private Coroutine attackSequenceRoutine;

    private float horizontalInput;
    private bool shiftHeld;
    private bool isRunning;
    private bool isGrounded;
    private bool isOnWater;
    private bool wasGrounded;
    private bool isJumping;
    private bool jumpPressed;
    private bool isChargingAttack;
    private bool isDead;
    private float coyoteTimer;
    private float footstepTimer;
    private bool wasMovingOnGround;
    private int lastGroundClipIndex = -1;
    private int lastWaterClipIndex = -1;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int RunHash = Animator.StringToHash("Run");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int OnGroundHash = Animator.StringToHash("OnGround");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int FallHash = Animator.StringToHash("Fall");
    private static readonly int DeadHash = Animator.StringToHash("Dead");

    // (Caches Rigidbody2D, Animator, Character stats, and dedicated attack-charge AudioSource)
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();

        if (characterStats == null)
        {
            characterStats = GetComponent<Character>();
            if (characterStats == null)
            {
                characterStats = GetComponentInParent<Character>();
            }
        }

        // Dedicated source so the charging clip can be stopped right when the 4.5s timer ends
        GameObject chargeObj = new GameObject("AttackChargeAudioSource");
        chargeObj.transform.SetParent(transform);
        attackChargeSource = chargeObj.AddComponent<AudioSource>();
        attackChargeSource.playOnAwake = false;
        attackChargeSource.loop = false;
        attackChargeSource.spatialBlend = 0f;
    }
    // --

    // (Subscribes to Character death events and resets movement flags when enabled)
    private void OnEnable()
    {
        if (characterStats != null)
        {
            characterStats.OnDied -= HandleCharacterDied;
            characterStats.OnDied += HandleCharacterDied;
        }

        horizontalInput = 0f;
        shiftHeld = false;
        isRunning = false;
        isGrounded = false;
        isOnWater = false;
        wasGrounded = false;
        isJumping = false;
        jumpPressed = false;
        isChargingAttack = false;
        coyoteTimer = 0f;
        footstepTimer = 0f;
        wasMovingOnGround = false;

        bool alreadyDead = characterStats != null && (characterStats.IsDead || characterStats.CurrentHealth <= 0);
        isDead = alreadyDead;

        if (animator != null)
        {
            animator.SetBool(DeadHash, alreadyDead);
        }

        if (alreadyDead)
        {
            HandleCharacterDied();
        }
    }
    // --

    // (Triggers the Dead animator state, stops active movement/audio, and disables this script)
    private void HandleCharacterDied()
    {
        if (isDead && !enabled) return;

        isDead = true;
      
        horizontalInput = 0f;
        shiftHeld = false;
        isRunning = false;
        jumpPressed = false;
        isChargingAttack = false;
        wasMovingOnGround = false;


        if (GameOverControl.Instance != null)
        {
            GameOverControl.Instance.RegisterCharacterDied(this);
        }

        if (attackSequenceRoutine != null)
        {
            StopCoroutine(attackSequenceRoutine);
            attackSequenceRoutine = null;
        }

        if (attackChargeSource != null && attackChargeSource.isPlaying)
        {
            attackChargeSource.Stop();
        }

        if (animator != null)
        {
            animator.SetBool(IsWalkingHash, false);
            animator.SetBool(RunHash, false);
            animator.SetBool(JumpHash, false);
            animator.SetBool(FallHash, false);
            animator.SetBool(DeadHash, true);
        }

        if (rb != null && stopHorizontalVelocityOnDeath)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        if (disableComponentOnDeath)
        {
            enabled = false;
        }
    }
    // --

    // (Reads horizontal/sprint/jump input, rotates facing direction, and updates footsteps/animator)
    private void Update()
    {
        if (isDead || (characterStats != null && (characterStats.IsDead || characterStats.CurrentHealth <= 0)))
        {
            HandleCharacterDied();
            return;
        }

        horizontalInput = 0f;

        if (Input.GetKey(KeyCode.A))
        {
            horizontalInput -= 1f;
        }

        if (Input.GetKey(KeyCode.D))
        {
            horizontalInput += 1f;
        }

        shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        isRunning = shiftHeld && Mathf.Abs(horizontalInput) > 0.01f;

        if (horizontalInput > 0.01f)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }
        else if (horizontalInput < -0.01f)
        {
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        if (Input.GetKeyDown(KeyCode.Space) && coyoteTimer > 0f && !enableVerticalFlightWhileRunning)
        {
            jumpPressed = true;
        }

        HandleFootstepSfx();
        UpdateAnimator();
    }
    // --

    // (Evaluates ground/water checks, coyote time, landing SFX, flight/run velocity, and jumping)
    private void FixedUpdate()
    {
        if (rb == null) return;

        if (isDead || (characterStats != null && (characterStats.IsDead || characterStats.CurrentHealth <= 0)))
        {
            if (stopHorizontalVelocityOnDeath)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
            return;
        }

        bool rawGrounded = false;
        bool hitWater = false;

        if (groundCheck != null)
        {
            RaycastHit2D hit = Physics2D.BoxCast(
                groundCheck.position,
                groundCheckSize,
                0f,
                Vector2.down,
                0.12f,
                groundLayer
            );
            rawGrounded = hit.collider != null;
            if (rawGrounded && !string.IsNullOrEmpty(waterTag))
            {
                hitWater = hit.collider.CompareTag(waterTag);
            }
        }

        if (rawGrounded && !isJumping)
        {
            isGrounded = true;
            isOnWater = hitWater;
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer -= Time.fixedDeltaTime;
            if (coyoteTimer <= 0f)
            {
                isGrounded = false;
                isOnWater = false;
            }
        }

        if (isGrounded && !wasGrounded && rb.linearVelocity.y <= 0.1f)
        {
            if (SoundManager.Instance != null && landSfx != null)
            {
                SoundManager.Instance.PlaySFX(landSfx, volumeScale: 0.8f, pitchJitter: 0.06f);
            }
            float activeInterval = GetActiveFootstepInterval();
            footstepTimer = activeInterval * 0.6f;
        }

        wasGrounded = isGrounded;

        float currentSpeed = isRunning ? moveSpeed * runSpeedMultiplier : moveSpeed;
        float verticalVelocity = rb.linearVelocity.y;

        if (enableVerticalFlightWhileRunning && isRunning)
        {
            float verticalInput = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Space)) verticalInput += 1f;
            if (Input.GetKey(KeyCode.S)) verticalInput -= 1f;
            verticalVelocity = verticalInput * flyVerticalSpeed;
        }

        rb.linearVelocity = new Vector2(horizontalInput * currentSpeed, verticalVelocity);

        if (jumpPressed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            isGrounded = false;
            isOnWater = false;
            wasGrounded = false;
            isJumping = true;
            coyoteTimer = 0f;
            jumpPressed = false;

            if (SoundManager.Instance != null && jumpSfx != null)
            {
                SoundManager.Instance.PlaySFX(jumpSfx, volumeScale: 1f, pitchJitter: 0.05f);
            }
        }
        else if (rb.linearVelocity.y <= 0f)
        {
            isJumping = false;
        }
    }
    // --

    // (Computes the current footstep timer interval for ground or water and sprint scaling)
    private float GetActiveFootstepInterval()
    {
        bool useWaterClips = isOnWater && waterFootstepClips != null && waterFootstepClips.Length > 0;
        float baseInterval = useWaterClips ? waterFootstepInterval : footstepInterval;
        return isRunning ? baseInterval / Mathf.Max(1f, runSpeedMultiplier * 0.85f) : baseInterval;
    }
    // --

    // (Drives timed footstep SFX playback while moving on non-sprint ground)
    private void HandleFootstepSfx()
    {
        bool isMovingOnGround = isGrounded && Mathf.Abs(horizontalInput) > 0.01f && !(isRunning && forceOnGroundFalseWhileRunning);

        if (!isMovingOnGround)
        {
            wasMovingOnGround = false;
            footstepTimer = 0f;
            return;
        }

        float activeInterval = GetActiveFootstepInterval();

        if (!wasMovingOnGround)
        {
            wasMovingOnGround = true;
            PlayRandomizedStep();
            footstepTimer = activeInterval * Random.Range(0.92f, 1.08f);
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            PlayRandomizedStep();
            footstepTimer = activeInterval * Random.Range(0.92f, 1.08f);
        }
    }
    // --

    // (Picks a non-repeating footstep clip with volume and pitch variation)
    private void PlayRandomizedStep()
    {
        if (SoundManager.Instance == null) return;

        bool useWaterClips = isOnWater && waterFootstepClips != null && waterFootstepClips.Length > 0;
        AudioClip[] activeClips = useWaterClips ? waterFootstepClips : footstepClips;
        if (activeClips == null || activeClips.Length == 0) return;

        int lastIndex = useWaterClips ? lastWaterClipIndex : lastGroundClipIndex;
        int index = 0;

        if (activeClips.Length > 1)
        {
            do
            {
                index = Random.Range(0, activeClips.Length);
            } while (index == lastIndex);
        }

        if (useWaterClips)
            lastWaterClipIndex = index;
        else
            lastGroundClipIndex = index;

        AudioClip clip = activeClips[index];
        if (clip == null) return;

        float baseVolume = useWaterClips ? waterFootstepVolume : footstepVolume;
        float activePitchVariation = useWaterClips ? waterFootstepPitchVariation : footstepPitchVariation;
        float variedVolume = baseVolume * Random.Range(1f - footstepVolumeVariation, 1f + footstepVolumeVariation);
        SoundManager.Instance.PlaySFX(clip, volumeScale: variedVolume, pitchJitter: activePitchVariation);
    }
    // --

    // (Animation event hook for playing a grounded footstep on demand)
    public void PlayFootstepEvent()
    {
        if (isDead) return;
        if (isGrounded)
        {
            PlayRandomizedStep();
        }
    }
    // --

    // (Syncs movement/air Animator parameters and handles attack trigger input)
    private void UpdateAnimator()
    {
        if (animator == null) return;

        bool animatorOnGround = isGrounded && !(isRunning && forceOnGroundFalseWhileRunning);
        bool isFalling = !animatorOnGround && rb != null && rb.linearVelocity.y < -0.1f;

        animator.SetBool(IsWalkingHash, Mathf.Abs(horizontalInput) > 0.01f && animatorOnGround && !isRunning);
        animator.SetBool(RunHash, isRunning);
        animator.SetBool(OnGroundHash, animatorOnGround);
        animator.SetBool(JumpHash, isJumping && !animatorOnGround);
        animator.SetBool(FallHash, isFalling);

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (preventRetriggerWhileCharging && isChargingAttack) return;

            animator.SetTrigger(AttackHash);
            StartAttackChargeAndRelease();
        }
    }
    // --

    // (Starts or restarts the attack charge-and-release audio coroutine)
    private void StartAttackChargeAndRelease()
    {
        if (attackSequenceRoutine != null)
        {
            StopCoroutine(attackSequenceRoutine);
        }

        attackSequenceRoutine = StartCoroutine(AttackChargeAndReleaseRoutine());
    }
    // --

    // (Plays charge SFX for the configured duration, stops it, then plays release SFX)
    private IEnumerator AttackChargeAndReleaseRoutine()
    {
        isChargingAttack = true;

        if (attackChargeSource != null && attackChargeSfx != null)
        {
            attackChargeSource.Stop();
            attackChargeSource.clip = attackChargeSfx;
            attackChargeSource.volume = chargeVolume;
            attackChargeSource.pitch = 1f;
            attackChargeSource.Play();
        }

        if (attackChargeDuration > 0f)
        {
            yield return new WaitForSeconds(attackChargeDuration);
        }

        if (attackChargeSource != null && attackChargeSource.isPlaying)
        {
            attackChargeSource.Stop();
        }

        if (releaseAfterChargeDelay > 0f)
        {
            yield return new WaitForSeconds(releaseAfterChargeDelay);
        }

        if (SoundManager.Instance != null && attackReleaseSfx != null)
        {
            SoundManager.Instance.PlaySFX(attackReleaseSfx, volumeScale: releaseVolume, pitchJitter: 0.05f);
        }

        isChargingAttack = false;
        attackSequenceRoutine = null;
    }
    // --

    // (Unsubscribes from Character events and stops active charge audio/coroutines on disable)
    private void OnDisable()
    {
        if (characterStats != null)
        {
            characterStats.OnDied -= HandleCharacterDied;
        }

        if (attackSequenceRoutine != null)
        {
            StopCoroutine(attackSequenceRoutine);
            attackSequenceRoutine = null;
        }

        if (attackChargeSource != null && attackChargeSource.isPlaying)
        {
            attackChargeSource.Stop();
        }

        isChargingAttack = false;
    }
    // --

    // (Draws the GroundCheck overlap box in the editor when selected)
    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
    }
    // --
}