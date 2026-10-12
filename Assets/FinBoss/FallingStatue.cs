using UnityEngine;
using System.Collections;

public class FallingStatue : MonoBehaviour
{
    [Header("⭐ 낙하 설정")]
    public float fallSpeed = 30f;
    public float dropDistance = 12f;
    public int damage = 25;
    [Header("⭐ 타이밍 설정")]
    public float warningDuration = 1.5f;
    public float waitAtBottom = 1.0f;
    [Header("⭐ 경고판(장판) 설정")]
    public GameObject warningPrefab;
    // ⭐ 바로 여기입니다! 에디터에서 이 X, Y 숫자를 마음대로 바꾸시면 됩니다!
    [Tooltip("X는 가로 폭, Y는 세로 두께입니다. 자유롭게 줄이거나 늘려보세요!")]
    public Vector2 warningSize = new Vector2(1.5f, 0.3f);
    [Header("⭐ 컴포넌트")]
    public SpriteRenderer sr;
    public Collider2D statueCollider;
    private Vector3 startPosition;
    private bool isFalling = false;
    public void StartFall()
    {
        startPosition = transform.position;
        if (sr == null)
            sr = GetComponent<SpriteRenderer>();
        if (statueCollider == null)
            statueCollider = GetComponent<Collider2D>();
        StartCoroutine(FallRoutine());
    }

    private IEnumerator FallRoutine()
    {
        isFalling = true;
        sr.enabled = false;
        statueCollider.enabled = false;
        // 1. 경고 장판 위치 계산
        Vector3 groundPos = startPosition + (Vector3.down * dropDistance);
        groundPos.z = 0f;
        GameObject warningObj = null;
        SpriteRenderer warningSr = null;
        if (warningPrefab != null)
        {
            warningObj = Instantiate(warningPrefab, groundPos, Quaternion.identity);
            warningObj.transform.localScale = new Vector3(warningSize.x, warningSize.y, 1f);
            warningSr = warningObj.GetComponent<SpriteRenderer>();
        }
        else
        {
            warningObj = new GameObject("AutoWarningBox");
            warningObj.transform.position = groundPos;
            // ⭐ 에디터에서 기획자님이 설정한 Warning Size 크기가 여기서 적용됩니다!
            warningObj.transform.localScale = new Vector3(warningSize.x, warningSize.y, 1f);
            warningSr = warningObj.AddComponent<SpriteRenderer>();
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            warningSr.sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            Shader unlitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (unlitShader == null)
                unlitShader = Shader.Find("Sprites/Default");
            if (unlitShader != null)
                warningSr.material = new Material(unlitShader);
        }

        if (warningSr != null)
        {
            warningSr.sortingOrder = 999;
            for (int i = 0; i < 5; i++)
            {
                warningSr.color = new Color(1f, 0f, 0f, 0.3f);
                yield return new WaitForSeconds(warningDuration / 10f);
                warningSr.color = new Color(1f, 0f, 0f, 0.8f);
                yield return new WaitForSeconds(warningDuration / 10f);
            }
        }
        else
        {
            yield return new WaitForSeconds(warningDuration);
        }

        if (warningObj != null)
            Destroy(warningObj);
        // 2. 낙하 단계 (쾅!)
        sr.enabled = true;
        statueCollider.enabled = true;
        float targetY = startPosition.y - dropDistance;
        while (transform.position.y > targetY)
        {
            transform.Translate(Vector3.down * fallSpeed * Time.deltaTime);
            yield return null;
        }

        // 3. 바닥 대기
        yield return new WaitForSeconds(waitAtBottom);
        // 4. 완료 후 파괴
        Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isFalling)
            return;
        PlayerController player = collision.GetComponent<PlayerController>();
        if (player != null && player.photonView != null && player.photonView.IsMine)
        {
            player.photonView.RPC("RPC_PlayerTakeDamage", Photon.Pun.RpcTarget.All, damage);
            Debug.Log($"🏛️ [위험] 룩 조각상에 깔렸습니다! (데미지: {damage})");
        }
    }
}
