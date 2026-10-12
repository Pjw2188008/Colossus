using UnityEngine;
using Photon.Pun;
using System.Collections;

public class TowerBall : MonoBehaviourPun
{
    [Header("투척 궤도 설정")]
    public float flyDuration = 1.2f;
    public float arcHeight = 4.0f;
    [Header("시한폭탄 설정")]
    [Tooltip("오크통처럼 땅에 박힐 때 높이 보정 (예: 0.5)")]
    public float landingYOffset = 0.5f;
    [Tooltip("땅에 박힌 후 터질 때까지 걸리는 시간 (초)")]
    public float explosionDelay = 1.5f;
    [Header("장판 소환 설정 (바닥)")]
    [Tooltip("터질 때 바닥에 생성할 불장판 프리팹 이름 (Resources 폴더 안)")]
    public string fireZonePrefabName = "FireZone";
    [Tooltip("불장판이 바닥에 딱 맞게 위치를 조절합니다. (보통 0 또는 -0.5)")]
    public float fireZoneYOffset = 0f;
    [Header("시각 효과 설정 (공중)")]
    [Tooltip("펑 터질 때 생성될 폭발 이미지(프리팹)")]
    public GameObject explosionEffectPrefab;
    [Tooltip("폭발 이펙트가 공중에 예쁘게 뜨도록 높이를 조절합니다. (예: 1.0)")]
    public float explosionYOffset = 1.0f;
    private Vector3 startPos;
    private Vector3 targetPos;
    private bool isDestroyed = false;
    private void Start()
    {
        // 일정 시간 후 안전 삭제 (버그 방지)
        if (photonView.IsMine)
            Invoke(nameof(RequestDestroy), 10f);
        // 날아가는 도중 물리적 충돌이 일어나지 않도록 콜라이더를 끕니다.
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
    }

    [PunRPC]
    public void ThrowTo(Vector3 target)
    {
        startPos = transform.position;
        Vector3 realGroundPos = target;
        // ⭐ 핵심: 플레이어가 공중 발판에 있어도, 그 아래에 있는 '진짜 바닥'을 찾아냅니다!
        // 목표 X좌표에서 살짝 위(target.y + 5f)부터 아래(Vector2.down)로 쭉 탐색합니다.
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(target.x, target.y + 5f), Vector2.down, 50f);
        foreach (var hit in hits)
        {
            // 부딪힌 물체의 태그가 "Ground" 이거나 "bossGround" 일 경우
            if (hit.collider != null && (hit.collider.CompareTag("Ground") || hit.collider.CompareTag("bossGround")))
            {
                realGroundPos = hit.point; // 그 위치를 진짜 바닥(최종 목적지)으로 확정!
                break;
            }
        }

        // 찾아낸 진짜 바닥 위치에 높이 보정치를 더해 최종 타겟 설정
        targetPos = realGroundPos;
        targetPos.y += landingYOffset;
        StartCoroutine(FlyAndExplodeRoutine());
    }

    private IEnumerator FlyAndExplodeRoutine()
    {
        float elapsedTime = 0f;
        while (elapsedTime < flyDuration)
        {
            float t = elapsedTime / flyDuration;
            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, t);
            float arc = arcHeight * 4 * (t - t * t);
            currentPos.y += arc;
            transform.position = currentPos;
            transform.Rotate(0, 0, 360f * Time.deltaTime * 2f);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        // 바닥에 안착
        transform.position = targetPos;
        transform.rotation = Quaternion.identity;
        float timer = 0f;
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        // 1.5초 동안 깜빡거리며 대기
        while (timer < explosionDelay)
        {
            if (sr != null)
            {
                sr.color = Color.Lerp(Color.white, Color.red, Mathf.PingPong(timer * 5f, 1f));
            }

            timer += Time.deltaTime;
            yield return null;
        }

        Explode();
    }

    private void Explode()
    {
        if (isDestroyed)
            return;
        isDestroyed = true;
        if (PhotonNetwork.IsMasterClient)
        {
            // 1. 바닥에 '불장판' 소환 (데미지용)
            if (!string.IsNullOrEmpty(fireZonePrefabName))
            {
                Vector3 firePos = transform.position;
                firePos.y += fireZoneYOffset;
                PhotonNetwork.Instantiate(fireZonePrefabName, firePos, Quaternion.identity);
            }

            // 2. 공중에 '폭발 이펙트' 소환 (시각 효과용)
            if (explosionEffectPrefab != null)
            {
                Vector3 explosionPos = transform.position;
                explosionPos.y += explosionYOffset;
                PhotonNetwork.Instantiate(explosionEffectPrefab.name, explosionPos, Quaternion.identity);
            }

            // 3. 폭탄(공) 역할 종료 및 삭제
            RequestDestroy();
        }
    }

    private void RequestDestroy()
    {
        if (gameObject != null && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
}
