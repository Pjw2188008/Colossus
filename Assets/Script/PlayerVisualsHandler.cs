using UnityEngine;
using Photon.Pun;

// 플레이어 프리팹에 붙이세요.
public class PlayerVisualsHandler : MonoBehaviourPun
{
    // 플레이어의 실제 Sprite가 들어있는 자식 오브젝트의 SpriteRenderer를 연결하세요.
    [Tooltip("플레이어 이미지가 들어있는 SpriteRenderer를 연결하세요.")]
    public SpriteRenderer playerSprite;

    public void SetVisualsActive(bool active)
    {
        if (playerSprite != null)
        {
            playerSprite.enabled = active;
            Debug.Log($"👤 [{gameObject.name}] 시각 효과: {active}");
        }
    }
}