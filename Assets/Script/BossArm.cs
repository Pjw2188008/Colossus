using UnityEngine;

public class BossArm : MonoBehaviour
{
    public int damage = 40;
    private bool hasHit = false;
    // ⭐ [핵심 추가] 팔이 화면에 켜질(SetActive(true)) 때마다 유니티가 자동으로 실행해 줍니다!
    private void OnEnable()
    {
        hasHit = false; // "이제 다시 때릴 수 있음!" 상태로 자동 리셋
    }

    // 팔이 내려올 때 플레이어와 부딪히면 데미지
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasHit)
            return;
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            // 내 캐릭터일 때만 피격 판정 (포톤 동기화)
            if (pc != null && pc.photonView.IsMine)
            {
                pc.TakeDamage(damage);
                hasHit = true; // 다단 히트 방지용으로 찰칵!
            }
        }
    }

    // 혹시 매니저에서 강제로 초기화할 일이 있을까 봐 남겨둡니다.
    public void ResetHit()
    {
        hasHit = false;
    }
}
