using UnityEngine;

public class BossBehavior : MonoBehaviour
{
    [Header("체력 설정")]
    public int maxHp = 100; // 보스의 최대 체력
    private int currentHp; // 보스의 현재 체력

    [Header("이동 설정")]
    public float moveSpeed = 3f;
    public float moveDistance = 5f;

    [Header("대기 설정")]
    public float idleDuration = 2f;

    [Header("애니메이션 이름 (유니티 인스펙터 창에서도 꼭 확인하세요!)")]
    public string walkAnimName = "boss3_run";
    public string idleAnimName = "boss3_Idle";

    // 보스의 현재 상태 (대기, 걷기, 죽음)
    private enum BossState { Idle, Patrol, Dead }
    private BossState currentState;

    private float startPosX;
    private bool isMovingRight = true;
    private float idleTimer = 0f;

    private Animator animator;

    void Start()
    {
        // 시작할 때 체력을 꽉 채워줍니다.
        currentHp = maxHp;

        startPosX = transform.position.x;
        animator = GetComponentInChildren<Animator>();

        // 처음에 무조건 걷기 상태로 시작
        ChangeState(BossState.Patrol);
    }

    void Update()
    {
        // 보스가 죽었으면 업데이트 로직을 실행하지 않음
        if (currentState == BossState.Dead) return;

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
        currentState = newState;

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
    // 체력 및 피격 관련 함수 (외부에서 호출 가능)
    // ==========================================

    /// <summary>
    /// 플레이어의 공격(총알, 칼 등)이 닿았을 때 다른 스크립트에서 이 함수를 호출해주세요.
    /// 예시: bossBehavior.TakeDamage(10);
    /// </summary>
    /// <param name="damage">입을 데미지 양</param>
    public void TakeDamage(int damage)
    {
        // 이미 죽었다면 데미지를 받지 않음
        if (currentState == BossState.Dead) return;

        currentHp -= damage;
        Debug.Log($"보스가 데미지를 입었습니다! 현재 체력: {currentHp}/{maxHp}");

        // 체력이 0 이하로 떨어졌는지 확인
        if (currentHp <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        Debug.Log("보스가 쓰러졌습니다!");

        // 상태를 죽음으로 변경하여 더 이상 움직이지 않게 함
        currentState = BossState.Dead;

        // 사망 애니메이션이 있다면 여기서 실행하세요 (예: animator.Play("boss_die");)

        // 충돌체(Collider)를 꺼서 시체에 더 이상 맞지 않게 하거나
        // GetComponent<Collider2D>().enabled = false;

        // 보스 오브젝트를 완전히 삭제하려면 아래 코드 주석을 해제하세요.
        // Destroy(gameObject, 1f); // 1초 뒤에 삭제
    }
}