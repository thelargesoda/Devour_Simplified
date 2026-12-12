using System.Collections;
using UnityEngine;

public class SimpleMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 7f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.4f, 0.12f);
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float coyoteTime = 0.08f;

    [Header("Character SFX")]
    [SerializeField] private AudioClip jumpSfx;
    [SerializeField] private AudioClip landSfx;
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private float footstepInterval = 0.36f;
    [SerializeField][Range(0f, 1f)] private float footstepVolume = 0.7f;
    [SerializeField][Range(0f, 0.4f)] private float footstepPitchVariation = 0.16f;
    [SerializeField][Range(0f, 0.3f)] private float footstepVolumeVariation = 0.12f;

    [Header("Attack Charge & Release SFX")]
    [SerializeField] private AudioClip attackChargeSfx;
    [SerializeField] private AudioClip attackReleaseSfx;
    [SerializeField] private float attackChargeDuration = 4.5f;
    [SerializeField] private float releaseAfterChargeDelay = 0f;
    [SerializeField][Range(0f, 1f)] private float chargeVolume = 1f;
    [SerializeField][Range(0f, 1f)] private float releaseVolume = 1f;
    [SerializeField] private bool preventRetriggerWhileCharging = true;

    private Rigidbody2D rb;
    private Animator animator;
    private AudioSource attackChargeSource;
    private Coroutine attackSequenceRoutine;

    private float horizontalInput;
    private bool isGrounded;
    private bool wasGrounded;
    private bool isJumping;
    private bool jumpPressed;
    private bool isChargingAttack;
    private float coyoteTimer;
    private float footstepTimer;
    private bool wasMovingOnGround;
    private int lastClipIndex = -1;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int OnGroundHash = Animator.StringToHash("OnGround");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int FallHash = Animator.StringToHash("Fall");

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();

        // Dedicated source so the charging clip can be stopped right when the 4.5s timer ends
        GameObject chargeObj = new GameObject("AttackChargeAudioSource");
        chargeObj.transform.SetParent(transform);
        attackChargeSource = chargeObj.AddComponent<AudioSource>();
        attackChargeSource.playOnAwake = false;
        attackChargeSource.loop = false;
        attackChargeSource.spatialBlend = 0f;
    }

    private void Update()
    {
        horizontalInput = 0f;

        if (Input.GetKey(KeyCode.A))
        {
            horizontalInput -= 1f;
        }

        if (Input.GetKey(KeyCode.D))
        {
            horizontalInput += 1f;
        }

        if (horizontalInput > 0.01f)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }
        else if (horizontalInput < -0.01f)
        {
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        if (Input.GetKeyDown(KeyCode.Space) && coyoteTimer > 0f)
        {
            jumpPressed = true;
        }

        HandleFootstepSfx();
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        bool rawGrounded = false;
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
        }

        if (rawGrounded && !isJumping)
        {
            isGrounded = true;
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer -= Time.fixedDeltaTime;
            if (coyoteTimer <= 0f)
            {
                isGrounded = false;
            }
        }

        if (isGrounded && !wasGrounded && rb.linearVelocity.y <= 0.1f)
        {
            if (SoundManager.Instance != null && landSfx != null)
            {
                SoundManager.Instance.PlaySFX(landSfx, volumeScale: 0.8f, pitchJitter: 0.06f);
            }
            footstepTimer = footstepInterval * 0.6f;
        }

        wasGrounded = isGrounded;

        rb.linearVelocity = new Vector2(horizontalInput * moveSpeed, rb.linearVelocity.y);

        if (jumpPressed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            isGrounded = false;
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

    private void HandleFootstepSfx()
    {
        bool isMovingOnGround = isGrounded && Mathf.Abs(horizontalInput) > 0.01f;

        if (!isMovingOnGround)
        {
            wasMovingOnGround = false;
            footstepTimer = 0f;
            return;
        }

        if (!wasMovingOnGround)
        {
            wasMovingOnGround = true;
            PlayRandomizedStep();
            footstepTimer = footstepInterval * Random.Range(0.92f, 1.08f);
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            PlayRandomizedStep();
            footstepTimer = footstepInterval * Random.Range(0.92f, 1.08f);
        }
    }

    private void PlayRandomizedStep()
    {
        if (SoundManager.Instance == null || footstepClips == null || footstepClips.Length == 0) return;

        int index = 0;
        if (footstepClips.Length > 1)
        {
            do
            {
                index = Random.Range(0, footstepClips.Length);
            } while (index == lastClipIndex);
        }
        lastClipIndex = index;

        AudioClip clip = footstepClips[index];
        if (clip == null) return;

        float variedVolume = footstepVolume * Random.Range(1f - footstepVolumeVariation, 1f + footstepVolumeVariation);
        SoundManager.Instance.PlaySFX(clip, volumeScale: variedVolume, pitchJitter: footstepPitchVariation);
    }

    public void PlayFootstepEvent()
    {
        if (isGrounded)
        {
            PlayRandomizedStep();
        }
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        bool isFalling = !isGrounded && rb.linearVelocity.y < -0.1f;

        animator.SetBool(IsWalkingHash, Mathf.Abs(horizontalInput) > 0.01f && isGrounded);
        animator.SetBool(OnGroundHash, isGrounded);
        animator.SetBool(JumpHash, isJumping && !isGrounded);
        animator.SetBool(FallHash, isFalling);

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (preventRetriggerWhileCharging && isChargingAttack) return;

            animator.SetTrigger(AttackHash);
            StartAttackChargeAndRelease();
        }
    }

    private void StartAttackChargeAndRelease()
    {
        if (attackSequenceRoutine != null)
        {
            StopCoroutine(attackSequenceRoutine);
        }

        attackSequenceRoutine = StartCoroutine(AttackChargeAndReleaseRoutine());
    }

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

    private void OnDisable()
    {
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

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
    }
}