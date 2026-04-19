using UnityEngine;
using Photon.Pun;

public class Boss2Controller : MonoBehaviourPun, IPunObservable
{
    [Header("보스 이동 설정")]
    public float moveSpeed = 3f;
    public float attackRange = 2f; // 이 거리 안에 들어오면 멈춥니다.

    [Header("공격 설정 (n초마다 가로베기)")]
    [Tooltip("공격 쿨타임 (초)")]
    public float attackCooldown = 3.0f;

    // 가로베기 데미지 설정
    [Tooltip("가로베기 공격이 플레이어에게 입히는 데미지 수치입니다.")]
    public int slashDamage = 20;
    private float lastAttackTime = 0f;

    // 피격 판정 범위 및 기즈모 설정 (사각형)
    [Header("피격 판정 (히트박스) 설정")]
    [Tooltip("데미지가 들어가는 사각형의 크기 (가로, 세로)입니다.")]
    public Vector2 hitSize = new Vector2(3f, 1f);
    [Tooltip("보스 중심점 기준 공격 위치 (X, Y) 오프셋입니다.")]
    public Vector2 hitOffset = new Vector2(1.5f, 0.5f);
    [Tooltip("플레이어 레이어를 선택하세요.")]
    public LayerMask playerLayer;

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

    // ⭐ [수정됨] 통신 타이밍 이슈 해결을 위해 Start 대신 Awake 사용!
    void Awake()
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
            // Y축 높낮이를 무시하고 오직 X축 수평 거리만 계산합니다.
            float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);

            // 사거리 안에 들어왔고, 쿨타임도 찼다면 바로 공격!
            if (horizontalDistance <= attackRange && Time.time >= lastAttackTime + attackCooldown)
            {
                ExecuteSlashAttack();
            }
            // 사거리 밖이면 무조건 쫓아갑니다.
            else if (horizontalDistance > attackRange)
            {
                // 1. 플레이어를 향해 걷기 (이동할 목표 위치 계산)
                Vector2 groundTargetPos = new Vector2(targetPlayer.position.x, transform.position.y);
                Vector2 nextPos = Vector2.MoveTowards(transform.position, groundTargetPos, moveSpeed * Time.deltaTime);

                // 보스가 방 범위를 벗어나지 못하도록 가둡니다.
                if (roomMinX != null && roomMaxX != null)
                    nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
                if (roomMinY != null && roomMaxY != null)
                    nextPos.y = Mathf.Clamp(nextPos.y, roomMinY.position.y, roomMaxY.position.y);

                // 좌우 플립(Flip) 방향 반전 적용
                if (nextPos.x < transform.position.x)
                {
                    isFacingLeft = false;
                }
                else if (nextPos.x > transform.position.x)
                {
                    isFacingLeft = true;
                }

                // 방장의 화면에서 먼저 뒤집습니다.
                sr.flipX = isFacingLeft;

                // 실제 이동 적용
                transform.position = nextPos;

                // 애니메이션 스위치 ON (걷기)
                if (anim != null) anim.SetBool("isMoving", true);
            }
            else
            {
                // 2. 사거리 안이지만 쿨타임이 안 돌아서 멈춰있을 때 (대기 상태)
                if (targetPlayer.position.x < transform.position.x)
                    isFacingLeft = false;
                else if (targetPlayer.position.x > transform.position.x)
                    isFacingLeft = true;

                sr.flipX = isFacingLeft;

                // 애니메이션 멈춤
                if (anim != null) anim.SetBool("isMoving", false);
            }
        }
        else
        {
            // 타겟이 없으면 얌전히 대기
            if (anim != null) anim.SetBool("isMoving", false);
        }
    }

    void ExecuteSlashAttack()
    {
        lastAttackTime = Time.time; // 쿨타임 리셋

        if (anim != null) anim.SetBool("isMoving", false); // 걷기 멈춤
        photonView.RPC("RPC_TriggerSlash", RpcTarget.All); // 모든 화면에 공격 애니메이션 신호 쏘기!
    }

    [PunRPC]
    void RPC_TriggerSlash()
    {
        if (anim != null)
        {
            anim.SetTrigger("doSlash"); // 아까 설정한 애니메이터 파라미터 작동
        }
        Debug.Log("⚔️ 보스가 가로베기를 시전합니다!");
    }

    // 애니메이션 이벤트에서 호출할 피격 판정 및 데미지 적용 함수
    public void CheckHit()
    {
        // 피격 처리는 한 번만 일어나야 하므로 방장만 계산합니다.
        if (!PhotonNetwork.IsMasterClient) return;

        // 원본 이미지가 왼쪽을 보느냐 오른쪽을 보느냐에 따라 방향이 달라질 수 있습니다.
        // 현재 로직상 isFacingLeft가 true이면 오른쪽을 보고 있는 상태이므로 오프셋 적용을 맞춥니다.
        float direction = isFacingLeft ? 1f : -1f;

        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(hitOffset.x * direction, hitOffset.y);

        // 사각형 범위 내의 모든 플레이어 감지 (OverlapBoxAll 사용)
        Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(finalHitPos, hitSize, 0f, playerLayer);

        foreach (Collider2D player in hitPlayers)
        {
            Debug.Log($"💥 {player.name}에게 가로베기 명중! {slashDamage}의 데미지를 줍니다.");

            // 맞은 플레이어 오브젝트에서 PlayerController 스크립트를 가져와 데미지를 입힙니다.
            PlayerController pc = player.GetComponent<PlayerController>();

            if (pc != null)
            {
                pc.TakeDamage(slashDamage);
            }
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

    // ⭐ [수정됨] 멀티플레이 환경에서 다른 참가자들에게 방향과 걷기 상태를 안전하게(Null 체크) 부드럽게 전달!
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting) // 방장일 때: 내 상태를 보냄
        {
            // anim이 아직 연결 안 되었을 수도 있으므로 안전하게 방어 (Null 에러 방지)
            bool isMoving = (anim != null) ? anim.GetBool("isMoving") : false;
            stream.SendNext(isMoving);

            stream.SendNext(isFacingLeft); // 플립 상태 전송
        }
        else // 참가자일 때: 방장이 보낸 상태를 받음
        {
            bool receivedIsMoving = (bool)stream.ReceiveNext();
            if (anim != null)
            {
                anim.SetBool("isMoving", receivedIsMoving);
            }

            isFacingLeft = (bool)stream.ReceiveNext(); // 플립 상태 수신
            if (sr != null)
            {
                sr.flipX = isFacingLeft;
            }
        }
    }

    // 유니티 씬(Scene) 화면에서 방 범위와 '사각형 공격 기즈모'를 동시에 보여줍니다.
    private void OnDrawGizmos()
    {
        // 1. 방 범위 (초록색 네모)
        if (roomMinX != null && roomMaxX != null && roomMinY != null && roomMaxY != null)
        {
            Gizmos.color = Color.green;

            float width = roomMaxX.position.x - roomMinX.position.x;
            float height = roomMaxY.position.y - roomMinY.position.y;
            Vector3 center = new Vector3(roomMinX.position.x + width / 2f, roomMinY.position.y + height / 2f, 0f);

            Gizmos.DrawWireCube(center, new Vector3(width, height, 0f));
        }

        // 2. 공격 피격 판정 범위 (빨간색 사각형)
        // 에디터 모드에서는 SpriteRenderer의 상태로, 플레이 중일 때는 스크립트의 방향 값으로 기준을 잡습니다.
        float direction = (sr != null && sr.flipX) ? 1f : -1f;
        if (Application.isPlaying) direction = isFacingLeft ? 1f : -1f;

        Vector2 finalHitPos = (Vector2)transform.position + new Vector2(hitOffset.x * direction, hitOffset.y);

        Gizmos.color = new Color(1f, 0f, 0f, 0.5f); // 약간 투명한 빨간색
        // DrawWireSphere 대신 DrawWireCube를 사용합니다.
        Gizmos.DrawWireCube(finalHitPos, new Vector3(hitSize.x, hitSize.y, 0f));
    }
}