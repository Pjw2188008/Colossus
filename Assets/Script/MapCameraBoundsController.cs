using Cinemachine;
using UnityEngine;

/// <summary>Clamps the final orthographic view to newly authored map rectangles.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineVirtualCamera))]
public sealed class MapCameraBoundsController : CinemachineExtension
{
    private MapCameraBounds currentBounds;

    protected override void Awake()
    {
        base.Awake();
        // Old tutorial/door colliders must not constrain this new system.
        foreach (CinemachineConfiner2D legacy in GetComponents<CinemachineConfiner2D>())
            legacy.enabled = false;
    }

    public void RefreshBounds()
    {
        if (VirtualCamera == null || VirtualCamera.Follow == null)
        {
            currentBounds = null;
            return;
        }
        MapCameraBounds selected = null;
        float smallestArea = float.PositiveInfinity;
        foreach (MapCameraBounds zone in MapCameraBounds.Active)
        {
            if (zone == null || !zone.isActiveAndEnabled || !zone.Contains(VirtualCamera.Follow.position))
                continue;
            Rect rect = zone.WorldRect;
            float area = rect.width * rect.height;
            if (selected == null || zone.priority > selected.priority ||
                (zone.priority == selected.priority && area < smallestArea))
            {
                selected = zone;
                smallestArea = area;
            }
        }
        // An unconfigured map must not inherit a previous map's restriction.
        currentBounds = selected;
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize)
            return;
        RefreshBounds();
        if (currentBounds == null || !state.Lens.Orthographic)
            return;

        Rect bounds = currentBounds.WorldRect;
        float aspect = Mathf.Max(0.01f, state.Lens.Aspect);
        // Include camera roll when calculating the visible rectangle.
        float angle = state.FinalOrientation.eulerAngles.z * Mathf.Deg2Rad;
        float cos = Mathf.Abs(Mathf.Cos(angle));
        float sin = Mathf.Abs(Mathf.Sin(angle));
        float widthFactor = aspect * cos + sin;
        float heightFactor = cos + aspect * sin;
        LensSettings lens = state.Lens;
        // Small rooms zoom in just enough to prevent showing outside the map.
        lens.OrthographicSize = Mathf.Min(lens.OrthographicSize,
            Mathf.Min(bounds.width * 0.5f / widthFactor, bounds.height * 0.5f / heightFactor));
        state.Lens = lens;
        float halfWidth = lens.OrthographicSize * widthFactor;
        float halfHeight = lens.OrthographicSize * heightFactor;
        Vector3 position = state.FinalPosition;
        Vector3 clamped = position;
        clamped.x = Mathf.Clamp(position.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
        clamped.y = Mathf.Clamp(position.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight);
        state.PositionCorrection += clamped - position;
    }
}
