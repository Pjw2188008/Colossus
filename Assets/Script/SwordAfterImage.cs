using UnityEngine;

public class SwordAfterImage : MonoBehaviour
{
    private SpriteRenderer sr;
    private float fadeSpeed;
    private Color color;
    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    // 잔상이 생성될 때 호출되는 초기화 함수
    public void SetAfterImage(Sprite sprite, float speed)
    {
        if (sr != null)
        {
            sr.sprite = sprite;
            // 잔상이 진짜 "등 뒤"에 있도록 시각적 순서(Sorting Order)를 검(3)보다 낮은(2) 강제 고정합니다.
            sr.sortingOrder = 2;
        }

        fadeSpeed = speed;
        // 초기 색상은 하얀색(불투명)으로 설정합니다.
        color = Color.white;
    }

    private void Update()
    {
        // Update 함수에서 실시간으로 Alpha 값을 줄여 서서히 투명하게 만듭니다.
        color.a -= fadeSpeed * Time.deltaTime;
        sr.color = color;
        // 완전히 투명해지면 스스로를 파괴합니다.
        if (color.a <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
