using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BossArmController : MonoBehaviourPun
{
    [Header("팔 능력치 설정")]
    public int maxHealth = 1000;
    public int currentHealth;

    [Header("타격 데미지 설정")]
    public int slamDamage = 30; // 플레이어가 주먹에 닿았을 때 입는 데미지

    // ⭐ [추가됨] 데미지 판정 여부 (매니저에서 내려찍을 때만 true로 바꿔줄 겁니다)
    [HideInInspector] public bool canDealDamage = false;

    private SpriteRenderer sr;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        currentHealth = maxHealth;
    }

    // ==========================================
    // 💥 1. 플레이어에게 데미지 주기 (내려찍는 중일 때만!)
    // ==========================================

    // Is Trigger가 켜져 있을 때 (낙하 중 겹침 판정)
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (canDealDamage && collision.CompareTag("Player"))
        {
            ApplyDamageToPlayer(collision.gameObject);
        }
    }

    // Is Trigger가 꺼져 있을 때 (물리적 충돌 판정)
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (canDealDamage && collision.gameObject.CompareTag("Player"))
        {
            ApplyDamageToPlayer(collision.gameObject);
        }
    }

    // 데미지 적용 로직 분리
    private void ApplyDamageToPlayer(GameObject playerObj)
    {
        PlayerController pc = playerObj.GetComponent<PlayerController>();
        if (pc != null && pc.photonView.IsMine)
        {
            pc.TakeDamage(slamDamage);
            // 한 번 찍을 때 중복으로 데미지를 입지 않게 하려면 여기서 끌 수도 있습니다.
            // canDealDamage = false; 
        }
    }

    // ==========================================
    // 🩸 2. 보스 팔이 플레이어에게 맞았을 때 (HP 감소)
    // ==========================================
    public void TakeDamage(int damage)
    {
        // 이미 파괴된 상태라면 무시
        if (currentHealth <= 0) return;

        photonView.RPC("RPC_TakeArmDamage", RpcTarget.All, damage);
    }

    [PunRPC]
    void RPC_TakeArmDamage(int damage)
    {
        currentHealth -= damage;
        Debug.Log($"[{gameObject.name}] 데미지 피격: {damage} | 남은 체력: {currentHealth}/{maxHealth}");

        // 피격 연출 (빨간색으로 살짝 깜빡임)
        StartCoroutine(HitFlashRoutine());

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            Color origColor = sr.color;
            sr.color = new Color(1f, 0.3f, 0.3f, 1f);
            yield return new WaitForSeconds(0.1f);
            sr.color = origColor;
        }
    }

    void Die()
    {
        currentHealth = 0;
        Debug.Log($"💀 [{gameObject.name}] 보스의 팔이 파괴되었습니다!");

        // 팔이 파괴되면 화면에서 숨김 처리
        gameObject.SetActive(false);
    }

    // ⭐ [추가됨] HP 리셋 기능 (페이즈 재시작 등을 위해)
    public void ResetArmHP()
    {
        currentHealth = maxHealth;
        if (sr != null) sr.color = Color.white;
    }
}