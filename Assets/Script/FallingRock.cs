using UnityEngine;

public class FallingRock : MonoBehaviour
{
    public int damage = 20; // 낙석 데미지
    public GameObject breakEffect; // 부서질 때 나오는 이펙트 (파티클 등)
    // 돌이 살아서 바닥까지 못 가고 영원히 떨어지는 걸 막기 위한 수명
    public float lifeTime = 5.0f;
    private void Start()
    {
        // 5초 뒤에 자동으로 삭제 (메모리 낭비 방지)
        Destroy(gameObject, lifeTime);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 1. 플레이어에 닿았을 때
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            // 내 캐릭터가 맞았을 때만 데미지 처리 (포톤 멀티플레이 핵심!)
            if (pc != null && pc.photonView.IsMine)
            {
                pc.TakeDamage(damage);
            }

            BreakRock();
        }
        // 2. 바닥(Ground Layer)에 닿았을 때
        else if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            BreakRock();
        }
    }

    private void BreakRock()
    {
        // 파괴 이펙트가 있다면 생성
        if (breakEffect != null)
        {
            Instantiate(breakEffect, transform.position, Quaternion.identity);
        }

        // 돌 삭제
        Destroy(gameObject);
    }
}
