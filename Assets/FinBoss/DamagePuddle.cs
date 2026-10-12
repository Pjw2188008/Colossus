using UnityEngine;
using System.Collections;

public class DamagePuddle : MonoBehaviour
{
    [Header("⭐ 장판 데미지 설정")]
    public int damagePerTick = 10; // 1회 타격당 데미지
    public float tickRate = 0.5f; // 몇 초마다 데미지를 입힐지 (0.5초마다)
    [Header("⭐ 장판 지속 및 소멸 설정")]
    public float duration = 4f; // 총 유지 시간 (n초)
    public float fadeTime = 1f; // 마지막에 서서히 사라지는데 걸리는 시간
    private SpriteRenderer sr;
    private float nextDamageTime = 0f;
    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        StartCoroutine(LifeRoutine());
    }

    private IEnumerator LifeRoutine()
    {
        // 지정된 시간(유지시간 - 사라지는시간)만큼 그대로 유지
        yield return new WaitForSeconds(duration - fadeTime);
        // 마지막 fadeTime 동안 서서히 투명하게 만들기
        if (sr != null)
        {
            float timer = 0;
            Color c = sr.color;
            while (timer < fadeTime)
            {
                timer += Time.deltaTime;
                c.a = Mathf.Lerp(1, 0, timer / fadeTime); // 알파값(투명도) 1 -> 0
                sr.color = c;
                yield return null;
            }
        }

        // 투명해지면 장판 완전 삭제
        Destroy(gameObject);
    }

    // 플레이어가 장판 위에 서 있을 때 지속 데미지 (틱 데미지)
    private void OnTriggerStay2D(Collider2D collision)
    {
        if (Time.time < nextDamageTime)
            return;
        PlayerController player = collision.GetComponent<PlayerController>();
        // 내 캐릭터가 밟았을 때만 피격 판정 (부드러운 통신을 위함)
        if (player != null && player.photonView != null && player.photonView.IsMine)
        {
            player.photonView.RPC("RPC_PlayerTakeDamage", Photon.Pun.RpcTarget.All, damagePerTick);
            nextDamageTime = Time.time + tickRate; // 다음 데미지 들어갈 시간 세팅
            Debug.Log($"🤢 [장판 피격] 독 장판을 밟아 {damagePerTick}의 데미지를 입었습니다!");
        }
    }
}
