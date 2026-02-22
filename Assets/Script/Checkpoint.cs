using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 플레이어가 이 지점에 닿으면
        if (collision.CompareTag("Player"))
        {
            PlayerController player = collision.GetComponent<PlayerController>();
            if (player != null)
            {
                // 플레이어의 부활 위치를 현재 체크포인트 위치로 갱신합니다.
                player.SetCheckpoint(transform.position);
                Debug.Log("✅ 체크포인트 저장 완료!");
            }
        }
    }
}