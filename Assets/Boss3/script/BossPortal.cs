using UnityEngine;
using Photon.Pun;

public class BossPortal : MonoBehaviourPun
{
    [Header("포탈 설정")]
    [Tooltip("플레이어가 이동할 도착 지점(빈 오브젝트)을 끌어다 넣으세요.")]
    public Transform destinationPoint;
    [Tooltip("포탈을 타기 위한 상호작용 키 (기본: F키)")]
    public KeyCode interactKey = KeyCode.F;
    [Header("부활 지점 설정")]
    [Tooltip("보스방용 부활 지점 오브젝트(BossRespawnPoint)를 여기에 드래그해서 넣어주세요.")]
    public GameObject bossRespawnPointObject;
    [Header("충돌 설정")]
    public string playerLayerName = "Player";
    private PlayerController localPlayerInRange = null;
    private void Update()
    {
        // 1. 내 캐릭터가 포탈 안에 있고 상호작용 키를 눌렀다면
        if (localPlayerInRange != null && Input.GetKeyDown(interactKey))
        {
            if (destinationPoint != null)
            {
                // ⭐ 모든 플레이어 이동 및 부활 지점 활성화를 위한 RPC 호출
                photonView.RPC(nameof(SyncPortalAction), RpcTarget.All, destinationPoint.position);
                localPlayerInRange = null;
            }
        }
    }

    [PunRPC]
    private void SyncPortalAction(Vector3 targetPos)
    {
        Debug.Log("🌌 [포탈] 보스방으로 이동하며 부활 지점을 활성화합니다.");
        // 1. 모든 플레이어를 보스방으로 이동시킴
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController pc in allPlayers)
        {
            if (pc != null && !pc.isDead)
            {
                pc.photonView.RPC("SyncTeleport", RpcTarget.All, targetPos);
            }
        }

        // 2. ⭐ 부활 지점 오브젝트를 활성화 (이제부터 죽으면 여기서 부활함)
        if (bossRespawnPointObject != null)
        {
            bossRespawnPointObject.SetActive(true);
        }
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        if (col.gameObject.layer == LayerMask.NameToLayer(playerLayerName))
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc == null)
                pc = col.GetComponentInParent<PlayerController>();
            if (pc != null && pc.photonView.IsMine && !pc.isDead)
            {
                localPlayerInRange = pc;
            }
        }
    }

    private void OnTriggerExit2D(Collider2D col)
    {
        if (localPlayerInRange != null)
        {
            if (col.gameObject == localPlayerInRange.gameObject || col.transform.parent == localPlayerInRange.transform)
            {
                localPlayerInRange = null;
            }
        }
    }
}
