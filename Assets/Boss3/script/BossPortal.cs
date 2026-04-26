using UnityEngine;
using Photon.Pun;

public class BossPortal : MonoBehaviour
{
    [Header("포탈 설정")]
    [Tooltip("플레이어가 이동할 도착 지점(빈 오브젝트)을 끌어다 넣으세요.")]
    public Transform destinationPoint;

    [Tooltip("포탈을 타기 위한 상호작용 키 (기본: F키)")]
    public KeyCode interactKey = KeyCode.F; // ⭐ F키로 변경 완료!

    [Header("충돌 설정")]
    public string playerLayerName = "Player";

    // 포탈 범위 안에 있는 '나의 플레이어'를 기억하는 변수
    private PlayerController localPlayerInRange = null;

    void Update()
    {
        // 1. 내 캐릭터가 포탈 안에 있고
        // 2. 상호작용 키(F키)를 눌렀으며
        // 3. 목적지가 설정되어 있다면 이동!
        if (localPlayerInRange != null && Input.GetKeyDown(interactKey))
        {
            if (destinationPoint != null)
            {
                Debug.Log($"🌌 [포탈] {destinationPoint.name} 구역으로 이동합니다!");

                // PlayerController에 이미 존재하는 텔레포트 및 카메라 동기화 기능(SyncTeleport)을 바로 사용합니다.
                localPlayerInRange.photonView.RPC("SyncTeleport", RpcTarget.All, destinationPoint.position);

                // 이동 직후 중복 이동 방지를 위해 포탈 인식 초기화
                localPlayerInRange = null;
            }
            else
            {
                Debug.LogError("🚨 [포탈] 이동할 목적지(Destination Point)가 인스펙터에 비어있습니다!");
            }
        }
    }

    // 플레이어가 포탈 근처에 다가왔을 때
    void OnTriggerEnter2D(Collider2D col)
    {
        if (col.gameObject.layer == LayerMask.NameToLayer(playerLayerName))
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc == null) pc = col.GetComponentInParent<PlayerController>();

            // 멀티플레이어 환경이므로, '남의 캐릭터'가 아닌 '내 캐릭터'일 때만 조작 가능하게 합니다.
            if (pc != null && pc.photonView.IsMine && !pc.isDead)
            {
                localPlayerInRange = pc;
                Debug.Log($"💡 [포탈] 포탈 앞에 섰습니다. '{interactKey}' 키를 누르면 이동합니다.");
            }
        }
    }

    // 플레이어가 포탈 밖으로 나갔을 때
    void OnTriggerExit2D(Collider2D col)
    {
        if (localPlayerInRange != null)
        {
            // 나간 오브젝트가 인식된 내 캐릭터가 맞다면 초기화
            if (col.gameObject == localPlayerInRange.gameObject || col.transform.parent == localPlayerInRange.transform)
            {
                localPlayerInRange = null;
            }
        }
    }
}