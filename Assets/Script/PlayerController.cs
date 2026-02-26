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
    public LayerMask groundLayer;

    [Header("더블점프(플래시 점프) 설정")]
    public float doubleJumpPower = 12f;
    public float flashJumpSpeed = 20f;
    public float upJumpPower = 22f;
    private bool canDoubleJump;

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
    public float attackLungeForce = 7f;   // 2타 전진 강도 (조금 높임)
    public float lungeDuration = 0.15f;   // ⭐ 전진이 유지되는 시간
    private bool isLunging = false;       // ⭐ 현재 전진 중인지 체크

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
        if (isAnchored)
        {
            if (currentAnchor != null) transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);
            if (Input.GetAxisRaw("Vertical") < 0f) ReleaseAnchor();
            if (Input.GetKeyDown(KeyCode.E) && canBurst) StartCoroutine(EnergyBurstRoutine());
            return;
        }

        if (Input.GetKeyDown(KeyCode.F) && !isAnchored && !isGrounded)
        {
            Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
            Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, grabBoxSize, 0f, anchorLayer);
            if (hitAnchors.Length > 0) GrabAnchor(hitAnchors[0].transform);
        }

        // 에너지 폭발(E) 캔슬
        if (Input.GetKeyDown(KeyCode.E) && canBurst)
        {
            if (isAttacking) CancelAttack();
            StartCoroutine(EnergyBurstRoutine());
        }

        if (isDashing && Input.GetButtonDown("Jump")) { CancelDash(); CheckSurroundings(); }
        if (isDashing) return;

        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        // ⭐ 이동 캔슬 보정: 전진 중(isLunging)일 때는 방향키로 공격이 취소되지 않게 함
        if (isAttacking && horizontalInput != 0 && !isLunging)
        {
            CancelAttack();
        }

        // 공격 입력 로직
        if (Input.GetMouseButton(0) && !isAnchored)
        {
            float direction = isFacingRight ? 1f : -1f;

            if (!isAttacking)
            {
                isAttacking = true;
                comboStep = 1;
                rb.velocity = new Vector2(0f, rb.velocity.y); // 1타는 제자리
                anim.SetTrigger("doAttack1");
            }
            else if (isAttacking && canCombo && comboStep == 1)
            {
                canCombo = false;
                comboStep = 2;
                // ⭐ 2타: 부드러운 전진 코루틴 실행
                StartCoroutine(AttackLungeRoutine(direction));
                anim.SetTrigger("doAttack2");
            }
        }

        // 점프(Jump) 캔슬
        if (Input.GetButtonDown("Jump"))
        {
            if (isGrounded)
            {
                if (isAttacking) CancelAttack();
                rb.velocity = new Vector2(rb.velocity.x, jumpPower);
                anim.SetTrigger("doJump");
                canDoubleJump = true;
            }
            else if (canDoubleJump)
            {
                if (isAttacking) CancelAttack();
                PerformDoubleJump();
            }
        }

        // 대쉬(Dash) 캔슬
        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash)
        {
            if (isAttacking) CancelAttack();
            dashCoroutine = StartCoroutine(Dash());
        }

        if (isAttacking) return;

        Flip();
        CheckSurroundings();
        UpdateAnimations();
    }

    void FixedUpdate()
    {
        if (isAnchored) { rb.velocity = Vector2.zero; return; }

        // ⭐ 전진 중일 때는 물리 엔진이 개입하지 못하게 하여 부드러운 이동 보장
        if (isAttacking && !isLunging) return;
        if (isLunging) return; // 코루틴이 속도를 제어함

        if (isDashing) return;

        if (!isDoubleJumpingAction)
        {
            rb.gravityScale = originalGravity;
            rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
        }
        else rb.gravityScale = originalGravity;
    }

    // ⭐ 부드러운 2타 전진 코루틴
    IEnumerator AttackLungeRoutine(float direction)
    {
        isLunging = true;
        float timer = 0f;

        while (timer < lungeDuration)
        {
            // 공격 애니메이션 도중 캔슬되었다면 즉시 중단
            if (!isAttacking) break;

            // 시간에 따라 속도를 유지하며 전진 (원한다면 여기서 Lerp를 써서 감속 가능)
            rb.velocity = new Vector2(direction * attackLungeForce, rb.velocity.y);

            timer += Time.deltaTime;
            yield return null;
        }

        isLunging = false;
        // 전진이 끝나면 자연스럽게 멈춤 (마찰력을 위해 속도를 서서히 줄여도 좋음)
    }

    void CancelAttack()
    {
        isAttacking = false;
        isLunging = false; // 전진 상태도 해제
        canCombo = false;
        comboStep = 0;
        anim.ResetTrigger("doAttack1");
        anim.ResetTrigger("doAttack2");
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
    public void FinishAttack() { isAttacking = false; isLunging = false; canCombo = false; comboStep = 0; }

    IEnumerator HitStopRoutine(float duration) { Time.timeScale = 0f; yield return new WaitForSecondsRealtime(duration); Time.timeScale = 1f; }

    void CheckSurroundings()
    {
        if (isDoubleJumpingAction || isAnchored) { isGrounded = false; return; }
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;
    }

    void UpdateAnimations()
    {
        anim.SetBool("isRunning", horizontalInput != 0 && isGrounded && !isAttacking);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetFloat("yVelocity", rb.velocity.y);
    }

    void Flip()
    {
        if (!isDashing && !isAnchored && !isAttacking)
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
        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
        Gizmos.color = Color.yellow; Gizmos.DrawWireCube(boxCenter, flashBoxSize);
        Gizmos.color = Color.cyan; Gizmos.DrawWireCube(boxCenter, grabBoxSize);
        Vector2 attackBoxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Gizmos.color = Color.red; Gizmos.DrawWireCube(attackBoxCenter, attackBoxSize);
    }

    public void SetCheckpoint(Vector3 newPosition) { respawnPosition = newPosition; }
    public void TeleportToSafePosition() { transform.position = respawnPosition; rb.velocity = Vector2.zero; isDashing = false; if (isAnchored) ReleaseAnchor(); }
}