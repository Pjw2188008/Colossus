using UnityEngine;
using Photon.Pun;
using System.Collections;

public class PlayerOneWayPlatform : MonoBehaviourPun
{
    private Collider2D playerCollider;
    private Rigidbody2D rb;
    private GameObject currentOneWayPlatform; // 현재 밟고 있는 얇은 발판
    private void Start()
    {
        playerCollider = GetComponent<Collider2D>();
        rb = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        // 내 캐릭터일 때만 입력받기 (멀티플레이 동기화)
        if (photonView != null && !photonView.IsMine)
            return;
        // S키(또는 아래 화살표) + 스페이스바를 누르면
        if ((Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) && Input.GetKeyDown(KeyCode.Space))
        {
            // 현재 밟고 있는 발판이 있다면 하강!
            if (currentOneWayPlatform != null)
            {
                StartCoroutine(DropThroughRoutine());
            }
        }
    }

    // ⭐ 발판 위에 올라서면 그 발판을 기억합니다.
    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("OneWay"))
        {
            currentOneWayPlatform = collision.gameObject;
        }
    }

    // ⭐ 발판에서 벗어나면 기억을 지웁니다.
    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("OneWay"))
        {
            currentOneWayPlatform = null;
        }
    }

    private IEnumerator DropThroughRoutine()
    {
        // 1. 현재 밟고 있는 발판의 콜라이더를 가져옵니다.
        Collider2D platformCollider = currentOneWayPlatform.GetComponent<Collider2D>();
        // 2. 플레이어와 발판의 충돌을 무시합니다. (밑으로 떨어짐)
        Physics2D.IgnoreCollision(playerCollider, platformCollider, true);
        // 3. 살짝 아래로 밀어줘서 확실하게 떨어지게 만듭니다.
        if (rb != null)
        {
            rb.velocity = new Vector2(rb.velocity.x, -2f);
        }

        // 4. 발판을 완전히 통과할 때까지 0.4초 대기
        yield return new WaitForSeconds(0.4f);
        // 5. 다시 발판을 밟을 수 있도록 충돌을 원래대로 켜줍니다.
        if (platformCollider != null)
        {
            Physics2D.IgnoreCollision(playerCollider, platformCollider, false);
        }
    }
}
