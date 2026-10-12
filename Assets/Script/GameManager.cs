using UnityEngine;
using Photon.Pun;

public class GameManager : MonoBehaviour
{
    [Header("소환할 플레이어 설정")]
    public string playerPrefabName = "Player"; // Resources 폴더 안에 있는 프리팹 이름 (확장자 빼고 정확히 입력)
    [Header("소환 위치")]
    public Transform spawnPointPlayer1; // 방장이 태어날 곳 (왼쪽)
    public Transform spawnPointPlayer2; // 참가자가 태어날 곳 (오른쪽)
    private void Start()
    {
        // 내가 방장(먼저 방을 만든 사람)이라면 왼쪽 스폰 포인트, 참가자라면 오른쪽 스폰 포인트를 씁니다.
        // 이렇게 해야 두 캐릭터가 똑같은 자리에 겹쳐서 소환되는 것을 막을 수 있습니다.
        Vector3 spawnPos = PhotonNetwork.IsMasterClient ? spawnPointPlayer1.position : spawnPointPlayer2.position;
        // 포톤 네트워크를 통해 캐릭터를 소환합니다!
        PhotonNetwork.Instantiate(playerPrefabName, spawnPos, Quaternion.identity);
    }
}
