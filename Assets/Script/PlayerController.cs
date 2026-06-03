using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using Cinemachine;

public class PlayerController : MonoBehaviourPun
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
    public AudioClip hitSoundClip;     // 타격음 (적을 맞췄을 때)
    public AudioClip attackSoundClip;  // 공격음 (무기를 허공에 휘두를 때)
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

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        impulseSource = GetComponent<CinemachineImpulseSource>();
        playerCollider = GetComponent<Collider2D>();

        // 오디오 소스 가져오기 (없으면 자동 추가)
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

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
        if (mySr != null) mySr.sortingOrder = 5;

        if (auraSprite != null) auraSprite.sortingOrder = 4;

        if (photonView.Owner != null)
        {
            bool isLightPlayer = photonView.Owner.IsMasterClient;

            if (playerNameText != null)
                originalTextScale = playerNameText.transform.localScale;

            if (isLightPlayer)
            {
                if (playerNameText != null) { playerNameText.text = "플레이어 1"; playerNameText.color = Color.yellow; }

                if (player1Animator != null && anim != null)
                {
                    anim.runtimeAnimatorController = player1Animator;
                }
            }
            else
            {
                if (playerNameText != null) { playerNameText.text = "플레이어 2"; playerNameText.color = new Color(0.8f, 0.4f, 1f); }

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
                if (darkInvincibleVFX != null) darkInvincibleVFX.SetActive(false);
                currentInvincibleVFX = lightInvincibleVFX;
            }
            else
            {
                if (lightInvincibleVFX != null) lightInvincibleVFX.SetActive(false);
                currentInvincibleVFX = darkInvincibleVFX;
            }
        }

        if (currentInvincibleVFX != null)
            currentInvincibleVFX.SetActive(false);

        if (photonView.IsMine)
        {
            if (vcam == null) vcam = FindObjectOfType<CinemachineVirtualCamera>();

            if (vcam != null)
            {
                vcam.Follow = transform;
                vcam.gameObject.SetActive(true);
                framingTransposer = vcam.GetCinemachineComponent<CinemachineFramingTransposer>();

                CinemachineConfiner2D confiner = vcam.GetComponent<CinemachineConfiner2D>();
                if (confiner != null)
                {
                    string targetBoundsName = photonView.Owner.IsMasterClient ? "CameraBounds_P1_Tutorial" : "CameraBounds_P2_Tutorial";
                    GameObject boundsObj = GameObject.Find(targetBoundsName);

                    if (boundsObj != null)
                    {
                        confiner.m_BoundingShape2D = boundsObj.GetComponent<CompositeCollider2D>();
                        confiner.InvalidateCache();
                    }
                }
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

    public void UpdateHealthUI()
    {
        if (hpSlider != null)
        {
            hpSlider.value = currentHealth;
        }
    }

    void Update()
    {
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

        if (isDead) return;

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
            if (currentAnchor != null) transform.position = currentAnchor.position + new Vector3(0, anchorYOffset, 0);

            if (Input.GetAxisRaw("Vertical") < 0f)
            {
                ReleaseAnchor();
            }
            else if (Input.GetButtonDown("Jump"))
            {
                ReleaseAnchor();

                bool isHoldingW = Input.GetKey(KeyCode.W) || Input.GetAxisRaw("Vertical") > 0.1f;
                rb.velocity = new Vector2(rb.velocity.x, isHoldingW ? upJumpPower : jumpPower);

                if (anim == null) anim = GetComponent<Animator>();
                if (anim != null) anim.SetTrigger("doJump");
                canDoubleJump = true;
            }

            return;
        }

        if (canUseAnchor && Input.GetKeyDown(KeyCode.F) && !isAnchored && !isGrounded && !isIaijutsu && !isBursting)
        {
            Vector2 boxCenter = (Vector2)transform.position + interactionOffset;
            Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, grabBoxSize, 0f, anchorLayer);
            if (hitAnchors.Length > 0) GrabAnchor(hitAnchors[0].transform);
        }

        if (isDashing && Input.GetButtonDown("Jump")) { CancelDash(); CheckSurroundings(); }

        if (isDashing || isIaijutsu || isBursting) return;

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
                if (isAttacking) CancelAttack();

                if (anim == null) anim = GetComponent<Animator>();

                if (isHoldingW)
                {
                    rb.velocity = new Vector2(rb.velocity.x, upJumpPower);
                    if (anim != null) anim.SetTrigger("doJump");
                    canDoubleJump = false;
                }
                else
                {
                    rb.velocity = new Vector2(rb.velocity.x, jumpPower);
                    if (anim != null) anim.SetTrigger("doJump");
                    canDoubleJump = true;
                }
            }
            else if (canDoubleJump && !Input.GetKey(KeyCode.G))
            {
                if (isAttacking) CancelAttack();

                if (!isHoldingW)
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

    IEnumerator DropThroughRoutine()
    {
        if (currentOneWayPlatform == null || playerCollider == null) yield break;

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

    void TryIaijutsu()
    {
        if (isAttacking) CancelAttack();

        StartCoroutine(IaijutsuCooldownRoutine());
        StartCoroutine(IaijutsuRoutine());
    }

    IEnumerator IaijutsuCooldownRoutine()
    {
        canIaijutsu = false;
        yield return new WaitForSeconds(iaijutsuCooldown);
        canIaijutsu = true;
    }

    IEnumerator IaijutsuRoutine()
    {
        isIaijutsu = true;
        isInvincible = true;

        rb.velocity = Vector2.zero;

        photonView.RPC("SyncIaijutsuPrep", RpcTarget.All);

        yield return null;

        if (anim == null) anim = GetComponent<Animator>();
        float actualPrepTime = (anim != null) ? anim.GetCurrentAnimatorStateInfo(0).length : 0.3f;

        yield return new WaitForSeconds(actualPrepTime);

        photonView.RPC("SyncPlayerVisibility", RpcTarget.All, false);

        rb.gravityScale = 0f;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, true);
        SetIgnoreEnemyLayer(true);

        float direction = isFacingRight ? 1f : -1f;
        Vector3 startPos = transform.position;
        Vector3 expectedEndPos = startPos + new Vector3(direction * iaijutsuDashPower * iaijutsuDuration, 0f, 0f);
        Vector3 midPoint = (startPos + expectedEndPos) / 2f + new Vector3(0f, iaijutsuYOffset, 0f);

        float angle = isFacingRight ? 0f : 180f;

        photonView.RPC("SyncIaijutsuSlashVFX", RpcTarget.All, midPoint, angle, iaijutsuDuration);

        rb.velocity = new Vector2(direction * iaijutsuDashPower, 0f);

        yield return new WaitForSeconds(iaijutsuDuration);

        rb.velocity = Vector2.zero;
        rb.gravityScale = originalGravity;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        SetIgnoreEnemyLayer(false);

        photonView.RPC("SyncPlayerVisibility", RpcTarget.All, true);

        photonView.RPC("SyncIaijutsuEnd", RpcTarget.All);

        isIaijutsu = false;
        isInvincible = false;

        Vector3 endPos = transform.position;
        Vector2 boxCenter = (startPos + endPos) / 2f;
        Vector2 boxSize = new Vector2(Mathf.Abs(endPos.x - startPos.x) + iaijutsuExtraWidth, iaijutsuHitboxHeight);

        Collider2D[] hitEnemies = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f, enemyLayer);

        if (hitEnemies.Length > 0 && impulseSource != null)
        {
            impulseSource.GenerateImpulse(new Vector3(direction * finishHitShakeForce, 0f, 0f));
            photonView.RPC("SyncPlayHitSound", RpcTarget.All); // 타격음 재생
        }

        foreach (Collider2D enemy in hitEnemies)
        {
            PhaseCrystal crystal = enemy.GetComponent<PhaseCrystal>();
            if (crystal != null) crystal.TakeDamage(iaijutsuDamage);

            DummyEnemy dummy = enemy.GetComponent<DummyEnemy>();
            if (dummy != null) dummy.TakeDamage(iaijutsuDamage);

            SimpleMonster simpleMonster = enemy.GetComponent<SimpleMonster>();
            if (simpleMonster != null) simpleMonster.TakeDamage(iaijutsuDamage);

            BossArmController arm = enemy.GetComponent<BossArmController>();
            if (arm != null) arm.TakeDamage(iaijutsuDamage);

            BossBehavior boss = enemy.GetComponent<BossBehavior>();
            if (boss != null) boss.TakeDamage(iaijutsuDamage);

            Boss2Controller boss2 = enemy.GetComponent<Boss2Controller>();
            if (boss2 != null) boss2.TakeDamage(iaijutsuDamage);

            MinionController minion = enemy.GetComponent<MinionController>();
            if (minion != null) minion.TakeDamage(iaijutsuDamage);
        }
    }

    [PunRPC]
    void SyncPlayerVisibility(bool isVisible)
    {
        if (!isDead)
        {
            SpriteRenderer mySr = GetComponent<SpriteRenderer>();
            if (mySr != null) mySr.enabled = isVisible;
            if (auraSprite != null) auraSprite.enabled = isVisible;
            if (playerNameText != null) playerNameText.enabled = isVisible;

            if (hpSlider != null) hpSlider.gameObject.SetActive(isVisible);
        }
    }

    [PunRPC]
    void SyncIaijutsuSlashVFX(Vector3 midPoint, float zRotation, float duration)
    {
        if (iaijutsuEffectPrefab != null)
        {
            GameObject fx = Instantiate(iaijutsuEffectPrefab, midPoint, Quaternion.identity);
            fx.transform.rotation = Quaternion.Euler(0, 0, zRotation);
            Destroy(fx, duration);
        }
    }

    [PunRPC]
    void SyncIaijutsuPrep()
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doIaijutsuPrep");
    }

    [PunRPC]
    void SyncIaijutsuEnd()
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doIaijutsuEnd");
    }

    void TrySummonUltimate()
    {
        isUltimateSummoned = true;
        photonView.RPC("SyncSummonUltimate", RpcTarget.All);
    }

    [PunRPC]
    void SyncSummonUltimate()
    {
        StartCoroutine(SummonSwordsRoutine());
    }

    IEnumerator SummonSwordsRoutine()
    {
        summonedSwords.Clear();

        if (ultimateSwordPrefab != null)
        {
            GameObject sword = Instantiate(ultimateSwordPrefab, transform.position, Quaternion.identity);
            LightSword ls = sword.GetComponent<LightSword>();

            if (ls != null)
            {
                Transform spawnPoint = transform;
                if (swordSpawnPoints != null && swordSpawnPoints.Length > 0 && swordSpawnPoints[0] != null)
                {
                    spawnPoint = swordSpawnPoints[0];
                }
                ls.Setup(this, spawnPoint, photonView.IsMine);
            }
            summonedSwords.Add(sword);
        }
        yield return null;
    }

    void TryShootUltimate()
    {
        isUltimateSummoned = false;
        StartCoroutine(UltimateCooldownRoutine());

        Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0f;

        photonView.RPC("SyncShootUltimate", RpcTarget.All, mousePos);
    }

    [PunRPC]
    void SyncShootUltimate(Vector3 targetPos)
    {
        Vector3 spawnPos = transform.position;
        Transform baseSpawnPoint = transform;

        if (summonedSwords.Count > 0 && summonedSwords[0] != null)
        {
            spawnPos = summonedSwords[0].transform.position;

            if (swordSpawnPoints != null && swordSpawnPoints.Length > 0 && swordSpawnPoints[0] != null)
            {
                baseSpawnPoint = swordSpawnPoints[0];
            }

            LightSword firstSword = summonedSwords[0].GetComponent<LightSword>();
            if (firstSword != null)
            {
                firstSword.StartCoroutine(firstSword.ShootRoutine(targetPos, 0f));
            }
        }

        for (int i = 1; i < ultimateSwordCount; i++)
        {
            if (ultimateSwordPrefab != null)
            {
                GameObject extraSword = Instantiate(ultimateSwordPrefab, spawnPos, Quaternion.identity);
                LightSword ls = extraSword.GetComponent<LightSword>();
                if (ls != null)
                {
                    ls.Setup(this, baseSpawnPoint, photonView.IsMine);
                    ls.StartCoroutine(ls.ShootRoutine(targetPos, i * 0.08f));
                }
            }
        }
        summonedSwords.Clear();
    }

    IEnumerator UltimateCooldownRoutine()
    {
        canUltimate = false;
        yield return new WaitForSeconds(ultimateCooldown);
        canUltimate = true;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!photonView.IsMine) return;
        if (isDead) return;

        if (((1 << collision.gameObject.layer) & fogLayer) != 0)
            TeleportToSafePosition();
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!photonView.IsMine) return;
        if (isDead) return;

        DummyEnemy enemy = collision.gameObject.GetComponent<DummyEnemy>();
        if (enemy != null) TakeDamage(enemy.touchDamage);

        SimpleMonster simpleMonster = collision.gameObject.GetComponent<SimpleMonster>();
        if (simpleMonster != null) TakeDamage(simpleMonster.touchDamage);

        if (collision.gameObject.CompareTag("OneWay"))
        {
            currentOneWayPlatform = collision.gameObject;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (!photonView.IsMine) return;
        if (isDead) return;

        if (collision.gameObject.CompareTag("OneWay"))
        {
            currentOneWayPlatform = null;
        }
    }

    IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;
        rb.gravityScale = 0f;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, true);

        SetIgnoreEnemyLayer(true);

        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * dashPower, 0f);

        photonView.RPC("SyncDashVisual", RpcTarget.All);

        yield return new WaitForSeconds(dashTime);

        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        SetIgnoreEnemyLayer(false);

        rb.gravityScale = originalGravity;
        isDashing = false;
        StartCoroutine(DashCooldownRoutine());
    }

    [PunRPC]
    void SyncDashVisual()
    {
        if (anim == null) anim = GetComponent<Animator>();

        if (anim != null)
        {
            anim.SetTrigger("doDash");
        }

        StartCoroutine(DashAfterImageRoutine());
    }

    IEnumerator DashAfterImageRoutine()
    {
        float dashTimer = dashTime;
        SpriteRenderer mySr = GetComponent<SpriteRenderer>();

        while (dashTimer > 0)
        {
            if (afterImagePrefab != null && mySr != null)
            {
                GameObject ghost = Instantiate(afterImagePrefab);
                DashAfterImage ghostScript = ghost.GetComponent<DashAfterImage>();
                if (ghostScript != null)
                {
                    ghostScript.SetAfterImage(mySr.sprite, transform.position, transform.localScale);
                }
            }
            dashTimer -= afterImageInterval;
            yield return new WaitForSeconds(afterImageInterval);
        }
    }

    void CancelDash()
    {
        if (dashCoroutine != null) StopCoroutine(dashCoroutine);
        isDashing = false;
        rb.gravityScale = originalGravity;
        Physics2D.IgnoreLayerCollision(playerLayerIndex, wallLayerIndex, false);
        SetIgnoreEnemyLayer(false);
        StartCoroutine(DashCooldownRoutine());
    }

    IEnumerator DashCooldownRoutine()
    {
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    void TryInvincibility()
    {
        string skillName = canUseEnergyBurst ? "빛의 보호막" : "그림자 잠행";
        Debug.Log($"🛡️ [무적기 발동] {skillName} 활성화! ({invincibleDuration}초)");
        StartCoroutine(InvincibleCooldownRoutine());
        StartCoroutine(InvincibleRoutine(invincibleDuration));
        if (PhotonNetwork.IsConnected)
            photonView.RPC("SyncInvincibleVisual", RpcTarget.Others, invincibleDuration);
    }

    IEnumerator InvincibleCooldownRoutine()
    {
        canInvincible = false;
        yield return new WaitForSeconds(invincibleCooldown);
        canInvincible = true;
    }

    [PunRPC]
    void SyncInvincibleVisual(float duration)
    {
        StartCoroutine(InvincibleRoutine(duration));
    }

    IEnumerator InvincibleRoutine(float duration)
    {
        isInvincible = true;

        if (currentInvincibleVFX != null) currentInvincibleVFX.SetActive(true);

        float origIntensity = auraLight != null ? auraLight.intensity : 0.6f;
        if (auraLight != null) auraLight.intensity = 2.0f;

        yield return new WaitForSeconds(duration);

        isInvincible = false;

        if (currentInvincibleVFX != null) currentInvincibleVFX.SetActive(false);
        if (auraLight != null) auraLight.intensity = origIntensity;
    }

    void TryShadowSwap()
    {
        StartCoroutine(SwapCooldownRoutine());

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

        if (lightPlayer != null)
        {
            photonView.RPC("SyncShadowSwapVisual", RpcTarget.All, photonView.ViewID, lightPlayer.photonView.ViewID);
            StartCoroutine(ExecuteSwapAfterDelay(0.4f, lightPlayer));
        }
    }

    IEnumerator SwapCooldownRoutine()
    {
        canSwap = false;
        yield return new WaitForSeconds(swapCooldown);
        canSwap = true;
    }

    [PunRPC]
    void SyncShadowSwapVisual(int darkPlayerID, int lightPlayerID)
    {
        PhotonView darkPV = PhotonView.Find(darkPlayerID);
        PhotonView lightPV = PhotonView.Find(lightPlayerID);

        if (darkPV != null)
        {
            Animator darkAnim = darkPV.GetComponent<Animator>();
            if (darkAnim != null) darkAnim.SetTrigger("doTeleport");
        }

        if (lightPV != null)
        {
            Animator lightAnim = lightPV.GetComponent<Animator>();
            if (lightAnim != null) lightAnim.SetTrigger("doTeleport");
        }
    }

    IEnumerator ExecuteSwapAfterDelay(float delay, PlayerController lightPlayer)
    {
        yield return new WaitForSeconds(delay);
        photonView.RPC("SyncShadowSwap", RpcTarget.All, photonView.ViewID, lightPlayer.photonView.ViewID);
    }

    [PunRPC]
    void SyncShadowSwap(int darkPlayerID, int lightPlayerID)
    {
        PhotonView darkPV = PhotonView.Find(darkPlayerID);
        PhotonView lightPV = PhotonView.Find(lightPlayerID);

        if (darkPV != null && lightPV != null)
        {
            PlayerController darkPc = darkPV.GetComponent<PlayerController>();
            if (darkPc != null && darkPc.isAnchored) darkPc.ReleaseAnchor();

            PlayerController lightPc = lightPV.GetComponent<PlayerController>();
            if (lightPc != null && lightPc.isAnchored) lightPc.ReleaseAnchor();

            Vector3 darkPos = darkPV.transform.position;
            Vector3 lightPos = lightPV.transform.position;

            darkPV.transform.position = lightPos;
            lightPV.transform.position = darkPos;

            if (darkPV.IsMine && darkPc.vcam != null) darkPc.vcam.OnTargetObjectWarped(darkPV.transform, lightPos - darkPos);
            if (lightPV.IsMine && lightPc.vcam != null) lightPc.vcam.OnTargetObjectWarped(lightPV.transform, darkPos - lightPos);
        }
    }

    void TryShadowBind()
    {
        StartCoroutine(BindCooldownRoutine());
        photonView.RPC("SyncShadowBindVisual", RpcTarget.All, bindDuration);
        StartCoroutine(ExecuteBindAfterCast(bindCastDelay));
    }

    IEnumerator ExecuteBindAfterCast(float delay)
    {
        yield return new WaitForSeconds(delay);

        float direction = isFacingRight ? 1f : -1f;
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(bindOffset.x * direction, bindOffset.y);
        Collider2D[] hitObjects = Physics2D.OverlapBoxAll(boxCenter, bindBoxSize, 0f, bindableLayer);

        foreach (Collider2D hit in hitObjects)
        {
            PhotonView objPV = hit.GetComponent<PhotonView>();
            if (objPV != null)
            {
                photonView.RPC("SyncShadowBind", RpcTarget.All, objPV.ViewID, bindDuration, hit.transform.position);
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
    void SyncShadowBindVisual(float duration)
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doBindCast");
        StartCoroutine(ShadowBindVisualRoutine(duration));
    }

    IEnumerator ShadowBindVisualRoutine(float duration)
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

        yield return new WaitForSeconds(duration);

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
    void SyncShadowBind(int targetViewID, float duration, Vector3 exactPos)
    {
        PhotonView targetPV = PhotonView.Find(targetViewID);
        if (targetPV != null)
        {
            PhaseCrystal crystal = targetPV.GetComponent<PhaseCrystal>();
            if (crystal != null) crystal.ApplyBind(duration, exactPos);

            DummyEnemy dummy = targetPV.GetComponent<DummyEnemy>();
            if (dummy != null) dummy.ApplyBind(duration, exactPos);

            SimpleMonster simpleMonster = targetPV.GetComponent<SimpleMonster>();
            if (simpleMonster != null) simpleMonster.ApplyBind(duration, exactPos);

            BindableObject bindable = targetPV.GetComponent<BindableObject>();
            if (bindable != null) bindable.ApplyBind(duration, exactPos);

            BossArmController arm = targetPV.GetComponent<BossArmController>();
            if (arm != null)
            {
                BossPatternManager bm = FindObjectOfType<BossPatternManager>();
                if (bm != null)
                {
                    bool isLeft = targetPV.gameObject.name.Contains("Left");
                    bm.BindBossArm(isLeft, duration);
                }
            }

            BossBehavior boss = targetPV.GetComponent<BossBehavior>();
            if (boss != null) boss.ApplyBind(duration, exactPos);

            Boss2Controller boss2 = targetPV.GetComponent<Boss2Controller>();
            if (boss2 != null) boss2.ApplyBind(duration, exactPos);
        }
    }

    void TryEnergyBurst()
    {
        if (isAttacking) CancelAttack();
        StartCoroutine(EnergyBurstRoutine());
    }

    IEnumerator EnergyBurstRoutine()
    {
        canBurst = false;
        isBursting = true;
        rb.velocity = Vector2.zero;

        photonView.RPC("SyncBurstVisual", RpcTarget.All, burstDuration);

        yield return new WaitForSeconds(burstChargeTime);

        Vector2 boxCenter = (Vector2)transform.position + interactionOffset;

        Collider2D[] hitAnchors = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, anchorLayer);
        foreach (Collider2D hit in hitAnchors)
        {
            MovingAnchor anchor = hit.GetComponent<MovingAnchor>();
            if (anchor != null && anchor.photonView != null) anchor.photonView.RPC("ActivateAnchor", RpcTarget.All);
        }

        Collider2D[] hitGhosts = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, ghostLayer);
        foreach (Collider2D hit in hitGhosts)
        {
            GhostPlatform ghost = hit.GetComponent<GhostPlatform>();
            if (ghost != null && ghost.photonView != null) ghost.photonView.RPC("ActivatePlatform", RpcTarget.All);
        }

        Collider2D[] hitFogs = Physics2D.OverlapBoxAll(boxCenter, flashBoxSize, 0f, fogLayer);
        foreach (Collider2D hit in hitFogs)
        {
            BlackFog fog = hit.GetComponent<BlackFog>();
            if (fog != null && fog.photonView != null) fog.photonView.RPC("ClearFog", RpcTarget.All);
        }

        Boss2Controller myBoss = null;
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller boss in allBosses)
        {
            if (photonView.Owner.IsMasterClient && boss.gameObject.name.Contains("Room1")) myBoss = boss;
            else if (!photonView.Owner.IsMasterClient && boss.gameObject.name.Contains("Room2")) myBoss = boss;
        }

        if (myBoss != null)
        {
            myBoss.ClearDotAreaBySkill(boxCenter, flashRadius);
        }

        yield return new WaitForSeconds(burstRecoveryTime);

        isBursting = false;
        yield return new WaitForSeconds(burstCooldown);
        canBurst = true;
    }

    [PunRPC]
    void SyncBurstVisual(float duration)
    {
        StartCoroutine(BurstVisualCoroutine(duration));
    }

    IEnumerator BurstVisualCoroutine(float duration)
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doEnergyBurst");

        yield return new WaitForSeconds(burstChargeTime);

        if (burstLight != null)
        {
            burstLight.intensity = flashIntensity;
            burstLight.pointLightOuterRadius = flashRadius;
        }

        yield return new WaitForSeconds(duration);

        if (burstLight != null) burstLight.intensity = 0f;
    }

    public void TakeDamage(int damage)
    {
        photonView.RPC("RPC_ApplyDamage", RpcTarget.All, damage);
    }

    [PunRPC]
    public void RPC_ApplyDamage(int damage)
    {
        if (isDead || isInvincible || isHitCooldown) return;

        currentHealth -= damage;
        UpdateHealthUI();

        Debug.Log($"🩸 [{playerNameText.text}] 피격! 받은 데미지: {damage} | 남은 체력: {currentHealth} / {maxHealth}");

        StartCoroutine(PlayerHitVisualRoutine());

        if (currentHealth <= 0)
        {
            if (photonView.IsMine)
            {
                Debug.Log("💀 [플레이어 사망] 관전 모드로 전환합니다.");
                Die();
            }
        }
        else
        {
            StartCoroutine(HitCooldownRoutine());
        }
    }

    [PunRPC]
    public void RPC_PlayerTakeDamage(int damage)
    {
        RPC_ApplyDamage(damage);
    }

    IEnumerator HitCooldownRoutine()
    {
        isHitCooldown = true;
        yield return new WaitForSeconds(hitCooldownTime);
        isHitCooldown = false;
    }

    IEnumerator PlayerHitVisualRoutine()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Color origColor = sr.color;
            sr.color = new Color(1f, 0.5f, 0.5f, 0.5f);
            yield return new WaitForSeconds(0.2f);
            sr.color = origColor;
        }
    }

    [PunRPC]
    void SyncIsDead(bool deadState)
    {
        isDead = deadState;
    }

    void Die()
    {
        isDead = true;
        photonView.RPC("SyncIsDead", RpcTarget.Others, true);

        photonView.RPC("RPC_SetSpectatorMode", RpcTarget.All, true);

        if (followCameraCoroutine != null) StopCoroutine(followCameraCoroutine);
        followCameraCoroutine = StartCoroutine(FollowSurvivorRoutine());

        BossPhaseManager bossManager = FindObjectOfType<BossPhaseManager>();
        if (bossManager != null)
        {
            bossManager.photonView.RPC("RPC_ReportPlayerDeath", RpcTarget.All, photonView.ViewID);
        }
    }

    [PunRPC]
    public void RPC_SetSpectatorMode(bool isSpectator)
    {
        if (playerCollider != null) playerCollider.enabled = !isSpectator;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = !isSpectator;

        if (auraSprite != null) auraSprite.enabled = !isSpectator;
        if (auraLight != null) auraLight.enabled = !isSpectator;
        if (playerNameText != null) playerNameText.enabled = !isSpectator;

        if (hpSlider != null) hpSlider.gameObject.SetActive(!isSpectator);

        if (rb != null)
        {
            rb.simulated = !isSpectator;
            if (isSpectator) rb.velocity = Vector2.zero;
        }
    }

    IEnumerator FollowSurvivorRoutine()
    {
        yield return new WaitForSeconds(1.0f);

        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (var p in allPlayers)
        {
            if (!p.photonView.IsMine && !p.isDead)
            {
                if (vcam != null)
                {
                    vcam.Follow = p.transform;
                    Debug.Log($"🎥 {p.playerNameText.text}를 관전합니다!");
                }
                break;
            }
        }
    }

    public void ReviveAndTeleport()
    {
        if (followCameraCoroutine != null) StopCoroutine(followCameraCoroutine);

        photonView.RPC("RPC_GlobalRevive", RpcTarget.All);

        TeleportToSafePosition();
    }

    // ⭐ 이 함수를 통째로 추가해 주세요! (QTE 성공 시 굳음 완벽 해제용)
    public void ResetActionStates()
    {
        isDashing = false;
        isAttacking = false;
        isLunging = false;
        isIaijutsu = false;
        isBursting = false;
        isHovering = false;
        isDoubleJumpingAction = false;
        isAnchored = false;
        isHitCooldown = false;
        isESkillUsed = false;
        isQSkillUsed = false;
    }

    [PunRPC]
    public void RPC_GlobalRevive()
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController p in allPlayers)
        {
            p.enabled = true;
            p.isDead = false;
            p.currentHealth = p.maxHealth;
            p.RPC_SetSpectatorMode(false);
            p.UpdateHealthUI();

            if (p.followCameraCoroutine != null)
                p.StopCoroutine(p.followCameraCoroutine);

            if (p.photonView.IsMine)
            {
                if (p.vcam != null) p.vcam.Follow = p.transform;

                if (p.rb != null)
                {
                    p.rb.bodyType = RigidbodyType2D.Dynamic;
                    p.rb.simulated = true;
                    p.rb.WakeUp();
                }

                // 모든 굳음 플래그를 깔끔하게 리셋
                p.ResetActionStates();
            }
        }
    }

    void GrabAnchor(Transform anchorTransform)
    {
        PhotonView anchorPV = anchorTransform.GetComponent<PhotonView>();

        if (anchorPV != null)
            photonView.RPC("SyncGrabAnchor", RpcTarget.All, anchorPV.ViewID);
        else
            SyncGrabAnchorLocal(anchorTransform);
    }

    [PunRPC]
    void SyncGrabAnchor(int anchorViewID)
    {
        PhotonView anchorPV = PhotonView.Find(anchorViewID);
        if (anchorPV != null) SyncGrabAnchorLocal(anchorPV.transform);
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

    public void ReleaseAnchor()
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

    public void FinishAttack()
    {
        isAttacking = false;
        isLunging = false;
    }

    public void TriggerAttack()
    {
        if (!photonView.IsMine) return;

        Vector2 boxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Collider2D[] hitEnemies = Physics2D.OverlapBoxAll(boxCenter, attackBoxSize, 0f, enemyLayer);

        if (hitEnemies.Length > 0)
        {
            // ⭐ 타격 시 사운드 네트워크 재생 (나와 상대방 화면 모두에 들림)
            photonView.RPC("SyncPlayHitSound", RpcTarget.All);

            if (impulseSource != null)
            {
                float direction = isFacingRight ? 1f : -1f;
                impulseSource.GenerateImpulse(new Vector3(direction * hitShakeForce, 0f, 0f));
            }

            List<GameObject> alreadyHitEnemies = new List<GameObject>();

            foreach (Collider2D enemy in hitEnemies)
            {
                if (!alreadyHitEnemies.Contains(enemy.gameObject))
                {
                    PhaseCrystal crystal = enemy.GetComponent<PhaseCrystal>();
                    if (crystal != null) crystal.TakeDamage(10);

                    DummyEnemy dummy = enemy.GetComponent<DummyEnemy>();
                    if (dummy != null) dummy.TakeDamage(5);

                    SimpleMonster simpleMonster = enemy.GetComponent<SimpleMonster>();
                    if (simpleMonster != null) simpleMonster.TakeDamage(5);

                    BossArmController arm = enemy.GetComponent<BossArmController>();
                    if (arm != null) arm.TakeDamage(attackDamage);

                    BossBehavior boss = enemy.GetComponent<BossBehavior>();
                    if (boss != null) boss.TakeDamage(attackDamage);

                    Boss2Controller boss2 = enemy.GetComponent<Boss2Controller>();
                    if (boss2 != null) boss2.TakeDamage(attackDamage);

                    MinionController minion = enemy.GetComponent<MinionController>();
                    if (minion != null) minion.TakeDamage(attackDamage);

                    alreadyHitEnemies.Add(enemy.gameObject);
                }
            }
            StartCoroutine(HitStopRoutine(0.08f));
        }
    }

    IEnumerator HitStopRoutine(float duration) { Time.timeScale = 0f; yield return new WaitForSecondsRealtime(duration); Time.timeScale = 1f; }

    // ⭐ 타격음 재생 RPC 함수
    [PunRPC]
    void SyncPlayHitSound()
    {
        if (audioSource != null && hitSoundClip != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f); // 약간씩 소리 높낮이를 다르게 해서 찰지게 만듦
            audioSource.PlayOneShot(hitSoundClip);
        }
    }

    void HandleAttackInput()
    {
        isAttacking = true;
        nextAttackTime = Time.time + attackCooldown;

        rb.velocity = new Vector2(0f, rb.velocity.y);

        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doAttack2");

        // ⭐ 허공에 휘두르는 소리 재생
        if (audioSource != null && attackSoundClip != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(attackSoundClip);
        }

        photonView.RPC("SyncAttackAnimation", RpcTarget.Others);

        if (impulseSource != null) impulseSource.GenerateImpulse(missShakeForce);
    }

    [PunRPC]
    void SyncAttackAnimation()
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doAttack2");

        // ⭐ 허공에 휘두르는 소리 동기화 재생
        if (audioSource != null && attackSoundClip != null)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(attackSoundClip);
        }
    }

    void FixedUpdate()
    {
        if (!photonView.IsMine) return;
        if (isDead) return;

        if (isAnchored) { rb.velocity = Vector2.zero; return; }
        if (isAttacking && !isLunging) return;
        if (isLunging) return;

        if (isDashing || isIaijutsu || isBursting) return;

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

        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.ResetTrigger("doAttack2");

        photonView.RPC("SyncCancelAttackAnim", RpcTarget.Others);
    }

    [PunRPC]
    void SyncCancelAttackAnim()
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.ResetTrigger("doAttack2");
    }

    void PerformDoubleJump()
    {
        canDoubleJump = false;
        float direction = isFacingRight ? 1f : -1f;
        rb.velocity = new Vector2(direction * flashJumpSpeed, doubleJumpPower * 0.5f);

        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.SetTrigger("doDoubleJump");

        StartCoroutine(DisableGroundCheck());
    }

    IEnumerator DisableGroundCheck() { isDoubleJumpingAction = true; yield return new WaitForSeconds(0.25f); isDoubleJumpingAction = false; }

    void CheckSurroundings()
    {
        if (isDoubleJumpingAction || isAnchored) { isGrounded = false; return; }
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);
        isGrounded = hit.collider != null && rb.velocity.y <= 0.1f;

        if (isGrounded) currentHoverTime = hoverMaxTime;
    }

    void UpdateAnimations()
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim == null) return;

        anim.SetBool("isRunning", horizontalInput != 0 && isGrounded && !isAttacking);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetFloat("yVelocity", rb.velocity.y);
        anim.SetBool("isHovering", isHovering);
    }

    void Flip()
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
        Gizmos.color = Color.yellow; Gizmos.DrawWireCube(boxCenter, flashBoxSize);
        Gizmos.color = Color.cyan; Gizmos.DrawWireCube(boxCenter, grabBoxSize);

        Vector2 attackBoxCenter = (Vector2)transform.position + new Vector2(isFacingRight ? attackOffset.x : -attackOffset.x, attackOffset.y);
        Gizmos.color = Color.red; Gizmos.DrawWireCube(attackBoxCenter, attackBoxSize);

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
        // ⭐ 보스가 스크립트를 꺼버렸을 수 있으니 무조건 자기 자신을 켭니다!
        this.enabled = true;
        gameObject.SetActive(true);

        Time.timeScale = 1f;

        if (!isDead)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = true;

            if (anim == null) anim = GetComponent<Animator>();
            if (anim != null) anim.enabled = true;
        }

        Vector3 fixedPos = new Vector3(targetPos.x, targetPos.y, transform.position.z);
        transform.position = fixedPos;

        if (photonView.IsMine && vcam != null && !isDead)
        {
            vcam.Follow = transform;
            vcam.OnTargetObjectWarped(transform, fixedPos - transform.position);
        }

        if (rb != null)
        {
            rb.velocity = Vector2.zero;

            if (photonView.IsMine && !isDead)
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.simulated = true;
                rb.WakeUp();
            }
            else if (!photonView.IsMine || isDead)
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
            }
        }

        if (isAnchored) ReleaseAnchor();

        if (photonView.IsMine)
        {
            ResetActionStates();
        }
    }
}