using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 은신처 고정 물건 인스펙터 · 씬 뷰 — 끌어 놓으면 칸에 맞춤, 차지한 칸 표시 (겹치거나 그리드 밖이면 빨강)
// 칸 맞춤 함수는 씬에 놓는 은신처 상자(Interactable_HideoutEditor) · Tools_HideoutGrid도 사용
[CustomEditor(typeof(HideoutGridObject))]
[CanEditMultipleObjects]
public class HideoutGridObjectEditor : Editor
{
    private const string SizeField     = "<GridSize>k__BackingField";     // 칸 수 변수
    private const string CellField     = "<GridCell>k__BackingField";     // 시작 칸 변수
    private const string RotationField = "<GridRotation>k__BackingField"; // 회전 단계 변수
    private const float  SizeTolerance = 0.05f; // 크기 자동 계산 — 칸보다 이만큼(m) 이하로 넘치는 건 무시

    private static readonly Color FreeColor    = new Color(0.2f, 1f, 0.3f, 0.25f); // 빈 칸
    private static readonly Color OverlapColor = new Color(1f, 0.2f, 0.2f, 0.35f); // 겹침 · 그리드 밖


    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("씬 뷰에서 끌어 놓으면 가장 가까운 칸에 맞춰집니다. 칸 수는 회전 0 기준입니다.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("90도 회전"))       foreach (Object t in targets) Rotate((HideoutGridObject)t);
            if (GUILayout.Button("크기 자동 계산")) foreach (Object t in targets) AutoSize((HideoutGridObject)t);
            if (GUILayout.Button("칸에 맞추기"))     foreach (Object t in targets) Snap((HideoutGridObject)t);
        }
    }

    // 끌어 놓은 순간(마우스 뗌) 칸에 맞춤
    private void OnSceneGUI()
    {
        if (Application.isPlaying || Event.current.rawType != EventType.MouseUp) return;

        HideoutGridObject obj = (HideoutGridObject)target;
        if (!obj.transform.hasChanged) return;
        Snap(obj);
    }


    #region 공통

    // 같은 씬의 설치 그리드 — 없으면 null
    public static MapController_Hideout FindGrid(Component obj)
    {
        foreach (GameObject root in obj.gameObject.scene.GetRootGameObjects())
        {
            MapController_Hideout grid = root.GetComponentInChildren<MapController_Hideout>(true);
            if (grid != null) return grid;
        }
        return null;
    }

    // 회전 단계 (0~3) — baseYaw 기준 Y 회전을 90도 단위로
    private static int GetRotationStep(Transform t, float baseYaw = 0f) => ((Mathf.RoundToInt((t.eulerAngles.y - baseYaw) / 90f) % 4) + 4) % 4;

    // 회전에 맞춘 칸 수 — 90 · 270도면 X · Z 바꿈
    private static Vector2Int Rotated(Vector2Int size, int step) => step % 2 == 1 ? new Vector2Int(size.y, size.x) : size;

    // 가운데 위치 → 가장 가까운 시작 칸 (그리드 안으로 밀어 넣음)
    private static Vector2Int NearestCell(MapController_Hideout grid, Vector3 center, Vector2Int size)
    {
        Vector3    corner = grid.AreaToWorld(Vector2Int.zero, Vector2Int.zero); // (0,0) 칸의 모서리
        Vector2Int count  = grid.GridCount;
        return new Vector2Int(
            Mathf.Clamp(Mathf.RoundToInt((center.x - corner.x) / MapController_Hideout.CellSize - size.x * 0.5f), 0, Mathf.Max(0, count.x - size.x)),
            Mathf.Clamp(Mathf.RoundToInt((center.z - corner.z) / MapController_Hideout.CellSize - size.y * 0.5f), 0, Mathf.Max(0, count.y - size.y)));
    }

    // 물건이 차지한 영역 — 고정 물건은 기록된 칸, 은신처 상자는 위치 · 방향으로 계산 (MapController_Hideout/PlaceSceneBox와 같은 기준)
    public static bool TryGetArea(Component obj, MapController_Hideout grid, out RectInt area)
    {
        area = default;
        if (obj is HideoutGridObject fixedObj) { area = new RectInt(fixedObj.GridCell, fixedObj.RotatedSize); return true; }
        if (!(obj is Interactable_Hideout box) || grid == null || box.IsEdge) return false; // 칸 사이 가구는 칸을 안 차지

        Vector2Int size   = Rotated(box.GridSize, GetRotationStep(box.transform, GetPrefabYaw(box)));
        Vector3    corner = grid.AreaToWorld(Vector2Int.zero, Vector2Int.zero);
        Vector3    pos    = box.transform.position;
        Vector2Int cell   = new Vector2Int(
            Mathf.RoundToInt((pos.x - corner.x) / MapController_Hideout.CellSize - size.x * 0.5f),
            Mathf.RoundToInt((pos.z - corner.z) / MapController_Hideout.CellSize - size.y * 0.5f));
        area = new RectInt(cell, size);
        return true;
    }

    // 다른 고정 물건 · 씬 상자와 겹치거나 그리드 밖인지
    public static bool IsOverlapping(Component obj, MapController_Hideout grid)
    {
        if (!TryGetArea(obj, grid, out RectInt area)) return false;
        if (grid != null && (!grid.IsInside(area.min) || !grid.IsInside(area.max - Vector2Int.one))) return true;

        foreach (GameObject root in obj.gameObject.scene.GetRootGameObjects())
        {
            List<Component> others = new List<Component>(root.GetComponentsInChildren<HideoutGridObject>(true));
            others.AddRange(root.GetComponentsInChildren<Interactable_Hideout>(true));
            foreach (Component other in others)
                if (other != obj && TryGetArea(other, grid, out RectInt otherArea) && area.Overlaps(otherArea)) return true;
        }
        return false;
    }

    // 차지한 칸을 바닥에 표시
    private static void DrawArea(Component obj)
    {
        MapController_Hideout grid = FindGrid(obj);
        if (grid == null || !TryGetArea(obj, grid, out RectInt area)) return;

        Vector3 center = grid.AreaToWorld(area.position, area.size) + Vector3.up * 0.02f;
        Gizmos.color = IsOverlapping(obj, grid) ? OverlapColor : FreeColor;
        Gizmos.DrawCube(center, new Vector3(area.size.x * MapController_Hideout.CellSize, 0.02f, area.size.y * MapController_Hideout.CellSize));
    }

    #endregion


    #region 고정 물건

    // 물건 메쉬 전체 범위 (월드) — 렌더러가 없으면 위치만
    private static Bounds GetBounds(Component obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(obj.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    // Y축 90도 회전 후 칸에 맞춤
    public static void Rotate(HideoutGridObject obj)
    {
        Undo.RecordObject(obj.transform, "고정 물건 회전");
        obj.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * obj.transform.rotation;
        Snap(obj);
    }

    // 메쉬 크기 → 칸 수 — 1m 칸으로 올림 (조금 넘치는 건 무시, 가구 메이커도 사용)
    public static Vector2Int CellsFromBounds(Bounds bounds)
    {
        return new Vector2Int(
            Mathf.Max(1, Mathf.CeilToInt((bounds.size.x - SizeTolerance) / MapController_Hideout.CellSize)),
            Mathf.Max(1, Mathf.CeilToInt((bounds.size.z - SizeTolerance) / MapController_Hideout.CellSize)));
    }

    // 메쉬 크기로 칸 수 계산 — 1m 칸으로 올림 (조금 넘치는 건 무시), 회전 0 기준으로 저장
    public static void AutoSize(HideoutGridObject obj)
    {
        Vector2Int size = CellsFromBounds(GetBounds(obj));

        SerializedObject so = new SerializedObject(obj);
        so.FindProperty(SizeField).vector2IntValue = Rotated(size, GetRotationStep(obj.transform)); // 월드 크기 → 회전 0 기준
        so.ApplyModifiedProperties();
    }

    // 가장 가까운 칸에 맞춤 — 회전은 90도 단위로, 메쉬 가운데를 영역 가운데에 (높이는 그대로), 시작 칸 · 회전 단계 기록
    public static void Snap(HideoutGridObject obj)
    {
        MapController_Hideout grid = FindGrid(obj);
        if (grid == null) { Debug.LogWarning($"[HideoutGridObject] 같은 씬에 MapController_Hideout 없음 — {obj.name}"); return; }

        Transform t = obj.transform;
        Undo.RecordObject(t, "고정 물건 칸 맞춤");
        int step = GetRotationStep(t);
        Vector3 euler = t.eulerAngles;
        t.rotation = Quaternion.Euler(euler.x, step * 90f, euler.z);

        Vector2Int size   = Rotated(obj.GridSize, step);
        Vector3    center = GetBounds(obj).center;
        Vector2Int cell   = NearestCell(grid, center, size);

        Vector3 target = grid.AreaToWorld(cell, size);
        t.position += new Vector3(target.x - center.x, 0f, target.z - center.z);
        t.hasChanged = false;

        SerializedObject so = new SerializedObject(obj);
        so.FindProperty(CellField).vector2IntValue = cell;
        so.FindProperty(RotationField).intValue    = step;
        so.ApplyModifiedProperties();
    }

    #endregion


    #region 은신처 상자

    // 상자 프리팹의 기본 방향 (Y) — 프리팹이 아니면 0
    private static float GetPrefabYaw(Interactable_Hideout box)
    {
        Interactable_Hideout prefab = PrefabUtility.GetCorrespondingObjectFromSource(box);
        return prefab != null ? prefab.transform.eulerAngles.y : 0f;
    }

    // Y축 90도 회전 후 칸에 맞춤
    public static void RotateBox(Interactable_Hideout box)
    {
        Undo.RecordObject(box.transform, "은신처 상자 회전");
        box.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * box.transform.rotation;
        SnapBox(box);
    }

    // 가장 가까운 칸에 맞춤 — 프리팹 방향 기준 90도 단위, 기준점을 영역 가운데에 (높이는 그대로, 게임에서는 y = 0)
    public static void SnapBox(Interactable_Hideout box)
    {
        MapController_Hideout grid = FindGrid(box);
        if (grid == null) { Debug.LogWarning($"[Interactable_Hideout] 같은 씬에 MapController_Hideout 없음 — {box.name}"); return; }

        Transform t = box.transform;
        Undo.RecordObject(t, "은신처 상자 칸 맞춤");
        Interactable_Hideout prefab = PrefabUtility.GetCorrespondingObjectFromSource(box);
        Quaternion baseRotation = prefab != null ? prefab.transform.rotation : Quaternion.identity;
        int step = GetRotationStep(t, GetPrefabYaw(box));
        t.rotation = Quaternion.Euler(0f, 90f * step, 0f) * baseRotation; // MapController_Hideout/RotatedQuaternion과 같은 방식

        Vector3 target = box.IsEdge ? NearestEdgeCenter(grid, t.position, step, Mathf.Max(1, box.GridSize.x)) : grid.AreaToWorld(NearestCell(grid, t.position, Rotated(box.GridSize, step)), Rotated(box.GridSize, step));
        t.position   = new Vector3(target.x, t.position.y, target.z);
        t.hasChanged = false;
    }

    // 가장 가까운 경계선(len칸) 가운데 — 회전 0 · 2는 X 방향 선, 1 · 3은 Z 방향 선 (MapController_Hideout/NearestEdge와 같은 기준)
    private static Vector3 NearestEdgeCenter(MapController_Hideout grid, Vector3 pos, int step, int len)
    {
        float      cell   = MapController_Hideout.CellSize;
        Vector3    corner = grid.AreaToWorld(Vector2Int.zero, Vector2Int.zero);
        Vector2Int count  = grid.GridCount;
        float x = (pos.x - corner.x) / cell, z = (pos.z - corner.z) / cell;
        return step % 2 == 0
            ? corner + new Vector3((Mathf.Clamp(Mathf.RoundToInt(x - len * 0.5f), 0, Mathf.Max(0, count.x - len)) + len * 0.5f) * cell, 0f, Mathf.Clamp(Mathf.RoundToInt(z), 0, count.y) * cell)
            : corner + new Vector3(Mathf.Clamp(Mathf.RoundToInt(x), 0, count.x) * cell, 0f, (Mathf.Clamp(Mathf.RoundToInt(z - len * 0.5f), 0, Mathf.Max(0, count.y - len)) + len * 0.5f) * cell);
    }

    #endregion


    // 씬 뷰에 차지한 칸 표시 — 선택 안 해도 보임
    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected)]
    private static void DrawFootprint(HideoutGridObject obj, GizmoType type) => DrawArea(obj);

    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected)]
    private static void DrawBoxFootprint(Interactable_Hideout box, GizmoType type)
    {
        if (!Application.isPlaying) DrawArea(box); // 게임 중에는 설치 그리드가 표시
    }
}
