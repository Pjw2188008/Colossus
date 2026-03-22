using UnityEngine;
using System.Collections;

public class LightSword : MonoBehaviour
{
    [Header("추적 설정")]
    [Tooltip("숫자가 클수록 더 늦게/부드럽게 따라옵니다. (기본 0.08)")]
    public float smoothTime = 0.08f;
    public float flySpeed = 45f; // 목적지에 딱 꽂히는 타격감을 위해 날아가는 속도를 살짝 올렸습니다!
    public int damage = 15;

    private PlayerController ownerPC;
    private Transform targetPoint;
    private bool isFired = false;
    private bool isMine = false;
    private float floatTimer;
    private Vector3 originalScale;
    private Vector3 currentVelocity = Vector3.zero;

    // ⭐ NEW: 마우스로 클릭했던 정확한 목표 지점을 기억할 변수
    private Vector3 exactTargetPos;

    public void Setup(PlayerController player, Transform target, bool ownerIsMine)
    {
        ownerPC = player;
        targetPoint = target;
        isMine = ownerIsMine;
        floatTimer = Random.Range(0f, 100f);

        originalScale = transform.localScale;
        originalScale.x = Mathf.Abs(originalScale.x);

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sortingOrder = 3;
        }
    }

    void LateUpdate()
    {
        if (!isFired)
        {
            if (targetPoint != null && ownerPC != null)
            {
                Vector3 hoverPos = targetPoint.position;

                floatTimer += Time.deltaTime * 3f;
                hoverPos.y += Mathf.Sin(floatTimer) * 0.15f;

                transform.position = Vector3.SmoothDamp(transform.position, hoverPos, ref currentVelocity, smoothTime);
                transform.rotation = Quaternion.Euler(0, 0, 0f);

                float faceDir = ownerPC.isFacingRight ? 1f : -1f;
                transform.localScale = new Vector3(originalScale.x * faceDir, originalScale.y, originalScale.z);
            }
        }
        else
        {
            // ⭐ 핵심 수정: 우주 끝까지 날아가는 대신, 클릭했던 정확한 목표 좌표로 이동합니다!
            transform.position = Vector3.MoveTowards(transform.position, exactTargetPos, flySpeed * Time.deltaTime);

            // 목표 지점에 정확히 도착했다면 스스로를 파괴합니다.
            if (Vector3.Distance(transform.position, exactTargetPos) < 0.01f)
            {
                // 나중에 여기에 "땅에 꽂히는 이펙트"나 "폭발 효과"를 넣으셔도 아주 멋질 겁니다!
                Destroy(gameObject);
            }
        }
    }

    public IEnumerator ShootRoutine(Vector3 targetPos, float delay)
    {
        yield return new WaitForSeconds(delay);

        isFired = true;
        exactTargetPos = targetPos; // ⭐ 발사될 때 전달받은 마우스 위치를 저장해둡니다.

        Vector3 targetDirection = (targetPos - transform.position).normalized;
        float angle = Mathf.Atan2(targetDirection.y, targetDirection.x) * Mathf.Rad2Deg;

        transform.localScale = originalScale;
        transform.rotation = Quaternion.Euler(0, 0, angle - 90f);

        // 혹시라도 목표에 도달하지 못하고 버그로 허공에 멈출 것을 대비한 3초 후 안전 강제 삭제
        Destroy(gameObject, 3f);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isFired) return;

        if (isMine)
        {
            // 날아가는 도중이나 목적지에서 적을 맞추면 데미지를 주고 사라집니다.
            DummyEnemy enemy = collision.GetComponent<DummyEnemy>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
                Destroy(gameObject);
            }
        }
        else
        {
            DummyEnemy enemy = collision.GetComponent<DummyEnemy>();
            if (enemy != null) Destroy(gameObject);
        }
    }
}