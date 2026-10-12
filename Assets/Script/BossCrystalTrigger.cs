using UnityEngine;
using Photon.Pun;
using System.Collections;
// 시네머신을 사용하므로 네임스페이스 추가 (버전에 따라 필요 없을 수도 있습니다)
using Cinemachine;

public class BossCrystalTrigger : MonoBehaviourPun
{
    [Header("매니저 연결")]
    [Tooltip("보스 패턴(낙석, 레이저 등)을 관리하는 매니저를 연결해주세요")]
    public BossPatternManager bossManager;
    [Tooltip("페이즈(수정 1,2,3 기믹)를 관리하는 매니저를 연결해주세요")]
    public BossPhaseManager phaseManager;
    [Header("상호작용 설정")]
    [Tooltip("어떤 키를 눌러야 상호작용 할지 정합니다. (추천: UpArrow, F 등)")]
    public KeyCode interactKey = KeyCode.F;
    [Tooltip("가까이 갔을 때 띄워줄 UI (없으면 비워두세요)")]
    public GameObject interactUI;
    [Header("카메라 흔들림 연출 설정")]
    [Tooltip("지진이 지속되며 보스 시작을 대기하는 시간입니다.")]
    public float shakeDuration = 1.5f;
    private bool isPlayerInRange = false;
    private bool hasTriggered = false;
    private void Start()
    {
        if (interactUI != null)
            interactUI.SetActive(false);
    }

    // ⭐ [신규 추가] 오브젝트가 꺼졌다가 다시 켜질 때(리셋될 때) 무조건 실행되는 함수!
    private void OnEnable()
    {
        // 모든 상태를 쌩얼(?)로 초기화해서 다시 F키를 누를 수 있게 만듭니다.
        hasTriggered = false;
        isPlayerInRange = false;
        if (interactUI != null)
            interactUI.SetActive(false);
    }

    private void Update()
    {
        if (hasTriggered)
            return;
        if (isPlayerInRange && Input.GetKeyDown(interactKey))
        {
            hasTriggered = true; // 중복 누름 방지
            // 본인 화면의 UI 즉시 끄기
            if (interactUI != null)
                interactUI.SetActive(false);
            // 멀티플레이 방에 있는 '모든 플레이어'에게 지진 연출 시작하라고 명령!
            photonView.RPC(nameof(RPC_StartEarthquakeSequence), RpcTarget.All);
        }
    }

    [PunRPC]
    private void RPC_StartEarthquakeSequence()
    {
        hasTriggered = true;
        if (interactUI != null)
            interactUI.SetActive(false);
        // 지진 코루틴 시작
        StartCoroutine(EarthquakeAndStartBossRoutine());
    }

    private IEnumerator EarthquakeAndStartBossRoutine()
    {
        Debug.Log("🌋 [연출 시작] 우르르쾅쾅! 지진 발생!");
        // 1. 시네머신 전용 카메라 흔들림 (Impulse) 발생!
        CinemachineImpulseSource impulseSource = GetComponent<CinemachineImpulseSource>();
        if (impulseSource != null)
        {
            impulseSource.GenerateImpulse();
        }
        else
        {
            Debug.LogWarning("⚠️ 경고: 이 오브젝트에 'Cinemachine Impulse Source' 컴포넌트가 안 붙어있습니다!");
        }

        // 2. 설정한 시간(shakeDuration)만큼 보스전 시작을 대기
        yield return new WaitForSeconds(shakeDuration);
        Debug.Log("🔮 [연출 종료] 보스가 깨어납니다!");
        // 3. 흔들림이 끝난 직후, 방장(MasterClient)만 매니저들에게 시작 명령을 내림 (중복 실행 방지)
        if (PhotonNetwork.IsMasterClient)
        {
            if (bossManager != null)
                bossManager.TriggerBossFight();
            if (phaseManager != null)
                phaseManager.StartPhase1();
        }

        // 4. 상호작용했던 시작용 수정은 파괴 (비활성화)
        // 나중에 보스전 실패 시 매니저가 이 녀석을 다시 SetActive(true)로 살려줍니다.
        // 그러면 위에 추가한 OnEnable()이 실행되면서 완벽하게 리셋됩니다!
        gameObject.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasTriggered)
            return;
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                isPlayerInRange = true;
                if (interactUI != null)
                    interactUI.SetActive(true);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                isPlayerInRange = false;
                if (interactUI != null)
                    interactUI.SetActive(false);
            }
        }
    }
}
