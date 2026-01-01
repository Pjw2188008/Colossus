using UnityEngine;

public class DashAfterImage : MonoBehaviour
{
    private SpriteRenderer sr;
    private Color color;

    [Header("설정")]
    public float activeTime = 0.5f; // 잔상이 유지되는 시간
    public float fadeSpeed = 0.8f;  // 사라지는 속도 (낮을수록 천천히 사라짐)
    private float alpha;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    // 잔상이 활성화될 때마다 호출
    public void SetAfterImage(Sprite sprite, Vector3 pos, Vector3 scale)
    {
        transform.position = pos;
        transform.localScale = scale;
        sr.sprite = sprite; // 플레이어의 현재 스프라이트를 복사

        alpha = 1f; // 불투명하게 시작
        color = new Color(0.5f, 0.8f, 1f, alpha); // 파란색 톤의 잔상 (원하는 색으로 변경 가능)
        sr.color = color;
    }

    private void Update()
    {
        // 서서히 투명해짐
        alpha -= fadeSpeed * Time.deltaTime;
        color.a = alpha;
        sr.color = color;

        if (alpha <= 0)
        {
            Destroy(gameObject); // 투명해지면 삭제 (나중에 오브젝트 풀링으로 최적화 가능)
        }
    }
}