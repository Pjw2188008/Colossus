using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    // ==========================================
    // ⭐ [신규 추가] 2페이즈 기믹 동기화 변수
    // ==========================================
    [Header("페이즈(기믹) 설정")]
    [Tooltip("2페이즈가 시작되는 체력 비율 (0.25 = 25% 남았을 때)")]
    public float phase2HpRatio = 0.25f;
    private int phase2ThresholdHp; // 25%에 해당하는 실제 체력값
    public bool isWaitingForPhase2 = false; // 파트너 보스를 기다리며 멈춰있는가?
    public bool isPhase2Started = false; // 2페이즈가 본격적으로 시작되었는가?
    // ==========================================

    [Header("보스 체력 설정")]
    public int maxHp = 1000;
    public int currentHp;
    public bool isDead = false;

    [Header("보스 이동 설정")]
    public float moveSpeed = 3f;
    public float attackRange = 2f;

    [Header("근접 공격 설정 (베기/찍기)")]
    public float attackCooldown = 3.0f;
    public float lastAttackTime = 0f;

    [Header("페이크 기믹 설정 (베기/찍기에만 적용)")]
    [Range(0, 100)]
    public int fakeChance = 30;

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

        // ⭐ 시작할 때 25%에 해당하는 기준 체력을 계산해둡니다. (예: 1000 * 0.25 = 250)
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

        // ⭐ 바인드 당했거나, 2페이즈를 기다리며 대기 중일 때는 모든 행동(이동, 공격)을 멈춥니다.
        if (isBinded || isWaitingForPhase2) return;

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

            Debug.Log($"🗡️ [{gameObject.name}] 칼날 비 패턴 시작!");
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

            if (horizontalDistance <= attackRange && Time.time >= lastAttackTime + attackCooldown)
            {
                ExecuteRandomAttack();
            }
            else if (horizontalDistance > attackRange)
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
            else
            {
                if (targetPlayer.position.x < transform.position.x) isFacingLeft = false;
                else if (targetPlayer.position.x > transform.position.x) isFacingLeft = true;

                if (sr != null) sr.flipX = isFacingLeft;
                if (anim != null) anim.SetBool("isMoving", false);
            }
        }
        else
        {
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    public void ApplyBind(float duration, Vector3 bindPos)
    {
        // 2페이즈 대기 중엔 구속 스킬도 무시합니다 (무적 판정)
        if (isDead || isWaitingForPhase2) return;
        photonView.RPC("RPC_ApplyBind", RpcTarget.All, duration);
    }

    [PunRPC]
    void RPC_ApplyBind(float duration)
    {
        if (isDead || isWaitingForPhase2) return;

        if (bindCoroutine != null) StopCoroutine(bindCoroutine);
        bindCoroutine = StartCoroutine(BindRoutine(duration));
    }

    IEnumerator BindRoutine(float duration)
    {
        Debug.Log($"⛓️ [{gameObject.name}] 그림자 구속 당함! ({duration}초)");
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
        Debug.Log($"⛓️ [{gameObject.name}] 구속 해제!");
    }

    // ==========================================
    // ⭐ 피격 로직 (페이즈 2 체력 잠금 기능 추가)
    // ==========================================
    public void TakeDamage(int damage)
    {
        if (isDead) return;
        photonView.RPC("RPC_TakeDamage", RpcTarget.All, damage);
    }

    [PunRPC]
    void RPC_TakeDamage(int damage)
    {
        if (isDead) return;

        // 1. 아직 2페이즈 전인데, 이번 데미지를 받으면 체력이 25% 이하로 떨어지는 경우
        if (!isPhase2Started && (currentHp - damage) <= phase2ThresholdHp)
        {
            currentHp = phase2ThresholdHp; // 체력을 25%에 강제 고정 (더 이상 안 깎임)

            // 아직 대기 상태가 아니었다면 대기 상태로 전환합니다.
            if (!isWaitingForPhase2)
            {
                EnterWaitPhase2();
            }
        }
        // 2. 2페이즈 진행 중이거나, 아직 25%에 도달하지 않은 경우 (정상 타격)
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

    // ==========================================
    // ⭐ [핵심] 2페이즈 대기 및 동기화 로직
    // ==========================================
    void EnterWaitPhase2()
    {
        isWaitingForPhase2 = true;
        Debug.Log($"⏳ [{gameObject.name}] 체력 25% 도달! 파트너 보스를 기다리며 대기(Idle) 상태로 전환합니다.");

        // 진행 중인 모든 공격 패턴(코루틴) 강제 중단
        StopAllCoroutines();
        isLaserBarraging = false;

        // 걸려있던 바인드도 강제 해제하고 색상 원상복구
        isBinded = false;
        if (sr != null) sr.color = bossBaseColor;
        bindCoroutine = null;

        // 모든 공격 애니메이션 끄고 제자리에 서있게 만듭니다.
        if (anim != null)
        {
            anim.ResetTrigger("doAttack2");
            anim.ResetTrigger("doSlash");
            anim.ResetTrigger("doSlam");
            anim.ResetTrigger("doWaveSlam");
            anim.ResetTrigger("doBladeRain");
            anim.SetBool("isMoving", false);
        }

        // 방장(MasterClient)이 맵에 있는 두 보스의 상태를 종합적으로 검사합니다.
        if (PhotonNetwork.IsMasterClient)
        {
            CheckBothBossesReadyForPhase2();
        }
    }

    public void CheckBothBossesReadyForPhase2()
    {
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        bool allReady = true;

        // 씬에 있는 살아있는 보스 중, 한 명이라도 25%에 도달하지 못했다면 시작 불가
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

        // 두 보스가 모두 25%까지 깎였다면!
        if (allReady)
        {
            Debug.Log("🔥 [방장] 두 보스 모두 체력 25% 달성! 2페이즈(기믹 패턴)를 동시 시작합니다!");
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                {
                    boss.photonView.RPC("RPC_StartPhase2", RpcTarget.All);
                }
            }
        }
    }

    [PunRPC]
    void RPC_StartPhase2()
    {
        isWaitingForPhase2 = false; // 대기 종료
        isPhase2Started = true;     // 2페이즈 시작

        Debug.Log($"🚀 [{gameObject.name}] 2번째 기믹 패턴 페이즈 돌입!");

        // 멈춰있던 보스가 다시 바로 활동할 수 있도록 쿨타임을 초기화해줍니다.
        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;

        // TODO: 기획자님이 구상하시는 2번째 기믹 패턴 발동 코드가 여기에 들어갈 자리입니다!
    }
    // ==========================================

    IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            sr.color = new Color(1f, 0.3f, 0.3f);
            yield return new WaitForSeconds(0.1f);
            if (!isBinded && !isWaitingForPhase2) sr.color = bossBaseColor;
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

        int randomPattern = Random.Range(0, 2);
        bool isFake = Random.Range(0, 100) < fakeChance;

        if (isFake)
        {
            Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
            foreach (Boss2Controller otherBoss in allBosses)
            {
                // 상대 보스가 대기 중이 아닐 때만 쿨타임을 밀어줍니다.
                if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2)
                {
                    otherBoss.lastAttackTime = Time.time + 5.0f;
                }
            }

            if (randomPattern == 0) photonView.RPC("RPC_StartFakeSlash", RpcTarget.All);
            else photonView.RPC("RPC_StartFakeSlam", RpcTarget.All);
        }
        else
        {
            if (randomPattern == 0) photonView.RPC("RPC_DoNormalSlash", RpcTarget.All);
            else photonView.RPC("RPC_DoNormalSlam", RpcTarget.All);
        }
    }

    public void FireCrossRoomImpact()
    {
        if (!PhotonNetwork.IsMasterClient) return;

        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller otherBoss in allBosses)
        {
            // 상대 보스가 대기 중이면 페이크 막타 공격 지시를 무시합니다.
            if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2)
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
        if (isWaitingForPhase2) return;
        if (anim != null) anim.SetTrigger("doBladeRain");
    }

    public void CastBladeRain()
    {
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2) return;
        StartCoroutine(BladeRainRoutine());
    }

    IEnumerator BladeRainRoutine()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        float[] possibleAngles = { -45f, -60f, -90f, -120f, -135f };

        for (int i = 0; i < bladeCount; i++)
        {
            if (isWaitingForPhase2) yield break; // 쏘는 도중 대기상태가 되면 취소

            foreach (GameObject p in players)
            {
                if (p != null)
                {
                    float randomAngle = possibleAngles[Random.Range(0, possibleAngles.Length)];

                    float reverseAngle = randomAngle + 180f;
                    float dirX = Mathf.Cos(reverseAngle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(reverseAngle * Mathf.Deg2Rad);

                    Vector3 spawnPos = p.transform.position + new Vector3(dirX, dirY, 0f).normalized * bladeSpawnDistance;

                    photonView.RPC("RPC_SpawnBlade", RpcTarget.All, spawnPos, randomAngle);
                }
            }
            yield return new WaitForSeconds(bladeInterval);
        }
    }

    [PunRPC]
    void RPC_SpawnBlade(Vector3 pos, float angle)
    {
        if (bladePrefab == null || isWaitingForPhase2) return;

        GameObject blade = Instantiate(bladePrefab, pos, Quaternion.identity);
        BossBlade script = blade.GetComponent<BossBlade>();

        if (script != null)
        {
            script.Setup(bladeDamage, bladeSpeed, playerLayer, groundLayer, PhotonNetwork.IsMasterClient, angle);
        }
    }

    [PunRPC] void RPC_StartFakeSlash() { if (isWaitingForPhase2) return; currentFakePattern = 0; if (anim != null) anim.SetTrigger("doFakeSlash"); }
    [PunRPC] void RPC_StartFakeSlam() { if (isWaitingForPhase2) return; currentFakePattern = 1; if (anim != null) anim.SetTrigger("doFakeSlam"); }
    [PunRPC] void RPC_DoNormalSlash() { if (isWaitingForPhase2) return; if (anim != null) anim.SetTrigger("doSlash"); }
    [PunRPC] void RPC_DoSlashImpact() { if (isWaitingForPhase2) return; if (anim != null) anim.SetTrigger("doSlashImpact"); }
    [PunRPC] void RPC_DoNormalSlam() { if (isWaitingForPhase2) return; if (anim != null) anim.SetTrigger("doSlam"); }
    [PunRPC] void RPC_DoSlamImpact() { if (isWaitingForPhase2) return; if (anim != null) anim.SetTrigger("doSlamImpact"); }
    [PunRPC] void RPC_TriggerWaveSlam() { if (isWaitingForPhase2) return; if (anim != null) anim.SetTrigger("doWaveSlam"); }

    public void SpawnShockwave()
    {
        if (shockwavePrefab == null || isWaitingForPhase2) return;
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
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2) return;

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
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2) return;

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
            if (isWaitingForPhase2) yield break; // 쏘는 도중 대기 상태 돌입 시 중지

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
        if (isWaitingForPhase2) return;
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

        if (isWaitingForPhase2) // 기다리는 도중 페이즈 전환 시 실제 레이저 발사 안 함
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

        float direction = (sr != null && sr.flipX) ? 1f : -1f;
        if (Application.isPlaying) direction = isFacingLeft ? 1f : -1f;

        Vector2 finalSlashPos = (Vector2)transform.position + new Vector2(slashHitOffset.x * direction, slashHitOffset.y); Gizmos.color = new Color(1f, 0f, 0f, 0.5f); Gizmos.DrawWireCube(finalSlashPos, new Vector3(slashHitSize.x, slashHitSize.y, 0f));
        Vector2 finalSlamPos = (Vector2)transform.position + new Vector2(slamHitOffset.x * direction, slamHitOffset.y); Gizmos.color = new Color(0f, 0.5f, 1f, 0.5f); Gizmos.DrawWireCube(finalSlamPos, new Vector3(slamHitSize.x, slamHitSize.y, 0f));

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);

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