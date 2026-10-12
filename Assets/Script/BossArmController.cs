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
    [HideInInspector]
    public bool canDealDamage = false;
    private SpriteRenderer sr;
    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        currentHealth = maxHealth;
    }

    // ==========================================
    // 💥 1. 플레이어에게 데미지 주기 (내려찍는 중일 때만!)
    // ==========================================
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (canDealDamage && collision.CompareTag("Player"))
        {
            ApplyDamageToPlayer(collision.gameObject);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (canDealDamage && collision.gameObject.CompareTag("Player"))
        {
            ApplyDamageToPlayer(collision.gameObject);
        }
    }

    private void ApplyDamageToPlayer(GameObject playerObj)
    {
        PlayerController pc = playerObj.GetComponent<PlayerController>();
        if (pc != null && pc.photonView.IsMine)
        {
            pc.TakeDamage(slamDamage);
        }
    }

    // ==========================================
    // 🩸 2. 보스 팔이 플레이어에게 맞았을 때 (HP 감소)
    // ==========================================
    public void TakeDamage(int damage)
    {
        if (currentHealth <= 0)
            return;
        photonView.RPC(nameof(RPC_TakeArmDamage), RpcTarget.All, damage);
    }

    [PunRPC]
    private void RPC_TakeArmDamage(int damage)
    {
        currentHealth -= damage;
        Debug.Log($"[{gameObject.name}] 데미지 피격: {damage} | 남은 체력: {currentHealth}/{maxHealth}");
        // ✅ 오브젝트가 활성화된 상태에서만 코루틴 실행
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(HitFlashRoutine());
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            Color origColor = sr.color;
            sr.color = new Color(1f, 0.3f, 0.3f, 1f);
            yield return new WaitForSeconds(0.1f);
            // 코루틴 중간에 오브젝트가 꺼질 수도 있으므로 한 번 더 체크
            if (sr != null)
            {
                sr.color = origColor;
            }
        }
    }

    private void Die()
    {
        currentHealth = 0;
        Debug.Log($"💀 [{gameObject.name}] 보스의 팔이 파괴되었습니다!");
        // ⭐ [수정됨] 혼자서만 끄는 로직(gameObject.SetActive(false)) 삭제!
        // 대신 BossPatternManager를 찾아 네트워크 상의 모든 유저에게 팔을 끄라고 명령합니다.
        BossPatternManager manager = FindObjectOfType<BossPatternManager>();
        if (manager != null)
        {
            // 방장(마스터 클라이언트)만 이 명령을 하달하여 중복 실행을 막습니다.
            if (PhotonNetwork.IsMasterClient)
            {
                manager.SyncDisableObject(photonView.ViewID);
            }
        }
    }

    public void ResetArmHP()
    {
        currentHealth = maxHealth;
        if (sr != null)
            sr.color = Color.white;
    }
}
