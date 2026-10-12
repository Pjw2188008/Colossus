using UnityEngine;
using System.Collections;

public class ScaleUpEffect : MonoBehaviour
{
    [Header("효과 설정")]
    [Tooltip("커지는 데 걸리는 시간 (초)")]
    public float duration = 0.5f;
    // 원래 물체가 가지고 있던 크기를 저장할 변수
    private Vector3 originalScale;
    private void Start()
    {
        // 1. 생성된 순간의 크기를 원래 크기로 저장해둡니다.
        originalScale = transform.localScale;
        // 2. 물체의 크기를 아주 작게(0에 가깝게) 만듭니다.
        transform.localScale = Vector3.zero;
        // 3. 부드럽게 크기를 키우는 코루틴 실행
        StartCoroutine(ScaleUpRoutine());
    }

    private IEnumerator ScaleUpRoutine()
    {
        float currentTime = 0f;
        // 지정된 시간(duration) 동안 반복
        while (currentTime < duration)
        {
            currentTime += Time.deltaTime;
            // 시간 경과 비율 (0 ~ 1)
            float t = currentTime / duration;
            // t값에 따라 0(zero)에서 원래 크기(originalScale)로 부드럽게 변화시킵니다.
            // Lerp 함수는 '선형'으로 커지지만, 원하신다면 애니메이션 커브를 사용해
            // '스윽' 하는 느낌을 더 쫄깃하게 만들 수도 있습니다.
            transform.localScale = Vector3.Lerp(Vector3.zero, originalScale, t);
            // 다음 프레임까지 대기
            yield return null;
        }

        // 혹시라도 오차가 생기지 않도록, 마지막에 원래 크기로 확실하게 고정합니다.
        transform.localScale = originalScale;
    }
}
