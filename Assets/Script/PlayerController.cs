using UnityEngine;
using System.Collections;
using UnityEngine.Rendering.Universal;
using Cinemachine;

public class PlayerController : MonoBehaviour
{
    [Header("이동 및 점프 설정")]
    public float moveSpeed = 5f;
    public float jumpPower = 15f;
    public float groundCheckDistance = 0.8f;

    [Header("더블점프(플래시 점프) 설정")]
    public float doubleJumpPower = 12f;
    public float flashJumpSpeed = 20f;
    public float upJumpPower = 22f;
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
    private Coroutine dashCoroutine;

    [Header("잔상(AfterImage) 설정")]
    public GameObject afterImagePrefab;
    public float afterImageInterval = 0.05f;

    [Header("에너지 폭발 기믹(E키) 설정")]
    public Light2D burstLight;
    public float burstCooldown = 3.0f;
    public float flashIntensity = 5.0f;
    public float flashRadius = 6.0f;
    public float burstDuration = 0.2f;

    [Header("상호작용 판정 설정 (직사각형)")]
    public Vector2 interactionOffset = new Vector2(0f, 0.5f);
    public Vector2 flashBoxSize = new Vector2(10f, 6f);
    public Vector2 grabBoxSize = new Vector2(2f, 3f);

    [Header("유령 발판(Ghost) 탐지 설정")]
    public LayerMask ghostLayer;

    [Header("검은 안개(Fog) 설정")]
    public LayerMask fogLayer;
    private Vector3 respawnPosition;

    [Header("닻(Anchor) 설정 - F키")]
    public LayerMask anchorLayer;
    public float anchorYOffset = -1.0f;
    private bool isAnchored = false;
    private Transform currentAnchor;

    [Header("검 공격(Attack) 설정 - 좌클릭")]
    public Vector2 attackBoxSize = new Vector2(2.5f, 2f);
    public Vector2 attackOffset = new Vector2(1f, 0.5f);
    public LayerMask enemyLayer;
    private bool isAttacking = false;

    [Header("콤보 시스템 설정")]
    private int comboStep = 0;
    private bool canCombo = false;

    private bool canBurst = true;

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

    private CinemachineImpulseSource impulseSource;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        impulseSource = GetComponent<CinemachineImpulseSource>();

        originalGravity = rb.gravityScale;
        playerLayerIndex = LayerMask.NameToLayer(playerLayerName);
        wallLayerIndex = LayerMask.NameToLayer(wallLayerName);

        if (burstLight != null) burstLight.intensity = 0f;
        respawnPosition = transform.position;
    }

    void Update()
    {
        // 닻에 매달려 있을 때
        if (isAnchored)
        {
            if (currentAnchor != null) transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);
            if (Input.GetAxisRaw("Vertical") < 0f) ReleaseAnchor();
            if (Input.GetKeyDown(KeyCode.E) && canBurst) StartCoroutine(EnergyBurstRoutine());
            return;
        }

        // F키 상호작용
        if (Input.GetKeyDown(KeyCode.F) && !isAnchored && !isGrounded)
        {
            Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
            Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, grabBoxSize, 0f, anchorLayer);
            if (hitAnchors.Length > 0) GrabAnchor(hitAnchors[0].transform);
        }

        // ⭐ [수정됨] 대쉬 중에도 E키 입력을 받을 수 있도록 순서 변경
        if (Input.GetKeyDown(KeyCode.E) && canBurst && !isAttacking)
        {
            StartCoroutine(EnergyBurstRoutine());
        }

        // 대쉬 중 점프하면 대쉬 취소
        if (isDashing && Input.GetButtonDown("Jump")) { CancelDash(); CheckSurroundings(); }

        // 대쉬 중일 때는 이동 입력 무시 (하지만 위에서 E키는 이미 체크함)
        if (isDashing) return;

        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        // 공격 (좌클릭)
        if (Input.GetMouseButton(0) && !isAnchored)
        {
            if (!isAttacking)
            {
                isAttacking = true;
                comboStep = 1;
                anim.SetTrigger("doAttack1");
            }
            else if (isAttacking && canCombo && comboStep == 1)
            {
                canCombo = false;
                comboStep = 2;
                anim.SetTrigger("doAttack2");
            }
        }

        // 점프 및 플래시 점프
        if (Input.GetButtonDown("Jump") && !isAttacking)
        {
            if (isGrounded)
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpPower);
                anim.SetTrigger("doJump");
                canDoubleJump = true;
            }
            else if (canDoubleJump && !isClimbing) PerformDoubleJump();
        }

        // 대쉬 시작 (Shift)
        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash && !isAttacking)
        {
            dashCoroutine = StartCoroutine(Dash());
        }

        Flip();
        CheckSurroundings();
        UpdateAnimations();
    }

    void FixedUpdate()
    {
        if (isAnchored) { rb.velocity = Vector2.zero; return; }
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
            else rb.gravityScale = originalGravity;
        }
    }

    void PerformDoubleJump()
    {
        canDoubleJump = false;
        if (verticalInput > 0f) rb.velocity = new Vector2(rb.velocity.x, upJumpPower);
        else
        {
            float direction = isFacingRight ? 1f : -1f;
            rb.velocity = new Vector2(direction * flashJumpSpeed, doubleJumpPower * 0.5f);
        }
        anim.SetTrigger("doDoubleJump");
        StartCoroutine(DisableGroundCheck());
    }

    IEnumerator DisableGroundCheck() { isDoubleJumpingAction = true; yield return new WaitForSeconds(0.25f); isDoubleJumpingAction = false; }

    IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;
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
                ghost.GetComponent<DashAfterImage>().SetAfterImage(GetComponent<SpriteRenderer>().sprite, transform.position, transform.localScale);
            }
            dashTimer -= afterImageInterval;
            yield return new WaitForSeconds(afterImageInterval);
        }
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        rb.gravityScale = originalGravity;
        isDashing = false;
        StartCoroutine(DashCooldownRoutine());
    }

    void CancelDash() { if (dashCoroutine != null) StopCoroutine(dashCoroutine); isDashing = false; rb.gravityScale = originalGravity; Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false); StartCoroutine(DashCooldownRoutine()); }
    IEnumerator DashCooldownRoutine() { yield return new WaitForSeconds(dashCooldown); canDash = true; }

    IEnumerator EnergyBurstRoutine()
    {
        canBurst = false;

        // 살짝 흔들림 (0.3 세기)
        if (impulseSource != null) impulseSource.GenerateImpulse(0.3f);

        if (burstLight != null) { burstLight.intensity = flashIntensity; burstLight.pointLightOuterRadius = flashRadius; }

        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
        Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, anchorLayer);
        foreach (Collider2D hit in hitAnchors) { MovingAnchor anchor = hit.GetComponent<MovingAnchor>(); if (anchor != null) anchor.ActivateAnchor(); }
        Collider2D[] hitGhosts = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, ghostLayer);
        foreach (Collider2D hit in hitGhosts) { GhostPlatform ghost = hit.GetComponent<GhostPlatform>(); if (ghost != null) ghost.ActivatePlatform(); }
        Collider2D[] hitFogs = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, fogLayer);
        foreach (Collider2D hit in hitFogs) { BlackFog fog = hit.GetComponent<BlackFog>(); if (fog != null) fog.ClearFog(); }

        yield return new WaitForSeconds(burstDuration);
        if (burstLight != null) burstLight.intensity = 0f;
        yield return new WaitForSeconds(burstCooldown - burstDuration);
        canBurst = true;
    }

    void GrabAnchor(Transform anchorTransform) { isAnchored = true; currentAnchor = anchorTransform; if (isDashing) CancelDash(); rb.velocity = Vector2.zero; rb.gravityScale = 0f; canDoubleJump = true; }
    void ReleaseAnchor() { isAnchored = false; currentAnchor = null; rb.gravityScale = originalGravity; }

    public void TriggerAttack()
    {
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Collider2D[] hitEnemies = Physics2D.OverlapBoxAll(boxCenter, attackBoxSize, 0f, enemyLayer);

        foreach (Collider2D enemy in hitEnemies)
        {
            DummyEnemy dummy = enemy.GetComponent<DummyEnemy>();
            if (dummy != null)
            {
                dummy.TakeDamage(5);
                if (impulseSource != null) impulseSource.GenerateImpulse(0.1f);
            }
            StartCoroutine(HitStopRoutine(0.15f));
        }
    }

    public void EnableCombo() { canCombo = true; }
    public void FinishAttack() { isAttacking = false; canCombo = false; comboStep = 0; }

    IEnumerator HitStopRoutine(float duration) { Time.timeScale = 0f; yield return new WaitForSecondsRealtime(duration); Time.timeScale = 1f; }

    void CheckSurroundings()
    {
        if (isDoubleJumpingAction || isAnchored) { isGrounded = false; return; }
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;
        isTouchingWall = Physics2D.OverlapCircle(wallCheck.position, 0.2f, wallLayer);
        if (isGrounded) canDoubleJump = false;
        if (isTouchingWall && !isGrounded) { isClimbing = true; canDoubleJump = true; }
        else isClimbing = false;
    }

    void UpdateAnimations()
    {
        anim.SetBool("isRunning", horizontalInput != 0 && isGrounded && !isAttacking);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetBool("isWallClimb", isClimbing);
        anim.SetFloat("yVelocity", rb.velocity.y);
    }

    void Flip()
    {
        if (!isClimbing && !isDashing && !isAnchored)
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
        Gizmos.color = Color.green; Gizmos.DrawLine(transform.position, transform.position + Vector3.down * groundCheckDistance);
        if (wallCheck != null) { Gizmos.color = Color.red; Gizmos.DrawWireSphere(wallCheck.position, 0.2f); }
        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
        Gizmos.color = Color.yellow; Gizmos.DrawWireCube(boxCenter, flashBoxSize);
        Gizmos.color = Color.cyan; Gizmos.DrawWireCube(boxCenter, grabBoxSize);
        Vector2 attackBoxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Gizmos.color = Color.red; Gizmos.DrawWireCube(attackBoxCenter, attackBoxSize);
    }

    public void SetCheckpoint(Vector3 newPosition) { respawnPosition = newPosition; }
    public void TeleportToSafePosition() { transform.position = respawnPosition; rb.velocity = Vector2.zero; isDashing = false; if (isAnchored) ReleaseAnchor(); }
}