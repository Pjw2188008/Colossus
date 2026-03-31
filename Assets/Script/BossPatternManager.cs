using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class BossPatternManager : MonoBehaviourPun
{
    [Header("보스 방 구역 설정")]
    public Transform spawnMinX;
    public Transform spawnMaxX;
    [Tooltip("천장 높이")]
    public float spawnHeightY = 15f;
    [Tooltip("바닥 높이")]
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
    }

    void Start()
    {
        StartRockPattern();
        StartLaserPattern();
    }

    public void StartRockPattern()
    {
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && rockPatternCoroutine == null)
            rockPatternCoroutine = StartCoroutine(RockSpawnRoutine());
    }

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

    public void StartLaserPattern()
    {
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && laserPatternCoroutine == null)
            laserPatternCoroutine = StartCoroutine(LaserPatternRoutine());
    }

    IEnumerator LaserPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(laserPatternInterval);

            Vector3[] starts = new Vector3[laserCountPerWave];
            Vector3[] ends = new Vector3[laserCountPerWave];

            float minX = spawnMinX.position.x;
            float maxX = spawnMaxX.position.x;
            float minY = spawnMinY;
            float maxY = spawnHeightY;

            for (int i = 0; i < laserCountPerWave; i++)
            {
                int type = Random.Range(0, 4);
                Vector3 sPos = Vector3.zero;
                Vector3 dir = Vector3.zero;

                switch (type)
                {
                    case 0: // 수직 (천장 -> 바닥)
                        sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f);
                        dir = Vector3.down;
                        break;
                    case 1: // 가로
                        bool L2R = Random.value > 0.5f;
                        sPos = new Vector3(L2R ? minX : maxX, Random.Range(minY, maxY), 0f);
                        dir = L2R ? Vector3.right : Vector3.left;
                        break;
                    case 2: // 대각선 (천장 시작)
                        sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f);
                        dir = new Vector3(Random.Range(-1f, 1f), -1f, 0f).normalized;
                        break;
                    case 3: // 대각선 (벽 시작)
                        bool leftWall = Random.value > 0.5f;
                        sPos = new Vector3(leftWall ? minX : maxX, Random.Range(minY, maxY), 0f);
                        dir = new Vector3(leftWall ? 1f : -1f, Random.Range(-0.8f, 0.8f), 0f).normalized;
                        break;
                }

                starts[i] = sPos;
                // ⭐ 경계 박스 내부에서 끝점 계산
                ends[i] = CalculateEndPosInsideBox(sPos, dir, minX, maxX, minY, maxY);
            }
            photonView.RPC("RPC_FireOmniLasers", RpcTarget.All, starts, ends);
        }
    }

    // ⭐ 레이저가 빨간 박스 경계선에 닿는 지점을 계산하는 수학 함수
    Vector3 CalculateEndPosInsideBox(Vector3 start, Vector3 dir, float minX, float maxX, float minY, float maxY)
    {
        float t = 100f; // 기본 사거리
        // X축 경계 검사
        if (dir.x > 0) t = Mathf.Min(t, (maxX - start.x) / dir.x);
        else if (dir.x < 0) t = Mathf.Min(t, (minX - start.x) / dir.x);
        // Y축 경계 검사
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