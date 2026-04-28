using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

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

    [Header("몬스터 소환 설정 (오크통 연출)")]
    [Tooltip("던질 오크통 프리팹 이름 (Resources 폴더에 있어야 함)")]
    public string barrelPrefabName = "Barrel";
    public string monsterPrefabName = "monster";

    [Tooltip("⭐ 오크통들이 각각 처음 나타날(출발할) 위치들 (목표 위치와 개수를 똑같이 맞추는 것이 좋습니다)")]
    public Transform[] barrelSpawnOrigins; // ⭐ 여러 개의 출발 위치를 담는 배열로 변경!

    [Tooltip("오크통이 날아갈(몬스터가 스폰될) 특정 위치들")]
    public Transform[] monsterSpawnPoints;

    [Tooltip("만약 위 스폰 위치들이 비어있을 경우, 보스 주변에 던질 때의 기본 간격")]
    public float spawnDistance = 1.5f;

    private bool hasSpawnedMonsters = false;
    private int expectedMonsterCount = 0;
    private List<GameObject> spawnedMonstersList = new List<GameObject>();

    [Header("페이즈 전환(의자) 연출 설정")]
    public string chairObjectName = "BossChair";
    public Sprite phase2ChairSprite;
    public Sprite originalChairSprite;
    private SpriteRenderer actualChairRenderer;

    [Header("가시 파도타기 공격 설정 (특수기)")]
    public GameObject spikePrefab;
    public float attackCooldown = 6f;
    public int spikeCount = 6;
    public float spikeSpacing = 1.5f;
    public float waveDelay = 0.15f;
    public float spikeEndDelay = 1.0f;
    private float attackTimer = 0f;

    [Header("투사체(파이어볼) 기본 공격 설정")]
    public string fireballPrefabName = "BossFireball";
    public float basicAttackCooldown = 3f;
    public float basicAttackRange = 15f;
    public Transform fireballSpawnPoint;
    public float fireballSpawnDelay = 0.5f;
    public float attackEndDelay = 1.0f;
    private float basicAttackTimer = 0f;

    private enum BossState { Idle, Patrol, Attack, Dead, Hidden }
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

        if (!string.IsNullOrEmpty(chairObjectName))
        {
            GameObject chairObj = GameObject.Find(chairObjectName);
            if (chairObj != null)
            {
                actualChairRenderer = chairObj.GetComponent<SpriteRenderer>();
            }
            else
            {
                Debug.LogWarning($"⚠️ [보스] '{chairObjectName}' 이름을 가진 의자를 맵에서 찾을 수 없습니다!");
            }
        }

        Collider2D[] myColliders = GetComponents<Collider2D>();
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
        if (currentState == BossState.Dead || currentState == BossState.Hidden || isBound) return;
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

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

        if (distanceToPlayer <= attackRange)
        {
            ChangeState(BossState.Idle);
            return;
        }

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
            float distanceToPlayer = Mathf.Abs(targetPlayer.position.x - transform.position.x);
            if (distanceToPlayer > attackRange + 0.1f)
            {
                ChangeState(BossState.Patrol);
            }
        }
    }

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
        if (currentState == BossState.Hidden || currentState == BossState.Dead) return;
        ChangeState(BossState.Attack);
        StartCoroutine(BasicAttackRoutine(targetPos));
    }

    private IEnumerator BasicAttackRoutine(Vector3 targetPos)
    {
        if (animator != null) animator.Play(attackAnimName);
        yield return new WaitForSeconds(fireballSpawnDelay);
        if (currentState == BossState.Hidden || currentState == BossState.Dead) yield break;

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            try
            {
                Vector3 spawnPos = fireballSpawnPoint != null ? fireballSpawnPoint.position : transform.position;
                GameObject fireball = PhotonNetwork.Instantiate(fireballPrefabName, spawnPos, Quaternion.identity);
                BossFireball fbScript = fireball.GetComponent<BossFireball>();
                if (fbScript != null) fbScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
            }
            catch (System.Exception e) { Debug.LogError($"🚨 파이어볼 생성 에러: {e.Message}"); }
        }

        yield return new WaitForSeconds(attackEndDelay);
        if (currentState != BossState.Hidden && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)) ChangeState(BossState.Idle);
    }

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
        if (currentState == BossState.Hidden || currentState == BossState.Dead) return;
        ChangeState(BossState.Attack);
        StartCoroutine(SpikeWaveRoutine(direction));
    }

    private IEnumerator SpikeWaveRoutine(float direction)
    {
        if (animator != null) animator.Play(attackAnimName);
        yield return new WaitForSeconds(0.5f);
        if (currentState == BossState.Hidden || currentState == BossState.Dead) yield break;

        Vector3 startSpawnPos = transform.position;
        startSpawnPos.y -= 0.5f;
        GameObject previousSpike = null;

        for (int i = 1; i <= spikeCount; i++)
        {
            if (currentState == BossState.Hidden || currentState == BossState.Dead) yield break;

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

        yield return new WaitForSeconds(spikeEndDelay);
        if (currentState != BossState.Hidden && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)) ChangeState(BossState.Idle);
    }

    private void ChangeState(BossState newState)
    {
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncChangeState", RpcTarget.All, (int)newState);
        else SyncChangeState((int)newState);
    }

    [PunRPC]
    private void SyncChangeState(int stateIndex)
    {
        currentState = (BossState)stateIndex;

        if (currentState == BossState.Attack || currentState == BossState.Idle || currentState == BossState.Hidden)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
        }

        if (animator != null && currentState != BossState.Dead && currentState != BossState.Hidden)
        {
            if (currentState == BossState.Idle) animator.Play(idleAnimName);
            else if (currentState == BossState.Patrol) animator.Play(walkAnimName);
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
        if (currentState == BossState.Dead || currentState == BossState.Hidden) return;
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        else SyncTakeDamage(damage);
    }

    [PunRPC]
    private void SyncTakeDamage(int damage)
    {
        if (currentState == BossState.Dead || currentState == BossState.Hidden) return;

        currentHp -= damage;

        if (currentHp <= 0)
        {
            Die();
            return;
        }

        if (currentHp <= maxHp / 2 && !hasSpawnedMonsters)
        {
            hasSpawnedMonsters = true;
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All);
            }
        }
    }

    // ==========================================
    // 💥 오크통 던지기 & 몬스터 소환 로직 (다중 출발 위치 지원)
    // ==========================================
    [PunRPC]
    private void SyncHideAndSpawn()
    {
        ChangeState(BossState.Hidden);

        if (actualChairRenderer != null && phase2ChairSprite != null)
        {
            actualChairRenderer.sprite = phase2ChairSprite;
        }

        SpriteRenderer[] srs = GetComponentsInChildren<SpriteRenderer>();
        foreach (var sr in srs) sr.enabled = false;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            StartCoroutine(ThrowBarrelsAndWaitRoutine());
        }
    }

    private IEnumerator ThrowBarrelsAndWaitRoutine()
    {
        spawnedMonstersList.Clear();
        expectedMonsterCount = 0;

        // ⭐ 목표 지점이 설정되어 있는 경우
        if (monsterSpawnPoints != null && monsterSpawnPoints.Length > 0)
        {
            expectedMonsterCount = monsterSpawnPoints.Length;

            for (int i = 0; i < monsterSpawnPoints.Length; i++)
            {
                Transform targetPoint = monsterSpawnPoints[i];
                if (targetPoint != null)
                {
                    // 출발 위치 결정 (현재 인덱스에 맞는 출발 지점이 있다면 사용, 없으면 보스 위치 사용)
                    Vector3 spawnOrigin = transform.position;
                    spawnOrigin.y += 1f; // 기본 출발 위치는 보스 살짝 위

                    if (barrelSpawnOrigins != null && i < barrelSpawnOrigins.Length && barrelSpawnOrigins[i] != null)
                    {
                        spawnOrigin = barrelSpawnOrigins[i].position; // 배열에 지정된 각자의 출발 지점 사용!
                    }

                    // 오크통 생성
                    GameObject barrelObj = PhotonNetwork.Instantiate(barrelPrefabName, spawnOrigin, Quaternion.identity);
                    BarrelProjectile barrelScript = barrelObj.GetComponent<BarrelProjectile>();

                    if (barrelScript != null)
                    {
                        // 오크통아 목표 지점으로 날아가라!
                        barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, targetPoint.position);
                    }
                }
            }
        }
        // 목표 지점이 없는 경우 (예비용: 보스 근처에 던짐)
        else
        {
            expectedMonsterCount = 3;
            float direction = isMovingRight ? 1f : -1f;
            Vector3 defaultOrigin = transform.position;
            defaultOrigin.y += 1f;

            for (int i = 1; i <= 3; i++)
            {
                Vector3 targetPos = transform.position + new Vector3(direction * (spawnDistance * i), 0f, 0f);

                GameObject barrelObj = PhotonNetwork.Instantiate(barrelPrefabName, defaultOrigin, Quaternion.identity);
                BarrelProjectile barrelScript = barrelObj.GetComponent<BarrelProjectile>();

                if (barrelScript != null)
                {
                    barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, targetPos);
                }
            }
        }

        while (spawnedMonstersList.Count < expectedMonsterCount)
        {
            yield return new WaitForSeconds(0.1f);
        }

        while (true)
        {
            bool allDead = true;
            foreach (var mob in spawnedMonstersList)
            {
                if (mob != null)
                {
                    allDead = false;
                    break;
                }
            }

            if (allDead) break;
            yield return new WaitForSeconds(0.5f);
        }

        photonView.RPC("SyncReappear", RpcTarget.All);
    }

    public void AddSpawnedMonster(GameObject mob)
    {
        if (mob != null)
        {
            spawnedMonstersList.Add(mob);
        }
    }

    [PunRPC]
    private void SyncReappear()
    {
        if (actualChairRenderer != null && originalChairSprite != null)
        {
            actualChairRenderer.sprite = originalChairSprite;
        }

        SpriteRenderer[] srs = GetComponentsInChildren<SpriteRenderer>();
        foreach (var sr in srs) sr.enabled = true;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.simulated = true;

        ChangeState(BossState.Idle);
    }
    // ==========================================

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

    private void OnDrawGizmos()
    {
        if (roomCenter != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(roomCenter.position, new Vector3(roomSize.x, roomSize.y, 0));
            Gizmos.color = new Color(1f, 0f, 0f, 0.15f);
            Gizmos.DrawCube(roomCenter.position, new Vector3(roomSize.x, roomSize.y, 0));
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(roomCenter.position, 0.3f);
        }
    }
}