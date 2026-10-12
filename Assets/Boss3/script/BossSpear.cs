using UnityEngine;
using Photon.Pun;

public class BossSpear : MonoBehaviourPun
{
    [Header("창 설정")]
    public float speed = 25f; // 창의 이동 속도
    public int damage = 20; // 플레이어에게 주는 데미지
    public float lifeTime = 5f; // 화면에 머무는 최대 시간
    [Header("회전 보정")]
    public float rotationOffset = -45f;
    [Header("충돌 대상 설정")]
    public string targetLayerName = "Player"; // 플레이어 레이어 이름
    public LayerMask obstacleLayer; // 바닥 및 벽 레이어
    private Vector3 targetDir;
    private bool isFired = false;
    private bool isDestroyed = false; // 중복 파괴 방지
    [PunRPC]
    public void ShootTowards(Vector3 targetPos)
    {
        targetPos.z = transform.position.z;
        targetDir = (targetPos - transform.position).normalized;
        float angle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);
        isFired = true;
        // 창의 주인(방장)만 수명 타이머를 가집니다.
        if (PhotonNetwork.IsMasterClient && photonView.IsMine)
        {
            Invoke(nameof(RequestDestroy), lifeTime);
        }
    }

    private void Update()
    {
        // 이동은 모든 클라이언트에서 각자 수행하여 끊김 없이 보이게 합니다.
        if (isFired && !isDestroyed)
        {
            transform.position += targetDir * speed * Time.deltaTime;
        }
    }

    // ==========================================
    // 💥 충돌 처리 (클라이언트 기반 판정)
    // ==========================================
    private void HandleHit(Collider2D col)
    {
        if (isDestroyed)
            return;
        GameObject hitObj = col.gameObject;
        // 1. 트리거(투명 범위)는 무조건 무시
        if (col.isTrigger)
            return;
        // 2. 바닥/벽 체크 (방장만 체크하여 동기화)
        if (((1 << hitObj.layer) & obstacleLayer) != 0)
        {
            if (hitObj.GetComponentInParent<PlayerController>() != null)
                return;
            // 바닥 충돌은 방장(Master)이 결정합니다.
            if (PhotonNetwork.IsMasterClient)
                RequestDestroy();
            return;
        }

        // 3. 플레이어 본체 확인
        if (hitObj.layer == LayerMask.NameToLayer(targetLayerName))
        {
            PlayerController pc = hitObj.GetComponent<PlayerController>();
            if (pc == null)
                pc = hitObj.GetComponentInParent<PlayerController>();
            if (pc != null && !pc.isDead)
            {
                // ⭐ 핵심: '내 캐릭터'가 창에 맞았을 때만 판정합니다 (Client-side Hit Detection)
                // 이렇게 하면 플레이어 2는 자기 화면에서 맞았을 때만 데미지를 입습니다.
                if (pc.photonView.IsMine)
                {
                    Debug.Log($"🎯 [BossSpear] 내가 창에 맞았습니다!");
                    pc.TakeDamage(damage);
                    // 방장에게 창을 지워달라고 RPC 요청
                    photonView.RPC(nameof(RPC_RequestDestroy), RpcTarget.MasterClient);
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
        if (isDestroyed)
            return;
        if (PhotonNetwork.IsMasterClient)
        {
            isDestroyed = true;
            PhotonNetwork.Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        HandleHit(col);
    }

    private void OnCollisionEnter2D(Collision2D col)
    {
        HandleHit(col.collider);
    }
}
