using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BossBehavior : MonoBehaviourPun
{
    [Header("체력 설정")]
    public int maxHp = 100;
    private int currentHp;

    [Header("이동 설정")]
    public float moveSpeed = 3f;
    public float moveDistance = 5f;

    [Header("대기 설정")]
    public float idleDuration = 2f;

    [Header("애니메이션 이름")]
    public string walkAnimName = "boss3_run";
    public string idleAnimName = "boss3_Idle";

    // ⭐ 몬스터 소환 설정
    [Header("몬스터 소환 설정")]
    public string monsterPrefabName = "monster"; // Resources 폴더에 있는 몬스터 프리팹 이름
    public float spawnDistance = 1.5f; // 보스 앞쪽에 몬스터가 소환될 간격
    private bool hasSpawnedMonsters = false; // 체력이 절반일 때 한 번만 소환하도록 체크하는 변수

    private enum BossState { Idle, Patrol, Dead }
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
        if (currentState == BossState.Dead) return;

        if (isBound) return;

        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        if (currentState == BossState.Patrol)
        {
            UpdatePatrol();
        }
        else if (currentState == BossState.Idle)
        {
            UpdateIdle();
        }
    }

    private void UpdatePatrol()
    {
        if (isMovingRight)
        {
            transform.Translate(Vector3.right * moveSpeed * Time.deltaTime, Space.World);
            if (transform.position.x >= startPosX + moveDistance)
            {
                ChangeState(BossState.Idle);
            }
        }
        else
        {
            transform.Translate(Vector3.left * moveSpeed * Time.deltaTime, Space.World);
            if (transform.position.x <= startPosX - moveDistance)
            {
                ChangeState(BossState.Idle);
            }
        }
    }

    private void UpdateIdle()
    {
        idleTimer += Time.deltaTime;
        if (idleTimer >= idleDuration)
        {
            Flip();
            ChangeState(BossState.Patrol);
        }
    }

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

    // ==========================================
    // 🔗 구속(Bind) 및 피격 관련 함수 모음
    // ==========================================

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

        // ⭐ 체력이 50% 이하가 되었고, 아직 몬스터를 소환하지 않았다면 소환 실행!
        if (currentHp <= maxHp / 2 && !hasSpawnedMonsters)
        {
            SpawnMonsters();
        }

        if (currentHp <= 0)
        {
            Die();
        }
    }

    // ⭐ 몬스터 3마리를 소환하는 함수
    private void SpawnMonsters()
    {
        hasSpawnedMonsters = true; // 다시 소환되지 않도록 락(Lock)을 겁니다.
        Debug.Log("보스 체력이 절반 이하입니다! 부하 몬스터를 소환합니다.");

        // 포톤을 통해 몬스터를 생성하는 것은 오직 방장만 수행합니다. (방장이 만들면 다른 사람 화면에도 자동으로 생성됨)
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        // 보스가 현재 바라보고 있는 방향 (오른쪽이면 1, 왼쪽이면 -1)
        float direction = isMovingRight ? 1f : -1f;

        for (int i = 1; i <= 3; i++)
        {
            // 보스 앞쪽으로 순차적으로 거리를 띄워서 소환 위치를 잡습니다.
            Vector3 spawnPos = transform.position + new Vector3(direction * (spawnDistance * i), 0f, 0f);

            // 주의: 포톤 네트워크로 생성할 프리팹은 반드시 "Resources" 폴더 안에 있어야 합니다!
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
}