using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    // ==========================================
    // ⭐ 보스 등장 연출 (인트로 컷신) 설정
    // ==========================================
    [Header("⭐ 보스 등장 연출 (인트로) 설정")]
    [Tooltip("씬에 배치된 인트로 컷신 UI 패널을 연결하세요.")]
    public GameObject introCutsceneManager;
    [Tooltip("인트로 컷신이 재생될 시간 (이 시간이 지나면 보스가 등장합니다)")]
    public float introDuration = 3.0f;
    public bool isIntroRunning = false;
    public bool hasIntroPlayed = false;

    // ==========================================
    // ⭐ 페이즈 및 크로스 룸 즉사기 기믹 설정
    // ==========================================
    [Header("페이즈(기믹) 설정")]
    [Tooltip("⭐ 1페이즈 즉사 기믹이 시작되는 체력 비율 (0.5 = 50% 남았을 때)")]
    public float phase2HpRatio = 0.5f;
    private int phase2ThresholdHp;
    public bool isWaitingForPhase2 = false;
    public bool isPhase2Started = false;

    [HideInInspector]
    public bool isResetting = false; // ⭐ 리셋 무한반복 방지용 플래그

    [Header("QTE (0% 보스 처형) 기믹 설정")]
    [Tooltip("⭐ QTE 처형이 시작되는 체력 비율 (0.0 = 0% 남았을 때)")]
    public float qteHpRatio = 0.0f;
    private int qteThresholdHp;
    public bool isWaitingForQTE = false;
    public bool isQTERunning = false;

    // ⭐ 각 보스가 따로 세지 않도록 서버용 글로벌 카운터(static) 도입
    private static int globalQteSubmittedPlayers = 0;

    [Tooltip("⭐ QTE 애니메이션(보호막 생성)이 재생되는 시간. 이 시간 이후에 QTE UI가 뜹니다!")]
    public float qteAnimationDuration = 1.5f;

    [Header("⭐ QTE 컷신 연출 세팅")]
    [Tooltip("씬에 배치된 QTE_CutsceneManager(빈 오브젝트)를 연결하세요.")]
    public GameObject cutsceneManager;
    private Animator cutsceneAnim;

    [Tooltip("⭐ 연출이 나올 때 비춰줄 컷신 전용 카메라")]
    public GameObject cutsceneCamera;

    [Header("즉사기 기믹 설정")]
    public float gimmickPrepTime = 5.0f;
    [Tooltip("⭐ 기믹 파훼 성공 시, 보스가 다음 패턴을 시작하기 전까지 대기(그로기)하는 시간")]
    public float postGimmickDelay = 3.0f;

    public bool isGimmickRunning = false;
    public bool isGroggy = false;

    [Tooltip("5초 뒤 터지는 즉사기 폭발 이펙트 (필수)")]
    public GameObject gimmickAttackEffectPrefab;

    [Tooltip("방 중앙 기준 즉사기 폭발 위치 미세조정 오프셋 (X, Y)")]
    public Vector3 gimmickAttackOffset = Vector3.zero;
    [Tooltip("즉사기 폭발의 실제 범위(반지름) 및 기즈모 표시 크기")]
    public float gimmickAttackRadius = 3.0f;

    // ==========================================
    // ⭐ 2페이즈 1번 기믹 (추적 검 & 장판)
    // ==========================================
    [Header("⭐ 2페이즈 1번 패턴 (추적 검 & 장판)")]
    public GameObject phase2SwordPrefab;
    public GameObject phase2DotAreaPrefab;

    [Tooltip("⭐ 상대방이 깐 장판을 내 방에 보여줄 '환영 장판'")]
    public GameObject phantomDotAreaPrefab;

    [Tooltip("보스 기준 검이 최초 생성되는 위치 오프셋 (X, Y)")]
    public Vector2 phase2SwordSpawnOffset = new Vector2(1.5f, 1.5f);

    [Tooltip("⭐ 장판이 생성될 때 바닥에서 얼마나 띄울지(또는 내릴지) 조절")]
    public float phase2DotAreaYOffset = 0f;

    [Tooltip("⭐ 상대방의 환영 장판이 생성될 위치를 미세 조정하는 오프셋 (X, Y)")]
    public Vector2 phantomDotAreaOffset = Vector2.zero;

    [Tooltip("검이 플레이어를 추적하는 총 횟수(시간 계산용)")]
    public int phase2SwordFollowCount = 4;
    [Tooltip("횟수 당 시간 간격 (총 추적 시간 = 횟수 x 간격)")]
    public float phase2SwordFollowInterval = 1.0f;

    [Tooltip("⭐ 1P와 2P 방에 깔린 장판의 '총합'이 이 숫자에 도달하면 리셋됩니다!")]
    public int phase2MaxDotAreas = 4;
    [Tooltip("기존 장판과 이 거리 이내에 겹쳐서 깔리면 카운트가 오르지 않습니다!")]
    public float dotAreaOverlapRadius = 2.0f;

    [Tooltip("⭐ 실패 후, 다시 패턴을 시작할 때까지의 대기 시간(초)")]
    public float phase2ResetDelay = 3.0f;

    [HideInInspector]
    public int myDotAreaCount = 0;

    public float phase2SwordCooldown = 15.0f;
    private float lastPhase2SwordTime = 0f;

    private GameObject activePhase2Sword;
    private Vector3 swordTargetPos;
    public bool isPhase2SwordTracking = false;
    private Vector3 currentSwordVelocity = Vector3.zero;

    private List<GameObject> activeDotAreas = new List<GameObject>();

    private Vector3 netSwordPos;
    private Quaternion netSwordRot;
    private bool netSwordFlipX;

    // ==========================================
    // ⭐ 기본 스탯 및 이동
    // ==========================================
    [Header("보스 체력 설정")]
    public int maxHp = 1000;
    public int currentHp;
    public bool isDead = false;

    // ⭐ 사망 딜레이 세팅 (애니메이션 길이 맞춤용)
    [Tooltip("⭐ 보스 사망 애니메이션 길이 (이 시간 후 맵에서 사라집니다)")]
    public float deathAnimationDuration = 2.0f;

    [Header("보스 이동 설정")]
    public float moveSpeed = 3f;
    public float attackRange = 2f;

    [Header("텔레포트 추적 설정")]
    public float teleportTriggerDistance = 7.0f;
    public float teleportOffsetX = 1.5f;
    public float teleportCooldown = 8.0f;

    private float lastTeleportTime = 0f;
    private bool hasEnteredAttackRange = false;

    [Header("근접 공격 설정 (베기/찍기/콤보)")]
    public float attackCooldown = 3.0f;
    public float lastAttackTime = 0f;
    public float comboDelay = 1.0f;

    [Header("페이크 기믹 설정 (베기/찍기 단타에만 적용)")]
    [Range(0, 100)]
    public int fakeChance = 30;

    // ==========================================
    // ⭐ 개별 패턴 설정 
    // ==========================================
    [Header("1. 가로베기(Slash) 설정")]
    public int slashDamage = 20;
    public Vector2 slashHitSize = new Vector2(3f, 1f);
    public Vector2 slashHitOffset = new Vector2(1.5f, 0.5f);

    [Header("2. 내려찍기(Slam) 설정")]
    public int slamDamage = 35;
    public Vector2 slamHitSize = new Vector2(1.5f, 3f);
    public Vector2 slamHitOffset = new Vector2(1.0f, 0f);

    [Header("3. 파동 내려찍기(Wave Slam) 설정")]
    public float waveCooldown = 8.0f;
    public int waveDamage = 25;
    public float shockwaveSpeed = 7f;
    public GameObject shockwavePrefab;
    public float waveSpawnYOffset = -1.0f;
    private float lastWaveTime = 0f;

    [Header("4. 레이저 폭격(Barrage) 설정 (독립 쿨타임)")]
    public int laserDamage = 30;
    public float laserBarrageCooldown = 12.0f;
    public float laserBarrageDuration = 5.0f;
    public float laserSpawnInterval = 0.5f;
    public int lasersPerSpawn = 1;
    public float laserWarningTime = 1.0f;

    [Header("5. 공통 패턴 - 랜덤 칼날 비(Blade Rain)")]
    public float bladeCooldown = 15.0f;
    private float lastBladeTime = 0f;
    public GameObject bladePrefab;
    public int bladeDamage = 20;
    public float bladeSpeed = 20f;
    public int bladeCount = 3;
    public float bladeInterval = 0.4f;
    public float bladeSpawnDistance = 12f;

    [Tooltip("⭐ 날아가는 방향(angle)에 더해질 검 이미지 보정 각도입니다. (기본 90: 손잡이가 위, 칼날이 진행 방향을 봅니다)")]
    public float bladeSpriteZAngle = 90f;

    public LayerMask groundLayer;

    // ==========================================
    // ⭐ 시스템 및 레이어 설정
    // ==========================================
    [Header("레이저 시각 효과 (VFX)")]
    public GameObject laserWarningPrefab;
    public GameObject laserFirePrefab;

    [Header("피격 판정 레이어")]
    public LayerMask playerLayer;

    [Header("방 범위 설정 (이 보스가 활동할 방)")]
    public Transform roomMinX;
    public Transform roomMaxX;
    public Transform roomMinY;
    public Transform roomMaxY;

    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;

    private float lastLaserBarrageTime = 0f;
    private bool isLaserBarraging = false;

    private float autoLaserBaseLength = 1f;
    private float autoLaserThickness = 1f;

    private int currentFakePattern = -1;

    private bool isBinded = false;
    private Coroutine bindCoroutine;
    private Color bossBaseColor = Color.white;

    public class LaserGizmoData
    {
        public Vector3 pos;
        public float angle;
        public float length;
        public bool isFiring;
    }
    private List<LaserGizmoData> activeLasers = new List<LaserGizmoData>();

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();

        currentHp = maxHp;
        phase2ThresholdHp = Mathf.RoundToInt(maxHp * phase2HpRatio);
        qteThresholdHp = Mathf.RoundToInt(maxHp * qteHpRatio);

        if (sr != null) bossBaseColor = sr.color;

        if (laserFirePrefab != null)
        {
            SpriteRenderer prefabSr = laserFirePrefab.GetComponent<SpriteRenderer>();
            if (prefabSr != null)
            {
                autoLaserBaseLength = prefabSr.bounds.size.x;
                autoLaserThickness = prefabSr.bounds.size.y;
                if (autoLaserBaseLength <= 0f) autoLaserBaseLength = 1f;
            }
        }

        if (cutsceneManager != null)
        {
            cutsceneAnim = cutsceneManager.GetComponentInChildren<Animator>();
        }
    }

    void Start()
    {
        if (sr != null) sr.enabled = false;
    }

    // ==========================================
    // ⭐ 방 진입 감지 및 인트로 연출 로직
    // ==========================================
    [PunRPC]
    void RPC_TriggerIntroCutscene()
    {
        if (hasIntroPlayed) return;
        hasIntroPlayed = true;

        StartIntroCutscene();
    }

    public void StartIntroCutscene()
    {
        isIntroRunning = true;

        if (sr != null) sr.enabled = false;

        SetPlayerMovement(false);

        if (introCutsceneManager != null) introCutsceneManager.SetActive(true);

        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(IntroRoutine());
        }
    }

    IEnumerator IntroRoutine()
    {
        yield return new WaitForSeconds(introDuration);
        photonView.RPC("RPC_EndIntroCutscene", RpcTarget.All);
    }

    [PunRPC]
    void RPC_EndIntroCutscene()
    {
        isIntroRunning = false;

        if (introCutsceneManager != null) introCutsceneManager.SetActive(false);
        if (sr != null) sr.enabled = true;

        SetPlayerMovement(true);

        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;

        Debug.Log($"🎬 [{gameObject.name}] 인트로 화면 깨짐 연출 종료! 보스 등장 및 전투 시작!");
    }

    void Update()
    {
        // ⭐ 인트로가 실행 중이거나 전멸기로 인한 1페이즈 리셋 중일 때는 동작 일시 정지!
        if (isIntroRunning || isResetting) return;

        // ⭐ [핵심 추가] 방장이 실시간으로 누군가 죽었는지 감시
        if (PhotonNetwork.IsMasterClient && !isDead)
        {
            if (CheckPlayerDeathAndReset()) return; // 누군가 죽어서 리셋시켰다면 Update 조기 종료
        }

        if (activePhase2Sword != null)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (isPhase2SwordTracking && targetPlayer != null)
                {
                    swordTargetPos = targetPlayer.position + new Vector3(0f, 2.5f, 0f);
                }

                float smoothTime = isPhase2SwordTracking ? 0.3f : 0.05f;
                activePhase2Sword.transform.position = Vector3.SmoothDamp(
                    activePhase2Sword.transform.position,
                    swordTargetPos,
                    ref currentSwordVelocity,
                    smoothTime,
                    50f,
                    Time.deltaTime
                );

                Vector3 lookTarget = (isPhase2SwordTracking && targetPlayer != null) ? targetPlayer.position : swordTargetPos;
                Vector3 moveDir = lookTarget - activePhase2Sword.transform.position;

                if (moveDir.sqrMagnitude > 0.01f)
                {
                    float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
                    Quaternion targetRot = Quaternion.Euler(0, 0, angle + 90f);
                    float rotSpeed = isPhase2SwordTracking ? 8f : 25f;
                    activePhase2Sword.transform.rotation = Quaternion.Slerp(activePhase2Sword.transform.rotation, targetRot, Time.deltaTime * rotSpeed);

                    SpriteRenderer swordSr = activePhase2Sword.GetComponent<SpriteRenderer>();
                    if (swordSr != null) swordSr.flipX = (moveDir.x < 0);
                }
            }
            else
            {
                activePhase2Sword.transform.position = Vector3.Lerp(activePhase2Sword.transform.position, netSwordPos, Time.deltaTime * 15f);
                activePhase2Sword.transform.rotation = Quaternion.Slerp(activePhase2Sword.transform.rotation, netSwordRot, Time.deltaTime * 15f);

                SpriteRenderer swordSr = activePhase2Sword.GetComponent<SpriteRenderer>();
                if (swordSr != null) swordSr.flipX = netSwordFlipX;
            }
        }

        if (!PhotonNetwork.IsMasterClient) return;
        if (isDead) return;

        if (!hasIntroPlayed)
        {
            FindTargetInMyRoom();
            if (targetPlayer != null)
            {
                photonView.RPC("RPC_TriggerIntroCutscene", RpcTarget.All);
            }
            return;
        }

        if (isBinded || isWaitingForPhase2 || isGimmickRunning || isGroggy || isWaitingForQTE || isQTERunning) return;

        FindTargetInMyRoom();

        if (Time.time >= lastLaserBarrageTime + laserBarrageCooldown && !isLaserBarraging)
        {
            StartCoroutine(LaserBarrageMasterRoutine());
        }

        if (Time.time >= lastWaveTime + waveCooldown)
        {
            lastWaveTime = Time.time;
            lastAttackTime = Time.time;
            if (anim != null) anim.SetBool("isMoving", false);
            photonView.RPC("RPC_TriggerWaveSlam", RpcTarget.All);
            return;
        }

        if (Time.time >= lastBladeTime + bladeCooldown)
        {
            lastBladeTime = Time.time;
            lastAttackTime = Time.time;
            if (anim != null) anim.SetBool("isMoving", false);
            photonView.RPC("RPC_TriggerBladeRain", RpcTarget.All);
            return;
        }

        if (isPhase2Started)
        {
            if (Time.time >= lastPhase2SwordTime + phase2SwordCooldown)
            {
                lastPhase2SwordTime = Time.time;
                lastAttackTime = Time.time;
                if (anim != null) anim.SetBool("isMoving", false);
                StartCoroutine(Phase2SwordMasterRoutine());
                return;
            }
        }

        if (targetPlayer != null)
        {
            float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);

            if (horizontalDistance <= attackRange)
            {
                hasEnteredAttackRange = true;

                if (Time.time >= lastAttackTime + attackCooldown)
                {
                    ExecuteRandomAttack();
                }
                else
                {
                    if (targetPlayer.position.x < transform.position.x) isFacingLeft = false;
                    else if (targetPlayer.position.x > transform.position.x) isFacingLeft = true;

                    if (sr != null) sr.flipX = isFacingLeft;
                    if (anim != null) anim.SetBool("isMoving", false);
                }
            }
            else if (hasEnteredAttackRange && horizontalDistance >= teleportTriggerDistance && Time.time >= lastTeleportTime + teleportCooldown)
            {
                TeleportToPlayerAndAttack();
            }
            else
            {
                Vector2 groundTargetPos = new Vector2(targetPlayer.position.x, transform.position.y);
                Vector2 nextPos = Vector2.MoveTowards(transform.position, groundTargetPos, moveSpeed * Time.deltaTime);

                if (roomMinX != null && roomMaxX != null) nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
                if (roomMinY != null && roomMaxY != null) nextPos.y = Mathf.Clamp(nextPos.y, roomMinY.position.y, roomMaxY.position.y);

                if (nextPos.x < transform.position.x) isFacingLeft = false;
                else if (nextPos.x > transform.position.x) isFacingLeft = true;

                if (sr != null) sr.flipX = isFacingLeft;
                transform.position = nextPos;

                if (anim != null) anim.SetBool("isMoving", true);
            }
        }
        else
        {
            hasEnteredAttackRange = false;
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    // ==========================================
    // ⭐ [신규 추가] 플레이어 사망 감지 로직
    // ==========================================
    bool CheckPlayerDeathAndReset()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            // 한 명이라도 죽어있거나 체력이 0 이하인 상태를 포착하면
            if (pc != null && (pc.isDead || pc.currentHealth <= 0))
            {
                Debug.Log($"🚨 플레이어 전멸 감지! 연대 책임으로 보스전이 1페이즈로 강제 초기화됩니다.");

                // 모든 방의 보스에게 "1페이즈로 돌아가라!" 명령 하달
                Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
                foreach (Boss2Controller boss in allBosses)
                {
                    if (boss.gameObject.activeInHierarchy && !boss.isDead)
                    {
                        boss.photonView.RPC("RPC_ResetToPhase1", RpcTarget.All);
                    }
                }
                return true; // 리셋을 진행했으므로 true 반환
            }
        }
        return false;
    }

    public Vector3 GetRoomCenter()
    {
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            return new Vector3((roomMinX.position.x + roomMaxX.position.x) / 2f, (roomMinY.position.y + roomMaxY.position.y) / 2f, 0f);
        }
        return transform.position;
    }

    public void ClearAllPatterns()
    {
        StopAllCoroutines();
        isLaserBarraging = false;
        isPhase2SwordTracking = false;

        foreach (GameObject dot in activeDotAreas) { if (dot != null) Destroy(dot); }
        activeDotAreas.Clear();
        myDotAreaCount = 0;

        if (activePhase2Sword != null) Destroy(activePhase2Sword);
        activeLasers.Clear();

        BossBlade[] blades = FindObjectsOfType<BossBlade>();
        foreach (var b in blades) Destroy(b.gameObject);

        BossShockwave[] waves = FindObjectsOfType<BossShockwave>();
        foreach (var w in waves) Destroy(w.gameObject);
    }

    public void SetPlayerMovement(bool canMove)
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                pc.enabled = canMove;
                if (!canMove)
                {
                    Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
                    if (rb != null) rb.velocity = Vector2.zero;

                    Animator pAnim = p.GetComponent<Animator>();
                    if (pAnim != null) pAnim.SetBool("isMoving", false);
                }
            }
        }
    }

    public void SetRealAssetsActive(bool active)
    {
        if (sr != null) sr.enabled = active;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            SpriteRenderer[] srs = p.GetComponentsInChildren<SpriteRenderer>();
            foreach (var s in srs)
            {
                s.enabled = active;
            }
        }
    }

    // ==========================================
    // ⭐ QTE 컷신 애니메이션 재생 로직
    // ==========================================
    public void TriggerQTEActionAnimation(int actionIndex)
    {
        photonView.RPC("RPC_PlayQTECutscene", RpcTarget.All, actionIndex);
    }

    [PunRPC]
    void RPC_PlayQTECutscene(int index)
    {
        if (!gameObject.activeInHierarchy) return;

        bool isMyRoomBoss = (gameObject.name.Contains("Room1") && PhotonNetwork.IsMasterClient) ||
                            (!gameObject.name.Contains("Room1") && !PhotonNetwork.IsMasterClient);

        if (!isMyRoomBoss) return;

        if (index >= 3)
        {
            Debug.Log($"🎬 [{gameObject.name}] QTE 3번째 성공. 연출을 생략하고 보스를 처형합니다.");
            return;
        }

        if (cutsceneManager != null) cutsceneManager.SetActive(true);
        if (cutsceneCamera != null) cutsceneCamera.SetActive(true);

        if (cutsceneAnim != null)
        {
            cutsceneAnim.gameObject.SetActive(true);
            StartCoroutine(PlayCutsceneRoutine("doCutscene" + index));
        }

        SetRealAssetsActive(false);
    }

    IEnumerator PlayCutsceneRoutine(string triggerName)
    {
        yield return null;
        if (cutsceneAnim != null)
        {
            cutsceneAnim.SetTrigger(triggerName);
        }
    }

    public void DeactivateCutsceneManager()
    {
        if (cutsceneManager != null) cutsceneManager.SetActive(false);
        if (cutsceneCamera != null) cutsceneCamera.SetActive(false);

        SetRealAssetsActive(true);
    }

    // ==========================================
    // ⭐ QTE (0% 처형) 기믹 동기화 로직
    // ==========================================
    void EnterWaitQTE()
    {
        isWaitingForQTE = true;
        Debug.Log($"⏳ [{gameObject.name}] 체력 0% 도달! 파트너 보스를 기다립니다.");

        ClearAllPatterns();
        isBinded = false;
        if (sr != null) sr.color = bossBaseColor;
        if (anim != null) anim.SetBool("isMoving", false);

        if (PhotonNetwork.IsMasterClient)
        {
            CheckBothBossesReadyForQTE();
        }
    }

    public void CheckBothBossesReadyForQTE()
    {
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        bool allReady = true;

        foreach (Boss2Controller boss in allBosses)
        {
            if (boss.gameObject.activeInHierarchy && !boss.isDead)
            {
                if (!boss.isWaitingForQTE)
                {
                    allReady = false;
                    break;
                }
            }
        }

        if (allReady)
        {
            Debug.Log("🔥 [방장] 두 보스 모두 체력 0% 달성! 최후의 처형 QTE 일제히 시작!");
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                {
                    boss.photonView.RPC("RPC_StartQTEPrep", RpcTarget.All);
                }
            }
        }
    }

    [PunRPC]
    void RPC_StartQTEPrep()
    {
        if (!gameObject.activeInHierarchy) return;

        isWaitingForQTE = false;
        isQTERunning = true;

        ClearAllPatterns();
        SetPlayerMovement(false);

        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetTrigger("doQTEPrep");
        }

        StartCoroutine(QTEPrepRoutine());
    }

    IEnumerator QTEPrepRoutine()
    {
        yield return new WaitForSeconds(qteAnimationDuration);

        bool isMyRoomBoss = (gameObject.name.Contains("Room1") && PhotonNetwork.IsMasterClient) ||
                            (!gameObject.name.Contains("Room1") && !PhotonNetwork.IsMasterClient);

        if (isMyRoomBoss)
        {
            QTEManager qteManager = FindObjectOfType<QTEManager>();
            if (qteManager != null)
            {
                qteManager.StartQTE(this);
            }
        }
    }

    [PunRPC]
    public void RPC_SubmitQTEResult(bool isSuccess)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        if (!isSuccess)
        {
            globalQteSubmittedPlayers = 0;
            foreach (Boss2Controller boss in FindObjectsOfType<Boss2Controller>())
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                    boss.photonView.RPC("RPC_FailQTE", RpcTarget.All);
            }
            return;
        }

        globalQteSubmittedPlayers++;

        int requiredPlayers = PhotonNetwork.CurrentRoom.PlayerCount;

        if (globalQteSubmittedPlayers >= requiredPlayers)
        {
            globalQteSubmittedPlayers = 0;
            foreach (Boss2Controller boss in FindObjectsOfType<Boss2Controller>())
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                    boss.photonView.RPC("RPC_SuccessQTE", RpcTarget.All);
            }
        }
    }

    [PunRPC]
    void RPC_FailQTE()
    {
        if (!gameObject.activeInHierarchy) return;

        Debug.Log($"💀 [{gameObject.name}] 처형 실패! 보스의 체력이 50%로 회복되며 2페이즈로 돌아갑니다.");
        isQTERunning = false;

        DeactivateCutsceneManager();
        SetPlayerMovement(true);
        ClearAllPatterns();

        currentHp = phase2ThresholdHp;

        if (gameObject.name.Contains("Room1")) RestoreAllPlayersHealth();

        QTEManager qteManager = FindObjectOfType<QTEManager>();
        if (qteManager != null && qteManager.qtePanel != null) qteManager.qtePanel.SetActive(false);

        StartCoroutine(Phase2ResetFromQTERoutine());
    }

    IEnumerator Phase2ResetFromQTERoutine()
    {
        isGroggy = true;
        yield return new WaitForSeconds(0.5f);
        isGroggy = false;

        lastAttackTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;
        lastBladeTime = Time.time;
    }

    [PunRPC]
    void RPC_SuccessQTE()
    {
        if (!gameObject.activeInHierarchy) return;

        Debug.Log($"🎯 [{gameObject.name}] 처형 완벽 성공! 보스가 사망합니다.");
        isQTERunning = false;

        DeactivateCutsceneManager();
        SetPlayerMovement(true);

        Die();
    }

    // ==========================================
    // ⭐ 2페이즈 1번 기믹 (추적 검 & 장판 위치 공유 시스템)
    // ==========================================
    IEnumerator Phase2SwordMasterRoutine()
    {
        float dir = isFacingLeft ? phase2SwordSpawnOffset.x : -phase2SwordSpawnOffset.x;
        Vector3 startPos = transform.position + new Vector3(dir, phase2SwordSpawnOffset.y, 0f);

        photonView.RPC("RPC_SpawnPhase2Sword", RpcTarget.All, startPos);
        photonView.RPC("RPC_SetSwordTracking", RpcTarget.All, true);

        float trackingDuration = phase2SwordFollowCount * phase2SwordFollowInterval;
        yield return new WaitForSeconds(trackingDuration);

        if (targetPlayer == null) FindTargetInMyRoom();
        Vector3 tPos = targetPlayer != null ? targetPlayer.position : transform.position;

        Vector3 groundDropPos = tPos;
        RaycastHit2D hit = Physics2D.Raycast(tPos, Vector2.down, 50f, groundLayer);

        if (hit.collider != null)
        {
            groundDropPos = new Vector3(hit.point.x, hit.point.y + phase2DotAreaYOffset, 0f);
        }
        else if (roomMinY != null)
        {
            groundDropPos.y = roomMinY.position.y + phase2DotAreaYOffset;
        }

        photonView.RPC("RPC_SetSwordTracking", RpcTarget.All, false);
        photonView.RPC("RPC_SetSwordTarget", RpcTarget.All, groundDropPos);

        yield return new WaitForSeconds(0.2f);

        bool isOverlapping = false;
        foreach (GameObject dot in activeDotAreas)
        {
            if (dot != null && Vector2.Distance(dot.transform.position, groundDropPos) <= dotAreaOverlapRadius)
            {
                isOverlapping = true;
                break;
            }
        }

        Vector3 offsetFromCenter = groundDropPos - GetRoomCenter();

        int newDotId = Random.Range(100000, 9999999);
        photonView.RPC("RPC_CreateSharedDotArea", RpcTarget.All, offsetFromCenter, isOverlapping, newDotId);
    }

    [PunRPC]
    void RPC_SetSwordTracking(bool isTracking) { isPhase2SwordTracking = isTracking; }

    [PunRPC]
    void RPC_SetSwordTarget(Vector3 pos) { swordTargetPos = pos; }

    [PunRPC]
    void RPC_SpawnPhase2Sword(Vector3 pos)
    {
        if (phase2SwordPrefab != null)
        {
            if (activePhase2Sword != null) Destroy(activePhase2Sword);
            swordTargetPos = pos;
            currentSwordVelocity = Vector3.zero;

            netSwordPos = pos;
            netSwordRot = Quaternion.identity;
            netSwordFlipX = false;

            activePhase2Sword = Instantiate(phase2SwordPrefab, pos, Quaternion.identity);
        }
    }

    public void SpawnPhantomDotArea(Vector3 offset, int dotId, bool isOverlapping)
    {
        Vector3 phantomPos = GetRoomCenter() + offset + new Vector3(phantomDotAreaOffset.x, phantomDotAreaOffset.y, 0f);
        GameObject prefabToUse = phantomDotAreaPrefab != null ? phantomDotAreaPrefab : phase2DotAreaPrefab;

        if (prefabToUse != null)
        {
            GameObject phantom = Instantiate(prefabToUse, phantomPos, Quaternion.identity);
            phantom.name = isOverlapping ? "OverlappedPhantom_" + dotId : "PhantomDot_" + dotId;

            if (phantomDotAreaPrefab == null)
            {
                Collider2D col = phantom.GetComponent<Collider2D>();
                if (col != null) col.enabled = false;

                MonoBehaviour dotScript = (MonoBehaviour)phantom.GetComponent("BossDotArea");
                if (dotScript != null) dotScript.enabled = false;

                SpriteRenderer sr = phantom.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    Color c = sr.color;
                    c.a = 0.4f;
                    sr.color = c;
                }
            }

            activeDotAreas.Add(phantom);
        }
    }

    [PunRPC]
    void RPC_CreateSharedDotArea(Vector3 offset, bool isOverlapping, int dotId)
    {
        if (activePhase2Sword != null) Destroy(activePhase2Sword);

        Vector3 realPos = GetRoomCenter() + offset;

        if (phase2DotAreaPrefab != null)
        {
            GameObject dot = Instantiate(phase2DotAreaPrefab, realPos, Quaternion.identity);
            dot.name = isOverlapping ? "OverlappedDot_" + dotId : "RealDot_" + dotId;
            activeDotAreas.Add(dot);
        }

        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller otherBoss in allBosses)
        {
            if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isDead)
            {
                otherBoss.SpawnPhantomDotArea(offset, dotId, isOverlapping);
            }
        }

        if (!isOverlapping)
        {
            myDotAreaCount++;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            int globalDotCount = 0;
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                {
                    globalDotCount += boss.myDotAreaCount;
                }
            }

            if (globalDotCount >= phase2MaxDotAreas)
            {
                foreach (Boss2Controller boss in allBosses)
                {
                    if (boss.gameObject.activeInHierarchy && !boss.isDead && !boss.isGroggy)
                    {
                        boss.photonView.RPC("RPC_FailPhase2AreaLimit", RpcTarget.All);
                    }
                }
            }
        }
    }

    public void ClearDotAreaBySkill(Vector3 hitCenter, float hitRadius)
    {
        List<int> idsToRemove = new List<int>();

        foreach (GameObject dot in activeDotAreas)
        {
            if (dot != null && Vector2.Distance(dot.transform.position, hitCenter) <= hitRadius)
            {
                string[] parts = dot.name.Split('_');
                if (parts.Length == 2 && int.TryParse(parts[1], out int dotId))
                {
                    idsToRemove.Add(dotId);
                }
            }
        }

        if (idsToRemove.Count > 0)
        {
            photonView.RPC("RPC_RequestDestroyDots", RpcTarget.MasterClient, idsToRemove.ToArray());
        }
    }

    [PunRPC]
    void RPC_RequestDestroyDots(int[] dotIds)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller boss in allBosses)
        {
            if (boss != null && boss.photonView != null)
            {
                boss.photonView.RPC("RPC_DestroyDots", RpcTarget.All, dotIds);
            }
        }
    }

    [PunRPC]
    void RPC_DestroyDots(int[] dotIds)
    {
        List<int> idsToDestroy = new List<int>(dotIds);

        for (int i = activeDotAreas.Count - 1; i >= 0; i--)
        {
            GameObject dot = activeDotAreas[i];
            if (dot != null)
            {
                string[] parts = dot.name.Split('_');
                if (parts.Length == 2 && int.TryParse(parts[1], out int id))
                {
                    if (idsToDestroy.Contains(id))
                    {
                        if (parts[0] == "RealDot")
                        {
                            myDotAreaCount = Mathf.Max(0, myDotAreaCount - 1);
                        }

                        Destroy(dot);
                        activeDotAreas.RemoveAt(i);
                    }
                }
            }
            else
            {
                activeDotAreas.RemoveAt(i);
            }
        }
    }

    void RestoreAllPlayersHealth()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.currentHealth = pc.maxHealth;

                if (pc.photonView.IsMine && pc.isDead)
                {
                    pc.ReviveAndTeleport();
                }
            }
        }
    }

    [PunRPC]
    void RPC_FailPhase2AreaLimit()
    {
        if (!gameObject.activeInHierarchy) return;

        ClearAllPatterns();

        if (gameObject.name.Contains("Room1")) RestoreAllPlayersHealth();

        currentHp = phase2ThresholdHp;
        StartCoroutine(Phase2ResetFromAreaLimitRoutine());
    }

    IEnumerator Phase2ResetFromAreaLimitRoutine()
    {
        isGroggy = true;
        if (anim != null) { anim.SetBool("isMoving", false); anim.SetTrigger("doGimmickPrep"); }
        yield return new WaitForSeconds(phase2ResetDelay);
        isGroggy = false;
        SetPlayerMovement(true);

        lastAttackTime = Time.time; lastWaveTime = Time.time; lastLaserBarrageTime = Time.time; lastPhase2SwordTime = Time.time; lastBladeTime = Time.time;
    }

    // ==========================================
    // ⭐ 1페이즈 리셋(초기화) 로직 
    // ==========================================
    [PunRPC]
    void RPC_ResetToPhase1()
    {
        if (!gameObject.activeInHierarchy) return;

        // ⭐ 리셋 플래그 켜기 (중복 호출 방지)
        isResetting = true;

        Vector3 explosionPos = GetRoomCenter() + gimmickAttackOffset;
        if (gimmickAttackEffectPrefab != null) { GameObject effect = Instantiate(gimmickAttackEffectPrefab, explosionPos, Quaternion.identity); Destroy(effect, 3f); }

        ClearAllPatterns();

        // 1명이라도 죽으면 연대책임이므로 양쪽 방 플레이어 체력 풀피로 다 살리기
        if (gameObject.name.Contains("Room1")) RestoreAllPlayersHealth();

        currentHp = maxHp;
        StartCoroutine(Phase1ResetRoutine());
    }

    IEnumerator Phase1ResetRoutine()
    {
        isGroggy = true;
        if (anim != null) { anim.SetBool("isMoving", false); anim.SetTrigger("doGimmickPrep"); }

        // 잠시 대기했다가 패턴 재개
        yield return new WaitForSeconds(phase2ResetDelay);

        isGroggy = false;
        isGimmickRunning = false;
        isPhase2Started = false;

        SetPlayerMovement(true);

        lastAttackTime = Time.time; lastBladeTime = Time.time; lastWaveTime = Time.time; lastLaserBarrageTime = Time.time; lastPhase2SwordTime = Time.time;

        // ⭐ 리셋 플래그 끄기 (다시 사망 감지 가능)
        isResetting = false;
    }

    void TeleportToPlayerAndAttack()
    {
        lastTeleportTime = Time.time;
        if (anim != null) anim.SetBool("isMoving", false);

        float dir = (targetPlayer.position.x > transform.position.x) ? -1f : 1f;
        float targetX = targetPlayer.position.x + (dir * teleportOffsetX);

        if (roomMinX != null && roomMaxX != null) targetX = Mathf.Clamp(targetX, roomMinX.position.x, roomMaxX.position.x);

        Vector3 newPos = new Vector3(targetX, transform.position.y, transform.position.z);
        bool faceLeft = targetPlayer.position.x < newPos.x;

        photonView.RPC("RPC_Teleport", RpcTarget.All, newPos, faceLeft);
        ExecuteRandomAttack();
    }

    [PunRPC]
    void RPC_Teleport(Vector3 newPos, bool faceLeft)
    {
        transform.position = newPos;
        isFacingLeft = faceLeft;
        if (sr != null) sr.flipX = isFacingLeft;
    }

    public void ApplyBind(float duration, Vector3 bindPos)
    {
        if (isDead || isWaitingForPhase2 || isGimmickRunning) return;
        photonView.RPC("RPC_ApplyBind", RpcTarget.All, duration);
    }

    [PunRPC]
    void RPC_ApplyBind(float duration)
    {
        if (!gameObject.activeInHierarchy || isDead || isWaitingForPhase2 || isGimmickRunning) return;

        if (bindCoroutine != null) StopCoroutine(bindCoroutine);
        bindCoroutine = StartCoroutine(BindRoutine(duration));
    }

    IEnumerator BindRoutine(float duration)
    {
        isBinded = true;
        lastAttackTime += duration; lastBladeTime += duration; lastWaveTime += duration; lastLaserBarrageTime += duration; lastPhase2SwordTime += duration;

        if (anim != null) anim.SetBool("isMoving", false);
        if (sr != null) sr.color = new Color(0.6f, 0.2f, 1f, 1f);

        yield return new WaitForSeconds(duration);

        isBinded = false;
        if (sr != null) sr.color = bossBaseColor;
        bindCoroutine = null;
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return;
        photonView.RPC("RPC_TakeDamage", RpcTarget.All, damage);
    }

    [PunRPC]
    void RPC_TakeDamage(int damage)
    {
        if (isDead || isIntroRunning || isGimmickRunning || isQTERunning || isWaitingForQTE) return;

        if (!isPhase2Started && currentHp > phase2ThresholdHp && (currentHp - damage) <= phase2ThresholdHp)
        {
            currentHp = phase2ThresholdHp;
            if (!isWaitingForPhase2) EnterWaitPhase2();
        }
        else if (currentHp > 0 && (currentHp - damage) <= 0)
        {
            currentHp = 0;
            if (!isWaitingForQTE) EnterWaitQTE();
        }
        else
        {
            currentHp -= damage;
            if (!isBinded && !isWaitingForPhase2 && !isWaitingForQTE && gameObject.activeInHierarchy) StartCoroutine(HitFlashRoutine());
        }
    }

    void EnterWaitPhase2()
    {
        isWaitingForPhase2 = true;
        StopAllCoroutines(); isLaserBarraging = false; isBinded = false;
        if (sr != null) sr.color = bossBaseColor;
        if (anim != null) anim.SetBool("isMoving", false);

        if (PhotonNetwork.IsMasterClient) CheckBothBossesReadyForPhase2();
    }

    public void CheckBothBossesReadyForPhase2()
    {
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        bool allReady = true;

        foreach (Boss2Controller boss in allBosses)
        {
            if (boss.gameObject.activeInHierarchy && !boss.isDead)
            {
                if (!boss.isWaitingForPhase2 && !boss.isPhase2Started) { allReady = false; break; }
            }
        }

        if (allReady)
        {
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead) boss.photonView.RPC("RPC_StartGimmickPrep", RpcTarget.All);
            }
        }
    }

    [PunRPC]
    void RPC_StartGimmickPrep()
    {
        if (!gameObject.activeInHierarchy) return;

        isWaitingForPhase2 = false; isGimmickRunning = true; isPhase2SwordTracking = false;
        if (anim != null) { anim.SetBool("isMoving", false); anim.SetTrigger("doGimmickPrep"); }
        if (PhotonNetwork.IsMasterClient) StartCoroutine(GimmickRoutine());
    }

    IEnumerator GimmickRoutine()
    {
        yield return new WaitForSeconds(gimmickPrepTime);

        Vector3 explosionPos = transform.position;
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            float centerX = (roomMinX.position.x + roomMaxX.position.x) / 2f;
            float centerY = (roomMinY.position.y + roomMaxY.position.y) / 2f;
            explosionPos = new Vector3(centerX, centerY, 0f);
        }
        explosionPos += gimmickAttackOffset;
        photonView.RPC("RPC_SpawnGimmickEffect", RpcTarget.All, explosionPos);

        yield return new WaitForSeconds(0.1f);

        if (PhotonNetwork.IsMasterClient)
        {
            Boss2Controller[] allAliveBosses = FindObjectsOfType<Boss2Controller>();
            List<Boss2Controller> validBosses = new List<Boss2Controller>();

            foreach (var b in allAliveBosses) if (b.gameObject.activeInHierarchy && !b.isDead) validBosses.Add(b);

            if (validBosses.Count > 0 && validBosses[0] == this)
            {
                bool allRoomsSuccess = true;
                foreach (Boss2Controller boss in validBosses)
                {
                    if (!boss.IsCrossRoomGimmickSuccess()) { allRoomsSuccess = false; break; }
                }

                if (allRoomsSuccess)
                {
                    foreach (Boss2Controller boss in validBosses) boss.photonView.RPC("RPC_StartPhase2", RpcTarget.All);
                }
                else
                {
                    foreach (Boss2Controller boss in validBosses) boss.photonView.RPC("RPC_ResetToPhase1", RpcTarget.All);
                }
            }
        }
    }

    [PunRPC]
    void RPC_SpawnGimmickEffect(Vector3 pos)
    {
        if (gimmickAttackEffectPrefab != null) { GameObject effect = Instantiate(gimmickAttackEffectPrefab, pos, Quaternion.identity); Destroy(effect, 3f); }
    }

    public bool IsCrossRoomGimmickSuccess()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        bool isGuestInRoom = false;
        bool isMyRoom1P = gameObject.name.Contains("Room1");

        foreach (GameObject p in players)
        {
            Vector3 pPos = p.transform.position;
            bool isInside = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;
            if (isInside)
            {
                PlayerController pc = p.GetComponent<PlayerController>();
                if (pc != null)
                {
                    bool isPlayer1 = pc.photonView.Owner.IsMasterClient;
                    if (isMyRoom1P && !isPlayer1) isGuestInRoom = true;
                    else if (!isMyRoom1P && isPlayer1) isGuestInRoom = true;
                }
            }
        }
        return isGuestInRoom;
    }

    [PunRPC] void RPC_BroadcastGimmickResult(bool success) { }

    [PunRPC]
    void RPC_StartPhase2()
    {
        if (!gameObject.activeInHierarchy) return;

        activeLasers.Clear();
        StartCoroutine(Phase2DelayRoutine());
    }

    IEnumerator Phase2DelayRoutine()
    {
        isGimmickRunning = false; isPhase2Started = true; isGroggy = true;
        if (anim != null) anim.SetBool("isMoving", false);

        if (gameObject.name.Contains("Room1")) TeleportPlayerToMyRoom(true);
        else TeleportPlayerToMyRoom(false);

        yield return new WaitForSeconds(postGimmickDelay);
        isGroggy = false;
        lastAttackTime = Time.time; lastBladeTime = Time.time; lastWaveTime = Time.time; lastLaserBarrageTime = Time.time; lastPhase2SwordTime = Time.time;
    }

    void TeleportPlayerToMyRoom(bool isMasterClientPlayer)
    {
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null) return;
        float centerX = (roomMinX.position.x + roomMaxX.position.x) / 2f;
        float centerY = (roomMinY.position.y + roomMaxY.position.y) / 2f;
        Vector3 centerPos = new Vector3(centerX, centerY, 0f);

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PhotonView pv = p.GetComponent<PhotonView>();
            if (pv != null && pv.Owner.IsMasterClient == isMasterClientPlayer)
            {
                if (pv.IsMine) p.transform.position = centerPos;
            }
        }
    }

    IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            sr.color = new Color(1f, 0.3f, 0.3f);
            yield return new WaitForSeconds(0.1f);
            if (!isBinded && !isWaitingForPhase2 && !isGimmickRunning) sr.color = bossBaseColor;
        }
    }

    // ⭐ 사망 애니메이션 재생 및 소멸 로직
    public void Die()
    {
        isDead = true;

        StopAllCoroutines();
        isLaserBarraging = false;
        activeLasers.Clear();

        Collider2D coll = GetComponent<Collider2D>();
        if (coll != null) coll.enabled = false;

        if (anim != null) anim.SetTrigger("doDie");

        StartCoroutine(DieRoutine());
    }

    IEnumerator DieRoutine()
    {
        yield return new WaitForSeconds(deathAnimationDuration);

        FinalBossEntranceManager finalManager = FindObjectOfType<FinalBossEntranceManager>();
        if (finalManager != null)
        {
            finalManager.RegisterBossDeath();
        }

        gameObject.SetActive(false);
        Debug.Log($"💀 [{gameObject.name}] 보스2 소멸 및 최종 연출 대기");
    }

    void ExecuteRandomAttack()
    {
        lastAttackTime = Time.time;
        if (anim != null) anim.SetBool("isMoving", false);
        int randomPattern = Random.Range(0, 3);
        bool isFake = false;
        if (randomPattern < 2) isFake = Random.Range(0, 100) < fakeChance;

        if (isFake)
        {
            Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
            foreach (Boss2Controller otherBoss in allBosses)
            {
                if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2 && !otherBoss.isGimmickRunning)
                    otherBoss.lastAttackTime = Time.time + 5.0f;
            }

            if (randomPattern == 0) photonView.RPC("RPC_StartFakeSlash", RpcTarget.All);
            else if (randomPattern == 1) photonView.RPC("RPC_StartFakeSlam", RpcTarget.All);
        }
        else
        {
            if (randomPattern == 0) photonView.RPC("RPC_DoNormalSlash", RpcTarget.All);
            else if (randomPattern == 1) photonView.RPC("RPC_DoNormalSlam", RpcTarget.All);
            else if (randomPattern == 2) photonView.RPC("RPC_DoCombo", RpcTarget.All);
        }
    }

    public void FireCrossRoomImpact()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller otherBoss in allBosses)
        {
            if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2 && !otherBoss.isGimmickRunning)
            {
                otherBoss.lastAttackTime = Time.time;
                if (currentFakePattern == 0) otherBoss.photonView.RPC("RPC_DoSlashImpact", RpcTarget.All);
                else if (currentFakePattern == 1) otherBoss.photonView.RPC("RPC_DoSlamImpact", RpcTarget.All);
            }
        }
    }

    [PunRPC] void RPC_TriggerBladeRain() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; if (anim != null) anim.SetTrigger("doBladeRain"); }

    public void CastBladeRain()
    {
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;
        StartCoroutine(BladeRainRoutine());
    }

    IEnumerator BladeRainRoutine()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float[] possibleAngles = { -45f, -60f, -90f, -120f, -135f };

        for (int i = 0; i < bladeCount; i++)
        {
            if (isWaitingForPhase2 || isGimmickRunning || isGroggy) yield break;
            foreach (GameObject p in players)
            {
                if (p != null)
                {
                    Vector3 pPos = p.transform.position;
                    bool isInsideRoom = false;
                    if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                    {
                        isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;
                    }

                    if (isInsideRoom)
                    {
                        float randomAngle = possibleAngles[Random.Range(0, possibleAngles.Length)];
                        float reverseAngle = randomAngle + 180f;
                        float dirX = Mathf.Cos(reverseAngle * Mathf.Deg2Rad);
                        float dirY = Mathf.Sin(reverseAngle * Mathf.Deg2Rad);
                        Vector3 spawnPos = p.transform.position + new Vector3(dirX, dirY, 0f).normalized * bladeSpawnDistance;
                        photonView.RPC("RPC_SpawnBlade", RpcTarget.All, spawnPos, randomAngle);
                    }
                }
            }
            yield return new WaitForSeconds(bladeInterval);
        }
    }

    [PunRPC]
    void RPC_SpawnBlade(Vector3 pos, float angle)
    {
        if (bladePrefab == null || isWaitingForPhase2 || isGimmickRunning) return;

        GameObject blade = Instantiate(bladePrefab, pos, Quaternion.identity);
        BossBlade script = blade.GetComponent<BossBlade>();

        if (script != null)
        {
            script.Setup(bladeDamage, bladeSpeed, playerLayer, groundLayer, PhotonNetwork.IsMasterClient, angle);
        }

        SpriteRenderer bladeSr = blade.GetComponentInChildren<SpriteRenderer>();
        if (bladeSr != null)
        {
            bladeSr.transform.localRotation = Quaternion.Euler(0, 0, angle + bladeSpriteZAngle);
        }
    }

    [PunRPC] void RPC_StartFakeSlash() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; currentFakePattern = 0; if (anim != null) anim.SetTrigger("doFakeSlash"); }
    [PunRPC] void RPC_StartFakeSlam() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; currentFakePattern = 1; if (anim != null) anim.SetTrigger("doFakeSlam"); }
    [PunRPC] void RPC_DoNormalSlash() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; if (anim != null) anim.SetTrigger("doSlash"); }
    [PunRPC] void RPC_DoSlashImpact() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; if (anim != null) anim.SetTrigger("doSlashImpact"); }
    [PunRPC] void RPC_DoNormalSlam() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; if (anim != null) anim.SetTrigger("doSlam"); }
    [PunRPC] void RPC_DoSlamImpact() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; if (anim != null) anim.SetTrigger("doSlamImpact"); }
    [PunRPC] void RPC_TriggerWaveSlam() { if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return; if (anim != null) anim.SetTrigger("doWaveSlam"); }

    [PunRPC]
    void RPC_DoCombo()
    {
        if (!gameObject.activeInHierarchy || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;

        StartCoroutine(ComboRoutine());
    }

    IEnumerator ComboRoutine()
    {
        if (anim != null) anim.SetTrigger("doSlash");
        float timer = 0f;
        while (timer < comboDelay)
        {
            if (isDead || isWaitingForPhase2 || isGimmickRunning || isGroggy) yield break;
            timer += Time.deltaTime;
            yield return null;
        }
        if (anim != null) anim.SetTrigger("doSlam");
    }

    public void SpawnShockwave()
    {
        if (shockwavePrefab == null || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;
        Vector3 spawnPos = transform.position + new Vector3(0f, waveSpawnYOffset, 0f);

        GameObject waveRight = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        BossShockwave scriptRight = waveRight.GetComponent<BossShockwave>();
        if (scriptRight != null) scriptRight.Setup(1f, waveDamage, shockwaveSpeed, playerLayer, PhotonNetwork.IsMasterClient);

        GameObject waveLeft = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        BossShockwave scriptLeft = waveLeft.GetComponent<BossShockwave>();
        if (scriptLeft != null) scriptLeft.Setup(-1f, waveDamage, shockwaveSpeed, playerLayer, PhotonNetwork.IsMasterClient);
    }

    public void CheckHit()
    {
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;

        float direction = isFacingLeft ? 1f : -1f;
        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slashHitOffset.y);
        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(finalHitPos, slashHitSize, 0f, playerLayer);
        foreach (Collider2D player in hitPlayers)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.TakeDamage(slashDamage);
        }
    }

    public void CheckSlamHit()
    {
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;

        float direction = isFacingLeft ? 1f : -1f;
        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slamHitOffset.y);
        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(finalHitPos, slamHitSize, 0f, playerLayer);
        foreach (Collider2D player in hitPlayers)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.TakeDamage(slamDamage);
        }
    }

    IEnumerator LaserBarrageMasterRoutine()
    {
        isLaserBarraging = true;
        lastLaserBarrageTime = Time.time;
        float timer = 0f;

        while (timer < laserBarrageDuration)
        {
            if (isWaitingForPhase2 || isGimmickRunning || isGroggy) yield break;

            for (int i = 0; i < lasersPerSpawn; i++)
            {
                float angle = Random.Range(0f, 360f);
                float rx = transform.position.x;
                float ry = transform.position.y;

                if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                {
                    float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);

                    float minSafeX = roomMinX.position.x;
                    float maxSafeX = roomMaxX.position.x;
                    if (dirX > 0) maxSafeX -= dirX * autoLaserBaseLength;
                    else minSafeX -= dirX * autoLaserBaseLength;

                    float minSafeY = roomMinY.position.y;
                    float maxSafeY = roomMaxY.position.y;
                    if (dirY > 0) maxSafeY -= dirY * autoLaserBaseLength;
                    else minSafeY -= dirY * autoLaserBaseLength;

                    if (minSafeX > maxSafeX) { float mid = (minSafeX + maxSafeX) / 2f; minSafeX = mid; maxSafeX = mid; }
                    if (minSafeY > maxSafeY) { float mid = (minSafeY + maxSafeY) / 2f; minSafeY = mid; maxSafeY = mid; }

                    rx = Random.Range(minSafeX, maxSafeX);
                    ry = Random.Range(minSafeY, maxSafeY);
                }

                Vector3 spawnPos = new Vector3(rx, ry, 0f);
                float finalLength = 20f;

                if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                {
                    float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);

                    float tX = float.MaxValue;
                    if (Mathf.Abs(dirX) > 0.0001f) tX = dirX > 0 ? (roomMaxX.position.x - rx) / dirX : (roomMinX.position.x - rx) / dirX;

                    float tY = float.MaxValue;
                    if (Mathf.Abs(dirY) > 0.0001f) tY = dirY > 0 ? (roomMaxY.position.y - ry) / dirY : (roomMinY.position.y - ry) / dirY;

                    finalLength = Mathf.Min(tX, tY);
                }

                photonView.RPC("RPC_SpawnSingleLaser", RpcTarget.All, spawnPos, angle, finalLength);
            }

            yield return new WaitForSeconds(laserSpawnInterval);
            timer += laserSpawnInterval;
        }

        isLaserBarraging = false;
    }

    [PunRPC]
    void RPC_SpawnSingleLaser(Vector3 pos, float angle, float length)
    {
        if (!gameObject.activeInHierarchy || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;

        StartCoroutine(SingleLaserRoutine(pos, angle, length));
    }

    IEnumerator SingleLaserRoutine(Vector3 pos, float angle, float length)
    {
        LaserGizmoData gizmo = new LaserGizmoData { pos = pos, angle = angle, length = length, isFiring = false };
        activeLasers.Add(gizmo);

        GameObject warningObj = null;
        if (laserWarningPrefab != null)
        {
            warningObj = Instantiate(laserWarningPrefab, pos, Quaternion.Euler(0, 0, angle));
            float scaleRatio = length / autoLaserBaseLength;
            warningObj.transform.localScale = new Vector3(warningObj.transform.localScale.x * scaleRatio, warningObj.transform.localScale.y, 1f);

            Destroy(warningObj, laserWarningTime);
        }

        yield return new WaitForSeconds(laserWarningTime);

        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
        {
            activeLasers.Remove(gizmo);
            yield break;
        }

        gizmo.isFiring = true;

        GameObject fireObj = null;
        if (laserFirePrefab != null)
        {
            fireObj = Instantiate(laserFirePrefab, pos, Quaternion.Euler(0, 0, angle));
            float scaleRatio = length / autoLaserBaseLength;
            fireObj.transform.localScale = new Vector3(fireObj.transform.localScale.x * scaleRatio, fireObj.transform.localScale.y, 1f);
            Destroy(fireObj, 0.3f);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
            float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);
            Vector2 boxCenter = (Vector2)pos + new Vector2(dirX, dirY) * (length / 2f);
            Vector2 actualBoxSize = new Vector2(length, autoLaserThickness);

            Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(boxCenter, actualBoxSize, angle, playerLayer);
            foreach (Collider2D player in hitPlayers)
            {
                PlayerController pc = player.GetComponent<PlayerController>();
                if (pc != null) pc.TakeDamage(laserDamage);
            }
        }

        yield return new WaitForSeconds(0.3f);
        activeLasers.Remove(gizmo);
    }

    void FindTargetInMyRoom() { GameObject[] players = GameObject.FindGameObjectsWithTag("Player"); float minDistance = Mathf.Infinity; targetPlayer = null; if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null) return; foreach (GameObject p in players) { Vector3 pPos = p.transform.position; bool isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y; if (isInsideRoom) { float dist = Vector2.Distance(transform.position, pPos); if (dist < minDistance) { minDistance = dist; targetPlayer = p.transform; } } } }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            bool isMoving = (anim != null) ? anim.GetBool("isMoving") : false;
            stream.SendNext(isMoving);
            stream.SendNext(isFacingLeft);

            if (activePhase2Sword != null)
            {
                stream.SendNext(true);
                stream.SendNext(activePhase2Sword.transform.position);
                stream.SendNext(activePhase2Sword.transform.rotation);

                SpriteRenderer swordSr = activePhase2Sword.GetComponent<SpriteRenderer>();
                stream.SendNext(swordSr != null ? swordSr.flipX : false);
            }
            else
            {
                stream.SendNext(false);
            }
        }
        else
        {
            bool receivedIsMoving = (bool)stream.ReceiveNext();
            if (anim != null) { anim.SetBool("isMoving", receivedIsMoving); }
            isFacingLeft = (bool)stream.ReceiveNext();
            if (sr != null) { sr.flipX = isFacingLeft; }

            bool hasSword = (bool)stream.ReceiveNext();
            if (hasSword)
            {
                netSwordPos = (Vector3)stream.ReceiveNext();
                netSwordRot = (Quaternion)stream.ReceiveNext();
                netSwordFlipX = (bool)stream.ReceiveNext();
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null) { Gizmos.color = Color.green; float width = roomMaxX.position.x - roomMinX.position.x; float height = roomMaxY.position.y - roomMinY.position.y; Vector3 center = new Vector3(roomMinX.position.x + width / 2f, roomMinY.position.y + height / 2f, 0f); Gizmos.DrawWireCube(center, new Vector3(width, height, 0f)); }

        Vector3 gimmickPos = transform.position;
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            float centerX = (roomMinX.position.x + roomMaxX.position.x) / 2f;
            float centerY = (roomMinY.position.y + roomMaxY.position.y) / 2f;
            gimmickPos = new Vector3(centerX, centerY, 0f);
        }
        gimmickPos += gimmickAttackOffset;

        Gizmos.color = isGimmickRunning ? Color.red : new Color(1f, 0f, 0f, 0.3f);
        Gizmos.DrawWireSphere(gimmickPos, gimmickAttackRadius);
        Gizmos.DrawLine(gimmickPos + new Vector3(-gimmickAttackRadius, -gimmickAttackRadius, 0), gimmickPos + new Vector3(gimmickAttackRadius, gimmickAttackRadius, 0));
        Gizmos.DrawLine(gimmickPos + new Vector3(gimmickAttackRadius, -gimmickAttackRadius, 0), gimmickPos + new Vector3(-gimmickAttackRadius, gimmickAttackRadius, 0));

        if (isGimmickRunning)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawIcon(gimmickPos + Vector3.up * (gimmickAttackRadius + 1f), "d_Warning", true);
        }

        Gizmos.color = new Color(0.6f, 0f, 1f, 0.8f);
        Vector3 leftSwordPos = transform.position + new Vector3(phase2SwordSpawnOffset.x, phase2SwordSpawnOffset.y, 0f);
        Vector3 rightSwordPos = transform.position + new Vector3(-phase2SwordSpawnOffset.x, phase2SwordSpawnOffset.y, 0f);
        Gizmos.DrawWireSphere(leftSwordPos, 0.3f);
        Gizmos.DrawWireSphere(rightSwordPos, 0.3f);
        Gizmos.DrawLine(transform.position, leftSwordPos);
        Gizmos.DrawLine(transform.position, rightSwordPos);

        Gizmos.color = Color.cyan;
        Vector3 phantomCenter = GetRoomCenter() + new Vector3(phantomDotAreaOffset.x, phantomDotAreaOffset.y, 0f);
        Gizmos.DrawWireSphere(phantomCenter, 0.5f);
        Gizmos.DrawLine(phantomCenter + Vector3.left, phantomCenter + Vector3.right);
        Gizmos.DrawLine(phantomCenter + Vector3.up, phantomCenter + Vector3.down);

        Vector3 rayStartPos = transform.position;
        if (Application.isPlaying && isPhase2SwordTracking && targetPlayer != null)
        {
            rayStartPos = targetPlayer.position;
        }

        Gizmos.color = new Color(0f, 1f, 0.5f, 0.6f);
        RaycastHit2D hitInfo = Physics2D.Raycast(rayStartPos, Vector2.down, 50f, groundLayer);
        Vector3 predictedFloorPos = rayStartPos;
        if (hitInfo.collider != null)
        {
            Gizmos.DrawLine(rayStartPos, hitInfo.point);
            predictedFloorPos = new Vector3(hitInfo.point.x, hitInfo.point.y + phase2DotAreaYOffset, 0f);

            Gizmos.DrawWireSphere(hitInfo.point, 0.1f);
            Gizmos.DrawWireCube(predictedFloorPos, new Vector3(dotAreaOverlapRadius * 2f, 0.2f, 0f));
        }

        if (Application.isPlaying)
        {
            Gizmos.color = new Color(0.6f, 0f, 1f, 0.7f);
            foreach (GameObject dot in activeDotAreas)
            {
                if (dot != null)
                {
                    Gizmos.DrawWireSphere(dot.transform.position, dotAreaOverlapRadius);
                    Gizmos.DrawWireCube(dot.transform.position, new Vector3(1f, 1f, 0f));
                }
            }

            if (activePhase2Sword != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(activePhase2Sword.transform.position, swordTargetPos);
                Gizmos.DrawWireSphere(swordTargetPos, 0.5f);
            }
        }

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, teleportTriggerDistance);

        float direction = (sr != null && sr.flipX) ? 1f : -1f;
        if (Application.isPlaying) direction = isFacingLeft ? 1f : -1f;

        Vector2 finalSlashPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slashHitOffset.y); Gizmos.color = new Color(1f, 0f, 0f, 0.5f); Gizmos.DrawWireCube(finalSlashPos, new Vector3(slashHitSize.x, slashHitSize.y, 0f));
        Vector2 finalSlamPos = (Vector2)transform.position + new Vector2(slamHitOffset.x * direction, slamHitOffset.y); Gizmos.color = new Color(0f, 0.5f, 1f, 0.5f); Gizmos.DrawWireCube(finalSlamPos, new Vector3(slamHitSize.x, slamHitSize.y, 0f));

        Gizmos.color = Color.yellow;
        float[] gizmoAngles = { -45f, -60f, -90f, -120f, -135f };
        foreach (float angle in gizmoAngles)
        {
            float reverseAngle = angle + 180f;
            float dirX = Mathf.Cos(reverseAngle * Mathf.Deg2Rad);
            float dirY = Mathf.Sin(reverseAngle * Mathf.Deg2Rad);
            Vector3 spawnPos = transform.position + new Vector3(dirX, dirY, 0f).normalized * bladeSpawnDistance;

            Gizmos.DrawLine(transform.position, spawnPos);
            Gizmos.DrawWireSphere(spawnPos, 0.2f);
        }
    }
}