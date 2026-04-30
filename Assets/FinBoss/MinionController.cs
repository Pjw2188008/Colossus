using UnityEngine;
using Photon.Pun;
using System.Collections;

public class MinionController : MonoBehaviourPun, IPunObservable
{
    [Header("⭐ 부하 기본 스탯")]
    public int maxHp = 300;
    private int currentHp;
    public float moveSpeed = 3.5f;

    [Header("⭐ 인지 및 추적 설정")]
    public float detectionRange = 10f;
    public Transform roomMinX;
    public Transform roomMaxX;
    public LayerMask playerLayer;

    [Header("⭐ 스프라이트 설정")]
    public bool isSpriteOriginallyFacingLeft = true;

    [Header("⭐ 공격 및 사거리 설정")]
    public float attackRange = 1.5f;
    public float attackCooldown = 2.0f;
    public int attackDamage = 15;
    public float damageDelay = 0.3f;

    [Header("⭐ 피격 판정 (히트박스) 설정")]
    public Vector2 hitSize = new Vector2(2f, 1.5f);
    public Vector2 hitOffset = new Vector2(1f, 0f);

    [Header("⭐ 국왕 보스 연결")]
    public FinalBossController myKing;

    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;
    private float lastAttackTime = 0f;
    private Vector3 networkPosition;

    void Awake()
    {
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
    }

    void OnEnable()
    {
        currentHp = maxHp;
        networkPosition = transform.position;
        if (anim != null) anim.SetBool("isMoving", false);
    }

    void Update()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
            return;
        }

        FindClosestPlayer();

        if (targetPlayer != null)
        {
            UpdateFacingDirection();

            float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);

            if (distanceToPlayer <= attackRange)
            {
                if (anim != null) anim.SetBool("isMoving", false);

                if (Time.time >= lastAttackTime + attackCooldown)
                {
                    lastAttackTime = Time.time;
                    photonView.RPC("RPC_MinionAttack", RpcTarget.All);
                    StartCoroutine(DealDamageRoutine());
                }
            }
            else
            {
                Vector2 targetPos = new Vector2(targetPlayer.position.x, transform.position.y);
                Vector2 nextPos = Vector2.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);

                if (roomMinX != null && roomMaxX != null)
                    nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);

                transform.position = nextPos;
                if (anim != null) anim.SetBool("isMoving", true);
            }
        }
        else
        {
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    void UpdateFacingDirection()
    {
        if (targetPlayer == null || sr == null) return;

        isFacingLeft = targetPlayer.position.x < transform.position.x;

        if (isSpriteOriginallyFacingLeft) sr.flipX = !isFacingLeft;
        else sr.flipX = isFacingLeft;
    }

    void FindClosestPlayer()
    {
        Collider2D[] players = Physics2D.OverlapCircleAll(transform.position, detectionRange, playerLayer);
        float minDist = Mathf.Infinity;
        targetPlayer = null;

        foreach (Collider2D p in players)
        {
            float dist = Vector2.Distance(transform.position, p.transform.position);
            if (dist < minDist)
            {
                minDist = dist;
                targetPlayer = p.transform;
            }
        }
    }

    [PunRPC]
    void RPC_MinionAttack()
    {
        if (anim != null) anim.SetTrigger("doAttack");
    }

    IEnumerator DealDamageRoutine()
    {
        yield return new WaitForSeconds(damageDelay);

        Vector2 actualOffset = hitOffset;
        actualOffset.x = isFacingLeft ? -Mathf.Abs(hitOffset.x) : Mathf.Abs(hitOffset.x);

        Vector2 hitCenter = (Vector2)transform.position + actualOffset;

        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(hitCenter, hitSize, 0f, playerLayer);

        foreach (Collider2D player in hitPlayers)
        {
            PhotonView playerPv = player.GetComponent<PhotonView>();

            if (playerPv != null)
            {
                playerPv.RPC("RPC_PlayerTakeDamage", RpcTarget.All, attackDamage);
            }
        }
    }

    // ==========================================
    // ⭐ 데미지 처리 및 피격 효과(타격감) 로직
    // ==========================================
    public void TakeDamage(int damage)
    {
        if (currentHp <= 0) return;
        photonView.RPC("RPC_MinionTakeDamage", RpcTarget.All, damage);
    }

    [PunRPC]
    void RPC_MinionTakeDamage(int damage)
    {
        currentHp -= damage;
        Debug.Log($"🩸 부하 몬스터 피격! 남은 체력: {currentHp} / {maxHp}");

        // ⭐ 맞았을 때 빨갛게 깜빡이는 코루틴 실행
        StartCoroutine(HitVisualRoutine());

        if (currentHp <= 0)
        {
            Die();
        }
    }

    // ⭐ 부하가 데미지를 입으면 잠시 빨갛게 변하는 타격감 효과
    IEnumerator HitVisualRoutine()
    {
        if (sr != null)
        {
            sr.color = Color.red;
            yield return new WaitForSeconds(0.1f);
            sr.color = Color.white;
        }
    }

    void Die()
    {
        Debug.Log($"💀 부하 몬스터 사망! 국왕이 깨어납니다!");
        if (myKing != null) myKing.isPhase1Active = false;
        gameObject.SetActive(false);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.position);
            stream.SendNext((anim != null) ? anim.GetBool("isMoving") : false);
            stream.SendNext(sr.flipX);
            stream.SendNext(isFacingLeft);
        }
        else
        {
            networkPosition = (Vector3)stream.ReceiveNext();
            bool receivedIsMoving = (bool)stream.ReceiveNext();
            if (anim != null) anim.SetBool("isMoving", receivedIsMoving);
            if (sr != null) sr.flipX = (bool)stream.ReceiveNext();
            isFacingLeft = (bool)stream.ReceiveNext();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.yellow;
        Vector2 actualOffset = hitOffset;

        bool currentFacingLeft = isFacingLeft;
        if (!Application.isPlaying)
        {
            SpriteRenderer mySr = GetComponent<SpriteRenderer>();
            if (mySr != null)
            {
                currentFacingLeft = isSpriteOriginallyFacingLeft ? !mySr.flipX : mySr.flipX;
            }
        }

        actualOffset.x = currentFacingLeft ? -Mathf.Abs(hitOffset.x) : Mathf.Abs(hitOffset.x);

        Vector2 hitCenter = (Vector2)transform.position + actualOffset;
        Gizmos.DrawWireCube(hitCenter, hitSize);
    }
}