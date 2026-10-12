using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public partial class Boss2Controller
{
    // ==========================================
    // ⭐ 2페이즈 1번 기믹 (추적 검 & 장판 위치 공유 시스템)
    // ==========================================
    private IEnumerator Phase2SwordMasterRoutine()
    {
        float dir = isFacingLeft ? phase2SwordSpawnOffset.x : -phase2SwordSpawnOffset.x;
        Vector3 startPos = transform.position + new Vector3(dir, phase2SwordSpawnOffset.y, 0f);
        photonView.RPC(nameof(RPC_SpawnPhase2Sword), RpcTarget.All, startPos);
        photonView.RPC(nameof(RPC_SetSwordTracking), RpcTarget.All, true);
        float trackingDuration = phase2SwordFollowCount * phase2SwordFollowInterval;
        yield return new WaitForSeconds(trackingDuration);
        if (targetPlayer == null)
            FindTargetInMyRoom();
        Vector3 tPos = targetPlayer != null ? targetPlayer.position : transform.position;
        Vector3 groundDropPos = tPos;
        RaycastHit2D hit = Physics2D.Raycast(tPos, Vector2.down, 50f, groundLayer);
        if (hit.collider != null)
        {
            groundDropPos = new Vector3(hit.point.x, hit.point.y + phase2DotAreaYOffset, 0f);
        }
        else if (roomMinY != null)
        {
            groundDropPos.y = roomMinY.position.y + phase2DotAreaYOffset;
        }

        photonView.RPC(nameof(RPC_SetSwordTracking), RpcTarget.All, false);
        photonView.RPC(nameof(RPC_SetSwordTarget), RpcTarget.All, groundDropPos);
        yield return new WaitForSeconds(0.2f);
        bool isOverlapping = false;
        foreach (GameObject dot in activeDotAreas)
        {
            if (dot != null && Vector2.Distance(dot.transform.position, groundDropPos) <= dotAreaOverlapRadius)
            {
                isOverlapping = true;
                break;
            }
        }

        Vector3 offsetFromCenter = groundDropPos - GetRoomCenter();
        int newDotId = Random.Range(100000, 9999999);
        photonView.RPC(nameof(RPC_CreateSharedDotArea), RpcTarget.All, offsetFromCenter, isOverlapping, newDotId);
    }

    [PunRPC]
    private void RPC_SetSwordTracking(bool isTracking)
    {
        isPhase2SwordTracking = isTracking;
    }

    [PunRPC]
    private void RPC_SetSwordTarget(Vector3 pos)
    {
        swordTargetPos = pos;
    }

    [PunRPC]
    private void RPC_SpawnPhase2Sword(Vector3 pos)
    {
        if (phase2SwordPrefab != null)
        {
            if (activePhase2Sword != null)
                Destroy(activePhase2Sword);
            swordTargetPos = pos;
            currentSwordVelocity = Vector3.zero;
            netSwordPos = pos;
            netSwordRot = Quaternion.identity;
            netSwordFlipX = false;
            activePhase2Sword = Instantiate(phase2SwordPrefab, pos, Quaternion.identity);
        }
    }

    public void SpawnPhantomDotArea(Vector3 offset, int dotId, bool isOverlapping)
    {
        Vector3 phantomPos = GetRoomCenter() + offset + new Vector3(phantomDotAreaOffset.x, phantomDotAreaOffset.y, 0f);
        GameObject prefabToUse = phantomDotAreaPrefab != null ? phantomDotAreaPrefab : phase2DotAreaPrefab;
        if (prefabToUse != null)
        {
            GameObject phantom = Instantiate(prefabToUse, phantomPos, Quaternion.identity);
            phantom.name = isOverlapping ? "OverlappedPhantom_" + dotId : "PhantomDot_" + dotId;
            if (phantomDotAreaPrefab == null)
            {
                Collider2D col = phantom.GetComponent<Collider2D>();
                if (col != null)
                    col.enabled = false;
                MonoBehaviour dotScript = (MonoBehaviour)phantom.GetComponent("BossDotArea");
                if (dotScript != null)
                    dotScript.enabled = false;
                SpriteRenderer sr = phantom.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    Color c = sr.color;
                    c.a = 0.4f;
                    sr.color = c;
                }
            }

            activeDotAreas.Add(phantom);
        }
    }

    [PunRPC]
    private void RPC_CreateSharedDotArea(Vector3 offset, bool isOverlapping, int dotId)
    {
        if (activePhase2Sword != null)
            Destroy(activePhase2Sword);
        Vector3 realPos = GetRoomCenter() + offset;
        if (phase2DotAreaPrefab != null)
        {
            GameObject dot = Instantiate(phase2DotAreaPrefab, realPos, Quaternion.identity);
            dot.name = isOverlapping ? "OverlappedDot_" + dotId : "RealDot_" + dotId;
            activeDotAreas.Add(dot);
        }

        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller otherBoss in allBosses)
        {
            if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isDead)
            {
                otherBoss.SpawnPhantomDotArea(offset, dotId, isOverlapping);
            }
        }

        if (!isOverlapping)
        {
            myDotAreaCount++;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            int globalDotCount = 0;
            foreach (Boss2Controller boss in allBosses)
            {
                if (boss.gameObject.activeInHierarchy && !boss.isDead)
                {
                    globalDotCount += boss.myDotAreaCount;
                }
            }

            if (globalDotCount >= phase2MaxDotAreas)
            {
                foreach (Boss2Controller boss in allBosses)
                {
                    if (boss.gameObject.activeInHierarchy && !boss.isDead && !boss.isGroggy)
                    {
                        boss.photonView.RPC("RPC_FailPhase2AreaLimit", RpcTarget.All);
                    }
                }
            }
        }
    }

    public void ClearDotAreaBySkill(Vector3 hitCenter, float hitRadius)
    {
        List<int> idsToRemove = new List<int>();
        foreach (GameObject dot in activeDotAreas)
        {
            if (dot != null && Vector2.Distance(dot.transform.position, hitCenter) <= hitRadius)
            {
                string[] parts = dot.name.Split('_');
                if (parts.Length == 2 && int.TryParse(parts[1], out int dotId))
                {
                    idsToRemove.Add(dotId);
                }
            }
        }

        if (idsToRemove.Count > 0)
        {
            photonView.RPC(nameof(RPC_RequestDestroyDots), RpcTarget.MasterClient, idsToRemove.ToArray());
        }
    }

    [PunRPC]
    private void RPC_RequestDestroyDots(int[] dotIds)
    {
        if (!PhotonNetwork.IsMasterClient)
            return;
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller boss in allBosses)
        {
            if (boss != null && boss.photonView != null)
            {
                boss.photonView.RPC("RPC_DestroyDots", RpcTarget.All, dotIds);
            }
        }
    }

    [PunRPC]
    private void RPC_DestroyDots(int[] dotIds)
    {
        List<int> idsToDestroy = new List<int>(dotIds);
        for (int i = activeDotAreas.Count - 1; i >= 0; i--)
        {
            GameObject dot = activeDotAreas[i];
            if (dot != null)
            {
                string[] parts = dot.name.Split('_');
                if (parts.Length == 2 && int.TryParse(parts[1], out int id))
                {
                    if (idsToDestroy.Contains(id))
                    {
                        if (parts[0] == "RealDot")
                        {
                            myDotAreaCount = Mathf.Max(0, myDotAreaCount - 1);
                        }

                        Destroy(dot);
                        activeDotAreas.RemoveAt(i);
                    }
                }
            }
            else
            {
                activeDotAreas.RemoveAt(i);
            }
        }
    }

    private void RestoreAllPlayersHealth()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.currentHealth = pc.maxHealth;
                if (pc.photonView.IsMine && pc.isDead)
                {
                    pc.ReviveAndTeleport();
                }
            }
        }
    }

    [PunRPC]
    private void RPC_FailPhase2AreaLimit()
    {
        if (!gameObject.activeInHierarchy)
            return;
        ClearAllPatterns();
        if (gameObject.name.Contains("Room1"))
            RestoreAllPlayersHealth();
        currentHp = phase2ThresholdHp;
        StartCoroutine(Phase2ResetFromAreaLimitRoutine());
    }

    private IEnumerator Phase2ResetFromAreaLimitRoutine()
    {
        isGroggy = true;
        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetTrigger("doGimmickPrep");
        }

        yield return new WaitForSeconds(phase2ResetDelay);
        isGroggy = false;
        SetPlayerMovement(true);
        lastAttackTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;
        lastBladeTime = Time.time;
    }

    [PunRPC]
    private void RPC_ResetToPhase1()
    {
        if (!gameObject.activeInHierarchy)
            return;
        isResetting = true;
        Vector3 explosionPos = GetRoomCenter() + gimmickAttackOffset;
        if (gimmickAttackEffectPrefab != null)
        {
            GameObject effect = Instantiate(gimmickAttackEffectPrefab, explosionPos, Quaternion.identity);
            Destroy(effect, 3f);
        }

        ClearAllPatterns();
        if (gameObject.name.Contains("Room1"))
            RestoreAllPlayersHealth();
        currentHp = maxHp;
        StartCoroutine(Phase1ResetRoutine());
    }

    private IEnumerator Phase1ResetRoutine()
    {
        isGroggy = true;
        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetTrigger("doGimmickPrep");
        }

        yield return new WaitForSeconds(phase2ResetDelay);
        isGroggy = false;
        isGimmickRunning = false;
        isPhase2Started = false;
        SetPlayerMovement(true);
        lastAttackTime = Time.time;
        lastBladeTime = Time.time;
        lastWaveTime = Time.time;
        lastLaserBarrageTime = Time.time;
        lastPhase2SwordTime = Time.time;
        isResetting = false;
    }
}
