using UnityEngine;
using Photon.Pun;

public class BlackFog : MonoBehaviourPun
{
    private bool isCleared = false;
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isCleared)
            return;
        if (collision.CompareTag("Player"))
        {
            PlayerController player = collision.GetComponent<PlayerController>();
            // ⭐ 매우 중요: 부딪힌 캐릭터의 주인이 '나'일 때만 텔레포트 명령을 내립니다.
            // 이렇게 해야 호스트가 안개에 빠졌을 때 게스트 컴퓨터가 참견하지 않습니다.
            if (player != null && player.photonView.IsMine)
            {
                Debug.Log("✅ [내 캐릭터] 안개 충돌! 텔레포트를 시작합니다.");
                player.TeleportToSafePosition();
            }
        }
    }

    [PunRPC]
    public void ClearFog()
    {
        isCleared = true;
        gameObject.SetActive(false);
    }
}
