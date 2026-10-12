using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using Cinemachine;

// Inspector 설정과 프레임 갱신은 이 파일에 유지합니다.
// 전투, 스킬, 체력, 닻, 순간이동 구현은 PlayerController.*.cs에 나눕니다.
public partial class PlayerController : MonoBehaviourPun
{
    [Header("체력 시스템")]
    public int maxHealth = 100;
    public int currentHealth;
    public float hitCooldownTime = 1.0f;
    private bool isHitCooldown = false;
    public bool isDead = false;
    [Header("협동 플레이 역할 및 시각 효과")]
    public bool canUseEnergyBurst = true;
    public bool canUseAnchor = true;
    public AnimatorOverrideController player1Animator;
    public AnimatorOverrideController player2Animator;
    public Light2D auraLight;
    public SpriteRenderer auraSprite;
    [Header("UI 설정")]
    public Text playerNameText;
    private Vector3 originalTextScale;
    // HP 슬라이더 (체력바)
    public Slider hpSlider;
    private Vector3 originalHpBarScale;
    // ==========================================
    // 스킬 설정 모음
    // ==========================================
    [Header("빛의 궁극기 (E + 좌클릭)")]
    public GameObject ultimateSwordPrefab;
    public int ultimateSwordCount = 5;
    public float ultimateCooldown = 20.0f;
    public Transform[] swordSpawnPoints;
    private bool canUltimate = true;
    private bool isUltimateSummoned = false;
    private List<GameObject> summonedSwords = new List<GameObject>();
    [Header("그림자 발도 (Q + 좌클릭)")]
    public float iaijutsuCooldown = 5.0f;
    public float iaijutsuPrepTime = 0.3f;
    public float iaijutsuDashPower = 40f;
    [Range(0.05f, 0.5f)]
    public float iaijutsuDuration = 0.15f;
    public int iaijutsuDamage = 40;
    public GameObject iaijutsuEffectPrefab;
    public float iaijutsuYOffset = 1.0f;
    public float iaijutsuHitboxHeight = 3.0f;
    public float iaijutsuExtraWidth = 2.0f;
    private bool canIaijutsu = true;
    private bool isIaijutsu = false;
    [Header("빛의 보호막 / 그림자 잠행 (E/Q + 우클릭)")]
    public float invincibleCooldown = 12.0f;
    public float invincibleDuration = 2.0f;
    public GameObject lightInvincibleVFX;
    public GameObject darkInvincibleVFX;
    private GameObject currentInvincibleVFX;
    public bool isInvincible = false;
    private bool canInvincible = true;
    [Header("빛의 체공 (G키 꾹 유지)")]
    public float hoverMaxTime = 2.0f;
    public bool isHovering = false;
    private float currentHoverTime;
    [Header("그림자 구속(Q키) 설정")]
    public float bindCooldown = 8.0f;
    public float bindDuration = 2.5f;
    public float bindCastDelay = 0.5f;
    public Vector2 bindBoxSize = new Vector2(5f, 3f);
    public Vector2 bindOffset = new Vector2(2.5f, 0.5f);
    public LayerMask bindableLayer;
    private bool canBind = true;
    private bool isQSkillUsed = false;
    [Header("에너지 폭발 기믹(E키) 설정")]
    public Light2D burstLight;
    public float burstCooldown = 3.0f;
    public float burstDuration = 0.2f;
    public float flashIntensity = 5.0f;
    public float flashRadius = 6.0f;
    public float burstChargeTime = 0.2f;
    public float burstRecoveryTime = 0.2f;
    private bool isESkillUsed = false;
    private bool isBursting = false;
    [Header("그림자 교환(Q+R) 설정")]
    public float swapCooldown = 15.0f;
    private bool canSwap = true;
    // ==========================================
    [Header("이동 및 점프 설정")]
    public float moveSpeed = 5f;
    public float jumpPower = 15f;
    public float groundCheckDistance = 0.8f;
    public LayerMask groundLayer;
    [Header("특수 점프 설정 (플래시 / 수직 점프)")]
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
    public bool isAnchored = false;
    private Transform currentAnchor;
    [Header("검 공격(Attack) 설정 - 좌클릭 (단타)")]
    public int attackDamage = 10;
    public float attackCooldown = 0.4f;
    private float nextAttackTime = 0f;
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
    private bool canBurst = true;
    [Header("사운드 설정")]
    public AudioClip hitSoundClip; // 타격음 (적을 맞췄을 때)
    public AudioClip attackSoundClip; // 공격음 (무기를 허공에 휘두를 때)
    private AudioSource audioSource;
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
    public bool isFacingRight = true;
    private float originalGravity;
    private bool isDoubleJumpingAction = false;
    private int playerLayerIndex;
    private int wallLayerIndex;
    private CinemachineImpulseSource impulseSource;
    private Collider2D playerCollider;
    private GameObject currentOneWayPlatform;
    private Coroutine followCameraCoroutine;
    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        impulseSource = GetComponent<CinemachineImpulseSource>();
        playerCollider = GetComponent<Collider2D>();
        // 오디오 소스 가져오기 (없으면 자동 추가)
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        currentHealth = maxHealth;
        currentHoverTime = hoverMaxTime;
        isDead = false;
        if (hpSlider != null)
        {
            hpSlider.maxValue = maxHealth;
            hpSlider.value = currentHealth;
            originalHpBarScale = hpSlider.transform.localScale;
        }

        SpriteRenderer mySr = GetComponent<SpriteRenderer>();
        if (mySr != null)
            mySr.sortingOrder = 5;
        if (auraSprite != null)
            auraSprite.sortingOrder = 4;
        if (photonView.Owner != null)
        {
            bool isLightPlayer = photonView.Owner.IsMasterClient;
            if (playerNameText != null)
                originalTextScale = playerNameText.transform.localScale;
            if (isLightPlayer)
            {
                if (playerNameText != null)
                {
                    playerNameText.text = "플레이어 1";
                    playerNameText.color = Color.yellow;
                }

                if (player1Animator != null && anim != null)
                {
                    anim.runtimeAnimatorController = player1Animator;
                }
            }
            else
            {
                if (playerNameText != null)
                {
                    playerNameText.text = "플레이어 2";
                    playerNameText.color = new Color(0.8f, 0.4f, 1f);
                }

                if (player2Animator != null && anim != null)
                {
                    anim.runtimeAnimatorController = player2Animator;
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

            if (isLightPlayer)
            {
                if (darkInvincibleVFX != null)
                    darkInvincibleVFX.SetActive(false);
                currentInvincibleVFX = lightInvincibleVFX;
            }
            else
            {
                if (lightInvincibleVFX != null)
                    lightInvincibleVFX.SetActive(false);
                currentInvincibleVFX = darkInvincibleVFX;
            }
        }

        if (currentInvincibleVFX != null)
            currentInvincibleVFX.SetActive(false);
        if (photonView.IsMine)
        {
            if (vcam == null)
                vcam = FindObjectOfType<CinemachineVirtualCamera>();
            if (vcam != null)
            {
                vcam.Follow = transform;
                vcam.gameObject.SetActive(true);
                framingTransposer = vcam.GetCinemachineComponent<CinemachineFramingTransposer>();
                MapCameraBoundsController boundsController = vcam.GetComponent<MapCameraBoundsController>();
                if (boundsController == null)
                    boundsController = vcam.gameObject.AddComponent<MapCameraBoundsController>();
                boundsController.RefreshBounds();
            }
        }
        else
        {
            if (vcam != null)
                vcam.gameObject.SetActive(false);
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.velocity = Vector2.zero;
        }

        originalGravity = rb.gravityScale;
        playerLayerIndex = LayerMask.NameToLayer(playerLayerName);
        wallLayerIndex = LayerMask.NameToLayer(wallLayerName);
        Physics2D.IgnoreLayerCollision(playerLayerIndex, playerLayerIndex, true);
        if (burstLight != null)
            burstLight.intensity = 0f;
        respawnPosition = transform.position;
        InitializePlayerHud();
    }

    public void UpdateHealthUI()
    {
        if (hpSlider != null)
        {
            hpSlider.maxValue = Mathf.Max(1, maxHealth);
            hpSlider.value = Mathf.Clamp(currentHealth, 0, maxHealth);
            if (healthBarFill != null)
                healthBarFill.color = Color.Lerp(new Color(0.93f, 0.26f, 0.30f), HudAccent,
                    Mathf.Clamp01((float)currentHealth / Mathf.Max(1, maxHealth)));
        }
    }

    private void Update()
    {
        UpdateHealthUI();
        if (playerNameText != null)
        {
            Vector3 textScale = originalTextScale;
            textScale.x = transform.localScale.x > 0 ? Mathf.Abs(originalTextScale.x) : -Mathf.Abs(originalTextScale.x);
            playerNameText.transform.localScale = textScale;
        }

        if (hpSlider != null)
        {
            Vector3 hpScale = originalHpBarScale;
            hpScale.x = transform.localScale.x > 0 ? Mathf.Abs(originalHpBarScale.x) : -Mathf.Abs(originalHpBarScale.x);
            hpSlider.transform.localScale = hpScale;
        }

        if (!photonView.IsMine)
        {
            if (isAnchored && currentAnchor != null)
                transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);
            return;
        }

        if (!isDead && vcam != null)
        {
            if (vcam.Follow != transform)
            {
                vcam.Follow = transform;
            }
        }

        if (isDead)
            return;
        if (framingTransposer != null)
        {
            float targetY = isAnchored ? lookDownOffset : 0f;
            framingTransposer.m_TrackedObjectOffset.y = Mathf.Lerp(framingTransposer.m_TrackedObjectOffset.y, targetY, Time.deltaTime * cameraMoveSpeed);
        }

        bool isHoldingE = (canUseEnergyBurst && Input.GetKey(KeyCode.E));
        bool isHoldingQ = (!canUseEnergyBurst && Input.GetKey(KeyCode.Q));
        if (canUseEnergyBurst && !isAttacking && !isDashing && !isIaijutsu && !isBursting)
        {
            if (isHoldingE)
            {
                if (Input.GetMouseButtonDown(1) && canInvincible)
                {
                    isESkillUsed = true;
                    TryInvincibility();
                }
                else if (Input.GetMouseButtonDown(0))
                {
                    isESkillUsed = true;
                    if (!isUltimateSummoned && canUltimate)
                        TrySummonUltimate();
                    else if (isUltimateSummoned)
                        TryShootUltimate();
                }
            }

            if (Input.GetKeyUp(KeyCode.E))
            {
                if (!isESkillUsed && canBurst)
                    TryEnergyBurst();
                isESkillUsed = false;
            }
        }

        if (canUseEnergyBurst && !isGrounded && !isAnchored && !isDashing && !isIaijutsu && !isBursting)
        {
            if (Input.GetKey(KeyCode.G) && currentHoverTime > 0)
            {
                isHovering = true;
                currentHoverTime -= Time.deltaTime;
            }
            else
                isHovering = false;
        }
        else
            isHovering = false;
        if (!canUseEnergyBurst && !isAttacking && !isDashing && !isIaijutsu && !isBursting)
        {
            if (isHoldingQ)
            {
                if (Input.GetKeyDown(KeyCode.R) && canSwap)
                {
                    isQSkillUsed = true;
                    TryShadowSwap();
                }
                else if (Input.GetMouseButtonDown(1) && canInvincible)
                {
                    isQSkillUsed = true;
                    TryInvincibility();
                }
                else if (Input.GetMouseButtonDown(0) && canIaijutsu)
                {
                    isQSkillUsed = true;
                    TryIaijutsu();
                }
            }

            if (Input.GetKeyUp(KeyCode.Q))
            {
                if (!isQSkillUsed && canBind)
                    TryShadowBind();
                isQSkillUsed = false;
            }
        }

        if (isAnchored)
        {
            if (currentAnchor != null)
                transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);
            if (Input.GetAxisRaw("Vertical") < 0f)
            {
                ReleaseAnchor();
            }
            else if (Input.GetButtonDown("Jump"))
            {
                ReleaseAnchor();
                bool isHoldingW = Input.GetKey(KeyCode.W) || Input.GetAxisRaw("Vertical") > 0.1f;
                rb.velocity = new Vector2(rb.velocity.x, isHoldingW ? upJumpPower : jumpPower);
                if (anim == null)
                    anim = GetComponent<Animator>();
                if (anim != null)
                    anim.SetTrigger("doJump");
                canDoubleJump = true;
            }

            return;
        }

        if (canUseAnchor && Input.GetKeyDown(KeyCode.F) && !isAnchored && !isGrounded && !isIaijutsu && !isBursting)
        {
            Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
            Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, grabBoxSize, 0f, anchorLayer);
            if (hitAnchors.Length > 0)
                GrabAnchor(hitAnchors[0].transform);
        }

        if (isDashing && Input.GetButtonDown("Jump"))
        {
            CancelDash();
            CheckSurroundings();
        }

        if (isDashing || isIaijutsu || isBursting)
            return;
        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");
        if (Input.GetMouseButtonDown(0) && !isAnchored && !isHoldingQ && !isHoldingE)
        {
            if (!isAttacking && Time.time >= nextAttackTime)
            {
                HandleAttackInput();
            }
        }

        if (Input.GetButtonDown("Jump"))
        {
            bool isHoldingDown = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            bool isHoldingW = Input.GetKey(KeyCode.W) || Input.GetAxisRaw("Vertical") > 0.1f;
            if (isHoldingDown && currentOneWayPlatform != null)
            {
                StartCoroutine(DropThroughRoutine());
            }
            else if (isGrounded)
            {
                if (isAttacking)
                    CancelAttack();
                if (anim == null)
                    anim = GetComponent<Animator>();
                if (isHoldingW)
                {
                    rb.velocity = new Vector2(rb.velocity.x, upJumpPower);
                    if (anim != null)
                        anim.SetTrigger("doJump");
                    canDoubleJump = false;
                }
                else
                {
                    rb.velocity = new Vector2(rb.velocity.x, jumpPower);
                    if (anim != null)
                        anim.SetTrigger("doJump");
                    canDoubleJump = true;
                }
            }
            else if (canDoubleJump && !Input.GetKey(KeyCode.G))
            {
                if (isAttacking)
                    CancelAttack();
                if (!isHoldingW)
                    PerformDoubleJump();
            }
        }

        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash)
        {
            if (isAttacking)
                CancelAttack();
            dashCoroutine = StartCoroutine(Dash());
        }

        if (isAttacking)
            return;
        Flip();
        CheckSurroundings();
        UpdateAnimations();
    }

    private IEnumerator DropThroughRoutine()
    {
        if (currentOneWayPlatform == null || playerCollider == null)
            yield break;
        Collider2D platformCollider = currentOneWayPlatform.GetComponent<Collider2D>();
        if (platformCollider != null)
        {
            Physics2D.IgnoreCollision(playerCollider, platformCollider, true);
            rb.velocity = new Vector2(rb.velocity.x, -2f);
            yield return new WaitForSeconds(0.4f);
            if (platformCollider != null)
            {
                Physics2D.IgnoreCollision(playerCollider, platformCollider, false);
            }
        }
    }

    private void SetIgnoreEnemyLayer(bool ignore)
    {
        for (int i = 0; i < 32; i++)
        {
            if (enemyLayer == (enemyLayer | (1 << i)))
            {
                Physics2D.IgnoreLayerCollision(playerLayerIndex, i, ignore);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!photonView.IsMine)
            return;
        if (isDead)
            return;
        if (((1 << collision.gameObject.layer) & fogLayer) != 0)
            TeleportToSafePosition();
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!photonView.IsMine)
            return;
        if (isDead)
            return;
        DummyEnemy enemy = collision.gameObject.GetComponent<DummyEnemy>();
        if (enemy != null)
            TakeDamage(enemy.touchDamage);
        SimpleMonster simpleMonster = collision.gameObject.GetComponent<SimpleMonster>();
        if (simpleMonster != null)
            TakeDamage(simpleMonster.touchDamage);
        if (collision.gameObject.CompareTag("OneWay"))
        {
            currentOneWayPlatform = collision.gameObject;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (!photonView.IsMine)
            return;
        if (isDead)
            return;
        if (collision.gameObject.CompareTag("OneWay"))
        {
            currentOneWayPlatform = null;
        }
    }

    private void FixedUpdate()
    {
        if (!photonView.IsMine)
            return;
        if (isDead)
            return;
        if (isAnchored)
        {
            rb.velocity = Vector2.zero;
            return;
        }

        if (isAttacking && !isLunging)
            return;
        if (isLunging)
            return;
        if (isDashing || isIaijutsu || isBursting)
            return;
        if (isHovering)
        {
            rb.gravityScale = 0f;
            rb.velocity = new Vector2(horizontalInput * moveSpeed, 0f);
        }
        else if (!isDoubleJumpingAction)
        {
            rb.gravityScale = originalGravity;
            rb.velocity = new Vector2(horizontalInput * moveSpeed, rb.velocity.y);
        }
        else
            rb.gravityScale = originalGravity;
    }

    private void PerformDoubleJump()
    {
        canDoubleJump = false;
        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * flashJumpSpeed, doubleJumpPower * 0.5f);
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim != null)
            anim.SetTrigger("doDoubleJump");
        StartCoroutine(DisableGroundCheck());
    }

    private IEnumerator DisableGroundCheck()
    {
        isDoubleJumpingAction = true;
        yield return new WaitForSeconds(0.25f);
        isDoubleJumpingAction = false;
    }

    private void CheckSurroundings()
    {
        if (isDoubleJumpingAction || isAnchored)
        {
            isGrounded = false;
            return;
        }

        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;
        if (isGrounded)
            currentHoverTime = hoverMaxTime;
    }

    private void UpdateAnimations()
    {
        if (anim == null)
            anim = GetComponent<Animator>();
        if (anim == null)
            return;
        anim.SetBool("isRunning", horizontalInput != 0 && isGrounded && !isAttacking);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetFloat("yVelocity", rb.velocity.y);
        anim.SetBool("isHovering", isHovering);
    }

    private void Flip()
    {
        if (!isDashing && !isAnchored && !isAttacking && !isIaijutsu)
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
        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(boxCenter, flashBoxSize);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(boxCenter, grabBoxSize);
        Vector2 attackBoxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(attackBoxCenter, attackBoxSize);
        Gizmos.color = Color.magenta;
        Vector2 bindBoxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? bindOffset.x : -bindOffset.x, bindOffset.y);
        Gizmos.DrawWireCube(bindBoxCenter, bindBoxSize);
        Gizmos.color = new Color(0.6f, 0f, 1f, 0.8f);
        float direction = isFacingRight ? 1f : -1f;
        Vector3 iaijutsuStartPos = transform.position;
        Vector3 iaijutsuEndPos = iaijutsuStartPos + new Vector3(direction * iaijutsuDashPower * iaijutsuDuration, 0f, 0f);
        Vector2 iaiBoxCenter = (iaijutsuStartPos + iaijutsuEndPos) / 2f;
        Vector2 iaiBoxSize = new Vector2(Mathf.Abs(iaijutsuEndPos.x - iaijutsuStartPos.x) + iaijutsuExtraWidth, iaijutsuHitboxHeight);
        Gizmos.DrawWireCube(iaiBoxCenter, iaiBoxSize);
        Vector3 midPoint = (iaijutsuStartPos + iaijutsuEndPos) / 2f + new Vector3(0f, iaijutsuYOffset, 0f);
        Gizmos.DrawSphere(midPoint, 0.2f);
    }
}
