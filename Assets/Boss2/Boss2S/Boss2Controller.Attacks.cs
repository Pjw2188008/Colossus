using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class Boss2Controller
{
    private void ExecuteRandomAttack()
    {
        lastAttackTime = Time.time;
        if (anim != null)
            anim.SetBool("isMoving", false);
        int randomPattern = Random.Range(0, 3);
        bool isFake = false;
        if (randomPattern < 2)
            isFake = Random.Range(0, 100) < fakeChance;
        if (isFake)
        {
            Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
            foreach (Boss2Controller otherBoss in allBosses)
            {
                if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2 && !otherBoss.isGimmickRunning)
                    otherBoss.lastAttackTime = Time.time + 5.0f;
            }

            if (randomPattern == 0)
                photonView.RPC(nameof(RPC_StartFakeSlash), RpcTarget.All);
            else if (randomPattern == 1)
                photonView.RPC(nameof(RPC_StartFakeSlam), RpcTarget.All);
        }
        else
        {
            if (randomPattern == 0)
                photonView.RPC(nameof(RPC_DoNormalSlash), RpcTarget.All);
            else if (randomPattern == 1)
                photonView.RPC(nameof(RPC_DoNormalSlam), RpcTarget.All);
            else if (randomPattern == 2)
                photonView.RPC(nameof(RPC_DoCombo), RpcTarget.All);
        }
    }

    public void FireCrossRoomImpact()
    {
        if (!PhotonNetwork.IsMasterClient)
            return;
        Boss2Controller[] allBosses = FindObjectsOfType<Boss2Controller>();
        foreach (Boss2Controller otherBoss in allBosses)
        {
            if (otherBoss != this && otherBoss.gameObject.activeInHierarchy && !otherBoss.isWaitingForPhase2 && !otherBoss.isGimmickRunning)
            {
                otherBoss.lastAttackTime = Time.time;
                if (currentFakePattern == 0)
                    otherBoss.photonView.RPC("RPC_DoSlashImpact", RpcTarget.All);
                else if (currentFakePattern == 1)
                    otherBoss.photonView.RPC("RPC_DoSlamImpact", RpcTarget.All);
            }
        }
    }

    [PunRPC]
    private void RPC_TriggerBladeRain()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        if (anim != null)
            anim.SetTrigger("doBladeRain");
    }

    public void CastBladeRain()
    {
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        StartCoroutine(BladeRainRoutine());
    }

    private IEnumerator BladeRainRoutine()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float[] possibleAngles =
        {
            -45f,
            -60f,
            -90f,
            -120f,
            -135f
        };
        for (int i = 0; i < bladeCount; i++)
        {
            if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
                yield break;
            foreach (GameObject p in players)
            {
                if (p != null)
                {
                    Vector3 pPos = p.transform.position;
                    bool isInsideRoom = false;
                    if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                    {
                        isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x && pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;
                    }

                    if (isInsideRoom)
                    {
                        float randomAngle = possibleAngles[Random.Range(0, possibleAngles.Length)];
                        float reverseAngle = randomAngle + 180f;
                        float dirX = Mathf.Cos(reverseAngle * Mathf.Deg2Rad);
                        float dirY = Mathf.Sin(reverseAngle * Mathf.Deg2Rad);
                        Vector3 spawnPos = p.transform.position + new Vector3(dirX, dirY, 0f).normalized * bladeSpawnDistance;
                        photonView.RPC(nameof(RPC_SpawnBlade), RpcTarget.All, spawnPos, randomAngle);
                    }
                }
            }

            yield return new WaitForSeconds(bladeInterval);
        }
    }

    [PunRPC]
    private void RPC_SpawnBlade(Vector3 pos, float angle)
    {
        if (bladePrefab == null || isWaitingForPhase2 || isGimmickRunning)
            return;
        GameObject blade = Instantiate(bladePrefab, pos, Quaternion.identity);
        BossBlade script = blade.GetComponent<BossBlade>();
        if (script != null)
        {
            script.Setup(bladeDamage, bladeSpeed, playerLayer, groundLayer, PhotonNetwork.IsMasterClient, angle);
        }

        SpriteRenderer bladeSr = blade.GetComponentInChildren<SpriteRenderer>();
        if (bladeSr != null)
        {
            bladeSr.transform.localRotation = Quaternion.Euler(0, 0, angle + bladeSpriteZAngle);
        }
    }

    [PunRPC]
    private void RPC_StartFakeSlash()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        currentFakePattern = 0;
        if (anim != null)
            anim.SetTrigger("doFakeSlash");
    }

    [PunRPC]
    private void RPC_StartFakeSlam()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        currentFakePattern = 1;
        if (anim != null)
            anim.SetTrigger("doFakeSlam");
    }

    [PunRPC]
    private void RPC_DoNormalSlash()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        if (anim != null)
            anim.SetTrigger("doSlash");
    }

    [PunRPC]
    private void RPC_DoSlashImpact()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        if (anim != null)
            anim.SetTrigger("doSlashImpact");
    }

    [PunRPC]
    private void RPC_DoNormalSlam()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        if (anim != null)
            anim.SetTrigger("doSlam");
    }

    [PunRPC]
    private void RPC_DoSlamImpact()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        if (anim != null)
            anim.SetTrigger("doSlamImpact");
    }

    [PunRPC]
    private void RPC_TriggerWaveSlam()
    {
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        if (anim != null)
            anim.SetTrigger("doWaveSlam");
    }

    [PunRPC]
    private void RPC_DoCombo()
    {
        if (!gameObject.activeInHierarchy || isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        StartCoroutine(ComboRoutine());
    }

    private IEnumerator ComboRoutine()
    {
        if (anim != null)
            anim.SetTrigger("doSlash");
        float timer = 0f;
        while (timer < comboDelay)
        {
            if (isDead || isWaitingForPhase2 || isGimmickRunning || isGroggy)
                yield break;
            timer += Time.deltaTime;
            yield return null;
        }

        if (anim != null)
            anim.SetTrigger("doSlam");
    }

    public void SpawnShockwave()
    {
        if (shockwavePrefab == null || isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        Vector3 spawnPos = transform.position + new Vector3(0f, waveSpawnYOffset, 0f);
        GameObject waveRight = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        BossShockwave scriptRight = waveRight.GetComponent<BossShockwave>();
        if (scriptRight != null)
            scriptRight.Setup(1f, waveDamage, shockwaveSpeed, playerLayer, PhotonNetwork.IsMasterClient);
        GameObject waveLeft = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        BossShockwave scriptLeft = waveLeft.GetComponent<BossShockwave>();
        if (scriptLeft != null)
            scriptLeft.Setup(-1f, waveDamage, shockwaveSpeed, playerLayer, PhotonNetwork.IsMasterClient);
    }

    public void CheckHit()
    {
        ApplyMeleeDamage(slashHitOffset, slashHitSize, slashDamage);
    }

    public void CheckSlamHit()
    {
        // 기존 내려찍기는 X축에 slashHitOffset을 사용합니다.
        ApplyMeleeDamage(new Vector2(slashHitOffset.x, slamHitOffset.y), slamHitSize, slamDamage);
    }

    private void ApplyMeleeDamage(Vector2 offset, Vector2 size, int damage)
    {
        if (!PhotonNetwork.IsMasterClient || isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        float direction = isFacingLeft ? 1f : -1f;
        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(offset.x * direction, offset.y);
        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(finalHitPos, size, 0f, playerLayer);
        foreach (Collider2D player in hitPlayers)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
                pc.TakeDamage(damage);
        }
    }

    private IEnumerator LaserBarrageMasterRoutine()
    {
        isLaserBarraging = true;
        lastLaserBarrageTime = Time.time;
        float timer = 0f;
        while (timer < laserBarrageDuration)
        {
            if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
                yield break;
            for (int i = 0; i < lasersPerSpawn; i++)
            {
                float angle = Random.Range(0f, 360f);
                float rx = transform.position.x;
                float ry = transform.position.y;
                if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                {
                    float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);
                    float minSafeX = roomMinX.position.x;
                    float maxSafeX = roomMaxX.position.x;
                    if (dirX > 0)
                        maxSafeX -= dirX * autoLaserBaseLength;
                    else
                        minSafeX -= dirX * autoLaserBaseLength;
                    float minSafeY = roomMinY.position.y;
                    float maxSafeY = roomMaxY.position.y;
                    if (dirY > 0)
                        maxSafeY -= dirY * autoLaserBaseLength;
                    else
                        minSafeY -= dirY * autoLaserBaseLength;
                    if (minSafeX > maxSafeX)
                    {
                        float mid = (minSafeX + maxSafeX) / 2f;
                        minSafeX = mid;
                        maxSafeX = mid;
                    }

                    if (minSafeY > maxSafeY)
                    {
                        float mid = (minSafeY + maxSafeY) / 2f;
                        minSafeY = mid;
                        maxSafeY = mid;
                    }

                    rx = Random.Range(minSafeX, maxSafeX);
                    ry = Random.Range(minSafeY, maxSafeY);
                }

                Vector3 spawnPos = new Vector3(rx, ry, 0f);
                float finalLength = 20f;
                if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
                {
                    float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);
                    float tX = float.MaxValue;
                    if (Mathf.Abs(dirX) > 0.0001f)
                        tX = dirX > 0 ? (roomMaxX.position.x - rx) / dirX : (roomMinX.position.x - rx) / dirX;
                    float tY = float.MaxValue;
                    if (Mathf.Abs(dirY) > 0.0001f)
                        tY = dirY > 0 ? (roomMaxY.position.y - ry) / dirY : (roomMinY.position.y - ry) / dirY;
                    finalLength = Mathf.Min(tX, tY);
                }

                photonView.RPC(nameof(RPC_SpawnSingleLaser), RpcTarget.All, spawnPos, angle, finalLength);
            }

            yield return new WaitForSeconds(laserSpawnInterval);
            timer += laserSpawnInterval;
        }

        isLaserBarraging = false;
    }

    [PunRPC]
    private void RPC_SpawnSingleLaser(Vector3 pos, float angle, float length)
    {
        if (!gameObject.activeInHierarchy || isWaitingForPhase2 || isGimmickRunning || isGroggy)
            return;
        StartCoroutine(SingleLaserRoutine(pos, angle, length));
    }

    private IEnumerator SingleLaserRoutine(Vector3 pos, float angle, float length)
    {
        LaserGizmoData gizmo = new LaserGizmoData
        {
            pos = pos,
            angle = angle,
            length = length,
            isFiring = false
        };
        activeLasers.Add(gizmo);
        GameObject warningObj = null;
        if (laserWarningPrefab != null)
        {
            warningObj = Instantiate(laserWarningPrefab, pos, Quaternion.Euler(0, 0, angle));
            float scaleRatio = length / autoLaserBaseLength;
            warningObj.transform.localScale = new Vector3(warningObj.transform.localScale.x * scaleRatio, warningObj.transform.localScale.y, 1f);
            Destroy(warningObj, laserWarningTime);
        }

        yield return new WaitForSeconds(laserWarningTime);
        if (isWaitingForPhase2 || isGimmickRunning || isGroggy)
        {
            activeLasers.Remove(gizmo);
            yield break;
        }

        gizmo.isFiring = true;
        GameObject fireObj = null;
        if (laserFirePrefab != null)
        {
            fireObj = Instantiate(laserFirePrefab, pos, Quaternion.Euler(0, 0, angle));
            float scaleRatio = length / autoLaserBaseLength;
            fireObj.transform.localScale = new Vector3(fireObj.transform.localScale.x * scaleRatio, fireObj.transform.localScale.y, 1f);
            Destroy(fireObj, 0.3f);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            float dirX = Mathf.Cos(angle * Mathf.Deg2Rad);
            float dirY = Mathf.Sin(angle * Mathf.Deg2Rad);
            Vector2 boxCenter = (Vector2)pos + new Vector2(dirX, dirY) * (length / 2f);
            Vector2 actualBoxSize = new Vector2(length, autoLaserThickness);
            Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(boxCenter, actualBoxSize, angle, playerLayer);
            foreach (Collider2D player in hitPlayers)
            {
                PlayerController pc = player.GetComponent<PlayerController>();
                if (pc != null)
                    pc.TakeDamage(laserDamage);
            }
        }

        yield return new WaitForSeconds(0.3f);
        activeLasers.Remove(gizmo);
    }
}
