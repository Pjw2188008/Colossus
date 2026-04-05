using UnityEngine;
using Photon.Pun;
using System.Collections;

// ⭐ IPunObservable 인터페이스를 추가해야 위치 동기화가 가능합니다!
public class PhaseCrystal : MonoBehaviourPun, IPunObservable
{
    [Header("수정 기본 설정")]
    public int crystalType = 1;
    public int maxHp = 50;
    private int currentHp;

    [Header("이동 설정 (수정 2, 3 전용)")]
    public float moveSpeed = 3f;
    public Transform[] waypoints;
    private int currentWaypointIndex = 0;

    private bool isBound = false;
    private SpriteRenderer sr;

    public BossPhaseManager phaseManager;

    // ⭐ 참가자 화면에서 부드럽게 따라갈 방장의 위치
    private Vector3 networkPosition;

    void Start()
    {
        currentHp = maxHp;
        sr = GetComponent<SpriteRenderer>();
        networkPosition = transform.position; // 시작 위치 저장
    }

    void Update()
    {
        // ⭐ 참가자(Player 2)는 방장이 보내준 위치로 부드럽게 이동만 합니다!
        if (!PhotonNetwork.IsMasterClient)
        {
            if (!isBound && (crystalType == 2 || crystalType == 3))
            {
                transform.position = Vector3.MoveTowards(transform.position, networkPosition, moveSpeed * Time.deltaTime * 1.5f);
            }
            return;
        }

        // --- 여기서부터는 방장(MasterClient) 전용 이동 로직 ---
        if (isBound || waypoints == null || waypoints.Length == 0)
            return;

        if (crystalType == 2 || crystalType == 3)
        {
            Transform target = waypoints[currentWaypointIndex];
            transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * Time.deltaTime);

            if (Vector3.Distance(transform.position, target.position) < 0.1f)
            {
                currentWaypointIndex++;
                if (currentWaypointIndex >= waypoints.Length)
                {
                    currentWaypointIndex = 0;
                }
            }
        }
    }

    // ⭐ 방장의 실시간 좌표를 참가자에게 쏴주는 핵심 통신 함수!
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 방장 -> 참가자: 내 좌표 전송
            stream.SendNext(transform.position);
        }
        else
        {
            // 참가자 <- 방장: 방장 좌표 수신
            networkPosition = (Vector3)stream.ReceiveNext();
        }
    }

    // ==========================================
    // 아래는 기존 데미지 및 구속 로직과 완전히 동일합니다.
    // ==========================================
    public void TakeDamage(int damage)
    {
        photonView.RPC("RPC_CrystalHit", RpcTarget.All, damage);
    }

    [PunRPC]
    void RPC_CrystalHit(int damage)
    {
        currentHp -= damage;
        StartCoroutine(HitFlashRoutine());

        Debug.Log($"💎 [수정 {crystalType}] 피격! 남은 HP: {currentHp} / {maxHp}");

        if (currentHp <= 0)
        {
            Die();
        }
    }

    IEnumerator HitFlashRoutine()
    {
        if (sr != null)
        {
            sr.color = Color.red;
            yield return new WaitForSeconds(0.1f);
            sr.color = Color.white;
        }
    }

    public void ApplyBind(float duration, Vector3 exactPos)
    {
        photonView.RPC("RPC_CrystalBind", RpcTarget.All, duration, exactPos);
    }

    [PunRPC]
    void RPC_CrystalBind(float duration, Vector3 exactPos)
    {
        StartCoroutine(BindRoutine(duration, exactPos));
    }

    IEnumerator BindRoutine(float duration, Vector3 exactPos)
    {
        isBound = true;
        transform.position = exactPos;

        if (sr != null) sr.color = Color.magenta;

        yield return new WaitForSeconds(duration);

        if (sr != null) sr.color = Color.white;
        isBound = false;
    }

    void Die()
    {
        Debug.Log($"💥 [수정 {crystalType}] 파괴되었습니다!");

        if (PhotonNetwork.IsMasterClient && phaseManager != null)
        {
            phaseManager.OnCrystalDestroyed(crystalType);
        }

        gameObject.SetActive(false);
    }

    // ==========================================
    // ⭐ [신규] 매니저가 1페이즈 재시작 시 호출하는 리셋 함수
    // ==========================================
    public void ResetCrystalHP()
    {
        // 1. 체력 꽉 채우기
        currentHp = maxHp;

        // 2. 혹시 묶여있었다면 강제 해제
        isBound = false;

        // 3. 움직이는 웨이포인트(경로) 다시 처음부터 시작
        currentWaypointIndex = 0;

        // 4. 색상 원상복구 (맞거나 묶이는 도중에 초기화됐을 경우 방지)
        if (sr != null)
        {
            sr.color = Color.white;
        }

        Debug.Log($"💎 [수정 {crystalType}] HP 및 상태가 완전 초기화되었습니다! (HP: {currentHp})");
    }
}