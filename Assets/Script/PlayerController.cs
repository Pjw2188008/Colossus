using UnityEngine;
using System.Collections;
using UnityEngine.Rendering.Universal;

public class PlayerController : MonoBehaviour
{
    [Header("이동 및 점프 설정")]
    public float moveSpeed = 5f;
    public float jumpPower = 15f;
    public float groundCheckDistance = 0.8f;

    [Header("더블점프(플래시 점프) 설정")]
    public float doubleJumpPower = 12f;
    public float flashJumpSpeed = 20f;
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

    [Header("랜턴 공격(Lantern) 설정")]
    public Light2D lanternLight;
    public float attackCooldown = 3.0f;

    [Space(10)]
    public float normalIntensity = 0.8f;
    public float flashIntensity = 3.5f;

    [Space(10)]
    public float normalRadius = 1.5f;
    public float flashRadius = 5.0f;
    public float lightDuration = 2.0f;

    [Header("유령 발판(Ghost) 탐지 설정")]
    public LayerMask ghostLayer;

    [Header("검은 안개(Fog) 설정")]
    public LayerMask fogLayer;

    // ⭐ [수정됨] 체크포인트(부활) 위치 저장용 변수
    private Vector3 respawnPosition;

    private bool canAttack = true;

    [Header("레이어 설정")]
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
    private bool isDoubleJumpingAction = false;

    private int playerLayerIndex;
    private int wallLayerIndex;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        originalGravity = rb.gravityScale;

        playerLayerIndex = LayerMask.NameToLayer(playerLayerName);
        wallLayerIndex = LayerMask.NameToLayer(wallLayerName);

        if (lanternLight != null)
        {
            lanternLight.intensity = normalIntensity;
            lanternLight.pointLightOuterRadius = normalRadius;
        }

        // ⭐ [추가됨] 게임 시작 시 현재 위치를 첫 부활 지점으로 설정
        respawnPosition = transform.position;
    }

    void Update()
    {
        if (isDashing) return;

        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        if (Input.GetButtonDown("Jump"))
        {
            if (isGrounded)
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpPower);
                anim.SetTrigger("doJump");
                canDoubleJump = true;
            }
            else if (canDoubleJump && !isClimbing)
            {
                PerformDoubleJump();
            }
        }

        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash)
        {
            StartCoroutine(Dash());
        }

        if (Input.GetKeyDown(KeyCode.Z) && canAttack)
        {
            StartCoroutine(LanternAttackRoutine());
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
            if (!isDoubleJumpingAction)
            {
                rb.gravityScale = originalGravity;
                rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
            }
            else
            {
                rb.gravityScale = originalGravity;
            }
        }
    }

    void PerformDoubleJump()
    {
        canDoubleJump = false;
        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * flashJumpSpeed, doubleJumpPower * 0.5f);
        anim.SetTrigger("doDoubleJump");
        StartCoroutine(DisableGroundCheck());
    }

    IEnumerator DisableGroundCheck()
    {
        isDoubleJumpingAction = true;
        yield return new WaitForSeconds(0.25f);
        isDoubleJumpingAction = false;
    }

    IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;
        float grav = rb.gravityScale;
        rb.gravityScale = 0f;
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

        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        rb.gravityScale = grav;
        isDashing = false;
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    IEnumerator LanternAttackRoutine()
    {
        canAttack = false;

        if (lanternLight != null)
        {
            lanternLight.intensity = flashIntensity;
            lanternLight.pointLightOuterRadius = flashRadius;
        }

        Collider2D[] hitGhosts = Physics2D.OverlapCircleAll(transform.position, flashRadius, ghostLayer);
        foreach (Collider2D hit in hitGhosts)
        {
            GhostPlatform ghost = hit.GetComponent<GhostPlatform>();
            if (ghost != null)
            {
                ghost.ActivatePlatform();
            }
        }

        Collider2D[] hitFogs = Physics2D.OverlapCircleAll(transform.position, flashRadius, fogLayer);
        foreach (Collider2D hit in hitFogs)
        {
            BlackFog fog = hit.GetComponent<BlackFog>();
            if (fog != null)
            {
                fog.ClearFog();
            }
        }

        yield return new WaitForSeconds(lightDuration);

        if (lanternLight != null)
        {
            lanternLight.intensity = normalIntensity;
            lanternLight.pointLightOuterRadius = normalRadius;
        }

        float remainingCooldown = Mathf.Max(0, attackCooldown - lightDuration);
        yield return new WaitForSeconds(remainingCooldown);

        canAttack = true;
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
            // 타이머 로직 삭제됨 (체크포인트 방식으로 대체)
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

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, flashRadius);
    }

    // ⭐ [추가됨] 외부(체크포인트)에서 부활 위치를 설정할 때 부르는 함수
    public void SetCheckpoint(Vector3 newPosition)
    {
        respawnPosition = newPosition;
    }

    // ⭐ [수정됨] 안개에 닿으면 지정된 체크포인트로 텔레포트 시킵니다.
    public void TeleportToSafePosition()
    {
        transform.position = respawnPosition;
        rb.velocity = Vector2.zero;
        isDashing = false;
    }
}