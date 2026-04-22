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
    public float attackRange = 2f;    // 접근 정지 거리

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
    public LayerMask playerLayer;
    private float attackTimer = 0f;

    [Header("투사체(파이어볼) 기본 공격 설정")]
    public string fireballPrefabName = "BossFireball"; // 파이어볼 프리팹 이름 (Resources 폴더)
    public float basicAttackCooldown = 3f;             // 파이어볼 던지기 쿨타임
    public float basicAttackRange = 10f;               // 파이어볼을 쏘기 시작할 사거리
    public string basicAttackAnimName = "boss3_Attack"; // 공격 애니메이션
    public Transform fireballSpawnPoint;               // 파이어볼 생성 위치 (손 끝 등)
    private float basicAttackTimer = 0f;

    private enum BossState { Idle, Patrol, Attack, Dead }
    private BossState currentState;

    private float startPosX;
    private bool isMovingRight = true;
    private float idleTimer = 0f;
    private bool isBound = false;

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
    }

    void Update()
    {
        if (currentState == BossState.Dead || isBound) return;
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        Transform targetPlayer = GetTargetPlayerInRoom();

        if (targetPlayer == null)
        {
            if (currentState != BossState.Attack)
            {
                if (currentState != BossState.Idle)
                {
                    ChangeState(BossState.Idle);
                }
                return;
            }
        }

        // 공격 쿨타임 계산 및 공격 실행
        if (currentState != BossState.Attack && targetPlayer != null)
        {
            attackTimer += Time.deltaTime;
            basicAttackTimer += Time.deltaTime;

            // 1. 특수기 우선
            if (attackTimer >= attackCooldown)
            {
                ExecuteSpikeWaveAttack();
                return;
            }
            // 2. 기본기(파이어볼) 실행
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

        if (currentState == BossState.Patrol)
        {
            UpdatePatrol(targetPlayer);
        }
        else if (currentState == BossState.Idle)
        {
            UpdateIdle(targetPlayer);
        }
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

                    bool isInsideX = playerPos.x >= roomCenter.position.x - halfWidth && playerPos.x <= roomCenter.position.x + halfWidth;
                    bool isInsideY = playerPos.y >= roomCenter.position.y - halfHeight && playerPos.y <= roomCenter.position.y + halfHeight;

                    if (!isInsideX || !isInsideY) continue;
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
        if (targetPlayer != null)
        {
            ChangeState(BossState.Patrol);
        }
    }

    // ==========================================
    // 🔥 파이어볼 기본 공격 로직
    // ==========================================
    private void ExecuteBasicAttack(Transform target)
    {
        basicAttackTimer = 0f;

        // 플레이어를 향해 뒤돌아보기
        if (target.position.x < transform.position.x && isMovingRight) Flip();
        else if (target.position.x > transform.position.x && !isMovingRight) Flip();

        Vector3 targetPos = target.position;

        if (PhotonNetwork.IsConnected)
            photonView.RPC("SyncBasicAttack", RpcTarget.All, targetPos);
        else
            SyncBasicAttack(targetPos);
    }

    [PunRPC]
    private void SyncBasicAttack(Vector3 targetPos)
    {
        ChangeState(BossState.Attack);
        StartCoroutine(BasicAttackRoutine(targetPos));
    }

    private IEnumerator BasicAttackRoutine(Vector3 targetPos)
    {
        if (animator != null) animator.Play(basicAttackAnimName);

        yield return new WaitForSeconds(0.4f);

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            Vector3 spawnPos = fireballSpawnPoint != null ? fireballSpawnPoint.position : transform.position;

            // Resources 폴더에 있는 파이어볼 프리팹 생성
            GameObject fireball = PhotonNetwork.Instantiate(fireballPrefabName, spawnPos, Quaternion.identity);

            BossFireball fbScript = fireball.GetComponent<BossFireball>();
            if (fbScript != null)
            {
                // 파이어볼에게 목표 지점으로 날아가라고 RPC 명령
                fbScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
            }
        }

        yield return new WaitForSeconds(0.6f);

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            ChangeState(BossState.Idle);
    }

    // ==========================================
    // 💥 파도타기 특수 공격 로직
    // ==========================================
    private void ExecuteSpikeWaveAttack()
    {
        attackTimer = 0f;
        Transform closestPlayer = GetTargetPlayerInRoom();

        float attackDirection = 1f;
        if (closestPlayer != null)
        {
            if (closestPlayer.position.x < transform.position.x)
            {
                attackDirection = -1f;
                if (isMovingRight) Flip();
            }
            else
            {
                attackDirection = 1f;
                if (!isMovingRight) Flip();
            }
        }
        else
        {
            attackDirection = isMovingRight ? 1f : -1f;
        }

        if (PhotonNetwork.IsConnected)
            photonView.RPC("SyncSpikeWave", RpcTarget.All, attackDirection);
        else
            SyncSpikeWave(attackDirection);
    }

    [PunRPC]
    private void SyncSpikeWave(float direction)
    {
        ChangeState(BossState.Attack);
        StartCoroutine(SpikeWaveRoutine(direction));
    }

    private IEnumerator SpikeWaveRoutine(float direction)
    {
        if (animator != null) animator.Play(idleAnimName); // 공격 중엔 제자리 정지

        yield return new WaitForSeconds(0.5f);

        Vector3 startSpawnPos = transform.position;
        startSpawnPos.y -= 0.5f;

        GameObject previousSpike = null;

        for (int i = 1; i <= spikeCount; i++)
        {
            if (previousSpike != null) previousSpike.GetComponent<SpikePillar>().SinkAndDestroy();

            if (spikePrefab != null)
            {
                Vector3 spawnPos = startSpawnPos + new Vector3(direction * (spikeSpacing * i), 0f, 0f);
                previousSpike = Instantiate(spikePrefab, spawnPos, Quaternion.identity);
            }

            if (i < spikeCount) yield return new WaitForSeconds(waveDelay);
        }

        yield return new WaitForSeconds(0.5f);
        if (previousSpike != null) previousSpike.GetComponent<SpikePillar>().SinkAndDestroy();
        yield return new WaitForSeconds(0.5f);

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) ChangeState(BossState.Idle);
    }

    // ==========================================
    // 상태 변경 및 동기화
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

        if (animator != null && currentState != BossState.Dead)
        {
            if (currentState == BossState.Idle)
            {
                animator.Play(idleAnimName);
                idleTimer = 0f;
            }
            else if (currentState == BossState.Patrol)
            {
                animator.Play(walkAnimName);
            }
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

    public void ApplyBind(float duration, Vector3 exactPos)
    {
        if (currentState == BossState.Dead) return;
        StartCoroutine(BindRoutine(duration));
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;
        if (animator != null) animator.speed = 0f;
        yield return new WaitForSeconds(duration);
        isBound = false;
        if (animator != null) animator.speed = 1f;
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
        Debug.Log($"보스가 데미지를 입었습니다! 현재 체력: {currentHp}/{maxHp}");

        if (currentHp <= maxHp / 2 && !hasSpawnedMonsters)
        {
            SpawnMonsters();
        }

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
        if (animator != null) animator.speed = 1f;

        Collider2D bossCollider = GetComponent<Collider2D>();
        if (bossCollider != null) bossCollider.enabled = false;

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            Invoke("DestroyBossOnNetwork", 1f);
        }
    }

    private void DestroyBossOnNetwork()
    {
        if (gameObject != null) PhotonNetwork.Destroy(gameObject);
    }

    private void OnDrawGizmos()
    {
        if (roomCenter != null)
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
            Gizmos.DrawWireCube(roomCenter.position, roomSize);
            Gizmos.color = new Color(1f, 0f, 0f, 0.1f);
            Gizmos.DrawCube(roomCenter.position, roomSize);
        }
    }
}