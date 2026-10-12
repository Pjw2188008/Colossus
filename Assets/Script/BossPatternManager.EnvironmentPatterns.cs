using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class BossPatternManager
{
    public void StartRockPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && rockPatternCoroutine == null)
            rockPatternCoroutine = StartCoroutine(RockSpawnRoutine());
    }

    public void StopRockPattern()
    {
        if (rockPatternCoroutine != null)
        {
            StopCoroutine(rockPatternCoroutine);
            rockPatternCoroutine = null;
        }
    }

    private IEnumerator RockSpawnRoutine()
    {
        while (true)
        {
            float randomX = Random.Range(spawnMinX.position.x, spawnMaxX.position.x);
            Vector3 spawnPos = new Vector3(randomX, spawnHeightY, 0f);
            photonView.RPC(nameof(RPC_WarnAndSpawnRock), RpcTarget.All, spawnPos);
            yield return new WaitForSeconds(rockSpawnInterval);
        }
    }

    [PunRPC]
    private void RPC_WarnAndSpawnRock(Vector3 spawnPos)
    {
        if (isWipeoutPreparing)
            return;
        StartCoroutine(WarnAndSpawnRoutine(spawnPos));
    }

    private IEnumerator WarnAndSpawnRoutine(Vector3 spawnPos)
    {
        GameObject warningObj = null;
        if (warningPrefab != null)
        {
            Vector3 wPos = spawnPos;
            RaycastHit2D hit = Physics2D.Raycast(spawnPos, Vector2.down, 100f, groundLayer);
            if (hit.collider != null)
                wPos = hit.point;
            warningObj = Instantiate(warningPrefab, wPos + Vector3.up * 0.1f, Quaternion.identity);
        }

        yield return new WaitForSeconds(warningDelay);
        if (isWipeoutPreparing)
        {
            if (warningObj != null)
                Destroy(warningObj);
            yield break;
        }

        if (warningObj != null)
            Destroy(warningObj);
        if (rockPrefab != null)
            Instantiate(rockPrefab, spawnPos, Quaternion.identity);
    }

    public void StartLaserPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && laserPatternCoroutine == null)
            laserPatternCoroutine = StartCoroutine(LaserPatternRoutine());
    }

    public void StopLaserPattern()
    {
        if (laserPatternCoroutine != null)
        {
            StopCoroutine(laserPatternCoroutine);
            laserPatternCoroutine = null;
        }
    }

    private IEnumerator LaserPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(laserPatternInterval);
            Vector3[] starts = new Vector3[laserCountPerWave];
            Vector3[] ends = new Vector3[laserCountPerWave];
            float minX = spawnMinX.position.x;
            float maxX = spawnMaxX.position.x;
            float minY = spawnMinY;
            float maxY = spawnHeightY;
            for (int i = 0; i < laserCountPerWave; i++)
            {
                int type = Random.Range(0, 4);
                Vector3 sPos = Vector3.zero;
                Vector3 dir = Vector3.zero;
                switch (type)
                {
                    case 0:
                        sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f);
                        dir = Vector3.down;
                        break;
                    case 1:
                        bool L2R = Random.value > 0.5f;
                        sPos = new Vector3(L2R ? minX : maxX, Random.Range(minY, maxY), 0f);
                        dir = L2R ? Vector3.right : Vector3.left;
                        break;
                    case 2:
                        sPos = new Vector3(Random.Range(minX, maxX), maxY, 0f);
                        dir = new Vector3(Random.Range(-1f, 1f), -1f, 0f).normalized;
                        break;
                    case 3:
                        bool leftWall = Random.value > 0.5f;
                        sPos = new Vector3(leftWall ? minX : maxX, Random.Range(minY, maxY), 0f);
                        dir = new Vector3(leftWall ? 1f : -1f, Random.Range(-0.8f, 0.8f), 0f).normalized;
                        break;
                }

                starts[i] = sPos;
                ends[i] = CalculateEndPosInsideBox(sPos, dir, minX, maxX, minY, maxY);
            }

            photonView.RPC(nameof(RPC_FireOmniLasers), RpcTarget.All, starts, ends);
        }
    }

    private Vector3 CalculateEndPosInsideBox(Vector3 start, Vector3 dir, float minX, float maxX, float minY, float maxY)
    {
        float t = 100f;
        if (dir.x > 0)
            t = Mathf.Min(t, (maxX - start.x) / dir.x);
        else if (dir.x < 0)
            t = Mathf.Min(t, (minX - start.x) / dir.x);
        if (dir.y > 0)
            t = Mathf.Min(t, (maxY - start.y) / dir.y);
        else if (dir.y < 0)
            t = Mathf.Min(t, (minY - start.y) / dir.y);
        return start + dir * t;
    }

    [PunRPC]
    private void RPC_FireOmniLasers(Vector3[] starts, Vector3[] ends)
    {
        if (isWipeoutPreparing)
            return;
        for (int i = 0; i < starts.Length; i++)
        {
            if (i < laserPool.Count && laserPool[i] != null)
                laserPool[i].FireLaser(starts[i], ends[i], laserTelegraphTime, laserDuration);
        }
    }

    public void StartArmSlamPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && slamPatternCoroutine == null)
            slamPatternCoroutine = StartCoroutine(ArmSlamPatternRoutine());
    }

    public void StopArmSlamPattern()
    {
        if (slamPatternCoroutine != null)
        {
            StopCoroutine(slamPatternCoroutine);
            slamPatternCoroutine = null;
        }
    }

    private IEnumerator ArmSlamPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(slamPatternInterval);
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
            if (players.Length > 0)
            {
                GameObject target = players[Random.Range(0, players.Length)];
                float targetX = target.transform.position.x;
                float actualWidth = armSprite != null ? armSprite.bounds.size.x * armPrefabScale.x : armPrefabScale.x;
                float halfWidth = actualWidth / 2f;
                targetX = Mathf.Clamp(targetX, spawnMinX.position.x + halfWidth, spawnMaxX.position.x - halfWidth);
                photonView.RPC(nameof(RPC_ExecuteArmSlam), RpcTarget.All, targetX);
            }
        }
    }

    [PunRPC]
    private void RPC_ExecuteArmSlam(float targetX)
    {
        if (isWipeoutPreparing)
            return;
        StartCoroutine(ArmSlamExecutionRoutine(targetX));
    }

    private IEnumerator ArmSlamExecutionRoutine(float targetX)
    {
        if (activeArm == null)
            yield break;
        Vector3 groundPos = new Vector3(targetX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(targetX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null)
            groundPos = hit.point;
        float actualHeight = armSprite != null ? armSprite.bounds.size.y * armPrefabScale.y : armPrefabScale.y;
        float targetY = groundPos.y + (actualHeight / 2f) + armSlamYOffset;
        Vector3 targetPos = new Vector3(targetX, targetY, 0f);
        GameObject warningBox = new GameObject("ArmSlamPerfectWarning");
        warningBox.transform.position = targetPos;
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();
        if (armSprite != null)
        {
            warningSr.sprite = armSprite;
        }

        warningSr.color = new Color(1f, 0f, 0f, 0.4f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = armPrefabScale;
        yield return new WaitForSeconds(slamWarningDelay);
        if (isWipeoutPreparing)
        {
            if (warningBox != null)
                Destroy(warningBox);
            yield break;
        }

        if (warningBox != null)
            Destroy(warningBox);
        activeArm.transform.position = new Vector3(targetX, spawnHeightY + 15f, 0f);
        activeArm.SetActive(true);
        while (Vector3.Distance(activeArm.transform.position, targetPos) > 0.01f)
        {
            if (isWipeoutPreparing)
            {
                activeArm.SetActive(false);
                yield break;
            }

            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, targetPos, slamSpeed * Time.deltaTime);
            yield return null;
        }

        activeArm.transform.position = targetPos;
        yield return new WaitForSeconds(0.5f);
        Vector3 exitPos = new Vector3(targetX, spawnHeightY + 15f, 0f);
        while (Vector3.Distance(activeArm.transform.position, exitPos) > 0.1f)
        {
            if (isWipeoutPreparing)
            {
                activeArm.SetActive(false);
                yield break;
            }

            activeArm.transform.position = Vector3.MoveTowards(activeArm.transform.position, exitPos, returnSpeed * Time.deltaTime);
            yield return null;
        }

        activeArm.SetActive(false);
    }

    public void StartSweepPattern()
    {
        isWipeoutPreparing = false;
        if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && sweepPatternCoroutine == null)
            sweepPatternCoroutine = StartCoroutine(SweepPatternRoutine());
    }

    public void StopSweepPattern()
    {
        if (sweepPatternCoroutine != null)
        {
            StopCoroutine(sweepPatternCoroutine);
            sweepPatternCoroutine = null;
        }
    }

    private IEnumerator SweepPatternRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(sweepPatternInterval);
            bool isLeftToRight = Random.value > 0.5f;
            bool isTopSweep = Random.value > 0.5f;
            photonView.RPC(nameof(RPC_ExecuteSweep), RpcTarget.All, isLeftToRight, isTopSweep);
        }
    }

    [PunRPC]
    private void RPC_ExecuteSweep(bool isLeftToRight, bool isTopSweep)
    {
        if (isWipeoutPreparing)
            return;
        StartCoroutine(SweepExecutionRoutine(isLeftToRight, isTopSweep));
    }

    private IEnumerator SweepExecutionRoutine(bool isLeftToRight, bool isTopSweep)
    {
        if (activeSweep == null)
            yield break;
        float roomWidth = Mathf.Abs(spawnMaxX.position.x - spawnMinX.position.x);
        float centerX = (spawnMaxX.position.x + spawnMinX.position.x) / 2f;
        Vector3 groundPos = new Vector3(centerX, spawnMinY, 0f);
        RaycastHit2D hit = Physics2D.Raycast(new Vector3(centerX, spawnHeightY, 0f), Vector2.down, 100f, groundLayer);
        if (hit.collider != null)
            groundPos = hit.point;
        float sweepHeight = sweepPrefabScale.y;
        SpriteRenderer sweepSr = activeSweep.GetComponent<SpriteRenderer>();
        Vector2 spritePivot = new Vector2(0.5f, 0.5f);
        if (sweepSr != null && sweepSr.sprite != null)
        {
            sweepHeight = sweepSr.sprite.bounds.size.y * activeSweep.transform.localScale.y;
            spritePivot = new Vector2(0.5f, sweepSr.sprite.pivot.y / sweepSr.sprite.rect.height);
        }

        float targetY = 0f;
        if (isTopSweep)
            targetY = groundPos.y + (sweepHeight / 2f) + topSweepYOffset;
        else
            targetY = groundPos.y + (sweepHeight / 2f) + sweepYOffset;
        GameObject warningBox = new GameObject("SweepPerfectWarning");
        warningBox.transform.position = new Vector3(centerX, targetY, 0f);
        SpriteRenderer warningSr = warningBox.AddComponent<SpriteRenderer>();
        Texture2D rectTex = new Texture2D(1, 1);
        rectTex.SetPixel(0, 0, Color.white);
        rectTex.Apply();
        Sprite rectSprite = Sprite.Create(rectTex, new Rect(0, 0, 1, 1), spritePivot, 1f);
        warningSr.sprite = rectSprite;
        warningSr.color = new Color(1f, 0f, 0f, 0.35f);
        warningSr.sortingOrder = 10;
        warningBox.transform.localScale = new Vector3(roomWidth, sweepHeight, 1f);
        yield return new WaitForSeconds(sweepWarningDelay);
        if (isWipeoutPreparing)
        {
            Destroy(rectTex);
            Destroy(rectSprite);
            if (warningBox != null)
                Destroy(warningBox);
            yield break;
        }

        Destroy(rectTex);
        Destroy(rectSprite);
        if (warningBox != null)
            Destroy(warningBox);
        float padding = sweepPrefabScale.x;
        float startX = isLeftToRight ? spawnMinX.position.x - padding : spawnMaxX.position.x + padding;
        float endX = isLeftToRight ? spawnMaxX.position.x + padding : spawnMinX.position.x - padding;
        Vector3 startPos = new Vector3(startX, targetY, 0f);
        Vector3 endPos = new Vector3(endX, targetY, 0f);
        activeSweep.transform.position = startPos;
        activeSweep.SetActive(true);
        while (Vector3.Distance(activeSweep.transform.position, endPos) > 0.01f)
        {
            if (isWipeoutPreparing)
            {
                activeSweep.SetActive(false);
                yield break;
            }

            activeSweep.transform.position = Vector3.MoveTowards(activeSweep.transform.position, endPos, sweepSpeed * Time.deltaTime);
            yield return null;
        }

        activeSweep.SetActive(false);
    }
}
