using UnityEngine;
using System.Collections;

[RequireComponent(typeof(LineRenderer))]
public class CrystalLaser : MonoBehaviour
{
    private LineRenderer lineRenderer;

    [Header("레이저 설정")]
    public float telegraphWidth = 0.1f;
    public float beamWidth = 0.8f;
    public Color laserColor = new Color(0.7f, 0f, 1f, 1f);

    public int damage = 30;
    public LayerMask targetLayer;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.enabled = false;
        lineRenderer.useWorldSpace = true;
    }

    // ⭐ 이제 방향 대신 정확한 끝점(endPos)을 직접 받습니다!
    public void FireLaser(Vector3 startPos, Vector3 endPos, float telegraphTime, float duration)
    {
        StopAllCoroutines();
        StartCoroutine(LaserRoutine(startPos, endPos, telegraphTime, duration));
    }

    IEnumerator LaserRoutine(Vector3 startPos, Vector3 endPos, float telegraphTime, float duration)
    {
        lineRenderer.SetPosition(0, startPos);
        lineRenderer.SetPosition(1, endPos);
        lineRenderer.enabled = true;

        // 1. 예고선 (반투명)
        lineRenderer.startWidth = telegraphWidth;
        lineRenderer.endWidth = telegraphWidth;
        Color tColor = laserColor; tColor.a = 0.3f;
        lineRenderer.startColor = tColor; lineRenderer.endColor = tColor;

        yield return new WaitForSeconds(telegraphTime);

        // 2. 본 레이저 (뚜렷하게)
        lineRenderer.startWidth = beamWidth;
        lineRenderer.endWidth = beamWidth;
        lineRenderer.startColor = laserColor; lineRenderer.endColor = laserColor;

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
                PlayerController pc = hit.collider.GetComponent<PlayerController>();
                if (pc != null && pc.photonView.IsMine) pc.TakeDamage(damage);
            }
        }
    }
}