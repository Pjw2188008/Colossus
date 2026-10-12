using UnityEngine;
using System.Collections;

public class CameraShake : MonoBehaviour
{
    // 어디서든 쉽게 불러올 수 있도록 스태틱(Static)으로 만듭니다.
    public static CameraShake Instance;
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    // 외부에서 흔들림 시간과 강도를 조절할 수 있는 함수
    public void ShakeCamera(float duration, float magnitude)
    {
        StartCoroutine(ShakeRoutine(duration, magnitude));
    }

    private IEnumerator ShakeRoutine(float duration, float magnitude)
    {
        Vector3 originalPos = transform.localPosition;
        float elapsed = 0.0f;
        while (elapsed < duration)
        {
            // 랜덤한 X, Y 위치를 계산해서 카메라를 미세하게 이동시킵니다.
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;
            transform.localPosition = new Vector3(originalPos.x + x, originalPos.y + y, originalPos.z);
            elapsed += Time.deltaTime;
            yield return null; // 다음 프레임까지 대기
        }

        // 흔들림이 끝나면 원래 위치로 깔끔하게 복구!
        transform.localPosition = originalPos;
    }
}
