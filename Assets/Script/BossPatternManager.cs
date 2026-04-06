using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class BossPatternManager : MonoBehaviourPun
{
    [Header("맵 환경 설정")]
    public GameObject fogObject; // ⭐ 추가됨: 안개 오브젝트 연결 칸

    [Header("보스 방 구역 설정")]
    public Transform spawnMinX;
    public Transform spawnMaxX;
    public float spawnHeightY = 15f;
    public float spawnMinY = 0f;

    [Header("낙석 및 경고 설정")]
    public GameObject rockPrefab;
    public GameObject warningPrefab; // 낙석용 일반 경고 장판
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

    [Header("💪 보스 팔 내려찍기 패턴 설정")]
    public GameObject armPrefab;
    public float slamWarningDelay = 1.5f;
    public float slamSpeed = 60f;
    public float returnSpeed = 15f;
    public float slamPatternInterval = 5.0f;

    [Tooltip("팔이 땅에 닿았을 때 미세한 틈이 있다면 이 값으로 조절하세요 (음수면 땅으로 파고듭니다)")]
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

    [Tooltip("하단 쓸기: 바닥에서 얼마나 띄워서 쓸 것인지 (0이면 바닥에 딱 붙음)")]
    public float sweepYOffset = 0.5f;

    [Tooltip("상단 쓸기: 바닥에서 얼마나 '높이' 띄워서 쓸 것인지 (점프하면 맞고 가만히 있으면 안 맞는 높이)")]
    public float topSweepYOffset = 4.0f;

    private Coroutine sweepPatternCoroutine;
    private GameObject activeSweep;
    private Vector3 sweepPrefabScale;

    private bool hasBossStarted = false;

    void Awake()
    {
        // ⭐ 추가됨: 게임 시작 시(기믹 푸는 동안) 안개를 먼저 꺼둡니다.
        if (fogObject != null)
        {
            fogObject.SetActive(false);
        }

        if (laserPrefab != null)
        {
            for (int i = 0; i < laserCountPerWave; i++)
            {
                GameObject obj = Instantiate(laserPrefab, Vector3.zero, Quaternion.identity, transform);
                CrystalLaser cl = obj.GetComponent<CrystalLaser>();
                if (cl != null) laserPool.Add(cl);
            }
        }

        if (armPrefab != null)
        {
            armPrefabScale = armPrefab.transform.localScale;
            SpriteRenderer sr = armPrefab.GetComponent<SpriteRenderer>();
            if (sr != null) armSprite = sr.sprite;

            activeArm = Instantiate(armPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform);
            activeArm.SetActive(false);
        }

        if (sweepPrefab != null)
        {
            sweepPrefabScale = sweepPrefab.transform.localScale;
            activeSweep = Instantiate(sweepPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform);
            activeSweep.SetActive(false);
        }
    }

    void Start() { }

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

        Debug.Log("🚪 [보스전] 플레이어가 방에 입장했습니다! 페이즈 매니저의 명령 대기 중...");

        // ⭐ 추가됨: 보스전이 본격적으로 시작될 때 안개를 확 켭니다!
        if (fogObject != null)
        {
            fogObject.SetActive(true);
        }
    }

    // --------------------------------------------------
    // 🪨 낙석 패턴
    // --------------------------------------------------
    public void StartRockPattern() { if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && rockPatternCoroutine == null) rockPatternCoroutine = StartCoroutine(RockSpawnRoutine()); }
    public void StopRockPattern() { if (rockPatternCoroutine != null) { StopCoroutine(rockPatternCoroutine); rockPatternCoroutine = null; } }

    IEnumerator RockSpawnRoutine()
    {
        while (true)
        {
            float randomX = Random.Range(spawnMinX.position.x, spawnMaxX.position.x);
            Vector3 spawnPos = new Vector3(randomX, spawnHeightY, 0f);
            photonView.RPC("RPC_WarnAndSpawnRock", RpcTarget.All, spawnPos);
            yield return new WaitForSeconds(rockSpawnInterval);
        }
    }

    [PunRPC]
    void RPC_WarnAndSpawnRock(Vector3 spawnPos) { StartCoroutine(WarnAndSpawnRoutine(spawnPos)); }

    IEnumerator WarnAndSpawnRoutine(Vector3 spawnPos)
    {
        GameObject warningObj = null;
        if (warningPrefab != null)
        {
            Vector3 wPos = spawnPos;
            RaycastHit2D hit = Physics2D.Raycast(spawnPos, Vector2.down, 100f, groundLayer);
            if (hit.collider != null) wPos = hit.point;
            warningObj = Instantiate(warningPrefab, wPos + Vector3.up * 0.1f, Quaternion.identity);
        }
        yield return new WaitForSeconds(warningDelay);
        if (warningObj != null) Destroy(warningObj);
        if (rockPrefab != null) Instantiate(rockPrefab, spawnPos, Quaternion.identity);
    }

    // --------------------------------------------------
    // 🔮 전방위 일자 레이저 패턴
    // --------------------------------------------------
    public void StartLaserPattern() { if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && laserPatternCoroutine == null) laserPatternCoroutine = StartCoroutine(LaserPatternRoutine()); }
    public void StopLaserPattern() { if (laserPatternCoroutine != null) { StopCoroutine(laserPatternCoroutine); laserPatternCoroutine = null; } }

    IEnumerator LaserPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(laserPatternInterval);
            Vector3[] starts = new Vector3[laserCountPerWave];
            Vector3[] ends = new Vector3[laserCountPerWave];

            float minX = spawnMinX.position.x; float maxX = spawnMaxX.position.x;
            float minY = spawnMinY; float maxY = spawnHeightY;

            for (int i = 0; i < laserCountPerWave; i++)
            {
                int type = Random.Range(0, 4);
                Vector3 sPos = Vector3.zero; Vector3 dir = Vector3.zero;

                switch (type)
                {
                    case 0: sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f); dir = Vector3.down; break;
                    case 1: bool L2R = Random.value > 0.5f; sPos = new Vector3(L2R ? minX : maxX, Random.Range(minY, maxY), 0f); dir = L2R ? Vector3.right : Vector3.left; break;
                    case 2: sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f); dir = new Vector3(Random.Range(-1f, 1f), -1f, 0f).normalized; break;
                    case 3: bool leftWall = Random.value > 0.5f; sPos = new Vector3(leftWall ? minX : maxX, Random.Range(minY, maxY), 0f); dir = new Vector3(leftWall ? 1f : -1f, Random.Range(-0.8f, 0.8f), 0f).normalized; break;
                }
                starts[i] = sPos;
                ends[i] = CalculateEndPosInsideBox(sPos, dir, minX, maxX, minY, maxY);
            }
            photonView.RPC("RPC_FireOmniLasers", RpcTarget.All, starts, ends);
        }
    }

    Vector3 CalculateEndPosInsideBox(Vector3 start, Vector3 dir, float minX, float maxX, float minY, float maxY)
    {
        float t = 100f;
        if (dir.x > 0) t = Mathf.Min(t, (maxX - start.x) / dir.x);
        else if (dir.x < 0) t = Mathf.Min(t, (minX - start.x) / dir.x);
        if (dir.y > 0) t = Mathf.Min(t, (maxY - start.y) / dir.y);
        else if (dir.y < 0) t = Mathf.Min(t, (minY - start.y) / dir.y);
        return start + dir * t;
    }

    [PunRPC]
    void RPC_FireOmniLasers(Vector3[] starts, Vector3[] ends)
    {
        for (int i = 0; i < starts.Length; i++)
        {
            if (i < laserPool.Count && laserPool[i] != null)
                laserPool[i].FireLaser(starts[i], ends[i], laserTelegraphTime, laserDuration);
        }
    }

    // --------------------------------------------------
    // 💪 팔 내려찍기 패턴 (⭐ 방 밖으로 나가는 현상 100% 방지)
    // --------------------------------------------------
    public void StartArmSlamPattern()
    {
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && slamPatternCoroutine == null)
            slamPatternCoroutine = StartCoroutine(ArmSlamPatternRoutine());
    }

    public void StopArmSlamPattern() { if (slamPatternCoroutine != null) { StopCoroutine(slamPatternCoroutine); slamPatternCoroutine = null; } }

    IEnumerator ArmSlamPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(slamPatternInterval);
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
            if (players.Length > 0)
            {
                GameObject target = players[Random.Range(0, players.Length)];
                float targetX = target.transform.position.x;

                // ⭐ 1. 팔의 실제 픽셀 너비를 계산합니다.
                float actualWidth = armSprite != null ? armSprite.bounds.size.x * armPrefabScale.x : armPrefabScale.x;
                float halfWidth = actualWidth / 2f;

                // ⭐ 2. 방의 맨 끝(MinX, MaxX)에서 팔의 절반 두께만큼 안쪽으로 가둬둡니다!
                targetX = Mathf.Clamp(targetX, spawnMinX.position.x + halfWidth, spawnMaxX.position.x - halfWidth);

                photonView.RPC("RPC_ExecuteArmSlam", RpcTarget.All, targetX);
            }
        }
    }

    [PunRPC]
    void RPC_ExecuteArmSlam(float targetX) { StartCoroutine(ArmSlamExecutionRoutine(targetX)); }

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

        if (armSprite != null)
        {
            warningSr.sprite = armSprite;
        }

        warningSr.color = new Color(1f, 0f, 0f, 0.4f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = armPrefabScale;

        yield return new WaitForSeconds(slamWarningDelay);

        if (warningBox != null) Destroy(warningBox);

        activeArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        activeArm.SetActive(true);

        while (Vector3.Distance(activeArm.transform.position, targetPos) > 0.01f)
        {
            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, targetPos, slamSpeed * Time.deltaTime);
            yield return null;
        }
        activeArm.transform.position = targetPos;

        yield return new WaitForSeconds(0.5f);

        Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f);
        while (Vector3.Distance(activeArm.transform.position, exitPos) > 0.1f)
        {
            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, exitPos, returnSpeed * Time.deltaTime);
            yield return null;
        }
        activeArm.SetActive(false);
    }

    // --------------------------------------------------
    // 🌪️ 상단/하단 쓸기 패턴
    // --------------------------------------------------
    public void StartSweepPattern()
    {
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && sweepPatternCoroutine == null)
            sweepPatternCoroutine = StartCoroutine(SweepPatternRoutine());
    }

    public void StopSweepPattern() { if (sweepPatternCoroutine != null) { StopCoroutine(sweepPatternCoroutine); sweepPatternCoroutine = null; } }

    IEnumerator SweepPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(sweepPatternInterval);

            bool isLeftToRight = Random.value > 0.5f;
            bool isTopSweep = Random.value > 0.5f;

            photonView.RPC("RPC_ExecuteSweep", RpcTarget.All, isLeftToRight, isTopSweep);
        }
    }

    [PunRPC]
    void RPC_ExecuteSweep(bool isLeftToRight, bool isTopSweep)
    {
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

        float targetY = 0f;
        if (isTopSweep)
        {
            targetY = groundPos.y + (sweepPrefabScale.y / 2f) + topSweepYOffset;
        }
        else
        {
            targetY = groundPos.y + (sweepPrefabScale.y / 2f) + sweepYOffset;
        }

        GameObject warningBox = new GameObject("SweepPerfectWarning");
        warningBox.transform.position = new Vector3(centerX, targetY, 0f);

        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();
        SpriteRenderer sweepSr = activeSweep.GetComponent<SpriteRenderer>();

        if (sweepSr != null) warningSr.sprite = sweepSr.sprite;

        warningSr.color = new Color(1f, 0f, 0f, 0.35f);
        warningSr.sortingOrder = 10;

        float spriteNativeWidth = warningSr.sprite != null ? warningSr.sprite.bounds.size.x : 1f;
        warningBox.transform.localScale = new Vector3(roomWidth / spriteNativeWidth, sweepPrefabScale.y, 1f);

        yield return new WaitForSeconds(sweepWarningDelay);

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
            Gizmos.color = new Color(1f, 0f, 0f, 0.1f); Gizmos.DrawCube(center, size);

            if (armPrefab != null)
            {
                float groundY = spawnMinY;
                RaycastHit2D hit = Physics2D.Raycast(new Vector3(center.x, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
                if (hit.collider != null) groundY = hit.point.y;

                float armHeight = armPrefab.transform.localScale.y;
                float armWidth = armPrefab.transform.localScale.x;

                SpriteRenderer sr = armPrefab.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    armHeight = sr.sprite.bounds.size.y * armPrefab.transform.localScale.y;
                    armWidth = sr.sprite.bounds.size.x * armPrefab.transform.localScale.x;
                }

                float targetY = groundY + (armHeight / 2f) + armSlamYOffset;
                Vector3 previewPos = new Vector3(center.x, targetY, 0f);

                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(new Vector3(center.x, groundY, 0f), previewPos);

                Gizmos.color = Color.magenta;
                Gizmos.DrawWireCube(previewPos, new Vector3(armWidth, armHeight, 1f));
            }
        }
    }
}