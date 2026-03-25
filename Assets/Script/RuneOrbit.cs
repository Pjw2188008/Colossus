using UnityEngine;

public class RuneOrbit : MonoBehaviour
{
    [Header("공전 설정")]
    public float speed = 90f;        // 회전 속도 
    public float radiusX = 1.5f;     // 좌우 너비 
    public float radiusY = 0.5f;     // 상하 너비 

    [Header("레이어 설정 (입체감)")]
    [Tooltip("플레이어 본체의 Order in Layer 값을 적어주세요 (기본 5)")]
    public int playerSortingOrder = 5;

    private Transform[] runes;
    private SpriteRenderer[] runeRenderers; // ⭐ 룬들의 이미지를 조종할 변수 추가
    private float[] angles;

    void Start()
    {
        int childCount = transform.childCount;
        runes = new Transform[childCount];
        runeRenderers = new SpriteRenderer[childCount];
        angles = new float[childCount];

        for (int i = 0; i < childCount; i++)
        {
            runes[i] = transform.GetChild(i);
            // 자식으로 있는 룬들의 SpriteRenderer를 찾아서 저장해 둡니다.
            runeRenderers[i] = runes[i].GetComponent<SpriteRenderer>();
            angles[i] = (360f / childCount) * i;
        }
    }

    void Update()
    {
        for (int i = 0; i < runes.Length; i++)
        {
            angles[i] += speed * Time.deltaTime;

            float rad = angles[i] * Mathf.Deg2Rad;
            float currentY = Mathf.Sin(rad) * radiusY; // 현재 Y(상하) 위치

            runes[i].localPosition = new Vector3(Mathf.Cos(rad) * radiusX, currentY, 0f);

            // ⭐ 핵심: 룬의 위치에 따라 앞/뒤 레이어를 실시간으로 바꿔줍니다!
            if (runeRenderers[i] != null)
            {
                if (currentY > 0)
                {
                    // 룬이 궤도 위쪽(뒤쪽)을 돌 때 -> 캐릭터보다 뒤로!
                    runeRenderers[i].sortingOrder = playerSortingOrder - 1;
                }
                else
                {
                    // 룬이 궤도 아래쪽(앞쪽)을 돌 때 -> 캐릭터보다 앞으로!
                    runeRenderers[i].sortingOrder = playerSortingOrder + 1;
                }
            }
        }
    }
}