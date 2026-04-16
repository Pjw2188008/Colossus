using UnityEngine;
using Photon.Pun;

public class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    [Header("보스 이동 설정")]
    public float moveSpeed = 3f;
    public float attackRange = 2f; // 이 거리 안에 들어오면 멈춥니다.

    [Header("방 범위 설정 (빈 오브젝트 연결)")]
    [Tooltip("방의 가장 왼쪽 끝 위치")]
    public Transform roomMinX;
    [Tooltip("방의 가장 오른쪽 끝 위치")]
    public Transform roomMaxX;
    [Tooltip("방의 가장 아래쪽(바닥) 위치")]
    public Transform roomMinY;
    [Tooltip("방의 가장 위쪽(천장) 위치")]
    public Transform roomMaxY;

    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;

    // 보스가 현재 바라보는 방향을 저장 (멀티 동기화용)
    private bool isFacingLeft = false;

    void Start()
    {
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        // 💡 보스의 움직임과 방향 판단은 무조건 방장(MasterClient)만 수행합니다!
        if (!PhotonNetwork.IsMasterClient) return;

        FindTargetInMyRoom();

        if (targetPlayer != null)
        {
            // ⭐ 수정됨: Y축 높낮이를 무시하고 오직 X축 수평 거리만 계산합니다.
            float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);

            if (horizontalDistance > attackRange)
            {
                // ⭐ 수정됨: 목표 위치의 Y값을 보스의 현재 Y값으로 고정하여 지면 이동만 하도록 처리합니다.
                Vector2 groundTargetPos = new Vector2(targetPlayer.position.x, transform.position.y);
                Vector2 nextPos = Vector2.MoveTowards(transform.position, groundTargetPos, moveSpeed * Time.deltaTime);

                // 보스가 방 범위를 벗어나지 못하도록 가둡니다.
                if (roomMinX != null && roomMaxX != null)
                    nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
                if (roomMinY != null && roomMaxY != null)
                    nextPos.y = Mathf.Clamp(nextPos.y, roomMinY.position.y, roomMaxY.position.y);

                // 좌우 플립(Flip) 방향 반전 적용
                // 다음 X 좌표가 현재 X 좌표보다 작으면 왼쪽으로 가는 중 (원본이 왼쪽을 보므로 flipX = false)
                if (nextPos.x < transform.position.x)
                {
                    isFacingLeft = false;
                }
                // 다음 X 좌표가 현재 X 좌표보다 크면 오른쪽으로 가는 중 (오른쪽을 보게 하려면 flipX = true)
                else if (nextPos.x > transform.position.x)
                {
                    isFacingLeft = true;
                }

                // 방장의 화면에서 먼저 뒤집습니다.
                sr.flipX = isFacingLeft;

                // 실제 이동 적용
                transform.position = nextPos;

                // 애니메이션 스위치 ON (걷기)
                anim.SetBool("isMoving", true);
            }
            else
            {
                // 멈췄을 때 바라보는 방향도 반전 적용
                if (targetPlayer.position.x < transform.position.x)
                    isFacingLeft = false;
                else if (targetPlayer.position.x > transform.position.x)
                    isFacingLeft = true;

                sr.flipX = isFacingLeft;

                // 애니메이션 멈춤
                anim.SetBool("isMoving", false);

                // (나중에 여기에 기본 공격 로직 추가)
            }
        }
        else
        {
            // 타겟이 없으면 얌전히 대기
            anim.SetBool("isMoving", false);
        }
    }

    // 내 방에 있는 플레이어만 찾기
    void FindTargetInMyRoom()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float minDistance = Mathf.Infinity;
        targetPlayer = null;

        // 범위가 설정되어 있지 않으면 타겟을 찾지 않습니다.
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null) return;

        foreach (GameObject p in players)
        {
            Vector3 pPos = p.transform.position;

            // 플레이어가 설정한 '내 방 안'에 있는지 확인합니다.
            bool isInsideRoom = pPos.x >= roomMinX.position.x && pPos.x <= roomMaxX.position.x &&
                                pPos.y >= roomMinY.position.y && pPos.y <= roomMaxY.position.y;

            if (isInsideRoom)
            {
                float dist = Vector2.Distance(transform.position, pPos);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    targetPlayer = p.transform;
                }
            }
        }
    }

    // 멀티플레이 환경에서 다른 참가자들에게 방향과 걷기 상태를 부드럽게 전달!
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting) // 방장일 때: 내 상태를 보냄
        {
            stream.SendNext(anim.GetBool("isMoving"));
            stream.SendNext(isFacingLeft); // 플립 상태 전송
        }
        else // 참가자일 때: 방장이 보낸 상태를 받음
        {
            anim.SetBool("isMoving", (bool)stream.ReceiveNext());
            isFacingLeft = (bool)stream.ReceiveNext(); // 플립 상태 수신

            // 참가자 화면에서도 받은 방향대로 뒤집어줌!
            if (sr != null)
            {
                sr.flipX = isFacingLeft;
            }
        }
    }

    // 유니티 씬(Scene) 화면에서 방의 범위를 초록색 박스로 보여줍니다.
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
    }
}