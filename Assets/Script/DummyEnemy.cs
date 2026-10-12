using UnityEngine;
using System.Collections;
using Photon.Pun;

// ⭐ [수정된 부분 1] IPunObservable 인터페이스 상속 추가
// 방장(MasterClient)의 애니메이션 상태와 좌우 반전(Flip) 상태를 다른 유저들에게 보내주기 위해 필요합니다.
public class DummyEnemy : MonoBehaviourPun, IPunObservable
{
    [Header("더미 설정")]
    public int maxHealth = 100;
    private int currentHealth;
    [Header("이동 설정")]
    public float moveSpeed = 2f;
    public float patrolDistance = 3f;
    [Header("공격 설정")]
    public int touchDamage = 15;
    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private Rigidbody2D rb;
    private float startX;
    private int moveDirection = 1;
    public bool isBound = false;
    Animator anim;
    private void Start()
    {
        currentHealth = maxHealth;
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        startX = transform.position.x;
        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }

        anim = GetComponent<Animator>();
    }

    private void Update()
    {
        if (isBound)
            return;
        // ⭐ [수정된 부분 2] 이동과 애니메이션 상태 계산을 방장(MasterClient) 내부로 이동
        // 기존에는 모든 클라이언트가 Update에서 애니메이션을 체크했지만, 
        // 방장이 아닌 클라이언트는 rb.velocity가 0이므로 애니메이션이 작동하지 않았습니다.
        if (PhotonNetwork.IsMasterClient)
        {
            MovePatrol();
            // ⭐ [수정된 부분 3] rb.velocity.x == 0 대신 Mathf.Abs 사용
            // 물리 엔진 특성상 미세한 소수점 오차로 0이 아닐 때가 있어 애니메이션이 깜빡이는 버그를 방지합니다.
            if (Mathf.Abs(rb.velocity.x) > 0.1f)
                anim.SetBool("ismove", true);
            else
                anim.SetBool("ismove", false);
        }
    }

    private void MovePatrol()
    {
        if (rb == null)
            return;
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

    private void Flip()
    {
        Vector3 localScale = transform.localScale;
        localScale.x *= -1f;
        transform.localScale = localScale;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerController player = collision.gameObject.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(touchDamage);
            }
        }
    }

    public void TakeDamage(int damage)
    {
        if (photonView != null)
        {
            photonView.RPC(nameof(SyncTakeDamage), RpcTarget.All, damage);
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
        // ⭐ [수정된 부분 4] gameObject.activeInHierarchy 조건 추가
        // 몬스터가 죽어서 파괴되었는데 코루틴(HitFlashRoutine)이 실행되려 해서 발생하는 Null 에러를 막아줍니다.
        if (spriteRenderer != null && gameObject.activeInHierarchy)
        {
            StartCoroutine(HitFlashRoutine());
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private IEnumerator HitFlashRoutine()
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
        if (rb != null)
            rb.velocity = Vector2.zero;
        if (spriteRenderer != null)
            spriteRenderer.color = new Color(0.5f, 0f, 0.8f);
        yield return new WaitForSeconds(duration);
        isBound = false;
        if (spriteRenderer != null)
            spriteRenderer.color = originalColor;
    }

    private void Die()
    {
        Debug.Log($"💀 {gameObject.name} 처치 완료!");
        // ⭐ [수정된 부분 5] 로컬 Destroy 대신 포톤 네트워크 Destroy 사용 및 방장 권한 체크
        // 일반 Destroy(gameObject)를 쓰면 다른 유저의 화면에서 포톤 연결 에러가 발생합니다.
        // 또한 SyncTakeDamage가 모든 유저에게 실행되므로, 중복 파괴를 막기 위해 방장(photonView.IsMine)만 파괴를 지시합니다.
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    // ⭐ [수정된 부분 6] IPunObservable 인터페이스의 필수 구현 메서드 추가
    // 실시간으로 방장과 일반 유저 간의 애니메이션과 좌우 반전 데이터를 동기화합니다.
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 방장(MasterClient)이 자신의 애니메이션 상태와 스케일(좌우 반전)을 포톤 서버로 보냄
            stream.SendNext(anim.GetBool("ismove"));
            stream.SendNext(transform.localScale.x);
        }
        else
        {
            // 일반 클라이언트들은 방장이 보낸 데이터를 받아서 자신의 화면에 있는 몬스터에게 똑같이 적용함
            anim.SetBool("ismove", (bool)stream.ReceiveNext());
            float scaleX = (float)stream.ReceiveNext();
            transform.localScale = new Vector3(scaleX, transform.localScale.y, transform.localScale.z);
        }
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
