using UnityEngine;
using Photon.Pun;

public class MapSpearTrap : MonoBehaviourPun
{
    [Header("함정 설정")]
    public string spearPrefabName = "BossSpear"; // Resources 폴더에 있는 창 투사체 프리팹 이름
    public float attackCooldown = 3f;            // 창 발사 쿨타임 (몇 초마다 쏠지)

    [Header("인식 범위 설정")]
    public float detectionRange = 10f;           // 플레이어 인식 범위 (반경)
    public LayerMask playerLayer;                // 플레이어를 찾기 위한 레이어 마스크

    [Header("스폰 위치")]
    [Tooltip("창이 튀어나올 구체적인 위치 (비워두면 이 함정의 위치에서 나옵니다)")]
    public Transform spearSpawnPoint;

    private float attackTimer = 0f;

    void Update()
    {
        // 몬스터나 보스와 마찬가지로 함정의 작동(쿨타임 및 타겟 탐색)은 방장(MasterClient)만 계산합니다.
        if (!PhotonNetwork.IsConnected || !PhotonNetwork.IsMasterClient) return;

        attackTimer += Time.deltaTime;

        // 쿨타임이 찼을 때
        if (attackTimer >= attackCooldown)
        {
            Transform target = FindClosestPlayer();

            // 인식 범위 안에 살아있는 플레이어가 있다면 발사!
            if (target != null)
            {
                ShootSpear(target.position);
                attackTimer = 0f; // 쿨타임 초기화
            }
        }
    }

    // 💡 가장 가까운 플레이어를 찾는 함수
    private Transform FindClosestPlayer()
    {
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, detectionRange, playerLayer);
        float minDistance = Mathf.Infinity;
        Transform closestPlayer = null;

        foreach (Collider2D hit in hitPlayers)
        {
            PlayerController pc = hit.GetComponent<PlayerController>();
            if (pc == null) pc = hit.GetComponentInParent<PlayerController>();

            if (pc != null && !pc.isDead)
            {
                float dist = Vector2.Distance(transform.position, hit.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = hit.transform;
                }
            }
        }
        return closestPlayer;
    }

    // 💡 창을 소환하고 날려보내는 함수
    private void ShootSpear(Vector3 targetPos)
    {
        // 스폰 포인트가 설정되어 있으면 그곳에서, 아니면 함정의 현재 위치에서 스폰합니다.
        Vector3 spawnPos = spearSpawnPoint != null ? spearSpawnPoint.position : transform.position;

        // 포톤을 통해 창 오브젝트(BossSpear) 생성
        GameObject spear = PhotonNetwork.Instantiate(spearPrefabName, spawnPos, Quaternion.identity);

        BossSpear spearScript = spear.GetComponent<BossSpear>();
        if (spearScript != null)
        {
            // 창 투사체에게 대상의 위치로 날아가라고 명령!
            spearScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
        }
    }

    // 유니티 에디터에서 인식 범위를 쉽게 볼 수 있게 해주는 기능
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f); // 주황색 반투명 원
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}