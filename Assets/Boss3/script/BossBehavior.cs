using UnityEngine;
using Photon.Pun;
using System.Collections; // 구속 코루틴을 사용하기 위해 추가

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

    private enum BossState { Idle, Patrol, Dead }
    private BossState currentState;

    private float startPosX;
    private bool isMovingRight = true;
    private float idleTimer = 0f;

    // ? 구속 상태를 확인할 변수 추가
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

        // ? 구속(Bind) 상태일 때는 이동이나 타이머 로직이 완전히 멈춥니다!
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
    // ?? 구속(Bind) 및 피격 관련 함수 모음
    // ==========================================

    /// <summary>
    /// 플레이어의 그림자 구속 스킬이 맞았을 때 호출됩니다.
    /// PlayerController의 SyncShadowBind에서 전 플레이어의 화면에 동시에 실행합니다.
    /// </summary>
    public void ApplyBind(float duration, Vector3 exactPos)
    {
        if (currentState == BossState.Dead) return;

        // 원한다면 exactPos (스킬 적중 위치 중앙)로 보스를 살짝 당겨오는 연출을 추가할 수 있습니다.
        // transform.position = exactPos; 

        StartCoroutine(BindRoutine(duration));
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;

        // 애니메이션 재생 속도를 0으로 만들어 멈춘 것 같은 "얼음" 연출을 만듭니다.
        if (animator != null) animator.speed = 0f;

        yield return new WaitForSeconds(duration);

        isBound = false;

        // 구속 시간이 끝나면 애니메이션 속도를 다시 원래대로 되돌립니다.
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

        if (currentHp <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        Debug.Log("보스가 쓰러졌습니다!");

        currentState = BossState.Dead;

        // 보스가 죽었을 때 멈춰있던 애니메이션도 풀어줍니다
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