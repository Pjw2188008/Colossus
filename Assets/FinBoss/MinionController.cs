using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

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
    [Header("⭐ 돌진 및 장판 패턴 설정")]
    public float dashCooldown = 8.0f;
    public float dashSpeed = 15.0f;
    public float dashDuration = 0.5f;
    public int dashDamage = 20;
    public GameObject puddlePrefab;
    [Header("⭐ 장판 생성 위치 (노드) 설정")]
    public Transform[] puddleNodes;
    public float nodeTriggerDistance = 1.0f;
    [Header("⭐ 잔상(AfterImage) 시각 효과 설정")]
    public float afterImageInterval = 0.05f;
    public float afterImageLifetime = 0.4f;
    public Color afterImageColor = new Color(1f, 1f, 1f, 0.5f);
    private float lastDashTime = 0f;
    private bool isDashing = false;
    private List<Transform> steppedNodes = new List<Transform>();
    // ⭐ 각 노드별 장판 남은 시간 기억용 딕셔너리
    private Dictionary<Transform, float> activePuddleTimers = new Dictionary<Transform, float>();
    private float puddleDuration = 4f;
    [Header("⭐ 국왕 보스 연결")]
    public FinalBossController myKing;
    private Animator anim;
    private SpriteRenderer sr;
    private Transform targetPlayer;
    private bool isFacingLeft = false;
    private float lastAttackTime = 0f;
    private Vector3 networkPosition;
    private void Awake()
    {
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        if (puddlePrefab != null)
        {
            DamagePuddle dp = puddlePrefab.GetComponent<DamagePuddle>();
            if (dp != null)
                puddleDuration = dp.duration;
        }
    }

    private void OnEnable()
    {
        currentHp = maxHp;
        networkPosition = transform.position;
        lastDashTime = Time.time;
        if (anim != null)
            anim.SetBool("isMoving", false);
        // ⭐ [핵심 버그 픽스] 다시 소환될 때 무조건 돌진 상태를 해제하여 멈춤 버그 방지!
        isDashing = false;
    }

    private void Update()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
            return;
        }

        if (isDashing)
            return;
        FindClosestPlayer();
        if (targetPlayer != null)
        {
            UpdateFacingDirection();
            if (Time.time >= lastDashTime + dashCooldown)
            {
                StartCoroutine(DashRoutine());
                return;
            }

            float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
            if (distanceToPlayer <= attackRange)
            {
                if (anim != null)
                    anim.SetBool("isMoving", false);
                if (Time.time >= lastAttackTime + attackCooldown)
                {
                    lastAttackTime = Time.time;
                    photonView.RPC(nameof(RPC_MinionAttack), RpcTarget.All);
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
                if (anim != null)
                    anim.SetBool("isMoving", true);
            }
        }
        else
        {
            if (anim != null)
                anim.SetBool("isMoving", false);
        }
    }

    private IEnumerator DashRoutine()
    {
        isDashing = true;
        lastDashTime = Time.time;
        steppedNodes.Clear();
        List<Collider2D> hitPlayersThisDash = new List<Collider2D>();
        if (anim != null)
            anim.SetBool("isMoving", false);
        photonView.RPC(nameof(RPC_SetDashVisual), RpcTarget.All, true);
        float dirX = isFacingLeft ? -1f : 1f;
        Vector2 dashDir = new Vector2(dirX, 0f);
        float timer = 0f;
        while (timer < dashDuration)
        {
            Vector2 nextPos = (Vector2)transform.position + dashDir * dashSpeed * Time.deltaTime;
            if (roomMinX != null && roomMaxX != null)
                nextPos.x = Mathf.Clamp(nextPos.x, roomMinX.position.x, roomMaxX.position.x);
            transform.position = nextPos;
            // 1. 장판 생성 노드 밟기 판정
            if (puddleNodes != null)
            {
                foreach (Transform node in puddleNodes)
                {
                    if (node == null)
                        continue;
                    if (!steppedNodes.Contains(node) && Vector2.Distance(transform.position, node.position) <= nodeTriggerDistance)
                    {
                        steppedNodes.Add(node);
                        bool isPuddleActive = false;
                        if (activePuddleTimers.ContainsKey(node))
                        {
                            if (Time.time < activePuddleTimers[node])
                            {
                                isPuddleActive = true;
                            }
                        }

                        if (!isPuddleActive)
                        {
                            activePuddleTimers[node] = Time.time + puddleDuration;
                            photonView.RPC(nameof(RPC_SpawnPuddle), RpcTarget.All, node.position);
                        }
                    }
                }
            }

            // 2. 플레이어 몸통 박치기 판정
            Collider2D[] hitPlayers = Physics2D.OverlapBoxAll(transform.position, hitSize, 0f, playerLayer);
            foreach (Collider2D playerCol in hitPlayers)
            {
                if (!hitPlayersThisDash.Contains(playerCol))
                {
                    hitPlayersThisDash.Add(playerCol);
                    PhotonView playerPv = playerCol.GetComponent<PhotonView>();
                    if (playerPv != null)
                    {
                        playerPv.RPC("RPC_PlayerTakeDamage", RpcTarget.All, dashDamage);
                    }
                }
            }

            timer += Time.deltaTime;
            yield return null;
        }

        photonView.RPC(nameof(RPC_SetDashVisual), RpcTarget.All, false);
        isDashing = false;
        lastAttackTime = Time.time;
    }

    [PunRPC]
    private void RPC_SetDashVisual(bool isDash)
    {
        isDashing = isDash;
        if (anim != null)
            anim.SetBool("isDashing", isDash);
        if (isDash)
        {
            StartCoroutine(AfterImageRoutine());
        }
    }

    private IEnumerator AfterImageRoutine()
    {
        while (isDashing)
        {
            CreateAfterImage();
            yield return new WaitForSeconds(afterImageInterval);
        }
    }

    private void CreateAfterImage()
    {
        GameObject ghost = new GameObject("DashGhost");
        ghost.transform.position = transform.position;
        ghost.transform.localScale = transform.localScale;
        SpriteRenderer ghostSr = ghost.AddComponent<SpriteRenderer>();
        ghostSr.sprite = sr.sprite;
        ghostSr.flipX = sr.flipX;
        ghostSr.color = afterImageColor;
        ghostSr.sortingOrder = sr.sortingOrder - 1;
        StartCoroutine(FadeOutAndDestroy(ghostSr));
    }

    private IEnumerator FadeOutAndDestroy(SpriteRenderer ghostSr)
    {
        float timer = 0f;
        Color startColor = ghostSr.color;
        while (timer < afterImageLifetime)
        {
            timer += Time.deltaTime;
            float alpha = Mathf.Lerp(startColor.a, 0f, timer / afterImageLifetime);
            ghostSr.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            yield return null;
        }

        Destroy(ghostSr.gameObject);
    }

    [PunRPC]
    private void RPC_SpawnPuddle(Vector3 pos)
    {
        if (puddlePrefab != null)
        {
            pos.z = 0f;
            Instantiate(puddlePrefab, pos, Quaternion.identity);
        }
    }

    private void UpdateFacingDirection()
    {
        if (targetPlayer == null || sr == null)
            return;
        isFacingLeft = targetPlayer.position.x < transform.position.x;
        if (isSpriteOriginallyFacingLeft)
            sr.flipX = !isFacingLeft;
        else
            sr.flipX = isFacingLeft;
    }

    private void FindClosestPlayer()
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
    private void RPC_MinionAttack()
    {
        if (anim != null)
            anim.SetTrigger("doAttack");
    }

    private IEnumerator DealDamageRoutine()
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

    public void TakeDamage(int damage)
    {
        if (currentHp <= 0)
            return;
        photonView.RPC(nameof(RPC_MinionTakeDamage), RpcTarget.All, damage);
    }

    [PunRPC]
    private void RPC_MinionTakeDamage(int damage)
    {
        currentHp -= damage;
        StartCoroutine(HitVisualRoutine());
        if (currentHp <= 0)
            Die();
    }

    private IEnumerator HitVisualRoutine()
    {
        if (sr != null)
        {
            sr.color = Color.red;
            yield return new WaitForSeconds(0.1f);
            sr.color = Color.white;
        }
    }

    private void Die()
    {
        if (myKing != null)
            myKing.isPhase1Active = false;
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
            if (anim != null)
                anim.SetBool("isMoving", receivedIsMoving);
            if (sr != null)
                sr.flipX = (bool)stream.ReceiveNext();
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
                currentFacingLeft = isSpriteOriginallyFacingLeft ? !mySr.flipX : mySr.flipX;
        }

        actualOffset.x = currentFacingLeft ? -Mathf.Abs(hitOffset.x) : Mathf.Abs(hitOffset.x);
        Vector2 hitCenter = (Vector2)transform.position + actualOffset;
        Gizmos.DrawWireCube(hitCenter, hitSize);
        if (puddleNodes != null)
        {
            foreach (Transform node in puddleNodes)
            {
                if (node != null)
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawWireSphere(node.position, nodeTriggerDistance);
                    Gizmos.DrawWireCube(node.position, new Vector3(2f, 0.5f, 0f));
                }
            }
        }
    }
}
