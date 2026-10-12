using UnityEngine;
using Photon.Pun;
using System.Collections;

[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(Collider2D))]
public class BossStarterBox : MonoBehaviourPun
{
    [Header("상호작용 설정")]
    public KeyCode interactKey = KeyCode.F;
    public string playerLayerName = "Player";
    [Header("연출 설정 (선택사항)")]
    public Sprite openBoxSprite; // 상자가 열렸을 때 이미지 (옵션)
    private Sprite originalSprite;
    private SpriteRenderer sr;
    private bool isActivated = false;
    private PlayerController localPlayerInRange = null;
    private BossBehavior mainBoss;
    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            originalSprite = sr.sprite;
        // 맵에 있는 보스 본체를 찾습니다.
        mainBoss = FindObjectOfType<BossBehavior>();
        if (mainBoss == null)
        {
            Debug.LogError("🚨 [BossStarterBox] 맵에서 보스(BossBehavior)를 찾을 수 없습니다!");
        }
    }

    private void Update()
    {
        // 상자가 아직 작동 안 했고, 내 캐릭터가 근처에 있고, F키를 누르면 작동!
        if (!isActivated && localPlayerInRange != null && Input.GetKeyDown(interactKey))
        {
            // 중복 실행 방지
            isActivated = true;
            // 모든 플레이어 화면에서 상자 작동 이벤트를 실행합니다.
            photonView.RPC(nameof(SyncActivateBox), RpcTarget.All);
        }
    }

    [PunRPC]
    private void SyncActivateBox()
    {
        isActivated = true;
        Debug.Log("📦 상자를 건드렸습니다! 2초 뒤 보스가 깨어납니다...");
        if (sr != null && openBoxSprite != null)
        {
            sr.sprite = openBoxSprite; // 상자 열린 이미지로 변경
        }

        StartCoroutine(WakeUpBossRoutine());
    }

    private IEnumerator WakeUpBossRoutine()
    {
        // 2초 동안 긴장감을 줍니다.
        yield return new WaitForSeconds(2.0f);
        if (mainBoss != null)
        {
            mainBoss.WakeUpBoss();
        }

        // 보스가 깨어난 뒤 상자는 파괴하거나 비활성화 (여기서는 투명하게 만들고 충돌 해제)
        if (sr != null)
            sr.enabled = false;
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = false;
    }

    // ⭐ 보스방이 리셋될 때 이 함수가 호출되어 상자도 원상복구됩니다!
    [PunRPC]
    public void SyncResetBox()
    {
        isActivated = false;
        if (sr != null)
        {
            sr.sprite = originalSprite;
            sr.enabled = true;
        }

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.enabled = true;
        Debug.Log("📦 [보스 리셋] 보스 시작 상자가 다시 배치되었습니다.");
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        if (isActivated)
            return;
        if (col.gameObject.layer == LayerMask.NameToLayer(playerLayerName))
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc == null)
                pc = col.GetComponentInParent<PlayerController>();
            if (pc != null && pc.photonView.IsMine && !pc.isDead)
            {
                localPlayerInRange = pc;
            }
        }
    }

    private void OnTriggerExit2D(Collider2D col)
    {
        if (localPlayerInRange != null)
        {
            if (col.gameObject == localPlayerInRange.gameObject || col.transform.parent == localPlayerInRange.transform)
            {
                localPlayerInRange = null;
            }
        }
    }
}
