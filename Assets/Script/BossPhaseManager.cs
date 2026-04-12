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

    [Header("보스전 시작 트리거")]
    [Tooltip("전투를 시작할 때 F키를 누르는 상호작용 오브젝트(수정)를 여기에 넣어주세요! 실패 시 자동으로 다시 나타납니다.")]
    public GameObject startTriggerObject;

    [Header("전멸기(즉사기) 설정")]
    public float wipeDelay = 5.0f;
    public GameObject safeZonePrefab;
    public GameObject wipeEffectPrefab;

    [Tooltip("전멸기 이펙트가 화면에 머무는 최대 시간(초)입니다. (안전 판정 시 조기 삭제됨)")]
    public float wipeEffectDuration = 5.0f;

    [Tooltip("안전구역이 바닥에서 얼마나 떠 있을지 세밀하게 조절합니다 (0이면 바닥에 딱 붙음)")]
    public float safeZoneYOffset = 0.5f;

    [Tooltip("전멸기 이펙트가 소환될 위치를 맵 중앙을 기준으로 조절합니다. (씬 뷰의 주황색 기즈모 확인)")]
    public Vector3 wipeEffectOffset = Vector3.zero;

    [Tooltip("즉사기 생존 성공 후 2페이즈가 시작되기 전까지 대기하는 시간(초)입니다.")]
    public float phase2TransitionDelay = 3.0f;

    private GameObject currentSafeZone;
    private GameObject activeWipeEffect;
    private bool anyPlayerDiedDuringWipeout = false;

    private List<int> deadPlayerViewIDs = new List<int>();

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
            patternManager.StopAllPatternsForWipeout();
            patternManager.SetInstantKillFace(true);
            patternManager.TriggerWipeoutPrep();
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

        photonView.RPC("RPC_ClearWipeEffect", RpcTarget.All);

        if (anyPlayerDiedDuringWipeout)
        {
            // 전멸 판정은 이제 RPC_ReportPlayerDeath가 알아서 하므로 여기선 대기!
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
        }
    }

    // ⭐ [수정된 핵심 로직] 전멸기가 터질 때 모두가 구역 안에 있는지 확인!
    [PunRPC]
    void RPC_ExecuteWipeout()
    {
        Debug.Log("💥 [전멸기 발동] 콰광!!");

        if (patternManager != null)
        {
            patternManager.TriggerIdle();
        }

        if (wipeEffectPrefab != null)
        {
            Vector3 wipeoutPos = Vector3.zero;

            if (patternManager != null && patternManager.spawnMinX != null && patternManager.spawnMaxX != null)
            {
                float centerX = (patternManager.spawnMaxX.position.x + patternManager.spawnMinX.position.x) / 2f;
                float centerY = (patternManager.spawnHeightY + patternManager.spawnMinY) / 2f;

                wipeoutPos = new Vector3(centerX, centerY, 0f) + wipeEffectOffset;
            }

            activeWipeEffect = Instantiate(wipeEffectPrefab, wipeoutPos, Quaternion.identity);
            Destroy(activeWipeEffect, wipeEffectDuration);
        }

        // 1. 안전구역 안에 있는 플레이어 수를 셉니다.
        int safePlayerCount = 0;
        BossSafeZone safeZoneScript = null;

        if (currentSafeZone != null)
        {
            safeZoneScript = currentSafeZone.GetComponent<BossSafeZone>();
            if (safeZoneScript != null)
            {
                safePlayerCount = safeZoneScript.safePlayers.Count;
            }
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

            // 2. 현재 방에 있는 모든 인원(보통 2명)이 들어와야만 성공으로 인정합니다.
            // (혼자 테스트할 때는 1명만 확인)
            int requiredPlayers = PhotonNetwork.CurrentRoom.PlayerCount;

            if (safeZoneScript != null && safePlayerCount >= requiredPlayers)
            {
                // 요구 인원수를 모두 채웠고, 내 캐릭터도 그 안에 있다면 생존!
                if (safeZoneScript.safePlayers.Contains(myPlayer))
                {
                    isSafe = true;
                    Debug.Log("🛡️ 안전구역에 팀원 모두가 모여 즉사기를 완벽하게 피했습니다!");
                }
            }
            else if (safeZoneScript != null && safePlayerCount > 0 && safePlayerCount < requiredPlayers)
            {
                Debug.Log($"⚠️ [협동 실패] 안전구역에 {safePlayerCount}명만 들어왔습니다! 전멸기를 막지 못해 모두 즉사합니다!");
            }

            // 3. 생존 조건을 만족하지 못하면 무조건 죽습니다! (관전 중이 아니라면)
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
    void RPC_ClearWipeEffect()
    {
        if (activeWipeEffect != null)
        {
            Destroy(activeWipeEffect);
            activeWipeEffect = null;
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
    public void RPC_ReportPlayerDeath(int viewID)
    {
        if (!deadPlayerViewIDs.Contains(viewID))
        {
            deadPlayerViewIDs.Add(viewID);
            Debug.Log($"💀 [사망] 플레이어 {viewID} 쓰러짐! (현재 사망자: {deadPlayerViewIDs.Count}명 / 전체: {PhotonNetwork.CurrentRoom.PlayerCount}명)");
        }

        if (PhotonNetwork.IsMasterClient)
        {
            if (deadPlayerViewIDs.Count >= PhotonNetwork.CurrentRoom.PlayerCount)
            {
                Debug.Log("🚨 [전멸] 모든 플레이어가 사망했습니다! 보스방을 초기화합니다.");
                photonView.RPC("RPC_ResetBossRoom", RpcTarget.All);
            }
        }
    }

    public void FailBossFight()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        photonView.RPC("RPC_ResetBossRoom", RpcTarget.All);
    }

    [PunRPC]
    void RPC_ResetBossRoom()
    {
        Debug.Log("🔄 [전투 실패] 플레이어가 전멸했습니다! 보스와 맵을 대기 상태로 초기화합니다.");

        deadPlayerViewIDs.Clear();

        if (patternManager != null)
        {
            patternManager.StopAllPatternsForWipeout();
            patternManager.SetInstantKillFace(false);
            patternManager.TriggerIdle();
        }

        ResetAllCrystals();
        RPC_ClearWipeEffect();

        if (startTriggerObject != null)
        {
            startTriggerObject.SetActive(true);
        }

        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController pc in allPlayers)
        {
            if (pc.photonView.IsMine)
            {
                pc.ReviveAndTeleport();
            }
        }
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

            Gizmos.color = Color.red;
            Gizmos.DrawSphere(new Vector3(centerX, groundY, 0f), 0.2f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(centerX, groundY, 0f), targetPos);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(targetPos, 1.5f);

            float centerY = (patternManager.spawnHeightY + patternManager.spawnMinY) / 2f;
            Vector3 centerPos = new Vector3(centerX, centerY, 0f);
            Vector3 wipeoutFinalPos = centerPos + wipeEffectOffset;

            Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
            Gizmos.DrawLine(centerPos, wipeoutFinalPos);

            Gizmos.color = new Color(1f, 0.5f, 0f, 1f);
            Gizmos.DrawWireSphere(wipeoutFinalPos, 2.0f);
            Gizmos.DrawLine(wipeoutFinalPos + Vector3.up * 1f, wipeoutFinalPos + Vector3.down * 1f);
            Gizmos.DrawLine(wipeoutFinalPos + Vector3.left * 1f, wipeoutFinalPos + Vector3.right * 1f);
        }
    }
}