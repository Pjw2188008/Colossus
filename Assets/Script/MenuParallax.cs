using UnityEngine;

public class MenuParallax : MonoBehaviour
{
    [Header("움직임 강도 (양수: 마우스 방향, 음수: 마우스 반대 방향)")]
    public float moveAmount = 0.5f;
    public float smoothSpeed = 5f; // 부드러움 정도

    private Vector3 startPos;

    void Start()
    {
        // 시작할 때의 원래 위치 기억
        startPos = transform.position;
    }

    void Update()
    {
        // 마우스 위치를 화면 중앙 기준으로 -0.5 ~ 0.5 비율로 계산
        float mouseX = (Input.mousePosition.x / Screen.width) - 0.5f;
        float mouseY = (Input.mousePosition.y / Screen.height) - 0.5f;

        // 목표 위치 계산
        Vector3 targetPos = new Vector3(
            startPos.x + (mouseX * moveAmount),
            startPos.y + (mouseY * moveAmount),
            startPos.z
        );

        // 부드럽게 미끄러지듯 이동
        transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * smoothSpeed);
    }
}