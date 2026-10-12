using UnityEngine;
using Photon.Pun;

public class BossFireball : MonoBehaviourPun
{
    [Header("파이어볼 설정")]
    public float speed = 15f;
    public int damage = 20;
    public float lifeTime = 5f;
    [Header("회전 보정")]
    public float rotationOffset = 0f;
    [Header("충돌 대상 설정")]
    public string targetLayerName = "Player";
    public LayerMask obstacleLayer;
    [Header("이펙트 설정")]
    public GameObject impactEffectPrefab;
    private Vector3 targetDir;
    private bool isFired = false;
    private bool isDestroyed = false;
    private float spawnTime;
    private void Start()
    {
        spawnTime = Time.time;
        // 1. Z축 강제 고정
        Vector3 pos = transform.position;
        pos.z = 0f;
        transform.position = pos;
        if (transform.localScale.x == 0 || transform.localScale.y == 0)
        {
            transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
        }

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.sortingOrder = 30;
        Collider2D col = GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
            col.isTrigger = true;
    }

    [PunRPC]
    public void ShootTowards(Vector3 targetPos)
    {
        // ⭐ 핵심: 플레이어가 위/아래 어디에 있든 파이어볼의 현재 높이(Y)와 똑같이 맞춥니다.
        targetPos.y = transform.position.y;
        targetPos.z = transform.position.z;
        // 이렇게 하면 Y축 차이가 0이 되므로 무조건 좌우(X축) 일직선으로만 날아갑니다.
        targetDir = (targetPos - transform.position).normalized;
        float angle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);
        isFired = true;
        if (PhotonNetwork.IsMasterClient && photonView.IsMine)
        {
            Invoke(nameof(RequestDestroy), lifeTime);
        }
    }

    private void Update()
    {
        if (isFired && !isDestroyed)
        {
            transform.position += targetDir * speed * Time.deltaTime;
        }
    }

    private void HandleHit(Collider2D col)
    {
        if (isDestroyed)
            return;
        GameObject hitObj = col.gameObject;
        if (col.isTrigger)
            return;
        if (hitObj.GetComponent<BossBehavior>() != null || hitObj.GetComponentInParent<BossBehavior>() != null)
            return;
        // 장애물 (바닥/벽) 충돌 시
        if (((1 << hitObj.layer) & obstacleLayer) != 0)
        {
            if (hitObj.GetComponentInParent<PlayerController>() != null)
                return;
            // 소환 직후 0.2초 무적 (즉사 방지)
            if (Time.time - spawnTime < 0.2f)
                return;
            if (PhotonNetwork.IsMasterClient)
                RequestDestroy();
            return;
        }

        // 플레이어 피격 시
        if (hitObj.layer == LayerMask.NameToLayer(targetLayerName))
        {
            PlayerController pc = hitObj.GetComponent<PlayerController>();
            if (pc == null)
                pc = hitObj.GetComponentInParent<PlayerController>();
            if (pc != null && !pc.isDead && pc.photonView.IsMine)
            {
                pc.TakeDamage(damage);
                photonView.RPC(nameof(RPC_RequestDestroy), RpcTarget.MasterClient);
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
            if (impactEffectPrefab != null)
            {
                try
                {
                    PhotonNetwork.Instantiate(impactEffectPrefab.name, transform.position, Quaternion.identity);
                }
                catch
                {
                }
            }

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
