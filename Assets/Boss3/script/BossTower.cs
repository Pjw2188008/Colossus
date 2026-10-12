using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BossTower : MonoBehaviourPun
{
    [Header("타워 설정")]
    public int maxHp = 100;
    public int currentHp;
    [Header("공격 설정")]
    [Tooltip("던질 공(구체) 프리팹 이름 (Resources 폴더에 있어야 함)")]
    public string ballPrefabName = "TowerBall";
    [Tooltip("공격 쿨타임 (초)")]
    public float attackCooldown = 4f;
    [Tooltip("플레이어 감지 사거리")]
    public float detectionRange = 30f;
    [Tooltip("공이 발사될 위치 (선택사항)")]
    public Transform shootPoint;
    public LayerMask playerLayer;
    [Header("애니메이션 (이미지 변경) 설정")]
    public bool useSimpleSpriteSwap = true;
    [Tooltip("평상시(대기) 타워 이미지")]
    public Sprite idleSprite;
    [Tooltip("공을 쏠 때 0.5초 동안 보여줄 컷(이미지)")]
    public Sprite attackSprite;
    public string attackAnimName = "Tower_Attack";
    public string idleAnimName = "Tower_Idle";
    private float attackTimer = 0f;
    private BossBehavior mainBoss;
    private SpriteRenderer sr;
    private Animator anim;
    private Coroutine animCoroutine;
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
        currentHp = maxHp;
        mainBoss = FindObjectOfType<BossBehavior>();
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        // 애니메이터 충돌 방지
        if (useSimpleSpriteSwap && anim != null)
        {
            anim.enabled = false;
        }

        if (useSimpleSpriteSwap && sr != null && idleSprite != null)
        {
            sr.sprite = idleSprite;
        }

        // 두 타워가 엇박자로 공격하도록 시작 타이머를 랜덤하게 줍니다.
        attackTimer = Random.Range(0f, 2.0f);
        // 타워 회전 로직 반전 적용 (왼쪽일 때 180도)
        if (mainBoss != null)
        {
            if (transform.position.x > mainBoss.transform.position.x)
            {
                transform.rotation = Quaternion.Euler(0, 0, 0);
            }
            else
            {
                transform.rotation = Quaternion.Euler(0, 180, 0);
            }
        }
    }

    private void Update()
    {
        if (!PhotonNetwork.IsConnected || !PhotonNetwork.IsMasterClient)
            return;
        // 본체 보스가 죽었다면 타워도 알아서 파괴됨
        if (mainBoss != null && mainBoss.currentHp <= 0)
        {
            PhotonNetwork.Destroy(gameObject);
            return;
        }

        attackTimer += Time.deltaTime;
        if (attackTimer >= attackCooldown)
        {
            Transform target = FindClosestPlayer();
            if (target != null)
            {
                attackTimer = 0f;
                ThrowBallAt(target);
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

    private void ThrowBallAt(Transform target)
    {
        Vector3 spawnPos = shootPoint != null ? shootPoint.position : transform.position;
        try
        {
            GameObject ball = PhotonNetwork.Instantiate(ballPrefabName, spawnPos, Quaternion.identity);
            TowerBall ballScript = ball.GetComponent<TowerBall>();
            if (ballScript != null)
            {
                // 플레이어의 발밑을 겨냥합니다
                Vector3 targetPos = target.position;
                targetPos.y -= 1.0f;
                ballScript.photonView.RPC("ThrowTo", RpcTarget.All, targetPos);
            }

            // ⭐ 공 발사와 동시에 애니메이션(이미지 교체) 실행!
            if (photonView != null)
            {
                photonView.RPC(nameof(SyncTowerAnimation), RpcTarget.All);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"🚨 타워 공 생성 에러: {e.Message}");
        }
    }

    [PunRPC]
    private void SyncTowerAnimation()
    {
        if (animCoroutine != null)
            StopCoroutine(animCoroutine);
        animCoroutine = StartCoroutine(TowerAnimationRoutine());
    }

    private IEnumerator TowerAnimationRoutine()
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
                Debug.LogError("🚨 [타워 이미지 오류] 돌아갈 'Idle Sprite' 이미지가 인스펙터에 비어있습니다!");
            }
        }
        else if (!useSimpleSpriteSwap && anim != null)
        {
            anim.Play(idleAnimName);
        }
    }

    // 플레이어가 타워를 부술 수 있게 만들 때 호출되는 함수
    public void TakeDamage(int damage)
    {
        if (photonView != null)
            photonView.RPC(nameof(SyncTowerDamage), RpcTarget.All, damage);
    }

    [PunRPC]
    private void SyncTowerDamage(int damage)
    {
        currentHp -= damage;
        if (currentHp <= 0 && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}
