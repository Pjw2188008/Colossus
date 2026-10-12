using UnityEngine;
using Photon.Pun;

public class FireZone : MonoBehaviourPun
{
    [Header("불장판 데미지 설정")]
    public int damagePerTick = 2; // 1틱당 들어가는 데미지
    public float tickRate = 0.5f; // 데미지 간격 (0.5초)
    public float duration = 3.0f; // 불장판 유지 시간 (3초)
    [Tooltip("장판의 데미지 판정 반경을 설정하세요. (기즈모 빨간색 원)")]
    public float damageRadius = 2.0f;
    [Tooltip("데미지를 입을 플레이어의 레이어를 꼭 체크하세요!")]
    public LayerMask playerLayer;
    private float timer = 0f;
    private void Start()
    {
        // 생성된 지 3초(duration)가 지나면 장판이 자동으로 사라집니다.
        if (photonView.IsMine)
        {
            Invoke(nameof(RequestDestroy), duration);
        }
    }

    private void Update()
    {
        // 틱 데미지는 방장(MasterClient)만 계산해서 동기화 꼬임을 막습니다.
        if (!PhotonNetwork.IsMasterClient)
            return;
        timer += Time.deltaTime;
        // 0.5초(tickRate)가 지날 때마다 범위 내 플레이어에게 데미지를 줍니다!
        if (timer >= tickRate)
        {
            timer = 0f;
            ApplyDamageTick();
        }
    }

    private void ApplyDamageTick()
    {
        // 불장판 반경(원) 안에 들어와 있는 모든 플레이어를 찾습니다.
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, damageRadius, playerLayer);
        foreach (Collider2D hit in hitPlayers)
        {
            PlayerController pc = hit.GetComponent<PlayerController>();
            if (pc == null)
                pc = hit.GetComponentInParent<PlayerController>();
            if (pc != null && !pc.isDead)
            {
                // 0.5초마다 2(damagePerTick)의 데미지를 줍니다.
                pc.TakeDamage(damagePerTick);
            }
        }
    }

    private void RequestDestroy()
    {
        if (gameObject != null && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    // 유니티 씬(Scene) 화면에서 데미지 범위를 쉽게 눈으로 볼 수 있게 해줍니다.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, damageRadius);
    }
}
