using UnityEngine;
using Photon.Pun;
using System.Collections;

public partial class BossBehavior
{
    private void ExecuteSkyDropAttack(Transform targetPlayer)
    {
        Vector3 targetPos = targetPlayer.position;
        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncSkyDropAttack), RpcTarget.All, targetPos);
        else
            SyncSkyDropAttack(targetPos);
    }

    [PunRPC]
    private void SyncSkyDropAttack(Vector3 targetPos)
    {
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep)
            return;
        StartCoroutine(SkyDropRoutine(targetPos));
    }

    private IEnumerator SkyDropRoutine(Vector3 targetPos)
    {
        Vector3 spawnPos = targetPos;
        spawnPos.y += skyCircleHeight;
        GameObject skyCircle = null;
        if (skyMagicCirclePrefab != null)
        {
            skyCircle = Instantiate(skyMagicCirclePrefab, spawnPos, Quaternion.identity);
            activeLocalEffects.RemoveAll(fx => fx == null);
            activeLocalEffects.Add(skyCircle);
        }

        yield return new WaitForSeconds(1.5f);
        if (currentState == BossState.Hidden || currentState == BossState.Dead)
        {
            if (skyCircle != null)
                Destroy(skyCircle);
            yield break;
        }

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            GameObject sphere = PhotonNetwork.Instantiate(fallingSpherePrefabName, spawnPos, Quaternion.identity);
        // ⭐ [데미지 전달] FallingSphere 스크립트에 public int damage; 변수가 있다면 아래 주석(//)을 푸세요!
        // FallingSphere fsScript = sphere.GetComponent<FallingSphere>();
        // if (fsScript != null) fsScript.damage = fallingSphereDamage;
        }

        yield return new WaitForSeconds(0.5f);
        if (skyCircle != null)
            Destroy(skyCircle);
    }

    private void UpdatePatrol(Transform targetPlayer)
    {
        if (targetPlayer == null)
            return;
        float distanceToPlayer = Mathf.Abs(targetPlayer.position.x - transform.position.x);
        if (distanceToPlayer <= attackRange)
        {
            ChangeState(BossState.Idle);
            return;
        }

        if (targetPlayer.position.x > transform.position.x)
        {
            if (!isMovingRight)
                Flip();
            transform.Translate(Vector3.right * chaseSpeed * Time.deltaTime, Space.World);
        }
        else
        {
            if (isMovingRight)
                Flip();
            transform.Translate(Vector3.left * chaseSpeed * Time.deltaTime, Space.World);
        }

        ClampPositionToRoom();
    }

    private void ClampPositionToRoom()
    {
        if (roomCenter != null)
        {
            Vector3 clampedPos = transform.position;
            float halfWidth = roomSize.x / 2f;
            clampedPos.x = Mathf.Clamp(clampedPos.x, roomCenter.position.x - halfWidth, roomCenter.position.x + halfWidth);
            transform.position = clampedPos;
        }
    }

    private void UpdateIdle(Transform targetPlayer)
    {
        if (targetPlayer != null)
        {
            float distanceToPlayer = Mathf.Abs(targetPlayer.position.x - transform.position.x);
            if (distanceToPlayer > attackRange + 0.1f)
            {
                ChangeState(BossState.Patrol);
            }
        }
    }

    private void ExecuteMagicCircleAttack()
    {
        magicCircleTimer = 0f;
        Transform target = GetTargetPlayerInRoom();
        if (target != null)
        {
            if (target.position.x < transform.position.x && isMovingRight)
                Flip();
            else if (target.position.x > transform.position.x && !isMovingRight)
                Flip();
        }

        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncMagicCircleAttack), RpcTarget.All);
        else
            SyncMagicCircleAttack();
    }

    [PunRPC]
    private void SyncMagicCircleAttack()
    {
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep)
            return;
        ChangeState(BossState.Attack);
        StartCoroutine(MagicCircleRoutine());
    }

    private IEnumerator MagicCircleRoutine()
    {
        if (animator != null)
            animator.Play(idleAnimName);
        GameObject magicCircle = null;
        if (magicCirclePrefab != null)
        {
            Vector3 offset = magicCircleOffset;
            if (!isMovingRight)
                offset.x = -offset.x;
            Vector3 spawnPos = transform.position + offset;
            Quaternion circleRotation = isMovingRight ? Quaternion.Euler(0, 180, 0) : Quaternion.Euler(0, 0, 0);
            magicCircle = Instantiate(magicCirclePrefab, spawnPos, circleRotation);
            magicCircle.transform.SetParent(transform);
            activeLocalEffects.RemoveAll(fx => fx == null);
            activeLocalEffects.Add(magicCircle);
        }

        Vector3 lockedTargetPos = Vector3.zero;
        bool hasTarget = false;
        Transform initialTarget = GetTargetPlayerInRoom();
        if (initialTarget != null)
        {
            lockedTargetPos = initialTarget.position;
            lockedTargetPos.y -= 1.5f;
            float distanceX = Mathf.Abs(lockedTargetPos.x - transform.position.x);
            lockedTargetPos.x = transform.position.x + (isMovingRight ? distanceX : -distanceX);
            hasTarget = true;
        }
        else
        {
            lockedTargetPos = transform.position + (isMovingRight ? Vector3.right : Vector3.left) * 10f;
            lockedTargetPos.y -= 1.5f;
            hasTarget = true;
        }

        yield return new WaitForSeconds(1.0f);
        if (currentState == BossState.Hidden || currentState == BossState.Dead)
        {
            if (magicCircle != null)
                Destroy(magicCircle);
            yield break;
        }

        for (int i = 0; i < magicArrowCount; i++)
        {
            if (currentState == BossState.Hidden || currentState == BossState.Dead)
                break;
            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                if (hasTarget)
                {
                    Vector3 arrowSpawnPos = magicCircle != null ? magicCircle.transform.position : transform.position + magicCircleOffset;
                    float spreadDistance = 2.0f;
                    FireSingleArrow(arrowSpawnPos, lockedTargetPos);
                    Vector3 targetUp = lockedTargetPos;
                    targetUp.y += spreadDistance;
                    FireSingleArrow(arrowSpawnPos, targetUp);
                    Vector3 targetDown = lockedTargetPos;
                    targetDown.y -= spreadDistance;
                    FireSingleArrow(arrowSpawnPos, targetDown);
                }
            }

            yield return new WaitForSeconds(magicArrowDelay);
        }

        yield return new WaitForSeconds(0.5f);
        if (magicCircle != null)
            Destroy(magicCircle);
        if (currentState != BossState.Hidden && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient))
            ChangeState(BossState.Idle);
    }

    private void FireSingleArrow(Vector3 spawnPos, Vector3 targetPos)
    {
        GameObject arrow = PhotonNetwork.Instantiate(magicArrowPrefabName, spawnPos, Quaternion.identity);
        MagicArrow arrowScript = arrow.GetComponent<MagicArrow>();
        if (arrowScript != null)
        {
            // ⭐ [데미지 전달] MagicArrow 스크립트에 public int damage; 변수가 있다면 아래 주석(//)을 푸세요!
            // arrowScript.damage = magicArrowDamage;
            arrowScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
        }
    }

    private void ExecuteBasicAttack(Transform target)
    {
        basicAttackTimer = 0f;
        if (target.position.x < transform.position.x && isMovingRight)
            Flip();
        else if (target.position.x > transform.position.x && !isMovingRight)
            Flip();
        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncBasicAttack), RpcTarget.All, target.position);
        else
            SyncBasicAttack(target.position);
    }

    [PunRPC]
    private void SyncBasicAttack(Vector3 targetPos)
    {
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep)
            return;
        ChangeState(BossState.Attack);
        StartCoroutine(BasicAttackRoutine(targetPos));
    }

    private IEnumerator BasicAttackRoutine(Vector3 targetPos)
    {
        if (animator != null)
            animator.Play(attackAnimName);
        yield return new WaitForSeconds(fireballSpawnDelay);
        if (currentState == BossState.Hidden || currentState == BossState.Dead)
            yield break;
        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            Vector3 spawnPos = fireballSpawnPoint != null ? fireballSpawnPoint.position : transform.position;
            GameObject fireball = PhotonNetwork.Instantiate(fireballPrefabName, spawnPos, Quaternion.identity);
            BossFireball fbScript = fireball.GetComponent<BossFireball>();
            if (fbScript != null)
            {
                // ⭐ [데미지 전달] BossFireball 스크립트에 public int damage; 변수가 있다면 아래 주석(//)을 푸세요!
                // fbScript.damage = fireballDamage;
                fbScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
            }
        }

        yield return new WaitForSeconds(attackEndDelay);
        if (currentState != BossState.Hidden && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient))
            ChangeState(BossState.Idle);
    }

    private void ExecuteSpikeWaveAttack()
    {
        attackTimer = 0f;
        Transform closestPlayer = GetTargetPlayerInRoom();
        float attackDirection = 1f;
        if (closestPlayer != null)
        {
            attackDirection = closestPlayer.position.x < transform.position.x ? -1f : 1f;
            if ((attackDirection == -1f && isMovingRight) || (attackDirection == 1f && !isMovingRight))
                Flip();
        }

        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncSpikeWave), RpcTarget.All, attackDirection);
        else
            SyncSpikeWave(attackDirection);
    }

    [PunRPC]
    private void SyncSpikeWave(float direction)
    {
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep)
            return;
        ChangeState(BossState.Attack);
        StartCoroutine(SpikeWaveRoutine(direction));
    }

    private IEnumerator SpikeWaveRoutine(float direction)
    {
        if (animator != null)
            animator.Play(attackAnimName);
        yield return new WaitForSeconds(0.5f);
        if (currentState == BossState.Hidden || currentState == BossState.Dead)
            yield break;
        Vector3 startSpawnPos = transform.position;
        startSpawnPos.y -= 0.5f;
        GameObject previousSpike = null;
        for (int i = 1; i <= spikeCount; i++)
        {
            if (currentState == BossState.Hidden || currentState == BossState.Dead)
                break;
            if (previousSpike != null)
            {
                var pillar = previousSpike.GetComponent<SpikePillar>();
                if (pillar != null)
                    pillar.SinkAndDestroy();
                else
                    Destroy(previousSpike);
            }

            if (spikePrefab != null)
            {
                Vector3 spawnPos = startSpawnPos + new Vector3(direction * (spikeSpacing * i), 0f, 0f);
                previousSpike = Instantiate(spikePrefab, spawnPos, Quaternion.identity);
                activeLocalEffects.RemoveAll(fx => fx == null);
                activeLocalEffects.Add(previousSpike);
            // ⭐ [데미지 전달] SpikePillar 스크립트에 public int damage; 변수가 있다면 아래 주석(//)을 푸세요!
            // SpikePillar pillarScript = previousSpike.GetComponent<SpikePillar>();
            // if (pillarScript != null) pillarScript.damage = spikeDamage;
            }

            if (i < spikeCount)
                yield return new WaitForSeconds(waveDelay);
        }

        if (currentState != BossState.Hidden && currentState != BossState.Dead)
        {
            yield return new WaitForSeconds(0.5f);
        }

        if (previousSpike != null)
        {
            var pillar = previousSpike.GetComponent<SpikePillar>();
            if (pillar != null)
                pillar.SinkAndDestroy();
            else
                Destroy(previousSpike);
        }

        if (currentState == BossState.Hidden || currentState == BossState.Dead)
            yield break;
        yield return new WaitForSeconds(spikeEndDelay);
        if (currentState != BossState.Hidden && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient))
            ChangeState(BossState.Idle);
    }
}
