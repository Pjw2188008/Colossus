using UnityEngine;
using Photon.Pun;
using System.Collections;

public class FinalBossController : MonoBehaviourPun, IPunObservable
{
    [Header("⭐ 보스 이동 설정")]
    public float moveSpeed = 4f;
    public float attackRange = 2.5f;

    [Header("⭐ 방 범위 설정")]
    public Transform roomMinX;
    public Transform roomMaxX;
    public Transform roomMinY;
    public Transform roomMaxY;

    [Header("⭐ 타겟팅 설정")]
    public LayerMask playerLayer;

    [Header("⭐ 페이즈 1 연출 설정")]
    public GameObject minionObject;
    public float waitBeforeSummon = 1.0f;

    public bool isPhase1Active = false;
    private bool hasStartedEncounter = false;

    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;
    private Vector3 networkPosition;

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    void Start()
    {
        networkPosition = transform.position;

        // 시작부터 무조건 앉히기
        if (anim != null) anim.SetBool("isSitting", true);
    }

    void Update()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
            return;
        }

        FindTargetInMyRoom();

        // 1. 플레이어가 방에 들어오면 즉시 '관전 모드' 시작
        if (!hasStartedEncounter && targetPlayer != null)
        {
            hasStartedEncounter = true;
            isPhase1Active = true;
            StartCoroutine(SummonSequence());
        }

        // ⭐ [절대 고정 락] 페이즈 1(부하 살아있음) 동안에는 무조건 앉아만 있게 강제합니다!
        if (isPhase1Active)
        {
            if (anim != null)
            {
                anim.SetBool("isSitting", true);
                anim.SetBool("isMoving", false);
            }
            return; // 여기서 코드를 끊어버려서 절대 걷거나 쫓아가지 못하게 막음!
        }

        // 3. 부하가 죽고 isPhase1Active가 false가 되면 비로소 일어남
        ExecuteBossAI();
    }

    IEnumerator SummonSequence()
    {
        // 지정된 시간(예: 1초) 대기 후
        yield return new WaitForSeconds(waitBeforeSummon);

        // 지팡이 모션조차 빼버렸습니다! 
        // 그냥 시간 되면 앉은 채로 부하만 화면에 짠! 나타납니다.
        photonView.RPC("RPC_ActivateMinion", RpcTarget.All);
    }

    [PunRPC]
    void RPC_ActivateMinion()
    {
        if (minionObject != null) minionObject.SetActive(true);
    }

    void ExecuteBossAI()
    {
        // 의자에서 일어나기
        if (anim != null && anim.GetBool("isSitting"))
        {
            anim.SetBool("isSitting", false);
        }

        if (targetPlayer == null) { if (anim != null) anim.SetBool("isMoving", false); return; }

        float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);
        if (horizontalDistance > attackRange)
        {
            Vector2 targetPos = new Vector2(targetPlayer.position.x, transform.position.y);
            transform.position = Vector2.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);
            isFacingLeft = (targetPlayer.position.x < transform.position.x);
            if (sr != null) sr.flipX = isFacingLeft;
            if (anim != null) anim.SetBool("isMoving", true);
        }
        else { if (anim != null) anim.SetBool("isMoving", false); }
    }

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
            if (dist < minDistance) { minDistance = dist; targetPlayer = col.transform; }
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.position);
            stream.SendNext((anim != null) ? anim.GetBool("isMoving") : false);
            stream.SendNext(isFacingLeft);
            stream.SendNext((anim != null) ? anim.GetBool("isSitting") : false);
        }
        else
        {
            networkPosition = (Vector3)stream.ReceiveNext();
            bool receivedIsMoving = (bool)stream.ReceiveNext();
            if (anim != null) anim.SetBool("isMoving", receivedIsMoving);
            isFacingLeft = (bool)stream.ReceiveNext();
            if (sr != null) sr.flipX = isFacingLeft;
            bool receivedIsSitting = (bool)stream.ReceiveNext();
            if (anim != null) anim.SetBool("isSitting", receivedIsSitting);
        }
    }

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