using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;

// Inspector 설정과 AI 갱신은 이 파일에 유지합니다.
// 방 관리, 공격, 체력/페이즈 전환은 BossBehavior.*.cs에 나눕니다.
public partial class BossBehavior : MonoBehaviourPun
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
    private enum BossState
    {
        Idle,
        Patrol,
        Attack,
        Dead,
        Hidden,
        Asleep
    }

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
    private void Start()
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
            if (chairObj != null)
                actualChairRenderer = chairObj.GetComponent<SpriteRenderer>();
        }

        Collider2D[] myColliders = GetComponents<Collider2D>();
        GameObject[] bossGrounds = GameObject.FindGameObjectsWithTag("bossGround");
        foreach (GameObject bg in bossGrounds)
        {
            Collider2D[] bgColliders = bg.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D bgCol in bgColliders)
                    Physics2D.IgnoreCollision(myCol, bgCol, true);
            }
        }

        GameObject[] oneWayGrounds = GameObject.FindGameObjectsWithTag("OneWay");
        foreach (GameObject ow in oneWayGrounds)
        {
            Collider2D[] owColliders = ow.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D owCol in owColliders)
                    Physics2D.IgnoreCollision(myCol, owCol, true);
            }
        }

        MakeBossInvisible(true);
    }

    private void Update()
    {
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient)
            return;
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
                photonView.RPC(nameof(SyncResetBossRoom), RpcTarget.All, exactRespawnPos);
                return;
            }
            else if (!anyPlayerDeadInRoom && isWaitingForRevive)
            {
                isWaitingForRevive = false;
            }
        }

        if (isWaitingForRevive)
            return;
        if (currentState == BossState.Asleep || currentState == BossState.Dead || currentState == BossState.Hidden || isBound)
            return;
        if (currentState == BossState.Attack)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > 8f)
            {
                ChangeState(BossState.Idle);
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
        }

        Transform targetPlayer = GetTargetPlayerInRoom();
        if (targetPlayer == null)
        {
            if (currentState != BossState.Attack && currentState != BossState.Idle)
                ChangeState(BossState.Idle);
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

        if (currentState == BossState.Patrol)
            UpdatePatrol(targetPlayer);
        else if (currentState == BossState.Idle)
            UpdateIdle(targetPlayer);
    }

    private void ChangeState(BossState newState)
    {
        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncChangeState), RpcTarget.All, (int)newState);
        else
            SyncChangeState((int)newState);
    }

    [PunRPC]
    private void SyncChangeState(int stateIndex)
    {
        currentState = (BossState)stateIndex;
        if (currentState == BossState.Attack || currentState == BossState.Idle || currentState == BossState.Hidden || currentState == BossState.Asleep)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.velocity = Vector2.zero;
        }

        if (animator != null && currentState != BossState.Dead && currentState != BossState.Hidden && currentState != BossState.Asleep)
        {
            if (currentState == BossState.Idle)
                animator.Play(idleAnimName);
            else if (currentState == BossState.Patrol)
                animator.Play(walkAnimName);
        }
    }

    private void Flip()
    {
        if (PhotonNetwork.IsConnected)
            photonView.RPC(nameof(SyncFlip), RpcTarget.All);
        else
            SyncFlip();
    }

    [PunRPC]
    private void SyncFlip()
    {
        isMovingRight = !isMovingRight;
        transform.rotation = isMovingRight ? Quaternion.Euler(0, 0, 0) : Quaternion.Euler(0, 180, 0);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("bossGround") || collision.gameObject.CompareTag("OneWay"))
        {
            Collider2D[] myColliders = GetComponents<Collider2D>();
            Collider2D[] bgColliders = collision.gameObject.GetComponents<Collider2D>();
            foreach (Collider2D myCol in myColliders)
            {
                foreach (Collider2D bgCol in bgColliders)
                    Physics2D.IgnoreCollision(myCol, bgCol, true);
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
