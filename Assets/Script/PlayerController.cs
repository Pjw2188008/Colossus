using UnityEngine;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    [Header("이동 및 점프 설정")]
    public float moveSpeed = 5f;
    public float jumpPower = 15f;
    // ⭐ 점프 잘 되게 0.6 ~ 0.8 정도로 늘려주세요!
    public float groundCheckDistance = 0.8f;

    [Header("더블점프(플래시 점프) 설정")]
    public float doubleJumpPower = 12f;
    // ⭐ [변경] 배율 대신 고정 속도를 사용해 훨씬 멀리 날아가게 함
    public float flashJumpSpeed = 20f; // 가로 발사 속도 (숫자가 클수록 멀리 감)
    private bool canDoubleJump;

    [Header("벽타기(Climbing) 설정")]
    public Transform wallCheck;
    public LayerMask wallLayer;
    public LayerMask groundLayer;
    public float climbSpeed = 3f;

    [Header("대쉬(Dash) 설정")]
    public float dashPower = 15f;
    public float dashTime = 0.2f;
    public float dashCooldown = 0.5f;
    private bool isDashing;
    private bool canDash = true;

    [Header("잔상(AfterImage) 설정")]
    public GameObject afterImagePrefab;
    public float afterImageInterval = 0.05f;

    // ⭐ [추가됨] 벽 통과를 위한 레이어 이름 설정
    [Header("레이어 설정 (Unity Layers 이름과 똑같이 적으세요)")]
    public string playerLayerName = "Player";
    public string wallLayerName = "Wall";

    private Rigidbody2D rb;
    private Animator anim;
    private float horizontalInput;
    private float verticalInput;

    private bool isGrounded;
    private bool isTouchingWall;
    private bool isClimbing;
    private bool isFacingRight = true;
    private float originalGravity;

    // 더블 점프 모션 중인지 체크하는 변수
    private bool isDoubleJumpingAction = false;

    // ⭐ [추가됨] 레이어 번호를 저장할 변수
    private int playerLayerIndex;
    private int wallLayerIndex;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        originalGravity = rb.gravityScale;

        // ⭐ [추가됨] 레이어 이름으로 번호 찾아오기
        playerLayerIndex = LayerMask.NameToLayer(playerLayerName);
        wallLayerIndex = LayerMask.NameToLayer(wallLayerName);
    }

    void Update()
    {
        if (isDashing) return;

        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        // 1. 점프 및 더블 점프 로직
        if (Input.GetButtonDown("Jump"))
        {
            if (isGrounded) // 지상 점프
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpPower);
                anim.SetTrigger("doJump");
                canDoubleJump = true;
            }
            else if (canDoubleJump && !isClimbing) // 공중 더블 점프
            {
                PerformDoubleJump();
            }
        }

        // 2. 대쉬 입력
        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash)
        {
            StartCoroutine(Dash());
        }

        Flip();
        CheckSurroundings();
        UpdateAnimations();
    }

    void FixedUpdate()
    {
        if (isDashing) return;

        if (isClimbing)
        {
            rb.gravityScale = 0;
            rb.velocity = new Vector2(0, verticalInput * climbSpeed);
        }
        else
        {
            // ⭐ 더블 점프 중에는 방향키로 속도를 줄이지 못하게(관성 유지) 처리
            if (!isDoubleJumpingAction)
            {
                rb.gravityScale = originalGravity;
                rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
            }
            else
            {
                // 더블 점프 중에는 중력만 적용하고 X축 속도는 건드리지 않음 (날아가는 힘 유지)
                rb.gravityScale = originalGravity;
            }
        }
    }

    // ⭐ 더블 점프 실행 함수
    void PerformDoubleJump()
    {
        canDoubleJump = false;

        float direction = isFacingRight ? 1f : -1f;

        // ⭐ [수정됨] 기존 moveSpeed * 배율 대신 'flashJumpSpeed'를 직접 대입
        // Y축 힘: 0.5f로 살짝 늘려서 체공 시간을 확보 (멀리 가려면 떠 있어야 함)
        rb.velocity = new Vector2(direction * flashJumpSpeed, doubleJumpPower * 0.5f);

        anim.SetTrigger("doDoubleJump");

        StartCoroutine(DisableGroundCheck());
    }

    IEnumerator DisableGroundCheck()
    {
        isDoubleJumpingAction = true;
        yield return new WaitForSeconds(0.25f); // 0.25초 정도로 살짝 늘림 (멀리 날아가니까)
        isDoubleJumpingAction = false;
    }

    IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;

        float grav = rb.gravityScale;
        rb.gravityScale = 0f;

        // ⭐ [추가됨] 대쉬 시작: 플레이어와 벽 사이의 충돌을 끕니다.
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, true);

        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * dashPower, 0f);
        anim.SetTrigger("doDash");

        float dashTimer = dashTime;
        while (dashTimer > 0)
        {
            if (afterImagePrefab != null)
            {
                GameObject ghost = Instantiate(afterImagePrefab);
                ghost.GetComponent<DashAfterImage>().SetAfterImage(
                    GetComponent<SpriteRenderer>().sprite,
                    transform.position,
                    transform.localScale
                );
            }

            dashTimer -= afterImageInterval;
            yield return new WaitForSeconds(afterImageInterval);
        }

        // ⭐ [추가됨] 대쉬 종료: 플레이어와 벽 사이의 충돌을 다시 켭니다.
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);

        rb.gravityScale = grav;
        isDashing = false;

        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    void CheckSurroundings()
    {
        if (isDoubleJumpingAction)
        {
            isGrounded = false;
            return;
        }

        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;
        isTouchingWall = Physics2D.OverlapCircle(wallCheck.position, 0.2f, wallLayer);

        if (isGrounded)
        {
            canDoubleJump = false;
        }

        if (isTouchingWall && !isGrounded)
        {
            isClimbing = true;
            canDoubleJump = true;
        }
        else
        {
            isClimbing = false;
        }
    }

    void UpdateAnimations()
    {
        anim.SetBool("isRunning", horizontalInput != 0 && isGrounded);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetBool("isWallClimb", isClimbing);
        anim.SetFloat("climbSpeed", Mathf.Abs(verticalInput));
        anim.SetFloat("yVelocity", rb.velocity.y);
    }

    void Flip()
    {
        if (!isClimbing && !isDashing)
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