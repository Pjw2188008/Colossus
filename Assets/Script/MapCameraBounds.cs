using System.Collections.Generic;
using UnityEngine;

/// <summary>Independent, world-axis-aligned camera region. No physics collider is needed.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Camera/Map Camera Bounds")]
public sealed class MapCameraBounds : MonoBehaviour
{
    internal static readonly List<MapCameraBounds> Active = new List<MapCameraBounds>();

    [Tooltip("오브젝트 위치 기준 중심 오프셋 (월드 단위). 회전/스케일은 적용하지 않습니다.")]
    public Vector2 center;
    [Tooltip("카메라에 보여도 되는 맵 영역의 가로/세로 크기 (월드 단위).")]
    public Vector2 size = new Vector2(40, 24);
    [Tooltip("영역이 겹치면 높은 값 우선, 같은 값이면 작은 영역 우선.")]
    public int priority;

    public Rect WorldRect
    {
        get
        {
            Vector2 safeSize = new Vector2(Mathf.Max(0.1f, size.x), Mathf.Max(0.1f, size.y));
            return new Rect((Vector2)transform.position + center - safeSize * 0.5f, safeSize);
        }
    }

    private void OnEnable()
    {
        if (!Active.Contains(this))
            Active.Add(this);
    }

    private void OnDisable() => Active.Remove(this);

    private void OnValidate()
    {
        size.x = Mathf.Max(0.1f, size.x);
        size.y = Mathf.Max(0.1f, size.y);
    }

    internal bool Contains(Vector3 position)
    {
        Rect bounds = WorldRect;
        return position.x >= bounds.xMin && position.x <= bounds.xMax &&
               position.y >= bounds.yMin && position.y <= bounds.yMax;
    }

    private void OnDrawGizmos()
    {
        Rect bounds = WorldRect;
        Gizmos.color = new Color(0.2f, 0.9f, 0.8f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(bounds.center.x, bounds.center.y, transform.position.z),
            new Vector3(bounds.width, bounds.height, 0));
    }
}
