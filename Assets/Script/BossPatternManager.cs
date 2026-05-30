using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class BossPatternManager : MonoBehaviourPun
{
    [Header("맵 환경 설정")]
    public GameObject fogObject;

    [Header("보스 방 구역 설정")]
    public Transform spawnMinX;
    public Transform spawnMaxX;
    public float spawnHeightY = 15f;
    public float spawnMinY = 0f;

    // ⭐ 신규 추가: 보스 죽었을 때 없앨 포탈을 지정하는 칸
    [Header("입장 포탈 설정")]
    [Tooltip("보스가 죽었을 때 비활성화 할 포탈 오브젝트를 여기에 넣으세요.")]
    public GameObject entrancePortal;

    private bool isWipeoutPreparing = false;

    // ==========================================
    // 🪨 기존 1페이즈 패턴들
    // ==========================================
    [Header("낙석 및 경고 설정")]
    public GameObject rockPrefab;
    public GameObject warningPrefab;
    public float warningDelay = 1.0f;
    public float rockSpawnInterval = 1.5f;
    public LayerMask groundLayer;
    private Coroutine rockPatternCoroutine;

    [Header("전방위 일자 레이저 패턴 설정")]
    public GameObject laserPrefab;
    public int laserCountPerWave = 3;
    public float laserTelegraphTime = 1.0f;
    public float laserDuration = 0.5f;
    public float laserPatternInterval = 3.5f;
    private Coroutine laserPatternCoroutine;
    private List<CrystalLaser> laserPool = new List<CrystalLaser>();

    [Header("💪 보스 팔 내려찍기 (거대 바위 낙석용)")]
    public GameObject armPrefab;
    public float slamWarningDelay = 1.5f;
    public float slamSpeed = 60f;
    public float returnSpeed = 15f;
    public float slamPatternInterval = 5.0f;
    public float armSlamYOffset = 0f;

    private Coroutine slamPatternCoroutine;
    private GameObject activeArm;
    private Vector3 armPrefabScale;
    private Sprite armSprite;

    [Header("🌪️ 보스 바닥/상단 쓸기 패턴 설정")]
    public GameObject sweepPrefab;
    public float sweepWarningDelay = 1.5f;
    public float sweepSpeed = 25f;
    public float sweepPatternInterval = 8.0f;
    public float sweepYOffset = 0.5f;
    public float topSweepYOffset = 4.0f;

    private Coroutine sweepPatternCoroutine;
    private GameObject activeSweep;
    private Vector3 sweepPrefabScale;

    private bool hasBossStarted = false;

    // ==========================================
    // ⭐ 2페이즈 신규 패턴
    // ==========================================
    [Header("👊 2페이즈: 구역별 양팔 내려찍기 패턴")]
    public GameObject p2LeftArm;
    public GameObject p2RightArm;

    public Animator bossBodyAnimator;

    [Header("👀 보스 얼굴 상태 설정")]
    public SpriteRenderer bossFaceRenderer;
    public Sprite facePhase1;
    public Sprite faceInstantKill;
    public Sprite facePhase2;
    [Tooltip("보스 처치 시 고정될 얼굴 (BossDie4)")]
    public Sprite faceDefeated;

    public float p2SlamWarningDelay = 1.5f;
    public float p2SlamSpeed = 60f;
    public float p2ReturnSpeed = 15f;
    public float p2SlamPatternInterval = 5.0f;
    public float p2ArmSlamYOffset = 0f;

    public float p2GroundWaitTime = 2.0f;

    private Coroutine p2DualSlamCoroutine;
    private Vector3 p2ArmPrefabScale;
    private Sprite p2ArmSprite;

    private double leftArmBindEndTime = 0;
    private double rightArmBindEndTime = 0;

    private bool isLeftArmGrounded = false;
    private bool isRightArmGrounded = false;
    private bool hasPhase2Started = false;

    private float mapCenterX;
    private Coroutine leftBindCoroutine;
    private Coroutine rightBindCoroutine;

    // ==========================================
    // 🦑 [신규] 2.5페이즈 발악: 촉수 찌르기 패턴
    // ==========================================
    [Header("🦑 2.5페이즈: 촉수 찌르기 패턴 (주먹 파괴 후)")]
    public GameObject tentaclePrefab;
    public Transform bossCenterOrigin;

    public float tentacleWarningDelay = 1.0f;
    public float tentacleSpeed = 50f;
    public float tentaclePatternInterval = 3.0f;

    public float tentacleGroundWaitTime = 2.0f;
    public float tentacleEmbedDepth = 1.5f;

    public float tentacleWarningWidth = 1.5f;
    public int tentacleMaxHP = 1000;
    public int tentacleDamage = 30;

    [Header("🏆 클리어 조건 및 보상 소환 ⭐")]
    public int requiredTentacleKills = 2;
    private int tentaclesKilled = 0;

    // ⭐ 새로 추가된 소환 설정 변수들
    [Tooltip("보스 처치 시 소환될 프리팹 이름 (반드시 Resources 폴더 안에 있어야 합니다!)")]
    public string rewardPrefabName = "ClearPortal";
    [Tooltip("보상/포탈을 소환할 맵의 특정 위치")]
    public Transform rewardSpawnPoint;
    [Tooltip("사망 애니메이션(BossDie4) 재생 후 몇 초 뒤에 소환할지 대기 시간")]
    public float rewardSpawnDelay = 2.0f;

    private bool isTentaclePhase = false;
    private Coroutine tentaclePatternCoroutine;

    private List<GameObject> activeTentacles = new List<GameObject>();

    void Awake()
    {
        if (fogObject != null) fogObject.SetActive(false);

        InitPhase1();

        if (p2LeftArm != null && p2RightArm != null)
        {
            BossArmController leftScript = p2LeftArm.GetComponent<BossArmController>();
            BossArmController rightScript = p2RightArm.GetComponent<BossArmController>();
            if (leftScript != null) leftScript.currentHealth = leftScript.maxHealth;
            if (rightScript != null) rightScript.currentHealth = rightScript.maxHealth;

            p2ArmPrefabScale = p2LeftArm.transform.localScale;
            SpriteRenderer sr = p2LeftArm.GetComponent<SpriteRenderer>();
            if (sr != null) p2ArmSprite = sr.sprite;

            p2LeftArm.SetActive(false);
            p2RightArm.SetActive(false);

            if (spawnMinX != null && spawnMaxX != null)
                mapCenterX = (spawnMinX.position.x + spawnMaxX.position.x) / 2f;
        }
    }

    void InitPhase1()
    {
        if (bossFaceRenderer != null && facePhase1 != null)
        {
            bossFaceRenderer.sprite = facePhase1;
        }

        if (laserPrefab != null) { for (int i = 0; i < laserCountPerWave; i++) { GameObject obj = Instantiate(laserPrefab, Vector3.zero, Quaternion.identity, transform); CrystalLaser cl = obj.GetComponent<CrystalLaser>(); if (cl != null) laserPool.Add(cl); } }
        if (armPrefab != null) { armPrefabScale = armPrefab.transform.localScale; SpriteRenderer sr = armPrefab.GetComponent<SpriteRenderer>(); if (sr != null) armSprite = sr.sprite; activeArm = Instantiate(armPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform); activeArm.SetActive(false); }
        if (sweepPrefab != null) { sweepPrefabScale = sweepPrefab.transform.localScale; activeSweep = Instantiate(sweepPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform); activeSweep.SetActive(false); }
    }

    public void TriggerBossFight()
    {
        if (hasBossStarted) return;
        photonView.RPC("RPC_StartBossFight", RpcTarget.All);
    }

    [PunRPC]
    void RPC_StartBossFight()
    {
        if (hasBossStarted) return;
        hasBossStarted = true;
        Debug.Log("🚪 [보스전] 플레이어가 방에 입장했습니다!");
        if (fogObject != null) fogObject.SetActive(true);
    }

    public void StartPhase2()
    {
        if (hasPhase2Started || !PhotonNetwork.IsMasterClient) return;
        hasPhase2Started = true;
        photonView.RPC("RPC_StartPhase2", RpcTarget.All);
    }

    [PunRPC]
    void RPC_StartPhase2()
    {
        isWipeoutPreparing = false;

        if (PhotonNetwork.IsMasterClient)
        {
            if (p2DualSlamCoroutine == null)
                p2DualSlamCoroutine = StartCoroutine(P2DualArmSlamRoutine());

            StopRockPattern(); StartRockPattern();
            StopLaserPattern(); StartLaserPattern();
            StopSweepPattern(); StartSweepPattern();
        }

        if (bossFaceRenderer != null && facePhase2 != null)
        {
            bossFaceRenderer.sprite = facePhase2;
        }
    }

    public void SetInstantKillFace(bool isGlow)
    {
        photonView.RPC("RPC_SetInstantKillFace", RpcTarget.All, isGlow);
    }

    [PunRPC]
    void RPC_SetInstantKillFace(bool isGlow)
    {
        if (bossFaceRenderer == null) return;

        if (isGlow && faceInstantKill != null)
        {
            bossFaceRenderer.sprite = faceInstantKill;
        }
        else if (!isGlow && facePhase1 != null)
        {
            bossFaceRenderer.sprite = facePhase1;
        }
    }

    public void SyncDisableObject(int viewID)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("RPC_SyncDisableObject", RpcTarget.AllBuffered, viewID);
        }
    }

    [PunRPC]
    public void RPC_SyncDisableObject(int viewID)
    {
        PhotonView targetView = PhotonView.Find(viewID);
        if (targetView != null && targetView.gameObject != null)
        {
            targetView.gameObject.SetActive(false);
        }
    }

    IEnumerator P2DualArmSlamRoutine()
    {
        while (true)
        {
            if (!isTentaclePhase)
            {
                BossArmController leftScript = p2LeftArm != null ? p2LeftArm.GetComponent<BossArmController>() : null;
                BossArmController rightScript = p2RightArm != null ? p2RightArm.GetComponent<BossArmController>() : null;

                bool isLeftDead = leftScript == null || leftScript.currentHealth <= 0;
                bool isRightDead = rightScript == null || rightScript.currentHealth <= 0;

                if (isLeftDead && isRightDead)
                {
                    isTentaclePhase = true;
                    photonView.RPC("RPC_StartTentaclePhase", RpcTarget.All);
                    yield break;
                }
            }

            yield return new WaitForSeconds(p2SlamPatternInterval);

            bool isLeft = true;
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

            if (players.Length > 0)
            {
                int leftCount = 0;
                int rightCount = 0;

                foreach (GameObject p in players)
                {
                    if (p.transform.position.x < mapCenterX) leftCount++;
                    else rightCount++;
                }

                if (leftCount == players.Length) isLeft = true;
                else if (rightCount == players.Length) isLeft = false;
                else isLeft = Random.value > 0.5f;
            }
            else
            {
                isLeft = Random.value > 0.5f;
            }

            bool isBound = PhotonNetwork.Time < (isLeft ? leftArmBindEndTime : rightArmBindEndTime);

            GameObject targetArmObj = isLeft ? p2LeftArm : p2RightArm;
            BossArmController targetArmScript = targetArmObj != null ? targetArmObj.GetComponent<BossArmController>() : null;
            bool isDead = targetArmScript != null && targetArmScript.currentHealth <= 0;

            if (isBound || isDead)
            {
                continue;
            }

            float targetX = CalculateTargetXInZone(isLeft);
            photonView.RPC("RPC_ExecuteP2DualArmSlam", RpcTarget.All, targetX, isLeft);
        }
    }

    float CalculateTargetXInZone(bool isLeft)
    {
        if (spawnMinX == null || spawnMaxX == null) return 0f;

        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        SpriteRenderer sr = currentArm.GetComponent<SpriteRenderer>();
        float actualWidth = (sr != null) ? sr.bounds.size.x : currentArm.transform.localScale.x;
        float halfWidth = actualWidth / 2f;

        float minBound = isLeft ? spawnMinX.position.x + halfWidth : mapCenterX + halfWidth;
        float maxBound = isLeft ? mapCenterX - halfWidth : spawnMaxX.position.x - halfWidth;

        float targetX = mapCenterX;

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        if (players.Length > 0)
        {
            List<GameObject> zonePlayers = new List<GameObject>();
            foreach (GameObject p in players)
            {
                if (isLeft && p.transform.position.x < mapCenterX) zonePlayers.Add(p);
                else if (!isLeft && p.transform.position.x >= mapCenterX) zonePlayers.Add(p);
            }

            if (zonePlayers.Count > 0)
            {
                GameObject targetPlayer = zonePlayers[Random.Range(0, zonePlayers.Count)];
                targetX = targetPlayer.transform.position.x;
            }
            else
            {
                GameObject targetPlayer = players[Random.Range(0, players.Length)];
                targetX = targetPlayer.transform.position.x;
            }
        }
        else
        {
            targetX = Random.Range(minBound, maxBound);
        }

        return Mathf.Clamp(targetX, minBound, maxBound);
    }

    [PunRPC]
    void RPC_ExecuteP2DualArmSlam(float targetX, bool isLeft)
    {
        StartCoroutine(P2ArmSlamExecutionRoutine(targetX, isLeft));
    }

    IEnumerator P2ArmSlamExecutionRoutine(float targetX, bool isLeft)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null) yield break;

        BossArmController armScript = currentArm.GetComponent<BossArmController>();

        if (isLeft) isLeftArmGrounded = false;
        else isRightArmGrounded = false;

        Vector3 groundPos = new Vector3(targetX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(targetX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null) groundPos = hit.point;

        float actualHeight = p2ArmSprite != null ? p2ArmSprite.bounds.size.y * p2ArmPrefabScale.y : p2ArmPrefabScale.y;
        float targetY = groundPos.y + (actualHeight / 2f) + p2ArmSlamYOffset;
        Vector3 targetPos = new Vector3(targetX, targetY, 0f);

        GameObject warningBox = new GameObject("P2ArmSlamWarning");
        warningBox.transform.position = targetPos;
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();

        SpriteRenderer armSr = currentArm.GetComponent<SpriteRenderer>();
        if (armSr != null) warningSr.sprite = armSr.sprite;

        warningSr.color = new Color(1f, 0f, 0f, 0.4f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = currentArm.transform.localScale;

        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doIdle");
            bossBodyAnimator.ResetTrigger("doLeftSlam");
            bossBodyAnimator.ResetTrigger("doRightSlam");
            if (isLeft) bossBodyAnimator.SetTrigger("doLeftSlam");
            else bossBodyAnimator.SetTrigger("doRightSlam");
        }

        yield return new WaitForSeconds(p2SlamWarningDelay);
        if (warningBox != null) Destroy(warningBox);

        currentArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        currentArm.SetActive(true);

        if (armScript != null) armScript.canDealDamage = true;

        while (Vector3.Distance(currentArm.transform.position, targetPos) > 0.01f)
        {
            currentArm.transform.position = Vector3.MoveTowards(currentArm.transform.position, targetPos, p2SlamSpeed * Time.deltaTime);
            yield return null;
        }
        currentArm.transform.position = targetPos;

        if (armScript != null) armScript.canDealDamage = false;

        TriggerIdle();

        if (isLeft) isLeftArmGrounded = true;
        else isRightArmGrounded = true;

        float timer = 0f;
        while (timer < p2GroundWaitTime || PhotonNetwork.Time < (isLeft ? leftArmBindEndTime : rightArmBindEndTime))
        {
            if (PhotonNetwork.Time >= (isLeft ? leftArmBindEndTime : rightArmBindEndTime))
            {
                timer += Time.deltaTime;
            }
            yield return null;
        }

        if (isLeft) isLeftArmGrounded = false;
        else isRightArmGrounded = false;

        Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f);
        while (Vector3.Distance(currentArm.transform.position, exitPos) > 0.1f)
        {
            currentArm.transform.position = Vector3.MoveTowards(currentArm.transform.position, exitPos, p2ReturnSpeed * Time.deltaTime);
            yield return null;
        }

        SpriteRenderer currentSr = currentArm.GetComponent<SpriteRenderer>();
        if (currentSr != null) currentSr.color = Color.white;

        if (isLeft) leftArmBindEndTime = 0;
        else rightArmBindEndTime = 0;

        currentArm.SetActive(false);
    }

    [PunRPC]
    void RPC_StartTentaclePhase()
    {
        Debug.Log("🦑 [2.5페이즈] 양팔 파괴! 촉수 패턴을 시작합니다!");
        SetInstantKillFace(true);

        if (bossBodyAnimator != null) bossBodyAnimator.SetTrigger("doTentaclePhase");

        if (PhotonNetwork.IsMasterClient)
        {
            if (tentaclePatternCoroutine != null) StopCoroutine(tentaclePatternCoroutine);
            tentaclePatternCoroutine = StartCoroutine(TentacleSetupAndRoutine());
        }
    }

    [PunRPC]
    void RPC_InitTentacleHealth(int viewID, int maxHP)
    {
        StartCoroutine(InitTentacleRoutine(viewID, maxHP));
    }

    IEnumerator InitTentacleRoutine(int viewID, int maxHP)
    {
        PhotonView pv = null;
        float waitTimer = 0f;
        while (pv == null && waitTimer < 2.0f)
        {
            pv = PhotonView.Find(viewID);
            if (pv == null)
            {
                waitTimer += Time.deltaTime;
                yield return null;
            }
        }
        if (pv != null)
        {
            BossArmController arm = pv.GetComponent<BossArmController>();
            if (arm != null)
            {
                arm.maxHealth = maxHP;
                arm.currentHealth = maxHP;
            }
        }
    }

    IEnumerator TentacleSetupAndRoutine()
    {
        yield return new WaitForSeconds(2.0f);

        activeTentacles.Clear();

        for (int i = 0; i < requiredTentacleKills; i++)
        {
            if (tentaclePrefab != null)
            {
                GameObject t = PhotonNetwork.Instantiate(tentaclePrefab.name, new Vector3(0, spawnMinY - 50f, 0), Quaternion.identity);
                int tViewID = t.GetComponent<PhotonView>().ViewID;
                photonView.RPC("RPC_InitTentacleHealth", RpcTarget.AllBuffered, tViewID, tentacleMaxHP);
                activeTentacles.Add(t);
            }
        }

        while (true)
        {
            yield return new WaitForSeconds(tentaclePatternInterval);

            List<GameObject> available = new List<GameObject>();
            foreach (var t in activeTentacles)
            {
                if (t != null)
                {
                    BossArmController arm = t.GetComponent<BossArmController>();
                    if (arm != null && arm.currentHealth > 0 && t.transform.position.y < spawnMinY - 20f)
                    {
                        available.Add(t);
                    }
                }
            }

            if (available.Count == 0) continue;

            int spawnCount = Random.value > 0.5f ? 1 : 2;
            spawnCount = Mathf.Min(spawnCount, available.Count);

            for (int i = 0; i < spawnCount; i++)
            {
                GameObject selected = available[i];
                int tViewID = selected.GetComponent<PhotonView>().ViewID;

                GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
                if (players.Length > 0)
                {
                    GameObject target = players[Random.Range(0, players.Length)];
                    if (target != null)
                    {
                        Vector3 targetPos = target.transform.position;
                        float randomAngle = Random.Range(30f, 150f) * Mathf.Deg2Rad;
                        float distance = 25f;
                        Vector3 startPos = targetPos + new Vector3(Mathf.Cos(randomAngle), Mathf.Sin(randomAngle), 0f) * distance;

                        selected.transform.position = startPos;

                        photonView.RPC("RPC_WarningAndMoveTentacle", RpcTarget.All, tViewID, startPos, targetPos);
                    }
                }

                if (i < spawnCount - 1) yield return new WaitForSeconds(0.3f);
            }
        }
    }

    [PunRPC]
    void RPC_WarningAndMoveTentacle(int viewID, Vector3 startPos, Vector3 targetPos)
    {
        StartCoroutine(WarningAndMoveRoutine(viewID, startPos, targetPos));
    }

    IEnumerator WarningAndMoveRoutine(int viewID, Vector3 startPos, Vector3 targetPos)
    {
        Vector3 direction = (targetPos - startPos).normalized;
        Vector3 groundHitPos = targetPos;

        RaycastHit2D[] hits = Physics2D.RaycastAll(startPos, direction, 100f, groundLayer);
        if (hits.Length > 0)
        {
            float lowestY = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.point.y < lowestY)
                {
                    lowestY = h.point.y;
                    groundHitPos = h.point;
                }
            }
        }
        else if (direction.y < 0)
        {
            float t = (spawnMinY - startPos.y) / direction.y;
            groundHitPos = startPos + direction * t;
        }

        GameObject warningLineObj = new GameObject("TentacleWarningLine");
        LineRenderer lr = warningLineObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        Vector3 endPos = groundHitPos + direction * tentacleEmbedDepth;

        lr.SetPosition(0, startPos);
        lr.SetPosition(1, endPos);

        lr.startWidth = tentacleWarningWidth;
        lr.endWidth = tentacleWarningWidth;

        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = new Color(1f, 0f, 0f, 0.4f);
        lr.endColor = new Color(1f, 0f, 0f, 0.4f);
        lr.sortingOrder = 10;

        yield return new WaitForSeconds(tentacleWarningDelay);
        if (warningLineObj != null) Destroy(warningLineObj);

        StartCoroutine(MoveTentacleRoutine(viewID, startPos, groundHitPos));
    }

    IEnumerator MoveTentacleRoutine(int viewID, Vector3 startPos, Vector3 groundHitPos)
    {
        PhotonView tentacleView = null;
        float waitFindTimer = 0f;
        while (tentacleView == null && waitFindTimer < 1.0f)
        {
            tentacleView = PhotonView.Find(viewID);
            if (tentacleView == null)
            {
                waitFindTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (tentacleView == null) yield break;
        GameObject tentacle = tentacleView.gameObject;

        tentacle.transform.position = startPos;

        Vector3 direction = (groundHitPos - startPos).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        tentacle.transform.rotation = Quaternion.Euler(0, 0, angle);

        BossArmController armScript = tentacle.GetComponent<BossArmController>();
        if (armScript != null)
        {
            armScript.canDealDamage = true;
        }

        Vector3 strikePos = groundHitPos + direction * tentacleEmbedDepth;
        bool isKilledByPlayer = false;

        while (tentacle != null && Vector3.Distance(tentacle.transform.position, strikePos) > 0.1f)
        {
            tentacle.transform.position = Vector3.MoveTowards(tentacle.transform.position, strikePos, tentacleSpeed * Time.deltaTime);

            if (armScript != null && armScript.currentHealth <= 0)
            {
                isKilledByPlayer = true;
                break;
            }
            yield return null;
        }

        if (tentacle != null && !isKilledByPlayer)
        {
            tentacle.transform.position = strikePos;
            if (armScript != null) armScript.canDealDamage = false;

            float waitTimer = 0f;
            while (waitTimer < tentacleGroundWaitTime)
            {
                if (tentacle == null || (armScript != null && armScript.currentHealth <= 0))
                {
                    isKilledByPlayer = true;
                    break;
                }
                waitTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (tentacle != null && !isKilledByPlayer)
        {
            while (tentacle != null && Vector3.Distance(tentacle.transform.position, startPos) > 0.1f)
            {
                tentacle.transform.position = Vector3.MoveTowards(tentacle.transform.position, startPos, (tentacleSpeed * 1.5f) * Time.deltaTime);

                if (armScript != null && armScript.currentHealth <= 0)
                {
                    isKilledByPlayer = true;
                    break;
                }
                yield return null;
            }

            if (tentacle != null && !isKilledByPlayer)
            {
                tentacle.transform.position = new Vector3(0, spawnMinY - 50f, 0);
            }
        }

        if (isKilledByPlayer)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("RPC_AddTentacleKill", RpcTarget.All);
            }

            if (tentacle != null)
            {
                tentacle.transform.position = new Vector3(0, spawnMinY - 50f, 0);
            }
        }
    }

    [PunRPC]
    void RPC_AddTentacleKill()
    {
        tentaclesKilled++;
        Debug.Log($"🐙 [보스전] 촉수를 파괴했습니다! ({tentaclesKilled}/{requiredTentacleKills})");

        if (PhotonNetwork.IsMasterClient && tentaclesKilled >= requiredTentacleKills)
        {
            BossPhaseManager phaseManager = FindObjectOfType<BossPhaseManager>();
            if (phaseManager != null)
            {
                phaseManager.StartFinalPhase();
            }
        }
    }

    // ==========================================
    // ⭐ [핵심 추가] 게임 클리어 시 보상 소환 및 포탈 비활성화
    // ==========================================
    [PunRPC]
    public void RPC_BossDefeated()
    {
        Debug.Log("🎉 [게임 클리어] 보스의 모든 패턴을 파훼하고 완벽하게 토벌했습니다!!");
        SetInstantKillFace(false);

        if (tentaclePatternCoroutine != null) StopCoroutine(tentaclePatternCoroutine);

        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalPhase");
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            bossBodyAnimator.ResetTrigger("doIdle");

            // 'BossDie4' 애니메이션을 실행할 트리거 발동
            bossBodyAnimator.SetTrigger("doDie");
        }

        if (bossFaceRenderer != null && faceDefeated != null)
        {
            bossFaceRenderer.sprite = faceDefeated;
        }

        // ⭐ 포탈 비활성화 로직
        if (entrancePortal != null)
        {
            entrancePortal.SetActive(false);
        }
        else
        {
            // 인스펙터 연결을 깜빡했어도 알아서 찾아 꺼줍니다!
            BossPortal[] portals = FindObjectsOfType<BossPortal>();
            foreach (BossPortal portal in portals)
            {
                if (portal != null) portal.gameObject.SetActive(false);
            }
        }

        // ⭐ 오직 마스터 클라이언트만 딜레이 후 지정 위치에 프리팹을 소환합니다!
        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(SpawnRewardRoutine());
        }
    }

    private IEnumerator SpawnRewardRoutine()
    {
        // 'BossDie4' 애니메이션이 연출될 시간만큼 기다려줍니다.
        yield return new WaitForSeconds(rewardSpawnDelay);

        // 지정된 위치와 이름이 있는지 안전하게 체크 후 소환!
        if (!string.IsNullOrEmpty(rewardPrefabName) && rewardSpawnPoint != null)
        {
            PhotonNetwork.Instantiate(rewardPrefabName, rewardSpawnPoint.position, Quaternion.identity);
            Debug.Log($"🎁 {rewardPrefabName} 오브젝트가 지정된 위치에 소환되었습니다!");
        }
        else
        {
            Debug.LogWarning("⚠️ 소환할 프리팹 이름(Reward Prefab Name)이나 지정 위치(Reward Spawn Point)가 비어있습니다. 인스펙터를 확인해주세요.");
        }
    }

    public void StopAllPatternsForWipeout()
    {
        isWipeoutPreparing = true;

        StopRockPattern();
        StopLaserPattern();
        StopArmSlamPattern();
        StopSweepPattern();

        if (activeArm != null) activeArm.SetActive(false);
        if (activeSweep != null) activeSweep.SetActive(false);

        if (p2DualSlamCoroutine != null) { StopCoroutine(p2DualSlamCoroutine); p2DualSlamCoroutine = null; }
        if (tentaclePatternCoroutine != null) { StopCoroutine(tentaclePatternCoroutine); tentaclePatternCoroutine = null; }

        string[] warningNames = { "TentacleWarningLine", "P2ArmSlamWarning", "SweepPerfectWarning", "ArmSlamPerfectWarning" };
        foreach (string wName in warningNames)
        {
            GameObject w;
            while ((w = GameObject.Find(wName)) != null)
            {
                w.name = "DestroyedWarning";
                Destroy(w);
            }
        }
    }

    public void FullResetBossRoom()
    {
        StopAllPatternsForWipeout();

        if (p2LeftArm != null)
        {
            p2LeftArm.SetActive(false);
            BossArmController script = p2LeftArm.GetComponent<BossArmController>();
            if (script != null) script.currentHealth = script.maxHealth;
        }
        if (p2RightArm != null)
        {
            p2RightArm.SetActive(false);
            BossArmController script = p2RightArm.GetComponent<BossArmController>();
            if (script != null) script.currentHealth = script.maxHealth;
        }

        hasPhase2Started = false;
        isTentaclePhase = false;
        tentaclesKilled = 0;
        isLeftArmGrounded = false;
        isRightArmGrounded = false;
        leftArmBindEndTime = 0;
        rightArmBindEndTime = 0;

        if (bossFaceRenderer != null && facePhase1 != null)
        {
            bossFaceRenderer.sprite = facePhase1;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            foreach (var t in activeTentacles)
            {
                if (t != null && t.GetComponent<PhotonView>().IsMine) PhotonNetwork.Destroy(t);
            }
            activeTentacles.Clear();

            BossArmController[] allArms = FindObjectsOfType<BossArmController>();
            foreach (var arm in allArms)
            {
                if (arm.gameObject != p2LeftArm && arm.gameObject != p2RightArm)
                {
                    PhotonView pv = arm.GetComponent<PhotonView>();
                    if (pv != null && pv.IsMine) PhotonNetwork.Destroy(arm.gameObject);
                }
            }
        }
    }

    public void TriggerWipeoutPrep()
    {
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalPhase");
            bossBodyAnimator.ResetTrigger("doIdle");
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");

            if (tentaclesKilled >= requiredTentacleKills)
            {
                bossBodyAnimator.SetTrigger("doFinalIdle");
            }
            else
            {
                bossBodyAnimator.SetTrigger("doWipeoutPrep");
            }
        }
    }

    public void TriggerFinalPhaseAnimation()
    {
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            bossBodyAnimator.ResetTrigger("doIdle");

            bossBodyAnimator.SetTrigger("doFinalPhase");
        }
    }

    public void TriggerIdle()
    {
        isWipeoutPreparing = false;

        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalPhase");
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            bossBodyAnimator.ResetTrigger("doIdle");

            if (tentaclesKilled >= requiredTentacleKills)
            {
                bossBodyAnimator.SetTrigger("doFinalIdle");
            }
            else
            {
                bossBodyAnimator.SetTrigger("doIdle");
            }
        }
    }

    public void BindBossArm(bool isLeft, float duration)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;

        if (currentArm == null || !currentArm.activeSelf) return;
        if (isLeft && !isLeftArmGrounded) return;
        if (!isLeft && !isRightArmGrounded) return;

        double endTime = PhotonNetwork.Time + duration;
        photonView.RPC("RPC_BindBossArm", RpcTarget.All, isLeft, endTime);
    }

    [PunRPC]
    void RPC_BindBossArm(bool isLeft, double endTime)
    {
        if (isLeft)
        {
            leftArmBindEndTime = endTime;
            if (leftBindCoroutine != null) StopCoroutine(leftBindCoroutine);
            leftBindCoroutine = StartCoroutine(BindBossArmRoutine(true, endTime));
        }
        else
        {
            rightArmBindEndTime = endTime;
            if (rightBindCoroutine != null) StopCoroutine(rightBindCoroutine);
            rightBindCoroutine = StartCoroutine(BindBossArmRoutine(false, endTime));
        }
    }

    IEnumerator BindBossArmRoutine(bool isLeft, double endTime)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null) yield break;

        SpriteRenderer sr = currentArm.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = new Color(0.7f, 0f, 1f, 1f);

        while (PhotonNetwork.Time < endTime)
        {
            yield return null;
        }

        if (sr != null) sr.color = Color.white;
    }

    public void StartRockPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && rockPatternCoroutine == null) rockPatternCoroutine = StartCoroutine(RockSpawnRoutine());
    }
    public void StopRockPattern() { if (rockPatternCoroutine != null) { StopCoroutine(rockPatternCoroutine); rockPatternCoroutine = null; } }
    IEnumerator RockSpawnRoutine() { while (true) { float randomX = Random.Range(spawnMinX.position.x, spawnMaxX.position.x); Vector3 spawnPos = new Vector3(randomX, spawnHeightY, 0f); photonView.RPC("RPC_WarnAndSpawnRock", RpcTarget.All, spawnPos); yield return new WaitForSeconds(rockSpawnInterval); } }

    [PunRPC]
    void RPC_WarnAndSpawnRock(Vector3 spawnPos)
    {
        if (isWipeoutPreparing) return;
        StartCoroutine(WarnAndSpawnRoutine(spawnPos));
    }
    IEnumerator WarnAndSpawnRoutine(Vector3 spawnPos)
    {
        GameObject warningObj = null;
        if (warningPrefab != null) { Vector3 wPos = spawnPos; RaycastHit2D hit = Physics2D.Raycast(spawnPos, Vector2.down, 100f, groundLayer); if (hit.collider != null) wPos = hit.point; warningObj = Instantiate(warningPrefab, wPos + Vector3.up * 0.1f, Quaternion.identity); }

        yield return new WaitForSeconds(warningDelay);

        if (isWipeoutPreparing) { if (warningObj != null) Destroy(warningObj); yield break; }

        if (warningObj != null) Destroy(warningObj);
        if (rockPrefab != null) Instantiate(rockPrefab, spawnPos, Quaternion.identity);
    }

    public void StartLaserPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && laserPatternCoroutine == null) laserPatternCoroutine = StartCoroutine(LaserPatternRoutine());
    }
    public void StopLaserPattern() { if (laserPatternCoroutine != null) { StopCoroutine(laserPatternCoroutine); laserPatternCoroutine = null; } }
    IEnumerator LaserPatternRoutine() { while (true) { yield return new WaitForSeconds(laserPatternInterval); Vector3[] starts = new Vector3[laserCountPerWave]; Vector3[] ends = new Vector3[laserCountPerWave]; float minX = spawnMinX.position.x; float maxX = spawnMaxX.position.x; float minY = spawnMinY; float maxY = spawnHeightY; for (int i = 0; i < laserCountPerWave; i++) { int type = Random.Range(0, 4); Vector3 sPos = Vector3.zero; Vector3 dir = Vector3.zero; switch (type) { case 0: sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f); dir = Vector3.down; break; case 1: bool L2R = Random.value > 0.5f; sPos = new Vector3(L2R ? minX : maxX, Random.Range(minY, maxY), 0f); dir = L2R ? Vector3.right : Vector3.left; break; case 2: sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f); dir = new Vector3(Random.Range(-1f, 1f), -1f, 0f).normalized; break; case 3: bool leftWall = Random.value > 0.5f; sPos = new Vector3(leftWall ? minX : maxX, Random.Range(minY, maxY), 0f); dir = new Vector3(leftWall ? 1f : -1f, Random.Range(-0.8f, 0.8f), 0f).normalized; break; } starts[i] = sPos; ends[i] = CalculateEndPosInsideBox(sPos, dir, minX, maxX, minY, maxY); } photonView.RPC("RPC_FireOmniLasers", RpcTarget.All, starts, ends); } }
    Vector3 CalculateEndPosInsideBox(Vector3 start, Vector3 dir, float minX, float maxX, float minY, float maxY) { float t = 100f; if (dir.x > 0) t = Mathf.Min(t, (maxX - start.x) / dir.x); else if (dir.x < 0) t = Mathf.Min(t, (minX - start.x) / dir.x); if (dir.y > 0) t = Mathf.Min(t, (maxY - start.y) / dir.y); else if (dir.y < 0) t = Mathf.Min(t, (minY - start.y) / dir.y); return start + dir * t; }

    [PunRPC]
    void RPC_FireOmniLasers(Vector3[] starts, Vector3[] ends)
    {
        if (isWipeoutPreparing) return;
        for (int i = 0; i < starts.Length; i++) { if (i < laserPool.Count && laserPool[i] != null) laserPool[i].FireLaser(starts[i], ends[i], laserTelegraphTime, laserDuration); }
    }

    public void StartArmSlamPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && slamPatternCoroutine == null) slamPatternCoroutine = StartCoroutine(ArmSlamPatternRoutine());
    }
    public void StopArmSlamPattern() { if (slamPatternCoroutine != null) { StopCoroutine(slamPatternCoroutine); slamPatternCoroutine = null; } }
    IEnumerator ArmSlamPatternRoutine() { while (true) { yield return new WaitForSeconds(slamPatternInterval); GameObject[] players = GameObject.FindGameObjectsWithTag("Player"); if (players.Length > 0) { GameObject target = players[Random.Range(0, players.Length)]; float targetX = target.transform.position.x; float actualWidth = armSprite != null ? armSprite.bounds.size.x * armPrefabScale.x : armPrefabScale.x; float halfWidth = actualWidth / 2f; targetX = Mathf.Clamp(targetX, spawnMinX.position.x + halfWidth, spawnMaxX.position.x - halfWidth); photonView.RPC("RPC_ExecuteArmSlam", RpcTarget.All, targetX); } } }

    [PunRPC]
    void RPC_ExecuteArmSlam(float targetX)
    {
        if (isWipeoutPreparing) return;
        StartCoroutine(ArmSlamExecutionRoutine(targetX));
    }
    IEnumerator ArmSlamExecutionRoutine(float targetX)
    {
        if (activeArm == null) yield break;
        Vector3 groundPos = new Vector3(targetX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(targetX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null) groundPos = hit.point;
        float actualHeight = armSprite != null ? armSprite.bounds.size.y * armPrefabScale.y : armPrefabScale.y;
        float targetY = groundPos.y + (actualHeight / 2f) + armSlamYOffset;
        Vector3 targetPos = new Vector3(targetX, targetY, 0f);
        GameObject warningBox = new GameObject("ArmSlamPerfectWarning");
        warningBox.transform.position = targetPos;
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();
        if (armSprite != null) { warningSr.sprite = armSprite; }
        warningSr.color = new Color(1f, 0f, 0f, 0.4f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = armPrefabScale;

        yield return new WaitForSeconds(slamWarningDelay);

        if (isWipeoutPreparing) { if (warningBox != null) Destroy(warningBox); yield break; }

        if (warningBox != null) Destroy(warningBox);
        activeArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        activeArm.SetActive(true);

        while (Vector3.Distance(activeArm.transform.position, targetPos) > 0.01f)
        {
            if (isWipeoutPreparing) { activeArm.SetActive(false); yield break; }
            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, targetPos, slamSpeed * Time.deltaTime);
            yield return null;
        }
        activeArm.transform.position = targetPos;

        yield return new WaitForSeconds(0.5f);

        Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f);
        while (Vector3.Distance(activeArm.transform.position, exitPos) > 0.1f)
        {
            if (isWipeoutPreparing) { activeArm.SetActive(false); yield break; }
            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, exitPos, returnSpeed * Time.deltaTime);
            yield return null;
        }
        activeArm.SetActive(false);
    }

    public void StartSweepPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && sweepPatternCoroutine == null) sweepPatternCoroutine = StartCoroutine(SweepPatternRoutine());
    }
    public void StopSweepPattern() { if (sweepPatternCoroutine != null) { StopCoroutine(sweepPatternCoroutine); sweepPatternCoroutine = null; } }
    IEnumerator SweepPatternRoutine() { while (true) { yield return new WaitForSeconds(sweepPatternInterval); bool isLeftToRight = Random.value > 0.5f; bool isTopSweep = Random.value > 0.5f; photonView.RPC("RPC_ExecuteSweep", RpcTarget.All, isLeftToRight, isTopSweep); } }

    [PunRPC]
    void RPC_ExecuteSweep(bool isLeftToRight, bool isTopSweep)
    {
        if (isWipeoutPreparing) return;
        StartCoroutine(SweepExecutionRoutine(isLeftToRight, isTopSweep));
    }
    IEnumerator SweepExecutionRoutine(bool isLeftToRight, bool isTopSweep)
    {
        if (activeSweep == null) yield break;

        float roomWidth = Mathf.Abs(spawnMaxX.position.x - spawnMinX.position.x);
        float centerX = (spawnMaxX.position.x + spawnMinX.position.x) / 2f;
        Vector3 groundPos = new Vector3(centerX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(centerX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null) groundPos = hit.point;

        float sweepHeight = sweepPrefabScale.y;
        SpriteRenderer sweepSr = activeSweep.GetComponent<SpriteRenderer>();
        Vector2 spritePivot = new Vector2(0.5f, 0.5f);

        if (sweepSr != null && sweepSr.sprite != null)
        {
            sweepHeight = sweepSr.sprite.bounds.size.y * activeSweep.transform.localScale.y;
            spritePivot = new Vector2(0.5f, sweepSr.sprite.pivot.y / sweepSr.sprite.rect.height);
        }

        float targetY = 0f;
        if (isTopSweep) targetY = groundPos.y + (sweepHeight / 2f) + topSweepYOffset;
        else targetY = groundPos.y + (sweepHeight / 2f) + sweepYOffset;

        GameObject warningBox = new GameObject("SweepPerfectWarning");
        warningBox.transform.position = new Vector3(centerX, targetY, 0f);
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();

        Texture2D rectTex = new Texture2D(1, 1);
        rectTex.SetPixel(0, 0, Color.white);
        rectTex.Apply();

        Sprite rectSprite = Sprite.Create(rectTex, new Rect(0, 0, 1, 1), spritePivot, 1f);

        warningSr.sprite = rectSprite;
        warningSr.color = new Color(1f, 0f, 0f, 0.35f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = new Vector3(roomWidth, sweepHeight, 1f);

        yield return new WaitForSeconds(sweepWarningDelay);

        if (isWipeoutPreparing)
        {
            Destroy(rectTex);
            Destroy(rectSprite);
            if (warningBox != null) Destroy(warningBox);
            yield break;
        }

        Destroy(rectTex);
        Destroy(rectSprite);
        if (warningBox != null) Destroy(warningBox);

        float padding = sweepPrefabScale.x;
        float startX = isLeftToRight ? spawnMinX.position.x - padding : spawnMaxX.position.x + padding;
        float endX = isLeftToRight ? spawnMaxX.position.x + padding : spawnMinX.position.x - padding;
        Vector3 startPos = new Vector3(startX, targetY, 0f);
        Vector3 endPos = new Vector3(endX, targetY, 0f);

        activeSweep.transform.position = startPos;
        activeSweep.SetActive(true);

        while (Vector3.Distance(activeSweep.transform.position, endPos) > 0.01f)
        {
            if (isWipeoutPreparing) { activeSweep.SetActive(false); yield break; }
            activeSweep.transform.position = Vector3.MoveTowards(activeSweep.transform.position, endPos, sweepSpeed * Time.deltaTime);
            yield return null;
        }
        activeSweep.SetActive(false);
    }

    private void OnDrawGizmos()
    {
        if (spawnMinX != null && spawnMaxX != null)
        {
            Gizmos.color = Color.red;
            float minX = spawnMinX.position.x; float maxX = spawnMaxX.position.x;
            Vector3 center = new Vector3((minX + maxX) / 2f, (spawnMinY + spawnHeightY) / 2f, 0f);
            Vector3 size = new Vector3(Mathf.Abs(maxX - minX), Mathf.Abs(spawnHeightY - spawnMinY), 0f);
            Gizmos.DrawWireCube(center, size);

            float curCenter = (minX + maxX) / 2f;

            Gizmos.color = Color.white;
            Gizmos.DrawLine(new Vector3(curCenter, spawnMinY, 0), new Vector3(curCenter, spawnHeightY, 0));

            Gizmos.color = new Color(0, 1, 1, 0.1f);
            Vector3 leftArea = new Vector3((minX + curCenter) / 2f, (spawnMinY + spawnHeightY) / 2f, 0);
            Gizmos.DrawCube(leftArea, new Vector3(Mathf.Abs(curCenter - minX), spawnHeightY - spawnMinY, 0));

            Gizmos.color = new Color(0, 0, 1, 0.1f);
            Vector3 rightArea = new Vector3((curCenter + maxX) / 2f, (spawnMinY + spawnHeightY) / 2f, 0);
            Gizmos.DrawCube(rightArea, new Vector3(Mathf.Abs(maxX - curCenter), spawnHeightY - spawnMinY, 0));

            Vector3 bossCenter = bossCenterOrigin != null ? bossCenterOrigin.position : new Vector3(curCenter, spawnHeightY, 0f);
            Vector3 floorCenter = new Vector3(curCenter, spawnMinY, 0f);

            Vector3 previewDir = (floorCenter - bossCenter).normalized;
            Vector3 previewHit = floorCenter;

            RaycastHit2D[] hits = Physics2D.RaycastAll(bossCenter, previewDir, 100f, groundLayer);
            if (hits.Length > 0)
            {
                float lowestY = float.MaxValue;
                foreach (var h in hits)
                {
                    if (h.point.y < lowestY)
                    {
                        lowestY = h.point.y;
                        previewHit = h.point;
                    }
                }
            }
            else if (previewDir.y < 0)
            {
                float t = (spawnMinY - bossCenter.y) / previewDir.y;
                previewHit = bossCenter + previewDir * t;
            }

            Vector3 previewEmbedPos = previewHit + previewDir * tentacleEmbedDepth;

            Vector3 perp = new Vector3(-previewDir.y, previewDir.x, 0f).normalized;
            float halfW = tentacleWarningWidth / 2f;

            Vector3 startLeft = bossCenter + perp * halfW;
            Vector3 startRight = bossCenter - perp * halfW;
            Vector3 endLeft = previewEmbedPos + perp * halfW;
            Vector3 endRight = previewEmbedPos - perp * halfW;

            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            Gizmos.DrawLine(startLeft, endLeft);
            Gizmos.DrawLine(startRight, endRight);
            Gizmos.DrawLine(startLeft, startRight);
            Gizmos.DrawLine(endLeft, endRight);

            Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
            Gizmos.DrawLine(bossCenter, previewHit);
            Gizmos.DrawWireSphere(previewHit, 0.5f);

            Gizmos.color = Color.red;
            Gizmos.DrawLine(previewHit, previewEmbedPos);
            Gizmos.DrawSphere(previewEmbedPos, 0.5f);
        }
    }
}