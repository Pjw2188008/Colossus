using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class BossBehavior
{
    public void TakeDamage(int damage)
    {
        if (currentState == BossState.Dead || currentState == BossState.Hidden || currentState == BossState.Asleep)
            return;
        if (TargetHealthUI.Instance != null)
            TargetHealthUI.Instance.SetTarget(gameObject, "보스 몬스터", currentHp, maxHp);
        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncTakeDamage), RpcTarget.All, damage);
        else
            SyncTakeDamage(damage);
    }

    [PunRPC]
    private void SyncTakeDamage(int damage)
    {
        if (currentState == BossState.Dead || currentState == BossState.Hidden || currentState == BossState.Asleep)
            return;
        if (gameObject.activeInHierarchy)
        {
            if (hitFlashCoroutine != null)
                StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        int phase1Threshold = Mathf.RoundToInt(maxHp * 0.7f);
        int phase2Threshold = Mathf.RoundToInt(maxHp * 0.3f);
        int predictedHp = currentHp - damage;
        if (!hasSpawnedMonsters && predictedHp <= phase1Threshold)
        {
            currentHp = phase1Threshold;
            hasSpawnedMonsters = true;
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC(nameof(SyncHideAndSpawn), RpcTarget.All, false);
            }

            return;
        }

        if (hasSpawnedMonsters && !hasSpawnedMonsters30 && predictedHp <= phase2Threshold)
        {
            currentHp = phase2Threshold;
            hasSpawnedMonsters30 = true;
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC(nameof(SyncHideAndSpawn), RpcTarget.All, true);
            }

            return;
        }

        currentHp = predictedHp;
        if (currentHp <= 0)
        {
            Die();
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null)
                    sr.color = Color.red;
            }
        }

        yield return new WaitForSeconds(0.2f);
        if (bossSpriteRenderers != null && currentState != BossState.Dead)
        {
            Color restoreColor = isBound ? new Color(0.5f, 0f, 0.8f) : originalColor;
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null)
                    sr.color = restoreColor;
            }
        }

        hitFlashCoroutine = null;
    }

    [PunRPC]
    private void SyncHideAndSpawn(bool isPhase3)
    {
        ChangeState(BossState.Hidden);
        if (actualChairRenderer != null && phase2ChairSprite != null)
        {
            actualChairRenderer.sprite = phase2ChairSprite;
        }

        SpriteRenderer[] srs = GetComponentsInChildren<SpriteRenderer>();
        foreach (var sr in srs)
            sr.enabled = false;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(ThrowBarrelsAndWaitRoutine(isPhase3));
        }
    }

    private IEnumerator ThrowBarrelsAndWaitRoutine(bool isPhase3)
    {
        if (isPhase3)
        {
            bool spawnedAtLeastOne = false;
            if (towerSpawnPoints != null && towerSpawnPoints.Length > 0)
            {
                foreach (Transform spawnPoint in towerSpawnPoints)
                {
                    if (spawnPoint != null)
                    {
                        PhotonNetwork.Instantiate(towerPrefabName, spawnPoint.position, Quaternion.identity);
                        spawnedAtLeastOne = true;
                    }
                }
            }

            if (!spawnedAtLeastOne)
            {
                Vector3 leftPos = transform.position + new Vector3(-8f, 0f, 0f);
                Vector3 rightPos = transform.position + new Vector3(8f, 0f, 0f);
                PhotonNetwork.Instantiate(towerPrefabName, leftPos, Quaternion.identity);
                PhotonNetwork.Instantiate(towerPrefabName, rightPos, Quaternion.identity);
            }
        }

        spawnedMonstersList.Clear();
        expectedMonsterCount = 0;
        if (monsterSpawnPoints != null && monsterSpawnPoints.Length > 0)
        {
            expectedMonsterCount = monsterSpawnPoints.Length;
            for (int i = 0; i < monsterSpawnPoints.Length; i++)
            {
                Transform targetPoint = monsterSpawnPoints[i];
                if (targetPoint != null)
                {
                    Vector3 spawnOrigin = transform.position;
                    spawnOrigin.y += 1f;
                    if (barrelSpawnOrigins != null && i < barrelSpawnOrigins.Length && barrelSpawnOrigins[i] != null)
                        spawnOrigin = barrelSpawnOrigins[i].position;
                    GameObject barrelObj = PhotonNetwork.Instantiate(barrelPrefabName, spawnOrigin, Quaternion.identity);
                    BarrelProjectile barrelScript = barrelObj.GetComponent<BarrelProjectile>();
                    if (barrelScript != null)
                        barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, targetPoint.position);
                }
            }
        }
        else
        {
            expectedMonsterCount = 3;
            float direction = isMovingRight ? 1f : -1f;
            Vector3 defaultOrigin = transform.position;
            defaultOrigin.y += 1f;
            for (int i = 1; i <= 3; i++)
            {
                Vector3 점Pos = transform.position + new Vector3(direction * (spawnDistance * i), 0f, 0f);
                GameObject barrelObj = PhotonNetwork.Instantiate(barrelPrefabName, defaultOrigin, Quaternion.identity);
                BarrelProjectile barrelScript = barrelObj.GetComponent<BarrelProjectile>();
                if (barrelScript != null)
                    barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, 점Pos);
            }
        }

        float emergencyTimer = 0f;
        while (spawnedMonstersList.Count < expectedMonsterCount)
        {
            emergencyTimer += 0.1f;
            if (emergencyTimer > 5.0f)
                break;
            yield return new WaitForSeconds(0.1f);
        }

        while (true)
        {
            int aliveCount = 0;
            foreach (var mob in spawnedMonstersList)
            {
                if (mob != null)
                    aliveCount++;
            }

            if (aliveCount == 0)
                break;
            yield return new WaitForSeconds(0.5f);
        }

        photonView.RPC(nameof(SyncReappear), RpcTarget.All);
    }

    public void AddSpawnedMonster(GameObject mob)
    {
        if (mob != null)
            spawnedMonstersList.Add(mob);
    }

    [PunRPC]
    private void SyncReappear()
    {
        if (actualChairRenderer != null && originalChairSprite != null)
        {
            actualChairRenderer.sprite = originalChairSprite;
        }

        SpriteRenderer[] srs = GetComponentsInChildren<SpriteRenderer>();
        foreach (var sr in srs)
            sr.enabled = true;
        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null)
                    sr.color = originalColor;
            }
        }

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.simulated = true;
        magicCircleTimer = 0f;
        sphereDropTimer = 0f;
        ChangeState(BossState.Idle);
    }

    private void Die()
    {
        currentState = BossState.Dead;
        Collider2D bossCollider = GetComponent<Collider2D>();
        if (bossCollider != null)
            bossCollider.enabled = false;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        StopAllCoroutines();
        if (entrancePortal != null)
        {
            entrancePortal.SetActive(false);
        }
        else
        {
            BossPortal[] portals = FindObjectsOfType<BossPortal>();
            foreach (BossPortal portal in portals)
            {
                if (portal != null)
                    portal.gameObject.SetActive(false);
            }
        }

        StartCoroutine(DeathAnimationRoutine());
    }

    private IEnumerator DeathAnimationRoutine()
    {
        if (animator != null)
            animator.enabled = false;
        SpriteRenderer mainSr = null;
        if (bossSpriteRenderers != null && bossSpriteRenderers.Length > 0)
            mainSr = bossSpriteRenderers[0];
        else
            mainSr = GetComponent<SpriteRenderer>();
        if (mainSr != null && deathSprites != null && deathSprites.Length > 0)
        {
            for (int i = 0; i < deathSprites.Length; i++)
            {
                if (deathSprites[i] != null)
                {
                    mainSr.sprite = deathSprites[i];
                }

                if (i < deathSprites.Length - 1)
                {
                    yield return new WaitForSeconds(deathFrameDelay);
                }
                else
                {
                    yield return new WaitForSeconds(lastFrameHoldTime);
                }
            }
        }
        else
        {
            yield return new WaitForSeconds(1f);
        }

        if (PhotonNetwork.IsConnected && PhotonNetwork.IsMasterClient)
        {
            if (!string.IsNullOrEmpty(spawnOnDeathPrefabName))
            {
                PhotonNetwork.Instantiate(spawnOnDeathPrefabName, transform.position + spawnOnDeathOffset, Quaternion.identity);
            }

            PhotonNetwork.Destroy(gameObject);
        }
        else if (!PhotonNetwork.IsConnected)
        {
            if (!string.IsNullOrEmpty(spawnOnDeathPrefabName))
            {
                GameObject spawnPrefab = Resources.Load<GameObject>(spawnOnDeathPrefabName);
                if (spawnPrefab != null)
                    Instantiate(spawnPrefab, transform.position + spawnOnDeathOffset, Quaternion.identity);
            }

            Destroy(gameObject);
        }
    }

    public void ApplyBind(float duration, Vector3 exactPos)
    {
        StartCoroutine(BindRoutine(duration));
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;
        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null)
                    sr.color = new Color(0.5f, 0f, 0.8f);
            }
        }

        yield return new WaitForSeconds(duration);
        isBound = false;
        if (bossSpriteRenderers != null && currentState != BossState.Dead && currentState != BossState.Hidden && currentState != BossState.Asleep)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null)
                    sr.color = originalColor;
            }
        }
    }
}
