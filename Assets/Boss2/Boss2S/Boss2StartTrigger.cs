using UnityEngine;
using Photon.Pun;

public class Boss2StartTrigger : MonoBehaviourPun
{
    [Header("방 분리 매니저 연결")]
    [Tooltip("씬에 배치해둔 Boss2Manager 오브젝트를 연결해주세요.")]
    public Boss2RoomManager roomManager;
    private bool isLocalPlayerInRange = false;
    private bool hasStarted = false;
    private void Update()
    {
        // 내 캐릭터가 범위 안에 있고, 아직 시작하지 않았으며, F키를 눌렀을 때!
        if (!hasStarted && isLocalPlayerInRange && Input.GetKeyDown(KeyCode.F))
        {
            hasStarted = true;
            // 1. 트리거를 누른 사람이 룸 매니저에게 "애들 텔레포트 시켜라!" 명령
            if (roomManager != null)
            {
                roomManager.SeparatePlayers();
            }

            // 2. 다른 플레이어들의 화면에서도 이 상호작용(포탈) 오브젝트가 사라지도록 신호 전송
            photonView.RPC(nameof(RPC_DisableTrigger), RpcTarget.All);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 들어온 게 플레이어 태그이고, 그 캐릭터가 내 화면의 캐릭터(로컬)일 때만 작동
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                isLocalPlayerInRange = true;
                Debug.Log("?? F키를 눌러 2페이즈 보스전을 시작하세요!");
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                isLocalPlayerInRange = false;
            }
        }
    }

    [PunRPC]
    private void RPC_DisableTrigger()
    {
        // 텔레포트가 시작되었으니 맵에서 상호작용 오브젝트를 비활성화합니다.
        gameObject.SetActive(false);
    }
}
