using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BossPhaseManager : MonoBehaviourPun
{
    [Header("연결 설정")]
    public BossPatternManager patternManager;

    [Header("페이즈 1 기믹: 수정들")]
    public GameObject crystal1;
    public GameObject crystal2;
    public GameObject crystal3;

    [Header("전멸기(즉사기) 설정")]
    public float wipeDelay = 5.0f;
    public GameObject safeZonePrefab;
    public GameObject wipeEffectPrefab;

    [Tooltip("안전구역이 바닥에서 얼마나 떠 있을지 세밀하게 조절합니다 (0이면 바닥에 딱 붙음)")]
    public float safeZoneYOffset = 0.5f;

    private GameObject currentSafeZone;

    void Start()
    {
        if (crystal1 != null) crystal1.SetActive(false);
        if (crystal2 != null) crystal2.SetActive(false);
        if (crystal3 != null) crystal3.SetActive(false);
    }

    public void StartPhase1()
    {
        photonView.RPC("RPC_ActivateCrystal", RpcTarget.All, 1);
    }

    public void OnCrystalDestroyed(int destroyedType)
    {
        if (destroyedType == 1)
        {
            photonView.RPC("RPC_ActivateCrystal", RpcTarget.All, 2);
        }
        else if (destroyedType == 2)
        {
            photonView.RPC("RPC_ActivateCrystal", RpcTarget.All, 3);
        }
        else if (destroyedType == 3)
        {
            photonView.RPC("RPC_Phase1Clear", RpcTarget.All);
        }
    }

    [PunRPC]
    void RPC_ActivateCrystal(int type)
    {
        if (type == 1 && crystal1 != null) crystal1.SetActive(true);
        if (type == 2 && crystal2 != null) crystal2.SetActive(true);
        if (type == 3 && crystal3 != null) crystal3.SetActive(true);

        if (patternManager != null)
        {
            if (type == 1)
            {
                patternManager.StartRockPattern();
                patternManager.StartLaserPattern();
            }
            else if (type == 2)
            {
                patternManager.StartArmSlamPattern();
                patternManager.StartSweepPattern();
            }
        }
    }

    [PunRPC]
    void RPC_Phase1Clear()
    {
        Debug.Log("🚨 [경고] 모든 수정 파괴! 보스의 패턴이 멈추고 전멸기를 준비합니다!");

        if (patternManager != null)
        {
            patternManager.StopRockPattern();
            patternManager.StopLaserPattern();
            patternManager.StopArmSlamPattern();
            patternManager.StopSweepPattern();
        }

        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(WipeoutSequenceRoutine());
        }
    }

    IEnumerator WipeoutSequenceRoutine()
    {
        float centerX = 0f;
        float groundY = 0f;

        if (patternManager != null)
        {
            centerX = (patternManager.spawnMaxX.position.x + patternManager.spawnMinX.position.x) / 2f;

            RaycastHit2D hit = Physics2D.Raycast(new Vector3(centerX, patternManager.spawnHeightY, 0f), Vector2.down, 100f, patternManager.groundLayer);
            if (hit.collider != null)
            {
                groundY = hit.point.y;
            }
            else
            {
                groundY = patternManager.spawnMinY;
            }
        }

        Vector3 safeZonePos = new Vector3(centerX, groundY + safeZoneYOffset, 0f);

        photonView.RPC("RPC_SpawnSafeZone", RpcTarget.All, safeZonePos);

        yield return new WaitForSeconds(wipeDelay);

        photonView.RPC("RPC_ExecuteWipeout", RpcTarget.All);

        yield return new WaitForSeconds(2.0f);

        photonView.RPC("RPC_StartPhase2", RpcTarget.All);
    }

    [PunRPC]
    void RPC_SpawnSafeZone(Vector3 pos)
    {
        if (safeZonePrefab != null)
        {
            currentSafeZone = Instantiate(safeZonePrefab, pos, Quaternion.identity);

            SpriteRenderer sr = currentSafeZone.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingOrder = 15;

                if (sr.color.a <= 0.1f)
                {
                    Color newColor = sr.color;
                    newColor.a = 0.5f;
                    sr.color = newColor;
                }
            }

            Debug.Log("🛡️ [안전구역] 맵 중앙에 생성됨! 5초 뒤 전멸기가 터집니다!");
        }
        else
        {
            Debug.LogError("🚨 [오류] BossPhaseManager에 Safe Zone Prefab이 비어있습니다!! 프리팹을 넣어주세요!");
        }
    }

    [PunRPC]
    void RPC_ExecuteWipeout()
    {
        Debug.Log("💥 [전멸기 발동] 콰광!!");

        if (wipeEffectPrefab != null)
        {
            Instantiate(wipeEffectPrefab, Vector3.zero, Quaternion.identity);
        }

        PlayerController myPlayer = null;
        foreach (var pc in FindObjectsOfType<PlayerController>())
        {
            if (pc.photonView.IsMine)
            {
                myPlayer = pc;
                break;
            }
        }

        if (myPlayer != null)
        {
            bool isSafe = false;

            if (currentSafeZone != null)
            {
                BossSafeZone safeZoneScript = currentSafeZone.GetComponent<BossSafeZone>();
                if (safeZoneScript != null && safeZoneScript.safePlayers.Contains(myPlayer))
                {
                    isSafe = true;
                    Debug.Log("🛡️ 안전구역에 있어 즉사기를 피했습니다!");
                }
            }

            if (!isSafe)
            {
                myPlayer.TakeDamage(9999);
            }
        }

        if (currentSafeZone != null)
        {
            Destroy(currentSafeZone);
        }
    }

    [PunRPC]
    void RPC_StartPhase2()
    {
        Debug.Log("🔥 [2페이즈 시작] 보스의 형태가 변합니다!");
    }

    // ==========================================
    // ⭐ 추가된 기즈모: 에디터에서 안전구역 위치 미리보기
    // ==========================================
    private void OnDrawGizmos()
    {
        if (patternManager != null && patternManager.spawnMinX != null && patternManager.spawnMaxX != null)
        {
            float centerX = (patternManager.spawnMaxX.position.x + patternManager.spawnMinX.position.x) / 2f;
            float groundY = patternManager.spawnMinY;

            // 진짜 바닥 위치 계산
            RaycastHit2D hit = Physics2D.Raycast(new Vector3(centerX, patternManager.spawnHeightY, 0f), Vector2.down, 100f, patternManager.groundLayer);
            if (hit.collider != null)
            {
                groundY = hit.point.y;
            }

            Vector3 targetPos = new Vector3(centerX, groundY + safeZoneYOffset, 0f);

            // 1. 진짜 바닥 위치 (빨간색 작은 점)
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(new Vector3(centerX, groundY, 0f), 0.2f);

            // 2. 바닥에서부터 안전구역까지 이어지는 선 (노란색 선)
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(centerX, groundY, 0f), targetPos);

            // 3. 실제 안전구역이 생성될 중심 위치 (청록색 둥근 테두리)
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(targetPos, 1.5f);
        }
    }
}