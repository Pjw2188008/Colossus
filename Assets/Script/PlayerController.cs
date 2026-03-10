using UnityEngine;
using System.Collections;
using UnityEngine.Rendering.Universal;
using Cinemachine;
using Photon.Pun;

public class PlayerController : MonoBehaviourPun
{
    [Header("협동 플레이 역할 및 시각 효과")]
    public bool canUseEnergyBurst = true;
    public bool canUseAnchor = true;
    public Light2D auraLight;
    public SpriteRenderer auraSprite;     // ⭐ 추가: 빛이 겹쳐도 색이 유지되게 해주는 오라 이미지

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
    public float attackLungeForce = 7f;
    public float lungeDuration = 0.15f;
    private bool isLunging = false;

    public float missShakeForce = 0.05f;
    public float hitShakeForce = 0.3f;
    public float finishHitShakeForce = 0.6f;

    [Header("콤보 시스템 설정")]
    private int comboStep = 0;
    private bool canCombo = false;
    private bool canBurst = true;

    [Header("레이어 설정")]
    public string playerLayerName = "Player";
    public string wallLayerName = "Wall";

    [Header("카메라 시야 설정")]
    public CinemachineVirtualCamera vcam;
    public float lookDownOffset = -5f;
    public float cameraMoveSpeed = 3f;
    private CinemachineFramingTransposer framingTransposer;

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

        if (photonView.Owner != null)
        {
            bool isLightPlayer = photonView.Owner.IsMasterClient;

            // ⭐ 1. 오라 빛 + 오라 이미지(Sprite) 색상 동시 적용
            if (isLightPlayer)
            {
                if (auraLight != null) { auraLight.color = new Color(1f, 0.9f, 0.5f); auraLight.intensity = 1.2f; }
                if (auraSprite != null) auraSprite.color = new Color(1f, 0.9f, 0.3f, 0.4f); // 반투명 노란색
            }
            else
            {
                if (auraLight != null) { auraLight.color = new Color(0.6f, 0f, 1f); auraLight.intensity = 1.0f; }
                if (auraSprite != null) auraSprite.color = new Color(0.6f, 0f, 1f, 0.4f); // 반투명 보라색
            }

            if (photonView.IsMine)
            {
                if (isLightPlayer)
                {
                    canUseEnergyBurst = true;
                    canUseAnchor = false;
                }
                else
                {
                    canUseEnergyBurst = false;
                    canUseAnchor = true;
                }
            }
        }

        if (photonView.IsMine)
        {
            if (vcam == null) vcam = FindObjectOfType<CinemachineVirtualCamera>();

            if (vcam != null)
            {
                vcam.Follow = transform;
                vcam.gameObject.SetActive(true);
                framingTransposer = vcam.GetCinemachineComponent<CinemachineFramingTransposer>();
            }
        }
        else
        {
            if (vcam != null) vcam.gameObject.SetActive(false);

            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.velocity = Vector2.zero;
        }

        originalGravity = rb.gravityScale;
        playerLayerIndex = LayerMask.NameToLayer(playerLayerName);
        wallLayerIndex = LayerMask.NameToLayer(wallLayerName);

        Physics2D.IgnoreLayerCollision(playerLayerIndex, playerLayerIndex, true);

        if (burstLight != null) burstLight.intensity = 0f;
        respawnPosition = transform.position;
    }

    void Update()
    {
        if (!photonView.IsMine)
        {
            if (isAnchored && currentAnchor != null)
            {
                transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);
            }
            return;
        }

        if (framingTransposer != null)
        {
            float targetY = isAnchored ? lookDownOffset : 0f;
            framingTransposer.m_TrackedObjectOffset.y = Mathf.Lerp(framingTransposer.m_TrackedObjectOffset.y, targetY, Time.deltaTime * cameraMoveSpeed);
        }

        if (isAnchored)
        {
            if (currentAnchor != null) transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);
            if (Input.GetAxisRaw("Vertical") < 0f) ReleaseAnchor();

            if (canUseEnergyBurst && Input.GetKeyDown(KeyCode.E) && canBurst) StartCoroutine(EnergyBurstRoutine());
            return;
        }

        if (canUseAnchor && Input.GetKeyDown(KeyCode.F) && !isAnchored && !isGrounded)
        {
            Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
            Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, grabBoxSize, 0f, anchorLayer);
            if (hitAnchors.Length > 0) GrabAnchor(hitAnchors[0].transform);
        }

        if (canUseEnergyBurst && Input.GetKeyDown(KeyCode.E) && canBurst)
        {
            if (isAttacking) CancelAttack();
            StartCoroutine(EnergyBurstRoutine());
        }

        if (isDashing && Input.GetButtonDown("Jump")) { CancelDash(); CheckSurroundings(); }
        if (isDashing) return;

        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        if (isAttacking && horizontalInput != 0 && !isLunging && canCombo && !Input.GetMouseButton(0))
        {
            CancelAttack();
        }

        if (Input.GetMouseButton(0) && !isAnchored)
        {
            HandleAttackInput();
        }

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

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!photonView.IsMine) return;

        if (((1 << collision.gameObject.layer) & fogLayer) != 0)
        {
            TeleportToSafePosition();
        }
    }

    void HandleAttackInput()
    {
        float direction = isFacingRight ? 1f : -1f;

        if (!isAttacking)
        {
            isAttacking = true;
            comboStep = 1;
            canCombo = false;
            rb.velocity = new Vector2(0f, rb.velocity.y);

            anim.ResetTrigger("doAttack2");
            anim.ResetTrigger("doAttack3");
            anim.SetTrigger("doAttack1");

            if (impulseSource != null) impulseSource.GenerateImpulse(missShakeForce);
        }
        else if (canCombo)
        {
            if (comboStep == 1)
            {
                canCombo = false;
                comboStep = 2;
                StartCoroutine(AttackLungeRoutine(direction));

                anim.ResetTrigger("doAttack1");
                anim.ResetTrigger("doAttack3");
                anim.SetTrigger("doAttack2");

                if (impulseSource != null) impulseSource.GenerateImpulse(missShakeForce);
            }
            else if (comboStep == 2)
            {
                canCombo = false;
                comboStep = 3;
                rb.velocity = new Vector2(0f, rb.velocity.y);

                anim.ResetTrigger("doAttack1");
                anim.ResetTrigger("doAttack2");
                anim.SetTrigger("doAttack3");

                if (impulseSource != null) impulseSource.GenerateImpulse(missShakeForce * 1.5f);
            }
        }
    }

    void FixedUpdate()
    {
        if (!photonView.IsMine) return;

        if (isAnchored) { rb.velocity = Vector2.zero; return; }
        if (isAttacking && !isLunging) return;
        if (isLunging) return;
        if (isDashing) return;

        if (!isDoubleJumpingAction)
        {
            rb.gravityScale = originalGravity;
            rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
        }
        else rb.gravityScale = originalGravity;
    }

    IEnumerator AttackLungeRoutine(float direction)
    {
        isLunging = true;
        float timer = 0f;
        while (timer < lungeDuration && isAttacking)
        {
            rb.velocity = new Vector2(direction * attackLungeForce, rb.velocity.y);
            timer += Time.deltaTime;
            yield return null;
        }
        isLunging = false;
    }

    void CancelAttack()
    {
        isAttacking = false;
        isLunging = false;
        canCombo = false;
        comboStep = 0;
        anim.ResetTrigger("doAttack1");
        anim.ResetTrigger("doAttack2");
        anim.ResetTrigger("doAttack3");
    }

    void PerformDoubleJump()
    {
        canDoubleJump = false;
        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * flashJumpSpeed, doubleJumpPower * 0.5f);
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

    // ⭐ 2. 빛의 파동 로직: 시각 효과를 모든 플레이어에게 뿌리도록 변경
    IEnumerator EnergyBurstRoutine()
    {
        canBurst = false;

        // 내 화면에서만 켜지던 걸 지우고, 모두에게 불을 켜라고 무전(RPC)을 쏩니다!
        photonView.RPC("SyncBurstVisual", RpcTarget.All);

        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;

        Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, anchorLayer);
        foreach (Collider2D hit in hitAnchors)
        {
            MovingAnchor anchor = hit.GetComponent<MovingAnchor>();
            if (anchor != null && anchor.photonView != null)
                anchor.photonView.RPC("ActivateAnchor", RpcTarget.All);
        }

        Collider2D[] hitGhosts = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, ghostLayer);
        foreach (Collider2D hit in hitGhosts)
        {
            GhostPlatform ghost = hit.GetComponent<GhostPlatform>();
            if (ghost != null && ghost.photonView != null)
                ghost.photonView.RPC("ActivatePlatform", RpcTarget.All);
        }

        Collider2D[] hitFogs = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, fogLayer);
        foreach (Collider2D hit in hitFogs)
        {
            BlackFog fog = hit.GetComponent<BlackFog>();
            if (fog != null && fog.photonView != null)
                fog.photonView.RPC("ClearFog", RpcTarget.All);
        }

        yield return new WaitForSeconds(burstCooldown);
        canBurst = true;
    }

    // ⭐ 3. 모두의 화면에서 빛이 확산되도록 하는 RPC 코루틴
    [PunRPC]
    void SyncBurstVisual()
    {
        StartCoroutine(BurstVisualCoroutine());
    }

    IEnumerator BurstVisualCoroutine()
    {
        if (burstLight != null)
        {
            burstLight.intensity = flashIntensity;
            burstLight.pointLightOuterRadius = flashRadius;
        }

        yield return new WaitForSeconds(burstDuration);

        if (burstLight != null)
        {
            burstLight.intensity = 0f;
        }
    }

    void GrabAnchor(Transform anchorTransform)
    {
        PhotonView anchorPV = anchorTransform.GetComponent<PhotonView>();

        if (anchorPV != null)
        {
            photonView.RPC("SyncGrabAnchor", RpcTarget.All, anchorPV.ViewID);
        }
        else
        {
            SyncGrabAnchorLocal(anchorTransform);
        }
    }

    [PunRPC]
    void SyncGrabAnchor(int anchorViewID)
    {
        PhotonView anchorPV = PhotonView.Find(anchorViewID);
        if (anchorPV != null)
        {
            SyncGrabAnchorLocal(anchorPV.transform);
        }
    }

    void SyncGrabAnchorLocal(Transform anchor)
    {
        isAnchored = true;
        currentAnchor = anchor;
        if (isDashing) CancelDash();
        rb.velocity = Vector2.zero;
        rb.gravityScale = 0f;
        canDoubleJump = true;
    }

    void ReleaseAnchor()
    {
        photonView.RPC("SyncReleaseAnchor", RpcTarget.All);
    }

    [PunRPC]
    void SyncReleaseAnchor()
    {
        isAnchored = false;
        currentAnchor = null;
        rb.gravityScale = originalGravity;
    }

    public void EnableCombo() { canCombo = true; }
    public void FinishAttack() { isAttacking = false; isLunging = false; canCombo = false; comboStep = 0; }

    public void TriggerAttack()
    {
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Collider2D[] hitEnemies = Physics2D.OverlapBoxAll(boxCenter, attackBoxSize, 0f, enemyLayer);

        if (hitEnemies.Length > 0)
        {
            if (impulseSource != null)
            {
                float force = (comboStep == 3) ? finishHitShakeForce : hitShakeForce;
                float direction = isFacingRight ? 1f : -1f;
                impulseSource.GenerateImpulse(new Vector3(direction * force, 0f, 0f));
            }

            foreach (Collider2D enemy in hitEnemies)
            {
                DummyEnemy dummy = enemy.GetComponent<DummyEnemy>();
                if (dummy != null)
                {
                    dummy.TakeDamage(5);
                }
            }
            StartCoroutine(HitStopRoutine(0.15f));
        }
    }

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

    public void SetCheckpoint(Vector3 newPosition)
    {
        respawnPosition = new Vector3(newPosition.x, newPosition.y, 0f);
    }

    public void TeleportToSafePosition()
    {
        Checkpoint[] allCheckpoints = FindObjectsOfType<Checkpoint>();

        Vector3 targetPos = respawnPosition;
        float minDistance = Mathf.Infinity;

        foreach (Checkpoint cp in allCheckpoints)
        {
            float distance = Vector2.Distance(transform.position, cp.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                targetPos = cp.transform.position;
            }
        }

        respawnPosition = new Vector3(targetPos.x, targetPos.y, 0f);

        transform.position = respawnPosition;
        if (rb != null) rb.velocity = Vector2.zero;

        photonView.RPC("SyncTeleport", RpcTarget.All, respawnPosition);
    }

    [PunRPC]
    void SyncTeleport(Vector3 targetPos)
    {
        gameObject.SetActive(true);
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = true;
        if (anim != null) anim.enabled = true;

        Vector3 fixedPos = new Vector3(targetPos.x, targetPos.y, 0f);
        transform.position = fixedPos;

        if (photonView.IsMine && vcam != null)
        {
            vcam.OnTargetObjectWarped(transform, fixedPos - transform.position);
        }

        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            if (!photonView.IsMine)
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
            }
        }

        if (isAnchored) ReleaseAnchor();
        isDashing = false;
    }
}