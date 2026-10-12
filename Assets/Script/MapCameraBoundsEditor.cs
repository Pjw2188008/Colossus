#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

[CustomEditor(typeof(MapCameraBounds))]
public sealed class MapCameraBoundsEditor : Editor
{
    private readonly BoxBoundsHandle handle = new BoxBoundsHandle();

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Scene 뷰에서 초록색 영역의 핸들을 드래그해 범위를 지정하세요. 콜라이더는 필요 없습니다. 플레이어가 영역에 들어가면 자동 적용됩니다. 작은 영역에서는 화면이 영역 안에 들어오도록 확대됩니다.", MessageType.Info);
    }

    private void OnSceneGUI()
    {
        MapCameraBounds map = (MapCameraBounds)target;
        Rect rect = map.WorldRect;
        handle.center = new Vector3(rect.center.x, rect.center.y, map.transform.position.z);
        handle.size = new Vector3(rect.width, rect.height, 0);
        handle.axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Y;
        handle.SetColor(new Color(0.2f, 0.9f, 0.8f));
        EditorGUI.BeginChangeCheck();
        handle.DrawHandle();
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(map, "Resize Map Camera Bounds");
            map.center = (Vector2)(handle.center - map.transform.position);
            map.size = new Vector2(Mathf.Max(0.1f, handle.size.x), Mathf.Max(0.1f, handle.size.y));
            EditorUtility.SetDirty(map);
        }
    }

    [MenuItem("GameObject/Camera/Map Camera Bounds", false, 10)]
    private static void CreateBounds(MenuCommand command)
    {
        GameObject go = new GameObject("Map Camera Bounds");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Map Camera Bounds");
        go.AddComponent<MapCameraBounds>();
        Selection.activeGameObject = go;
    }
}
#endif
