using UnityEngine;
using System.Collections;

public class SpikePillar : MonoBehaviour
{
    [Header("가시 설정")]
    public int damage = 20;
    public float riseSpeed = 15f; // 솟아오르는 속도
    public float sinkSpeed = 10f; // 들어가는 속도
    public float stayTime = 0.5f; // 솟아오른 상태로 유지되는 시간
    public float riseHeight = 2f; // 땅에서 얼마나 높이 올라올지

    private Vector3 startPos;
    private Vector3 targetPos;

    void Start()
    {
        startPos = transform.position;
        // 목표 위치는 현재 위치에서 riseHeight만큼 위로 설정
        targetPos = startPos + new Vector3(0, riseHeight, 0);

        // 생성되자마자 위로 솟아오르는 코루틴 시작
        StartCoroutine(SpikeRoutine());
    }

    IEnumerator SpikeRoutine()
    {
        // 1. 위로 솟아오르기
        while (Vector3.Distance(transform.position, targetPos) > 0.01f)
        {
            transform.position = Vector3.MoveTowards(transform.position, targetPos, riseSpeed * Time.deltaTime);
            yield return null;
        }

        // 2. 그 상태로 대기 (데미지 주는 시간)
        yield return new WaitForSeconds(stayTime);

        // 3. 다시 땅으로 들어가기
        while (Vector3.Distance(transform.position, startPos) > 0.01f)
        {
            transform.position = Vector3.MoveTowards(transform.position, startPos, sinkSpeed * Time.deltaTime);
            yield return null;
        }

        // 4. 완전히 들어가면 오브젝트 삭제
        Destroy(gameObject);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        // 플레이어에 닿았을 때 데미지 주기
        PlayerController player = collision.GetComponent<PlayerController>();
        if (player != null && !player.isDead)
        {
            player.TakeDamage(damage);

            // 데미지는 한 번만 주도록 콜라이더를 끕니다.
            GetComponent<Collider2D>().enabled = false;
        }
    }
}