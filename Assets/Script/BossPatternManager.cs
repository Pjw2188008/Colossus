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

    public float p2SlamWarningDelay = 1.5f;
    public float p2SlamSpeed = 60f;
    public float p2ReturnSpeed = 15f;
    public float p2SlamPatternInterval = 5.0f;
    public float p2ArmSlamYOffset = 0f;

    public float p2GroundWaitTime = 2.0f;

    private Coroutine p2DualSlamCoroutine;
    private Vector3 p2ArmPrefabScale;
    private Sprite p2ArmSprite;

    private bool isLeftTurn = true;
    private bool isLeftArmBound = false;
    private bool isRightArmBound = false;
    private bool hasPhase2Started = false;

    private float mapCenterX;
    private Coroutine leftBindCoroutine;
    private Coroutine rightBindCoroutine;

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
        Debug.Log("🔥 [보스전 2페이즈] 지옥의 시작! 양팔 + 낙석 + 레이저 + 쓸기 패턴 활성화");

        if (PhotonNetwork.IsMasterClient)
        {
            if (p2DualSlamCoroutine == null)
                p2DualSlamCoroutine = StartCoroutine(P2DualArmSlamRoutine());

            StartRockPattern();
            StartLaserPattern();
            StartSweepPattern();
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
            Debug.Log($"[동기화 완료] ViewID {viewID} ({targetView.gameObject.name}) 비활성화 됨");
        }
    }

    // ==================================================
    // 👊 2페이즈: 구역별 양팔 루틴
    // ==================================================
    IEnumerator P2DualArmSlamRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(p2SlamPatternInterval);

            if (p2ArmSprite == null && p2LeftArm != null)
            {
                SpriteRenderer sr = p2LeftArm.GetComponent<SpriteRenderer>();
                if (sr != null) p2ArmSprite = sr.sprite;
                p2ArmPrefabScale = p2LeftArm.transform.localScale;
            }

            GameObject targetArm = isLeftTurn ? p2LeftArm : p2RightArm;
            if (targetArm != null)
            {
                BossArmController armScript = targetArm.GetComponent<BossArmController>();
                if (armScript != null && armScript.currentHealth > 0)
                {
                    float targetX = CalculateTargetXInZone(isLeftTurn);
                    photonView.RPC("RPC_ExecuteP2DualArmSlam", RpcTarget.All, targetX, isLeftTurn);
                }
            }

            isLeftTurn = !isLeftTurn;
        }
    }

    float CalculateTargetXInZone(bool isLeft)
    {
        if (spawnMinX == null || spawnMaxX == null) return 0f;
        float actualWidth = p2ArmSprite != null ? p2ArmSprite.bounds.size.x * p2ArmPrefabScale.x : p2ArmPrefabScale.x;
        float halfWidth = actualWidth / 2f;
        if (isLeft) return Random.Range(spawnMinX.position.x + halfWidth, mapCenterX - halfWidth);
        else return Random.Range(mapCenterX + halfWidth, spawnMaxX.position.x - halfWidth);
    }

    [PunRPC]
    void RPC_ExecuteP2DualArmSlam(float targetX, bool isLeft) { StartCoroutine(P2ArmSlamExecutionRoutine(targetX, isLeft)); }

    IEnumerator P2ArmSlamExecutionRoutine(float targetX, bool isLeft)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null) yield break;

        BossArmController armScript = currentArm.GetComponent<BossArmController>();

        if (armScript != null && armScript.currentHealth <= 0) yield break;

        Vector3 groundPos = new Vector3(targetX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(targetX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null) groundPos = hit.point;
        float actualHeight = p2ArmSprite != null ? p2ArmSprite.bounds.size.y * p2ArmPrefabScale.y : p2ArmPrefabScale.y;
        float targetY = groundPos.y + (actualHeight / 2f) + p2ArmSlamYOffset;
        Vector3 targetPos = new Vector3(targetX, targetY, 0f);

        GameObject warningBox = new GameObject("P2ArmSlamWarning");
        warningBox.transform.position = targetPos;
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();
        if (p2ArmSprite != null) warningSr.sprite = p2ArmSprite;
        warningSr.color = new Color(1f, 0f, 0f, 0.4f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = p2ArmPrefabScale;

        yield return new WaitForSeconds(p2SlamWarningDelay);
        if (warningBox != null) Destroy(warningBox);

        currentArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        currentArm.SetActive(true);
        if (armScript != null) armScript.canDealDamage = true;

        // 1. 바닥으로 내려찍기
        while (Vector3.Distance(currentArm.transform.position, targetPos) > 0.01f)
        {
            currentArm.transform.position = Vector3.MoveTowards(currentArm.transform.position, targetPos, p2SlamSpeed * Time.deltaTime);
            yield return null;
        }
        currentArm.transform.position = targetPos;
        if (armScript != null) armScript.canDealDamage = false;

        // ⭐ [수정됨] 내려찍은 직후, 각자 타이머를 세던 부분 삭제!
        // 대신 방장(MasterClient)만 대기 코루틴을 실행합니다.
        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(MasterWaitAndReturnRoutine(targetX, isLeft));
        }
    }

    // ⭐ [추가됨] 방장 전용 타이머 체크 코루틴
    IEnumerator MasterWaitAndReturnRoutine(float targetX, bool isLeft)
    {
        float timer = 0f;

        // 방장 컴퓨터에서만 바인드 여부와 기본 대기 시간을 계산
        while (timer < p2GroundWaitTime || (isLeft ? isLeftArmBound : isRightArmBound))
        {
            if (!(isLeft ? isLeftArmBound : isRightArmBound)) timer += Time.deltaTime;
            yield return null;
        }

        // 방장 기준 대기시간 + 바인드 시간이 모두 끝나면 
        // "모두 팔을 위로 올려라!" 라고 명령 하달
        photonView.RPC("RPC_ReturnP2Arm", RpcTarget.All, targetX, isLeft);
    }

    // ⭐ [추가됨] 방장 명령을 듣고 모든 클라이언트가 동시에 팔을 올림
    [PunRPC]
    void RPC_ReturnP2Arm(float targetX, bool isLeft)
    {
        StartCoroutine(P2ArmReturnRoutine(targetX, isLeft));
    }

    IEnumerator P2ArmReturnRoutine(float targetX, bool isLeft)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;

        // 대기 시간 도중에 팔이 죽어서 이미 꺼져있다면 그냥 리턴
        if (currentArm == null || !currentArm.activeInHierarchy) yield break;

        Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f);

        // 2. 동시에 위로 복귀 시작
        while (Vector3.Distance(currentArm.transform.position, exitPos) > 0.1f)
        {
            currentArm.transform.position = Vector3.MoveTowards(currentArm.transform.position, exitPos, p2ReturnSpeed * Time.deltaTime);
            yield return null;
        }

        SpriteRenderer currentSr = currentArm.GetComponent<SpriteRenderer>();
        if (currentSr != null) currentSr.color = Color.white;

        // 바인드 상태 혹시 몰라 한 번 더 초기화
        if (isLeft) isLeftArmBound = false; else isRightArmBound = false;

        currentArm.SetActive(false);
    }

    public void BindBossArm(bool isLeft, float duration)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null || !currentArm.activeSelf || currentArm.transform.position.y > spawnHeightY) return;
        if (isLeft) { if (leftBindCoroutine != null) StopCoroutine(leftBindCoroutine); leftBindCoroutine = StartCoroutine(BindBossArmRoutine(true, duration)); }
        else { if (rightBindCoroutine != null) StopCoroutine(rightBindCoroutine); rightBindCoroutine = StartCoroutine(BindBossArmRoutine(false, duration)); }
    }

    IEnumerator BindBossArmRoutine(bool isLeft, float duration)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (isLeft) isLeftArmBound = true; else isRightArmBound = true;
        SpriteRenderer sr = currentArm.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = new Color(0.7f, 0f, 1f, 1f);
        yield return new WaitForSeconds(duration);
        if (sr != null) sr.color = Color.white;
        if (isLeft) isLeftArmBound = false; else isRightArmBound = false;
    }

    // --------------------------------------------------
    // 🪨 기존 1페이즈 패턴들 유지
    // --------------------------------------------------
    public void StartRockPattern() { if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && rockPatternCoroutine == null) rockPatternCoroutine = StartCoroutine(RockSpawnRoutine()); }
    public void StopRockPattern() { if (rockPatternCoroutine != null) { StopCoroutine(rockPatternCoroutine); rockPatternCoroutine = null; } }
    IEnumerator RockSpawnRoutine() { while (true) { float randomX = Random.Range(spawnMinX.position.x, spawnMaxX.position.x); Vector3 spawnPos = new Vector3(randomX, spawnHeightY, 0f); photonView.RPC("RPC_WarnAndSpawnRock", RpcTarget.All, spawnPos); yield return new WaitForSeconds(rockSpawnInterval); } }
    [PunRPC] void RPC_WarnAndSpawnRock(Vector3 spawnPos) { StartCoroutine(WarnAndSpawnRoutine(spawnPos)); }
    IEnumerator WarnAndSpawnRoutine(Vector3 spawnPos) { GameObject warningObj = null; if (warningPrefab != null) { Vector3 wPos = spawnPos; RaycastHit2D hit = Physics2D.Raycast(spawnPos, Vector2.down, 100f, groundLayer); if (hit.collider != null) wPos = hit.point; warningObj = Instantiate(warningPrefab, wPos + Vector3.up * 0.1f, Quaternion.identity); } yield return new WaitForSeconds(warningDelay); if (warningObj != null) Destroy(warningObj); if (rockPrefab != null) Instantiate(rockPrefab, spawnPos, Quaternion.identity); }
    public void StartLaserPattern() { if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && laserPatternCoroutine == null) laserPatternCoroutine = StartCoroutine(LaserPatternRoutine()); }
    public void StopLaserPattern() { if (laserPatternCoroutine != null) { StopCoroutine(laserPatternCoroutine); laserPatternCoroutine = null; } }
    IEnumerator LaserPatternRoutine() { while (true) { yield return new WaitForSeconds(laserPatternInterval); Vector3[] starts = new Vector3[laserCountPerWave]; Vector3[] ends = new Vector3[laserCountPerWave]; float minX = spawnMinX.position.x; float maxX = spawnMaxX.position.x; float minY = spawnMinY; float maxY = spawnHeightY; for (int i = 0; i < laserCountPerWave; i++) { int type = Random.Range(0, 4); Vector3 sPos = Vector3.zero; Vector3 dir = Vector3.zero; switch (type) { case 0: sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f); dir = Vector3.down; break; case 1: bool L2R = Random.value > 0.5f; sPos = new Vector3(L2R ? minX : maxX, Random.Range(minY, maxY), 0f); dir = L2R ? Vector3.right : Vector3.left; break; case 2: sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f); dir = new Vector3(Random.Range(-1f, 1f), -1f, 0f).normalized; break; case 3: bool leftWall = Random.value > 0.5f; sPos = new Vector3(leftWall ? minX : maxX, Random.Range(minY, maxY), 0f); dir = new Vector3(leftWall ? 1f : -1f, Random.Range(-0.8f, 0.8f), 0f).normalized; break; } starts[i] = sPos; ends[i] = CalculateEndPosInsideBox(sPos, dir, minX, maxX, minY, maxY); } photonView.RPC("RPC_FireOmniLasers", RpcTarget.All, starts, ends); } }
    Vector3 CalculateEndPosInsideBox(Vector3 start, Vector3 dir, float minX, float maxX, float minY, float maxY) { float t = 100f; if (dir.x > 0) t = Mathf.Min(t, (maxX - start.x) / dir.x); else if (dir.x < 0) t = Mathf.Min(t, (minX - start.x) / dir.x); if (dir.y > 0) t = Mathf.Min(t, (maxY - start.y) / dir.y); else if (dir.y < 0) t = Mathf.Min(t, (minY - start.y) / dir.y); return start + dir * t; }
    [PunRPC] void RPC_FireOmniLasers(Vector3[] starts, Vector3[] ends) { for (int i = 0; i < starts.Length; i++) { if (i < laserPool.Count && laserPool[i] != null) laserPool[i].FireLaser(starts[i], ends[i], laserTelegraphTime, laserDuration); } }
    public void StartArmSlamPattern() { if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && slamPatternCoroutine == null) slamPatternCoroutine = StartCoroutine(ArmSlamPatternRoutine()); }
    public void StopArmSlamPattern() { if (slamPatternCoroutine != null) { StopCoroutine(slamPatternCoroutine); slamPatternCoroutine = null; } }
    IEnumerator ArmSlamPatternRoutine() { while (true) { yield return new WaitForSeconds(slamPatternInterval); GameObject[] players = GameObject.FindGameObjectsWithTag("Player"); if (players.Length > 0) { GameObject target = players[Random.Range(0, players.Length)]; float targetX = target.transform.position.x; float actualWidth = armSprite != null ? armSprite.bounds.size.x * armPrefabScale.x : armPrefabScale.x; float halfWidth = actualWidth / 2f; targetX = Mathf.Clamp(targetX, spawnMinX.position.x + halfWidth, spawnMaxX.position.x - halfWidth); photonView.RPC("RPC_ExecuteArmSlam", RpcTarget.All, targetX); } } }
    [PunRPC] void RPC_ExecuteArmSlam(float targetX) { StartCoroutine(ArmSlamExecutionRoutine(targetX)); }
    IEnumerator ArmSlamExecutionRoutine(float targetX) { if (activeArm == null) yield break; Vector3 groundPos = new Vector3(targetX, spawnMinY, 0f); RaycastHit2D hit = Physics2D.Raycast(new Vector3(targetX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer); if (hit.collider != null) groundPos = hit.point; float actualHeight = armSprite != null ? armSprite.bounds.size.y * armPrefabScale.y : armPrefabScale.y; float targetY = groundPos.y + (actualHeight / 2f) + armSlamYOffset; Vector3 targetPos = new Vector3(targetX, targetY, 0f); GameObject warningBox = new GameObject("ArmSlamPerfectWarning"); warningBox.transform.position = targetPos; SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>(); if (armSprite != null) { warningSr.sprite = armSprite; } warningSr.color = new Color(1f, 0f, 0f, 0.4f); warningSr.sortingOrder = 10; warningBox.transform.localScale = armPrefabScale; yield return new WaitForSeconds(slamWarningDelay); if (warningBox != null) Destroy(warningBox); activeArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f); activeArm.SetActive(true); while (Vector3.Distance(activeArm.transform.position, targetPos) > 0.01f) { activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, targetPos, slamSpeed * Time.deltaTime); yield return null; } activeArm.transform.position = targetPos; yield return new WaitForSeconds(0.5f); Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f); while (Vector3.Distance(activeArm.transform.position, exitPos) > 0.1f) { activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, exitPos, returnSpeed * Time.deltaTime); yield return null; } activeArm.SetActive(false); }
    public void StartSweepPattern() { if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && sweepPatternCoroutine == null) sweepPatternCoroutine = StartCoroutine(SweepPatternRoutine()); }
    public void StopSweepPattern() { if (sweepPatternCoroutine != null) { StopCoroutine(sweepPatternCoroutine); sweepPatternCoroutine = null; } }
    IEnumerator SweepPatternRoutine() { while (true) { yield return new WaitForSeconds(sweepPatternInterval); bool isLeftToRight = Random.value > 0.5f; bool isTopSweep = Random.value > 0.5f; photonView.RPC("RPC_ExecuteSweep", RpcTarget.All, isLeftToRight, isTopSweep); } }
    [PunRPC] void RPC_ExecuteSweep(bool isLeftToRight, bool isTopSweep) { StartCoroutine(SweepExecutionRoutine(isLeftToRight, isTopSweep)); }
    IEnumerator SweepExecutionRoutine(bool isLeftToRight, bool isTopSweep) { if (activeSweep == null) yield break; float roomWidth = Mathf.Abs(spawnMaxX.position.x - spawnMinX.position.x); float centerX = (spawnMaxX.position.x + spawnMinX.position.x) / 2f; Vector3 groundPos = new Vector3(centerX, spawnMinY, 0f); RaycastHit2D hit = Physics2D.Raycast(new Vector3(centerX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer); if (hit.collider != null) groundPos = hit.point; float targetY = 0f; if (isTopSweep) targetY = groundPos.y + (sweepPrefabScale.y / 2f) + topSweepYOffset; else targetY = groundPos.y + (sweepPrefabScale.y / 2f) + sweepYOffset; GameObject warningBox = new GameObject("SweepPerfectWarning"); warningBox.transform.position = new Vector3(centerX, targetY, 0f); SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>(); SpriteRenderer sweepSr = activeSweep.GetComponent<SpriteRenderer>(); if (sweepSr != null) warningSr.sprite = sweepSr.sprite; warningSr.color = new Color(1f, 0f, 0f, 0.35f); warningSr.sortingOrder = 10; float spriteNativeWidth = warningSr.sprite != null ? warningSr.sprite.bounds.size.x : 1f; warningBox.transform.localScale = new Vector3(roomWidth / spriteNativeWidth, sweepPrefabScale.y, 1f); yield return new WaitForSeconds(sweepWarningDelay); if (warningBox != null) Destroy(warningBox); float padding = sweepPrefabScale.x; float startX = isLeftToRight ? spawnMinX.position.x - padding : spawnMaxX.position.x + padding; float endX = isLeftToRight ? spawnMaxX.position.x + padding : spawnMinX.position.x - padding; Vector3 startPos = new Vector3(startX, targetY, 0f); Vector3 endPos = new Vector3(endX, targetY, 0f); activeSweep.transform.position = startPos; activeSweep.SetActive(true); while (Vector3.Distance(activeSweep.transform.position, endPos) > 0.01f) { activeSweep.transform.position = Vector3.MoveTowards(activeSweep.transform.position, endPos, sweepSpeed * Time.deltaTime); yield return null; } activeSweep.SetActive(false); }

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
            Gizmos.color = Color.white; Gizmos.DrawLine(new Vector3(curCenter, spawnMinY, 0), new Vector3(curCenter, spawnHeightY, 0));
            Gizmos.color = new Color(0, 1, 1, 0.1f); Vector3 leftArea = new Vector3((minX + curCenter) / 2f, (spawnMinY + spawnHeightY) / 2f, 0); Gizmos.DrawCube(leftArea, new Vector3(Mathf.Abs(curCenter - minX), spawnHeightY - spawnMinY, 0));
            Gizmos.color = new Color(0, 0, 1, 0.1f); Vector3 rightArea = new Vector3((curCenter + maxX) / 2f, (spawnMinY + spawnHeightY) / 2f, 0); Gizmos.DrawCube(rightArea, new Vector3(Mathf.Abs(maxX - curCenter), spawnHeightY - spawnMinY, 0));
            float groundY = spawnMinY; RaycastHit2D hit = Physics2D.Raycast(new Vector3(center.x, spawnHeightY, 0f), Vector2.down, 100f, groundLayer); if (hit.collider != null) groundY = hit.point.y;
            System.Action<GameObject, float, Color, string> DrawArmPreview = (armObj, yOffset, color, name) => { if (armObj == null) return; Vector3 scale = armObj.transform.localScale; float height = scale.y; float width = scale.x; SpriteRenderer sr = armObj.GetComponent<SpriteRenderer>(); if (sr != null && sr.sprite != null) { height = sr.sprite.bounds.size.y * scale.y; width = sr.sprite.bounds.size.x * scale.x; } float targetY = groundY + (height / 2f) + yOffset; float previewX = name.Contains("Left") ? minX + (curCenter - minX) / 2f : curCenter + (maxX - curCenter) / 2f; Vector3 previewPos = new Vector3(previewX, targetY, 0f); Gizmos.color = Color.yellow; Gizmos.DrawLine(new Vector3(previewPos.x, groundY, 0f), previewPos); Gizmos.color = color; Gizmos.DrawWireCube(previewPos, new Vector3(width, height, 1f)); Gizmos.color = new Color(color.r, color.g, color.b, 0.1f); Gizmos.DrawCube(previewPos, new Vector3(width, height, 1f)); };
            DrawArmPreview(p2LeftArm, p2ArmSlamYOffset, Color.cyan, "Left");
            DrawArmPreview(p2RightArm, p2ArmSlamYOffset, Color.blue, "Right");
        }
    }
}