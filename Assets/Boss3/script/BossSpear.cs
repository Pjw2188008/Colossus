using UnityEngine;
using Photon.Pun;

public class BossSpear : MonoBehaviourPun
{
    [Header("창 설정")]
    public float speed = 25f;    // 창의 이동 속도 (조금 더 빠르게 조절)
    public int damage = 20;      // 플레이어에게 주는 데미지
    public float lifeTime = 5f;  // 화면에 머무는 최대 시간

    [Header("회전 보정")]
    public float rotationOffset = -45f;

    [Header("충돌 대상 설정")]
    public string targetLayerName = "Player"; // 플레이어 레이어 이름
    public LayerMask obstacleLayer;           // 바닥 및 벽 레이어 (인스펙터에서 반드시 설정!)

    private Vector3 targetDir;
    private bool isFired = false;

    [PunRPC]
    public void ShootTowards(Vector3 targetPos)
    {
        // 2D 게임이므로 Z축을 강제로 맞춰줍니다.
        targetPos.z = transform.position.z;
        targetDir = (targetPos - transform.position).normalized;

        // 창이 날아가는 방향을 바라보도록 회전
        float angle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);

        isFired = true;

        if (photonView.IsMine)
        {
            Invoke("DestroySelf", lifeTime);
        }
    }

    void Update()
    {
        if (isFired && photonView.IsMine)
        {
            // 실제 이동 처리
            transform.position += targetDir * speed * Time.deltaTime;
        }
    }

    // ==========================================
    // 💥 충돌 및 데미지 처리 (땅 충돌 강화)
    // ==========================================

    private void HandleHit(Collider2D col)
    {
        if (!photonView.IsMine) return;

        GameObject hitObj = col.gameObject;

        // ⭐ 1. 먼저 바닥/벽인지 확인 (플레이어 범위에 걸리기 전에 바닥 체크 우선)
        bool isObstacleLayer = ((1 << hitObj.layer) & obstacleLayer) != 0;
        bool isGroundTag = hitObj.CompareTag("Ground");

        if (isObstacleLayer || isGroundTag)
        {
            // 플레이어의 자식 오브젝트(스킬 범위 등)가 실수로 바닥 레이어인 경우만 제외
            if (hitObj.GetComponentInParent<PlayerController>() != null) return;

            Debug.Log($"🧱 [BossSpear] 땅/벽 충돌: {hitObj.name}");
            DestroySelf();
            return; // 땅에 맞았으면 여기서 종료
        }

        // 2. 투명한 트리거(인식 범위, 스킬 범위 등)는 무시합니다.
        if (col.isTrigger) return;

        // 3. 플레이어 본체 확인
        if (hitObj.layer == LayerMask.NameToLayer(targetLayerName))
        {
            PlayerController player = hitObj.GetComponent<PlayerController>();
            if (player == null) player = hitObj.GetComponentInParent<PlayerController>();

            if (player != null && !player.isDead)
            {
                Debug.Log($"🎯 [BossSpear] 플레이어 적중: {hitObj.name}");
                player.TakeDamage(damage);
                DestroySelf();
            }
        }
    }

    // 창의 Is Trigger가 켜져 있을 때 작동
    void OnTriggerEnter2D(Collider2D col)
    {
        HandleHit(col);
    }

    // 창의 Is Trigger가 꺼져 있을 때 작동 (물리 충돌)
    void OnCollisionEnter2D(Collision2D col)
    {
        HandleHit(col.collider);
    }

    private void DestroySelf()
    {
        if (photonView.IsMine)
        {
            // 중복 파괴 방지
            isFired = false;
            PhotonNetwork.Destroy(gameObject);
        }
    }
}