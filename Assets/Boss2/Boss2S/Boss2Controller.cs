using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

// Inspector 설정, 상태 갱신, 네트워크 직렬화는 이 파일에 유지합니다.
// 공격, QTE, 기믹, 2페이즈 구현은 Boss2Controller.*.cs에 나눕니다.
public partial class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    // ==========================================
    // ⭐ 테스트/개발 설정
    // ==========================================
    [Header("⭐ 테스트/개발 설정")]
    [Tooltip("체크하면 2번째 보스를 잡아도 최종 보스로 넘어가지 않고 전투가 끝납니다.")]
    public bool disableFinalBossTransition = false;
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
    [Header("Room outline")]
    public Color room1OutlineColor = new Color(1f, 0.85f, 0.1f, 1f);
    public Color room2OutlineColor = Color.black;
    [Range(0.005f, 0.1f)] public float roomOutlineWidth = 0.025f;
    private SpriteRenderer[] roomOutlines;
    private PlayerController localRoomPlayer;
    public class LaserGizmoData
    {
        public Vector3 pos;
        public float angle;
        public float length;
        public bool isFiring;
    }

    private List<LaserGizmoData> activeLasers = new List<LaserGizmoData>();
    private void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();
        currentHp = maxHp;
        phase2ThresholdHp = Mathf.RoundToInt(maxHp * phase2HpRatio);
        qteThresholdHp = Mathf.RoundToInt(maxHp * qteHpRatio);
        if (sr != null)
            bossBaseColor = sr.color;
        CreateRoomOutline();
        if (laserFirePrefab != null)
        {
            SpriteRenderer prefabSr = laserFirePrefab.GetComponent<SpriteRenderer>();
            if (prefabSr != null)
            {
                autoLaserBaseLength = prefabSr.bounds.size.x;
                autoLaserThickness = prefabSr.bounds.size.y;
                if (autoLaserBaseLength <= 0f)
                    autoLaserBaseLength = 1f;
            }
        }

        if (cutsceneManager != null)
        {
            cutsceneAnim = cutsceneManager.GetComponentInChildren<Animator>();
        }
    }

    private void Start()
    {
        if (sr != null)
            sr.enabled = false;
    }

    // ==========================================
    // ⭐ 방 진입 감지 및 인트로 연출 로직
    // ==========================================
    [PunRPC]
    private void RPC_TriggerIntroCutscene()
    {
        if (hasIntroPlayed)
            return;
        hasIntroPlayed = true;
        StartIntroCutscene();
    }

    public void StartIntroCutscene()
    {
        isIntroRunning = true;
        if (sr != null)
            sr.enabled = false;
        SetPlayerMovement(false);
        if (introCutsceneManager != null)
            introCutsceneManager.SetActive(true);
        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(IntroRoutine());
        }
    }

    private IEnumerator IntroRoutine()
    {
        yield return new WaitForSeconds(introDuration);
        photonView.RPC(nameof(RPC_EndIntroCutscene), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_EndIntroCutscene()
    {
        isIntroRunning = false;
        if (introCutsceneManager != null)
            introCutsceneManager.SetActive(false);
        if (sr != null)
            sr.enabled = true;
        SetPlayerMovement(true);
        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;
        Debug.Log($"🎬 [{gameObject.name}] 인트로 화면 깨짐 연출 종료! 보스 등장 및 전투 시작!");
    }

    private void Update()
    {
        if (isIntroRunning)
            return;
        if (activePhase2Sword != null)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (isPhase2SwordTracking && targetPlayer != null)
                {
                    swordTargetPos = targetPlayer.position + new Vector3(0f, 2.5f, 0f);
                }

                float smoothTime = isPhase2SwordTracking ? 0.3f : 0.05f;
                activePhase2Sword.transform.position = Vector3.SmoothDamp(activePhase2Sword.transform.position, swordTargetPos, ref currentSwordVelocity, smoothTime, 50f, Time.deltaTime);
                Vector3 lookTarget = (isPhase2SwordTracking && targetPlayer != null) ? targetPlayer.position : swordTargetPos;
                Vector3 moveDir = lookTarget - activePhase2Sword.transform.position;
                if (moveDir.sqrMagnitude > 0.01f)
                {
                    float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
                    Quaternion targetRot = Quaternion.Euler(0, 0, angle + 90f);
                    float rotSpeed = isPhase2SwordTracking ? 8f : 25f;
                    activePhase2Sword.transform.rotation = Quaternion.Slerp(activePhase2Sword.transform.rotation, targetRot, Time.deltaTime * rotSpeed);
                    SpriteRenderer swordSr = activePhase2Sword.GetComponent<SpriteRenderer>();
                    if (swordSr != null)
                        swordSr.flipX = (moveDir.x < 0);
                }
            }
            else
            {
                activePhase2Sword.transform.position = Vector3.Lerp(activePhase2Sword.transform.position, netSwordPos, Time.deltaTime * 15f);
                activePhase2Sword.transform.rotation = Quaternion.Slerp(activePhase2Sword.transform.rotation, netSwordRot, Time.deltaTime * 15f);
                SpriteRenderer swordSr = activePhase2Sword.GetComponent<SpriteRenderer>();
                if (swordSr != null)
                    swordSr.flipX = netSwordFlipX;
            }
        }

        if (!PhotonNetwork.IsMasterClient)
            return;
        if (isDead)
            return;
        if (!hasIntroPlayed)
        {
            FindTargetInMyRoom();
            if (targetPlayer != null)
            {
                photonView.RPC(nameof(RPC_TriggerIntroCutscene), RpcTarget.All);
            }

            return;
        }

        if (isBinded || isWaitingForPhase2 || isGimmickRunning || isGroggy || isWaitingForQTE || isQTERunning)
            return;
        FindTargetInMyRoom();
        if (Time.time >= lastLaserBarrageTime + laserBarrageCooldown && !isLaserBarraging)
        {
            StartCoroutine(LaserBarrageMasterRoutine());
        }

        if (Time.time >= lastWaveTime + waveCooldown)
        {
            lastWaveTime = Time.time;
            lastAttackTime = Time.time;
            if (anim != null)
                anim.SetBool("isMoving", false);
            photonView.RPC(nameof(RPC_TriggerWaveSlam), RpcTarget.All);
            return;
        }

        if (Time.time >= lastBladeTime + bladeCooldown)
        {
            lastBladeTime = Time.time;
            lastAttackTime = Time.time;
            if (anim != null)
                anim.SetBool("isMoving", false);
            photonView.RPC(nameof(RPC_TriggerBladeRain), RpcTarget.All);
            return;
        }

        if (isPhase2Started)
        {
            if (Time.time >= lastPhase2SwordTime + phase2SwordCooldown)
            {
                lastPhase2SwordTime = Time.time;
                lastAttackTime = Time.time;
                if (anim != null)
                    anim.SetBool("isMoving", false);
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
                    if (targetPlayer.position.x < transform.position.x)
                        isFacingLeft = false;
                    else if (targetPlayer.position.x > transform.position.x)
                        isFacingLeft = true;
                    if (sr != null)
                        sr.flipX = isFacingLeft;
                    if (anim != null)
                        anim.SetBool("isMoving", false);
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
                if (roomMinX != null && roomMaxX != null)
                    nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
                if (roomMinY != null && roomMaxY != null)
                    nextPos.y = Mathf.Clamp(nextPos.y, roomMinY.position.y, roomMaxY.position.y);
                if (nextPos.x < transform.position.x)
                    isFacingLeft = false;
                else if (nextPos.x > transform.position.x)
                    isFacingLeft = true;
                if (sr != null)
                    sr.flipX = isFacingLeft;
                transform.position = nextPos;
                if (anim != null)
                    anim.SetBool("isMoving", true);
            }
        }
        else
        {
            hasEnteredAttackRange = false;
            if (anim != null)
                anim.SetBool("isMoving", false);
        }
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
        foreach (GameObject dot in activeDotAreas)
        {
            if (dot != null)
                Destroy(dot);
        }

        activeDotAreas.Clear();
        myDotAreaCount = 0;
        if (activePhase2Sword != null)
            Destroy(activePhase2Sword);
        activeLasers.Clear();
        BossBlade[] blades = FindObjectsOfType<BossBlade>();
        foreach (var b in blades)
            Destroy(b.gameObject);
        BossShockwave[] waves = FindObjectsOfType<BossShockwave>();
        foreach (var w in waves)
            Destroy(w.gameObject);
    }

    private void TeleportToPlayerAndAttack()
    {
        lastTeleportTime = Time.time;
        if (anim != null)
            anim.SetBool("isMoving", false);
        float dir = (targetPlayer.position.x > transform.position.x) ? -1f : 1f;
        float targetX = targetPlayer.position.x + (dir * teleportOffsetX);
        if (roomMinX != null && roomMaxX != null)
            targetX = Mathf.Clamp(targetX, roomMinX.position.x, roomMaxX.position.x);
        Vector3 newPos = new Vector3(targetX, transform.position.y, transform.position.z);
        bool faceLeft = targetPlayer.position.x < newPos.x;
        photonView.RPC(nameof(RPC_Teleport), RpcTarget.All, newPos, faceLeft);
        ExecuteRandomAttack();
    }

    [PunRPC]
    private void RPC_Teleport(Vector3 newPos, bool faceLeft)
    {
        transform.position = newPos;
        isFacingLeft = faceLeft;
        if (sr != null)
            sr.flipX = isFacingLeft;
    }

    public void ApplyBind(float duration, Vector3 bindPos)
    {
        if (isDead || isWaitingForPhase2 || isGimmickRunning)
            return;
        photonView.RPC(nameof(RPC_ApplyBind), RpcTarget.All, duration);
    }

    [PunRPC]
    private void RPC_ApplyBind(float duration)
    {
        if (!gameObject.activeInHierarchy || isDead || isWaitingForPhase2 || isGimmickRunning)
            return;
        if (bindCoroutine != null)
            StopCoroutine(bindCoroutine);
        bindCoroutine = StartCoroutine(BindRoutine(duration));
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBinded = true;
        lastAttackTime += duration;
        lastBladeTime += duration;
        lastWaveTime += duration;
        lastLaserBarrageTime += duration;
        lastPhase2SwordTime += duration;
        if (anim != null)
            anim.SetBool("isMoving", false);
        if (sr != null)
            sr.color = new Color(0.6f, 0.2f, 1f, 1f);
        yield return new WaitForSeconds(duration);
        isBinded = false;
        if (sr != null)
            sr.color = bossBaseColor;
        bindCoroutine = null;
    }

    public void TakeDamage(int damage)
    {
        if (isDead || damage <= 0)
            return;
        photonView.RPC(nameof(RPC_TakeDamage), RpcTarget.MasterClient, damage);
    }

    [PunRPC]
    private void RPC_TakeDamage(int damage)
    {
        // Only the master decides damage and phase gates, for both room bosses.
        if (!PhotonNetwork.IsMasterClient || damage <= 0 || !gameObject.activeInHierarchy ||
            isDead || isIntroRunning || isWaitingForPhase2 || isGimmickRunning ||
            isResetting || isGroggy || isQTERunning || isWaitingForQTE)
            return;

        int minimumHp = isPhase2Started ? 0 : phase2ThresholdHp;
        int nextHp = Mathf.Max(minimumHp, currentHp - damage);
        // 0: ordinary hit, 1: wait at 50%, 2: wait for execution QTE.
        int transition = !isPhase2Started && nextHp <= phase2ThresholdHp ? 1 :
            nextHp <= 0 ? 2 : 0;
        photonView.RPC(nameof(RPC_ApplyDamageResult), RpcTarget.All, nextHp, transition);
    }

    [PunRPC]
    private void RPC_ApplyDamageResult(int hp, int transition)
    {
        // Apply the master's result even if a client's local phase timing differs.
        currentHp = hp;
        if (transition == 1)
        {
            if (!isWaitingForPhase2)
                EnterWaitPhase2();
        }
        else if (transition == 2)
        {
            if (!isWaitingForQTE)
                EnterWaitQTE();
        }
        else
        {
            if (!isBinded && !isWaitingForPhase2 && !isWaitingForQTE && gameObject.activeInHierarchy)
                StartCoroutine(HitFlashRoutine());
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            sr.color = new Color(1f, 0.3f, 0.3f);
            yield return new WaitForSeconds(0.1f);
            if (!isBinded && !isWaitingForPhase2 && !isGimmickRunning)
                sr.color = bossBaseColor;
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
        if (coll != null)
            coll.enabled = false;
        if (anim != null)
            anim.SetTrigger("doDie");
        StartCoroutine(DieRoutine());
    }

    private IEnumerator DieRoutine()
    {
        yield return new WaitForSeconds(deathAnimationDuration);
        // ⭐ 스위치가 꺼져있을(false) 때만 최종 보스 매니저를 부릅니다!
        if (!disableFinalBossTransition)
        {
            FinalBossEntranceManager finalManager = FindObjectOfType<FinalBossEntranceManager>();
            if (finalManager != null)
            {
                finalManager.RegisterBossDeath();
            }

            Debug.Log($"💀 [{gameObject.name}] 보스2 소멸 및 최종 연출 대기");
        }
        else
        {
            Debug.Log($"🛑 [테스트 설정] 최종 보스로 넘어가지 않도록 차단되었습니다.");
        }

        gameObject.SetActive(false);
    }

    private void FindTargetInMyRoom()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float minDistance = Mathf.Infinity;
        targetPlayer = null;
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null)
            return;
        foreach (GameObject p in players)
        {
            Vector3 pPos = p.transform.position;
            bool isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;
            if (isInsideRoom)
            {
                float dist = Vector2.Distance(transform.position, pPos);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    targetPlayer = p.transform;
                }
            }
        }
    }

    public bool IsLocalPlayerInRoom()
    {
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null)
            return false;
        if (localRoomPlayer == null || !localRoomPlayer.photonView.IsMine)
        {
            localRoomPlayer = null;
            foreach (PlayerController player in FindObjectsOfType<PlayerController>())
            {
                if (player.photonView.IsMine)
                {
                    localRoomPlayer = player;
                    break;
                }
            }
        }
        if (localRoomPlayer == null || !localRoomPlayer.isActiveAndEnabled || localRoomPlayer.isDead)
            return false;
        Vector3 position = localRoomPlayer.transform.position;
        return position.x >= roomMinX.position.x && position.x <= roomMaxX.position.x &&
            position.y >= roomMinY.position.y && position.y <= roomMaxY.position.y;
    }

    private void CreateRoomOutline()
    {
        if (sr == null)
            return;
        Material material = Resources.Load<Material>("Boss2RoomOutline");
        if (material == null)
        {
            Debug.LogWarning("Boss2 room outline material is missing.", this);
            return;
        }
        roomOutlines = new SpriteRenderer[8];
        for (int i = 0; i < roomOutlines.Length; i++)
        {
            GameObject outline = new GameObject("Room Outline " + i);
            outline.transform.SetParent(sr.transform, false);
            roomOutlines[i] = outline.AddComponent<SpriteRenderer>();
            roomOutlines[i].sharedMaterial = material;
        }
    }

    private void LateUpdate()
    {
        if (sr == null || roomOutlines == null)
            return;
        Color outlineColor = gameObject.name.Contains("Room1") ? room1OutlineColor : room2OutlineColor;
        outlineColor.a *= sr.color.a;
        for (int i = 0; i < roomOutlines.Length; i++)
        {
            SpriteRenderer outline = roomOutlines[i];
            float angle = i * Mathf.PI / 4f;
            outline.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * roomOutlineWidth;
            outline.sprite = sr.sprite;
            outline.flipX = sr.flipX;
            outline.flipY = sr.flipY;
            outline.color = outlineColor;
            outline.sortingLayerID = sr.sortingLayerID;
            outline.sortingOrder = sr.sortingOrder - 1;
            outline.enabled = sr.enabled;
        }
    }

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
            if (anim != null)
            {
                anim.SetBool("isMoving", receivedIsMoving);
            }

            isFacingLeft = (bool)stream.ReceiveNext();
            if (sr != null)
            {
                sr.flipX = isFacingLeft;
            }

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
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            Gizmos.color = Color.green;
            float width = roomMaxX.position.x - roomMinX.position.x;
            float height = roomMaxY.position.y - roomMinY.position.y;
            Vector3 center = new Vector3(roomMinX.position.x + width / 2f, roomMinY.position.y + height / 2f, 0f);
            Gizmos.DrawWireCube(center, new Vector3(width, height, 0f));
        }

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
        if (Application.isPlaying)
            direction = isFacingLeft ? 1f : -1f;
        Vector2 finalSlashPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slashHitOffset.y);
        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        Gizmos.DrawWireCube(finalSlashPos, new Vector3(slashHitSize.x, slashHitSize.y, 0f));
        Vector2 finalSlamPos = (Vector2)transform.position + new Vector2(slamHitOffset.x * direction, slamHitOffset.y);
        Gizmos.color = new Color(0f, 0.5f, 1f, 0.5f);
        Gizmos.DrawWireCube(finalSlamPos, new Vector3(slamHitSize.x, slamHitSize.y, 0f));
        Gizmos.color = Color.yellow;
        float[] gizmoAngles =
        {
            -45f,
            -60f,
            -90f,
            -120f,
            -135f
        };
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
