using UnityEngine;
using Photon.Pun;

public class GroupTeleportObject : MonoBehaviour
{
    [Header("이동 설정")]
    [Tooltip("상호작용 시 플레이어들이 이동할 목표 지점(Transform)을 연결하세요.")]
    public Transform targetSpawnPoint;

    [Header("상호작용 설정")]
    [Tooltip("상호작용 키 (기본: F키)")]
    public KeyCode interactKey = KeyCode.F;

    [Tooltip("자동 이동 여부 (체크하면 키를 누르지 않아도 닿기만 하면 즉시 발동됩니다)")]
    public bool autoTeleportOnTouch = false;

    private bool isPlayerInZone = false;
    private bool hasTriggered = false; // 중복 발동 방지용

    // 플레이어가 오브젝트 범위(콜라이더) 안에 들어왔을 때
    void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();

            // 내 캐릭터가 닿았을 때만 판정합니다
            if (pv != null && pv.IsMine)
            {
                isPlayerInZone = true;

                // 자동 이동이 켜져있다면 즉시 실행
                if (autoTeleportOnTouch && !hasTriggered)
                {
                    ExecuteTeleportAndHeal();
                }
            }
        }
    }

    // 플레이어가 오브젝트 범위에서 나갔을 때
    void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PhotonView pv = collision.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                isPlayerInZone = false;
            }
        }
    }

    void Update()
    {
        // 범위 안에 있고, 아직 발동되지 않았으며, F키(상호작용 키)를 눌렀을 때
        if (isPlayerInZone && !autoTeleportOnTouch && !hasTriggered)
        {
            if (Input.GetKeyDown(interactKey))
            {
                ExecuteTeleportAndHeal();
            }
        }
    }

    // QTE 성공 시와 완전히 동일한 기능(전체 회복 + 전체 텔레포트)을 실행하는 함수
    void ExecuteTeleportAndHeal()
    {
        if (targetSpawnPoint == null)
        {
            Debug.LogWarning("🚨 [GroupTeleportObject] 이동할 목표 지점(Target Spawn Point)이 설정되지 않았습니다!");
            return;
        }

        hasTriggered = true; // 중복 실행 방지
        Debug.Log("✨ 오브젝트 상호작용 성공: 전체 스폰 및 회복 실행!");

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        bool isGlobalReviveSent = false;

        foreach (GameObject player in players)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                // 1. 방 전체 유저 부활 및 체력 100% 회복 (한 번만 보내면 전원에게 적용됨)
                if (!isGlobalReviveSent)
                {
                    pc.photonView.RPC("RPC_GlobalRevive", RpcTarget.All);
                    isGlobalReviveSent = true;
                }

                // 2. 전체 인원 목표 지점으로 텔레포트 (Z축 유지, 버그 락 해제 포함)
                pc.photonView.RPC("SyncTeleport", RpcTarget.All, targetSpawnPoint.position);
            }
        }

        // 3초 뒤에 다시 상호작용 할 수 있도록 쿨타임을 줍니다. (일회성으로 만들려면 이 부분을 지우세요)
        StartCoroutine(ResetTriggerRoutine());
    }

    System.Collections.IEnumerator ResetTriggerRoutine()
    {
        yield return new WaitForSeconds(3.0f);
        hasTriggered = false;
    }
}