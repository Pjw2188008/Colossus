using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BossBehavior : MonoBehaviourPun
{
    [Header("체력 설정")]
    public int maxHp = 100;
    private int currentHp;

    [Header("이동 및 순찰 설정")]
    public float moveSpeed = 3f;
    public float idleDuration = 2f;

    [Header("보스방 범위 설정 (사각형)")]
    public Transform roomCenter;
    public Vector2 roomSize = new Vector2(20f, 10f);

    [Header("추적(Aggro) 설정")]
    public float chaseSpeed = 5f;
    public float attackRange = 2f;

    [Header("애니메이션 이름")]
    public string walkAnimName = "boss3_run";
    public string idleAnimName = "boss3_Idle";
    public string attackAnimName = "boss3_Attack";

    [Header("몬스터 소환 설정")]
    public string monsterPrefabName = "monster";
    public float spawnDistance = 1.5f;
    private bool hasSpawnedMonsters = false;

    [Header("가시 파도타기 공격 설정 (특수기)")]
    public GameObject spikePrefab;
    public float attackCooldown = 6f;
    public int spikeCount = 6;
    public float spikeSpacing = 1.5f;
    public float waveDelay = 0.15f;
    private float attackTimer = 0f;

    [Header("투사체(파이어볼) 기본 공격 설정")]
    public string fireballPrefabName = "BossFireball";
    public float basicAttackCooldown = 3f;
    public float basicAttackRange = 15f;
    public Transform fireballSpawnPoint;
    private float basicAttackTimer = 0f;

    private enum BossState { Idle, Patrol, Attack, Dead }
    private BossState currentState;

    private float startPosX;
    private bool isMovingRight = true;
    private float idleTimer = 0f;
    private bool isBound = false;
    private float stuckTimer = 0f;

    private Animator animator;

    void Start()
    {
        currentHp = maxHp;
        startPosX = transform.position.x;
        animator = GetComponentInChildren<Animator>();

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            ChangeState(BossState.Patrol);
        }

        // ⭐ "bossGround" 및 "OneWay" 태그를 가진 바닥과 충돌을 완벽히 무시하도록 설정합니다.
        Collider2D[] myColliders = GetComponents<Collider2D>();

        // bossGround 태그 무시
        GameObject[] bossGrounds = GameObject.FindGameObjectsWithTag("bossGround");
        foreach (GameObject bg in bossGrounds)
        {
            Collider2D[] bgColliders = bg.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D bgCol in bgColliders)
                {
                    Physics2D.IgnoreCollision(myCol, bgCol, true);
                }
            }
        }

        // OneWay 태그 무시 (추가됨)
        GameObject[] oneWayGrounds = GameObject.FindGameObjectsWithTag("OneWay");
        foreach (GameObject ow in oneWayGrounds)
        {
            Collider2D[] owColliders = ow.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D owCol in owColliders)
                {
                    Physics2D.IgnoreCollision(myCol, owCol, true);
                }
            }
        }
    }

    void Update()
    {
        if (currentState == BossState.Dead || isBound) return;
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        // 보스 공격 상태 고장 방지 안전장치
        if (currentState == BossState.Attack)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > 5f)
            {
                ChangeState(BossState.Idle);
                stuckTimer = 0f;
            }
        }
        else { stuckTimer = 0f; }

        Transform targetPlayer = GetTargetPlayerInRoom();

        if (targetPlayer == null)
        {
            if (currentState != BossState.Attack && currentState != BossState.Idle) ChangeState(BossState.Idle);
            return;
        }

        if (currentState != BossState.Attack && targetPlayer != null)
        {
            attackTimer += Time.deltaTime;
            basicAttackTimer += Time.deltaTime;

            if (attackTimer >= attackCooldown)
            {
                ExecuteSpikeWaveAttack();
                return;
            }
            else if (basicAttackTimer >= basicAttackCooldown)
            {
                float dist = Vector2.Distance(transform.position, targetPlayer.position);
                if (dist <= basicAttackRange)
                {
                    ExecuteBasicAttack(targetPlayer);
                    return;
                }
            }
        }

        if (currentState == BossState.Patrol) UpdatePatrol(targetPlayer);
        else if (currentState == BossState.Idle) UpdateIdle(targetPlayer);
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
                Vector3 playerPos = pc.transform.position;
                if (roomCenter != null)
                {
                    float halfWidth = roomSize.x / 2f;
                    float halfHeight = roomSize.y / 2f;
                    if (playerPos.x < roomCenter.position.x - halfWidth || playerPos.x > roomCenter.position.x + halfWidth) continue;
                    if (playerPos.y < roomCenter.position.y - halfHeight || playerPos.y > roomCenter.position.y + halfHeight) continue;
                }
                float dist = Vector2.Distance(transform.position, playerPos);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = pc.transform;
                }
            }
        }
        return closestPlayer;
    }

    private void UpdatePatrol(Transform targetPlayer)
    {
        if (targetPlayer == null) return;
        float distanceToPlayer = Mathf.Abs(targetPlayer.position.x - transform.position.x);
        if (distanceToPlayer <= attackRange) return;

        if (targetPlayer.position.x > transform.position.x)
        {
            if (!isMovingRight) Flip();
            transform.Translate(Vector3.right * chaseSpeed * Time.deltaTime, Space.World);
        }
        else
        {
            if (isMovingRight) Flip();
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
        if (targetPlayer != null) ChangeState(BossState.Patrol);
    }

    // ==========================================
    // 🔥 파이어볼 공격
    // ==========================================
    private void ExecuteBasicAttack(Transform target)
    {
        basicAttackTimer = 0f;

        if (target.position.x < transform.position.x && isMovingRight) Flip();
        else if (target.position.x > transform.position.x && !isMovingRight) Flip();

        if (PhotonNetwork.IsConnected) photonView.RPC("SyncBasicAttack", RpcTarget.All, target.position);
        else SyncBasicAttack(target.position);
    }

    [PunRPC]
    private void SyncBasicAttack(Vector3 targetPos)
    {
        ChangeState(BossState.Attack);
        StartCoroutine(BasicAttackRoutine(targetPos));
    }

    private IEnumerator BasicAttackRoutine(Vector3 targetPos)
    {
        if (animator != null) animator.Play(idleAnimName);

        yield return new WaitForSeconds(0.4f);

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            // 여기의 try-catch는 안에 yield return이 없기 때문에 문법상 완벽하게 안전합니다.
            try
            {
                Vector3 spawnPos = fireballSpawnPoint != null ? fireballSpawnPoint.position : transform.position;
                GameObject fireball = PhotonNetwork.Instantiate(fireballPrefabName, spawnPos, Quaternion.identity);

                BossFireball fbScript = fireball.GetComponent<BossFireball>();
                if (fbScript != null) fbScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"🚨 파이어볼 생성 에러 (Resources 폴더 확인 요망): {e.Message}");
            }
        }

        yield return new WaitForSeconds(0.6f);

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) ChangeState(BossState.Idle);
    }

    // ==========================================
    // 💥 파도타기 특수 공격 (수정됨: C# 에러 해결)
    // ==========================================
    private void ExecuteSpikeWaveAttack()
    {
        attackTimer = 0f;
        Transform closestPlayer = GetTargetPlayerInRoom();

        float attackDirection = 1f;
        if (closestPlayer != null)
        {
            attackDirection = closestPlayer.position.x < transform.position.x ? -1f : 1f;
            if ((attackDirection == -1f && isMovingRight) || (attackDirection == 1f && !isMovingRight)) Flip();
        }

        if (PhotonNetwork.IsConnected) photonView.RPC("SyncSpikeWave", RpcTarget.All, attackDirection);
        else SyncSpikeWave(attackDirection);
    }

    [PunRPC]
    private void SyncSpikeWave(float direction)
    {
        ChangeState(BossState.Attack);
        StartCoroutine(SpikeWaveRoutine(direction));
    }

    private IEnumerator SpikeWaveRoutine(float direction)
    {
        if (animator != null) animator.Play(idleAnimName);
        yield return new WaitForSeconds(0.5f);

        // ⭐ C# 문법 에러 원인인 try-catch를 걷어내고 if문으로 안전하게 교체했습니다!
        Vector3 startSpawnPos = transform.position;
        startSpawnPos.y -= 0.5f;
        GameObject previousSpike = null;

        for (int i = 1; i <= spikeCount; i++)
        {
            if (previousSpike != null)
            {
                var pillar = previousSpike.GetComponent<SpikePillar>();
                if (pillar != null) pillar.SinkAndDestroy();
                else Destroy(previousSpike);
            }

            if (spikePrefab != null)
            {
                Vector3 spawnPos = startSpawnPos + new Vector3(direction * (spikeSpacing * i), 0f, 0f);
                previousSpike = Instantiate(spikePrefab, spawnPos, Quaternion.identity);
            }

            if (i < spikeCount) yield return new WaitForSeconds(waveDelay);
        }

        yield return new WaitForSeconds(0.5f);

        if (previousSpike != null)
        {
            var pillar = previousSpike.GetComponent<SpikePillar>();
            if (pillar != null) pillar.SinkAndDestroy();
            else Destroy(previousSpike);
        }

        yield return new WaitForSeconds(0.5f);
        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) ChangeState(BossState.Idle);
    }

    // ==========================================
    // 상태 변경 및 공통 로직
    // ==========================================
    private void ChangeState(BossState newState)
    {
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncChangeState", RpcTarget.All, (int)newState);
        else SyncChangeState((int)newState);
    }

    [PunRPC]
    private void SyncChangeState(int stateIndex)
    {
        currentState = (BossState)stateIndex;

        if (currentState == BossState.Attack || currentState == BossState.Idle)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
        }

        if (animator != null && currentState != BossState.Dead)
        {
            if (currentState == BossState.Idle) animator.Play(idleAnimName);
            else if (currentState == BossState.Patrol) animator.Play(walkAnimName);
            else if (currentState == BossState.Attack) animator.Play(idleAnimName);
        }
    }

    private void Flip()
    {
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncFlip", RpcTarget.All);
        else SyncFlip();
    }

    [PunRPC]
    private void SyncFlip()
    {
        isMovingRight = !isMovingRight;
        transform.rotation = isMovingRight ? Quaternion.Euler(0, 0, 0) : Quaternion.Euler(0, 180, 0);
    }

    public void TakeDamage(int damage)
    {
        if (currentState == BossState.Dead) return;
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        else SyncTakeDamage(damage);
    }

    [PunRPC]
    private void SyncTakeDamage(int damage)
    {
        if (currentState == BossState.Dead) return;
        currentHp -= damage;
        if (currentHp <= maxHp / 2 && !hasSpawnedMonsters) SpawnMonsters();
        if (currentHp <= 0) Die();
    }

    private void SpawnMonsters()
    {
        hasSpawnedMonsters = true;
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;
        float direction = isMovingRight ? 1f : -1f;
        for (int i = 1; i <= 3; i++)
        {
            Vector3 spawnPos = transform.position + new Vector3(direction * (spawnDistance * i), 0f, 0f);
            PhotonNetwork.Instantiate(monsterPrefabName, spawnPos, Quaternion.identity);
        }
    }

    private void Die()
    {
        currentState = BossState.Dead;
        Collider2D bossCollider = GetComponent<Collider2D>();
        if (bossCollider != null) bossCollider.enabled = false;
        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) Invoke("DestroyBossOnNetwork", 1f);
    }

    private void DestroyBossOnNetwork() { if (gameObject != null) PhotonNetwork.Destroy(gameObject); }

    public void ApplyBind(float duration, Vector3 exactPos) { StartCoroutine(BindRoutine(duration)); }
    private IEnumerator BindRoutine(float duration) { isBound = true; yield return new WaitForSeconds(duration); isBound = false; }

    // ⭐ 혹시라도 게임 도중에 새로 생긴 bossGround나 OneWay 발판과 닿아도 즉시 통과하도록 추가 방어
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("bossGround") || collision.gameObject.CompareTag("OneWay"))
        {
            Collider2D[] myColliders = GetComponents<Collider2D>();
            Collider2D[] bgColliders = collision.gameObject.GetComponents<Collider2D>();

            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D bgCol in bgColliders)
                {
                    Physics2D.IgnoreCollision(myCol, bgCol, true);
                }
            }
        }
    }
}