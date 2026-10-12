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
    // ==========================================
    // ⭐ [신규] 리셋 및 부활 시스템 설정
    // ==========================================
    [Header("⭐ 플레이어 부활(리셋) 위치")]
    [Tooltip("전멸 시 플레이어들이 안전하게 부활할 바닥 위 위치(빈 오브젝트)를 넣어주세요.")]
    public Transform playerRespawnPoint;
    [HideInInspector]
    public bool isResetting = false;
    private Vector3 initialBossPosition;
    // ⭐ 부하(Minion)의 초기 위치 기억용
    private Vector3 initialMinionLocalPos;
    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;
    private Vector3 networkPosition;
    private void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        networkPosition = transform.position;
        initialBossPosition = transform.position;
        // ⭐ 부하의 맨 처음 (의자 옆) 위치를 기억해 둡니다.
        if (minionObject != null)
        {
            initialMinionLocalPos = minionObject.transform.localPosition;
        }

        if (anim != null)
            anim.SetBool("isSitting", true);
    }

    private void Update()
    {
        if (isResetting)
            return;
        if (!PhotonNetwork.IsMasterClient)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
            return;
        }

        // ⭐ 1. 일단 내 방(보스방)에 플레이어가 들어왔는지부터 먼저 찾습니다.
        FindTargetInMyRoom();
        // ⭐ 2. 플레이어가 방에 들어와서 '보스전이 최초로 시작'되었는지 체크합니다.
        if (!hasStartedEncounter && targetPlayer != null)
        {
            hasStartedEncounter = true;
            isPhase1Active = true;
            StartCoroutine(SummonSequence());
        }

        // ⭐ 3. [핵심 버그 픽스] 보스전이 시작된 상태(hasStartedEncounter)일 때만! 사망 검사를 합니다.
        // 초반에 체력이 0으로 세팅되거나 다른 맵에서 죽었을 때 보스방으로 강제 납치되는 현상을 막아줍니다.
        if (hasStartedEncounter)
        {
            if (CheckPlayerDeathAndReset())
                return;
        }

        if (isPhase1Active)
        {
            if (anim != null)
            {
                anim.SetBool("isSitting", true);
                anim.SetBool("isMoving", false);
            }

            return;
        }

        ExecuteBossAI();
    }

    private bool CheckPlayerDeathAndReset()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null && (pc.isDead || pc.currentHealth <= 0))
            {
                Debug.Log($"🚨 [최종 보스전] 플레이어 사망 감지! 연대 책임으로 1페이즈(부하 소환)로 리셋됩니다.");
                FinalBossController[] allFinalBosses = FindObjectsOfType<FinalBossController>();
                foreach (FinalBossController boss in allFinalBosses)
                {
                    if (boss.gameObject.activeInHierarchy)
                    {
                        boss.photonView.RPC("RPC_ResetToPhase1", RpcTarget.All);
                    }
                }

                return true;
            }
        }

        return false;
    }

    [PunRPC]
    private void RPC_ResetToPhase1()
    {
        if (!gameObject.activeInHierarchy)
            return;
        isResetting = true;
        StopAllCoroutines();
        RestoreAllPlayersHealth();
        transform.position = initialBossPosition;
        if (anim != null)
        {
            anim.SetBool("isMoving", false);
            anim.SetBool("isSitting", true);
        }

        // ⭐ 부하를 강제로 끄고, 맨 처음 대기하던 예쁜 위치로 강제 복귀시킵니다.
        if (minionObject != null)
        {
            minionObject.SetActive(false);
            minionObject.transform.localPosition = initialMinionLocalPos;
        }

        StartCoroutine(Phase1ResetRoutine());
    }

    private IEnumerator Phase1ResetRoutine()
    {
        yield return new WaitForSeconds(2.0f);
        hasStartedEncounter = false;
        isPhase1Active = false;
        isResetting = false;
        Debug.Log($"🔄 [최종 보스전] 1페이즈 완벽 리셋 완료! 다시 유저를 기다립니다.");
    }

    // ==========================================
    // ⭐ 땅 꺼짐 방지 & 각자 방으로 텔레포트
    // ==========================================
    private void RestoreAllPlayersHealth()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PlayerController pc = p.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.currentHealth = pc.maxHealth;
                // 내 캐릭터일 경우 물리력 초기화 및 위치 조정
                if (pc.photonView.IsMine)
                {
                    if (pc.isDead)
                    {
                        pc.ReviveAndTeleport();
                    }

                    // 1. 낙하 가속도(Velocity) 강제 초기화!
                    Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
                    if (rb != null)
                    {
                        rb.velocity = Vector2.zero;
                        rb.angularVelocity = 0f;
                    }

                    // 2. 사망 시 꺼졌을 수도 있는 콜라이더 강제 활성화
                    Collider2D col = p.GetComponent<Collider2D>();
                    if (col != null)
                        col.enabled = true;
                    // 3. 내 캐릭터를 내 방의 보스만 당겨갈 수 있도록 제한!
                    bool isRoom1Boss = gameObject.name.Contains("Room1");
                    bool iAmMaster = PhotonNetwork.IsMasterClient;
                    // 방장(P1)은 Room1 보스의 명령만, 게스트(P2)는 Room2 보스의 명령만 듣습니다.
                    if ((isRoom1Boss && iAmMaster) || (!isRoom1Boss && !iAmMaster))
                    {
                        if (playerRespawnPoint != null)
                        {
                            p.transform.position = playerRespawnPoint.position;
                        }
                    }
                }
            }
        }
    }

    private IEnumerator SummonSequence()
    {
        yield return new WaitForSeconds(waitBeforeSummon);
        photonView.RPC(nameof(RPC_ActivateMinion), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_ActivateMinion()
    {
        if (minionObject != null)
            minionObject.SetActive(true);
    }

    private void ExecuteBossAI()
    {
        if (anim != null && anim.GetBool("isSitting"))
        {
            anim.SetBool("isSitting", false);
        }

        if (targetPlayer == null)
        {
            if (anim != null)
                anim.SetBool("isMoving", false);
            return;
        }

        float horizontalDistance = Mathf.Abs(transform.position.x - targetPlayer.position.x);
        if (horizontalDistance > attackRange)
        {
            Vector2 targetPos = new Vector2(targetPlayer.position.x, transform.position.y);
            transform.position = Vector2.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);
            isFacingLeft = (targetPlayer.position.x < transform.position.x);
            if (sr != null)
                sr.flipX = isFacingLeft;
            if (anim != null)
                anim.SetBool("isMoving", true);
        }
        else
        {
            if (anim != null)
                anim.SetBool("isMoving", false);
        }
    }

    private void FindTargetInMyRoom()
    {
        targetPlayer = null;
        if (roomMinX == null || roomMaxX == null || roomMinY == null || roomMaxY == null)
            return;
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
            if (anim != null)
                anim.SetBool("isMoving", receivedIsMoving);
            isFacingLeft = (bool)stream.ReceiveNext();
            if (sr != null)
                sr.flipX = isFacingLeft;
            bool receivedIsSitting = (bool)stream.ReceiveNext();
            if (anim != null)
                anim.SetBool("isSitting", receivedIsSitting);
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
