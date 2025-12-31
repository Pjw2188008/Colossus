using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("이동 및 점프 설정")]
    public float moveSpeed = 5f;
    public float jumpPower = 15f;
    public float groundCheckDistance = 1.0f;

    [Header("벽타기(Climbing) 설정")]
    public Transform wallCheck;
    public LayerMask wallLayer;
    public LayerMask groundLayer;
    public float climbSpeed = 3f; // 벽을 오르내리는 속도

    private Rigidbody2D rb;
    private Animator anim;
    private float horizontalInput;
    private float verticalInput; // 상하 입력 추가

    private bool isGrounded;
    private bool isTouchingWall;
    private bool isClimbing; // 벽 타기 상태
    private bool isFacingRight = true;
    private float originalGravity; // 기존 중력 저장용

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        originalGravity = rb.gravityScale; // 처음에 설정한 중력(예: 3)을 저장
    }

    void Update()
    {
        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical"); // W, S 입력 받기

        // 1. 점프 로직
        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            rb.velocity = new Vector2(rb.velocity.x, jumpPower);
            anim.SetTrigger("doJump");
            isGrounded = false;
        }

        Flip();
        CheckSurroundings();
        UpdateAnimations();
    }

    void FixedUpdate()
    {
        if (isClimbing)
        {
            // 벽 타기 중: 중력을 0으로 만들고 위아래로 움직임
            rb.gravityScale = 0;
            rb.velocity = new Vector2(0, verticalInput * climbSpeed);
        }
        else
        {
            // 일반 상태: 중력 복구 및 좌우 이동
            rb.gravityScale = originalGravity;
            rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
        }
    }

    void CheckSurroundings()
    {
        // 땅 감지
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;

        // 벽 감지
        isTouchingWall = Physics2D.OverlapCircle(wallCheck.position, 0.2f, wallLayer);

        // [벽 타기 조건]: 벽에 닿아 있고, 바닥이 아닐 때
        // (방향키를 벽 쪽으로 누르고 있을 때만 붙게 하고 싶다면 horizontalInput 체크를 추가하면 됩니다)
        if (isTouchingWall && !isGrounded)
        {
            isClimbing = true;
        }
        else
        {
            isClimbing = false;
        }
    }

    void UpdateAnimations()
    {
        anim.SetBool("isRunning", horizontalInput != 0);
        anim.SetBool("isGrounded", isGrounded);
        // 벽 타기 애니메이션 파라미터 업데이트
        anim.SetBool("isWallClimb", isClimbing);
        // 벽에서 움직일 때만 애니메이션 재생 속도 조절 등을 위해 추가
        anim.SetFloat("climbSpeed", Mathf.Abs(verticalInput));
    }

    void Flip()
    {
        if (!isClimbing) // 벽 타기 중에는 좌우 반전을 막는 것이 자연스러울 수 있습니다.
        {
            if (isFacingRight && horizontalInput < 0f || !isFacingRight && horizontalInput > 0f)
            {
                isFacingRight = !isFacingRight;
                Vector3 localScale = transform.localScale;
                localScale.x *= -1f;
                transform.localScale = localScale;
            }
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * groundCheckDistance);

        if (wallCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(wallCheck.position, 0.2f);
        }
    }
}