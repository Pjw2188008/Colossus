using UnityEngine;
using Photon.Pun;

public class BossRoomTrigger : MonoBehaviour
{
    [Tooltip("보스 패턴을 관리하는 매니저 스크립트를 연결해주세요")]
    public BossPatternManager bossManager;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 1. 트리거에 닿은 것이 '플레이어'인지 확인합니다.
        if (collision.CompareTag("Player"))
        {
            // 2. 포톤 멀티플레이 환경: '내 캐릭터'가 닿았을 때만 신호를 보냅니다.
            // (두 명이 동시에 닿아도 한 명의 신호만 처리되도록 매니저에서 막아두었습니다)
            PlayerController pc = collision.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                if (bossManager != null)
                {
                    bossManager.TriggerBossFight();
                }

                // 3. 패턴이 켜졌으니 이 투명 스위치(문)는 사라지게 만듭니다.
                gameObject.SetActive(false);
            }
        }
    }
}