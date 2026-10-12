using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class StatuePatternManager : MonoBehaviourPun
{
    [Header("⭐ 조각상이 떨어질 위치들 (빈 오브젝트)")]
    public Transform[] dropPoints;
    [Header("⭐ 조각상 프리팹 (FallingStatue 스크립트 필수!)")]
    public GameObject blackRookPrefab;
    public GameObject whiteRookPrefab;
    [Header("⭐ [자동 연동] 보스 부하 연결")]
    public MinionController myMinion;
    [Header("⭐ 패턴 난이도 설정")]
    public float patternInterval = 4f; // 몇 초마다 떨어뜨릴지
    public int minDropCount = 2; // 한 번에 떨어질 최소 개수
    public int maxDropCount = 5; // 한 번에 떨어질 최대 개수
    private void Start()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(StatuePatternRoutine());
        }
    }

    private IEnumerator StatuePatternRoutine()
    {
        while (true)
        {
            if (myMinion != null && myMinion.gameObject.activeInHierarchy)
            {
                if (dropPoints.Length > 0 && blackRookPrefab != null && whiteRookPrefab != null)
                {
                    int dropCount = Random.Range(minDropCount, maxDropCount + 1);
                    dropCount = Mathf.Min(dropCount, dropPoints.Length);
                    List<int> availableIndices = new List<int>();
                    for (int i = 0; i < dropPoints.Length; i++)
                    {
                        availableIndices.Add(i);
                    }

                    List<Vector3> selectedPositions = new List<Vector3>();
                    List<bool> isBlackList = new List<bool>();
                    for (int i = 0; i < dropCount; i++)
                    {
                        int rand = Random.Range(0, availableIndices.Count);
                        int selectedIndex = availableIndices[rand];
                        availableIndices.RemoveAt(rand);
                        selectedPositions.Add(dropPoints[selectedIndex].position);
                        isBlackList.Add(Random.value > 0.5f);
                    }

                    photonView.RPC(nameof(RPC_SpawnMultipleStatues), RpcTarget.All, selectedPositions.ToArray(), isBlackList.ToArray());
                }
            }

            yield return new WaitForSeconds(patternInterval);
        }
    }

    [PunRPC]
    private void RPC_SpawnMultipleStatues(Vector3[] positions, bool[] isBlack)
    {
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject prefabToSpawn = isBlack[i] ? blackRookPrefab : whiteRookPrefab;
            if (prefabToSpawn == null)
                continue;
            GameObject rook = Instantiate(prefabToSpawn, positions[i], Quaternion.identity);
            FallingStatue fallingScript = rook.GetComponent<FallingStatue>();
            if (fallingScript != null)
            {
                fallingScript.StartFall();
            }
            else
            {
                Debug.LogError($"🚨 [오류] '{prefabToSpawn.name}' 프리팹에 'FallingStatue' 스크립트가 안 붙어있습니다!!");
                Destroy(rook);
            }
        }
    }

    // ==========================================
    // ⭐ 에디터에서 낙하 위치와 범위를 보여주는 기즈모
    // ==========================================
    private void OnDrawGizmos()
    {
        if (dropPoints == null || dropPoints.Length == 0)
            return;
        // 프리팹이 없다면 기본값 사용
        float previewDropDistance = 12f;
        Vector2 previewWarningSize = new Vector2(2.5f, 0.5f);
        // 등록된 프리팹이 있다면 프리팹의 설정값을 그대로 가져와서 그립니다!
        if (blackRookPrefab != null)
        {
            FallingStatue fs = blackRookPrefab.GetComponent<FallingStatue>();
            if (fs != null)
            {
                previewDropDistance = fs.dropDistance;
                previewWarningSize = fs.warningSize;
            }
        }

        foreach (Transform t in dropPoints)
        {
            if (t == null)
                continue;
            // 1. 천장 생성 위치 (하늘색 동그라미)
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(t.position, 0.5f);
            // 2. 떨어지는 낙하 경로 (노란색 선)
            Vector3 groundPos = t.position + (Vector3.down * previewDropDistance);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(t.position, groundPos);
            // 3. 바닥 타격/경고 범위 (빨간색 네모)
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(groundPos, previewWarningSize);
        }
    }
}
