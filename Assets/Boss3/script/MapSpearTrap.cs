using UnityEngine;
using Photon.Pun;
using System.Collections;

public class MapSpearTrap : MonoBehaviourPun
{
    [Header("함정 설정")]
    public string spearPrefabName = "BossSpear";
    public float attackCooldown = 3f;
    [Header("인식 범위 설정")]
    public float detectionRange = 10f;
    public LayerMask playerLayer;
    [Header("스폰 위치 (발사구)")]
    [Tooltip("함정의 자식으로 빈 오브젝트를 만들고 위치를 맞춘 뒤 여기에 끌어다 넣으세요.")]
    public Transform spearSpawnPoint;
    [Header("애니메이션 (이미지 변경) 설정")]
    public bool useSimpleSpriteSwap = true;
    [Tooltip("평상시(대기) 함정 이미지")]
    public Sprite idleSprite;
    [Tooltip("창을 쏠 때 0.5초 동안 보여줄 컷(이미지)")]
    public Sprite attackSprite;
    public string attackAnimName = "Trap_Attack";
    public string idleAnimName = "Trap_Idle";
    private float attackTimer = 0f;
    private SpriteRenderer sr;
    private Animator anim;
    // ⭐ 코루틴이 엉뚱하게 끊기는 걸 방지하기 위한 전용 변수
    private Coroutine animCoroutine;
    // ⭐ 보스 생존 여부를 확인하기 위한 변수 추가
    private BossBehavior mainBoss;
#if UNITY_EDITOR
    private void OnValidate()
    {
        if (useSimpleSpriteSwap && idleSprite != null)
        {
            SpriteRenderer tempSr = GetComponent<SpriteRenderer>();
            if (tempSr != null)
                tempSr.sprite = idleSprite;
        }
    }

#endif
    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        if (useSimpleSpriteSwap && anim != null)
        {
            anim.enabled = false;
        }

        if (useSimpleSpriteSwap && sr != null && idleSprite != null)
        {
            sr.sprite = idleSprite;
        }

        // 시작할 때 맵에 있는 보스(본체)를 찾아 연결합니다.
        mainBoss = FindObjectOfType<BossBehavior>();
    }

    private void Update()
    {
        // ⭐ 추가됨: 방장/손님 상관없이 보스가 잠들어 있으면 함정을 숨기고 작동을 일시정지합니다.
        if (mainBoss != null)
        {
            if (mainBoss.isAsleep)
            {
                if (sr != null)
                    sr.enabled = false;
                return; // 보스가 잘 때는 공격 쿨다운도 멈추고 완전히 대기함
            }
            else
            {
                if (sr != null)
                    sr.enabled = true; // 보스가 깨어나면 다시 보임
            }
        }

        // ⭐ 여기서부터 아래는 기존과 동일하게 "방장(MasterClient)만 투사체를 쏘는 계산"을 합니다.
        if (!PhotonNetwork.IsConnected || !PhotonNetwork.IsMasterClient)
            return;
        // 보스가 죽었다면 창 함정도 보스와 함께 파괴됩니다.
        if (mainBoss != null && mainBoss.currentHp <= 0)
        {
            PhotonNetwork.Destroy(gameObject);
            return;
        }

        attackTimer += Time.deltaTime;
        float safeCooldown = Mathf.Max(attackCooldown, 3f);
        if (attackTimer >= safeCooldown)
        {
            Transform target = FindClosestPlayer();
            if (target != null)
            {
                attackTimer = 0f;
                ShootSpear(target.position);
            }
        }
    }

    private Transform FindClosestPlayer()
    {
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, detectionRange, playerLayer);
        float minDistance = Mathf.Infinity;
        Transform closestPlayer = null;
        foreach (Collider2D hit in hitPlayers)
        {
            PlayerController pc = hit.GetComponent<PlayerController>();
            if (pc == null)
                pc = hit.GetComponentInParent<PlayerController>();
            if (pc != null && !pc.isDead)
            {
                float dist = Vector2.Distance(transform.position, hit.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestPlayer = hit.transform;
                }
            }
        }

        return closestPlayer;
    }

    private void ShootSpear(Vector3 targetPos)
    {
        try
        {
            Vector3 spawnPos = spearSpawnPoint != null ? spearSpawnPoint.position : transform.position;
            GameObject spear = PhotonNetwork.Instantiate(spearPrefabName, spawnPos, Quaternion.identity);
            BossSpear spearScript = spear.GetComponent<BossSpear>();
            if (spearScript != null && spearScript.photonView != null)
            {
                spearScript.photonView.RPC("ShootTowards", RpcTarget.All, targetPos);
            }

            if (photonView != null)
            {
                photonView.RPC(nameof(SyncTrapAnimation), RpcTarget.All);
            }
            else
            {
                Debug.LogError("🚨 맵에 있는 함정 오브젝트에 'Photon View' 컴포넌트가 없습니다!");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"🚨 창 발사 중 치명적 에러 발생: {e.Message}");
        }
    }

    [PunRPC]
    private void SyncTrapAnimation()
    {
        // ⭐ [핵심 해결책 2] 다른 중요한 기능은 건드리지 않고, 오직 이 이미지 교체 코루틴만 리셋합니다.
        if (animCoroutine != null)
            StopCoroutine(animCoroutine);
        animCoroutine = StartCoroutine(TrapAnimationRoutine());
    }

    private IEnumerator TrapAnimationRoutine()
    {
        // 1. 발사 이미지 컷으로 변경
        if (useSimpleSpriteSwap && sr != null && attackSprite != null)
        {
            sr.sprite = attackSprite;
        }
        else if (!useSimpleSpriteSwap && anim != null)
        {
            anim.Play(attackAnimName);
        }

        // 2. 정확히 0.5초 동안 대기
        yield return new WaitForSeconds(0.5f);
        // 3. 다시 평상시(Idle) 이미지로 복구
        if (useSimpleSpriteSwap && sr != null)
        {
            if (idleSprite != null)
            {
                sr.sprite = idleSprite;
            }
            else
            {
                // 혹시라도 인스펙터에 이미지를 빼먹었다면 콘솔창에 경고를 띄웁니다!
                Debug.LogError("🚨 [함정 이미지 오류] 돌아갈 'Idle Sprite' 이미지가 인스펙터에 비어있습니다!");
            }
        }
        else if (!useSimpleSpriteSwap && anim != null)
        {
            anim.Play(idleAnimName);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}
