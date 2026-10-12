using UnityEngine;
using System.Collections;

public class SpikePillar : MonoBehaviour
{
    [Header("가시 설정")]
    public int damage = 20;
    [Tooltip("숫자가 클수록 더 빠르고 강하게 솟구칩니다.")]
    public float riseSpeed = 15f;
    [Tooltip("숫자가 클수록 더 빠르게 땅으로 들어갑니다.")]
    public float sinkSpeed = 12f;
    [Tooltip("가시가 땅속에서 얼만큼 올라올지 결정합니다.")]
    public float riseHeight = 2.5f;
    private Vector3 startPos; // 땅속 위치
    private Vector3 targetPos; // 솟아오른 최종 위치
    private bool isSinking = false;
    private void Start()
    {
        // 보스가 지정해준 현재 위치를 최종 '목표 지점'으로 잡습니다.
        targetPos = transform.position;
        // 시작 위치는 목표 지점에서 높이(riseHeight)만큼 아래(땅속)로 설정합니다.
        startPos = targetPos - new Vector3(0, riseHeight, 0);
        // 생성되자마자 땅속으로 숨깁니다.
        transform.position = startPos;
        // 위로 솟아오르는 애니메이션 시작!
        StartCoroutine(RiseRoutine());
    }

    private IEnumerator RiseRoutine()
    {
        // Vector3.Lerp를 사용하면 처음엔 엄청 빠르고, 끝에서 부드럽게 멈추는 역동적인 느낌을 줍니다.
        while (Vector3.Distance(transform.position, targetPos) > 0.05f && !isSinking)
        {
            transform.position = Vector3.Lerp(transform.position, targetPos, riseSpeed * Time.deltaTime);
            yield return null;
        }

        // 다 올라오면 오차 없이 위치를 딱 맞춥니다.
        if (!isSinking)
            transform.position = targetPos;
    }

    // ⭐ 보스가 "이제 없어져!" 할 때 부르는 함수
    public void SinkAndDestroy()
    {
        if (!isSinking)
        {
            isSinking = true;
            StartCoroutine(SinkRoutine());
        }
    }

    private IEnumerator SinkRoutine()
    {
        // 들어갈 때는 닿아도 안 아프게 콜라이더를 끕니다.
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
        // 다시 땅속(startPos)으로 쑥 들어갑니다.
        while (Vector3.Distance(transform.position, startPos) > 0.05f)
        {
            transform.position = Vector3.Lerp(transform.position, startPos, sinkSpeed * Time.deltaTime);
            yield return null;
        }

        // 완전히 땅속으로 들어가면 흔적 없이 삭제!
        Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponent<PlayerController>();
        if (player != null && !player.isDead)
        {
            player.TakeDamage(damage);
            // 데미지는 한 번만 주도록 콜라이더를 끕니다.
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
                col.enabled = false;
        }
    }
}
