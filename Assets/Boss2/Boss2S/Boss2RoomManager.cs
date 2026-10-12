using UnityEngine;
using Photon.Pun;
using System.Collections;

public class Boss2RoomManager : MonoBehaviourPun
{
    [Header("방 분리 스폰 포인트")]
    [Tooltip("플레이어 1(방장)이 이동할 위치")]
    public Transform spawnPointP1;
    [Tooltip("플레이어 2(참가자)가 이동할 위치")]
    public Transform spawnPointP2;
    [Header("보스 설정")]
    [Tooltip("1P 방에 배치된 보스 오브젝트")]
    public GameObject bossP1;
    [Tooltip("2P 방에 배치된 보스 오브젝트")]
    public GameObject bossP2;
    [Tooltip("방 입장 후 몇 초 뒤에 보스를 나타나게 할까요?")]
    public float bossAppearanceDelay = 3.0f;
    [Header("카메라 제한 구역 (선택)")]
    public Collider2D cameraBoundsP1;
    public Collider2D cameraBoundsP2;
    private void Awake()
    {
        // 게임 시작 시 보스들을 일단 숨겨둡니다.
        if (bossP1 != null)
            bossP1.SetActive(false);
        if (bossP2 != null)
            bossP2.SetActive(false);
    }

    /// <summary>
    /// F키 트리거에서 호출되는 함수
    /// </summary>
    public void SeparatePlayers()
    {
        photonView.RPC(nameof(RPC_TeleportToSeparateRooms), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_TeleportToSeparateRooms()
    {
        Debug.Log("🚪 [2보스] 플레이어 이동 및 보스 소환 대기 시작");
        PlayerController myPlayer = GetMyPlayer();
        if (myPlayer != null)
        {
            // 1. 위치 이동
            if (PhotonNetwork.IsMasterClient)
            {
                myPlayer.transform.position = spawnPointP1.position;
                UpdateCameraBounds(cameraBoundsP1);
            }
            else
            {
                myPlayer.transform.position = spawnPointP2.position;
                UpdateCameraBounds(cameraBoundsP2);
            }

            Rigidbody2D rb = myPlayer.GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.velocity = Vector2.zero;
            // ⭐ [핵심] 순간이동 직후, 보스 등장을 위한 코루틴 타이머 시작!
            StartCoroutine(WaitAndShowBoss());
        }
    }

    private IEnumerator WaitAndShowBoss()
    {
        // 설정한 시간만큼 대기 (예: 3초)
        yield return new WaitForSeconds(bossAppearanceDelay);
        // 보스 활성화!
        if (bossP1 != null)
            bossP1.SetActive(true);
        if (bossP2 != null)
            bossP2.SetActive(true);
        Debug.Log("📢 보스 등장! 전투를 시작합니다.");
    // 여기에 보스 등장 효과음이나 화면 흔들림(Shake) 연출을 넣으면 더욱 좋습니다.
    }

    private PlayerController GetMyPlayer()
    {
        PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
        foreach (PlayerController pc in allPlayers)
        {
            if (pc.photonView.IsMine)
                return pc;
        }

        return null;
    }

    private void UpdateCameraBounds(Collider2D newBounds)
    {
        if (newBounds == null)
            return;
    /* 시네머신(Cinemachine) 설정 시 주석 해제
        Cinemachine.CinemachineConfiner confiner = FindObjectOfType<Cinemachine.CinemachineConfiner>();
        if (confiner != null)
        {
            confiner.m_BoundingShape2D = newBounds;
            confiner.InvalidatePathCache();
        }
        */
    }
}
