using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 은신처 배치 창 — 열려 있는 은신처 씬에 가구 프리팹 배치(버튼 · 씬 뷰 클릭), 그리드 상부 숨기기, 선택한 가구 회전 · 칸 맞춤
public class Tools_HideoutGrid : EditorWindow
{
    private const string PrefabRoot = "Assets/Resources/Prefab/Hideout"; // 가구 프리팹 폴더

    private static readonly string[] CategoryLabels = { "박스", "가구", "침구류", "가벽" }; // EHideoutCategory 순서

    [SerializeField] private int   SelectedGridIndex;   // 대상 은신처 씬 인덱스
    [SerializeField] private int   SelectedPrefabIndex; // 드롭다운에서 고른 프리팹 인덱스
    [SerializeField] private int   RotationStep;        // 배치 회전 단계 (0~3, 1단계 = 90도)
    [SerializeField] private bool  IsClickPlaceMode;    // 씬 뷰 클릭 배치 모드 켜짐 여부
    [SerializeField] private bool  HideAboveToggle;     // 그리드 상부 오브젝트 숨기기 수동 토글
    [SerializeField] private float HideMinHeight = 2f;  // 이 높이(m) 이상 떠 있는 상부 오브젝트만 숨김

    private readonly List<Interactable_Hideout> Prefabs       = new List<Interactable_Hideout>(); // 배치 가능한 가구 프리팹 목록
    private readonly List<GameObject>           HiddenObjects = new List<GameObject>();           // 이 창이 임시로 숨긴 오브젝트 목록 (원복용)
    private string[]                            PrefabLabels  = System.Array.Empty<string>();     // 드롭다운 표시 이름
    private Vector2                             ScrollPos;                                        // 창 스크롤 위치
    private string                              HiddenScenePath;                                  // 현재 숨김을 적용 중인 씬 경로
    private float                               AppliedHideHeight;                                // 현재 숨김에 적용된 기준 높이 (m)


    [MenuItem("Tools/Dead Outlook/은신처/은신처 배치")]
    private static void Open() => GetWindow<Tools_HideoutGrid>("은신처 배치");

    private void OnEnable()
    {
        RefreshPrefabs();
        SceneView.duringSceneGui += OnSceneGUI;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        IsClickPlaceMode = false;
        RestoreHiddenObjects();
    }

    private void OnFocus() => RefreshPrefabs();

    private void OnGUI()
    {
        ScrollPos = EditorGUILayout.BeginScrollView(ScrollPos);

        // 열려 있는 은신처 씬 찾기
        List<MapController_Hideout> grids = FindHideoutGrids();
        MapController_Hideout targetGrid = null;

        EditorGUILayout.LabelField("대상 은신처 씬", EditorStyles.boldLabel);
        if (grids.Count == 0)
        {
            EditorGUILayout.HelpBox("열려 있는 은신처 씬(MapController_Hideout)이 없습니다.\n은신처 씬을 연 뒤 배치할 수 있습니다.", MessageType.Warning);
            if (IsClickPlaceMode) IsClickPlaceMode = false;
        }
        else if (grids.Count == 1)
        {
            targetGrid = grids[0];
            EditorGUILayout.LabelField("씬", targetGrid.gameObject.scene.name, EditorStyles.miniLabel);
        }
        else
        {
            string[] sceneNames = new string[grids.Count];
            for (int i = 0; i < grids.Count; i++) sceneNames[i] = grids[i].gameObject.scene.name;
            SelectedGridIndex = Mathf.Clamp(SelectedGridIndex, 0, grids.Count - 1);
            SelectedGridIndex = EditorGUILayout.Popup("씬", SelectedGridIndex, sceneNames);
            targetGrid = grids[SelectedGridIndex];
        }

        // 배치할 프리팹 드롭다운
        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("가구 배치", EditorStyles.boldLabel);
        if (GUILayout.Button("목록 새로고침", GUILayout.Width(96f))) RefreshPrefabs();
        EditorGUILayout.EndHorizontal();

        Interactable_Hideout selectedPrefab = null;
        if (Prefabs.Count == 0)
        {
            EditorGUILayout.HelpBox($"배치할 프리팹이 없습니다. ({PrefabRoot})", MessageType.Info);
            if (IsClickPlaceMode) IsClickPlaceMode = false;
        }
        else
        {
            SelectedPrefabIndex = Mathf.Clamp(SelectedPrefabIndex, 0, Prefabs.Count - 1);
            SelectedPrefabIndex = EditorGUILayout.Popup("배치할 가구", SelectedPrefabIndex, PrefabLabels);
            selectedPrefab = Prefabs[SelectedPrefabIndex];
        }

        // 배치 회전
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("배치 회전", $"{RotationStep * 90}°");
        if (GUILayout.Button("90도 회전 (R)", GUILayout.Width(100f)))
        {
            RotationStep = (RotationStep + 1) % 4;
            SceneView.RepaintAll();
        }
        EditorGUILayout.EndHorizontal();

        // 버튼 배치 · 클릭 배치 모드
        bool canPlace = !Application.isPlaying && targetGrid != null && selectedPrefab != null;
        EditorGUILayout.Space(4f);
        using (new EditorGUI.DisabledScope(!canPlace))
        {
            if (GUILayout.Button("씬 뷰 중앙에 배치", GUILayout.Height(28f)))
                PlaceAtSceneCenter(targetGrid, selectedPrefab);

            bool nextMode = GUILayout.Toggle(IsClickPlaceMode, IsClickPlaceMode ? "클릭 배치 모드 켜짐 (좌클릭 배치 · R 회전 · ESC 종료)" : "씬 뷰 클릭 배치 모드", "Button", GUILayout.Height(28f));
            if (nextMode != IsClickPlaceMode)
            {
                IsClickPlaceMode = nextMode;
                SceneView.RepaintAll();
            }
        }

        // 그리드 상부 숨기기 (수동 토글 + 클릭 배치 모드 자동 연동, 씬 파일 오염 없음)
        using (new EditorGUI.DisabledScope(Application.isPlaying || targetGrid == null))
        {
            string hideLabel = IsClickPlaceMode
                ? "그리드 상부 숨김 중 (클릭 배치 모드 연동)"
                : (HideAboveToggle ? "그리드 상부 숨기기 켜짐 (다시 누르면 복구)" : "그리드 상부 숨기기");
            HideAboveToggle = GUILayout.Toggle(HideAboveToggle, hideLabel, "Button", GUILayout.Height(24f));
            HideMinHeight = Mathf.Max(0.1f, EditorGUILayout.DelayedFloatField("숨김 기준 높이 (m)", HideMinHeight));
        }
        SyncVisibility(targetGrid);

        // 선택한 가구 조작
        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("선택 가구 조정", EditorStyles.boldLabel);
        Interactable_Hideout selectedBox = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Interactable_Hideout>() : null;
        using (new EditorGUI.DisabledScope(Application.isPlaying || selectedBox == null))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("선택 가구 90도 회전")) HideoutGridObjectEditor.RotateBox(selectedBox);
            if (GUILayout.Button("선택 가구 칸에 맞추기")) HideoutGridObjectEditor.SnapBox(selectedBox);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
    }


    #region 프리팹 · 씬 조회

    // 열려 있는 모든 씬에서 MapController_Hideout 찾기
    private static List<MapController_Hideout> FindHideoutGrids()
    {
        List<MapController_Hideout> grids = new List<MapController_Hideout>();
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            Scene scene = EditorSceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                MapController_Hideout grid = root.GetComponentInChildren<MapController_Hideout>(true);
                if (grid != null) { grids.Add(grid); break; }
            }
        }
        return grids;
    }

    // Prefab/Hideout 아래 Interactable_Hideout 프리팹 목록 새로고침
    private void RefreshPrefabs()
    {
        Prefabs.Clear();
        if (AssetDatabase.IsValidFolder(PrefabRoot))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Interactable_Hideout prefab = AssetDatabase.LoadAssetAtPath<Interactable_Hideout>(path);
                if (prefab != null) Prefabs.Add(prefab);
            }
        }

        Prefabs.Sort((a, b) =>
        {
            int cat = a.Category.CompareTo(b.Category);
            return cat != 0 ? cat : a.BoxType.CompareTo(b.BoxType);
        });

        string[] typeNames = new string[Prefabs.Count];
        for (int i = 0; i < Prefabs.Count; i++) typeNames[i] = Prefabs[i].BoxType.ToString();
        string[] displayNames = Tools_HideoutFurnitureMaker.GetDisplayNames(typeNames);

        PrefabLabels = new string[Prefabs.Count];
        for (int i = 0; i < Prefabs.Count; i++)
        {
            Interactable_Hideout p = Prefabs[i];
            int catIdx = (int)p.Category;
            string cat = catIdx >= 0 && catIdx < CategoryLabels.Length ? CategoryLabels[catIdx] : p.Category.ToString();
            PrefabLabels[i] = $"[{cat}] {displayNames[i]} ({p.name})";
        }
    }

    // 현재 선택된 대상 은신처 그리드 반환 — 없으면 null
    private MapController_Hideout GetTargetGrid()
    {
        List<MapController_Hideout> grids = FindHideoutGrids();
        if (grids.Count == 0) return null;
        return grids[Mathf.Clamp(SelectedGridIndex, 0, grids.Count - 1)];
    }

    #endregion


    #region 배치

    // 현재 씬 뷰 중앙(바닥 y=0) 근처에 프리팹 배치
    private void PlaceAtSceneCenter(MapController_Hideout grid, Interactable_Hideout prefab)
    {
        Vector3 pos = grid.AreaToWorld(grid.GridCount / 2, Vector2Int.one);
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            Ray ray = new Ray(view.camera.transform.position, view.camera.transform.forward);
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter) && enter > 0f && enter < 200f)
                pos = ray.GetPoint(enter);
            else
                pos = new Vector3(view.pivot.x, 0f, view.pivot.z);
        }
        PlacePrefab(grid, prefab, pos, RotationStep);
    }

    // 프리팹을 MapController_Hideout 자식으로 인스턴스화하고 칸에 맞춤
    private void PlacePrefab(MapController_Hideout grid, Interactable_Hideout prefab, Vector3 worldPos, int rotationStep)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, grid.transform);
        if (go == null) return;

        Undo.RegisterCreatedObjectUndo(go, "은신처 가구 배치");

        go.transform.position = new Vector3(worldPos.x, 0f, worldPos.z);
        go.transform.rotation = Quaternion.Euler(0f, 90f * rotationStep, 0f) * prefab.transform.rotation;

        Interactable_Hideout box = go.GetComponent<Interactable_Hideout>();
        if (box != null) HideoutGridObjectEditor.SnapBox(box);

        Selection.activeGameObject = go;
    }

    // 씬 뷰 클릭 배치 모드 — 미리보기 · 좌클릭 배치 · R 회전 · ESC 종료
    private void OnSceneGUI(SceneView sceneView)
    {
        if (!IsClickPlaceMode || Application.isPlaying) return;

        MapController_Hideout grid = GetTargetGrid();
        Interactable_Hideout prefab = Prefabs.Count > 0 ? Prefabs[Mathf.Clamp(SelectedPrefabIndex, 0, Prefabs.Count - 1)] : null;
        if (grid == null || prefab == null) return;

        Event e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            IsClickPlaceMode = false;
            SyncVisibility(grid);
            e.Use();
            Repaint();
            sceneView.Repaint();
            return;
        }
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.R)
        {
            RotationStep = (RotationStep + 1) % 4;
            e.Use();
            Repaint();
            sceneView.Repaint();
            return;
        }

        int controlId = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(controlId);

        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter)) return;
        Vector3 hit = ray.GetPoint(enter);

        if (e.type == EventType.MouseMove) sceneView.Repaint();
        else if (e.type == EventType.Repaint) DrawPlacementPreview(grid, prefab, hit, RotationStep);
        else if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !e.control && !e.shift)
        {
            PlacePrefab(grid, prefab, hit, RotationStep);
            e.Use();
        }
    }

    // 클릭 배치 모드 미리보기 — 차지할 칸 · 정면 화살표 표시
    private static void DrawPlacementPreview(MapController_Hideout grid, Interactable_Hideout prefab, Vector3 hit, int step)
    {
        float cell = MapController_Hideout.CellSize;
        Vector3 corner = grid.AreaToWorld(Vector2Int.zero, Vector2Int.zero);
        Vector2Int count = grid.GridCount;

        Vector3 center;
        Vector3 boxSize;
        if (prefab.IsEdge)
        {
            int len = Mathf.Max(1, prefab.GridSize.x);
            float gx = (hit.x - corner.x) / cell, gz = (hit.z - corner.z) / cell;
            center = step % 2 == 0
                ? corner + new Vector3((Mathf.Clamp(Mathf.RoundToInt(gx - len * 0.5f), 0, Mathf.Max(0, count.x - len)) + len * 0.5f) * cell, 0.03f, Mathf.Clamp(Mathf.RoundToInt(gz), 0, count.y) * cell)
                : corner + new Vector3(Mathf.Clamp(Mathf.RoundToInt(gx), 0, count.x) * cell, 0.03f, (Mathf.Clamp(Mathf.RoundToInt(gz - len * 0.5f), 0, Mathf.Max(0, count.y - len)) + len * 0.5f) * cell);
            boxSize = step % 2 == 0 ? new Vector3(len * cell, 0.02f, 0.08f) : new Vector3(0.08f, 0.02f, len * cell);
        }
        else
        {
            Vector2Int size = step % 2 == 1 ? new Vector2Int(prefab.GridSize.y, prefab.GridSize.x) : prefab.GridSize;
            Vector2Int start = new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt((hit.x - corner.x) / cell - size.x * 0.5f), 0, Mathf.Max(0, count.x - size.x)),
                Mathf.Clamp(Mathf.RoundToInt((hit.z - corner.z) / cell - size.y * 0.5f), 0, Mathf.Max(0, count.y - size.y)));
            center = grid.AreaToWorld(start, size) + Vector3.up * 0.03f;
            boxSize = new Vector3(size.x * cell, 0.02f, size.y * cell);
        }

        // 미리보기 영역 사각형 + 정면 방향 화살표
        Vector3 half = boxSize * 0.5f;
        Vector3[] verts =
        {
            center + new Vector3(-half.x, 0f, -half.z),
            center + new Vector3( half.x, 0f, -half.z),
            center + new Vector3( half.x, 0f,  half.z),
            center + new Vector3(-half.x, 0f,  half.z),
        };
        Handles.DrawSolidRectangleWithOutline(verts, new Color(0.2f, 0.9f, 1f, 0.25f), Color.cyan);

        Vector3 forward = Quaternion.Euler(0f, 90f * step, 0f) * Vector3.forward;
        float arrowLen = Mathf.Max(half.x, half.z) + 0.3f;
        Handles.color = Color.cyan;
        Handles.DrawLine(center, center + forward * arrowLen);
    }

    #endregion


    #region 그리드 상부 숨기기

    // 플레이 진입 시 임시 숨김 자동 복구
    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;
        IsClickPlaceMode = false;
        RestoreHiddenObjects();
    }

    // 토글 · 클릭 배치 모드 상태에 맞춰 씬 뷰 숨김 동기화
    private void SyncVisibility(MapController_Hideout targetGrid)
    {
        bool shouldHide = !Application.isPlaying && targetGrid != null && (HideAboveToggle || IsClickPlaceMode);
        if (!shouldHide)
        {
            if (HiddenObjects.Count > 0 || HiddenScenePath != null) RestoreHiddenObjects();
            return;
        }

        string scenePath = targetGrid.gameObject.scene.path;
        if (HiddenScenePath == scenePath && Mathf.Approximately(AppliedHideHeight, HideMinHeight)) return; // 이미 같은 조건으로 적용됨

        RestoreHiddenObjects();
        HideAboveGridObjects(targetGrid);
    }

    // 그리드 XZ 영역 위에서 기준 높이 이상 떠 있는 상부 오브젝트(천장 · 면조명 등)만 씬 뷰에서 숨김 (바닥 · 벽 · 가구 유지)
    private void HideAboveGridObjects(MapController_Hideout grid)
    {
        const float edgeMargin = 0.05f; // 그리드 테두리에 붙은 벽 · 문틀 제외 여유 (m)

        Scene scene = grid.gameObject.scene;
        Vector3 minCorner = grid.AreaToWorld(Vector2Int.zero, Vector2Int.zero);
        Vector3 maxCorner = minCorner + new Vector3(grid.GridCount.x * MapController_Hideout.CellSize, 0f, grid.GridCount.y * MapController_Hideout.CellSize);

        HashSet<GameObject> keep = new HashSet<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MapController_Hideout c in root.GetComponentsInChildren<MapController_Hideout>(true)) AddWithDescendants(c.gameObject, keep);
            foreach (Interactable_Hideout  c in root.GetComponentsInChildren<Interactable_Hideout>(true))  AddWithDescendants(c.gameObject, keep);
            foreach (HideoutGridObject     c in root.GetComponentsInChildren<HideoutGridObject>(true))     AddWithDescendants(c.gameObject, keep);
            foreach (Light                 c in root.GetComponentsInChildren<Light>(true))                 keep.Add(c.gameObject);
        }

        SceneVisibilityManager vis = SceneVisibilityManager.instance;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                GameObject go = r.gameObject;
                if (keep.Contains(go) || vis.IsHidden(go)) continue;

                Bounds b = r.bounds;
                bool overGrid = b.max.x > minCorner.x + edgeMargin && b.min.x < maxCorner.x - edgeMargin
                             && b.max.z > minCorner.z + edgeMargin && b.min.z < maxCorner.z - edgeMargin;
                if (!overGrid || b.min.y < HideMinHeight) continue; // 바닥 · 벽 · 그리드 바깥은 유지

                vis.Hide(go, false);
                HiddenObjects.Add(go);
            }
        }

        HiddenScenePath   = scene.path;
        AppliedHideHeight = HideMinHeight;
        SceneView.RepaintAll();
    }

    private static void AddWithDescendants(GameObject go, HashSet<GameObject> set)
    {
        set.Add(go);
        foreach (Transform child in go.transform) AddWithDescendants(child.gameObject, set);
    }

    // 이 창이 임시로 숨긴 오브젝트만 원래대로 표시
    private void RestoreHiddenObjects()
    {
        if (HiddenObjects.Count == 0 && HiddenScenePath == null) return;

        SceneVisibilityManager vis = SceneVisibilityManager.instance;
        for (int i = 0; i < HiddenObjects.Count; i++)
        {
            if (HiddenObjects[i] != null) vis.Show(HiddenObjects[i], false);
        }
        HiddenObjects.Clear();
        HiddenScenePath = null;
        SceneView.RepaintAll();
    }

    #endregion
}
