using UnityEngine;
using Photon.Pun;

public class MagicArrow : MonoBehaviourPun
{
    [Header("화살 설정")]
    public float speed = 15f; // 화살이 날아가는 속도
    public int damage = 10; // 화살 한 발의 데미지
    public float lifetime = 5f; // 어딘가에 안 맞고 계속 날아갈 때 자동으로 사라지는 시간
    [Header("회전 보정 ⭐")]
    [Tooltip("화살 이미지가 엉뚱한 방향을 본다면 조절하세요. (보통 화살촉이 위(↑)를 보면 -90, 아래(↓)면 90)")]
    public float rotationOffset = 0f;
    [Header("이펙트 (선택사항)")]
    public GameObject hitEffectPrefab;
    private Vector3 moveDirection;
    private bool isFired = false;
    private void Start()
    {
        // 일정 시간이 지나면 무조건 파괴 (메모리 누수 방지)
        if (photonView.IsMine)
        {
            Invoke(nameof(DestroyArrow), lifetime);
            // ⭐ 궁극의 해결책: 보스가 발사 명령을 내리지 않는 오류가 발생해도, 0.1초 뒤 화살이 스스로 판단해 쏩니다!
            Invoke(nameof(AutoFireCheck), 0.1f);
        }
    }

    private void AutoFireCheck()
    {
        // 생성된 지 0.1초가 지났는데도 아직 발사(isFired)가 안 되었다면?
        if (!isFired)
        {
            Debug.LogWarning("⚠️ [MagicArrow] 보스의 명령 누락 감지! 화살이 스스로 플레이어를 찾아 쏩니다.");
            PlayerController[] players = FindObjectsOfType<PlayerController>();
            Transform closestPlayer = null;
            float minDist = Mathf.Infinity;
            foreach (var p in players)
            {
                if (p != null && !p.isDead)
                {
                    float dist = Vector2.Distance(transform.position, p.transform.position);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        closestPlayer = p.transform;
                    }
                }
            }

            if (closestPlayer != null)
            {
                // 플레이어의 발밑(땅)을 겨냥합니다.
                Vector3 groundPos = closestPlayer.position;
                groundPos.y -= 1.5f;
                // 스스로에게 발사 명령을 내립니다!
                photonView.RPC(nameof(ShootTowards), RpcTarget.All, groundPos);
            }
        }
    }

    [PunRPC]
    public void ShootTowards(Vector3 targetPosition)
    {
        // 1. Z축 꼬임 방지
        Vector3 myPos = transform.position;
        targetPosition.z = myPos.z;
        // 2. 정확한 방향 계산
        moveDirection = (targetPosition - myPos).normalized;
        // 3. 화살 이미지 회전
        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);
        // 4. 발사 스위치 ON
        isFired = true;
    }

    private void Update()
    {
        if (isFired)
        {
            // 화살 비행
            transform.position += moveDirection * speed * Time.deltaTime;
        }
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        if (!photonView.IsMine)
            return;
        // 보스/마법진과 충돌 무시
        if (col.CompareTag("Boss") || col.gameObject.layer == LayerMask.NameToLayer("Boss"))
            return;
        // 플레이어 피격
        if (col.CompareTag("Player"))
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc != null && !pc.isDead)
            {
                pc.TakeDamage(damage);
                HitAndDestroy();
            }
        }
        // 바닥 및 벽 피격
        else if (col.CompareTag("bossGround") || col.CompareTag("Ground") || col.CompareTag("OneWay") || col.CompareTag("Obstacle"))
        {
            HitAndDestroy();
        }
    }

    private void HitAndDestroy()
    {
        if (hitEffectPrefab != null)
        {
            PhotonNetwork.Instantiate(hitEffectPrefab.name, transform.position, Quaternion.identity);
        }

        DestroyArrow();
    }

    private void DestroyArrow()
    {
        if (gameObject != null)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
}
