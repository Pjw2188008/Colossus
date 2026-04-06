using UnityEngine;
using System.Collections;

[RequireComponent(typeof(LineRenderer))]
public class CrystalLaser : MonoBehaviour
{
    private LineRenderer lineRenderer;

    [Header("레이저 설정")]
    public float telegraphWidth = 0.1f;
    public float beamWidth = 0.8f;

    // ⭐ 예고선 전용 색상 추가 (반투명 빨간색)
    public Color telegraphColor = new Color(1f, 0f, 0f, 0.4f);
    // ⭐ 실제 레이저 색상 (불투명 보라색)
    public Color laserColor = new Color(0.7f, 0f, 1f, 1f);

    public int damage = 30;
    public LayerMask targetLayer;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.enabled = false;
        lineRenderer.useWorldSpace = true;
    }

    public void FireLaser(Vector3 startPos, Vector3 endPos, float telegraphTime, float duration)
    {
        StopAllCoroutines();
        StartCoroutine(LaserRoutine(startPos, endPos, telegraphTime, duration));
    }

    // ⭐ 색상과 굵기를 강제로 적용하는 전용 함수 (startColor 버그 해결)
    private void SetLaserStyle(Color c, float width)
    {
        lineRenderer.startWidth = width;
        lineRenderer.endWidth = width;

        // startColor 대신 Gradient를 사용해야 최신 환경에서 색상이 무조건 바뀝니다.
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(c, 0.0f), new GradientColorKey(c, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(c.a, 0.0f), new GradientAlphaKey(c.a, 1.0f) }
        );
        lineRenderer.colorGradient = gradient;
    }

    IEnumerator LaserRoutine(Vector3 startPos, Vector3 endPos, float telegraphTime, float duration)
    {
        lineRenderer.SetPosition(0, startPos);
        lineRenderer.SetPosition(1, endPos);
        lineRenderer.enabled = true;

        // 1. 예고선 (반투명 빨간색 강제 적용)
        SetLaserStyle(telegraphColor, telegraphWidth);

        yield return new WaitForSeconds(telegraphTime);

        // 2. 본 레이저 (뚜렷한 보라색 강제 적용)
        SetLaserStyle(laserColor, beamWidth);

        HandleDamage(startPos, endPos);

        yield return new WaitForSeconds(duration);

        lineRenderer.enabled = false;
    }

    void HandleDamage(Vector3 start, Vector3 end)
    {
        Vector2 dir = (end - start).normalized;
        float dist = Vector3.Distance(start, end);
        RaycastHit2D[] hits = Physics2D.CircleCastAll(start, beamWidth / 2f, dir, dist, targetLayer);

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider.CompareTag("Player"))
            {
                // (주의) 멀티플레이 시, 스크립트 이름(PlayerController)은 기획자님 게임 환경에 맞게 유지됩니다.
                PlayerController pc = hit.collider.GetComponent<PlayerController>();
                if (pc != null && pc.photonView.IsMine) pc.TakeDamage(damage);
            }
        }
    }
}