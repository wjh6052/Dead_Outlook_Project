using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 은신처 가구 메이커 — 원본 모델 · 종류를 골라 Prefab/Hideout/{종류}/PF_H_{종류}_{이름} 프리팹을 만들고 프리팹 모드로 열기
// 칸 · 스케일 · 상자 칸 수 · 처음 아이템은 프리팹 모드의 씬 뷰 · 루트 인스펙터에서 (Interactable_HideoutEditor)
public class Tools_HideoutFurnitureMaker : EditorWindow
{
    private const string PrefabRoot   = "Assets/Resources/Prefab/Hideout"; // 가구 프리팹 폴더 — 종류별 하위 폴더 Box · Furniture · Bedding · Wall (Mgr_Hideout/GetBoxPrefab이 아래 전부 읽음)
    private const string EnumFile     = "Assets/2.Scripts/Interactable/Interactable_Hideout/Interactable_Hideout.cs"; // EHideoutBoxType이 있는 파일
    public  const string ModelName    = "Model";    // 프리팹 안 모델 자식 이름
    public  const string ColliderName = "Collider"; // 프리팹 안 충돌체 자식 이름

    // 설정 — 창을 다시 열거나 컴파일해도 유지
    [SerializeField] private GameObject       SourceModel;         // 원본 모델 (씬 오브젝트 · 모델 에셋)
    [SerializeField] private EHideoutCategory Category;            // 종류 (카테고리)
    [SerializeField] private EHideoutBoxKind  BoxKind;             // 박스 종류 (일반 박스 · 냉장고)
    [SerializeField] private string           BoxTypeName = "";    // 제작할 물건 (EHideoutBoxType 이름)
    [SerializeField] private bool             KeepAspect  = true;  // 크기 수정 시 비율 유지

    private static readonly string[] CategoryLabels = { "박스", "가구", "침구류", "가벽" }; // EHideoutCategory 순서
    private static readonly string[] BoxKindLabels  = { "일반 박스", "냉장고" };    // EHideoutBoxKind 순서
    private static string[] ItemIds; // 아이템 ID 목록 (GameData/ItemData) — 처음 쓸 때 읽음
    private static Dictionary<string, Vector3Int> ItemSlotInfos; // 아이템별 (TileSizeX, TileSizeY, MaxStack) 캐시
    private string[] TypeLabels;     // 제작할 물건 표시 이름 "한국어 (영문)" — 창을 누르거나 물건이 늘면 다시 만듦
    private Vector2  ScrollPos;      // 창 스크롤 위치
    private string           LastOpenedPath; // 종류 변경 UI 초기화용 마지막 열린 프리팹 경로
    private EHideoutCategory TargetCategory; // 종류 변경 대상 카테고리
    private EHideoutBoxKind  TargetBoxKind;  // 종류 변경 대상 박스 종류


    [MenuItem("Tools/Dead Outlook/은신처/가구 메이커")]
    private static void Open() => GetWindow<Tools_HideoutFurnitureMaker>("은신처 가구 메이커");

    // 창을 누르면 표시 이름 다시 — 구글시트 업데이트 · 종류 추가 반영
    private void OnFocus() => TypeLabels = null;

    private void OnGUI()
    {
        ScrollPos = EditorGUILayout.BeginScrollView(ScrollPos);
        EditorGUILayout.HelpBox("종류 · 제작할 물건 · 원본 모델을 고르고 '만들고 열기'를 누르면 프리팹 모드로 열립니다.\n칸 · 스케일 · 상자 칸 수 · 처음 아이템은 프리팹 모드에서 Model을 직접 옮기고 루트 인스펙터에서 정합니다.", MessageType.Info);

        // 종류 (카테고리)
        EditorGUILayout.Space();
        Category = (EHideoutCategory)EditorGUILayout.Popup("종류", Mathf.Clamp((int)Category, 0, CategoryLabels.Length - 1), CategoryLabels);
        if (Category == EHideoutCategory.Box)
            BoxKind = (EHideoutBoxKind)EditorGUILayout.Popup("박스 종류", Mathf.Clamp((int)BoxKind, 0, BoxKindLabels.Length - 1), BoxKindLabels);

        // 제작할 물건 — 이 종류의 프리팹 + 아직 프리팹이 없는 물건
        string[] types = System.Enum.GetNames(typeof(EHideoutBoxType));
        if (TypeLabels == null || TypeLabels.Length != types.Length) TypeLabels = GetTypeLabels(types);
        List<string> names  = new List<string>();
        List<string> labels = new List<string>();
        for (int i = 0; i < types.Length; i++)
        {
            Interactable_Hideout prefab = FindPrefabPath(types[i]) is string found ? AssetDatabase.LoadAssetAtPath<Interactable_Hideout>(found) : null;
            if (prefab != null && prefab.Category != Category) continue; // 다른 종류
            if (prefab != null && Category == EHideoutCategory.Box)
            {
                bool isFridge = prefab is Interactable_Hideout_Box_Fridge;
                if (isFridge != (BoxKind == EHideoutBoxKind.Fridge)) continue; // 박스 안에서 일반 박스 · 냉장고 구분
            }
            names.Add(types[i]);
            labels.Add(prefab != null ? TypeLabels[i] : $"{TypeLabels[i]} (새로 만들기)");
        }
        if (names.Count == 0) { EditorGUILayout.HelpBox("이 종류의 제작할 물건이 없습니다. (새 물건은 EHideoutBoxType에 추가 — 레시피 시트 A열과 같은 이름)", MessageType.None); BoxTypeName = ""; }
        else
        {
            int index = Mathf.Max(0, names.IndexOf(BoxTypeName));
            BoxTypeName = names[EditorGUILayout.Popup("제작할 물건", index, labels.ToArray())];
        }
        bool exists = names.Count > 0 && File.Exists(GetPrefabPath());
        if (names.Count > 0) EditorGUILayout.LabelField("프리팹", $"{GetPrefabPath()}{(exists ? " (있음)" : "")}", EditorStyles.miniLabel);

        // 모델
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("모델", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        SourceModel = (GameObject)EditorGUILayout.ObjectField("원본 모델", SourceModel, typeof(GameObject), true);
        using (new EditorGUI.DisabledScope(!exists || SourceModel == null))
        {
            if (GUILayout.Button("적용", GUILayout.Width(56f))) ApplySourceModel();
        }
        EditorGUILayout.EndHorizontal();
        if (exists) EditorGUILayout.LabelField("이미 있는 종류 — 원본 모델을 넣고 '적용'을 누르면 프리팹의 Model이 바뀝니다", EditorStyles.miniLabel);

        // 만들고 열기
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(names.Count == 0 || (!exists && SourceModel == null)))
        {
            if (GUILayout.Button(exists ? "프리팹 열기" : "만들고 열기", GUILayout.Height(30f)))
            {
                if (!exists) CreatePrefab();
                OpenAndFocusPrefab(GetPrefabPath());
            }
        }

        DrawOpenedPrefabTools();
        EditorGUILayout.EndScrollView();
    }

    private void OnEnable()
    {
        PrefabStage.prefabStageOpened  += OnPrefabStageChanged;
        PrefabStage.prefabStageClosing += OnPrefabStageChanged;
    }

    private void OnDisable()
    {
        PrefabStage.prefabStageOpened  -= OnPrefabStageChanged;
        PrefabStage.prefabStageClosing -= OnPrefabStageChanged;
    }

    private void OnInspectorUpdate() => Repaint(); // 인스펙터 · 씬 뷰에서 바꾼 값도 열린 프리팹 칸에 바로 반영



    #region 열린 프리팹

    private void OnPrefabStageChanged(PrefabStage stage) => Repaint(); // 열린 프리팹 칸 다시 그림

    // 프리팹 모드로 연 은신처 가구 — 안내 · 메쉬로 칸 계산 · 모델 가운데 · 바닥 맞추기 · 충돌체 다시 맞추기 (Model 자식이 있어야 동작)
    private void DrawOpenedPrefabTools()
    {
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        Interactable_Hideout box = stage != null ? stage.prefabContentsRoot.GetComponent<Interactable_Hideout>() : null;
        if (box == null) return; // 은신처 가구를 열지 않음

        Transform model = box.transform.Find(ModelName);

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("열린 프리팹", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("프리팹", box.name, EditorStyles.miniLabel);

        // 모델 — 누르면 Model을 골라 씬 뷰에서 바로 이동 · 회전 · 스케일
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("모델", model != null ? model.gameObject : null, typeof(GameObject), true);
        using (new EditorGUI.DisabledScope(model == null))
        {
            if (GUILayout.Button("모델 선택", GUILayout.Width(80f)))
            {
                Selection.activeGameObject = model.gameObject;
                if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected(); // 씬 뷰를 모델로
            }
        }
        EditorGUILayout.EndHorizontal();
        if (model != null) DrawModelSize(box.gameObject, model);

        // 은신처 가구 값 — 루트 인스펙터의 "은신처 가구" 항목과 같음
        SerializedObject boxSo = new SerializedObject(box);
        boxSo.Update();
        EditorGUILayout.PropertyField(boxSo.FindProperty("<BoxType>k__BackingField"));
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(boxSo.FindProperty("<Category>k__BackingField")); // 종류 변경은 아래 전용 버튼으로

        // 종류 변경 — 파일 이동 · 이름 변경 · 루트 컴포넌트 교체
        bool changeRequested = DrawChangeCategory(stage, box);

        // 차지하는 칸 크기 (0.5m 단위 입력 → 내부 GridSize 정수 칸으로 저장)
        SerializedProperty gridSizeProp = boxSo.FindProperty("<GridSize>k__BackingField");
        Vector2Int cells = gridSizeProp.vector2IntValue;
        float cell = MapController_Hideout.CellSize;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Grid Size (m)", GUILayout.Width(EditorGUIUtility.labelWidth));
        float prevLabel = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 14f;
        float gx = EditorGUILayout.DelayedFloatField("X", cells.x * cell);
        float gz = EditorGUILayout.DelayedFloatField("Z", cells.y * cell);
        EditorGUIUtility.labelWidth = prevLabel;
        EditorGUILayout.EndHorizontal();
        Vector2Int nextCells = new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(gx / cell)), Mathf.Max(1, Mathf.RoundToInt(gz / cell)));
        if (nextCells != cells) gridSizeProp.vector2IntValue = nextCells;

        EditorGUILayout.PropertyField(boxSo.FindProperty("<IsEdge>k__BackingField"));
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(boxSo.FindProperty("<BoxId>k__BackingField")); // 설치할 때 발급 — 확인용

        // 보관 칸 · 처음 아이템 — 박스 · 냉장고(Interactable_Hideout_Box)만
        if (box is Interactable_Hideout_Box)
        {
            SerializedProperty inv = boxSo.FindProperty("<BoxInventory>k__BackingField");
            if (inv != null)
            {
                SerializedProperty width  = inv.FindPropertyRelative("GridWidth");
                SerializedProperty height = inv.FindPropertyRelative("GridHeight");
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("보관 칸", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                width.intValue  = Mathf.Max(1, EditorGUILayout.IntField("가로 칸", width.intValue));
                height.intValue = Mathf.Max(1, EditorGUILayout.IntField("세로 칸", height.intValue));
                EditorGUILayout.EndHorizontal();
            }
            Interactable_HideoutEditor.DrawSpawnItems(boxSo);
        }

        boxSo.ApplyModifiedProperties();
        if (changeRequested) ChangeCategory(stage, box, TargetCategory, TargetBoxKind);

        EditorGUILayout.HelpBox(model != null
            ? "씬 뷰에서 Model을 이동 · 회전 · 스케일로 맞추세요. 노란 선이 차지하는 칸입니다 (기준점 = 칸 가운데)."
            : "Model 자식이 없는 프리팹입니다 (가구 메이커로 만든 것만 아래 버튼 사용).", MessageType.Info);

        using (new EditorGUI.DisabledScope(model == null))
        {
            if (GUILayout.Button("메쉬로 칸 계산"))
            {
                SerializedObject so = new SerializedObject(box);
                so.FindProperty("<GridSize>k__BackingField").vector2IntValue = HideoutGridObjectEditor.CellsFromBounds(GetBounds(model.gameObject));
                so.ApplyModifiedProperties();
            }
            if (GUILayout.Button("모델 가운데 · 바닥 맞추기"))
            {
                Undo.RecordObject(model, "모델 가운데 · 바닥 맞추기");
                CenterModel(box.gameObject);
            }
            if (GUILayout.Button("충돌체 다시 맞추기")) FitCollider(box.gameObject);
        }

        // 완성 — 확인 → 저장 → 프리팹 모드 닫기
        EditorGUILayout.Space(10f);
        if (GUILayout.Button("완성", GUILayout.Height(30f))) Complete(stage, box);
    }

    private const float OverhangLimit = 0.3f; // 완성 확인 — 모델이 칸 밖으로 이만큼(m) 넘게 나가면 알림

    // 완성 — 문제 목록을 보여 주고 그래도 저장할지 물은 뒤 저장 · 프리팹 모드 닫기
    private void Complete(PrefabStage stage, Interactable_Hideout box)
    {
        List<string> problems = GetProblems(box);
        if (problems.Count > 0 && !EditorUtility.DisplayDialog("완성", "확인할 것:\n- " + string.Join("\n- ", problems) + "\n\n그래도 저장할까요?", "저장", "취소")) return;

        // 창을 그리는 도중 프리팹 모드를 닫으면 레이아웃 오류 — 다음 에디터 갱신 때 저장 · 닫기
        EditorApplication.delayCall += () =>
        {
            if (stage == null || stage.prefabContentsRoot == null) return; // 그 사이 닫힘
            PrefabUtility.SaveAsPrefabAsset(stage.prefabContentsRoot, stage.assetPath);
            stage.ClearDirtiness(); // 닫을 때 저장 여부를 다시 묻지 않게
            Debug.Log($"[Tools_HideoutFurnitureMaker] 완성 — {stage.assetPath}");
            StageUtility.GoToMainStage();
        };
        GUIUtility.ExitGUI(); // 이번 프레임 그리기 끝
    }

    // 완성 전 확인 — Model · Collider 자식, 모델이 칸 밖으로 나감, 상호작용 문구, 침구류의 SleepPoint
    private static List<string> GetProblems(Interactable_Hideout box)
    {
        List<string> problems = new List<string>();
        Transform root  = box.transform;
        Transform model = root.Find(ModelName);

        if (model == null) problems.Add("Model 자식이 없습니다");
        if (root.Find(ColliderName) == null) problems.Add("Collider 자식이 없습니다");

        if (model != null)
        {
            Bounds  bounds = GetBounds(model.gameObject);
            Vector3 min = root.InverseTransformPoint(bounds.min), max = root.InverseTransformPoint(bounds.max);
            Vector2 half = box.IsEdge ? new Vector2(Mathf.Max(1, box.GridSize.x) * 0.5f, 0.1f) : new Vector2(box.GridSize.x, box.GridSize.y) * 0.5f; // 칸 사이는 X 방향 GridSize.x칸 선
            half *= MapController_Hideout.CellSize;
            float over = Mathf.Max(Mathf.Max(-min.x, max.x) - half.x, Mathf.Max(-min.z, max.z) - half.y);
            if (over > OverhangLimit) problems.Add($"모델이 차지하는 칸 밖으로 {over:0.00}m 나갔습니다 (칸 · 모델 위치 확인)");
        }

        if (box.Category != EHideoutCategory.Furniture && box.Category != EHideoutCategory.Wall && string.IsNullOrEmpty(box.InteractText)) problems.Add("상호작용 문구(Interact Text)가 비었습니다");
        if (box is Interactable_Hideout_Bed && root.Find("SleepPoint") == null) problems.Add("침구류인데 SleepPoint 자식이 없습니다");
        return problems;
    }

    // 열린 프리팹 종류 변경 UI — 변경 버튼이 눌리면 true
    private bool DrawChangeCategory(PrefabStage stage, Interactable_Hideout box)
    {
        EHideoutBoxKind curKind = box is Interactable_Hideout_Box_Fridge ? EHideoutBoxKind.Fridge : EHideoutBoxKind.Normal;
        if (LastOpenedPath != stage.assetPath)
        {
            LastOpenedPath = stage.assetPath;
            TargetCategory = box.Category;
            TargetBoxKind  = curKind;
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("종류 변경", GUILayout.Width(EditorGUIUtility.labelWidth));
        TargetCategory = (EHideoutCategory)EditorGUILayout.Popup(Mathf.Clamp((int)TargetCategory, 0, CategoryLabels.Length - 1), CategoryLabels);
        if (TargetCategory == EHideoutCategory.Box)
            TargetBoxKind = (EHideoutBoxKind)EditorGUILayout.Popup(Mathf.Clamp((int)TargetBoxKind, 0, BoxKindLabels.Length - 1), BoxKindLabels);

        bool isSame = TargetCategory == box.Category && (TargetCategory != EHideoutCategory.Box || TargetBoxKind == curKind);
        bool clicked = false;
        using (new EditorGUI.DisabledScope(isSame))
            clicked = GUILayout.Button("변경", GUILayout.Width(48f));
        EditorGUILayout.EndHorizontal();
        return clicked;
    }

    // 열린 프리팹의 종류 변경 — 저장 · 닫기 → 이동/이름 변경(GUID 유지) → 루트 컴포넌트 교체 · 기존 설정 보존 → 다시 열기
    private void ChangeCategory(PrefabStage stage, Interactable_Hideout box, EHideoutCategory newCategory, EHideoutBoxKind newBoxKind)
    {
        string newLabel = newCategory == EHideoutCategory.Box
            ? $"{CategoryLabels[(int)newCategory]} ({BoxKindLabels[(int)newBoxKind]})"
            : CategoryLabels[(int)newCategory];

        string msg = $"{box.name}의 종류를 '{newLabel}'(으)로 변경할까요?\n파일 이동 · 이름 변경 · 루트 컴포넌트 교체가 함께 진행됩니다.";
        if (box is Interactable_Hideout_Box && newCategory != EHideoutCategory.Box)
            msg += "\n\n※ 보관 칸 크기와 처음 아이템(SpawnItems) 설정이 제거됩니다.";
        System.Type compType = box.GetType();
        if (compType != typeof(Interactable_Hideout_Box) && compType != typeof(Interactable_Hideout_Box_Fridge)
            && compType != typeof(Interactable_Hideout_Furniture) && compType != typeof(Interactable_Hideout_Bed))
            msg += $"\n\n※ 전용 컴포넌트({compType.Name})가 기본 컴포넌트로 교체됩니다.";

        if (!EditorUtility.DisplayDialog("종류 변경", msg, "변경", "취소")) return;

        EHideoutBoxType savedBoxType = box.BoxType;
        string oldPath = stage.assetPath;

        // 창을 그리는 도중 프리팹 모드를 닫고 에셋을 옮기면 레이아웃 오류 — 다음 에디터 갱신 때 실행
        EditorApplication.delayCall += () =>
        {
            if (stage != null && stage.prefabContentsRoot != null)
            {
                PrefabUtility.SaveAsPrefabAsset(stage.prefabContentsRoot, oldPath);
                stage.ClearDirtiness();
                StageUtility.GoToMainStage();
            }

            string typeName = savedBoxType.ToString();
            string newDir   = $"{PrefabRoot}/{newCategory}";
            if (!AssetDatabase.IsValidFolder(newDir)) AssetDatabase.CreateFolder(PrefabRoot, newCategory.ToString());
            string newPath = $"{newDir}/PF_H_{newCategory}_{typeName}.prefab";

            if (oldPath != newPath)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(newPath) != null)
                {
                    EditorUtility.DisplayDialog("종류 변경 실패", $"이미 같은 경로에 프리팹이 있습니다.\n{newPath}", "확인");
                    return;
                }
                string moveErr = AssetDatabase.MoveAsset(oldPath, newPath);
                if (!string.IsNullOrEmpty(moveErr))
                {
                    Debug.LogError($"[Tools_HideoutFurnitureMaker] 종류 변경 이동 실패 — {moveErr}");
                    return;
                }
            }

            GameObject root = PrefabUtility.LoadPrefabContents(newPath);
            try
            {
                Interactable_Hideout oldComp = root.GetComponent<Interactable_Hideout>();
                EHideoutBoxType boxType      = oldComp != null ? oldComp.BoxType          : savedBoxType;
                Vector2Int      gridSize     = oldComp != null ? oldComp.GridSize         : Vector2Int.one;
                string          interactText = oldComp != null ? oldComp.InteractText     : GetRecipeName(typeName);
                Vector3         uiOffset     = oldComp != null ? oldComp.InteractUIOffset : Vector3.zero;

                // 보관함 ↔ 냉장고 전환 시 보관 칸 크기 · 처음 아이템 보존
                bool hasBoxData = false;
                int  invW = 0, invH = 0;
                List<(string id, int count)> savedSpawnItems = new List<(string, int)>();
                if (oldComp is Interactable_Hideout_Box && newCategory == EHideoutCategory.Box)
                {
                    SerializedObject oldSo = new SerializedObject(oldComp);
                    SerializedProperty inv = oldSo.FindProperty("<BoxInventory>k__BackingField");
                    if (inv != null)
                    {
                        hasBoxData = true;
                        invW = inv.FindPropertyRelative("GridWidth").intValue;
                        invH = inv.FindPropertyRelative("GridHeight").intValue;
                    }
                    SerializedProperty spawnProp = oldSo.FindProperty("SpawnItems");
                    if (spawnProp != null)
                    {
                        for (int i = 0; i < spawnProp.arraySize; i++)
                        {
                            SerializedProperty e = spawnProp.GetArrayElementAtIndex(i);
                            savedSpawnItems.Add((e.FindPropertyRelative("ID").stringValue, e.FindPropertyRelative("Count").intValue));
                        }
                    }
                }

                if (oldComp != null) DestroyImmediate(oldComp, true);
                Interactable_Hideout newComp = AddRootComponent(root, newCategory, newBoxKind);

                // 침구류 전용 SleepPoint 생성 · 제거
                Transform sleepPoint = root.transform.Find("SleepPoint");
                if (newCategory == EHideoutCategory.Bedding)
                {
                    if (sleepPoint == null)
                    {
                        Transform model = root.transform.Find(ModelName);
                        Bounds bounds = GetBounds(model != null ? model.gameObject : root);
                        GameObject sp = new GameObject("SleepPoint");
                        sp.transform.SetParent(root.transform, false);
                        sp.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                        sp.AddComponent<SleepPointGizmo>();
                        sleepPoint = sp.transform;
                    }
                }
                else if (sleepPoint != null) DestroyImmediate(sleepPoint.gameObject);

                SerializedObject newSo = new SerializedObject(newComp);
                newSo.FindProperty("<BoxType>k__BackingField").enumValueIndex   = (int)boxType;
                newSo.FindProperty("<Category>k__BackingField").enumValueIndex  = (int)newCategory;
                newSo.FindProperty("<GridSize>k__BackingField").vector2IntValue = gridSize;
                newSo.FindProperty("<IsEdge>k__BackingField").boolValue         = newCategory == EHideoutCategory.Wall;
                newSo.FindProperty("InteractText").stringValue                  = interactText;
                newSo.FindProperty("InteractUIOffset").vector3Value             = uiOffset;

                if (newCategory == EHideoutCategory.Bedding && sleepPoint != null)
                {
                    SerializedProperty spProp = newSo.FindProperty("<SleepPoint>k__BackingField");
                    if (spProp != null) spProp.objectReferenceValue = sleepPoint;
                }
                if (hasBoxData)
                {
                    SerializedProperty inv = newSo.FindProperty("<BoxInventory>k__BackingField");
                    if (inv != null)
                    {
                        inv.FindPropertyRelative("GridWidth").intValue  = Mathf.Max(1, invW);
                        inv.FindPropertyRelative("GridHeight").intValue = Mathf.Max(1, invH);
                    }
                    SerializedProperty spawnProp = newSo.FindProperty("SpawnItems");
                    if (spawnProp != null)
                    {
                        spawnProp.arraySize = savedSpawnItems.Count;
                        for (int i = 0; i < savedSpawnItems.Count; i++)
                        {
                            SerializedProperty e = spawnProp.GetArrayElementAtIndex(i);
                            e.FindPropertyRelative("ID").stringValue  = savedSpawnItems[i].id;
                            e.FindPropertyRelative("Count").intValue  = savedSpawnItems[i].count;
                        }
                    }
                }
                newSo.ApplyModifiedPropertiesWithoutUndo();

                root.name = Path.GetFileNameWithoutExtension(newPath);
                PrefabUtility.SaveAsPrefabAsset(root, newPath);
                Debug.Log($"[Tools_HideoutFurnitureMaker] 종류 변경 — {oldPath} → {newPath}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            AssetDatabase.SaveAssets();
            Category       = newCategory;
            BoxKind        = newBoxKind;
            BoxTypeName    = typeName;
            LastOpenedPath = null;
            OpenAndFocusPrefab(newPath);
            Repaint();
        };
        GUIUtility.ExitGUI();
    }

    // 프리팹 열기 + Model 자식 자동 선택 + 씬 뷰 카메라를 기즈모 정면(+Z)에서 모델 중심으로 정렬
    private static void OpenAndFocusPrefab(string path)
    {
        PrefabStageUtility.OpenPrefab(path);
        EditorApplication.delayCall += () =>
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.assetPath != path || stage.prefabContentsRoot == null) return;

            GameObject root  = stage.prefabContentsRoot;
            Transform  model = root.transform.Find(ModelName);
            GameObject focus = model != null ? model.gameObject : root;
            Selection.activeGameObject = focus;

            SceneView view = SceneView.lastActiveSceneView;
            if (view == null && SceneView.sceneViews.Count > 0) view = SceneView.sceneViews[0] as SceneView;
            if (view != null)
            {
                Bounds bounds = GetBounds(focus);
                float  size   = Mathf.Max(bounds.size.magnitude * 1.1f, 1.5f);
                view.LookAt(bounds.center, Quaternion.Euler(20f, 180f, 0f), size, view.orthographic, true);
                view.Repaint();
            }
        };
    }

    // 열린 프리팹 Model 크기 (가로 X · 세로 Z · 높이 Y, cm) — 숫자 입력으로 스케일 조절
    private void DrawModelSize(GameObject root, Transform model)
    {
        Vector3 size = GetBounds(model.gameObject).size;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("크기 (cm)", GUILayout.Width(64f));
        KeepAspect = EditorGUILayout.ToggleLeft("비율 유지", KeepAspect, GUILayout.Width(76f));
        EditorGUILayout.EndHorizontal();

        float dispX = Mathf.Round(size.x * 1000f) / 10f;
        float dispY = Mathf.Round(size.y * 1000f) / 10f;
        float dispZ = Mathf.Round(size.z * 1000f) / 10f;

        float prevLabelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 46f;
        EditorGUILayout.BeginHorizontal();
        float newX = EditorGUILayout.DelayedFloatField("가로(X)", dispX);
        float newZ = EditorGUILayout.DelayedFloatField("세로(Z)", dispZ);
        float newY = EditorGUILayout.DelayedFloatField("높이(Y)", dispY);
        EditorGUILayout.EndHorizontal();
        EditorGUIUtility.labelWidth = prevLabelWidth;

        int changedAxis = -1;
        float targetCm = 0f;
        if (!Mathf.Approximately(newX, dispX))      { changedAxis = 0; targetCm = newX; }
        else if (!Mathf.Approximately(newY, dispY)) { changedAxis = 1; targetCm = newY; }
        else if (!Mathf.Approximately(newZ, dispZ)) { changedAxis = 2; targetCm = newZ; }

        if (changedAxis >= 0) ApplyModelSize(root, model, size, changedAxis, Mathf.Max(1f, targetCm) / 100f);
    }

    // 입력한 월드 크기(m)에 맞춰 Model 스케일 조절 — 비율 유지면 균등, 아니면 해당 축만
    private void ApplyModelSize(GameObject root, Transform model, Vector3 curSize, int worldAxis, float targetVal)
    {
        float curVal = curSize[worldAxis];
        if (curVal <= 0.0001f) return;
        float ratio = targetVal / curVal;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("모델 크기 변경");
        Undo.RecordObject(model, "모델 크기 변경");

        if (KeepAspect) model.localScale *= ratio;
        else
        {
            Vector3 localScale = model.localScale;
            Vector3 worldDir = worldAxis == 0 ? Vector3.right : (worldAxis == 1 ? Vector3.up : Vector3.forward);
            float dotX = Mathf.Abs(Vector3.Dot(model.right,   worldDir));
            float dotY = Mathf.Abs(Vector3.Dot(model.up,      worldDir));
            float dotZ = Mathf.Abs(Vector3.Dot(model.forward, worldDir));
            if (dotX >= dotY && dotX >= dotZ)      localScale.x *= ratio;
            else if (dotY >= dotX && dotY >= dotZ) localScale.y *= ratio;
            else                                   localScale.z *= ratio;
            model.localScale = localScale;
        }

        CenterModel(root);
        FitCollider(root);
        Undo.CollapseUndoOperations(group);
    }

    // 원본 모델을 선택한 프리팹에 적용 — 열려 있으면 열린 프리팹에, 닫혀 있으면 에셋에 바로 저장
    private void ApplySourceModel()
    {
        if (SourceModel == null) return;

        string path = GetPrefabPath();
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == path)
        {
            ReplaceModel(stage.prefabContentsRoot);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform oldModel = root.transform.Find(ModelName);
            if (oldModel != null) DestroyImmediate(oldModel.gameObject);
            CreateModelChild(root.transform);
            CenterModel(root);
            FitCollider(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"[Tools_HideoutFurnitureMaker] 모델 적용 — {path}");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // 열린 프리팹의 Model 자식을 원본 모델로 교체 — 기존 루트 설정 유지, Undo 한 번에 되돌림
    private void ReplaceModel(GameObject root)
    {
        if (SourceModel == null) return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("원본 모델로 교체");

        Transform oldModel = root.transform.Find(ModelName);
        if (oldModel != null) Undo.DestroyObjectImmediate(oldModel.gameObject);

        GameObject newModel = CreateModelChild(root.transform);
        Undo.RegisterCreatedObjectUndo(newModel, "원본 모델로 교체");
        CenterModel(root);
        FitCollider(root);
        Undo.CollapseUndoOperations(group);

        Selection.activeGameObject = newModel;
    }

    #endregion


    #region 만들기

    // 지금 고른 물건의 프리팹 경로 — 있으면 그 위치, 없으면 새로 만들 위치 (종류 폴더)
    private string GetPrefabPath() => FindPrefabPath(BoxTypeName) ?? $"{PrefabRoot}/{Category}/PF_H_{Category}_{BoxTypeName}.prefab";

    // Prefab/Hideout 아래 어느 폴더든 PF_H_{종류}_{이름} 찾기 — 없으면 null
    private static string FindPrefabPath(string typeName)
    {
        string[] categories = System.Enum.GetNames(typeof(EHideoutCategory));
        foreach (string guid in AssetDatabase.FindAssets($"{typeName} t:Prefab", new[] { PrefabRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string fileName = Path.GetFileNameWithoutExtension(path);
            foreach (string cat in categories)
                if (fileName == $"PF_H_{cat}_{typeName}") return path;
        }
        return null;
    }

    // 새 프리팹 — 루트(종류별 컴포넌트, AddRootComponent) + Model(원본 복사, 칸 가운데 · 바닥 y 0) + Collider, 칸 수는 메쉬로 계산
    private void CreatePrefab()
    {
        GameObject root = new GameObject($"PF_H_{Category}_{BoxTypeName}");
        try
        {
            Interactable_Hideout box = AddRootComponent(root, Category, BoxKind);

            GameObject model = CreateModelChild(root.transform);
            CenterModel(root);
            FitCollider(root);

            // 침구류 — 누울 위치(SleepPoint)를 모델 위 가운데에 (프리팹 모드에서 옮겨 맞춤)
            if (Category == EHideoutCategory.Bedding)
            {
                Bounds bounds = GetBounds(model);
                GameObject sleepPoint = new GameObject("SleepPoint");
                sleepPoint.transform.SetParent(root.transform, false);
                sleepPoint.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                sleepPoint.AddComponent<SleepPointGizmo>();
            }

            SerializedObject so = new SerializedObject(box);
            so.FindProperty("<BoxType>k__BackingField").enumValueIndex   = System.Array.IndexOf(System.Enum.GetNames(typeof(EHideoutBoxType)), BoxTypeName);
            so.FindProperty("<Category>k__BackingField").enumValueIndex  = (int)Category;
            so.FindProperty("<GridSize>k__BackingField").vector2IntValue = HideoutGridObjectEditor.CellsFromBounds(GetBounds(model));
            so.FindProperty("<IsEdge>k__BackingField").boolValue         = Category == EHideoutCategory.Wall;
            so.FindProperty("InteractText").stringValue = GetRecipeName(BoxTypeName);
            so.ApplyModifiedPropertiesWithoutUndo();

            string path = GetPrefabPath(); // 새로 만들 위치 — 종류 폴더
            if (!Directory.Exists(Path.GetDirectoryName(path))) Directory.CreateDirectory(Path.GetDirectoryName(path));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"[Tools_HideoutFurnitureMaker] 만듦 — {GetPrefabPath()}");
        }
        finally { DestroyImmediate(root); }
    }

    // 원본 모델 복사 → 스크립트 · 충돌체 제거 후 Model 자식으로
    private GameObject CreateModelChild(Transform root)
    {
        GameObject model = Instantiate(SourceModel);
        model.name = ModelName;
        foreach (MonoBehaviour script in model.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(script); // 원본의 스크립트 · 충돌체는 빼고 메쉬만
        foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
        foreach (Rigidbody rb in model.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        model.transform.SetParent(root, false);
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * SourceModel.transform.rotation; // 기본 방향을 기즈모 정면(+Z)에 맞춤
        model.transform.localScale    = SourceModel.transform.lossyScale;
        return model;
    }

    // 종류별 루트 컴포넌트 — 박스(일반 = _Box, 냉장고 = _Box_Fridge), 가구 · 가벽 = _Furniture (보관 칸 없음), 침구류 = _Bed
    private static Interactable_Hideout AddRootComponent(GameObject root, EHideoutCategory category, EHideoutBoxKind boxKind)
    {
        switch (category)
        {
            case EHideoutCategory.Bedding:   return root.AddComponent<Interactable_Hideout_Bed>();
            case EHideoutCategory.Furniture:
            case EHideoutCategory.Wall:      return root.AddComponent<Interactable_Hideout_Furniture>();
            default:                         return boxKind == EHideoutBoxKind.Fridge ? root.AddComponent<Interactable_Hideout_Box_Fridge>() : root.AddComponent<Interactable_Hideout_Box>();
        }
    }

    #endregion


    #region 프리팹 모드에서 쓰는 함수 (Interactable_HideoutEditor)

    // 렌더러 전체 범위 (월드)
    public static Bounds GetBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    // Model 자식을 칸 가운데(루트 기준점) · 바닥 y 0에 맞춤 — 없으면 false
    public static bool CenterModel(GameObject root)
    {
        Transform model = root.transform.Find(ModelName);
        if (model == null) return false;

        Bounds bounds = GetBounds(model.gameObject);
        Vector3 offset = root.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        model.position += offset;
        return true;
    }

    // Collider 자식(없으면 만듦)의 BoxCollider를 Model 크기에 맞춤 — Model이 없으면 false
    public static bool FitCollider(GameObject root)
    {
        Transform model = root.transform.Find(ModelName);
        if (model == null) return false;

        Transform colTransform = root.transform.Find(ColliderName);
        if (colTransform == null)
        {
            colTransform = new GameObject(ColliderName).transform;
            Undo.RegisterCreatedObjectUndo(colTransform.gameObject, "충돌체 만들기");
            colTransform.SetParent(root.transform, false);
        }
        BoxCollider col = colTransform.GetComponent<BoxCollider>();
        if (col == null) col = Undo.AddComponent<BoxCollider>(colTransform.gameObject);

        Undo.RecordObject(colTransform, "충돌체 다시 맞추기");
        Undo.RecordObject(col, "충돌체 다시 맞추기");
        colTransform.localPosition = Vector3.zero;
        colTransform.localRotation = Quaternion.identity;
        colTransform.localScale    = Vector3.one;
        Bounds bounds = GetBounds(model.gameObject);
        col.center = root.transform.InverseTransformPoint(bounds.center);
        col.size   = bounds.size;
        return true;
    }

    // 아이템 ID 목록 · 슬롯 크기 캐시 — GameData/ItemData/*.json (처음 한 번 읽음, reload면 다시)
    public static string[] GetItemIds(bool reload = false)
    {
        if (ItemIds != null && ItemSlotInfos != null && !reload) return ItemIds;

        List<string> ids = new List<string>();
        ItemSlotInfos = new Dictionary<string, Vector3Int>();
        string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "ItemData");
        if (Directory.Exists(dir))
        {
            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                foreach (Match block in Regex.Matches(File.ReadAllText(file), @"\{[^{}]*\}"))
                {
                    Match idMatch = Regex.Match(block.Value, "\"ID\"\\s*:\\s*\"([^\"]+)\"");
                    if (!idMatch.Success) continue;

                    string id = idMatch.Groups[1].Value;
                    int sx = ParseJsonInt(block.Value, "TileSizeX", 1);
                    int sy = ParseJsonInt(block.Value, "TileSizeY", 1);
                    int ms = ParseJsonInt(block.Value, "MaxStack",  1);
                    ids.Add(id);
                    ItemSlotInfos[id] = new Vector3Int(Mathf.Max(1, sx), Mathf.Max(1, sy), Mathf.Max(1, ms));
                }
            }
        }
        ids.Sort();
        ItemIds = ids.ToArray();
        return ItemIds;
    }

    // 아이템 ID의 칸 크기 · 최대 스택 조회 — 목록에 없으면 1×1 · 1 반환 후 false
    public static bool TryGetItemSlotInfo(string id, out int sizeX, out int sizeY, out int maxStack)
    {
        if (ItemSlotInfos == null) GetItemIds();
        if (!string.IsNullOrEmpty(id) && ItemSlotInfos.TryGetValue(id, out Vector3Int info))
        {
            sizeX = info.x; sizeY = info.y; maxStack = info.z;
            return true;
        }
        sizeX = 1; sizeY = 1; maxStack = 1;
        return false;
    }

    private static int ParseJsonInt(string json, string key, int fallback)
    {
        Match m = Regex.Match(json, $"\"{key}\"\\s*:\\s*(\\d+)");
        return m.Success && int.TryParse(m.Groups[1].Value, out int val) ? val : fallback;
    }

    #endregion


    #region 데이터

    // 레시피 시트의 이름 (A열 = 종류 이름) — 없으면 빈 문자열
    private static string GetRecipeName(string typeName)
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "RecipeData", "HideoutFurniture_RecipeData.json");
        if (!File.Exists(path)) return "";
        RecipeDataList data = JsonUtility.FromJson<RecipeDataList>(File.ReadAllText(path));
        FRecipe recipe = data.Recipes.Find(r => r.Result == typeName);
        return recipe != null ? recipe.Name : "";
    }

    // 종류 표시 이름(한국어) — 레시피 시트 이름 → EHideoutBoxType 주석 → 영문 그대로 (은신처 배치 창 공용)
    public static string[] GetDisplayNames(string[] types)
    {
        Dictionary<string, string> comments = GetEnumComments();
        string[] names = new string[types.Length];
        for (int i = 0; i < types.Length; i++)
        {
            string korean = GetRecipeName(types[i]);
            if (string.IsNullOrEmpty(korean)) comments.TryGetValue(types[i], out korean);
            names[i] = string.IsNullOrEmpty(korean) ? types[i] : korean;
        }
        return names;
    }

    // 종류 표시 이름 "한국어 (영문)" — 레시피 시트 이름 → EHideoutBoxType 주석 → 영문 그대로
    private static string[] GetTypeLabels(string[] types)
    {
        string[] names = GetDisplayNames(types);
        string[] labels = new string[types.Length];
        for (int i = 0; i < types.Length; i++)
            labels[i] = names[i] == types[i] ? types[i] : $"{names[i]} ({types[i]})";
        return labels;
    }

    // EHideoutBoxType 줄 주석 — "이름, // 주석"에서 주석의 괄호 앞 부분 (예: "침대 (잠자리, 칸 없음)" → "침대")
    private static Dictionary<string, string> GetEnumComments()
    {
        Dictionary<string, string> comments = new Dictionary<string, string>();
        if (!File.Exists(EnumFile)) return comments;

        Match block = Regex.Match(File.ReadAllText(EnumFile), @"public enum EHideoutBoxType\s*\{([^}]*)\}");
        if (!block.Success) return comments;
        foreach (Match m in Regex.Matches(block.Groups[1].Value, @"(\w+)\s*,\s*//\s*([^\r\n(]+)"))
            comments[m.Groups[1].Value] = m.Groups[2].Value.Trim();
        return comments;
    }

    #endregion
}
