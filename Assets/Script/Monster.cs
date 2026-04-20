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
    public LayerMask playerLayer;     // ⭐ 플레이어를 인식할 레이어 마스크 (다시 추가됨!)

    private Transform targetPlayer;   // 현재 추적 중인 플레이어

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Animator anim;
    private Color originalColor;

    [Header("상태 변수")]
    public bool isBound = false;
    private bool isStunned = false;
    private bool isMoving = false;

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

    // 💡 레이어 기반 탐색 + 문제 원인 파악용 디버그 코드 추가
    void FindTarget()
    {
        // 1. 지정된 레이어(playerLayer)를 가진 모든 콜라이더를 인식 범위 안에서 찾습니다.
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, detectionRange, playerLayer);

        float minDistance = Mathf.Infinity;
        Transform closestPlayer = null;

        // 인식 범위 내에 해당 레이어를 가진 오브젝트가 아예 없다면
        if (hitPlayers.Length == 0)
        {
            if (!hasLoggedEmptyLayer && targetPlayer == null)
            {
                //Debug.LogWarning($"[{gameObject.name}] 탐색 중... 설정된 Player Layer를 가진 오브젝트가 범위 내에 없습니다.");
                hasLoggedEmptyLayer = true;
            }
        }
        else
        {
            hasLoggedEmptyLayer = false;
        }

        foreach (Collider2D hit in hitPlayers)
        {
            // 2. 찾은 오브젝트에 PlayerController가 있는지 확인합니다.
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
                // ⭐ 핵심 문제 파악: 레이어는 맞는데 스크립트가 없는 경우
                Debug.LogError($"🚨 [{gameObject.name}] 문제 발견: '{hit.gameObject.name}' 오브젝트가 Player Layer를 가지고 있지만, PlayerController 스크립트가 없습니다! 이 오브젝트가 진짜 플레이어가 맞나요?");
            }
        }

        if (targetPlayer != closestPlayer)
        {
            if (closestPlayer != null)
                Debug.Log($"👀 [{gameObject.name}] 레이어 탐색 성공! 쫓아갑니다: {closestPlayer.name}");
        }

        targetPlayer = closestPlayer;
    }

    // 💡 플레이어를 쫓아가는 로직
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
            StartCoroutine(HitFlashRoutine());

        if (currentHealth <= 0) Die();
    }

    IEnumerator HitFlashRoutine()
    {
        isStunned = true;
        if (rb != null) rb.velocity = new Vector2(0, rb.velocity.y);
        spriteRenderer.color = Color.red;

        yield return new WaitForSeconds(0.1f);

        if (spriteRenderer != null)
            spriteRenderer.color = isBound ? new Color(0.5f, 0f, 0.8f) : originalColor;

        if (stunDuration > 0.1f) yield return new WaitForSeconds(stunDuration - 0.1f);

        isStunned = false;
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