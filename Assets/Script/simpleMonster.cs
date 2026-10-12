using UnityEngine;
using System.Collections;
using Photon.Pun;

public class SimpleMonster : MonoBehaviourPun, IPunObservable
{
    [Header("능력치 및 전투")]
    public int maxHealth = 100;
    private int currentHealth;
    [Header("공격 설정 (신규)")]
    public int attackDamage = 15;
    [Tooltip("이 거리 안으로 플레이어가 들어오면 공격을 시작합니다.")]
    public float attackRange = 1.5f;
    [Tooltip("다음 공격을 할 때까지 기다리는 쿨타임 (초)")]
    public float attackCooldown = 2.0f;
    [Tooltip("공격 애니메이션 시작 후 실제 데미지가 들어가는 타이밍 (초)")]
    public float hitDelay = 0.5f;
    [Tooltip("공격 애니메이션의 전체 길이 (초). 이 시간이 끝나면 다시 움직입니다.")]
    public float attackAnimDuration = 1.0f;
    private float nextAttackTime = 0f;
    [HideInInspector]
    public int touchDamage = 0;
    [Header("애니메이션 이름")]
    public string idleAnim = "monsteridle";
    public string moveAnim = "monstermove";
    public string attackAnim = "monster_attack";
    private bool isAttacking = false;
    public float stunDuration = 0.5f;
    [Header("이동 및 순찰 설정")]
    public float moveSpeed = 2f;
    public Transform leftPoint;
    public Transform rightPoint;
    public float autoPatrolRange = 3f;
    private float fixedLeftX;
    private float fixedRightX;
    private int moveDirection = 1;
    [Header("추적(Aggro) 설정")]
    public float detectionRange = 5f;
    public float chaseSpeed = 3.5f;
    public LayerMask playerLayer;
    private Transform targetPlayer;
    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Animator anim;
    private Color originalColor;
    [Header("상태 변수")]
    public bool isBound = false;
    private bool isStunned = false;
    private bool isMoving = false;
    private bool isDead = false;
    private Coroutine hitFlashCoroutine;
    [Header("그림자 구속 연출")]
    public GameObject bindChainsVFXPrefab;
    private GameObject currentChainsInstance;
    private void Awake()
    {
        // 인스펙터 창에 옛날 이름이 남아있어도, 게임이 켜지는 순간 코드가 강제로 올바른 이름으로 고쳐버립니다.
        idleAnim = "monsteridle";
        moveAnim = "monstermove";
        attackAnim = "monster_attack";
    }

    private void Start()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;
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

        StartCoroutine(IgnorePlayerCollisionRoutine());
    }

    private void Update()
    {
        if (anim == null || isDead)
            return;
        if (PhotonNetwork.IsMasterClient)
        {
            bool movingNow = Mathf.Abs(rb.velocity.x) > 0.01f && !isStunned && !isBound && !isAttacking;
            if (isMoving != movingNow)
            {
                isMoving = movingNow;
                // ⭐ 핵심 해결! 삭제되었던 애니메이터 스위치(SetBool)를 다시 켜줍니다. 
                // 이게 없어서 억지로 걸으라고 해도 애니메이터가 계속 대기 상태로 되돌렸던 것입니다!
                anim.SetBool("monstermove", isMoving);
                if (!isDead && !isAttacking && photonView != null)
                {
                    photonView.RPC(nameof(SyncMoveAnim), RpcTarget.All, isMoving, isMoving ? moveAnim : idleAnim);
                }
            }
        }
        else
        {
            anim.SetBool("monstermove", isMoving);
        }
    }

    private void FixedUpdate()
    {
        if (PhotonNetwork.IsMasterClient && !isStunned && !isBound && !isDead)
        {
            if (isAttacking)
            {
                rb.velocity = new Vector2(0, rb.velocity.y);
                return;
            }

            FindTarget();
            if (targetPlayer != null)
            {
                float dist = Vector2.Distance(transform.position, targetPlayer.position);
                if (dist <= attackRange && Time.time >= nextAttackTime)
                {
                    StartCoroutine(AttackRoutine());
                }
                else
                {
                    ChasePlayer();
                }
            }
            else
            {
                MovePatrol();
            }
        }
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        nextAttackTime = Time.time + attackCooldown;
        // 공격할 때는 완전히 멈춥니다.
        rb.velocity = new Vector2(0, rb.velocity.y);
        // 공격 애니메이션 강제 시작
        if (photonView != null)
            photonView.RPC(nameof(SyncAnimForceStart), RpcTarget.All, attackAnim);
        yield return new WaitForSeconds(hitDelay);
        if (!isDead && targetPlayer != null)
        {
            float currentDist = Vector2.Distance(transform.position, targetPlayer.position);
            if (currentDist <= attackRange + 0.5f)
            {
                PlayerController pc = targetPlayer.GetComponent<PlayerController>();
                if (pc != null && !pc.isDead)
                {
                    try
                    {
                        pc.TakeDamage(attackDamage);
                    }
                    catch
                    {
                    }
                }
            }
        }

        float remainingAnimTime = Mathf.Max(0, attackAnimDuration - hitDelay);
        yield return new WaitForSeconds(remainingAnimTime);
        isAttacking = false;
        // ⭐ 공격이 끝난 후, 지금 움직이고 있는지 아닌지를 다시 판단해서 스위치를 켜줍니다.
        bool currentlyMoving = Mathf.Abs(rb.velocity.x) > 0.01f;
        if (!isDead && photonView != null)
        {
            photonView.RPC(nameof(SyncMoveAnim), RpcTarget.All, currentlyMoving, currentlyMoving ? moveAnim : idleAnim);
        }
    }

    [PunRPC]
    private void SyncAnimForceStart(string animName)
    {
        if (anim != null && !isDead && !string.IsNullOrEmpty(animName))
        {
            // 공격할 때는 걷기 스위치를 확실하게 끕니다.
            anim.SetBool("monstermove", false);
            try
            {
                anim.Play(animName, -1, 0f);
            }
            catch
            {
            }
        }
    }

    [PunRPC]
    private void SyncMoveAnim(bool isMovingState, string animName)
    {
        if (anim != null && !isDead)
        {
            isMoving = isMovingState;
            anim.SetBool("monstermove", isMoving);
            if (!string.IsNullOrEmpty(animName))
            {
                try
                {
                    anim.Play(animName);
                }
                catch
                {
                }
            }
        }
    }

    [PunRPC]
    private void SyncAnim(string animName)
    {
        if (anim != null && !isDead && !string.IsNullOrEmpty(animName))
        {
            try
            {
                anim.Play(animName);
            }
            catch
            {
            }
        }
    }

    private void FindTarget()
    {
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, detectionRange, playerLayer);
        float minDistance = Mathf.Infinity;
        Transform closestPlayer = null;
        foreach (Collider2D hit in hitPlayers)
        {
            PlayerController pc = hit.GetComponent<PlayerController>();
            if (pc == null)
                pc = hit.GetComponentInParent<PlayerController>();
            if (pc != null && !pc.isDead)
            {
                float dist = Vector2.Distance(transform.position, hit.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = hit.transform;
                }
            }
        }

        targetPlayer = closestPlayer;
    }

    private void ChasePlayer()
    {
        float directionToPlayer = targetPlayer.position.x - transform.position.x;
        if (Mathf.Abs(directionToPlayer) < 0.2f)
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            return;
        }

        if (directionToPlayer > 0f)
            moveDirection = 1;
        else if (directionToPlayer < 0f)
            moveDirection = -1;
        UpdateFacingDirection();
        rb.velocity = new Vector2(moveDirection * chaseSpeed, rb.velocity.y);
    }

    private void MovePatrol()
    {
        float currentX = transform.position.x;
        if (currentX >= fixedRightX)
            moveDirection = -1;
        else if (currentX <= fixedLeftX)
            moveDirection = 1;
        UpdateFacingDirection();
        rb.velocity = new Vector2(moveDirection * moveSpeed, rb.velocity.y);
    }

    private void UpdateFacingDirection()
    {
        Vector3 localScale = transform.localScale;
        localScale.x = Mathf.Abs(localScale.x) * moveDirection;
        transform.localScale = localScale;
    }

    public void TakeDamage(int damage)
    {
        if (isDead)
            return;
        if (photonView != null)
            photonView.RPC(nameof(SyncTakeDamage), RpcTarget.All, damage);
        else
            SyncTakeDamage(damage);
    }

    [PunRPC]
    public void SyncTakeDamage(int damage)
    {
        if (isDead)
            return;
        currentHealth -= damage;
        if (spriteRenderer != null && gameObject.activeInHierarchy)
        {
            if (hitFlashCoroutine != null)
                StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        if (currentHealth <= 0)
            Die();
    }

    private IEnumerator HitFlashRoutine()
    {
        isStunned = true;
        if (rb != null)
            rb.velocity = new Vector2(0, rb.velocity.y);
        spriteRenderer.color = Color.red;
        yield return new WaitForSeconds(0.2f);
        if (spriteRenderer != null)
            spriteRenderer.color = isBound ? new Color(0.5f, 0f, 0.8f) : originalColor;
        if (stunDuration > 0.2f)
            yield return new WaitForSeconds(stunDuration - 0.2f);
        isStunned = false;
        hitFlashCoroutine = null;
    }

    public void ApplyBind(float duration, Vector3 exactPos)
    {
        if (!isBound && !isDead)
        {
            transform.position = exactPos;
            StartCoroutine(BindRoutine(duration));
        }
    }

    private IEnumerator BindRoutine(float duration)
    {
        isBound = true;
        if (rb != null)
            rb.velocity = Vector2.zero;
        if (spriteRenderer != null)
            spriteRenderer.color = new Color(0.5f, 0f, 0.8f);
        if (currentChainsInstance != null)
            Destroy(currentChainsInstance);
        if (bindChainsVFXPrefab != null)
        {
            currentChainsInstance = Instantiate(bindChainsVFXPrefab, transform.position, Quaternion.identity);
            currentChainsInstance.transform.SetParent(this.transform);
        }

        yield return new WaitForSeconds(duration);
        isBound = false;
        if (spriteRenderer != null)
            spriteRenderer.color = originalColor;
        if (currentChainsInstance != null)
        {
            Destroy(currentChainsInstance);
            currentChainsInstance = null;
        }
    }

    private void Die()
    {
        isDead = true;
        StopAllCoroutines();
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
            rb.simulated = false;
        }

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
        Debug.Log($"💀 [{gameObject.name}] 처치 완료!");
        if (photonView.IsMine)
            PhotonNetwork.Destroy(gameObject);
    }

    private IEnumerator IgnorePlayerCollisionRoutine()
    {
        Collider2D myCollider = GetComponent<Collider2D>();
        if (myCollider == null)
            yield break;
        while (!isDead)
        {
            PlayerController[] players = FindObjectsOfType<PlayerController>();
            foreach (PlayerController pc in players)
            {
                Collider2D playerCollider = pc.GetComponent<Collider2D>();
                if (playerCollider != null)
                {
                    Physics2D.IgnoreCollision(myCollider, playerCollider, true);
                }
            }

            yield return new WaitForSeconds(1.0f);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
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
