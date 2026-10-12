using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(Collider2D))]
public class EndingPortal : MonoBehaviourPun
{
    [Header("조건 설정")]
    [Tooltip("이 칸에 감시할 3개의 포탈을 넣어주세요. 얘네가 다 사라지면 엔딩 포탈이 뜹니다.")]
    public GameObject[] targetPortals;
    [Header("상호작용 설정")]
    public KeyCode interactKey = KeyCode.F;
    public string playerLayerName = "Player";
    [Header("엔딩 UI 설정")]
    [Tooltip("상호작용 시 띄워줄 엔딩 캔버스(또는 패널)를 넣어주세요.")]
    public GameObject endingUIPanel;
    private bool isPortalOpen = false;
    private bool isEndingShown = false;
    private PlayerController localPlayerInRange = null;
    private SpriteRenderer sr;
    private Collider2D col;
    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        // 처음에는 투명하게 숨기고 만질 수도 없게 꺼둡니다.
        if (sr != null)
            sr.enabled = false;
        if (col != null)
            col.enabled = false;
        // 엔딩 UI도 처음엔 무조건 꺼둡니다.
        if (endingUIPanel != null)
            endingUIPanel.SetActive(false);
    }

    private void Update()
    {
        if (isEndingShown)
            return;
        // 1. 방장 컴퓨터에서 3개의 포탈이 모두 파괴/비활성화 되었는지 계속 감시합니다.
        if (!isPortalOpen && PhotonNetwork.IsMasterClient)
        {
            bool allCleared = true;
            foreach (GameObject portal in targetPortals)
            {
                // 배열에 넣은 포탈 중 하나라도 살아있고 켜져 있다면, 아직 클리어가 아닙니다.
                if (portal != null && portal.activeInHierarchy)
                {
                    allCleared = false;
                    break;
                }
            }

            if (allCleared)
            {
                // 조건을 만족하면 모든 플레이어의 화면에 엔딩 포탈을 짠! 하고 나타나게 합니다.
                photonView.RPC(nameof(SyncOpenEndingPortal), RpcTarget.All);
            }
        }

        // 2. 포탈이 열려있고, 내 캐릭터가 범위 안에 있으며, F키를 누르면 엔딩!
        if (isPortalOpen && localPlayerInRange != null && Input.GetKeyDown(interactKey))
        {
            photonView.RPC(nameof(SyncShowEndingUI), RpcTarget.All);
        }
    }

    [PunRPC]
    private void SyncOpenEndingPortal()
    {
        isPortalOpen = true;
        // 포탈 이미지와 충돌 판정을 켜서 보이게 만듭니다.
        if (sr != null)
            sr.enabled = true;
        if (col != null)
            col.enabled = true;
        Debug.Log("✨ 모든 포탈이 파괴되어 최종 엔딩 포탈이 열렸습니다!");
    }

    [PunRPC]
    private void SyncShowEndingUI()
    {
        isEndingShown = true;
        if (endingUIPanel != null)
            endingUIPanel.SetActive(true);
        Debug.Log("🎉 게임 클리어! 엔딩 화면 출력");
    }

    // 💡 [중요] UI 버튼(종료 버튼)에 연결해서 쓸 수 있는 게임 종료 함수입니다.
    public void QuitGame()
    {
        Debug.Log("게임을 종료합니다.");
        Application.Quit(); // 실제 빌드된 게임에서 프로그램을 종료시킵니다.
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 유니티 에디터에서는 플레이 모드를 끕니다.
#endif
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isPortalOpen)
            return;
        if (collision.gameObject.layer == LayerMask.NameToLayer(playerLayerName))
        {
            PlayerController pc = collision.GetComponent<PlayerController>();
            if (pc == null)
                pc = collision.GetComponentInParent<PlayerController>();
            if (pc != null && pc.photonView.IsMine && !pc.isDead)
            {
                localPlayerInRange = pc;
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (localPlayerInRange != null)
        {
            if (collision.gameObject == localPlayerInRange.gameObject || collision.transform.parent == localPlayerInRange.transform)
            {
                localPlayerInRange = null;
            }
        }
    }
}
