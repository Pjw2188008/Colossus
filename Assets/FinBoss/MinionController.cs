using UnityEngine;
using Photon.Pun;

public class MinionController : MonoBehaviourPun, IPunObservable
{
    [Header("⭐ 부하 기본 스탯")]
    public int maxHp = 300;
    private int currentHp;
    public float moveSpeed = 3.5f;

    [Header("⭐ 인지 및 범위 설정")]
    [Tooltip("플레이어를 인지하는 반지름 거리입니다.")]
    public float detectionRange = 10f;
    public Transform roomMinX;
    public Transform roomMaxX;
    public LayerMask playerLayer;

    [Header("⭐ 스프라이트 설정")]
    [Tooltip("체크 시: 원래 왼쪽을 보는 이미지 / 체크 해제: 원래 오른쪽을 보는 이미지")]
    public bool isSpriteOriginallyFacingLeft = true;

    [Header("⭐ [핵심] 국왕 보스 연결")]
    public FinalBossController myKing;

    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;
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
        // 등장 시 애니메이터 초기화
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
            Vector2 targetPos = new Vector2(targetPlayer.position.x, transform.position.y);
            Vector2 nextPos = Vector2.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);

            if (roomMinX != null && roomMaxX != null)
                nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);

            transform.position = nextPos;

            // ⭐ [Flip 수정] 플레이어 위치에 따른 좌우 반전 로직
            UpdateFacingDirection();

            if (anim != null) anim.SetBool("isMoving", true);
        }
        else
        {
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    void UpdateFacingDirection()
    {
        if (targetPlayer == null || sr == null) return;

        // 플레이어가 내 왼쪽에 있는가?
        bool playerOnLeft = targetPlayer.position.x < transform.position.x;

        if (isSpriteOriginallyFacingLeft)
        {
            // 원래 왼쪽 보는 이미지라면: 플레이어가 왼쪽에 있을 때 flipX = false
            sr.flipX = !playerOnLeft;
        }
        else
        {
            // 원래 오른쪽 보는 이미지라면: 플레이어가 왼쪽에 있을 때 flipX = true
            sr.flipX = playerOnLeft;
        }
    }

    void FindClosestPlayer()
    {
        // ⭐ 설정한 detectionRange 범위 내에서만 플레이어를 찾습니다.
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

    // --- 데미지 및 동기화 로직 (기존과 동일) ---
    public void TakeDamage(int damage)
    {
        if (currentHp <= 0) return;
        photonView.RPC("RPC_MinionTakeDamage", RpcTarget.All, damage);
    }

    [PunRPC]
    void RPC_MinionTakeDamage(int damage)
    {
        currentHp -= damage;
        if (currentHp <= 0) Die();
    }

    void Die()
    {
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
        }
        else
        {
            networkPosition = (Vector3)stream.ReceiveNext();
            bool receivedIsMoving = (bool)stream.ReceiveNext();
            if (anim != null) anim.SetBool("isMoving", receivedIsMoving);
            if (sr != null) sr.flipX = (bool)stream.ReceiveNext();
        }
    }

    // ==========================================
    // ⭐ [기즈모] 인지 범위 시각화
    // ==========================================
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}