using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BossBehavior : MonoBehaviourPun
{
    [Header("체력 설정")]
    public int maxHp = 100;
    private int currentHp;

    [Header("이동 및 순찰 설정")]
    public float moveSpeed = 3f;      // 평상시 순찰 속도
    public float idleDuration = 2f;   // 끝에 도달했을 때 대기 시간

    // ⭐ 보스방 범위를 사각형(Box)으로 지정하도록 변경되었습니다.
    [Header("보스방 범위 설정 (사각형)")]
    [Tooltip("보스방의 중심이 될 빈 오브젝트를 넣으세요.")]
    public Transform roomCenter;
    [Tooltip("보스방의 가로(X), 세로(Y) 크기를 설정하세요.")]
    public Vector2 roomSize = new Vector2(20f, 10f);

    [Header("추적(Aggro) 설정")]
    public float chaseSpeed = 5f;     // 플레이어를 쫓아갈 때의 달리기 속도
    public float attackRange = 2f;    // 플레이어와 너무 가까워지면 멈춰서는 거리 (부들거림 방지)

    [Header("애니메이션 이름")]
    public string walkAnimName = "boss3_run";
    public string idleAnimName = "boss3_Idle";
    public string attackAnimName = "boss3_Attack";

    [Header("몬스터 소환 설정")]
    public string monsterPrefabName = "monster";
    public float spawnDistance = 1.5f;
    private bool hasSpawnedMonsters = false;

    [Header("파도타기 공격 설정")]
    public GameObject spikePrefab;
    public float attackCooldown = 6f;
    public int spikeCount = 6;
    public float spikeSpacing = 1.5f;
    public float waveDelay = 0.15f;
    public LayerMask playerLayer;

    private float attackTimer = 0f;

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

        // 방 안에 플레이어가 없을 때의 처리 (완전 정지)
        if (targetPlayer == null)
        {
            if (currentState != BossState.Attack)
            {
                if (currentState != BossState.Idle)
                {
                    ChangeState(BossState.Idle);
                }
                return; // 플레이어가 없으면 이동 및 타이머 로직을 멈춥니다.
            }
        }

        // 패턴 쿨타임은 공격 상태가 아닐 때만 흘러갑니다.
        if (currentState != BossState.Attack)
        {
            attackTimer += Time.deltaTime;
            if (attackTimer >= attackCooldown)
            {
                ExecuteSpikeWaveAttack();
                return; // 공격을 시작하면 이동 로직 스킵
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

    // ⭐ 사각형 범위(X, Y) 안에 있는 가장 가까운 플레이어를 찾는 함수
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

                // 플레이어가 사각형(방) 범위 안에 완벽히 들어와 있는지 검사합니다.
                if (roomCenter != null)
                {
                    float halfWidth = roomSize.x / 2f;
                    float halfHeight = roomSize.y / 2f;

                    bool isInsideX = playerPos.x >= roomCenter.position.x - halfWidth && playerPos.x <= roomCenter.position.x + halfWidth;
                    bool isInsideY = playerPos.y >= roomCenter.position.y - halfHeight && playerPos.y <= roomCenter.position.y + halfHeight;

                    // X축이나 Y축 중 하나라도 범위를 벗어나면 타겟에서 제외
                    if (!isInsideX || !isInsideY)
                    {
                        continue;
                    }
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

        // 너무 가까우면 제자리에 멈춤 (겹쳐서 부들거리는 현상 방지)
        if (distanceToPlayer <= attackRange)
        {
            return;
        }

        // 플레이어 방향으로 쫓아갑니다! (Chase)
        if (targetPlayer.position.x > transform.position.x)
        {
            if (!isMovingRight) Flip(); // 오른쪽으로 방향 틀기
            transform.Translate(Vector3.right * chaseSpeed * Time.deltaTime, Space.World);
        }
        else
        {
            if (isMovingRight) Flip(); // 왼쪽으로 방향 틀기
            transform.Translate(Vector3.left * chaseSpeed * Time.deltaTime, Space.World);
        }

        // 보스가 사각형 범위를 벗어나지 않도록 강제 고정
        ClampPositionToRoom();
    }

    // 보스가 벽을 뚫고 나가지 못하게 위치를 사각형 내부로 제한하는 함수
    private void ClampPositionToRoom()
    {
        if (roomCenter != null)
        {
            Vector3 clampedPos = transform.position;
            float halfWidth = roomSize.x / 2f;

            // 좌우 이동 제한
            clampedPos.x = Mathf.Clamp(clampedPos.x, roomCenter.position.x - halfWidth, roomCenter.position.x + halfWidth);
            transform.position = clampedPos;
        }
    }

    private void UpdateIdle(Transform targetPlayer)
    {
        // 방 안에 플레이어가 감지되면 즉시 추적(Patrol) 상태로 전환합니다.
        if (targetPlayer != null)
        {
            ChangeState(BossState.Patrol);
        }
    }

    // ==========================================
    // 🌊 가시 파도타기 공격 패턴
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
        if (animator != null) animator.Play(attackAnimName);

        yield return new WaitForSeconds(0.5f);

        Vector3 startSpawnPos = transform.position;
        startSpawnPos.y -= 0.5f;

        GameObject previousSpike = null;

        for (int i = 1; i <= spikeCount; i++)
        {
            if (previousSpike != null)
            {
                previousSpike.GetComponent<SpikePillar>().SinkAndDestroy();
            }

            if (spikePrefab != null)
            {
                Vector3 spawnPos = startSpawnPos + new Vector3(direction * (spikeSpacing * i), 0f, 0f);
                previousSpike = Instantiate(spikePrefab, spawnPos, Quaternion.identity);
            }

            if (i < spikeCount)
            {
                yield return new WaitForSeconds(waveDelay);
            }
        }

        yield return new WaitForSeconds(0.5f);

        if (previousSpike != null)
        {
            previousSpike.GetComponent<SpikePillar>().SinkAndDestroy();
        }

        yield return new WaitForSeconds(0.5f);

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            ChangeState(BossState.Idle);
        }
    }
    // ==========================================

    private void ChangeState(BossState newState)
    {
        if (PhotonNetwork.IsConnected)
        {
            photonView.RPC("SyncChangeState", RpcTarget.All, (int)newState);
        }
        else
        {
            SyncChangeState((int)newState);
        }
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
        if (PhotonNetwork.IsConnected)
        {
            photonView.RPC("SyncFlip", RpcTarget.All);
        }
        else
        {
            SyncFlip();
        }
    }

    [PunRPC]
    private void SyncFlip()
    {
        isMovingRight = !isMovingRight;

        if (isMovingRight)
        {
            transform.rotation = Quaternion.Euler(0, 0, 0);
        }
        else
        {
            transform.rotation = Quaternion.Euler(0, 180, 0);
        }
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

        if (PhotonNetwork.IsConnected)
        {
            photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        }
        else
        {
            SyncTakeDamage(damage);
        }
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

        if (currentHp <= 0)
        {
            Die();
        }
    }

    private void SpawnMonsters()
    {
        hasSpawnedMonsters = true;
        Debug.Log("보스 체력이 절반 이하입니다! 부하 몬스터를 소환합니다.");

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
        Debug.Log("보스가 쓰러졌습니다!");
        currentState = BossState.Dead;

        if (animator != null) animator.speed = 1f;

        Collider2D bossCollider = GetComponent<Collider2D>();
        if (bossCollider != null)
        {
            bossCollider.enabled = false;
        }

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            Invoke("DestroyBossOnNetwork", 1f);
        }
    }

    private void DestroyBossOnNetwork()
    {
        if (gameObject != null)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    // ⭐ 유니티 에디터에서 사각형 보스방 범위를 시각적으로 보여주는 기능
    private void OnDrawGizmos()
    {
        if (roomCenter != null)
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.5f); // 빨간색 테두리
            Gizmos.DrawWireCube(roomCenter.position, roomSize);

            Gizmos.color = new Color(1f, 0f, 0f, 0.1f); // 살짝 투명한 내부
            Gizmos.DrawCube(roomCenter.position, roomSize);
        }
    }
}