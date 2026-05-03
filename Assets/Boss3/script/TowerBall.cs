using UnityEngine;
using Photon.Pun;
using System.Collections;

public class TowerBall : MonoBehaviourPun
{
    [Header("투척 공 설정")]
    public float flyDuration = 1.2f;    // 날아가는 시간
    public float arcHeight = 4.0f;      // 포물선 높이
    public int damage = 15;             // 데미지

    [Header("이펙트")]
    public GameObject explosionEffectPrefab;

    private Vector3 startPos;
    private Vector3 targetPos;
    private bool isDestroyed = false;

    void Start()
    {
        // 어디에도 닿지 못했을 때 5초 뒤 강제 소멸 (안전장치)
        if (photonView.IsMine) Invoke("RequestDestroy", 5f);
    }

    [PunRPC]
    public void ThrowTo(Vector3 target)
    {
        startPos = transform.position;
        targetPos = target;
        StartCoroutine(FlyRoutine());
    }

    private IEnumerator FlyRoutine()
    {
        float elapsedTime = 0f;

        while (elapsedTime < flyDuration)
        {
            float t = elapsedTime / flyDuration;

            // X, Z는 목표를 향해 직선 이동
            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, t);

            // Y축 포물선 계산 (가운데서 가장 높이 올라감)
            float arc = arcHeight * 4 * (t - t * t);
            currentPos.y += arc;

            transform.position = currentPos;

            // 공이 굴러가며 회전하는 연출
            transform.Rotate(0, 0, 360f * Time.deltaTime * 2f);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        transform.position = targetPos;

        HitAndDestroy(); // 목적지 바닥에 닿으면 폭발!
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        if (!photonView.IsMine || isDestroyed) return;
        if (col.isTrigger) return; // 투명한 스킬 범위 무시
        if (col.CompareTag("Boss") || col.gameObject.layer == LayerMask.NameToLayer("Boss")) return; // 보스 팀킬 방지

        // 1. 플레이어 직격
        if (col.CompareTag("Player"))
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc == null) pc = col.GetComponentInParent<PlayerController>();

            if (pc != null && !pc.isDead)
            {
                pc.TakeDamage(damage);
                HitAndDestroy();
            }
        }
        // 2. 바닥, 벽 등 구조물에 먼저 맞으면 폭발
        else if (col.CompareTag("bossGround") || col.CompareTag("Ground") || col.CompareTag("OneWay") || col.gameObject.layer == LayerMask.NameToLayer("Wall"))
        {
            HitAndDestroy();
        }
    }

    private void HitAndDestroy()
    {
        if (isDestroyed) return;
        isDestroyed = true;

        if (explosionEffectPrefab != null)
        {
            PhotonNetwork.Instantiate(explosionEffectPrefab.name, transform.position, Quaternion.identity);
        }
        RequestDestroy();
    }

    private void RequestDestroy()
    {
        if (gameObject != null && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
}