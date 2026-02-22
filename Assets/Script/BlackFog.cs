using UnityEngine;

public class BlackFog : MonoBehaviour
{
    private bool isCleared = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 1. 안개에 뭔가 닿았는지 확인
        Debug.Log("🌫️ 안개에 무언가 닿았습니다: " + collision.gameObject.name);

        if (isCleared) return;

        // 2. 닿은 게 플레이어인지 태그 확인
        if (collision.CompareTag("Player"))
        {
            Debug.Log("✅ 닿은 물체가 플레이어입니다! 텔레포트를 시도합니다.");

            PlayerController player = collision.GetComponent<PlayerController>();

            if (player != null)
            {
                player.TeleportToSafePosition();
                Debug.Log("🚀 텔레포트 완료!");
            }
            else
            {
                Debug.LogError("❌ 에러: 플레이어한테 PlayerController 스크립트가 없거나 분리되어 있습니다!");
            }
        }
        else
        {
            Debug.Log("⚠️ 플레이어가 아닙니다. 현재 닿은 물체의 태그: " + collision.tag);
        }
    }

    public void ClearFog()
    {
        isCleared = true;
        gameObject.SetActive(false);
    }
}