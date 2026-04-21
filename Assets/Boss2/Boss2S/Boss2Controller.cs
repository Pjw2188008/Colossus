using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    // ==========================================
    // ⭐ 페이즈 및 크로스 룸 즉사기 기믹 설정
    // ==========================================
    [Header("페이즈(기믹) 설정")]
    [Tooltip("2페이즈가 시작되는 체력 비율 (0.25 = 25% 남았을 때)")]
    public float phase2HpRatio = 0.25f;
    private int phase2ThresholdHp;
    public bool isWaitingForPhase2 = false;
    public bool isPhase2Started = false;

    [Header("즉사기 기믹 설정")]
    public float gimmickPrepTime = 5.0f;
    [Tooltip("⭐ 기믹 파훼 성공 시, 보스가 2페이즈 패턴을 시작하기 전까지 대기(그로기)하는 시간")]
    public float postGimmickDelay = 3.0f;

    public bool isGimmickRunning = false;
    public bool isGroggy = false;

    [Tooltip("5초 뒤 터지는 즉사기 폭발 이펙트 (필수)")]
    public GameObject gimmickAttackEffectPrefab;
    private GameObject currentAttackEffect;

    [Tooltip("방 중앙 기준 즉사기 폭발 위치 미세조정 오프셋 (X, Y)")]
    public Vector3 gimmickAttackOffset = Vector3.zero;
    [Tooltip("즉사기 폭발의 실제 범위(반지름) 및 기즈모 표시 크기")]
    public float gimmickAttackRadius = 3.0f;

    // ==========================================
    // ⭐ 기본 스탯 및 이동
    // ==========================================
    [Header("보스 체력 설정")]
    public int maxHp = 1000;
    public int currentHp;
    public bool isDead = false;

    [Header("보스 이동 설정")]
    public float moveSpeed = 3f;
    public float attackRange = 2f;

    // ⭐ 텔레포트 추적 설정
    [Header("텔레포트 추적 설정")]
    [Tooltip("공격 범위에 한 번 들어왔던 유저가 이 거리 이상 멀어지면 텔레포트합니다.")]
    public float teleportTriggerDistance = 7.0f;
    [Tooltip("텔레포트 시 유저와의 X축 거리(오프셋)")]
    public float teleportOffsetX = 1.5f;
    [Tooltip("텔레포트 쿨타임 (너무 자주 순간이동하는 것 방지)")]
    public float teleportCooldown = 8.0f;

    private float lastTeleportTime = 0f;
    private bool hasEnteredAttackRange = false;

    [Header("근접 공격 설정 (베기/찍기/콤보)")]
    public float attackCooldown = 3.0f;
    public float lastAttackTime = 0f;
    [Tooltip("⭐ 콤보 공격 시 가로베기 후 내려찍기가 나오기까지의 딜레이(초)")]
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

    [Header("3. 파동 내려찍기(Wave Slam) 설정 (독립 쿨타임, 페이크 없음)")]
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

    [Header("5. 랜덤 칼날 비(Blade Rain) 설정 (독립 쿨타임)")]
    public float bladeCooldown = 15.0f;
    private float lastBladeTime = 0f;
    public GameObject bladePrefab;
    public int bladeDamage = 20;
    public float bladeSpeed = 20f;
    public int bladeCount = 3;
    public float bladeInterval = 0.4f;
    public float bladeSpawnDistance = 12f;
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
    }

    void Update()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (isDead) return;

        if (isBinded || isWaitingForPhase2 || isGimmickRunning || isGroggy) return;

        FindTargetInMyRoom();

        if (Time.time >= lastLaserBarrageTime + laserBarrageCooldown && !isLaserBarraging)
        {
            StartCoroutine(LaserBarrageMasterRoutine());
        }

        if (Time.time >= lastBladeTime + bladeCooldown)
        {
            lastBladeTime = Time.time;
            lastAttackTime = Time.time;
            if (anim != null) anim.SetBool("isMoving", false);
            photonView.RPC("RPC_TriggerBladeRain", RpcTarget.All);
            return;
        }

        if (Time.time >= lastWaveTime + waveCooldown)
        {
            lastWaveTime = Time.time;
            lastAttackTime = Time.time;
            if (anim != null) anim.SetBool("isMoving", false);
            photonView.RPC("RPC_TriggerWaveSlam", RpcTarget.All);
            return;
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

    void TeleportToPlayerAndAttack()
    {
        lastTeleportTime = Time.time;
        if (anim != null) anim.SetBool("isMoving", false);

        float dir = (targetPlayer.position.x > transform.position.x) ? -1f : 1f;
        float targetX = targetPlayer.position.x + (dir * teleportOffsetX);

        if (roomMinX != null && roomMaxX != null)
            targetX = Mathf.Clamp(targetX, roomMinX.position.x, roomMaxX.position.x);

        Vector3 newPos = new Vector3(targetX, transform.position.y, transform.position.z);
        bool faceLeft = targetPlayer.position.x < newPos.x;

        photonView.RPC("RPC_Teleport", RpcTarget.All, newPos, faceLeft);

        Debug.Log($"✨ [{gameObject.name}] 플레이어가 너무 멀어 텔레포트 공격 발동!");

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
        if (isDead || isWaitingForPhase2 || isGimmickRunning) return;

        if (bindCoroutine != null) StopCoroutine(bindCoroutine);
        bindCoroutine = StartCoroutine(BindRoutine(duration));
    }

    IEnumerator BindRoutine(float duration)
    {
        isBinded = true;

        lastAttackTime += duration;
        lastBladeTime += duration;
        lastWaveTime += duration;
        lastLaserBarrageTime += duration;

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
        if (isDead || isGimmickRunning) return;

        if (!isPhase2Started && (currentHp - damage) <= phase2ThresholdHp)
        {
            currentHp = phase2ThresholdHp;

            if (!isWaitingForPhase2)
            {
                EnterWaitPhase2();
            }
        }
        else
        {
            currentHp -= damage;
            if (!isBinded && !isWaitingForPhase2) StartCoroutine(HitFlashRoutine());
        }

        Debug.Log($"🩸 [{gameObject.name}] 피격! 남은 체력: {currentHp} / {maxHp}");

        if (currentHp <= 0)
        {
            currentHp = 0;
            Die();
        }
    }

    void EnterWaitPhase2()
    {
        isWaitingForPhase2 = true;
        Debug.Log($"⏳ [{gameObject.name}] 체력 25% 도달! 파트너 보스를 기다립니다.");

        StopAllCoroutines();
        isLaserBarraging = false;
        isBinded = false;
        if (sr != null) sr.color = bossBaseColor;
        if (anim != null) anim.SetBool("isMoving", false);

        if (PhotonNetwork.IsMasterClient)
        {
            CheckBothBossesReadyForPhase2();
        }
    }

    public void CheckBothBossesReadyForPhase2()
    {
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        bool allReady = true;

        foreach (Boss2Controller boss in allBosses)
        {
            if (boss.gameObject.activeInHierarchy && !boss.isDead)
            {
                if (!boss.isWaitingForPhase2 && !boss.isPhase2Started)
                {
                    allReady = false;
                    break;
                }
            }
        }

        if (allReady)
        {
            Debug.Log("🔥 [방장] 두 보스 모두 체력 25% 달성! 즉사기 기믹 패턴을 시작합니다!");
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                {
                    boss.photonView.RPC("RPC_StartGimmickPrep", RpcTarget.All);
                }
            }
        }
    }

    // ==========================================
    // ⭐ 크로스 룸 즉사기 기믹 로직
    // ==========================================
    [PunRPC]
    void RPC_StartGimmickPrep()
    {
        isWaitingForPhase2 = false;
        isGimmickRunning = true;

        Debug.Log($"⚠️ [{gameObject.name}] 즉사기 기믹 준비 돌입! 유저들은 반대쪽 방으로 넘어가야 합니다!");

        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetTrigger("doGimmickPrep");
        }

        StartCoroutine(GimmickRoutine());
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

        Debug.Log($"💀 [{gameObject.name}] 즉사기 발동 쾅!!!");
        if (gimmickAttackEffectPrefab != null)
        {
            currentAttackEffect = Instantiate(gimmickAttackEffectPrefab, explosionPos, Quaternion.identity);
            Destroy(currentAttackEffect, 3f);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            bool myRoomSuccess = IsCrossRoomGimmickSuccess();

            Boss2Controller otherBoss = null;
            Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
            foreach (Boss2Controller b in allBosses)
            {
                if (b != this && b.gameObject.activeInHierarchy)
                {
                    otherBoss = b;
                    break;
                }
            }

            bool otherRoomSuccess = true;
            if (otherBoss != null)
            {
                otherRoomSuccess = otherBoss.IsCrossRoomGimmickSuccess();
            }

            if (myRoomSuccess && otherRoomSuccess)
            {
                photonView.RPC("RPC_BroadcastGimmickResult", RpcTarget.All, true);
            }
            else
            {
                photonView.RPC("RPC_BroadcastGimmickResult", RpcTarget.All, false);
            }
        }
    }

    public bool IsCrossRoomGimmickSuccess()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        bool isGuestInRoom = false;

        bool isMyRoom1P = gameObject.name.Contains("Room1");

        foreach (GameObject p in players)
        {
            Vector3 pPos = p.transform.position;

            bool isInside = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x &&
                            pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;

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

    [PunRPC]
    void RPC_BroadcastGimmickResult(bool success)
    {
        if (success) photonView.RPC("RPC_StartPhase2", RpcTarget.All);
        else photonView.RPC("RPC_ResetToPhase1", RpcTarget.All);
    }

    [PunRPC]
    void RPC_ResetToPhase1()
    {
        Debug.Log($"🔄 [{gameObject.name}] 기믹 파훼 실패... 1페이즈로 돌아갑니다!");

        isGimmickRunning = false;
        isPhase2Started = false;
        currentHp = maxHp;

        if (anim != null) anim.SetBool("isMoving", false);

        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
    }

    [PunRPC]
    void RPC_StartPhase2()
    {
        Debug.Log($"🎯 [{gameObject.name}] 기믹 파훼 성공! 즉사기 취소 후 각자 방으로 복귀 및 대기 상태에 들어갑니다.");

        if (currentAttackEffect != null)
        {
            Destroy(currentAttackEffect);
        }

        StartCoroutine(Phase2DelayRoutine());
    }

    IEnumerator Phase2DelayRoutine()
    {
        isGimmickRunning = false;
        isPhase2Started = true;
        isGroggy = true;

        if (anim != null) anim.SetBool("isMoving", false);

        // ⭐ [신규 추가] 성공했으므로 유저들을 각자 원래 방으로 안전하게 복귀시킵니다!
        if (gameObject.name.Contains("Room1"))
        {
            TeleportPlayerToMyRoom(true);  // 방장(1P)을 내 방(Room1) 중앙으로 복귀!
        }
        else
        {
            TeleportPlayerToMyRoom(false); // 게스트(2P)를 내 방(Room2) 중앙으로 복귀!
        }

        yield return new WaitForSeconds(postGimmickDelay);

        isGroggy = false;
        Debug.Log($"🚀 [{gameObject.name}] {postGimmickDelay}초 프리딜 종료! 2페이즈 패턴 본격 가동!");

        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
    }

    // ⭐ [신규 추가] 특정 플레이어를 내 방 중앙으로 불러오는 함수
    void TeleportPlayerToMyRoom(bool isMasterClientPlayer)
    {
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null) return;

        // 내 방의 정중앙 좌표 계산
        float centerX = (roomMinX.position.x + roomMaxX.position.x) / 2f;
        float centerY = (roomMinY.position.y + roomMaxY.position.y) / 2f;
        Vector3 centerPos = new Vector3(centerX, centerY, 0f);

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PhotonView pv = p.GetComponent<PhotonView>();
            // 불러와야 할 대상 플레이어인지 확인
            if (pv != null && pv.Owner.IsMasterClient == isMasterClientPlayer)
            {
                // ✨ 네트워크 꼬임(고무줄 현상)을 방지하기 위해, 오직 해당 캐릭터를 "조종하는 로컬 클라이언트"에서만 위치를 옮깁니다!
                if (pv.IsMine)
                {
                    p.transform.position = centerPos;
                    Debug.Log($"✨ [텔레포트] {(isMasterClientPlayer ? "1P" : "2P")} 플레이어가 원래 방으로 무사히 복귀했습니다!");
                }
            }
        }
    }

    // ==========================================
    // ⭐ 기본 공격 패턴 및 보조 로직들
    // ==========================================
    IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            sr.color = new Color(1f, 0.3f, 0.3f);
            yield return new WaitForSeconds(0.1f);
            if (!isBinded && !isWaitingForPhase2 && !isGimmickRunning) sr.color = bossBaseColor;
        }
    }

    void Die()
    {
        isDead = true;
        Debug.Log($"💀 [{gameObject.name}] 사망했습니다!");

        if (anim != null) anim.SetTrigger("doDie");

        StopAllCoroutines();
        isLaserBarraging = false;

        Collider2D coll = GetComponent<Collider2D>();
        if (coll != null) coll.enabled = false;
    }

    void ExecuteRandomAttack()
    {
        lastAttackTime = Time.time;
        if (anim != null) anim.SetBool("isMoving", false);

        int randomPattern = Random.Range(0, 3);
        bool isFake = false;

        if (randomPattern < 2)
        {
            isFake = Random.Range(0, 100) < fakeChance;
        }

        if (isFake)
        {
            Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
            foreach (Boss2Controller otherBoss in allBosses)
            {
                if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2 && !otherBoss.isGimmickRunning)
                {
                    otherBoss.lastAttackTime = Time.time + 5.0f;
                }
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

    [PunRPC]
    void RPC_TriggerBladeRain()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return;
        if (anim != null) anim.SetTrigger("doBladeRain");
    }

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
                        isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x &&
                                       pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;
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
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return;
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
        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(slamHitOffset.x * direction, slamHitOffset.y);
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
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy) return;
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
        }

        yield return new WaitForSeconds(laserWarningTime);

        if (warningObj != null) Destroy(warningObj);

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

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info) { if (stream.IsWriting) { bool isMoving = (anim != null) ? anim.GetBool("isMoving") : false; stream.SendNext(isMoving); stream.SendNext(isFacingLeft); } else { bool receivedIsMoving = (bool)stream.ReceiveNext(); if (anim != null) { anim.SetBool("isMoving", receivedIsMoving); } isFacingLeft = (bool)stream.ReceiveNext(); if (sr != null) { sr.flipX = isFacingLeft; } } }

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

        // 기존 공격 범위 (자홍색)
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // 텔레포트 발동 범위 기즈모 (청록색)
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

        if (Application.isPlaying && activeLasers.Count > 0)
        {
            for (int i = activeLasers.Count - 1; i >= 0; i--)
            {
                if (i >= activeLasers.Count) continue;
                var lz = activeLasers[i];

                Matrix4x4 oldMatrix = Gizmos.matrix;
                Gizmos.matrix = Matrix4x4.TRS(lz.pos, Quaternion.Euler(0, 0, lz.angle), Vector3.one);

                if (lz.isFiring) Gizmos.color = new Color(1f, 0f, 0f, 0.8f);
                else Gizmos.color = new Color(1f, 0.9f, 0f, 0.4f);

                Gizmos.DrawWireCube(new Vector3(lz.length / 2f, 0f, 0f), new Vector3(lz.length, autoLaserThickness, 0f));
                Gizmos.color = Color.red;
                Gizmos.DrawSphere(Vector3.zero, 0.3f);

                Gizmos.matrix = oldMatrix;
            }
        }
    }
}