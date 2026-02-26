using UnityEngine;
using System.Collections;

public class DummyEnemy : MonoBehaviour
{
    [Header("더미 설정")]
    public int maxHealth = 100;
    private int currentHealth;

    private SpriteRenderer spriteRenderer;
    private Color originalColor;

    void Start()
    {
        currentHealth = maxHealth;
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color; // 원래 색상 기억
        }
    }

    // 플레이어의 공격을 받으면 실행되는 함수
    public void TakeDamage(int damage)
    {
        currentHealth -= damage;
        Debug.Log($"?? {gameObject.name} 타격 받음! 데미지: {damage} / 남은 체력: {currentHealth}");

        // 때릴 때마다 빨간색으로 번쩍이는 효과 연출
        if (spriteRenderer != null)
        {
            StartCoroutine(HitFlashRoutine());
        }

        // 체력이 0 이하가 되면?
        if (currentHealth <= 0)
        {
            Die();
        }
    }

    IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = Color.red; // 빨간색으로 변경
        yield return new WaitForSeconds(0.1f); // 0.1초 대기

        // 만약 이 0.1초 찰나에 몬스터가 죽어서 사라졌다면 색을 복구할 필요가 없으므로 예외 처리
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;  // 원래 색으로 복구
        }
    }

    // ? [수정됨] 몬스터가 죽었을 때 처리
    void Die()
    {
        Debug.Log($"?? {gameObject.name} 처치 완료!");

        // 오브젝트를 게임 세상에서 완전히 파괴(삭제)합니다!
        Destroy(gameObject);
    }
}