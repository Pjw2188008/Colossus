using UnityEngine;
using Photon.Pun;

// ⭐ 멀티플레이 동기화를 위해 MonoBehaviourPun 상속으로 변경했습니다.
public class BossCrystalTrigger : MonoBehaviourPun
{
    [Tooltip("보스 패턴을 관리하는 매니저 스크립트를 연결해주세요")]
    public BossPatternManager bossManager;

    [Tooltip("어떤 키를 눌러야 상호작용 할지 정합니다. (기본값 F)")]
    public KeyCode interactKey = KeyCode.F;

    [Tooltip("가까이 갔을 때 띄워줄 'F키를 누르세요' 같은 UI (없으면 비워두세요)")]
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
            // 1. 매니저의 보스전 시작 스위치를 켭니다
            if (bossManager != null)
            {
                bossManager.TriggerBossFight();
            }

            Debug.Log("🔮 [수정 상호작용] 보스를 깨웠습니다! 수정을 파괴합니다.");

            // 2. ⭐ 나뿐만 아니라 상대방 화면에서도 수정을 동시에 없애라고 명령합니다!
            photonView.RPC("SyncHideCrystal", RpcTarget.All);
        }
    }

    // ==========================================
    // ⭐ 추가된 RPC: 모두의 화면에서 수정 비활성화
    // ==========================================
    [PunRPC]
    void SyncHideCrystal()
    {
        hasTriggered = true;

        // 떠 있던 UI 끄기
        if (interactUI != null) interactUI.SetActive(false);

        // ⭐ 수정 오브젝트를 아예 꺼버립니다 (사라짐)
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