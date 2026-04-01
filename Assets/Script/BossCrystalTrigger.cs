using UnityEngine;
using Photon.Pun;

public class BossCrystalTrigger : MonoBehaviourPun
{
    [Tooltip("보스 패턴(낙석, 레이저 등)을 관리하는 매니저를 연결해주세요")]
    public BossPatternManager bossManager;

    // ⭐ [추가됨] 수정 기믹을 관리하는 페이즈 매니저 연결!
    [Tooltip("페이즈(수정 1,2,3 기믹)를 관리하는 매니저를 연결해주세요")]
    public BossPhaseManager phaseManager;

    [Tooltip("어떤 키를 눌러야 상호작용 할지 정합니다. (추천: UpArrow)")]
    public KeyCode interactKey = KeyCode.UpArrow;

    [Tooltip("가까이 갔을 때 띄워줄 UI (없으면 비워두세요)")]
    public GameObject interactUI;

    private bool isPlayerInRange = false;
    private bool hasTriggered = false;

    void Start()
    {
        if (interactUI != null) interactUI.SetActive(false);
    }

    void Update()
    {
        if (hasTriggered) return;

        if (isPlayerInRange && Input.GetKeyDown(interactKey))
        {
            // 1. 보스 공격 패턴(낙석, 레이저 등) 시작!
            if (bossManager != null)
            {
                bossManager.TriggerBossFight();
            }

            // ⭐ 2. [추가됨] 보스 페이즈 1 (수정 기믹) 시작! -> 이때 1번 수정이 나타납니다.
            if (phaseManager != null)
            {
                phaseManager.StartPhase1();
            }

            Debug.Log("🔮 [수정 상호작용] 보스를 깨웠습니다! 1페이즈 시작 및 수정을 파괴합니다.");

            // 3. 상호작용했던 시작용 수정은 모두의 화면에서 없앰
            photonView.RPC("SyncHideCrystal", RpcTarget.All);
        }
    }

    [PunRPC]
    void SyncHideCrystal()
    {
        hasTriggered = true;

        if (interactUI != null) interactUI.SetActive(false);
        gameObject.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasTriggered) return;

        if (collision.CompareTag("Player"))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            if (pc != null && pc.photonView.IsMine)
            {
                isPlayerInRange = true;
                if (interactUI != null) interactUI.SetActive(true);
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
                if (interactUI != null) interactUI.SetActive(false);
            }
        }
    }
}