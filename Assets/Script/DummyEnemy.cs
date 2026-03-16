using UnityEngine;
using System.Collections;
using Photon.Pun;

public class DummyEnemy : MonoBehaviourPun
{
    [Header("더미 설정")]
    public int maxHealth = 100;
    private int currentHealth;

    [Header("이동 설정")]
    public float moveSpeed = 2f;
    public float patrolDistance = 3f;

    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private Rigidbody2D rb;

    private float startX;
    private int moveDirection = 1;

    public bool isBound = false;

    void Start()
    {
        currentHealth = maxHealth;
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();

        startX = transform.position.x;

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }
    }

    void Update()
    {
        if (isBound) return;

        // ⭐ 핵심: 몬스터 이동은 '방장(MasterClient)'의 컴퓨터에서만 스스로 연산하게 만듭니다.
        // 참가자의 컴퓨터에서는 위치를 받아오기만 할 것입니다.
        if (PhotonNetwork.IsMasterClient)
        {
            MovePatrol();
        }
    }

    void MovePatrol()
    {
        if (rb == null) return;

        float currentX = transform.position.x;

        if (currentX >= startX + patrolDistance && moveDirection == 1)
        {
            moveDirection = -1;
            Flip();
        }
        else if (currentX <= startX - patrolDistance && moveDirection == -1)
        {
            moveDirection = 1;
            Flip();
        }

        rb.velocity = new Vector2(moveDirection * moveSpeed, rb.velocity.y);
    }

    void Flip()
    {
        Vector3 localScale = transform.localScale;
        localScale.x *= -1f;
        transform.localScale = localScale;
    }

    public void TakeDamage(int damage)
    {
        if (photonView != null)
        {
            photonView.RPC("SyncTakeDamage", RpcTarget.All, damage);
        }
        else
        {
            SyncTakeDamage(damage);
        }
    }

    [PunRPC]
    public void SyncTakeDamage(int damage)
    {
        currentHealth -= damage;
        Debug.Log($"💥 {gameObject.name} 타격 받음! 데미지: {damage} / 남은 체력: {currentHealth}");

        if (spriteRenderer != null)
        {
            StartCoroutine(HitFlashRoutine());
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = Color.red;
        yield return new WaitForSeconds(0.1f);

        if (spriteRenderer != null)
        {
            spriteRenderer.color = isBound ? new Color(0.5f, 0f, 0.8f) : originalColor;
        }
    }

    // ⭐ 핵심: exactPos(Q키를 맞았을 때의 정확한 위치) 변수가 추가되었습니다.
    public void ApplyBind(float duration, Vector3 exactPos)
    {
        if (!isBound)
        {
            // 무전을 받은 즉시, 보스를 그 좌표로 강제 텔레포트시켜 멱살을 잡습니다!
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
        Debug.Log($"💀 {gameObject.name} 처치 완료!");
        Destroy(gameObject);
    }

    private void OnDrawGizmos()
    {
        float drawStartX = Application.isPlaying ? startX : transform.position.x;
        Vector3 centerPos = new Vector3(drawStartX, transform.position.y, transform.position.z);

        Vector3 leftBound = centerPos + Vector3.left * patrolDistance;
        Vector3 rightBound = centerPos + Vector3.right * patrolDistance;

        Gizmos.color = Color.green;
        Gizmos.DrawLine(leftBound, rightBound);

        Gizmos.color = Color.red;
        Gizmos.DrawLine(leftBound + Vector3.up * 0.5f, leftBound + Vector3.down * 0.5f);
        Gizmos.DrawLine(rightBound + Vector3.up * 0.5f, rightBound + Vector3.down * 0.5f);
    }
}