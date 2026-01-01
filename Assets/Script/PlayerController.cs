using UnityEngine;

using System.Collections;



public class PlayerController : MonoBehaviour

{

    [Header("이동 및 점프 설정")]

    public float moveSpeed = 5f;

    public float jumpPower = 15f;

    public float groundCheckDistance = 1.0f;



    [Header("더블점프(플래시 점프) 설정")]

    public float doubleJumpPower = 12f;       // 공중 점프 높이

    public float doubleJumpForwardBoost = 2f; // 공중 점프 시 앞으로 치고 나가는 힘 (배율)

    private bool canDoubleJump;               // 더블 점프 가능 여부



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



    private Rigidbody2D rb;

    private Animator anim;

    private float horizontalInput;

    private float verticalInput;



    private bool isGrounded;

    private bool isTouchingWall;

    private bool isClimbing;

    private bool isFacingRight = true;

    private float originalGravity;



    void Start()

    {

        rb = GetComponent<Rigidbody2D>();

        anim = GetComponent<Animator>();

        originalGravity = rb.gravityScale;

    }



    void Update()

    {

        if (isDashing) return;



        horizontalInput = Input.GetAxisRaw("Horizontal");

        verticalInput = Input.GetAxisRaw("Vertical");



        // ⭐ 1. 점프 및 더블 점프 로직

        if (Input.GetButtonDown("Jump"))

        {

            if (isGrounded) // 지상 점프

            {

                rb.velocity = new Vector2(rb.velocity.x, jumpPower);

                anim.SetTrigger("doJump");

                canDoubleJump = true; // 공중에 떴으니 더블 점프 장전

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

            rb.gravityScale = originalGravity;

            rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);

        }

    }



    // ⭐ 더블 점프 실행 함수

    void PerformDoubleJump()

    {

        canDoubleJump = false; // 한 번 쓰면 소모



        // 바라보는 방향으로 추진력 계산

        float direction = isFacingRight ? 1f : -1f;



        // 기존 속도를 무시하고 새로운 힘을 부여 (전진 배율 + 점프력)

        rb.velocity = new Vector2(direction * moveSpeed * doubleJumpForwardBoost, doubleJumpPower);



        anim.SetTrigger("doDoubleJump"); // 애니메이터 트리거 실행

    }



    IEnumerator Dash()

    {

        canDash = false;

        isDashing = true;



        float grav = rb.gravityScale;

        rb.gravityScale = 0f;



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



        rb.gravityScale = grav;

        isDashing = false;



        yield return new WaitForSeconds(dashCooldown);

        canDash = true;

    }



    void CheckSurroundings()

    {

        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);

        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;

        isTouchingWall = Physics2D.OverlapCircle(wallCheck.position, 0.2f, wallLayer);



        // 바닥에 닿으면 더블 점프 횟수 초기화

        if (isGrounded)

        {

            canDoubleJump = false;

        }



        if (isTouchingWall && !isGrounded)

        {

            isClimbing = true;

            canDoubleJump = true; // 벽 타다가 점프하면 다시 더블 점프 가능하게 설정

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



        // ⭐ [추가됨] 하강(Fall) 애니메이션 제어를 위한 속도 전달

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