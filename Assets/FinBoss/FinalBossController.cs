using UnityEngine;
using Photon.Pun;

public class FinalBossController : MonoBehaviourPun, IPunObservable
{
    [Header("⭐ 보스 이동 설정")]
    public float moveSpeed = 4f;
    [Tooltip("보스가 공격하기 위해 플레이어에게 접근하는 사거리")]
    public float attackRange = 2.5f;

    [Header("⭐ 방 범위 설정 (보스가 나가지 못하는 구역)")]
    public Transform roomMinX;
    public Transform roomMaxX;
    public Transform roomMinY;
    public Transform roomMaxY;

    [Header("⭐ 타겟팅 설정")]
    [Tooltip("플레이어로 인식할 레이어를 선택하세요.")]
    public LayerMask playerLayer;

    // 내부 컴포넌트
    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;

    // ⭐ [신규 추가] 2P에게 위치를 부드럽게 전송하기 위한 변수
    private Vector3 networkPosition;

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();

        // 처음 시작할 때 엉뚱한 곳으로 날아가지 않게 초기 위치 저장
        networkPosition = transform.position;
    }

    void Update()
    {
        // ==================================================
        // 🎮 [2P (게스트) 전용 처리]
        // 방장이 계산해서 보내준 좌표로 부드럽게(Lerp) 따라갑니다.
        // ==================================================
        if (!PhotonNetwork.IsMasterClient)
        {
            // 방장이 보낸 위치로 스르륵 이동
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
            return; // 2P는 AI 계산을 스스로 하지 않고 여기서 멈춥니다!
        }


        // ==================================================
        // 👑 [1P (방장) 전용 AI 연산]
        // ==================================================

        // 1. 내 방 안에서 '플레이어 레이어'를 가진 타겟 찾기
        FindTargetInMyRoom();

        // 2. 타겟(플레이어)이 방 안에 있다면 무조건 쫓아갑니다!
        if (targetPlayer != null)
        {
            float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);

            // 타겟이 공격 사거리보다 멀리 있을 때만 이동
            if (horizontalDistance > attackRange)
            {
                // 플레이어의 X 좌표를 향해 이동
                Vector2 groundTargetPos = new Vector2(targetPlayer.position.x, transform.position.y);
                Vector2 nextPos = Vector2.MoveTowards(transform.position, groundTargetPos, moveSpeed * Time.deltaTime);

                // 보스가 방 밖으로 나가지 못하게 경계선으로 가둡니다
                if (roomMinX != null && roomMaxX != null)
                    nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
                if (roomMinY != null && roomMaxY != null)
                    nextPos.y = Mathf.Clamp(nextPos.y, roomMinY.position.y, roomMaxY.position.y);

                // 보스가 바라보는 방향(좌/우 반전) 설정
                if (nextPos.x < transform.position.x) isFacingLeft = false;
                else if (nextPos.x > transform.position.x) isFacingLeft = true;

                if (sr != null) sr.flipX = isFacingLeft;

                transform.position = nextPos;

                if (anim != null) anim.SetBool("isMoving", true);
            }
            else
            {
                if (anim != null) anim.SetBool("isMoving", false);

                if (targetPlayer.position.x < transform.position.x) isFacingLeft = false;
                else if (targetPlayer.position.x > transform.position.x) isFacingLeft = true;
                if (sr != null) sr.flipX = isFacingLeft;
            }
        }
        else
        {
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    // ==========================================
    // ⭐ 타겟 탐색 로직
    // ==========================================
    void FindTargetInMyRoom()
    {
        targetPlayer = null;

        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null) return;

        Vector2 pointA = new Vector2(roomMinX.position.x, roomMinY.position.y);
        Vector2 pointB = new Vector2(roomMaxX.position.x, roomMaxY.position.y);

        Collider2D[] playersInRoom = Physics2D.OverlapAreaAll(pointA, pointB, playerLayer);

        float minDistance = Mathf.Infinity;

        foreach (Collider2D col in playersInRoom)
        {
            float dist = Vector2.Distance(transform.position, col.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                targetPlayer = col.transform;
            }
        }
    }

    // ==========================================
    // ⭐ 멀티플레이 동기화 (위치, 움직임, 좌우 반전)
    // ==========================================
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // ⭐ [방장] 계산된 현재 위치(좌표)와 애니메이션 상태를 2P에게 쏩니다!
            stream.SendNext(transform.position);
            stream.SendNext((anim != null) ? anim.GetBool("isMoving") : false);
            stream.SendNext(isFacingLeft);
        }
        else
        {
            // ⭐ [2P] 방장이 쏴준 위치(좌표)와 애니메이션 상태를 받습니다!
            networkPosition = (Vector3)stream.ReceiveNext();

            bool receivedIsMoving = (bool)stream.ReceiveNext();
            if (anim != null) { anim.SetBool("isMoving", receivedIsMoving); }

            isFacingLeft = (bool)stream.ReceiveNext();
            if (sr != null) { sr.flipX = isFacingLeft; }
        }
    }

    // ==========================================
    // ⭐ 에디터 디버깅용 기즈모 (Gizmos)
    // ==========================================
    private void OnDrawGizmos()
    {
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            Gizmos.color = Color.green;
            float width = roomMaxX.position.x - roomMinX.position.x;
            float height = roomMaxY.position.y - roomMinY.position.y;
            Vector3 center = new Vector3(roomMinX.position.x + width / 2f, roomMinY.position.y + height / 2f, 0f);
            Gizmos.DrawWireCube(center, new Vector3(width, height, 0f));
        }

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}