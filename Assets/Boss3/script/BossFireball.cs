using UnityEngine;
using Photon.Pun;

public class BossFireball : MonoBehaviourPun
{
    [Header("파이어볼 설정")]
    public float speed = 15f;    // 파이어볼 날아가는 속도
    public int damage = 20;      // 플레이어에게 주는 데미지
    public float lifeTime = 5f;  // 화면에 머무는 최대 시간 (영원히 날아감 방지)

    [Header("회전 보정")]
    [Tooltip("파이어볼의 꼬리가 올바른 방향을 향하도록 각도를 조절하세요. (주로 0, 90, 180, -90 중 하나)")]
    public float rotationOffset = 0f;

    [Header("충돌 대상 설정")]
    public string targetLayerName = "Player"; // 플레이어 레이어
    public LayerMask obstacleLayer;           // 바닥 및 벽 레이어 (필수 설정!)

    [Header("이펙트 설정")]
    public GameObject impactEffectPrefab;     // 부딪혔을 때 터지는 이펙트 (선택 사항)

    private Vector3 targetDir;
    private bool isFired = false;
    private bool isDestroyed = false; // 중복 파괴 방지

    [PunRPC]
    public void ShootTowards(Vector3 targetPos)
    {
        targetPos.z = transform.position.z;
        targetDir = (targetPos - transform.position).normalized;

        // 날아가는 방향에 맞춰 파이어볼 회전 (꼬리가 자연스럽게 따라가도록)
        float angle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);

        isFired = true;

        // 파이어볼의 주인(방장)만 수명 타이머를 가집니다.
        if (PhotonNetwork.IsMasterClient && photonView.IsMine)
        {
            Invoke("RequestDestroy", lifeTime);
        }
    }

    void Update()
    {
        // 렉 없이 부드럽게 보이도록 모든 클라이언트가 각자 이동 연산을 수행합니다.
        if (isFired && !isDestroyed)
        {
            transform.position += targetDir * speed * Time.deltaTime;
        }
    }

    // ==========================================
    // 🔥 충돌 처리 (클라이언트 기반 정밀 판정)
    // ==========================================

    private void HandleHit(Collider2D col)
    {
        if (isDestroyed) return;

        GameObject hitObj = col.gameObject;

        // 1. 투명한 범위(Trigger)는 무조건 무시합니다. (P2 판정 버그 방지)
        if (col.isTrigger) return;

        // 2. 장애물 (바닥/벽) 체크
        if (((1 << hitObj.layer) & obstacleLayer) != 0)
        {
            // 플레이어의 스킬 등이 실수로 장애물 레이어에 속할 경우 통과
            if (hitObj.GetComponentInParent<PlayerController>() != null) return;

            // 바닥/벽 충돌은 방장만 판정하여 삭제 명령을 내립니다.
            if (PhotonNetwork.IsMasterClient)
            {
                RequestDestroy();
            }
            return;
        }

        // 3. 플레이어 본체 확인
        if (hitObj.layer == LayerMask.NameToLayer(targetLayerName))
        {
            PlayerController pc = hitObj.GetComponent<PlayerController>();
            if (pc == null) pc = hitObj.GetComponentInParent<PlayerController>();

            if (pc != null && !pc.isDead)
            {
                // ⭐ 맞는 사람(피격자) 본인의 화면에서만 충돌 판정 및 데미지 처리를 합니다.
                if (pc.photonView.IsMine)
                {
                    Debug.Log($"🔥 [파이어볼] 내가 맞았습니다! (데미지: {damage})");
                    pc.TakeDamage(damage);

                    // 맞은 사람이 방장에게 "나 맞았으니 파이어볼 지워줘" 라고 요청합니다.
                    photonView.RPC("RPC_RequestDestroy", RpcTarget.MasterClient);
                }
            }
        }
    }

    [PunRPC]
    private void RPC_RequestDestroy()
    {
        RequestDestroy();
    }

    private void RequestDestroy()
    {
        if (isDestroyed) return;

        if (PhotonNetwork.IsMasterClient)
        {
            isDestroyed = true;

            // 충돌 이펙트가 지정되어 있다면 생성합니다.
            if (impactEffectPrefab != null)
            {
                PhotonNetwork.Instantiate(impactEffectPrefab.name, transform.position, Quaternion.identity);
            }

            PhotonNetwork.Destroy(gameObject);
        }
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        HandleHit(col);
    }

    void OnCollisionEnter2D(Collision2D col)
    {
        HandleHit(col.collider);
    }
}