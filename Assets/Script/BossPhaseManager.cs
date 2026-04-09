using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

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

    // ⭐ [신규] 전멸기 이펙트 위치 조절 변수!
    [Tooltip("전멸기 이펙트가 소환될 위치를 맵 중앙을 기준으로 조절합니다. (씬 뷰의 주황색 기즈모 확인)")]
    public Vector3 wipeEffectOffset = Vector3.zero;

    [Tooltip("즉사기 생존 성공 후 2페이즈가 시작되기 전까지 대기하는 시간(초)입니다.")]
    public float phase2TransitionDelay = 3.0f;

    private GameObject currentSafeZone;

    private bool anyPlayerDiedDuringWipeout = false;

    void Start()
    {
        ResetAllCrystals();
    }

    private void ResetAllCrystals()
    {
        ResetSingleCrystal(crystal1);
        ResetSingleCrystal(crystal2);
        ResetSingleCrystal(crystal3);
    }

    private void ResetSingleCrystal(GameObject crystalObj)
    {
        if (crystalObj == null) return;

        crystalObj.SetActive(false);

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

            patternManager.SetInstantKillFace(true);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(WipeoutSequenceRoutine());
        }
    }

    IEnumerator WipeoutSequenceRoutine()
    {
        anyPlayerDiedDuringWipeout = false;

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

        yield return new WaitForSeconds(1.0f);

        if (anyPlayerDiedDuringWipeout)
        {
            Debug.Log("💀 [실패] 생존하지 못한 인원이 있습니다. 1페이즈를 재시작합니다.");
            photonView.RPC("RPC_RestartPhase1", RpcTarget.All);
        }
        else
        {
            Debug.Log($"✨ [성공] 모두가 살아남았습니다! {phase2TransitionDelay}초 뒤 2페이즈로 진입합니다.");
            yield return new WaitForSeconds(phase2TransitionDelay);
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
            Vector3 wipeoutPos = Vector3.zero;

            if (patternManager != null && patternManager.spawnMinX != null && patternManager.spawnMaxX != null)
            {
                float centerX = (patternManager.spawnMaxX.position.x + patternManager.spawnMinX.position.x) / 2f;
                float centerY = (patternManager.spawnHeightY + patternManager.spawnMinY) / 2f;

                // ⭐ 오프셋을 더해서 최종 소환 위치 결정!
                wipeoutPos = new Vector3(centerX, centerY, 0f) + wipeEffectOffset;
            }

            Instantiate(wipeEffectPrefab, wipeoutPos, Quaternion.identity);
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
                photonView.RPC("RPC_ReportDeath", RpcTarget.MasterClient);
            }
        }

        if (currentSafeZone != null)
        {
            Destroy(currentSafeZone);
        }
    }

    [PunRPC]
    void RPC_ReportDeath()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            anyPlayerDiedDuringWipeout = true;
        }
    }

    [PunRPC]
    void RPC_RestartPhase1()
    {
        Debug.Log("🔄 [패턴 실패] 보스가 수정을 복구합니다! 1페이즈 재시작!");

        if (patternManager != null)
        {
            patternManager.SetInstantKillFace(false);
        }

        ResetAllCrystals();
        StartPhase1();
    }

    [PunRPC]
    void RPC_StartPhase2()
    {
        Debug.Log("🔥 [2페이즈 시작] 보스의 형태가 변합니다!");

        if (patternManager != null)
        {
            patternManager.StartPhase2();
        }
    }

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

            // 안전구역 기즈모
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(new Vector3(centerX, groundY, 0f), 0.2f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(centerX, groundY, 0f), targetPos);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(targetPos, 1.5f);

            // ⭐ [신규] 전멸기(즉사기) 이펙트 스폰 위치 기즈모
            float centerY = (patternManager.spawnHeightY + patternManager.spawnMinY) / 2f;
            Vector3 centerPos = new Vector3(centerX, centerY, 0f);
            Vector3 wipeoutFinalPos = centerPos + wipeEffectOffset;

            // 중앙에서 이동하는 경로를 점선(혹은 얇은 선)으로 표시
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f); // 반투명 주황색
            Gizmos.DrawLine(centerPos, wipeoutFinalPos);

            // 최종 이펙트 소환 위치 표시 (주황색 십자선 + 커다란 원)
            Gizmos.color = new Color(1f, 0.5f, 0f, 1f); // 진한 주황색
            Gizmos.DrawWireSphere(wipeoutFinalPos, 2.0f); // 이펙트 범위 가이드
            Gizmos.DrawLine(wipeoutFinalPos + Vector3.up * 1f, wipeoutFinalPos + Vector3.down * 1f);
            Gizmos.DrawLine(wipeoutFinalPos + Vector3.left * 1f, wipeoutFinalPos + Vector3.right * 1f);
        }
    }
}