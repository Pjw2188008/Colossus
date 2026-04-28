using UnityEngine;
using Photon.Pun;
using System.Collections;

public class BarrelProjectile : MonoBehaviourPun
{
    [Header("오크통 설정")]
    [Tooltip("스폰될 몬스터의 프리팹 이름")]
    public string monsterPrefabName = "monster";
    [Tooltip("목표 지점까지 날아가는 시간 (초)")]
    public float flyDuration = 1.0f;
    [Tooltip("포물선의 높이")]
    public float arcHeight = 3.0f;
    [Tooltip("땅에 닿은 후 몬스터가 스폰되기까지 대기 시간 (초)")]
    public float spawnDelay = 0.5f;

    [Header("높이(땅 파묻힘) 보정 ⭐")]
    [Tooltip("오크통이 땅에 너무 박히면 이 숫자를 올려주세요! (예: 0.5 ~ 1.0)")]
    public float landingYOffset = 0.5f;

    [Header("이펙트 (선택사항)")]
    public GameObject explosionEffectPrefab;

    private Vector3 startPos;
    private Vector3 targetPos;
    private bool isFlying = false;

    // 보스가 이 함수를 호출하여 오크통을 던집니다.
    [PunRPC]
    public void ThrowTo(Vector3 target)
    {
        startPos = transform.position;

        // ⭐ 오크통이 땅에 덜 박히도록, 도착 높이(Y)를 오프셋만큼 위로 올려줍니다.
        targetPos = target;
        targetPos.y += landingYOffset;

        isFlying = true;
        StartCoroutine(FlyRoutine());
    }

    private IEnumerator FlyRoutine()
    {
        float elapsedTime = 0f;

        while (elapsedTime < flyDuration)
        {
            // 시간에 따른 진행도 (0 ~ 1)
            float t = elapsedTime / flyDuration;

            // X, Z 축은 시작점에서 목표점까지 직선 이동
            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, t);

            // Y 축은 포물선 방정식 적용
            float arc = arcHeight * 4 * (t - t * t);
            currentPos.y += arc;

            transform.position = currentPos;

            // 오크통이 빙글빙글 도는 연출
            transform.Rotate(0, 0, 360f * Time.deltaTime);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        // 정확히 목표 지점(높이가 보정된 지점)에 도착
        transform.position = targetPos;
        transform.rotation = Quaternion.identity; // 땅에 박힌 후 똑바로 서있도록 회전 초기화
        isFlying = false;

        // 땅에 닿은 직후 대기 후 몬스터 소환
        StartCoroutine(SpawnMonsterRoutine());
    }

    private IEnumerator SpawnMonsterRoutine()
    {
        // 지정된 시간 대기
        yield return new WaitForSeconds(spawnDelay);

        // 방장만 몬스터 소환 및 이펙트 처리
        if (PhotonNetwork.IsMasterClient)
        {
            // 이펙트 생성 (설정해둔 경우)
            if (explosionEffectPrefab != null)
            {
                PhotonNetwork.Instantiate(explosionEffectPrefab.name, transform.position, Quaternion.identity);
            }

            // ⭐ 몬스터가 공중에 뜨지 않게, 몬스터 스폰 위치는 다시 보정 전 높이(원래 바닥)로 내려줍니다.
            Vector3 monsterSpawnPos = transform.position;
            monsterSpawnPos.y -= landingYOffset;

            // 몬스터 생성!
            GameObject mob = PhotonNetwork.Instantiate(monsterPrefabName, monsterSpawnPos, Quaternion.identity);

            // 보스에게 방금 태어난 몬스터를 알려줍니다
            BossBehavior boss = FindObjectOfType<BossBehavior>();
            if (boss != null)
            {
                boss.AddSpawnedMonster(mob);
            }

            // 오크통 파괴
            PhotonNetwork.Destroy(gameObject);
        }
    }
}