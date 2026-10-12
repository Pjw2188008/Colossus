using UnityEngine;

public class SimpleParallax : MonoBehaviour
{
    [Tooltip("메인 카메라를 넣어주세요. (비워두면 자동으로 Main Camera를 찾습니다)")]
    public Transform mainCamera;
    [Tooltip("움직임 비율! (0 = 전경처럼 안 움직임, 1 = 하늘처럼 카메라를 완벽히 따라다님)")]
    public float parallaxMultiplier = 0.5f;
    [Tooltip("Y축(위아래)도 입체감을 줄까요?")]
    public bool enableVerticalParallax = false;
    private Vector3 startPosition;
    private Vector3 cameraStartPos;
    private void Start()
    {
        // 카메라를 안 넣었다면 태그로 자동 찾기
        if (mainCamera == null)
        {
            Camera camera = Camera.main;
            if (camera != null)
                mainCamera = camera.transform;
        }

        // 시작할 때의 배경 위치와 카메라 위치 저장
        startPosition = transform.position;
        if (mainCamera != null)
            cameraStartPos = mainCamera.position;
    }

    private void LateUpdate()
    {
        if (mainCamera == null)
            return;
        // 카메라가 원래 위치에서 얼마나 이동했는지 계산
        Vector3 cameraTravel = mainCamera.position - cameraStartPos;
        float targetX = startPosition.x + (cameraTravel.x * parallaxMultiplier);
        float targetY = enableVerticalParallax ? startPosition.y + (cameraTravel.y * parallaxMultiplier) : transform.position.y;
        // 배경 이동 적용!
        transform.position = new Vector3(targetX, targetY, transform.position.z);
    }
}
