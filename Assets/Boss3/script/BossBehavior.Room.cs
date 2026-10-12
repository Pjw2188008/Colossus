using UnityEngine;
using Photon.Pun;

public partial class BossBehavior
{
    private bool IsPosInDeathZone(Vector3 pos)
    {
        if (roomCenter == null)
            return true;
        float halfWidth = (roomSize.x / 2f) + 10f;
        float halfHeight = (roomSize.y / 2f) + 10f;
        if (pos.x < roomCenter.position.x - halfWidth || pos.x > roomCenter.position.x + halfWidth)
            return false;
        if (pos.y < roomCenter.position.y - halfHeight || pos.y > roomCenter.position.y + halfHeight)
            return false;
        return true;
    }

    private Vector3 GetCheckpointPosition()
    {
        Vector3 pos = startPos;
        GameObject cpObj = GameObject.Find(targetCheckpointName);
        if (cpObj == null)
        {
            BossCheckpoint[] allCheckpoints = Resources.FindObjectsOfTypeAll<BossCheckpoint>();
            foreach (BossCheckpoint cp in allCheckpoints)
            {
                if (cp.gameObject.name == targetCheckpointName && cp.gameObject.scene.isLoaded)
                {
                    cpObj = cp.gameObject;
                    break;
                }
            }
        }

        if (cpObj != null)
        {
            BossCheckpoint cpScript = cpObj.GetComponent<BossCheckpoint>();
            pos = (cpScript != null && cpScript.spawnPoint != null) ? cpScript.spawnPoint.position : cpObj.transform.position;
        }
        else
        {
            BossPortal portal = FindObjectOfType<BossPortal>();
            if (portal != null && portal.bossRespawnPointObject != null)
            {
                pos = portal.bossRespawnPointObject.transform.position;
            }
        }

        return pos;
    }

    public void WakeUpBoss()
    {
        if (photonView != null)
            photonView.RPC(nameof(SyncWakeUpBoss), RpcTarget.All);
        else
            SyncWakeUpBoss();
    }

    [PunRPC]
    private void SyncWakeUpBoss()
    {
        if (currentState != BossState.Asleep)
            return;
        Debug.Log("👹 [보스전 시작] 보스가 잠에서 깨어났습니다!");
        isAsleep = false;
        MakeBossInvisible(false);
        ChangeState(BossState.Idle);
    }

    private void MakeBossInvisible(bool isInvisible)
    {
        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null)
                    sr.enabled = !isInvisible;
            }
        }

        Collider2D bossCollider = GetComponent<Collider2D>();
        if (bossCollider != null)
            bossCollider.enabled = !isInvisible;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = !isInvisible;
            if (isInvisible)
                rb.velocity = Vector2.zero;
        }
    }

    private void SafeDestroy(GameObject obj)
    {
        if (obj == null)
            return;
        PhotonView pv = obj.GetComponent<PhotonView>();
        if (pv != null && pv.InstantiationId > 0 && pv.IsMine)
        {
            PhotonNetwork.Destroy(obj);
        }
        else
        {
            Destroy(obj);
        }
    }

    [PunRPC]
    private void SyncResetBossRoom(Vector3 checkpointPos)
    {
        Debug.Log("🔄 [보스방 리셋] 플레이어 사망! 즉시 보스방 초기화 및 전원 부활을 진행합니다.");
        StopAllCoroutines();
        hitFlashCoroutine = null;
        if (animator != null)
            animator.enabled = true;
        currentHp = maxHp;
        hasSpawnedMonsters = false;
        hasSpawnedMonsters30 = false;
        isBound = false;
        attackTimer = 0f;
        basicAttackTimer = 0f;
        magicCircleTimer = 0f;
        sphereDropTimer = 0f;
        stuckTimer = 0f;
        transform.position = startPos;
        isMovingRight = true;
        transform.rotation = Quaternion.Euler(0, 0, 0);
        if (actualChairRenderer != null && originalChairSprite != null)
        {
            actualChairRenderer.sprite = originalChairSprite;
        }

        if (entrancePortal != null)
        {
            entrancePortal.SetActive(true);
        }
        else
        {
            BossPortal[] portals = FindObjectsOfType<BossPortal>(true);
            foreach (BossPortal portal in portals)
            {
                if (portal != null)
                    portal.gameObject.SetActive(true);
            }
        }

        foreach (GameObject fx in activeLocalEffects)
        {
            if (fx != null)
                Destroy(fx);
        }

        activeLocalEffects.Clear();
        SpikePillar[] localSpears = FindObjectsOfType<SpikePillar>();
        foreach (var s in localSpears)
        {
            if (s != null)
                Destroy(s.gameObject);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            try
            {
                foreach (var mob in spawnedMonstersList)
                {
                    SafeDestroy(mob);
                }

                spawnedMonstersList.Clear();
                BossTower[] towers = FindObjectsOfType<BossTower>();
                foreach (var t in towers)
                {
                    if (t != null)
                        SafeDestroy(t.gameObject);
                }

                BarrelProjectile[] barrels = FindObjectsOfType<BarrelProjectile>();
                foreach (var b in barrels)
                {
                    if (b != null)
                        SafeDestroy(b.gameObject);
                }

                BossFireball[] fireballs = FindObjectsOfType<BossFireball>();
                foreach (var f in fireballs)
                {
                    if (f != null)
                        SafeDestroy(f.gameObject);
                }

                MagicArrow[] arrows = FindObjectsOfType<MagicArrow>();
                foreach (var a in arrows)
                {
                    if (a != null)
                        SafeDestroy(a.gameObject);
                }

                FallingSphere[] spheres = FindObjectsOfType<FallingSphere>();
                foreach (var s in spheres)
                {
                    if (s != null)
                        SafeDestroy(s.gameObject);
                }

                TowerBall[] towerBalls = FindObjectsOfType<TowerBall>();
                foreach (var tb in towerBalls)
                {
                    if (tb != null)
                        SafeDestroy(tb.gameObject);
                }

                MonoBehaviourPun[] allPuns = FindObjectsOfType<MonoBehaviourPun>();
                foreach (var p in allPuns)
                {
                    if (p != null && p.gameObject != null)
                    {
                        if (p.gameObject.name.Contains("FireZone") || p.gameObject.name.Contains("BombExplosion") || p.gameObject.name.Contains(monsterPrefabName) || p.gameObject.name.Contains("MagicCircle"))
                        {
                            SafeDestroy(p.gameObject);
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"🚨 [보스방 리셋] 찌꺼기 삭제 중 에러 발생 (무시됨): {e.Message}");
            }
        }

        isAsleep = true;
        ChangeState(BossState.Asleep);
        MakeBossInvisible(true);
        BossStarterBox starterBox = FindObjectOfType<BossStarterBox>();
        if (starterBox != null)
        {
            starterBox.photonView.RPC("SyncResetBox", RpcTarget.All);
        }

        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController pc in allPlayers)
        {
            if (pc != null && pc.photonView.IsMine)
            {
                pc.SetCheckpoint(checkpointPos);
                pc.ReviveAndTeleport();
            }
        }
    }

    private bool IsPosInRoom(Vector3 pos)
    {
        if (roomCenter == null)
            return true;
        float halfWidth = roomSize.x / 2f;
        float halfHeight = roomSize.y / 2f;
        if (pos.x < roomCenter.position.x - halfWidth || pos.x > roomCenter.position.x + halfWidth)
            return false;
        if (pos.y < roomCenter.position.y - halfHeight || pos.y > roomCenter.position.y + halfHeight)
            return false;
        return true;
    }

    private Transform GetTargetPlayerInRoom()
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        Transform closestPlayer = null;
        float minDistance = Mathf.Infinity;
        foreach (PlayerController pc in allPlayers)
        {
            if (pc != null && !pc.isDead)
            {
                if (!IsPosInRoom(pc.transform.position))
                    continue;
                float dist = Vector2.Distance(transform.position, pc.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = pc.transform;
                }
            }
        }

        return closestPlayer;
    }
}
