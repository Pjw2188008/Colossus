using UnityEngine;
using System.Collections;
using Photon.Pun;

public class SimpleMonster : MonoBehaviourPun, IPunObservable
{
    [Header("능력치 및 전투")]
    public int maxHealth = 100;
    private int currentHealth;
    public int touchDamage = 15;
    public float stunDuration = 0.5f;

    // ⭐ 플레이어와 겹쳤을 때 데미지를 입히는 쿨타임 변수
    private float nextDamageTime = 0f;
    private float damageTickRate = 1.0f;

    [Header("이동 및 순찰 설정")]
    public float moveSpeed = 2f;
    public Transform leftPoint;
    public Transform rightPoint;
    [Tooltip("보스에 의해 동적 소환될 때 자동으로 설정될 좌우 순찰 범위입니다.")]
    public float autoPatrolRange = 3f;
    private float fixedLeftX;
    private float fixedRightX;
    private int moveDirection = 1;

    [Header("추적(Aggro) 설정")]
    public float detectionRange = 5f; // 플레이어 인식 범위
    public float chaseSpeed = 3.5f;   // 추적할 때의 이동 속도
    public LayerMask playerLayer;     // 플레이어를 인식할 레이어 마스크 

    private Transform targetPlayer;   // 현재 추적 중인 플레이어

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Animator anim;
    private Color originalColor;

    [Header("상태 변수")]
    public bool isBound = false;
    private bool isStunned = false;
    private bool isMoving = false;

    // ⭐ 피격 색상 변경 코루틴이 꼬이지 않도록 추적하는 변수 추가
    private Coroutine hitFlashCoroutine;

    [Header("그림자 구속 연출")]
    public GameObject bindChainsVFXPrefab;
    private GameObject currentChainsInstance;

    // 디버그용 변수 (로그 도배 방지)
    private bool hasLoggedEmptyLayer = false;

    void Start()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();

        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.gravityScale = 1.5f;
        }

        if (leftPoint != null && rightPoint != null)
        {
            fixedLeftX = leftPoint.position.x;
            fixedRightX = rightPoint.position.x;
        }
        else
        {
            fixedLeftX = transform.position.x - autoPatrolRange;
            fixedRightX = transform.position.x + autoPatrolRange;
        }

        // ⭐ 시작 시 플레이어와의 물리적 충돌(밀어내기)을 무시하는 코루틴을 실행합니다.
        StartCoroutine(IgnorePlayerCollisionRoutine());
    }

    void Update()
    {
        if (anim == null) return;

        if (PhotonNetwork.IsMasterClient)
        {
            bool movingNow = Mathf.Abs(rb.velocity.x) > 0.01f && !isStunned && !isBound;

            if (isMoving != movingNow)
            {
                isMoving = movingNow;
                anim.SetBool("monstermove", isMoving);
            }

            // ⭐ 플레이어와 겹쳐서 물리 충돌이 없더라도, 거리가 가까우면(겹치면) 수동으로 터치 데미지를 입힙니다!
            if (targetPlayer != null && !isStunned && !isBound)
            {
                float dist = Vector2.Distance(transform.position, targetPlayer.position);

                // 거리가 1.2f (캐릭터가 겹칠 정도) 이하일 때 데미지 적용
                if (dist < 1.2f && Time.time >= nextDamageTime)
                {
                    PlayerController pc = targetPlayer.GetComponent<PlayerController>();
                    if (pc != null && !pc.isDead)
                    {
                        pc.TakeDamage(touchDamage);
                        nextDamageTime = Time.time + damageTickRate;
                    }
                }
            }
        }
        else
        {
            anim.SetBool("monstermove", isMoving);
        }
    }

    void FixedUpdate()
    {
        if (PhotonNetwork.IsMasterClient && !isStunned && !isBound)
        {
            FindTarget(); // 레이어 기반 플레이어 탐색

            if (targetPlayer != null)
            {
                ChasePlayer();
            }
            else
            {
                MovePatrol();
            }
        }
    }

    // 레이어 기반 탐색
    void FindTarget()
    {
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, detectionRange, playerLayer);

        float minDistance = Mathf.Infinity;
        Transform closestPlayer = null;

        if (hitPlayers.Length == 0)
        {
            if (!hasLoggedEmptyLayer && targetPlayer == null)
            {
                hasLoggedEmptyLayer = true;
            }
        }
        else
        {
            hasLoggedEmptyLayer = false;
        }

        foreach (Collider2D hit in hitPlayers)
        {
            PlayerController pc = hit.GetComponent<PlayerController>();
            if (pc == null) pc = hit.GetComponentInParent<PlayerController>();

            if (pc != null && !pc.isDead)
            {
                float dist = Vector2.Distance(transform.position, hit.transform.position);

                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = hit.transform;
                }
            }
            else if (pc == null)
            {
                Debug.LogError($"🚨 [{gameObject.name}] 문제 발견: '{hit.gameObject.name}' 오브젝트가 Player Layer를 가지고 있지만, PlayerController 스크립트가 없습니다!");
            }
        }

        if (targetPlayer != closestPlayer)
        {
            if (closestPlayer != null)
                Debug.Log($"👀 [{gameObject.name}] 레이어 탐색 성공! 쫓아갑니다: {closestPlayer.name}");
        }

        targetPlayer = closestPlayer;
    }

    void ChasePlayer()
    {
        float directionToPlayer = targetPlayer.position.x - transform.position.x;

        if (Mathf.Abs(directionToPlayer) < 0.2f)
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            return;
        }

        if (directionToPlayer > 0f) moveDirection = 1;
        else if (directionToPlayer < 0f) moveDirection = -1;

        UpdateFacingDirection();

        rb.velocity = new Vector2(moveDirection * chaseSpeed, rb.velocity.y);
    }

    void MovePatrol()
    {
        float currentX = transform.position.x;

        if (currentX >= fixedRightX) moveDirection = -1;
        else if (currentX <= fixedLeftX) moveDirection = 1;

        UpdateFacingDirection();
        rb.velocity = new Vector2(moveDirection * moveSpeed, rb.velocity.y);
    }

    void UpdateFacingDirection()
    {
        Vector3 localScale = transform.localScale;
        localScale.x = Mathf.Abs(localScale.x) * moveDirection;
        transform.localScale = localScale;
    }

    public void TakeDamage(int damage)
    {
        if (photonView != null)
            photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        else
            SyncTakeDamage(damage);
    }

    [PunRPC]
    public void SyncTakeDamage(int damage)
    {
        currentHealth -= damage;

        if (spriteRenderer != null && gameObject.activeInHierarchy)
        {
            // ⭐ 연속 피격 시 색상이 꼬이거나 멈추는 현상 방지! (기존 깜빡임을 끄고 새로 시작)
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        if (currentHealth <= 0) Die();
    }

    IEnumerator HitFlashRoutine()
    {
        isStunned = true;
        if (rb != null) rb.velocity = new Vector2(0, rb.velocity.y);

        // ⭐ 확실하게 티가 나도록 완전한 빨간색으로 변경
        spriteRenderer.color = Color.red;

        // ⭐ 눈에 잘 띄게 빨간색 유지 시간을 0.2초로 약간 늘림
        yield return new WaitForSeconds(0.2f);

        // 다시 원래 색상으로 복구 (만약 그림자에 묶인 상태라면 보라색으로 복구)
        if (spriteRenderer != null)
            spriteRenderer.color = isBound ? new Color(0.5f, 0f, 0.8f) : originalColor;

        if (stunDuration > 0.2f) yield return new WaitForSeconds(stunDuration - 0.2f);

        isStunned = false;
        hitFlashCoroutine = null;
    }

    public void ApplyBind(float duration, Vector3 exactPos)
    {
        if (!isBound)
        {
            transform.position = exactPos;
            StartCoroutine(BindRoutine(duration));
        }
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;
        if (rb != null) rb.velocity = Vector2.zero;
        if (spriteRenderer != null) spriteRenderer.color = new Color(0.5f, 0f, 0.8f);

        if (currentChainsInstance != null) Destroy(currentChainsInstance);

        if (bindChainsVFXPrefab != null)
        {
            currentChainsInstance = Instantiate(bindChainsVFXPrefab, transform.position, Quaternion.identity);
            currentChainsInstance.transform.SetParent(this.transform);
        }

        yield return new WaitForSeconds(duration);

        isBound = false;
        if (spriteRenderer != null) spriteRenderer.color = originalColor;

        if (currentChainsInstance != null)
        {
            Destroy(currentChainsInstance);
            currentChainsInstance = null;
        }
    }

    void Die()
    {
        Debug.Log($"💀 [{gameObject.name}] 처치 완료!");
        if (photonView.IsMine) PhotonNetwork.Destroy(gameObject);
    }

    // ⭐ 핵심 변경: 모든 플레이어를 찾아서 서로의 충돌(밀어내기)을 무시합니다.
    private IEnumerator IgnorePlayerCollisionRoutine()
    {
        Collider2D myCollider = GetComponent<Collider2D>();
        if (myCollider == null) yield break;

        while (true)
        {
            // 방 안에 있는 모든 플레이어를 검색
            PlayerController[] players = FindObjectsOfType<PlayerController>();
            foreach (PlayerController pc in players)
            {
                Collider2D playerCollider = pc.GetComponent<Collider2D>();
                if (playerCollider != null)
                {
                    // true: 서로 튕겨내거나 길을 막지 않고 통과하도록 지시합니다.
                    Physics2D.IgnoreCollision(myCollider, playerCollider, true);
                }
            }

            // 뒤늦게 들어온 멀티플레이어가 있을 수 있으므로 1초마다 갱신합니다.
            yield return new WaitForSeconds(1.0f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.localScale.x);
            stream.SendNext(isBound);
            stream.SendNext(isStunned);
            stream.SendNext(isMoving);
        }
        else
        {
            float scaleX = (float)stream.ReceiveNext();
            isBound = (bool)stream.ReceiveNext();
            isStunned = (bool)stream.ReceiveNext();
            isMoving = (bool)stream.ReceiveNext();

            transform.localScale = new Vector3(scaleX, transform.localScale.y, transform.localScale.z);
        }
    }
}