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
    public int spikeDamage = 20; // ⭐ 가시 공격 데미지 조절용
    private float attackTimer = 0f;

    [Header("투사체(파이어볼) 기본 공격 설정")]
    public string fireballPrefabName = "BossFireball";
    public float basicAttackCooldown = 3f;
    public float basicAttackRange = 15f;
    public Transform fireballSpawnPoint;
    public float fireballSpawnDelay = 0.5f;
    public float attackEndDelay = 1.0f;
    public int fireballDamage = 15; // ⭐ 파이어볼 공격 데미지 조절용
    private float basicAttackTimer = 0f;

    [Header("2페이즈 전용: 마법진 화살 공격")]
    public GameObject magicCirclePrefab;
    public string magicArrowPrefabName = "MagicArrow";
    public Vector3 magicCircleOffset = new Vector3(0, 2.5f, 0);
    public int magicArrowCount = 8;
    public float magicArrowDelay = 0.2f;
    public float magicCircleCooldown = 8f;
    public int magicArrowDamage = 10; // ⭐ 마법 화살 공격 데미지 조절용
    private float magicCircleTimer = 0f;

    [Header("2페이즈 전용: 플레이어 추적 낙하 공격")]
    public GameObject skyMagicCirclePrefab;
    public string fallingSpherePrefabName = "FallingSphere";
    public float skyCircleHeight = 6.0f;
    public float sphereDropCooldown = 10.0f;
    public int fallingSphereDamage = 25; // ⭐ 낙하 구체 공격 데미지 조절용
    private float sphereDropTimer = 0f;

    [Header("체크포인트 시스템")]
    [Tooltip("이 보스방의 체크포인트 오브젝트 이름")]
    public string targetCheckpointName = "Boss3RespawnPoint";

    [Header("사망 연출 설정")]
    [Tooltip("보스가 죽을 때 순서대로 보여줄 이미지(Sprite) 3개를 넣어주세요.")]
    public Sprite[] deathSprites;
    [Tooltip("각 이미지가 화면에 유지되는 시간 (초)")]
    public float deathFrameDelay = 0.4f;
    [Tooltip("마지막 이미지가 뜬 후 보스가 완전히 사라지기 전까지 대기할 시간 (초)")]
    public float lastFrameHoldTime = 0.2f;

    [Header("사망 후 소환 오브젝트 설정")]
    [Tooltip("보스가 죽은 뒤 소환할 오브젝트 프리팹 이름 (Resources 폴더 안에 있어야 합니다!)")]
    public string spawnOnDeathPrefabName = "";
    [Tooltip("보스가 죽은 위치에서 얼마나 떨어져서 소환할지 오프셋 조정")]
    public Vector3 spawnOnDeathOffset = new Vector3(0, 0, 0);

    [Header("입장 포탈 설정")]
    [Tooltip("보스가 죽었을 때 비활성화 할 포탈 오브젝트를 여기에 넣으세요.")]
    public GameObject entrancePortal;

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

    private List<GameObject> activeLocalEffects = new List<GameObject>();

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
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        if (currentState != BossState.Asleep && currentState != BossState.Dead)
        {
            PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
            bool anyPlayerDeadInRoom = false;

            foreach (PlayerController pc in allPlayers)
            {
                if (pc != null && (pc.isDead || pc.currentHealth <= 0))
                {
                    anyPlayerDeadInRoom = true;
                    break;
                }
            }

            if (anyPlayerDeadInRoom && !isWaitingForRevive)
            {
                isWaitingForRevive = true;

                Vector3 exactRespawnPos = GetCheckpointPosition();
                photonView.RPC("SyncResetBossRoom", RpcTarget.All, exactRespawnPos);

                return;
            }
            else if (!anyPlayerDeadInRoom && isWaitingForRevive)
            {
                isWaitingForRevive = false;
            }
        }

        if (isWaitingForRevive) return;

        if (currentState == BossState.Asleep || currentState == BossState.Dead || currentState == BossState.Hidden || isBound) return;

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

    private bool IsPosInDeathZone(Vector3 pos)
    {
        if (roomCenter == null) return true;
        float halfWidth = (roomSize.x / 2f) + 10f;
        float halfHeight = (roomSize.y / 2f) + 10f;

        if (pos.x < roomCenter.position.x - halfWidth || pos.x > roomCenter.position.x + halfWidth) return false;
        if (pos.y < roomCenter.position.y - halfHeight || pos.y > roomCenter.position.y + halfHeight) return false;

        return true;
    }

    private Vector3 GetCheckpointPosition()
    {
        Vector3 pos = startPos;
        GameObject cpObj = GameObject.Find(targetCheckpointName);

        if (cpObj == null)
        {
            BossCheckpoint[] allCheckpoints = Resources.FindObjectsOfTypeAll<BossCheckpoint>();
            foreach (BossCheckpoint cp in allCheckpoints)
            {
                if (cp.gameObject.name == targetCheckpointName && cp.gameObject.scene.isLoaded)
                {
                    cpObj = cp.gameObject;
                    break;
                }
            }
        }

        if (cpObj != null)
        {
            BossCheckpoint cpScript = cpObj.GetComponent<BossCheckpoint>();
            pos = (cpScript != null && cpScript.spawnPoint != null) ?
                  cpScript.spawnPoint.position : cpObj.transform.position;
        }
        else
        {
            BossPortal portal = FindObjectOfType<BossPortal>();
            if (portal != null && portal.bossRespawnPointObject != null)
            {
                pos = portal.bossRespawnPointObject.transform.position;
            }
        }

        return pos;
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

    private void SafeDestroy(GameObject obj)
    {
        if (obj == null) return;

        PhotonView pv = obj.GetComponent<PhotonView>();
        if (pv != null && pv.InstantiationId > 0 && pv.IsMine)
        {
            PhotonNetwork.Destroy(obj);
        }
        else
        {
            Destroy(obj);
        }
    }

    [PunRPC]
    private void SyncResetBossRoom(Vector3 checkpointPos)
    {
        Debug.Log("🔄 [보스방 리셋] 플레이어 사망! 즉시 보스방 초기화 및 전원 부활을 진행합니다.");

        StopAllCoroutines();
        hitFlashCoroutine = null;

        if (animator != null) animator.enabled = true;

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

        if (entrancePortal != null)
        {
            entrancePortal.SetActive(true);
        }
        else
        {
            BossPortal[] portals = FindObjectsOfType<BossPortal>(true);
            foreach (BossPortal portal in portals)
            {
                if (portal != null) portal.gameObject.SetActive(true);
            }
        }

        foreach (GameObject fx in activeLocalEffects)
        {
            if (fx != null) Destroy(fx);
        }
        activeLocalEffects.Clear();

        SpikePillar[] localSpears = FindObjectsOfType<SpikePillar>();
        foreach (var s in localSpears) { if (s != null) Destroy(s.gameObject); }

        if (PhotonNetwork.IsMasterClient)
        {
            try
            {
                foreach (var mob in spawnedMonstersList)
                {
                    SafeDestroy(mob);
                }
                spawnedMonstersList.Clear();

                BossTower[] towers = FindObjectsOfType<BossTower>();
                foreach (var t in towers) { if (t != null) SafeDestroy(t.gameObject); }

                BarrelProjectile[] barrels = FindObjectsOfType<BarrelProjectile>();
                foreach (var b in barrels) { if (b != null) SafeDestroy(b.gameObject); }

                BossFireball[] fireballs = FindObjectsOfType<BossFireball>();
                foreach (var f in fireballs) { if (f != null) SafeDestroy(f.gameObject); }

                MagicArrow[] arrows = FindObjectsOfType<MagicArrow>();
                foreach (var a in arrows) { if (a != null) SafeDestroy(a.gameObject); }

                FallingSphere[] spheres = FindObjectsOfType<FallingSphere>();
                foreach (var s in spheres) { if (s != null) SafeDestroy(s.gameObject); }

                TowerBall[] towerBalls = FindObjectsOfType<TowerBall>();
                foreach (var tb in towerBalls) { if (tb != null) SafeDestroy(tb.gameObject); }

                MonoBehaviourPun[] allPuns = FindObjectsOfType<MonoBehaviourPun>();
                foreach (var p in allPuns)
                {
                    if (p != null && p.gameObject != null)
                    {
                        if (p.gameObject.name.Contains("FireZone") || p.gameObject.name.Contains("BombExplosion") ||
                            p.gameObject.name.Contains(monsterPrefabName) || p.gameObject.name.Contains("MagicCircle"))
                        {
                            SafeDestroy(p.gameObject);
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"🚨 [보스방 리셋] 찌꺼기 삭제 중 에러 발생 (무시됨): {e.Message}");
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

        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController pc in allPlayers)
        {
            if (pc != null && pc.photonView.IsMine)
            {
                pc.SetCheckpoint(checkpointPos);
                pc.ReviveAndTeleport();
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
        if (skyMagicCirclePrefab != null)
        {
            skyCircle = Instantiate(skyMagicCirclePrefab, spawnPos, Quaternion.identity);

            activeLocalEffects.RemoveAll(fx => fx == null);
            activeLocalEffects.Add(skyCircle);
        }

        yield return new WaitForSeconds(1.5f);

        if (currentState == BossState.Hidden || currentState == BossState.Dead)
        {
            if (skyCircle != null) Destroy(skyCircle);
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
            if (fbScript != null)
            {
                // ⭐ [데미지 전달] BossFireball 스크립트에 public int damage; 변수가 있다면 아래 주석(//)을 푸세요!
                // fbScript.damage = fireballDamage;
                fbScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
            }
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

                activeLocalEffects.RemoveAll(fx => fx == null);
                activeLocalEffects.Add(previousSpike);

                // ⭐ [데미지 전달] SpikePillar 스크립트에 public int damage; 변수가 있다면 아래 주석(//)을 푸세요!
                // SpikePillar pillarScript = previousSpike.GetComponent<SpikePillar>();
                // if (pillarScript != null) pillarScript.damage = spikeDamage;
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

        if (TargetHealthUI.Instance != null) TargetHealthUI.Instance.SetTarget(gameObject, "보스 몬스터", currentHp, maxHp);

        if (PhotonNetwork.IsConnected) photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        else SyncTakeDamage(damage);
    }

    [PunRPC]
    private void SyncTakeDamage(int damage)
    {
        if (currentState == BossState.Dead || currentState == BossState.Hidden || currentState == BossState.Asleep) return;

        if (gameObject.activeInHierarchy)
        {
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        int phase1Threshold = Mathf.RoundToInt(maxHp * 0.7f);
        int phase2Threshold = Mathf.RoundToInt(maxHp * 0.3f);
        int predictedHp = currentHp - damage;

        if (!hasSpawnedMonsters && predictedHp <= phase1Threshold)
        {
            currentHp = phase1Threshold;
            hasSpawnedMonsters = true;

            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All, false);
            }
            return;
        }

        if (hasSpawnedMonsters && !hasSpawnedMonsters30 && predictedHp <= phase2Threshold)
        {
            currentHp = phase2Threshold;
            hasSpawnedMonsters30 = true;

            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC("SyncHideAndSpawn", RpcTarget.All, true);
            }
            return;
        }

        currentHp = predictedHp;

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
                Vector3 점Pos = transform.position + new Vector3(direction * (spawnDistance * i), 0f, 0f);
                GameObject barrelObj = PhotonNetwork.Instantiate(barrelPrefabName, defaultOrigin, Quaternion.identity);
                BarrelProjectile barrelScript = barrelObj.GetComponent<BarrelProjectile>();
                if (barrelScript != null) barrelScript.photonView.RPC("ThrowTo", RpcTarget.All, 점Pos);
            }
        }

        float emergencyTimer = 0f;
        while (spawnedMonstersList.Count < expectedMonsterCount)
        {
            emergencyTimer += 0.1f;
            if (emergencyTimer > 5.0f) break;
            yield return new WaitForSeconds(0.1f);
        }

        while (true)
        {
            int aliveCount = 0;
            foreach (var mob in spawnedMonstersList)
            {
                if (mob != null) aliveCount++;
            }

            if (aliveCount == 0) break;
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

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        StopAllCoroutines();

        if (entrancePortal != null)
        {
            entrancePortal.SetActive(false);
        }
        else
        {
            BossPortal[] portals = FindObjectsOfType<BossPortal>();
            foreach (BossPortal portal in portals)
            {
                if (portal != null) portal.gameObject.SetActive(false);
            }
        }

        StartCoroutine(DeathAnimationRoutine());
    }

    private IEnumerator DeathAnimationRoutine()
    {
        if (animator != null) animator.enabled = false;

        SpriteRenderer mainSr = null;
        if (bossSpriteRenderers != null && bossSpriteRenderers.Length > 0)
            mainSr = bossSpriteRenderers[0];
        else
            mainSr = GetComponent<SpriteRenderer>();

        if (mainSr != null && deathSprites != null && deathSprites.Length > 0)
        {
            for (int i = 0; i < deathSprites.Length; i++)
            {
                if (deathSprites[i] != null)
                {
                    mainSr.sprite = deathSprites[i];
                }

                if (i < deathSprites.Length - 1)
                {
                    yield return new WaitForSeconds(deathFrameDelay);
                }
                else
                {
                    yield return new WaitForSeconds(lastFrameHoldTime);
                }
            }
        }
        else
        {
            yield return new WaitForSeconds(1f);
        }

        if (PhotonNetwork.IsConnected && PhotonNetwork.IsMasterClient)
        {
            if (!string.IsNullOrEmpty(spawnOnDeathPrefabName))
            {
                PhotonNetwork.Instantiate(spawnOnDeathPrefabName, transform.position + spawnOnDeathOffset, Quaternion.identity);
            }
            PhotonNetwork.Destroy(gameObject);
        }
        else if (!PhotonNetwork.IsConnected)
        {
            if (!string.IsNullOrEmpty(spawnOnDeathPrefabName))
            {
                GameObject spawnPrefab = Resources.Load<GameObject>(spawnOnDeathPrefabName);
                if (spawnPrefab != null) Instantiate(spawnPrefab, transform.position + spawnOnDeathOffset, Quaternion.identity);
            }
            Destroy(gameObject);
        }
    }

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