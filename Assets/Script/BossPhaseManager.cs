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
    [Header("1페이즈 전멸기 설정")]
    public float wipeDelay = 5.0f;
    [Tooltip("맵 중앙에 미리 배치해둔 '1페이즈용 안전구역' 오브젝트를 드래그해서 넣어주세요.")]
    public GameObject phase1SafeZone;
    public GameObject wipeEffectPrefab;
    [Tooltip("전멸기 이펙트가 화면에 머무는 최대 시간(초)입니다.")]
    public float wipeEffectDuration = 5.0f;
    [Tooltip("전멸기 이펙트가 소환될 위치를 조절합니다.")]
    public Vector3 wipeEffectOffset = Vector3.zero;
    [Tooltip("즉사기 생존 성공 후 2페이즈가 시작되기 전까지 대기하는 시간(초)입니다.")]
    public float phase2TransitionDelay = 3.0f;
    [Header("최후의 발악 (3페이즈) 설정")]
    [Tooltip("씬에 미리 배치해둔 안전구역 오브젝트 4개를 순서대로(예: 12시, 3시, 6시, 9시) 넣어주세요.")]
    public GameObject[] finalSafeZones;
    [Tooltip("연속 즉사기가 터지기 전 주어지는 대기 시간입니다.")]
    public float finalWipeDelay = 4.0f;
    [Tooltip("한 번 즉사기가 터지고 다음 안전구역이 생길 때까지의 대기 시간입니다.")]
    public float delayBetweenFinalWipes = 2.0f;
    private Coroutine phase1WipeoutCoroutine;
    private Coroutine finalWipeoutCoroutine;
    private GameObject activeWipeEffect;
    private List<int> deadPlayerViewIDs = new List<int>();
    // ⭐ [신규 추가] 보스가 이미 죽었는지 확인하는 클리어 스위치
    private bool isGameCleared = false;
    private void Start()
    {
        ResetAllCrystals();
        if (phase1SafeZone != null)
            phase1SafeZone.SetActive(false);
        if (finalSafeZones != null)
        {
            foreach (var zone in finalSafeZones)
            {
                if (zone != null)
                    zone.SetActive(false);
            }
        }
    }

    private void ResetAllCrystals()
    {
        if (crystal1 != null)
        {
            crystal1.SetActive(false);
            var c = crystal1.GetComponent<PhaseCrystal>();
            if (c != null)
                c.ResetCrystalHP();
        }

        if (crystal2 != null)
        {
            crystal2.SetActive(false);
            var c = crystal2.GetComponent<PhaseCrystal>();
            if (c != null)
                c.ResetCrystalHP();
        }

        if (crystal3 != null)
        {
            crystal3.SetActive(false);
            var c = crystal3.GetComponent<PhaseCrystal>();
            if (c != null)
                c.ResetCrystalHP();
        }
    }

    public void StartPhase1()
    {
        photonView.RPC(nameof(RPC_ActivateCrystal), RpcTarget.All, 1);
    }

    public void OnCrystalDestroyed(int destroyedType)
    {
        if (destroyedType == 1)
        {
            photonView.RPC(nameof(RPC_ActivateCrystal), RpcTarget.All, 2);
        }
        else if (destroyedType == 2)
        {
            photonView.RPC(nameof(RPC_ActivateCrystal), RpcTarget.All, 3);
        }
        else if (destroyedType == 3)
        {
            photonView.RPC(nameof(RPC_Phase1Clear), RpcTarget.All);
        }
    }

    [PunRPC]
    private void RPC_ActivateCrystal(int type)
    {
        if (type == 1 && crystal1 != null)
            crystal1.SetActive(true);
        if (type == 2 && crystal2 != null)
            crystal2.SetActive(true);
        if (type == 3 && crystal3 != null)
            crystal3.SetActive(true);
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
    private void RPC_Phase1Clear()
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
            if (phase1WipeoutCoroutine != null)
                StopCoroutine(phase1WipeoutCoroutine);
            phase1WipeoutCoroutine = StartCoroutine(WipeoutSequenceRoutine());
        }
    }

    private IEnumerator WipeoutSequenceRoutine()
    {
        photonView.RPC(nameof(RPC_TogglePhase1SafeZone), RpcTarget.All, true);
        yield return new WaitForSeconds(wipeDelay);
        photonView.RPC(nameof(RPC_ExecutePhase1Wipeout), RpcTarget.All);
        yield return new WaitForSeconds(1.0f);
        photonView.RPC(nameof(RPC_ClearWipeEffect), RpcTarget.All);
        if (deadPlayerViewIDs.Count < PhotonNetwork.CurrentRoom.PlayerCount)
        {
            Debug.Log($"✨ [성공] 모두가 살아남았습니다! {phase2TransitionDelay}초 뒤 2페이즈로 진입합니다.");
            yield return new WaitForSeconds(phase2TransitionDelay);
            photonView.RPC(nameof(RPC_StartPhase2), RpcTarget.All);
        }
    }

    [PunRPC]
    private void RPC_TogglePhase1SafeZone(bool isActive)
    {
        if (phase1SafeZone != null)
        {
            phase1SafeZone.SetActive(isActive);
            if (isActive)
            {
                SpriteRenderer sr = phase1SafeZone.GetComponent<SpriteRenderer>();
                if (sr != null && sr.color.a <= 0.1f)
                {
                    Color newColor = sr.color;
                    newColor.a = 0.5f;
                    sr.color = newColor;
                }

                Debug.Log($"🛡️ [1페이즈] 안전구역 '{phase1SafeZone.name}' 활성화됨!");
            }
        }
    }

    [PunRPC]
    private void RPC_ExecutePhase1Wipeout()
    {
        Debug.Log("💥 [전멸기 발동] 콰광!!");
        if (patternManager != null)
        {
            patternManager.TriggerIdle();
        }

        SpawnWipeEffectLocal();
        BossSafeZone safeZoneScript = phase1SafeZone != null ? phase1SafeZone.GetComponent<BossSafeZone>() : null;
        int safePlayerCount = safeZoneScript != null ? safeZoneScript.safePlayers.Count : 0;
        int requiredPlayers = PhotonNetwork.CurrentRoom.PlayerCount;
        PlayerController myPlayer = GetMyPlayer();
        if (myPlayer != null && !myPlayer.isDead)
        {
            bool isSafe = false;
            if (safeZoneScript != null && safePlayerCount >= requiredPlayers)
            {
                if (safeZoneScript.safePlayers.Contains(myPlayer))
                {
                    isSafe = true;
                }
            }

            if (!isSafe)
            {
                myPlayer.TakeDamage(9999);
            }
        }

        if (phase1SafeZone != null)
            phase1SafeZone.SetActive(false);
    }

    // ==========================================
    // ⭐ 최후의 발악 (3페이즈) 로직
    // ==========================================
    public void StartFinalPhase()
    {
        if (!PhotonNetwork.IsMasterClient)
            return;
        photonView.RPC(nameof(RPC_StartFinalPhase), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_StartFinalPhase()
    {
        Debug.Log("🚨 [최후의 발악] 촉수가 모두 파괴되었습니다! 보스가 최후의 힘을 모읍니다!");
        if (patternManager != null)
        {
            patternManager.StopAllPatternsForWipeout();
            patternManager.SetInstantKillFace(true);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            if (finalWipeoutCoroutine != null)
                StopCoroutine(finalWipeoutCoroutine);
            finalWipeoutCoroutine = StartCoroutine(FinalWipeoutSequenceRoutine());
        }
    }

    private IEnumerator FinalWipeoutSequenceRoutine()
    {
        for (int i = 0; i < finalSafeZones.Length; i++)
        {
            Debug.Log($"🔥 [최후의 발악] {i + 1}번째 전멸기 준비!");
            photonView.RPC(nameof(RPC_ToggleFinalSafeZone), RpcTarget.All, i, true);
            yield return new WaitForSeconds(finalWipeDelay);
            photonView.RPC(nameof(RPC_ExecuteFinalWipeout), RpcTarget.All, i);
            yield return new WaitForSeconds(1.0f);
            photonView.RPC(nameof(RPC_ClearWipeEffect), RpcTarget.All);
            if (deadPlayerViewIDs.Count >= PhotonNetwork.CurrentRoom.PlayerCount)
            {
                yield break;
            }

            if (i < finalSafeZones.Length - 1)
            {
                yield return new WaitForSeconds(delayBetweenFinalWipes);
            }
        }

        Debug.Log("🎉 [기믹 파훼 성공] 4연속 즉사기를 모두 견뎌냈습니다! 보스 토벌 완료!");
        // ⭐ [핵심 추가] 게임 클리어 스위치 온! 이제 남은 잔여 공격에 유저가 죽어도 방이 리셋되지 않습니다.
        isGameCleared = true;
        if (patternManager != null)
        {
            patternManager.photonView.RPC("RPC_BossDefeated", RpcTarget.All);
        }
    }

    [PunRPC]
    private void RPC_ToggleFinalSafeZone(int index, bool isActive)
    {
        if (index >= 0 && index < finalSafeZones.Length && finalSafeZones[index] != null)
        {
            finalSafeZones[index].SetActive(isActive);
            if (isActive)
            {
                SpriteRenderer sr = finalSafeZones[index].GetComponent<SpriteRenderer>();
                if (sr != null && sr.color.a <= 0.1f)
                {
                    Color newColor = sr.color;
                    newColor.a = 0.5f;
                    sr.color = newColor;
                }

                Debug.Log($"🔥 [3페이즈] {index + 1}번째 안전구역 '{finalSafeZones[index].name}' 활성화됨!");
                if (patternManager != null)
                {
                    patternManager.TriggerWipeoutPrep();
                }
            }
        }
    }

    [PunRPC]
    private void RPC_ExecuteFinalWipeout(int index)
    {
        Debug.Log($"💥 [연속 전멸기 발동] {index + 1}타 쾅!!");
        if (patternManager != null)
        {
            patternManager.TriggerFinalPhaseAnimation();
        }

        // 3페이즈 발악 패턴에서는 기존 이펙트 프리팹을 생성하지 않도록 삭제(주석 처리)했습니다!
        // SpawnWipeEffectLocal();
        GameObject activeZone = null;
        if (index >= 0 && index < finalSafeZones.Length)
            activeZone = finalSafeZones[index];
        BossSafeZone safeZoneScript = activeZone != null ? activeZone.GetComponent<BossSafeZone>() : null;
        int safePlayerCount = safeZoneScript != null ? safeZoneScript.safePlayers.Count : 0;
        int requiredPlayers = PhotonNetwork.CurrentRoom.PlayerCount;
        PlayerController myPlayer = GetMyPlayer();
        if (myPlayer != null && !myPlayer.isDead)
        {
            bool isSafe = false;
            if (safeZoneScript != null && safePlayerCount >= requiredPlayers)
            {
                if (safeZoneScript.safePlayers.Contains(myPlayer))
                    isSafe = true;
            }

            if (!isSafe)
            {
                myPlayer.TakeDamage(9999);
            }
        }

        if (activeZone != null)
            activeZone.SetActive(false);
    }

    // ==========================================
    private void SpawnWipeEffectLocal()
    {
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
    }

    [PunRPC]
    private void RPC_ClearWipeEffect()
    {
        if (activeWipeEffect != null)
        {
            Destroy(activeWipeEffect);
            activeWipeEffect = null;
        }
    }

    [PunRPC]
    public void RPC_ReportPlayerDeath(int viewID)
    {
        // ⭐ [핵심 추가] 이미 보스를 잡고 연출이 진행 중이라면, 사망 처리를 무시합니다! (억울한 전멸 방지)
        if (isGameCleared)
            return;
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
                photonView.RPC(nameof(RPC_ResetBossRoom), RpcTarget.All);
            }
        }
    }

    public void FailBossFight()
    {
        if (!PhotonNetwork.IsMasterClient)
            return;
        photonView.RPC(nameof(RPC_ResetBossRoom), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_ResetBossRoom()
    {
        Debug.Log("🔄 [전투 실패] 플레이어가 전멸했습니다! 보스와 맵을 대기 상태로 초기화합니다.");
        isGameCleared = false; // ⭐ 리셋 시 클리어 상태도 초기화해줍니다.
        if (phase1WipeoutCoroutine != null)
            StopCoroutine(phase1WipeoutCoroutine);
        if (finalWipeoutCoroutine != null)
            StopCoroutine(finalWipeoutCoroutine);
        deadPlayerViewIDs.Clear();
        if (patternManager != null)
        {
            patternManager.FullResetBossRoom();
            patternManager.SetInstantKillFace(false);
            patternManager.TriggerIdle();
        }

        ResetAllCrystals();
        RPC_ClearWipeEffect();
        if (phase1SafeZone != null)
            phase1SafeZone.SetActive(false);
        if (finalSafeZones != null)
        {
            foreach (var zone in finalSafeZones)
            {
                if (zone != null)
                    zone.SetActive(false);
            }
        }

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
    private void RPC_StartPhase2()
    {
        Debug.Log("🔥 [2페이즈 시작] 보스의 형태가 변합니다!");
        if (patternManager != null)
            patternManager.StartPhase2();
    }

    private PlayerController GetMyPlayer()
    {
        foreach (var pc in FindObjectsOfType<PlayerController>())
        {
            if (pc.photonView.IsMine)
                return pc;
        }

        return null;
    }
}
