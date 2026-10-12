using UnityEngine;
using Photon.Pun;

public class BossDotArea : MonoBehaviour
{
    [Header("장판 데미지 설정")]
    [Tooltip("장판 위에 있을 때 한 번에 들어가는 데미지")]
    public int tickDamage = 15;
    [Tooltip("데미지가 들어가는 간격 (예: 0.5초마다 데미지)")]
    public float tickInterval = 0.5f;
    private float timer = 0f;
    private void OnTriggerStay2D(Collider2D other)
    {
        // ⭐ 멀티플레이 중복 데미지 방지: 방장(MasterClient)만 데미지 연산을 수행합니다.
        if (!PhotonNetwork.IsMasterClient)
            return;
        // 플레이어 태그를 가진 오브젝트가 장판 안에 머무르고 있다면
        if (other.CompareTag("Player"))
        {
            timer += Time.deltaTime;
            // 설정한 간격(tickInterval)마다 데미지를 입힘
            if (timer >= tickInterval)
            {
                PlayerController pc = other.GetComponent<PlayerController>();
                if (pc != null)
                {
                    pc.TakeDamage(tickDamage);
                    // 데미지를 줬다면 타이머에서 간격만큼 빼서 다음 틱을 준비
                    timer -= tickInterval;
                }
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        // 플레이어가 장판 밖으로 나가면 타이머 초기화
        if (other.CompareTag("Player"))
        {
            timer = 0f;
        }
    }
}
