using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class BossBehavior : MonoBehaviourPun
{
    [Header("체력 설정")]
    public int maxHp = 100;
    public int currentHp; // ⭐ 타워가 볼 수 있게 public 유지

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
    public string barrelPrefabName = "Barrel";
    public string monsterPrefabName = "monster";
    public Transform[] barrelSpawnOrigins;
    public Transform[] monsterSpawnPoints;
    public float spawnDistance = 1.5f;

    private bool hasSpawnedMonsters = false;
    private bool hasSpawnedMonsters30 = false;
    private int expectedMonsterCount = 0;
    private List<GameObject> spawnedMonstersList = new List<GameObject>();

    [Header("3페이즈 타워 소환 설정")]
    [Tooltip("30% 페이즈에 소환할 타워 프리팹 이름")]
    public string towerPrefabName = "BossTower";
    [Tooltip("타워가 생성될 특정 위치들 (빈 오브젝트 2개 권장)")]
    public Transform[] towerSpawnPoints;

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

    [Header("2페이즈 전용: 마법진 화살 공격")]
    public GameObject magicCirclePrefab;
    public string magicArrowPrefabName = "MagicArrow";
    public Vector3 magicCircleOffset = new Vector3(0, 2.5f, 0);
    public int magicArrowCount = 8;
    public float magicArrowDelay = 0.2f;
    public float magicCircleCooldown = 8f;
    private float magicCircleTimer = 0f;

    [Header("2페이즈 전용: 플레이어 추적 낙하 공격")]
    public GameObject skyMagicCirclePrefab;
    public string fallingSpherePrefabName = "FallingSphere";
    public float skyCircleHeight = 6.0f;
    public float sphereDropCooldown = 10.0f;
    private float sphereDropTimer = 0f;

    private enum BossState { Idle, Patrol, Attack, Dead, Hidden }
    private BossState currentState;

    private float startPosX;
    private bool isMovingRight = true;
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
            if (chairObj != null) actualChairRenderer = chairObj.GetComponent<SpriteRenderer>();
        }

        Collider2D[] myColliders = GetComponents<Collider2D>();
        GameObject[] bossGrounds = GameObject.FindGameObjectsWithTag("bossGround");
        foreach (GameObject bg in bossGrounds)
        {
            Collider2D[] bgColliders = bg.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D bgCol in bgColliders) Physics2D.IgnoreCollision(myCol, bgCol, true);
            }
        }

        GameObject[] oneWayGrounds = GameObject.FindGameObjectsWithTag("OneWay");
        foreach (GameObject ow in oneWayGrounds)
        {
            Collider2D[] owColliders = ow.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D owCol in owColliders) Physics2D.IgnoreCollision(myCol, owCol, true);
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
            if (stuckTimer > 8f)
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

        if (hasSpawnedMonsters && currentState != BossState.Dead)
        {
            sphereDropTimer += Time.deltaTime;
            if (sphereDropTimer >= sphereDropCooldown)
            {
                sphereDropTimer = 0f;
                ExecuteSkyDropAttack(targetPlayer);
            }
        }

        if (currentState != BossState.Attack && targetPlayer != null)
        {
            attackTimer += Time.deltaTime;
            basicAttackTimer += Time.deltaTime;

            if (hasSpawnedMonsters)
            {
                magicCircleTimer += Time.deltaTime;
            }

            if (hasSpawnedMonsters && magicCircleTimer >= magicCircleCooldown)
            {
                ExecuteMagicCircleAttack();
                return;
            }
            else if (attackTimer >= attackCooldown)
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

    private void ExecuteSkyDropAttack(Transform targetPlayer)
    {
        Vector3 targetPos = targetPlayer.position;
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncSkyDropAttack", RpcTarget.All, targetPos);
        else SyncSkyDropAttack(targetPos);
    }

    [PunRPC]
    private void SyncSkyDropAttack(Vector3 targetPos)
    {
        if (currentState == BossState.Hidden || currentState == BossState.Dead) return;
        StartCoroutine(SkyDropRoutine(targetPos));
    }

    private IEnumerator SkyDropRoutine(Vector3 targetPos)
    {
        Vector3 spawnPos = targetPos;
        spawnPos.y += skyCircleHeight;

        GameObject skyCircle = null;
        if (skyMagicCirclePrefab != null) skyCircle = Instantiate(skyMagicCirclePrefab, spawnPos, Quaternion.identity);

        yield return new WaitForSeconds(1.5f);

        if (currentState == BossState.Hidden || currentState == BossState.Dead)
        {
            if (skyCircle != null) Destroy(skyCircle);
            yield break;
        }

        if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
        {
            PhotonNetwork.Instantiate(fallingSpherePrefabName, spawnPos, Quaternion.identity);
        }

        yield return new WaitForSeconds(0.5f);
        if (skyCircle != null) Destroy(skyCircle);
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

    // ⭐ 떨림 방지 완벽 해결: 사거리 바깥으로 확실히 멀어져야만 다시 쫓아가도록 수정했습니다!
    private void UpdateIdle(Transform targetPlayer)
    {
        if (targetPlayer != null)
        {
            float distanceToPlayer = Mathf.Abs(targetPlayer.position.x - transform.position.x);
            // 거리가 attackRange + 0.1f 보다 멀어졌을 때만 다시 걷기(Patrol) 시작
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
            if (target.position.x < transform.position.x && isMovingRight) Flip();
            else if (target.position.x > transform.position.x && !isMovingRight) Flip();
        }

        if (PhotonNetwork.IsConnected) photonView.RPC("SyncMagicCircleAttack", RpcTarget.All);
        else SyncMagicCircleAttack();
    }

    [PunRPC]
    private void SyncMagicCircleAttack()
    {
        if (currentState == BossState.Hidden || currentState == BossState.Dead) return;

        ChangeState(BossState.Attack);
        StartCoroutine(MagicCircleRoutine());
    }

    private IEnumerator MagicCircleRoutine()
    {
        if (animator != null) animator.Play(idleAnimName);

        GameObject magicCircle = null;
        if (magicCirclePrefab != null)
        {
            Vector3 spawnPos = transform.position + magicCircleOffset;
            magicCircle = Instantiate(magicCirclePrefab, spawnPos, Quaternion.identity);
            magicCircle.transform.SetParent(transform);
        }

        yield return new WaitForSeconds(1.0f);

        if (currentState == BossState.Hidden || currentState == BossState.Dead)
        {
            if (magicCircle != null) Destroy(magicCircle);
            yield break;
        }

        for (int i = 0; i < magicArrowCount; i++)
        {
            if (currentState == BossState.Hidden || currentState == BossState.Dead) break;

            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                Transform targetPlayer = GetTargetPlayerInRoom();
                if (targetPlayer != null)
                {
                    Vector3 arrowSpawnPos = magicCircle != null ? magicCircle.transform.position : transform.position + magicCircleOffset;
                    Vector3 groundTargetPos = targetPlayer.position;
                    groundTargetPos.y -= 1.5f;

                    float spreadDistance = 2.0f;
                    FireSingleArrow(arrowSpawnPos, groundTargetPos);
                    Vector3 targetUp = groundTargetPos; targetUp.y += spreadDistance;
                    FireSingleArrow(arrowSpawnPos, targetUp);
                    Vector3 targetDown = groundTargetPos; targetDown.y -= spreadDistance;
                    FireSingleArrow(arrowSpawnPos, targetDown);
                }
            }
            yield return new WaitForSeconds(magicArrowDelay);
        }

        yield return new WaitForSeconds(0.5f);
        if (magicCircle != null) Destroy(magicCircle);

        if (currentState != BossState.Hidden && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient))
            ChangeState(BossState.Idle);
    }

    private void FireSingleArrow(Vector3 spawnPos, Vector3 targetPos)
    {
        GameObject arrow = PhotonNetwork.Instantiate(magicArrowPrefabName, spawnPos, Quaternion.identity);
        MagicArrow arrowScript = arrow.GetComponent<MagicArrow>();
        if (arrowScript != null) arrowScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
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
            Vector3 spawnPos = fireballSpawnPoint != null ? fireballSpawnPoint.position : transform.position;
            GameObject fireball = PhotonNetwork.Instantiate(fireballPrefabName, spawnPos, Quaternion.identity);
            BossFireball fbScript = fireball.GetComponent<BossFireball>();
            if (fbScript != null) fbScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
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

        if (currentHp <= maxHp * 0.7f && !hasSpawnedMonsters)
        {
            hasSpawnedMonsters = true;
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All, false);
            }
        }
        else if (currentHp <= maxHp * 0.3f && !hasSpawnedMonsters30)
        {
            hasSpawnedMonsters30 = true;
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All, true);
            }
        }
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
        foreach (var sr in srs) sr.enabled = false;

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
            Debug.Log("🗼 [3페이즈] 체력 30% 도달! 타워를 즉시 소환합니다!");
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
                Debug.Log("⚠️ 지정된 위치가 없어 기본 위치(양옆)에 타워를 강제 생성합니다!");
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
                    if (barrelScript != null) barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, targetPoint.position);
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
                Vector3 targetPos = transform.position + new Vector3(direction * (spawnDistance * i), 0f, 0f);
                GameObject barrelObj = PhotonNetwork.Instantiate(barrelPrefabName, defaultOrigin, Quaternion.identity);
                BarrelProjectile barrelScript = barrelObj.GetComponent<BarrelProjectile>();
                if (barrelScript != null) barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, targetPos);
            }
        }

        float emergencyTimer = 0f;
        while (spawnedMonstersList.Count < expectedMonsterCount)
        {
            emergencyTimer += 0.1f;
            if (emergencyTimer > 5.0f) break;
            yield return new WaitForSeconds(0.1f);
        }

        emergencyTimer = 0f;
        while (true)
        {
            int aliveCount = 0;
            foreach (var mob in spawnedMonstersList)
            {
                if (mob != null) aliveCount++;
            }

            if (aliveCount == 0) break;

            emergencyTimer += 0.5f;
            if (emergencyTimer > 20.0f)
            {
                Debug.LogWarning("⚠️ 몬스터 사망 지연 버그 감지! 강제로 보스를 부활시킵니다.");
                break;
            }

            yield return new WaitForSeconds(0.5f);
        }

        photonView.RPC("SyncReappear", RpcTarget.All);
    }

    public void AddSpawnedMonster(GameObject mob)
    {
        if (mob != null) spawnedMonstersList.Add(mob);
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

        magicCircleTimer = 0f;
        sphereDropTimer = 0f;
        ChangeState(BossState.Idle);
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

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("bossGround") || collision.gameObject.CompareTag("OneWay"))
        {
            Collider2D[] myColliders = GetComponents<Collider2D>();
            Collider2D[] bgColliders = collision.gameObject.GetComponents<Collider2D>();

            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D bgCol in bgColliders) Physics2D.IgnoreCollision(myCol, bgCol, true);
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

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + magicCircleOffset, 0.5f);
    }
}