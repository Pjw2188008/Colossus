using UnityEngine;
using Photon.Pun;

public class BossCheckpoint : MonoBehaviourPun
{
    [Header("체크포인트 설정")]
    public string checkpointName = "Boss3_Checkpoint"; // 보스가 찾을 고유 이름
    public Transform spawnPoint; // 실제로 캐릭터가 나타날 정확한 위치

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 플레이어 캐릭터가 체크포인트를 통과하면
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                Debug.Log($"🚩 [체크포인트] {checkpointName} 활성화!");
                // 보스에게 이 체크포인트가 활성화되었음을 알리는 기능을 추가할 수 있습니다.
            }
        }
    }

    // 유니티 에디터에서 위치를 쉽게 확인하기 위함
    private void OnDrawGizmos()
    {
        if (spawnPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.5f);
            Gizmos.color = new Color(0, 1, 0, 0.3f);
            Gizmos.DrawSphere(spawnPoint.position, 0.3f);
        }
    }
}