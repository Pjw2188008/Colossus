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

    // ⭐ 플레이어에게 줄 데미지 설정 추가
    [Header("공격 설정")]
    public int touchDamage = 15;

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

    // ⭐ 핵심: 몬스터의 몸체(Collider)에 무언가가 닿았을 때 계속 실행되는 함수
    private void OnCollisionStay2D(Collision2D collision)
    {
        // 닿은 물체의 태그가 "Player"인지 확인합니다.
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerController player = collision.gameObject.GetComponent<PlayerController>();
            if (player != null)
            {
                // 플레이어의 데미지 입는 함수 호출 (내부에서 무적/쿨타임 체크함)
                player.TakeDamage(touchDamage);
            }
        }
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