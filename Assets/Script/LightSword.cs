using UnityEngine;
using System.Collections;

public class LightSword : MonoBehaviour
{
    [Header("추적 및 속도 설정")]
    [Tooltip("숫자가 클수록 더 늦게/부드럽게 따라옵니다. (기본 0.08)")]
    public float smoothTime = 0.08f;
    public float flySpeed = 50f;
    public int damage = 15;

    [Header("이펙트 설정")]
    [Tooltip("플레이어 대쉬 잔상처럼 쓰일 빈 오브젝트 (Sorting Order만 Player 뒤로 설정)")]
    public GameObject swordAfterImagePrefab;
    [Tooltip("잔상이 생성되는 간격 (초). 낮을수록 잔상이 촘촘하게 생깁니다. (기본 0.03)")]
    public float afterImageInterval = 0.03f;
    [Tooltip("잔상이 사라지는 속도. (기본 2.5)")]
    public float fadeSpeed = 2.5f;

    // 기존 이펙트 변수들 (그대로 유지)
    public TrailRenderer trail; // 선 잔상은 이제 사용 안 하셔도 됩니다.
    public GameObject shootEffectPrefab;
    public GameObject impactEffectPrefab;

    private PlayerController ownerPC;
    private Transform targetPoint;
    private bool isFired = false;
    private bool isMine = false;
    private float floatTimer;
    private Vector3 originalScale;
    private Vector3 currentVelocity = Vector3.zero;
    private Vector3 exactTargetPos;

    // ⭐ NEW: 잔상 생성을 제어할 타이머
    private float afterImageTimer;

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

        if (trail != null)
        {
            trail.enabled = false;
        }
    }

    void LateUpdate()
    {
        if (!isFired)
        {
            // (기존 SmoothDamp 따라오기 로직 그대로 유지)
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
            // ⭐ 클릭한 위치로 이동
            transform.position = Vector3.MoveTowards(transform.position, exactTargetPos, flySpeed * Time.deltaTime);

            // ⭐ NEW: 날아가는 도중 실시간으로 분신 잔상을 생성합니다.
            if (swordAfterImagePrefab != null)
            {
                afterImageTimer += Time.deltaTime;
                if (afterImageTimer >= afterImageInterval)
                {
                    afterImageTimer = 0f;
                    CreateAfterImage();
                }
            }

            // ⭐ 목표 지점에 도착 시
            if (Vector3.Distance(transform.position, exactTargetPos) < 0.01f)
            {
                CreateImpactEffect(transform.position);
                Destroy(gameObject);
            }
        }
    }

    // ⭐ NEW: 분신 잔상을 생성하는 함수
    void CreateAfterImage()
    {
        if (swordAfterImagePrefab != null)
        {
            GameObject ghost = Instantiate(swordAfterImagePrefab, transform.position, transform.rotation);
            // 방향 뒤집힌 걸 원상복구 시키고 원래 크기를 유지합니다.
            ghost.transform.localScale = originalScale;

            // 잔상 스크립트에 정보를 전달합니다.
            SwordAfterImage script = ghost.GetComponent<SwordAfterImage>();
            if (script != null)
            {
                // 검의 이미지(SpriteRenderer), 생성된 위치, 사라지는 속도를 전달합니다.
                SpriteRenderer mySR = GetComponent<SpriteRenderer>();
                script.SetAfterImage(mySR.sprite, fadeSpeed);
            }
        }
    }

    // (기존 발사 및 타격 이펙트 로직 그대로 유지)
    public IEnumerator ShootRoutine(Vector3 targetPos, float delay)
    {
        yield return new WaitForSeconds(delay);

        isFired = true;
        exactTargetPos = targetPos;

        Vector3 targetDirection = (targetPos - transform.position).normalized;
        float angle = Mathf.Atan2(targetDirection.y, targetDirection.x) * Mathf.Rad2Deg;

        transform.localScale = originalScale;
        transform.rotation = Quaternion.Euler(0, 0, angle - 90f);

        if (shootEffectPrefab != null)
        {
            GameObject fx = Instantiate(shootEffectPrefab, transform.position, Quaternion.identity);
            Destroy(fx, 2f);
        }

        if (trail != null)
        {
            trail.enabled = true;
        }

        // 안전 장치 삭제 (3초 뒤)
        Destroy(gameObject, 3f);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isFired) return;

        if (isMine)
        {
            DummyEnemy enemy = collision.GetComponent<DummyEnemy>();
            if (enemy != null)
            {
                enemy.TakeDamage(damage);
                CreateImpactEffect(transform.position);
                Destroy(gameObject);
            }
        }
        else
        {
            DummyEnemy enemy = collision.GetComponent<DummyEnemy>();
            if (enemy != null) Destroy(gameObject);
        }
    }

    void CreateImpactEffect(Vector3 pos)
    {
        if (impactEffectPrefab != null)
        {
            GameObject fx = Instantiate(impactEffectPrefab, pos, Quaternion.identity);
            Destroy(fx, 2f);
        }
    }
}