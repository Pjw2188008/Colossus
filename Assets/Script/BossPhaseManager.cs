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

    // ⭐ [신규] 전멸기 도중 사망자가 발생했는지 체크하는 변수
    private bool anyPlayerDiedDuringWipeout = false;

    void Start()
    {
        ResetAllCrystals();
    }

    // ⭐ [수정됨] 수정 상태를 끄고 체력까지 완벽하게 초기화하는 기능
    private void ResetAllCrystals()
    {
        ResetSingleCrystal(crystal1);
        ResetSingleCrystal(crystal2);
        ResetSingleCrystal(crystal3);
    }

    // ⭐ [신규] 개별 수정의 상태와 HP를 되돌리는 로직
    private void ResetSingleCrystal(GameObject crystalObj)
    {
        if (crystalObj == null) return;

        // 1. 오브젝트 비활성화
        crystalObj.SetActive(false);

        // 2. 수정에 붙은 체력 관리 스크립트를 찾아 HP 초기화 함수 호출
        // (주의: PhaseCrystal 스크립트 안에 ResetCrystalHP() 함수가 있어야 합니다!)
        PhaseCrystal crystalScript = crystalObj.GetComponent<PhaseCrystal>();
        if (crystalScript != null)
        {
            crystalScript.ResetCrystalHP();
        }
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
        anyPlayerDiedDuringWipeout = false; // ⭐ 전멸기 시작 시 사망 기록 초기화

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

        // ⭐ 사망자들이 방장(MasterClient)에게 죽었다고 보고할 시간을 잠시 기다림 (네트워크 지연 방지)
        yield return new WaitForSeconds(1.0f);

        if (anyPlayerDiedDuringWipeout)
        {
            Debug.Log("💀 [실패] 생존하지 못한 인원이 있습니다. 1페이즈를 재시작합니다.");
            photonView.RPC("RPC_RestartPhase1", RpcTarget.All);
        }
        else
        {
            Debug.Log("✨ [성공] 모두가 살아남았습니다! 2페이즈로 진입합니다.");
            yield return new WaitForSeconds(1.0f); // 2페이즈 진입 전 약간의 텀 주기
            photonView.RPC("RPC_StartPhase2", RpcTarget.All);
        }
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
                // ⭐ [핵심] 안전구역 밖에서 죽었다면 즉시 방장에게 보고합니다.
                photonView.RPC("RPC_ReportDeath", RpcTarget.MasterClient);
            }
        }

        if (currentSafeZone != null)
        {
            Destroy(currentSafeZone);
        }
    }

    // ⭐ [신규] 누군가 죽었을 때 방장만 확인하는 로직
    [PunRPC]
    void RPC_ReportDeath()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            anyPlayerDiedDuringWipeout = true;
        }
    }

    // ⭐ [신규] 1페이즈를 처음부터 다시 세팅하고 실행하는 로직
    [PunRPC]
    void RPC_RestartPhase1()
    {
        Debug.Log("🔄 [패턴 실패] 보스가 수정을 복구합니다! 1페이즈 재시작!");
        ResetAllCrystals();
        StartPhase1();
    }

    [PunRPC]
    void RPC_StartPhase2()
    {
        Debug.Log("🔥 [2페이즈 시작] 보스의 형태가 변합니다!");
    }

    // ==========================================
    // ⭐ 기즈모 (그대로 유지)
    // ==========================================
    private void OnDrawGizmos()
    {
        if (patternManager != null && patternManager.spawnMinX != null && patternManager.spawnMaxX != null)
        {
            float centerX = (patternManager.spawnMaxX.position.x + patternManager.spawnMinX.position.x) / 2f;
            float groundY = patternManager.spawnMinY;

            RaycastHit2D hit = Physics2D.Raycast(new Vector3(centerX, patternManager.spawnHeightY, 0f), Vector2.down, 100f, patternManager.groundLayer);
            if (hit.collider != null)
            {
                groundY = hit.point.y;
            }

            Vector3 targetPos = new Vector3(centerX, groundY + safeZoneYOffset, 0f);

            Gizmos.color = Color.red;
            Gizmos.DrawSphere(new Vector3(centerX, groundY, 0f), 0.2f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(centerX, groundY, 0f), targetPos);

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(targetPos, 1.5f);
        }
    }
}