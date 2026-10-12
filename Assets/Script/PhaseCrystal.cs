using UnityEngine;
using UnityEngine.UI; // ⭐ UI를 다루기 위해 추가해야 합니다!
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
    [Header("UI 설정")]
    public Image hpFillImage; // ⭐ 체력바의 채워지는(Fill) 이미지 컴포넌트
    private bool isBound = false;
    private SpriteRenderer sr;
    public BossPhaseManager phaseManager;
    // ⭐ 참가자 화면에서 부드럽게 따라갈 방장의 위치
    private Vector3 networkPosition;
    private void Start()
    {
        currentHp = maxHp;
        sr = GetComponent<SpriteRenderer>();
        networkPosition = transform.position; // 시작 위치 저장
        UpdateHpBar(); // ⭐ 시작할 때 체력바 꽉 채워주기
    }

    private void Update()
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
            stream.SendNext(transform.position);
        }
        else
        {
            networkPosition = (Vector3)stream.ReceiveNext();
        }
    }

    public void TakeDamage(int damage)
    {
        photonView.RPC(nameof(RPC_CrystalHit), RpcTarget.All, damage);
    }

    [PunRPC]
    private void RPC_CrystalHit(int damage)
    {
        currentHp -= damage;
        StartCoroutine(HitFlashRoutine());
        UpdateHpBar(); // ⭐ 데미지를 입었을 때 체력바 업데이트
        Debug.Log($"💎 [수정 {crystalType}] 피격! 남은 HP: {currentHp} / {maxHp}");
        if (currentHp <= 0)
        {
            Die();
        }
    }

    private IEnumerator HitFlashRoutine()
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
        photonView.RPC(nameof(RPC_CrystalBind), RpcTarget.All, duration, exactPos);
    }

    [PunRPC]
    private void RPC_CrystalBind(float duration, Vector3 exactPos)
    {
        StartCoroutine(BindRoutine(duration, exactPos));
    }

    private IEnumerator BindRoutine(float duration, Vector3 exactPos)
    {
        isBound = true;
        transform.position = exactPos;
        if (sr != null)
            sr.color = Color.magenta;
        yield return new WaitForSeconds(duration);
        if (sr != null)
            sr.color = Color.white;
        isBound = false;
    }

    private void Die()
    {
        Debug.Log($"💥 [수정 {crystalType}] 파괴되었습니다!");
        if (PhotonNetwork.IsMasterClient && phaseManager != null)
        {
            phaseManager.OnCrystalDestroyed(crystalType);
        }

        gameObject.SetActive(false);
    }

    public void ResetCrystalHP()
    {
        currentHp = maxHp;
        isBound = false;
        currentWaypointIndex = 0;
        if (sr != null)
        {
            sr.color = Color.white;
        }

        UpdateHpBar(); // ⭐ 리셋 시 체력바도 다시 꽉 채워주기
        Debug.Log($"💎 [수정 {crystalType}] HP 및 상태가 완전 초기화되었습니다! (HP: {currentHp})");
    }

    // ==========================================
    // ⭐ [신규] 체력바 UI 비율을 업데이트하는 함수
    // ==========================================
    private void UpdateHpBar()
    {
        if (hpFillImage != null)
        {
            // 현재 체력을 최대 체력으로 나누어 0 ~ 1 사이의 값으로 만듦
            hpFillImage.fillAmount = (float)currentHp / maxHp;
        }
    }
}
