using UnityEngine;
using Photon.Pun;

// 체크포인트 자체가 네트워크 통신을 할 필요는 없으므로 MonoBehaviour로 충분합니다.
public class Checkpoint : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 1. 플레이어 태그 확인
        if (collision.CompareTag("Player"))
        {
            PlayerController player = collision.GetComponent<PlayerController>();

            // ⭐ 2. 핵심 수정: 이 캐릭터가 '나(Local Player)'인지 확인합니다.
            // player.photonView.IsMine이 true여야 내 컴퓨터에서 조종하는 내 캐릭터입니다.
            if (player != null && player.photonView.IsMine)
            {
                // 내 캐릭터일 때만 부활 위치를 현재 체크포인트 위치로 저장합니다.
                player.SetCheckpoint(transform.position);
                Debug.Log("✅ [내 캐릭터] 체크포인트 저장 완료! 범인 오브젝트 이름: " + this.gameObject.name);
            }
        }
    }
}