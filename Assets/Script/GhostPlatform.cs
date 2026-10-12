using UnityEngine;
using System.Collections;
using Photon.Pun;

public class GhostPlatform : MonoBehaviourPun
{
    private SpriteRenderer spriteRenderer;
    private Collider2D myCollider;
    [Header("발판 설정")]
    public bool isPermanent = false;
    public float activeDuration = 3.0f;
    public float hiddenAlpha = 0.2f;
    private bool isActivated = false;
    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        myCollider = GetComponent<Collider2D>();
    }

    private void Start()
    {
        EnterShadowMode();
    }

    [PunRPC]
    public void ActivatePlatform()
    {
        if (isActivated && isPermanent)
            return;
        TurnOn();
        if (isPermanent)
            return;
        StopAllCoroutines();
        StartCoroutine(DisableRoutine());
    }

    private void TurnOn()
    {
        isActivated = true;
        // ⭐ [수정됨] 밟을 수 있게 Trigger를 끕니다 (단단해짐)
        myCollider.isTrigger = false;
        spriteRenderer.color = Color.white;
    }

    private IEnumerator DisableRoutine()
    {
        yield return new WaitForSeconds(activeDuration);
        for (int i = 0; i < 3; i++)
        {
            spriteRenderer.color = new Color(1, 1, 1, 0.5f);
            yield return new WaitForSeconds(0.1f);
            spriteRenderer.color = Color.white;
            yield return new WaitForSeconds(0.1f);
        }

        EnterShadowMode();
    }

    private void EnterShadowMode()
    {
        isActivated = false;
        // ⭐ [수정됨] 통과되도록 Trigger를 켭니다 (유령 상태)
        // 이렇게 해야 플레이어의 빛(OverlapCircle)에 감지가 됩니다!
        myCollider.isTrigger = true;
        spriteRenderer.color = new Color(1, 1, 1, hiddenAlpha);
    }
}
