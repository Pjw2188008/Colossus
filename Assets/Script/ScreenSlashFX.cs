using UnityEngine;

public class ScreenSlashFX : MonoBehaviour
{
    [Header("화면 가르기 연출 설정")]
    public float duration = 0.3f;      // 선이 유지되는 시간
    public float maxWidth = 60f;       // 선의 최대 길이 (화면 밖으로 뚫고 나가게 엄청 길게!)
    public float initialThickness = 0.5f; // 처음 선의 두께

    private SpriteRenderer sr;
    private float timer = 0f;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        // 처음 생성될 때는 안 보이게 크기를 0으로 시작
        transform.localScale = new Vector3(0f, initialThickness, 1f);

        // 무조건 화면 맨 앞에 그려지도록 레이어 순서를 아주 높게 줍니다.
        sr.sortingOrder = 50;
    }

    void Update()
    {
        timer += Time.deltaTime;
        float progress = timer / duration;

        // 1. 길이는 순식간에 확! 늘어납니다 (Lerp와 Pow를 섞어 속도감 극대화)
        float currentWidth = Mathf.Lerp(0f, maxWidth, Mathf.Pow(progress, 0.2f));

        // 2. 두께는 서서히 얇아집니다 (베인 자국이 닫히는 느낌)
        float currentThickness = Mathf.Lerp(initialThickness, 0f, progress);

        transform.localScale = new Vector3(currentWidth, currentThickness, 1f);

        // 3. 서서히 투명하게 사라집니다
        if (sr != null)
        {
            Color c = sr.color;
            c.a = Mathf.Lerp(1f, 0f, progress);
            sr.color = c;
        }

        // 수명이 다하면 스스로 삭제
        if (timer >= duration)
        {
            Destroy(gameObject);
        }
    }
}