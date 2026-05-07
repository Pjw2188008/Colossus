using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

public class BossBehavior : MonoBehaviourPun
{
    [Header("상태 공유 (외부 확인용)")]
    public bool isAsleep = true;

    [Header("체력 설정")]
    public int maxHp = 100;
    public int currentHp;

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
    public string towerPrefabName = "BossTower";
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

    private enum BossState { Idle, Patrol, Attack, Dead, Hidden, Asleep }
    private BossState currentState = BossState.Asleep;

    private Vector3 startPos;
    private bool isMovingRight = true;
    private bool isBound = false;
    private float stuckTimer = 0f;

    private Animator animator;

    private SpriteRenderer[] bossSpriteRenderers;
    private Coroutine hitFlashCoroutine;
    private Color originalColor = Color.white;

    private bool isWaitingForRevive = false;

    void Start()
    {
        isAsleep = true;
        currentHp = maxHp;
        startPos = transform.position;
        animator = GetComponentInChildren<Animator>();

        bossSpriteRenderers = GetComponentsInChildren<SpriteRenderer>();
        if (bossSpriteRenderers.Length > 0)
        {
            originalColor = bossSpriteRenderers[0].color;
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

        MakeBossInvisible(true);
    }

    void Update()
    {
        // ⭐ 1. 방장(MasterClient)이 아니면 연산하지 않음 (가장 먼저 체크)
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        // ⭐ 2. 보스가 아예 시작 전(잠듦)이거나 죽은 상태면 플레이어 사망 여부 무시
        if (currentState == BossState.Asleep || currentState == BossState.Dead) return;

        // ⭐ 3. 플레이어 사망 체크! 
        // (가장 중요: 보스가 투명 상태(Hidden)로 몬스터를 소환했거나, 기절(isBound)해 있어도 무조건 최우선으로 체크해야 함!)
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        bool anyPlayerDeadInRoom = false;

        foreach (PlayerController pc in allPlayers)
        {
            if (pc != null && pc.isDead && IsPosInRoom(pc.transform.position))
            {
                anyPlayerDeadInRoom = true;
                break;
            }
        }

        if (anyPlayerDeadInRoom && !isWaitingForRevive)
        {
            isWaitingForRevive = true;
            photonView.RPC("SyncResetBossRoom", RpcTarget.All);
            return;
        }
        else if (!anyPlayerDeadInRoom && isWaitingForRevive)
        {
            isWaitingForRevive = false;
        }

        if (isWaitingForRevive) return;

        // ⭐ 4. 보스의 행동 정지 상태 체크 
        // (플레이어 사망 체크가 끝난 '이후'에 확인해야 버그가 걸리지 않습니다.)
        if (currentState == BossState.Hidden || isBound) return;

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

    public void WakeUpBoss()
    {
        if (photonView != null) photonView.RPC("SyncWakeUpBoss", RpcTarget.All);
        else SyncWakeUpBoss();
    }

    [PunRPC]
    private void SyncWakeUpBoss()
    {
        if (currentState != BossState.Asleep) return;

        Debug.Log("👹 [보스전 시작] 보스가 잠에서 깨어났습니다!");
        isAsleep = false;
        MakeBossInvisible(false);
        ChangeState(BossState.Idle);
    }

    private void MakeBossInvisible(bool isInvisible)
    {
        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null) sr.enabled = !isInvisible;
            }
        }

        Collider2D bossCollider = GetComponent<Collider2D>();
        if (bossCollider != null) bossCollider.enabled = !isInvisible;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = !isInvisible;
            if (isInvisible) rb.velocity = Vector2.zero;
        }
    }

    // ⭐ 단 0.1초도 기다리지 않고 즉시 보스 초기화 + 모든 캐릭터 즉시 부활 처리
    [PunRPC]
    private void SyncResetBossRoom()
    {
        Debug.Log("🔄 [보스방 리셋] 플레이어 사망! 즉시 보스방 초기화 및 전원 부활을 진행합니다.");

        // === 1. 보스 리셋 ===
        StopAllCoroutines();
        hitFlashCoroutine = null;

        currentHp = maxHp;
        hasSpawnedMonsters = false;
        hasSpawnedMonsters30 = false;
        isBound = false;

        attackTimer = 0f;
        basicAttackTimer = 0f;
        magicCircleTimer = 0f;
        sphereDropTimer = 0f;
        stuckTimer = 0f;

        transform.position = startPos;
        isMovingRight = true;
        transform.rotation = Quaternion.Euler(0, 0, 0);

        if (actualChairRenderer != null && originalChairSprite != null)
        {
            actualChairRenderer.sprite = originalChairSprite;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            foreach (var mob in spawnedMonstersList)
            {
                if (mob != null) PhotonNetwork.Destroy(mob);
            }
            spawnedMonstersList.Clear();

            BossTower[] towers = FindObjectsOfType<BossTower>();
            foreach (var t in towers)
            {
                if (t != null && t.photonView.IsMine) PhotonNetwork.Destroy(t.gameObject);
            }

            BarrelProjectile[] barrels = FindObjectsOfType<BarrelProjectile>();
            foreach (var b in barrels)
            {
                if (b != null && b.photonView.IsMine) PhotonNetwork.Destroy(b.gameObject);
            }
        }

        isAsleep = true;
        ChangeState(BossState.Asleep);
        MakeBossInvisible(true);

        BossStarterBox starterBox = FindObjectOfType<BossStarterBox>();
        if (starterBox != null)
        {
            starterBox.photonView.RPC("SyncResetBox", RpcTarget.All);
        }

        // === 2. 플레이어 전원 즉시 부활 ===
        Vector3 respawnPos = startPos;

        BossPortal portal = FindObjectOfType<BossPortal>();
        if (portal != null && portal.bossRespawnPointObject != null)
        {
            respawnPos = portal.bossRespawnPointObject.transform.position;
        }
        else
        {
            GameObject rp = GameObject.Find("BossRespawnPoint");
            if (rp != null) respawnPos = rp.transform.position;
        }

        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();

        foreach (PlayerController pc in allPlayers)
        {
            if (pc != null)
            {
                // ⭐ 핵심: 내 캐릭터/남의 캐릭터 가리지 않고 "모든 클라이언트"에서 상태를 즉시 '생존'으로 바꿉니다!
                // (내 것만 바꾸면 다른 사람 화면에선 여전히 죽은 걸로 인식해 3초를 기다리게 되는 원인이었습니다)
                pc.isDead = false;
                pc.currentHealth = pc.maxHealth;

                // 시각/물리 엔진 즉시 복구 (전원 공통)
                SpriteRenderer sr = pc.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.enabled = true;
                    sr.color = Color.white; // ⭐ 추가됨: 피격 효과 도중 멈춰서 투명해진 캐릭터의 색상을 완전히(불투명하게) 복구합니다!
                }

                Collider2D col = pc.GetComponent<Collider2D>();
                if (col != null) col.enabled = true;

                Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.simulated = true;
                    rb.velocity = Vector2.zero;
                }

                // ⭐ 실제 위치 이동(순간이동)과 플레이어 자체 타이머 정지는 '내 캐릭터'만 실행 (네트워크 충돌 방지)
                if (pc.photonView.IsMine)
                {
                    pc.StopAllCoroutines();
                    pc.transform.position = respawnPos;
                }
            }
        }
    }

    private bool IsPosInRoom(Vector3 pos)
    {
        if (roomCenter == null) return true;
        float halfWidth = roomSize.x / 2f;
        float halfHeight = roomSize.y / 2f;

        if (pos.x < roomCenter.position.x - halfWidth || pos.x > roomCenter.position.x + halfWidth) return false;
        if (pos.y < roomCenter.position.y - halfHeight || pos.y > roomCenter.position.y + halfHeight) return false;

        return true;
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
                if (!IsPosInRoom(pc.transform.position)) continue;

                float dist = Vector2.Distance(transform.position, pc.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = pc.transform;
                }
            }
        }
        return closestPlayer;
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
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep) return;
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
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep) return;

        ChangeState(BossState.Attack);
        StartCoroutine(MagicCircleRoutine());
    }

    private IEnumerator MagicCircleRoutine()
    {
        if (animator != null) animator.Play(idleAnimName);

        GameObject magicCircle = null;
        if (magicCirclePrefab != null)
        {
            Vector3 offset = magicCircleOffset;
            if (!isMovingRight) offset.x = -offset.x;

            Vector3 spawnPos = transform.position + offset;

            Quaternion circleRotation = isMovingRight ? Quaternion.Euler(0, 180, 0) : Quaternion.Euler(0, 0, 0);
            magicCircle = Instantiate(magicCirclePrefab, spawnPos, circleRotation);
            magicCircle.transform.SetParent(transform);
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
            if (magicCircle != null) Destroy(magicCircle);
            yield break;
        }

        for (int i = 0; i < magicArrowCount; i++)
        {
            if (currentState == BossState.Hidden || currentState == BossState.Dead) break;

            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                if (hasTarget)
                {
                    Vector3 arrowSpawnPos = magicCircle != null ? magicCircle.transform.position : transform.position + magicCircleOffset;

                    float spreadDistance = 2.0f;
                    FireSingleArrow(arrowSpawnPos, lockedTargetPos);

                    Vector3 targetUp = lockedTargetPos; targetUp.y += spreadDistance;
                    FireSingleArrow(arrowSpawnPos, targetUp);

                    Vector3 targetDown = lockedTargetPos; targetDown.y -= spreadDistance;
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
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep) return;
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
        if (currentState == BossState.Hidden || currentState == BossState.Dead || currentState == BossState.Asleep) return;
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
            if (currentState == BossState.Hidden || currentState == BossState.Dead) break;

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

        if (currentState != BossState.Hidden && currentState != BossState.Dead)
        {
            yield return new WaitForSeconds(0.5f);
        }

        if (previousSpike != null)
        {
            var pillar = previousSpike.GetComponent<SpikePillar>();
            if (pillar != null) pillar.SinkAndDestroy();
            else Destroy(previousSpike);
        }

        if (currentState == BossState.Hidden || currentState == BossState.Dead) yield break;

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

        if (currentState == BossState.Attack || currentState == BossState.Idle || currentState == BossState.Hidden || currentState == BossState.Asleep)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
        }

        if (animator != null && currentState != BossState.Dead && currentState != BossState.Hidden && currentState != BossState.Asleep)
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
        if (currentState == BossState.Dead || currentState == BossState.Hidden || currentState == BossState.Asleep) return;
        if (PhotonNetwork.IsConnected) photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        else SyncTakeDamage(damage);
    }

    [PunRPC]
    private void SyncTakeDamage(int damage)
    {
        if (currentState == BossState.Dead || currentState == BossState.Hidden || currentState == BossState.Asleep) return;

        // ⭐ 피격 번쩍임 효과는 체력 잠금 여부와 상관없이 무조건 발생시킵니다.
        if (gameObject.activeInHierarchy)
        {
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        // 각 페이즈의 기준 체력을 계산합니다.
        int phase1Threshold = Mathf.RoundToInt(maxHp * 0.7f);
        int phase2Threshold = Mathf.RoundToInt(maxHp * 0.3f);

        // 데미지를 입었을 때의 '예상 체력'을 미리 계산해봅니다.
        int predictedHp = currentHp - damage;

        // ⭐ 1. 70% 페이즈 방어선 (한 번에 너무 많은 데미지가 들어와도 70%에서 딱 멈춤)
        if (!hasSpawnedMonsters && predictedHp <= phase1Threshold)
        {
            currentHp = phase1Threshold; // 체력을 70%로 고정
            hasSpawnedMonsters = true;

            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All, false);
            }
            return; // ⚠️ 초과된 데미지를 무시하고 여기서 함수를 종료합니다!
        }

        // ⭐ 2. 30% 페이즈 방어선 (마찬가지로 30%에서 딱 멈춤)
        if (hasSpawnedMonsters && !hasSpawnedMonsters30 && predictedHp <= phase2Threshold)
        {
            currentHp = phase2Threshold; // 체력을 30%로 고정
            hasSpawnedMonsters30 = true;

            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All, true);
            }
            return; // ⚠️ 초과된 데미지를 무시하고 여기서 함수를 종료합니다!
        }

        // 위 조건에 걸리지 않는 평범한 구간이라면 원래대로 데미지를 모두 깎습니다.
        currentHp = predictedHp;

        // 체력이 0 이하가 되면 사망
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
                if (sr != null) sr.color = Color.red;
            }
        }

        yield return new WaitForSeconds(0.2f);

        if (bossSpriteRenderers != null && currentState != BossState.Dead)
        {
            Color restoreColor = isBound ? new Color(0.5f, 0f, 0.8f) : originalColor;
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null) sr.color = restoreColor;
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

        // ⭐ 변경된 부분: 20초 강제 부활 타이머를 없애고 몬스터가 0마리가 될 때까지 영원히 기다립니다.
        while (true)
        {
            int aliveCount = 0;
            foreach (var mob in spawnedMonstersList)
            {
                if (mob != null) aliveCount++;
            }

            // 몬스터가 모두 죽어야만 루프를 탈출해서 보스가 나타남
            if (aliveCount == 0) break;

            // 기존에 있던 20초 강제 종료(emergencyTimer > 20.0f) 코드는 삭제되었습니다.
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

        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null) sr.color = originalColor;
            }
        }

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
    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;

        if (bossSpriteRenderers != null)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null) sr.color = new Color(0.5f, 0f, 0.8f);
            }
        }

        yield return new WaitForSeconds(duration);

        isBound = false;

        if (bossSpriteRenderers != null && currentState != BossState.Dead && currentState != BossState.Hidden && currentState != BossState.Asleep)
        {
            foreach (var sr in bossSpriteRenderers)
            {
                if (sr != null) sr.color = originalColor;
            }
        }
    }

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