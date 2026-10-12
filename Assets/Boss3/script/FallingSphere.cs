using UnityEngine;
using Photon.Pun;

public class FallingSphere : MonoBehaviourPun
{
    [Header("낙하 구체 설정")]
    public float fallSpeed = 10f; // 떨어지는 속도
    public int damage = 20; // 맞았을 때 데미지
    public float lifetime = 5f; // 땅에 안 닿았을 때 자동 소멸 시간
    [Header("이펙트 (선택사항)")]
    public GameObject explosionEffectPrefab;
    // ⭐ 중복 파괴(에러)를 막기 위한 안전장치
    private bool isDestroyed = false;
    private void Start()
    {
        if (photonView.IsMine)
        {
            Invoke(nameof(DestroySphere), lifetime);
        }
    }

    private void Update()
    {
        // 매 프레임마다 아래쪽(수직)으로 떨어집니다.
        transform.position += Vector3.down * fallSpeed * Time.deltaTime;
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        // 이미 파괴 진행 중이거나 내(방장)가 아니면 무시
        if (isDestroyed || !photonView.IsMine)
            return;
        // 보스와는 충돌 무시
        if (col.CompareTag("Boss") || col.gameObject.layer == LayerMask.NameToLayer("Boss"))
            return;
        // 1. 플레이어 피격
        if (col.CompareTag("Player"))
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc != null && !pc.isDead)
            {
                pc.TakeDamage(damage);
                HitAndDestroy();
            }
        }
        // 2. 바닥 피격 (땅에 닿으면 폭발)
        else if (col.CompareTag("bossGround") || col.CompareTag("Ground") || col.CompareTag("OneWay"))
        {
            HitAndDestroy();
        }
    }

    private void HitAndDestroy()
    {
        // ⭐ 파괴 시작을 알림 (이후의 충돌은 모두 무시됨)
        if (isDestroyed)
            return;
        isDestroyed = true;
        // 폭발 이펙트 생성
        if (explosionEffectPrefab != null)
        {
            PhotonNetwork.Instantiate(explosionEffectPrefab.name, transform.position, Quaternion.identity);
        }

        DestroySphere();
    }

    private void DestroySphere()
    {
        if (gameObject != null && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
}
