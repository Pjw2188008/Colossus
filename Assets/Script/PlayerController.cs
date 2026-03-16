using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using Cinemachine;
using Photon.Pun;

public class PlayerController : MonoBehaviourPun
{
    [Header("협동 플레이 역할 및 시각 효과")]
    public bool canUseEnergyBurst = true;
    public bool canUseAnchor = true;

    public Light2D auraLight;
    public SpriteRenderer auraSprite;

    [Header("UI 설정")]
    public Text playerNameText;
    private Vector3 originalTextScale;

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

    [Header("그림자 구속(Q키) 설정")]
    public float bindCooldown = 8.0f;
    public float bindDuration = 2.5f;
    public Vector2 bindBoxSize = new Vector2(5f, 3f);
    public Vector2 bindOffset = new Vector2(2.5f, 0.5f);
    private bool canBind = true;

    // ⭐ 그림자 교환 스킬 설정 추가
    [Header("그림자 교환(Q+W) 설정")]
    public float swapCooldown = 15.0f; // 엄청난 사기 스킬이므로 쿨타임을 길게 줍니다.
    private bool canSwap = true;
    private bool isSwapUsed = false;   // Q를 누른 상태에서 교환을 썼는지 기억하는 변수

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

            if (playerNameText != null)
            {
                originalTextScale = playerNameText.transform.localScale;

                if (isLightPlayer)
                {
                    playerNameText.text = "플레이어 1";
                    playerNameText.color = Color.yellow;
                }
                else
                {
                    playerNameText.text = "플레이어 2";
                    playerNameText.color = new Color(0.8f, 0.4f, 1f);
                }
            }

            if (isLightPlayer)
            {
                if (auraLight != null)
                {
                    auraLight.color = new Color(1f, 0.9f, 0.5f);
                    auraLight.intensity = 0.6f;
                    auraLight.pointLightOuterRadius = 3.5f;
                }
                if (auraSprite != null)
                {
                    auraSprite.color = new Color(1f, 0.85f, 0.2f, 0.6f);
                    auraSprite.transform.localScale = new Vector3(2.5f, 2.5f, 1f);
                }
            }
            else
            {
                if (auraLight != null)
                {
                    auraLight.color = new Color(0.7f, 0f, 1f);
                    auraLight.intensity = 0.6f;
                    auraLight.pointLightOuterRadius = 3.5f;
                }
                if (auraSprite != null)
                {
                    auraSprite.color = new Color(0.6f, 0.1f, 1f, 0.6f);
                    auraSprite.transform.localScale = new Vector3(2.5f, 2.5f, 1f);
                }
            }

            if (photonView.IsMine)
            {
                if (isLightPlayer)
                {
                    canUseEnergyBurst = true;
                    canUseAnchor = true;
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
        if (playerNameText != null)
        {
            Vector3 textScale = originalTextScale;
            textScale.x = transform.localScale.x > 0 ? Mathf.Abs(originalTextScale.x) : -Mathf.Abs(originalTextScale.x);
            playerNameText.transform.localScale = textScale;
        }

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

        // ⭐ 핵심 수정: 어둠 플레이어 전용 Q(구속)와 Q+W(교환) 로직
        if (!canUseEnergyBurst && !isAttacking && !isDashing)
        {
            // 1. Q를 누르고 있는 상태에서 W를 눌렀을 때 (그림자 교환)
            if (Input.GetKey(KeyCode.Q))
            {
                if (Input.GetKeyDown(KeyCode.W) && canSwap)
                {
                    isSwapUsed = true; // 스왑을 사용했다고 표시
                    TryShadowSwap();
                }
            }

            // 2. Q에서 손을 뗄 때 (그림자 구속)
            if (Input.GetKeyUp(KeyCode.Q))
            {
                // Q+W를 눌러서 스왑을 한 적이 없다면, 원래대로 구속 스킬 발동!
                if (!isSwapUsed && canBind)
                {
                    TryShadowBind();
                }

                // 다시 초기화
                isSwapUsed = false;
            }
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

    // ⭐ 추가됨: 그림자 교환(Q+W) 시도 함수
    void TryShadowSwap()
    {
        StartCoroutine(SwapCooldownRoutine());

        // 1. 방에 있는 모든 플레이어 중 방장(빛 플레이어 1)을 찾습니다.
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        PlayerController lightPlayer = null;

        foreach (var p in allPlayers)
        {
            if (p.photonView.Owner.IsMasterClient)
            {
                lightPlayer = p;
                break;
            }
        }

        // 2. 빛 플레이어를 찾았다면 서로의 고유 번호(ViewID)를 담아서 무전을 쏩니다!
        if (lightPlayer != null)
        {
            photonView.RPC("SyncShadowSwap", RpcTarget.All, photonView.ViewID, lightPlayer.photonView.ViewID);
        }
    }

    IEnumerator SwapCooldownRoutine()
    {
        canSwap = false;
        yield return new WaitForSeconds(swapCooldown);
        canSwap = true;
    }

    // ⭐ 추가됨: 모두의 화면에서 두 캐릭터의 위치를 순간이동 시키는 RPC
    [PunRPC]
    void SyncShadowSwap(int darkPlayerID, int lightPlayerID)
    {
        PhotonView darkPV = PhotonView.Find(darkPlayerID);
        PhotonView lightPV = PhotonView.Find(lightPlayerID);

        if (darkPV != null && lightPV != null)
        {
            // 각자의 현재 위치 저장
            Vector3 darkPos = darkPV.transform.position;
            Vector3 lightPos = lightPV.transform.position;

            // 서로의 위치로 텔레포트!
            darkPV.transform.position = lightPos;
            lightPV.transform.position = darkPos;

            // 카메라가 훅! 날아가지 않게 자연스럽게 화면 텔레포트 처리
            if (darkPV.IsMine)
            {
                PlayerController pc = darkPV.GetComponent<PlayerController>();
                if (pc.vcam != null) pc.vcam.OnTargetObjectWarped(darkPV.transform, lightPos - darkPos);
            }
            if (lightPV.IsMine)
            {
                PlayerController pc = lightPV.GetComponent<PlayerController>();
                if (pc.vcam != null) pc.vcam.OnTargetObjectWarped(lightPV.transform, darkPos - lightPos);
            }

            Debug.Log("<color=magenta>그림자 교환 발동! 플레이어 1과 2의 위치가 바뀌었습니다.</color>");
        }
    }

    void TryShadowBind()
    {
        StartCoroutine(BindCooldownRoutine());

        photonView.RPC("SyncShadowBindVisual", RpcTarget.All);

        float direction = isFacingRight ? 1f : -1f;
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(bindOffset.x * direction, bindOffset.y);

        Collider2D hitEnemy = Physics2D.OverlapBox(boxCenter, bindBoxSize, 0f, enemyLayer);

        if (hitEnemy != null)
        {
            PhotonView enemyPV = hitEnemy.GetComponent<PhotonView>();
            if (enemyPV != null)
            {
                photonView.RPC("SyncShadowBind", RpcTarget.All, enemyPV.ViewID, bindDuration, hitEnemy.transform.position);
            }
        }
    }

    IEnumerator BindCooldownRoutine()
    {
        canBind = false;
        yield return new WaitForSeconds(bindCooldown);
        canBind = true;
    }

    [PunRPC]
    void SyncShadowBindVisual()
    {
        StartCoroutine(ShadowBindVisualRoutine());
    }

    IEnumerator ShadowBindVisualRoutine()
    {
        float origLightRadius = auraLight != null ? auraLight.pointLightOuterRadius : 3.5f;
        float origLightInt = auraLight != null ? auraLight.intensity : 0.6f;
        Vector3 origSpriteScale = auraSprite != null ? auraSprite.transform.localScale : new Vector3(2.5f, 2.5f, 1f);

        float burstRadius = flashRadius * 1.5f;

        if (auraLight != null)
        {
            auraLight.pointLightOuterRadius = burstRadius;
            auraLight.intensity = flashIntensity * 1.5f;
        }

        if (auraSprite != null)
        {
            auraSprite.transform.localScale = new Vector3(burstRadius, burstRadius, 1f);
            auraSprite.color = new Color(0.1f, 0f, 0.2f, 0.95f);
        }

        yield return new WaitForSeconds(burstDuration);

        if (auraLight != null)
        {
            auraLight.pointLightOuterRadius = origLightRadius;
            auraLight.intensity = origLightInt;
        }

        if (auraSprite != null)
        {
            auraSprite.transform.localScale = origSpriteScale;
            auraSprite.color = new Color(0.6f, 0.1f, 1f, 0.6f);
        }
    }

    [PunRPC]
    void SyncShadowBind(int enemyViewID, float duration, Vector3 exactPos)
    {
        PhotonView enemyPV = PhotonView.Find(enemyViewID);
        if (enemyPV != null)
        {
            DummyEnemy dummy = enemyPV.GetComponent<DummyEnemy>();
            if (dummy != null)
            {
                dummy.ApplyBind(duration, exactPos);
            }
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

    IEnumerator EnergyBurstRoutine()
    {
        canBurst = false;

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
        if (!photonView.IsMine) return;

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

            List<DummyEnemy> alreadyHitEnemies = new List<DummyEnemy>();

            foreach (Collider2D enemy in hitEnemies)
            {
                DummyEnemy dummy = enemy.GetComponent<DummyEnemy>();

                if (dummy != null && !alreadyHitEnemies.Contains(dummy))
                {
                    dummy.TakeDamage(5);
                    alreadyHitEnemies.Add(dummy);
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

        Gizmos.color = Color.magenta;
        Vector2 bindBoxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? bindOffset.x : -bindOffset.x, bindOffset.y);
        Gizmos.DrawWireCube(bindBoxCenter, bindBoxSize);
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