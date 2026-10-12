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
    public GameObject swordAfterImagePrefab;
    public float afterImageInterval = 0.03f;
    public float fadeSpeed = 2.5f;
    public TrailRenderer trail;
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
            sr.sortingOrder = 3;
        if (trail != null)
            trail.enabled = false;
    }

    private void LateUpdate()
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
            transform.position = Vector3.MoveTowards(transform.position, exactTargetPos, flySpeed * Time.deltaTime);
            if (swordAfterImagePrefab != null)
            {
                afterImageTimer += Time.deltaTime;
                if (afterImageTimer >= afterImageInterval)
                {
                    afterImageTimer = 0f;
                    CreateAfterImage();
                }
            }

            if (Vector3.Distance(transform.position, exactTargetPos) < 0.01f)
            {
                CreateImpactEffect(transform.position);
                Destroy(gameObject);
            }
        }
    }

    private void CreateAfterImage()
    {
        if (swordAfterImagePrefab != null)
        {
            GameObject ghost = Instantiate(swordAfterImagePrefab, transform.position, transform.rotation);
            ghost.transform.localScale = originalScale;
            SwordAfterImage script = ghost.GetComponent<SwordAfterImage>();
            if (script != null)
            {
                SpriteRenderer mySR = GetComponent<SpriteRenderer>();
                script.SetAfterImage(mySR.sprite, fadeSpeed);
            }
        }
    }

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
            trail.enabled = true;
        Destroy(gameObject, 3f);
    }

    // ==========================================
    // 💥 타격 판정 로직 (수정됨)
    // ==========================================
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isFired)
            return;
        if (isMine)
        {
            // 신규 보스(Boss2Controller) 타격 판정
            Boss2Controller boss2 = collision.GetComponent<Boss2Controller>();
            if (boss2 != null)
            {
                ApplyDamageEffect(collision.gameObject.name, boss2.TakeDamage);
                return;
            }

            // 기존 횡스크롤 보스 본체 타격
            BossBehavior boss = collision.GetComponent<BossBehavior>();
            if (boss != null)
            {
                ApplyDamageEffect(collision.gameObject.name, boss.TakeDamage);
                return;
            }

            // 1. 보스 페이즈 수정
            PhaseCrystal crystal = collision.GetComponent<PhaseCrystal>();
            if (crystal != null)
            {
                ApplyDamageEffect(collision.gameObject.name, crystal.TakeDamage);
                return;
            }

            // 2. 보스 2페이즈 주먹
            BossArmController arm = collision.GetComponent<BossArmController>();
            if (arm != null)
            {
                Debug.Log($"⚔️ [빛의 검] 보스 주먹 명중! (데미지: {damage})");
                arm.TakeDamage(damage);
                CreateImpactEffect(transform.position);
                Destroy(gameObject);
                return;
            }

            // 3. DummyEnemy
            DummyEnemy dummy = collision.GetComponent<DummyEnemy>();
            if (dummy != null)
            {
                ApplyDamageEffect(collision.gameObject.name, dummy.TakeDamage);
                return;
            }

            // 4. SimpleMonster
            SimpleMonster simpleMonster = collision.GetComponent<SimpleMonster>();
            if (simpleMonster != null)
            {
                ApplyDamageEffect(collision.gameObject.name, simpleMonster.TakeDamage);
                return;
            }

            // ⭐ 5. [신규 추가] 국왕 보스의 부하(Minion) 타격 판정!
            MinionController minion = collision.GetComponent<MinionController>();
            if (minion != null)
            {
                ApplyDamageEffect(collision.gameObject.name, minion.TakeDamage);
                return;
            }
        }
        else
        {
            // 남이 쏜 검이라도 적(신규 보스 포함)에게 닿으면 파괴 연출
            // ⭐ [MinionController 조건 추가됨]
            if (collision.GetComponent<Boss2Controller>() || collision.GetComponent<BossBehavior>() || collision.GetComponent<PhaseCrystal>() || collision.GetComponent<BossArmController>() || collision.GetComponent<DummyEnemy>() || collision.GetComponent<SimpleMonster>() || collision.GetComponent<MinionController>())
            {
                Destroy(gameObject);
            }
        }
    }

    // 반복되는 데미지 연출 코드 정리
    private void ApplyDamageEffect(string objName, System.Action<int> damageAction)
    {
        Debug.Log($"⚔️ [빛의 검] {objName} 명중! (데미지: {damage})");
        damageAction(damage);
        CreateImpactEffect(transform.position);
        Destroy(gameObject);
    }

    private void CreateImpactEffect(Vector3 pos)
    {
        if (impactEffectPrefab != null)
        {
            GameObject fx = Instantiate(impactEffectPrefab, pos, Quaternion.identity);
            Destroy(fx, 2f);
        }
    }
}
