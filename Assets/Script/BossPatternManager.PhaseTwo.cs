using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public partial class BossPatternManager
{
    private IEnumerator P2DualArmSlamRoutine()
    {
        while (true)
        {
            if (!isTentaclePhase)
            {
                BossArmController leftScript = p2LeftArm != null ? p2LeftArm.GetComponent<BossArmController>() : null;
                BossArmController rightScript = p2RightArm != null ? p2RightArm.GetComponent<BossArmController>() : null;
                bool isLeftDead = leftScript == null || leftScript.currentHealth <= 0;
                bool isRightDead = rightScript == null || rightScript.currentHealth <= 0;
                if (isLeftDead && isRightDead)
                {
                    isTentaclePhase = true;
                    photonView.RPC(nameof(RPC_StartTentaclePhase), RpcTarget.All);
                    yield break;
                }
            }

            yield return new WaitForSeconds(p2SlamPatternInterval);
            bool isLeft = true;
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
            if (players.Length > 0)
            {
                int leftCount = 0;
                int rightCount = 0;
                foreach (GameObject p in players)
                {
                    if (p.transform.position.x < mapCenterX)
                        leftCount++;
                    else
                        rightCount++;
                }

                if (leftCount == players.Length)
                    isLeft = true;
                else if (rightCount == players.Length)
                    isLeft = false;
                else
                    isLeft = Random.value > 0.5f;
            }
            else
            {
                isLeft = Random.value > 0.5f;
            }

            bool isBound = PhotonNetwork.Time < (isLeft ? leftArmBindEndTime : rightArmBindEndTime);
            GameObject targetArmObj = isLeft ? p2LeftArm : p2RightArm;
            BossArmController targetArmScript = targetArmObj != null ? targetArmObj.GetComponent<BossArmController>() : null;
            bool isDead = targetArmScript != null && targetArmScript.currentHealth <= 0;
            if (isBound || isDead)
            {
                continue;
            }

            float targetX = CalculateTargetXInZone(isLeft);
            photonView.RPC(nameof(RPC_ExecuteP2DualArmSlam), RpcTarget.All, targetX, isLeft);
        }
    }

    private float CalculateTargetXInZone(bool isLeft)
    {
        if (spawnMinX == null || spawnMaxX == null)
            return 0f;
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        SpriteRenderer sr = currentArm.GetComponent<SpriteRenderer>();
        float actualWidth = (sr != null) ? sr.bounds.size.x : currentArm.transform.localScale.x;
        float halfWidth = actualWidth / 2f;
        float minBound = isLeft ? spawnMinX.position.x + halfWidth : mapCenterX + halfWidth;
        float maxBound = isLeft ? mapCenterX - halfWidth : spawnMaxX.position.x - halfWidth;
        float targetX = mapCenterX;
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        if (players.Length > 0)
        {
            List<GameObject> zonePlayers = new List<GameObject>();
            foreach (GameObject p in players)
            {
                if (isLeft && p.transform.position.x < mapCenterX)
                    zonePlayers.Add(p);
                else if (!isLeft && p.transform.position.x >= mapCenterX)
                    zonePlayers.Add(p);
            }

            if (zonePlayers.Count > 0)
            {
                GameObject targetPlayer = zonePlayers[Random.Range(0, zonePlayers.Count)];
                targetX = targetPlayer.transform.position.x;
            }
            else
            {
                GameObject targetPlayer = players[Random.Range(0, players.Length)];
                targetX = targetPlayer.transform.position.x;
            }
        }
        else
        {
            targetX = Random.Range(minBound, maxBound);
        }

        return Mathf.Clamp(targetX, minBound, maxBound);
    }

    [PunRPC]
    private void RPC_ExecuteP2DualArmSlam(float targetX, bool isLeft)
    {
        StartCoroutine(P2ArmSlamExecutionRoutine(targetX, isLeft));
    }

    private IEnumerator P2ArmSlamExecutionRoutine(float targetX, bool isLeft)
    {
        GameObject currentArm = isLeft ? p2LeftArm : p2RightArm;
        if (currentArm == null)
            yield break;
        BossArmController armScript = currentArm.GetComponent<BossArmController>();
        if (isLeft)
            isLeftArmGrounded = false;
        else
            isRightArmGrounded = false;
        Vector3 groundPos = new Vector3(targetX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(targetX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null)
            groundPos = hit.point;
        float actualHeight = p2ArmSprite != null ? p2ArmSprite.bounds.size.y * p2ArmPrefabScale.y : p2ArmPrefabScale.y;
        float targetY = groundPos.y + (actualHeight / 2f) + p2ArmSlamYOffset;
        Vector3 targetPos = new Vector3(targetX, targetY, 0f);
        GameObject warningBox = new GameObject("P2ArmSlamWarning");
        warningBox.transform.position = targetPos;
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();
        SpriteRenderer armSr = currentArm.GetComponent<SpriteRenderer>();
        if (armSr != null)
            warningSr.sprite = armSr.sprite;
        warningSr.color = new Color(1f, 0f, 0f, 0.4f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = currentArm.transform.localScale;
        if (bossBodyAnimator != null)
        {
            bossBodyAnimator.ResetTrigger("doIdle");
            bossBodyAnimator.ResetTrigger("doLeftSlam");
            bossBodyAnimator.ResetTrigger("doRightSlam");
            if (isLeft)
                bossBodyAnimator.SetTrigger("doLeftSlam");
            else
                bossBodyAnimator.SetTrigger("doRightSlam");
        }

        yield return new WaitForSeconds(p2SlamWarningDelay);
        if (warningBox != null)
            Destroy(warningBox);
        currentArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        currentArm.SetActive(true);
        if (armScript != null)
            armScript.canDealDamage = true;
        while (Vector3.Distance(currentArm.transform.position, targetPos) > 0.01f)
        {
            currentArm.transform.position = Vector3.MoveTowards(currentArm.transform.position, targetPos, p2SlamSpeed * Time.deltaTime);
            yield return null;
        }

        currentArm.transform.position = targetPos;
        if (armScript != null)
            armScript.canDealDamage = false;
        TriggerIdle();
        if (isLeft)
            isLeftArmGrounded = true;
        else
            isRightArmGrounded = true;
        float timer = 0f;
        while (timer < p2GroundWaitTime || PhotonNetwork.Time < (isLeft ? leftArmBindEndTime : rightArmBindEndTime))
        {
            if (PhotonNetwork.Time >= (isLeft ? leftArmBindEndTime : rightArmBindEndTime))
            {
                timer += Time.deltaTime;
            }

            yield return null;
        }

        if (isLeft)
            isLeftArmGrounded = false;
        else
            isRightArmGrounded = false;
        Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f);
        while (Vector3.Distance(currentArm.transform.position, exitPos) > 0.1f)
        {
            currentArm.transform.position = Vector3.MoveTowards(currentArm.transform.position, exitPos, p2ReturnSpeed * Time.deltaTime);
            yield return null;
        }

        SpriteRenderer currentSr = currentArm.GetComponent<SpriteRenderer>();
        if (currentSr != null)
            currentSr.color = Color.white;
        if (isLeft)
            leftArmBindEndTime = 0;
        else
            rightArmBindEndTime = 0;
        currentArm.SetActive(false);
    }

    [PunRPC]
    private void RPC_StartTentaclePhase()
    {
        Debug.Log("🦑 [2.5페이즈] 양팔 파괴! 촉수 패턴을 시작합니다!");
        SetInstantKillFace(true);
        if (bossBodyAnimator != null)
            bossBodyAnimator.SetTrigger("doTentaclePhase");
        if (PhotonNetwork.IsMasterClient)
        {
            if (tentaclePatternCoroutine != null)
                StopCoroutine(tentaclePatternCoroutine);
            tentaclePatternCoroutine = StartCoroutine(TentacleSetupAndRoutine());
        }
    }

    [PunRPC]
    private void RPC_InitTentacleHealth(int viewID, int maxHP)
    {
        StartCoroutine(InitTentacleRoutine(viewID, maxHP));
    }

    private IEnumerator InitTentacleRoutine(int viewID, int maxHP)
    {
        PhotonView pv = null;
        float waitTimer = 0f;
        while (pv == null && waitTimer < 2.0f)
        {
            pv = PhotonView.Find(viewID);
            if (pv == null)
            {
                waitTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (pv != null)
        {
            BossArmController arm = pv.GetComponent<BossArmController>();
            if (arm != null)
            {
                arm.maxHealth = maxHP;
                arm.currentHealth = maxHP;
            }
        }
    }

    private IEnumerator TentacleSetupAndRoutine()
    {
        yield return new WaitForSeconds(2.0f);
        activeTentacles.Clear();
        for (int i = 0; i < requiredTentacleKills; i++)
        {
            if (tentaclePrefab != null)
            {
                GameObject t = PhotonNetwork.Instantiate(tentaclePrefab.name, new Vector3(0, spawnMinY - 50f, 0), Quaternion.identity);
                int tViewID = t.GetComponent<PhotonView>().ViewID;
                photonView.RPC(nameof(RPC_InitTentacleHealth), RpcTarget.AllBuffered, tViewID, tentacleMaxHP);
                activeTentacles.Add(t);
            }
        }

        while (true)
        {
            yield return new WaitForSeconds(tentaclePatternInterval);
            List<GameObject> available = new List<GameObject>();
            foreach (var t in activeTentacles)
            {
                if (t != null)
                {
                    BossArmController arm = t.GetComponent<BossArmController>();
                    if (arm != null && arm.currentHealth > 0 && t.transform.position.y < spawnMinY - 20f)
                    {
                        available.Add(t);
                    }
                }
            }

            if (available.Count == 0)
                continue;
            int spawnCount = Random.value > 0.5f ? 1 : 2;
            spawnCount = Mathf.Min(spawnCount, available.Count);
            for (int i = 0; i < spawnCount; i++)
            {
                GameObject selected = available[i];
                int tViewID = selected.GetComponent<PhotonView>().ViewID;
                GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
                if (players.Length > 0)
                {
                    GameObject target = players[Random.Range(0, players.Length)];
                    if (target != null)
                    {
                        Vector3 targetPos = target.transform.position;
                        float randomAngle = Random.Range(30f, 150f) * Mathf.Deg2Rad;
                        float distance = 25f;
                        Vector3 startPos = targetPos + new Vector3(Mathf.Cos(randomAngle), Mathf.Sin(randomAngle), 0f) * distance;
                        selected.transform.position = startPos;
                        photonView.RPC(nameof(RPC_WarningAndMoveTentacle), RpcTarget.All, tViewID, startPos, targetPos);
                    }
                }

                if (i < spawnCount - 1)
                    yield return new WaitForSeconds(0.3f);
            }
        }
    }

    [PunRPC]
    private void RPC_WarningAndMoveTentacle(int viewID, Vector3 startPos, Vector3 targetPos)
    {
        StartCoroutine(WarningAndMoveRoutine(viewID, startPos, targetPos));
    }

    private IEnumerator WarningAndMoveRoutine(int viewID, Vector3 startPos, Vector3 targetPos)
    {
        Vector3 direction = (targetPos - startPos).normalized;
        Vector3 groundHitPos = targetPos;
        RaycastHit2D[] hits = Physics2D.RaycastAll(startPos, direction, 100f, groundLayer);
        if (hits.Length > 0)
        {
            float lowestY = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.point.y < lowestY)
                {
                    lowestY = h.point.y;
                    groundHitPos = h.point;
                }
            }
        }
        else if (direction.y < 0)
        {
            float t = (spawnMinY - startPos.y) / direction.y;
            groundHitPos = startPos + direction * t;
        }

        GameObject warningLineObj = new GameObject("TentacleWarningLine");
        LineRenderer lr = warningLineObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        Vector3 endPos = groundHitPos + direction * tentacleEmbedDepth;
        lr.SetPosition(0, startPos);
        lr.SetPosition(1, endPos);
        lr.startWidth = tentacleWarningWidth;
        lr.endWidth = tentacleWarningWidth;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = new Color(1f, 0f, 0f, 0.4f);
        lr.endColor = new Color(1f, 0f, 0f, 0.4f);
        lr.sortingOrder = 10;
        yield return new WaitForSeconds(tentacleWarningDelay);
        if (warningLineObj != null)
            Destroy(warningLineObj);
        StartCoroutine(MoveTentacleRoutine(viewID, startPos, groundHitPos));
    }

    private IEnumerator MoveTentacleRoutine(int viewID, Vector3 startPos, Vector3 groundHitPos)
    {
        PhotonView tentacleView = null;
        float waitFindTimer = 0f;
        while (tentacleView == null && waitFindTimer < 1.0f)
        {
            tentacleView = PhotonView.Find(viewID);
            if (tentacleView == null)
            {
                waitFindTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (tentacleView == null)
            yield break;
        GameObject tentacle = tentacleView.gameObject;
        tentacle.transform.position = startPos;
        Vector3 direction = (groundHitPos - startPos).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        tentacle.transform.rotation = Quaternion.Euler(0, 0, angle);
        BossArmController armScript = tentacle.GetComponent<BossArmController>();
        if (armScript != null)
        {
            armScript.canDealDamage = true;
        }

        Vector3 strikePos = groundHitPos + direction * tentacleEmbedDepth;
        bool isKilledByPlayer = false;
        while (tentacle != null && Vector3.Distance(tentacle.transform.position, strikePos) > 0.1f)
        {
            tentacle.transform.position = Vector3.MoveTowards(tentacle.transform.position, strikePos, tentacleSpeed * Time.deltaTime);
            if (armScript != null && armScript.currentHealth <= 0)
            {
                isKilledByPlayer = true;
                break;
            }

            yield return null;
        }

        if (tentacle != null && !isKilledByPlayer)
        {
            tentacle.transform.position = strikePos;
            if (armScript != null)
                armScript.canDealDamage = false;
            float waitTimer = 0f;
            while (waitTimer < tentacleGroundWaitTime)
            {
                if (tentacle == null || (armScript != null && armScript.currentHealth <= 0))
                {
                    isKilledByPlayer = true;
                    break;
                }

                waitTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (tentacle != null && !isKilledByPlayer)
        {
            while (tentacle != null && Vector3.Distance(tentacle.transform.position, startPos) > 0.1f)
            {
                tentacle.transform.position = Vector3.MoveTowards(tentacle.transform.position, startPos, (tentacleSpeed * 1.5f) * Time.deltaTime);
                if (armScript != null && armScript.currentHealth <= 0)
                {
                    isKilledByPlayer = true;
                    break;
                }

                yield return null;
            }

            if (tentacle != null && !isKilledByPlayer)
            {
                tentacle.transform.position = new Vector3(0, spawnMinY - 50f, 0);
            }
        }

        if (isKilledByPlayer)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC(nameof(RPC_AddTentacleKill), RpcTarget.All);
            }

            if (tentacle != null)
            {
                tentacle.transform.position = new Vector3(0, spawnMinY - 50f, 0);
            }
        }
    }

    [PunRPC]
    private void RPC_AddTentacleKill()
    {
        tentaclesKilled++;
        Debug.Log($"🐙 [보스전] 촉수를 파괴했습니다! ({tentaclesKilled}/{requiredTentacleKills})");
        if (PhotonNetwork.IsMasterClient && tentaclesKilled >= requiredTentacleKills)
        {
            BossPhaseManager phaseManager = FindObjectOfType<BossPhaseManager>();
            if (phaseManager != null)
            {
                phaseManager.StartFinalPhase();
            }
        }
    }
}
