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

    private Rigidbody2D rb;
    private Animator animator;
    private float horizontalInput;
    private bool isGrounded;
    private bool isJumping;
    private bool jumpPressed;
    private float coyoteTimer;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int OnGroundHash = Animator.StringToHash("OnGround");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int FallHash = Animator.StringToHash("Fall");

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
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

        rb.linearVelocity = new Vector2(horizontalInput * moveSpeed, rb.linearVelocity.y);

        if (jumpPressed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            isGrounded = false;
            isJumping = true;
            coyoteTimer = 0f;
            jumpPressed = false;
        }
        else if (rb.linearVelocity.y <= 0f)
        {
            isJumping = false;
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
            animator.SetTrigger(AttackHash);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
    }
}