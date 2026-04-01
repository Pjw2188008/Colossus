using UnityEngine;
using System.Collections.Generic;

public class BossSafeZone : MonoBehaviour
{
    // 현재 안전구역 안에 들어와 있는 플레이어들의 목록
    public List<PlayerController> safePlayers = new List<PlayerController>();

    // 1. 밖에서 안으로 걸어 들어올 때
    private void OnTriggerEnter2D(Collider2D collision)
    {
        CheckAndAddPlayer(collision);
    }

    // 2. ⭐ [핵심 추가] 내 위치에 안전구역이 생성되어 가만히 겹쳐 있을 때도 안전 보장!
    private void OnTriggerStay2D(Collider2D collision)
    {
        CheckAndAddPlayer(collision);
    }

    // 3. 안전구역 밖으로 나갈 때
    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            // 구역에서 나가면 리스트에서 제거 (위험해짐!)
            if (pc != null && safePlayers.Contains(pc))
            {
                safePlayers.Remove(pc);
                Debug.Log($"❌ [안전구역 이탈] {collision.gameObject.name} (이)가 안전구역에서 나갔습니다! (위험)");
            }
        }
    }

    // 플레이어 검사 및 안전 명단 추가 로직 (중복 코드 방지)
    private void CheckAndAddPlayer(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();

            // 리스트에 없으면 추가 (안전해짐!)
            if (pc != null && !safePlayers.Contains(pc))
            {
                safePlayers.Add(pc);
                Debug.Log($"✅ [안전구역 진입] {collision.gameObject.name} (이)가 안전해졌습니다! (현재 {safePlayers.Count}명)");
            }
        }
    }
}