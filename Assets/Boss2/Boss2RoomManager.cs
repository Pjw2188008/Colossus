using UnityEngine;
using Photon.Pun;
using System.Collections;

public class Boss2RoomManager : MonoBehaviourPun
{
    [Header("방 분리 스폰 포인트")]
    [Tooltip("플레이어 1(방장)이 이동할 위치를 넣어주세요.")]
    public Transform spawnPointP1;

    [Tooltip("플레이어 2(참가자)가 이동할 위치를 넣어주세요.")]
    public Transform spawnPointP2;

    [Header("카메라 제한 구역 (선택)")]
    [Tooltip("방을 이동한 후 카메라가 맵 밖을 비추지 않도록 제한하는 영역입니다.")]
    public Collider2D cameraBoundsP1;
    public Collider2D cameraBoundsP2;

    /// <summary>
    /// 보스전 시작 시 호출하면 플레이어들을 각자의 방으로 강제 전송합니다.
    /// </summary>
    public void SeparatePlayers()
    {
        // 1. 모든 플레이어에게 "방 이동해라!" 라고 RPC 신호를 보냅니다.
        photonView.RPC("RPC_TeleportToSeparateRooms", RpcTarget.All);
    }

    [PunRPC]
    void RPC_TeleportToSeparateRooms()
    {
        Debug.Log("🚪 [2보스] 방 분리 기믹 발동! 플레이어들을 각자의 방으로 이동시킵니다.");

        // 2. 씬에 있는 내 캐릭터(Local Player)를 찾습니다.
        PlayerController myPlayer = GetMyPlayer();

        if (myPlayer != null)
        {
            // 3. 내가 방장(MasterClient)이면 P1 방으로, 아니면 P2 방으로 이동!
            if (PhotonNetwork.IsMasterClient)
            {
                myPlayer.transform.position = spawnPointP1.position;
                UpdateCameraBounds(cameraBoundsP1);
                Debug.Log("👑 나는 방장! 1P 방으로 이동 완료.");
            }
            else
            {
                myPlayer.transform.position = spawnPointP2.position;
                UpdateCameraBounds(cameraBoundsP2);
                Debug.Log("⚔️ 나는 참가자! 2P 방으로 이동 완료.");
            }

            // 이동 후 혹시 모를 물리 충돌 꼬임을 방지하기 위해 속도 초기화 (옵션)
            Rigidbody2D rb = myPlayer.GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
        }
    }

    // 내(로컬) 캐릭터를 찾아주는 헬퍼 함수
    private PlayerController GetMyPlayer()
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController pc in allPlayers)
        {
            if (pc.photonView.IsMine) return pc;
        }
        return null;
    }

    // 카메라 제한 구역 업데이트 (시네머신 등을 쓸 경우 여기에 연결)
    private void UpdateCameraBounds(Collider2D newBounds)
    {
        if (newBounds == null) return;

        /* 시네머신(Cinemachine)을 사용 중이라면 아래 주석을 풀고 코드를 상황에 맞게 수정하세요.
        CinemachineConfiner confiner = FindObjectOfType<CinemachineConfiner>();
        if (confiner != null)
        {
            confiner.m_BoundingShape2D = newBounds;
            confiner.InvalidatePathCache(); // 경계선 업데이트
        }
        */
    }
}