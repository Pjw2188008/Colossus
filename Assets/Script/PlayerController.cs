using UnityEngine;
using System.Collections;
// ⭐ [필수] URP 조명을 제어하기 위해 꼭 필요합니다!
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

    // ⭐ [수정됨] 랜턴(등불) 공격 설정
    [Header("랜턴 공격(Lantern) 설정")]
    public Light2D lanternLight;       // 여기에 캐릭터 자식으로 만든 Light 2D를 넣으세요
    public float attackCooldown = 3.0f; // 쿨타임 (빛 유지 시간보다 길어야 자연스럽습니다)

    [Space(10)]
    public float normalIntensity = 0.8f; // 평소 밝기
    public float flashIntensity = 3.5f;  // 공격 시 밝기 (눈부심!)

    [Space(10)]
    public float normalRadius = 1.5f;    // 평소 범위 (발밑만)
    public float flashRadius = 5.0f;     // 공격 범위 (화면 덮을 정도)

    // ⭐ [변경] n초 지속을 위한 변수 (기본 2초로 설정)
    public float lightDuration = 2.0f;   // 빛이 유지되는 시간 (초)

    private bool canAttack = true;       // 공격 가능 상태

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

        // ⭐ 시작할 때 랜턴을 '평소 상태'로 초기화
        if (lanternLight != null)
        {
            lanternLight.intensity = normalIntensity;
            lanternLight.pointLightOuterRadius = normalRadius;
        }
    }

    void Update()
    {
        if (isDashing) return;

        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        // 1. 점프 로직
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

        // 2. 대쉬 입력
        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash)
        {
            StartCoroutine(Dash());
        }

        // ⭐ 3. 랜턴 공격 입력 (Z키)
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

    // ⭐ [수정됨] N초 지속 랜턴 기능
    IEnumerator LanternAttackRoutine()
    {
        canAttack = false; // 1. 쿨타임 시작 (공격 불가)

        if (lanternLight != null)
        {
            // 2. 폭발 시작! (크고 밝게)
            lanternLight.intensity = flashIntensity;
            lanternLight.pointLightOuterRadius = flashRadius;
        }

        // 3. ⭐ [핵심] 설정한 시간(lightDuration)만큼 대기 (유지)
        yield return new WaitForSeconds(lightDuration);

        if (lanternLight != null)
        {
            // 4. 시간이 지나면 원래대로 복구 (작고 은은하게)
            lanternLight.intensity = normalIntensity;
            lanternLight.pointLightOuterRadius = normalRadius;
        }

        // 5. 남은 쿨타임 대기
        // (전체 쿨타임 - 이미 빛이 켜져있던 시간) 만큼만 더 기다림
        float remainingCooldown = Mathf.Max(0, attackCooldown - lightDuration);
        yield return new WaitForSeconds(remainingCooldown);

        canAttack = true; // 6. 다시 공격 가능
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

        if (isGrounded) canDoubleJump = false;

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