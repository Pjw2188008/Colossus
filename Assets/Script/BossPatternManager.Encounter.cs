using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class BossPatternManager
{
    // ==========================================
    // ⭐ [핵심 추가] 게임 클리어 시 보상 소환 및 포탈 비활성화
    // ==========================================
    [PunRPC]
    public void RPC_BossDefeated()
    {
        Debug.Log("🎉 [게임 클리어] 보스의 모든 패턴을 파훼하고 완벽하게 토벌했습니다!!");
        SetInstantKillFace(false);
        if (tentaclePatternCoroutine != null)
            StopCoroutine(tentaclePatternCoroutine);
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalPhase");
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            bossBodyAnimator.ResetTrigger("doIdle");
            // 'BossDie4' 애니메이션을 실행할 트리거 발동
            bossBodyAnimator.SetTrigger("doDie");
        }

        if (bossFaceRenderer != null && faceDefeated != null)
        {
            bossFaceRenderer.sprite = faceDefeated;
        }

        // ⭐ 포탈 비활성화 로직
        if (entrancePortal != null)
        {
            entrancePortal.SetActive(false);
        }
        else
        {
            // 인스펙터 연결을 깜빡했어도 알아서 찾아 꺼줍니다!
            BossPortal[] portals = FindObjectsOfType<BossPortal>();
            foreach (BossPortal portal in portals)
            {
                if (portal != null)
                    portal.gameObject.SetActive(false);
            }
        }

        // ⭐ 오직 마스터 클라이언트만 딜레이 후 지정 위치에 프리팹을 소환합니다!
        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(SpawnRewardRoutine());
        }
    }

    private IEnumerator SpawnRewardRoutine()
    {
        // 'BossDie4' 애니메이션이 연출될 시간만큼 기다려줍니다.
        yield return new WaitForSeconds(rewardSpawnDelay);
        // 지정된 위치와 이름이 있는지 안전하게 체크 후 소환!
        if (!string.IsNullOrEmpty(rewardPrefabName) && rewardSpawnPoint != null)
        {
            PhotonNetwork.Instantiate(rewardPrefabName, rewardSpawnPoint.position, Quaternion.identity);
            Debug.Log($"🎁 {rewardPrefabName} 오브젝트가 지정된 위치에 소환되었습니다!");
        }
        else
        {
            Debug.LogWarning("⚠️ 소환할 프리팹 이름(Reward Prefab Name)이나 지정 위치(Reward Spawn Point)가 비어있습니다. 인스펙터를 확인해주세요.");
        }
    }

    public void StopAllPatternsForWipeout()
    {
        isWipeoutPreparing = true;
        StopRockPattern();
        StopLaserPattern();
        StopArmSlamPattern();
        StopSweepPattern();
        if (activeArm != null)
            activeArm.SetActive(false);
        if (activeSweep != null)
            activeSweep.SetActive(false);
        if (p2DualSlamCoroutine != null)
        {
            StopCoroutine(p2DualSlamCoroutine);
            p2DualSlamCoroutine = null;
        }

        if (tentaclePatternCoroutine != null)
        {
            StopCoroutine(tentaclePatternCoroutine);
            tentaclePatternCoroutine = null;
        }

        string[] warningNames =
        {
            "TentacleWarningLine",
            "P2ArmSlamWarning",
            "SweepPerfectWarning",
            "ArmSlamPerfectWarning"
        };
        foreach (string wName in warningNames)
        {
            GameObject w;
            while ((w = GameObject.Find(wName)) != null)
            {
                w.name = "DestroyedWarning";
                Destroy(w);
            }
        }
    }

    public void FullResetBossRoom()
    {
        StopAllPatternsForWipeout();
        if (p2LeftArm != null)
        {
            p2LeftArm.SetActive(false);
            BossArmController script = p2LeftArm.GetComponent<BossArmController>();
            if (script != null)
                script.currentHealth = script.maxHealth;
        }

        if (p2RightArm != null)
        {
            p2RightArm.SetActive(false);
            BossArmController script = p2RightArm.GetComponent<BossArmController>();
            if (script != null)
                script.currentHealth = script.maxHealth;
        }

        hasPhase2Started = false;
        isTentaclePhase = false;
        tentaclesKilled = 0;
        isLeftArmGrounded = false;
        isRightArmGrounded = false;
        leftArmBindEndTime = 0;
        rightArmBindEndTime = 0;
        if (bossFaceRenderer != null && facePhase1 != null)
        {
            bossFaceRenderer.sprite = facePhase1;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            foreach (var t in activeTentacles)
            {
                if (t != null && t.GetComponent<PhotonView>().IsMine)
                    PhotonNetwork.Destroy(t);
            }

            activeTentacles.Clear();
            BossArmController[] allArms = FindObjectsOfType<BossArmController>();
            foreach (var arm in allArms)
            {
                if (arm.gameObject != p2LeftArm && arm.gameObject != p2RightArm)
                {
                    PhotonView pv = arm.GetComponent<PhotonView>();
                    if (pv != null && pv.IsMine)
                        PhotonNetwork.Destroy(arm.gameObject);
                }
            }
        }
    }

    public void TriggerWipeoutPrep()
    {
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalPhase");
            bossBodyAnimator.ResetTrigger("doIdle");
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            if (tentaclesKilled >= requiredTentacleKills)
            {
                bossBodyAnimator.SetTrigger("doFinalIdle");
            }
            else
            {
                bossBodyAnimator.SetTrigger("doWipeoutPrep");
            }
        }
    }

    public void TriggerFinalPhaseAnimation()
    {
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            bossBodyAnimator.ResetTrigger("doIdle");
            bossBodyAnimator.SetTrigger("doFinalPhase");
        }
    }

    public void TriggerIdle()
    {
        isWipeoutPreparing = false;
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doFinalPhase");
            bossBodyAnimator.ResetTrigger("doFinalIdle");
            bossBodyAnimator.ResetTrigger("doWipeoutPrep");
            bossBodyAnimator.ResetTrigger("doIdle");
            if (tentaclesKilled >= requiredTentacleKills)
            {
                bossBodyAnimator.SetTrigger("doFinalIdle");
            }
            else
            {
                bossBodyAnimator.SetTrigger("doIdle");
            }
        }
    }
}
