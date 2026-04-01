using UnityEngine;

public class BossArm : MonoBehaviour
{
    public int damage = 40;
    private bool hasHit = false;

    // 팔이 내려올 때 플레이어와 부딪히면 데미지
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasHit) return;

        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            // 내 캐릭터일 때만 피격 판정 (포톤 동기화)
            if (pc != null && pc.photonView.IsMine)
            {
                pc.TakeDamage(damage);
                hasHit = true;
            }
        }
    }

    // 공격 시작 시 히트 판정 초기화
    public void ResetHit() { hasHit = false; }
}