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

    [Header("이동 설정")]
    public float moveSpeed = 2f;
    public Transform leftPoint;
    public Transform rightPoint;
    private float fixedLeftX;
    private float fixedRightX;
    private int moveDirection = 1;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Animator anim;
    private Color originalColor;

    [Header("상태 변수")]
    public bool isBound = false;
    private bool isStunned = false;
    private bool isMoving = false; // ⭐ 이 변수를 통해 애니메이션을 동기화합니다.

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
    }

    void Update()
    {
        if (anim == null) return;

        // 1. 방장(MasterClient)일 때: 물리 속도를 계산하여 움직임 여부를 결정합니다.
        if (PhotonNetwork.IsMasterClient)
        {
            bool movingNow = Mathf.Abs(rb.velocity.x) > 0.01f && !isStunned && !isBound;

            if (isMoving != movingNow)
            {
                isMoving = movingNow;
                anim.SetBool("monstermove", isMoving); // 방장 화면 애니메이션 적용
            }
        }
        // 2. 손님(Player 2)일 때: 방장이 보내준 isMoving 값을 그대로 애니메이터에 꽂아 넣습니다.
        else
        {
            anim.SetBool("monstermove", isMoving);
        }
    }

    void FixedUpdate()
    {
        // 이동 로직은 오직 방장(MasterClient)만 수행하여 위치 동기화 유지
        if (PhotonNetwork.IsMasterClient && !isStunned && !isBound)
        {
            MovePatrol();
        }
    }

    void MovePatrol()
    {
        float currentX = transform.position.x;

        // 범위 체크 및 방향 전환
        if (currentX >= fixedRightX && moveDirection == 1) { moveDirection = -1; Flip(); }
        else if (currentX <= fixedLeftX && moveDirection == -1) { moveDirection = 1; Flip(); }

        rb.velocity = new Vector2(moveDirection * moveSpeed, rb.velocity.y);
    }

    void Flip()
    {
        Vector3 localScale = transform.localScale;
        localScale.x = Mathf.Abs(localScale.x) * moveDirection;
        transform.localScale = localScale;
    }

    // --- 피격 로직 ---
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

        Debug.Log($"💥 [{gameObject.name}] 피격! 받은 데미지: {damage} / 남은 체력: {currentHealth}/{maxHealth}");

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

        yield return new WaitForSeconds(duration);

        isBound = false;
        if (spriteRenderer != null) spriteRenderer.color = originalColor;
    }

    void Die()
    {
        Debug.Log($"💀 [{gameObject.name}] 처치 완료!");
        if (photonView.IsMine) PhotonNetwork.Destroy(gameObject);
    }

    // ⭐ 핵심 동기화 구간: 방장의 상태를 Player 2에게 실시간으로 쏴줍니다!
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 방장 -> 손님으로 데이터 전송
            stream.SendNext(transform.localScale.x);
            stream.SendNext(isBound);
            stream.SendNext(isStunned);
            stream.SendNext(isMoving); // 걷기 애니메이션 상태 전송
        }
        else
        {
            // 손님 -> 방장 데이터 수신
            float scaleX = (float)stream.ReceiveNext();
            isBound = (bool)stream.ReceiveNext();
            isStunned = (bool)stream.ReceiveNext();
            isMoving = (bool)stream.ReceiveNext(); // 걷기 애니메이션 상태 수신

            transform.localScale = new Vector3(scaleX, transform.localScale.y, transform.localScale.z);
        }
    }
}