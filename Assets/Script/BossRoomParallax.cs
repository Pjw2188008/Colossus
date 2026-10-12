using UnityEngine;

public class BossRoomParallax : MonoBehaviour
{
    [Header("기준 설정")]
    public Transform mainCamera;
    public Vector2 roomCenter; // 보스 방의 정중앙 좌표 (기즈모 확인)
    [Header("움직임 강도 (보통 0.05 ~ 0.2 사이 권장)")]
    [Tooltip("값이 커질수록 배경이 많이 움직입니다. 너무 크면 맵을 벗어나요!")]
    public float parallaxStrength = 0.1f;
    private Vector3 startPosition;
    private void Start()
    {
        if (mainCamera == null)
        {
            Camera camera = Camera.main;
            if (camera != null)
                mainCamera = camera.transform;
        }

        startPosition = transform.position; // 배경의 처음 배치 위치
    }

    // 카메라 이동이 다 끝난 후 배경을 배치해야 덜덜거리지 않습니다.
    private void LateUpdate()
    {
        if (mainCamera == null)
            return;
        // 1. 카메라가 방 중앙에서 얼마나 떨어져 있는지 계산 (오프셋)
        float offsetX = mainCamera.position.x - roomCenter.x;
        float offsetY = mainCamera.position.y - roomCenter.y;
        // 2. 오프셋에 강도를 곱해 배경 이동값 결정 (카메라와 반대로 움직여야 입체감이 남)
        // 0.1을 곱하면 카메라가 10만큼 갈 때 배경은 1만큼만 반대로 움직임
        float newX = startPosition.x - (offsetX * parallaxStrength);
        float newY = startPosition.y - (offsetY * parallaxStrength);
        // 3. 배경 위치 적용 (Z축은 유지)
        transform.position = new Vector3(newX, newY, transform.position.z);
    }

    // 에디터에서 방 중앙을 잡기 편하게 빨간 점을 그려줍니다.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(new Vector3(roomCenter.x, roomCenter.y, 0), 0.5f);
    }
}
