using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class BossPatternManager : MonoBehaviourPun
{
    [Header("보스 방 구역 설정")]
    public Transform spawnMinX;
    public Transform spawnMaxX;
    public float spawnHeightY = 15f;
    public float spawnMinY = 0f;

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

    [Header("💪 보스 팔 내려찍기 패턴 설정")]
    public GameObject armPrefab;
    public float slamWarningDelay = 1.5f;
    public float slamSpeed = 60f;
    public float returnSpeed = 15f;
    public float slamPatternInterval = 5.0f;

    // ⭐ 이전의 armYOffset은 자동 계산되므로 삭제했습니다!

    private Coroutine slamPatternCoroutine;
    private GameObject activeArm;

    // ⭐ 프리팹의 원래 크기를 저장해둘 변수
    private Vector3 armPrefabScale;

    private bool hasBossStarted = false;

    void Awake()
    {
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
            // 1. 팔 프리팹의 원래 크기를 기억해둡니다 (예: x=6, y=2)
            armPrefabScale = armPrefab.transform.localScale;

            activeArm = Instantiate(armPrefab, new Vector3(0, spawnHeightY + 20f, 0), Quaternion.identity, transform);
            activeArm.SetActive(false);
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

        Debug.Log("🚪 [보스전] 플레이어가 방에 입장했습니다! 패턴 가동!");

        StartRockPattern();
        StartLaserPattern();
        StartArmSlamPattern();
    }

    // --------------------------------------------------
    // 🪨 낙석 패턴 (변경 없음)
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
    // 🔮 전방위 일자 레이저 패턴 (변경 없음)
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
    // 💪 팔 내려찍기 패턴 (동기화 및 계산 추가)
    // --------------------------------------------------
    public void StartArmSlamPattern()
    {
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && slamPatternCoroutine == null)
            slamPatternCoroutine = StartCoroutine(ArmSlamPatternRoutine());
    }

    public void StopArmSlamPattern()
    {
        if (slamPatternCoroutine != null)
        {
            StopCoroutine(slamPatternCoroutine);
            slamPatternCoroutine = null;
        }
    }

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

                // 타겟(플레이어)이 맵 밖에 있더라도, 팔은 무조건 빨간 박스(구역) 안에만 꽂히도록 가둡니다.
                targetX = Mathf.Clamp(targetX, spawnMinX.position.x, spawnMaxX.position.x);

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

        GameObject warning = null;
        if (warningPrefab != null)
        {
            warning = Instantiate(warningPrefab, groundPos + Vector3.up * 0.1f, Quaternion.identity);

            // ⭐ [추가됨] 경고 장판의 가로 크기(X축)를 보스 팔의 크기(x=6)와 똑같이 맞춥니다!
            Vector3 wScale = warning.transform.localScale;
            wScale.x = armPrefabScale.x;
            warning.transform.localScale = wScale;
        }

        yield return new WaitForSeconds(slamWarningDelay);

        if (warning != null) Destroy(warning);

        activeArm.SendMessage("ResetHit", SendMessageOptions.DontRequireReceiver);
        activeArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        activeArm.SetActive(true);

        // ⭐ [수정됨] 수동 입력 변수 없이, 팔의 Y축 길이(y=2)의 절반값을 더해서 바닥에 완벽히 닿게 계산합니다.
        float targetY = groundPos.y + (armPrefabScale.y / 2f);
        Vector3 targetPos = new Vector3(targetX, targetY, 0f);

        // 정밀한 도달을 위해 0.1f를 0.01f로 더 촘촘하게 변경했습니다.
        while (Vector3.Distance(activeArm.transform.position, targetPos) > 0.01f)
        {
            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, targetPos, slamSpeed * Time.deltaTime);
            yield return null;
        }

        // 반복문 종료 후 오차 방지를 위해 위치를 정확히 꽂아버립니다.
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
        }
    }
}