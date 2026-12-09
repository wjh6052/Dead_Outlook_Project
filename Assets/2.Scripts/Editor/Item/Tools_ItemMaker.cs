using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

// 아이템 아이콘 베이킹 툴
// Tools > Dead Outlook > 아이템 > 아이템 메이커 에서 열기
// 시트 JSON에서 타입 · ID 선택 → 프리팹을 드래그하면 미리보기 → Bake 버튼으로 프리팹 크기 적용 · PNG 저장
public class Tools_ItemMaker : EditorWindow
{
    // 설정
    private GameObject _prefab;
    private GameObject _wornModel; // 입는 용 모델 — 상의 · 하의 · 겉옷만 (바닥 모델 옆의 {이름}_Worn을 자동으로 채움)
    private int       _resolutionX = 256;
    private int        _resolutionY = 256;
    private Vector3    _rotation   = new Vector3(0f, 0f, 0f); // X = 피치, Y = 요, Z = 롤(화면 기울기)
    private float      _distance   = 2f;
    private Vector2    _panOffset;                    // 화면 이동 (X = 오른쪽, Y = 위) — 거리에 대한 비율이라 확대해도 구도 유지
    private float      _fov        = 30f;
    private Vector2    _lightAngle = DefaultLightAngle; // 카메라 기준 빛 방향 (X = 높이, Y = 좌우)
    private string     _fileName   = "";
    private EItemType  _itemType   = EItemType.General; // 아이콘을 저장할 타입 폴더
    private float      _targetSize;   // 목표 크기 — 가장 긴 변 (cm)
    private float      _measuredSize; // 마지막으로 잰 가장 긴 변 (cm)
    private EContainerType _containerType = EContainerType.Bag; // 새 컨테이너 프리팹 종류
    private EArmorType _armorType = EArmorType.Hat; // 아이템 ID에 표시할 옷 종류
    private bool       _autoResolution = true; // 해상도를 칸 비율로 자동 계산

    private List<ItemDataDTO_Container> _items = new List<ItemDataDTO_Container>(); // 선택한 타입의 시트 아이템
    private string[]   _itemLabels = { "직접 입력" }; // 아이템 ID 드롭다운 글자
    private int        _itemIndex;                    // 드롭다운 선택 (0 = 직접 입력)

    private static readonly Vector2 DefaultLightAngle = new Vector2(40f, 40f); // 기본 빛 방향

    private const string ItemPrefabPath = "Assets/Resources/Prefab/Item/"; // 타입 자동 선택 기준 폴더
    private const float  SizeTolerance  = 0.06f;                           // 이 차이(cm)보다 작으면 같은 크기로 봄
    private const int    TileResolution   = 128;  // 칸 1개당 자동 해상도 · 수동 선택 단위
    private const int    PopupResolution  = 1024; // 해상도 드롭다운 기본 최대값
    private const float  ScrollZoomRate   = 0.01f; // 휠 거리 변화 비율 (한 칸 = 현재 거리의 약 3%)
    private const string ObjPath         = "Assets/1.Assets/Obj/Item"; // 아이템 원본 모델 폴더
    private const string MeshPrefabRoot  = "Assets/4.Prefab/Item"; // 종류별 아이템 원본 프리팹 폴더
    private const string GamePrefabPath  = "Assets/Resources/Prefab/"; // 게임에서 쓰는 프리팹 폴더 (메쉬 원본으로 보지 않음)

    private string SaveFolder => GetIconFolder(); // 아이콘 저장 폴더 — 아이템 프리팹과 같은 폴더
    private bool   IsModel    => _prefab != null && (PrefabUtility.GetPrefabAssetType(_prefab) == PrefabAssetType.Model || IsMeshPrefab); // 원본 모델(FBX · GLB · glTF)이거나 메쉬 프리팹인지
    private bool   IsMeshPrefab => _prefab != null && SelectedItem != null
                                   && PrefabUtility.GetPrefabAssetType(_prefab) is PrefabAssetType.Regular or PrefabAssetType.Variant
                                   && !AssetDatabase.GetAssetPath(_prefab).StartsWith(GamePrefabPath); // 시트 ID에 쓸 메쉬 프리팹인지 (머티리얼이 프리팹에 연결된 경우)
    private ItemDataDTO_Container SelectedItem => _itemIndex > 0 && _itemIndex <= _items.Count ? _items[_itemIndex - 1] : null; // 선택한 시트 아이템 (직접 입력이면 null)
    private bool   IsReplacePrefab => IsModel && SelectedItem != null && File.Exists(GetSelectedPrefabPath()); // 시트 ID의 기존 프리팹 메쉬를 교체하는지

    private PreviewRenderUtility _preview;
    private Vector2              _scrollPos; // 스크롤 뷰 위치


    [MenuItem("Tools/Dead Outlook/아이템/아이템 메이커")]
    static void Open()
    {
        Tools_ItemMaker window = GetWindow<Tools_ItemMaker>("아이템 메이커");
        window.ResizeToFit();
    }

    // 해상도에 맞춰 창 크기 조정
    private void ResizeToFit()
    {
        float w = Mathf.Max(_resolutionX + 40f, 300f);
        float h = _resolutionY + 560f; // UI 요소 공간 (설정 + 버튼 등)
        minSize = new Vector2(w, 200f);
        maxSize = new Vector2(4096f, 4096f);
        Rect rect = position;
        rect.width  = w;
        rect.height = h;
        position = rect;
    }

    private void OnEnable()
    {
        _preview = new PreviewRenderUtility();
        _preview.camera.clearFlags    = CameraClearFlags.SolidColor;
        _preview.camera.nearClipPlane = 0.01f;
        _preview.camera.farClipPlane  = 100f;

        LoadItemList();
    }

    private void OnDisable()
    {
        _preview?.Cleanup();
        _preview = null;
    }

    // 창을 클릭하면 시트 JSON 다시 읽기 — 구글시트 업데이트 반영
    private void OnFocus()
    {
        LoadItemList();
        if (SelectedItem != null) SyncSelectedItem();
        Repaint();
    }

    private void OnGUI()
    {
        // 스크롤 뷰로 감싸서 창이 작아도 Bake 버튼에 접근 가능
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        // 제목 · 설명서 버튼
        GUILayout.BeginHorizontal();
        GUILayout.Label("아이템 메이커", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("?", GUILayout.Width(24))) Tools_ItemMakerHelp.Open();
        GUILayout.EndHorizontal();
        EditorGUILayout.Space(4);

        // 시트 아이템 선택
        DrawItemSelect();

        EditorGUILayout.Space(8);

        // 프리팹 필드 — 프리팹(보기 전용) · 원본 메쉬 · 입는 용 모델
        GUILayout.Label("프리팹 · 모델", EditorStyles.boldLabel);
        GameObject floorPrefab = !IsModel ? _prefab : SelectedItem != null ? AssetDatabase.LoadAssetAtPath<GameObject>(GetSelectedPrefabPath()) : null; // 모델을 넣었으면 고른 ID의 기존 프리팹
        if (floorPrefab != null)
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("프리팹", floorPrefab, typeof(GameObject), false);
        else EditorGUILayout.LabelField("프리팹", SelectedItem != null ? "Bake하면 생성" : "-");

        GameObject sourceModel = IsModel ? _prefab : GetFloorSourceModel(_prefab); // 프리팹이 쓰는 원본 모델
        EditorGUI.BeginChangeCheck();
        GameObject newSource = (GameObject)EditorGUILayout.ObjectField("원본 메쉬", sourceModel, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck())
        {
            _prefab = newSource; // 새 모델이면 만들기 · 교체 흐름, 게임 프리팹을 넣으면 그 프리팹
            if (_prefab != null)
            {
                ApplyPrefabInfo();
                AutoFitDistance();
                _panOffset = Vector2.zero; // 다른 아이템은 가운데부터
            }
            _wornModel = FindWornModel(); // 바뀐 바닥 모델 옆의 _Worn 자동 채움
        }

        // 입는 용 모델 — 상의 · 하의 · 겉옷은 바꿀 수 있음, 모자 · 신발 · 시계는 원본 메쉬와 같음
        if (IsSeparateWornType())
            _wornModel = (GameObject)EditorGUILayout.ObjectField("입는 용 모델 (_Worn)", _wornModel, typeof(GameObject), false);
        else if (_itemType == EItemType.Armor)
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("입는 용 모델", sourceModel, typeof(GameObject), false);

        EditorGUILayout.Space(8);

        // 크기 설정
        DrawSizeSettings();

        EditorGUILayout.Space(8);

        // 아이콘 — 카메라 설정 · 미리보기 · 저장
        GUILayout.Label("아이콘", EditorStyles.boldLabel);
        DrawResolution();
        _fov        = EditorGUILayout.Slider("FOV", _fov, 5f, 90f);
        _distance   = EditorGUILayout.Slider("거리", _distance, 0.01f, 20f);
        _rotation   = EditorGUILayout.Vector3Field("각도 (미리보기 드래그로 조정)", _rotation);
        _panOffset  = EditorGUILayout.Vector2Field("위치 (미리보기 오른쪽 · 가운데 버튼 드래그)", _panOffset);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("거리 자동 맞춤", GUILayout.Height(22)))
            AutoFitDistance();
        if (GUILayout.Button("위치 초기화", GUILayout.Height(22)))
        {
            _panOffset = Vector2.zero;
            GUI.FocusControl(null); // 입력 중인 칸도 갱신
        }
        GUILayout.EndHorizontal();

        // 빛 방향 — 카메라 기준
        _lightAngle.x = EditorGUILayout.Slider("빛 높이", _lightAngle.x, -90f, 90f);
        _lightAngle.y = EditorGUILayout.Slider("빛 좌우", _lightAngle.y, -180f, 180f);
        if (GUILayout.Button("빛 초기화", GUILayout.Height(22)))
        {
            _lightAngle = DefaultLightAngle;
            GUI.FocusControl(null); // 입력 중인 슬라이더 값도 갱신
        }

        EditorGUILayout.Space(8);

        // 미리보기 — 해상도 비율에 맞춰 표시
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        Rect previewRect = GUILayoutUtility.GetRect(_resolutionX, _resolutionY, GUILayout.Width(_resolutionX), GUILayout.Height(_resolutionY));
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        if (_prefab != null)
            DrawPreview(previewRect);
        else
            EditorGUI.HelpBox(previewRect, "메쉬나 프리팹을 드래그하세요.", MessageType.Info);

        using (new EditorGUI.DisabledScope(SelectedItem != null)) // 시트 아이템은 IconKey 이름 고정
            _fileName = EditorGUILayout.TextField("파일 이름", _fileName);
        EditorGUILayout.LabelField("경로", $"{SaveFolder}/{_fileName}.png");

        // 저장된 아이콘 — 있으면 작은 그림으로 표시 (지금 미리보기와 비교)
        Texture2D savedIcon = string.IsNullOrEmpty(_fileName) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{SaveFolder}/{_fileName}.png");
        GUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("아이콘", savedIcon != null ? "있음" : "없음");
        if (savedIcon != null) GUILayout.Label(savedIcon, GUILayout.Width(64), GUILayout.Height(64));
        GUILayout.EndHorizontal();

        using (new EditorGUI.DisabledScope(_prefab == null || string.IsNullOrEmpty(_fileName)))
            if (GUILayout.Button("아이콘 만들기", GUILayout.Height(26))) EditorApplication.delayCall += () => SaveIcon();

        EditorGUILayout.Space(8);

        // 몸에 맞추기 — 옷만 (Bake 전)
        DrawWornFit();

        EditorGUILayout.Space(8);

        // Bake — 프리팹 만들기 · 교체, 원본 이동, 크기 적용
        GUILayout.Label("Bake", EditorStyles.boldLabel);
        DrawPrefabCreate();

        EditorGUILayout.Space(4);

        // Bake 버튼
        GUI.enabled = _prefab != null && !string.IsNullOrEmpty(_fileName);
        string bakeLabel = IsReplacePrefab ? "프리팹 교체 + Bake" : IsModel ? "프리팹 만들기 + Bake" : "Bake";
        if (GUILayout.Button(bakeLabel, GUILayout.Height(40)))
        {
            // 임포트 · 창 표시가 있어 화면 그리기가 끝난 뒤 실행
            EditorApplication.delayCall -= Bake;
            EditorApplication.delayCall += Bake;
        }
        GUI.enabled = true;

        EditorGUILayout.Space(4);
        EditorGUILayout.EndScrollView();
    }


    // 프리팹(루트) 기준 파일 이름 · 타입 자동 설정 — PF_ 제거, Prefab/Item/{타입} 폴더면 그 타입 선택
    private void ApplyPrefabInfo()
    {
        _measuredSize = 0f; // 다음 화면 갱신 때 새 프리팹 크기로 다시 잼
        if (IsModel && SelectedItem != null) return; // 선택한 ID로 만들 원본 모델 — 시트 값 유지

        string name = _prefab.name.StartsWith("PF_") ? _prefab.name.Substring(3) : _prefab.name;
        _fileName = "Icon_" + ToItemName(name);

        string path = AssetDatabase.GetAssetPath(_prefab);
        if (path.StartsWith(ItemPrefabPath))
        {
            string folder = path.Substring(ItemPrefabPath.Length).Split('/')[0];
            if (System.Enum.TryParse(folder, out EItemType type)) _itemType = type;
        }

        // 옷 프리팹이면 그 옷 종류로 전환
        if (_itemType == EItemType.Armor)
        {
            ItemDataDTO_Armor armor = LoadArmorTypes().Find(item => $"Assets/Resources/{item.PrefabKey}.prefab" == path);
            if (armor != null && System.Enum.TryParse(armor.ArmorType, out EArmorType armorType)) _armorType = armorType;
        }

        // 시트에 있는 프리팹이면 그 ID 자동 선택
        _itemIndex = 0;
        LoadItemList();
        _itemIndex = _items.FindIndex(item => $"Assets/Resources/{item.PrefabKey}.prefab" == path) + 1;
        if (SelectedItem != null)
        {
            _autoResolution = true;
            SyncSelectedItem();
        }
    }


    #region 시트 아이템 선택

    // 타입 · ID 드롭다운 + 프리팹 · 아이콘 상태
    private void DrawItemSelect()
    {
        GUILayout.Label("아이템", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        _itemType = (EItemType)EditorGUILayout.EnumPopup("아이템 타입", _itemType);
        if (EditorGUI.EndChangeCheck())
        {
            _itemIndex = 0;
            LoadItemList();
        }

        if (_itemType == EItemType.Armor)
        {
            EditorGUI.BeginChangeCheck();
            _armorType = (EArmorType)EditorGUILayout.EnumPopup("옷 종류", _armorType);
            if (EditorGUI.EndChangeCheck())
            {
                _itemIndex = 0;
                LoadItemList();
            }
        }

        EditorGUI.BeginChangeCheck();
        _itemIndex = EditorGUILayout.Popup("아이템 ID", _itemIndex, _itemLabels);
        if (EditorGUI.EndChangeCheck()) ApplySelectedItem();

        ItemDataDTO_Container item = SelectedItem;
        if (item == null) return;

        string prefabState = File.Exists(GetSelectedPrefabPath()) ? "프리팹 있음" : "프리팹 없음";
        string iconState   = File.Exists($"Assets/Resources/{item.IconKey}.png") ? "아이콘 있음" : "아이콘 없음";
        string wornPath    = GetWornPrefabPath(GetSelectedPrefabPath());
        string wornState   = _itemType != EItemType.Armor ? "" : File.Exists(wornPath) ? (IsWornFitNeeded(GetSelectedPrefabPath()) ? " · 착용용 있음 (몸에 맞추기 필요)" : " · 착용용 있음") : " · 착용용 없음";
        EditorGUILayout.LabelField("상태", $"{prefabState} · {iconState}{wornState}");
    }

    // 몸에 맞추기 단계 — 옷만, 착용용이 없으면 만든 뒤 열기 (Bake 전에 맞춤)
    private void DrawWornFit()
    {
        if (_itemType != EItemType.Armor) return;

        GUILayout.Label("몸에 맞추기", EditorStyles.boldLabel);
        string floorPath = GetWornFloorPath();
        string wornPath  = floorPath != "" ? GetWornPrefabPath(floorPath) : "";
        string state     = floorPath == "" ? "메쉬 · 프리팹과 아이템 ID를 먼저 고르세요"
                         : !File.Exists(wornPath) ? "착용용 없음 — 몸에 맞추기를 누르면 만든 뒤 엽니다"
                         : IsWornFitNeeded(floorPath) ? "착용용 있음 (몸에 맞추기 필요)" : "맞춤 완료";
        EditorGUILayout.LabelField("상태", state);

        GUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(floorPath == "" || (IsSeparateWornType() && _wornModel == null)))
        {
            if (GUILayout.Button("몸에 맞추기", GUILayout.Height(26))) EditorApplication.delayCall += () => BuildWornAndFit(false);
            if (GUILayout.Button("착용용 다시 만들기", GUILayout.Height(26))) EditorApplication.delayCall += () => BuildWornAndFit(true);
        }
        GUILayout.EndHorizontal();
    }

    // 선택한 타입의 시트 JSON 읽기 — 같은 ID가 있으면 선택 유지
    private void LoadItemList()
    {
        string selectedId = SelectedItem?.ID;
        _items = new List<ItemDataDTO_Container>();

        string path = GetItemDataPath();
        if (File.Exists(path))
        {
            try
            {
                ItemDataList<ItemDataDTO_Container> data = JsonUtility.FromJson<ItemDataList<ItemDataDTO_Container>>(File.ReadAllText(path));
                if (data?.Items != null) _items = data.Items;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Tools_ItemMaker] 시트 JSON 읽기 실패: {path}\n{e.Message}");
            }
        }

        // 옷은 선택한 종류만 표시
        if (_itemType == EItemType.Armor)
        {
            List<ItemDataDTO_Armor> armors = LoadArmorTypes();
            _items = _items.FindAll(item => armors.Exists(armor => armor.ID == item.ID && armor.ArmorType == _armorType.ToString()));
        }

        RefreshItemLabels();

        _itemIndex = selectedId != null ? _items.FindIndex(item => item.ID == selectedId) + 1 : 0;
    }

    // 드롭다운 글자 — [v] 프리팹 · 메쉬 있음, [!] 메쉬 없음 (옷은 착용용까지), [  ] 프리팹 없음
    private void RefreshItemLabels()
    {
        _itemLabels    = new string[_items.Count + 1];
        _itemLabels[0] = "직접 입력";
        for (int i = 0; i < _items.Count; i++)
        {
            string prefabPath = $"Assets/Resources/{_items[i].PrefabKey}.prefab";
            bool   isDone     = HasPrefabMesh(prefabPath) && (_itemType != EItemType.Armor || HasPrefabMesh(GetWornPrefabPath(prefabPath))) && !IsWornFitNeeded(prefabPath) // 상의 · 하의 · 겉옷은 몸에 맞추기까지
                                && File.Exists($"Assets/Resources/{_items[i].IconKey}.png"); // 아이콘까지 있어야 완료
            string mark       = !File.Exists(prefabPath) ? "[  ]" : isDone ? "[v]" : "[!]";
            _itemLabels[i + 1] = $"{mark} {_items[i].ID} ({_items[i].Name})".Replace("/", "／"); // 드롭다운에서 / 는 하위 메뉴가 됨
        }
    }

    // 프리팹에 메쉬가 연결되어 있는지
    private bool HasPrefabMesh(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return false;

        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) return true;
        return false;
    }

    // 선택한 타입의 시트 JSON 경로
    private string GetItemDataPath()
    {
        return Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "ItemData", $"ItemData_{_itemType}.json");
    }

    // 시트 JSON에서 옷 종류 읽기
    private List<ItemDataDTO_Armor> LoadArmorTypes()
    {
        string path = GetItemDataPath();
        if (!File.Exists(path)) return new List<ItemDataDTO_Armor>();

        try
        {
            ItemDataList<ItemDataDTO_Armor> data = JsonUtility.FromJson<ItemDataList<ItemDataDTO_Armor>>(File.ReadAllText(path));
            if (data?.Items != null) return data.Items;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Tools_ItemMaker] ArmorType 읽기 실패: {e.Message}");
        }
        return new List<ItemDataDTO_Armor>();
    }

    // ID 선택 — 시트 값 적용, 이미 있는 프리팹은 슬롯에 표시 (넣어둔 원본 메쉬는 유지)
    private void ApplySelectedItem()
    {
        if (SelectedItem == null) return; // 직접 입력 — 지금 값 유지

        _autoResolution = true;
        SyncSelectedItem();
        _measuredSize = 0f;

        if (IsModel) return; // 교체할 원본 메쉬가 들어 있음

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(GetSelectedPrefabPath());
        if (existing == _prefab) return;

        _prefab = existing; // 프리팹이 없으면 다른 아이템의 프리팹만 비움
        _wornModel = FindWornModel(); // 바뀐 바닥 모델 옆의 _Worn 자동 채움
        if (_prefab != null) AutoFitDistance();
    }

    // 선택한 시트 아이템 값 적용 — 아이콘 이름 · 컨테이너 종류 · 자동 해상도
    private void SyncSelectedItem()
    {
        ItemDataDTO_Container item = SelectedItem;
        _fileName = Path.GetFileName(item.IconKey);
        if (System.Enum.TryParse(item.ContainerType, out EContainerType containerType)) _containerType = containerType;
        ApplyTileResolution();
    }

    // 선택한 시트 아이템의 프리팹 경로
    private string GetSelectedPrefabPath() => $"Assets/Resources/{SelectedItem.PrefabKey}.prefab";

    #endregion


    #region 해상도

    // 해상도 UI — 자동(칸 비율) · 드롭다운에서 고르면 수동으로 전환
    private void DrawResolution()
    {
        ItemDataDTO_Container item = SelectedItem;

        using (new EditorGUI.DisabledScope(item == null))
        {
            string label = item != null ? $"해상도 자동 (칸 {item.TileSizeX} × {item.TileSizeY})" : "해상도 자동 (ID 선택 시)";
            EditorGUI.BeginChangeCheck();
            bool isAuto = EditorGUILayout.Toggle(label, _autoResolution && item != null);
            if (EditorGUI.EndChangeCheck())
            {
                _autoResolution = isAuto;
                ApplyTileResolution();
            }
        }

        EditorGUI.BeginChangeCheck();
        int x = DrawResolutionPopup("해상도 X", _resolutionX);
        int y = DrawResolutionPopup("해상도 Y", _resolutionY);
        if (EditorGUI.EndChangeCheck())
        {
            _autoResolution = false; // 직접 고르면 수동
            _resolutionX    = x;
            _resolutionY    = y;
            ResizeToFit();
        }
    }

    // 128 배수 해상도 드롭다운
    private int DrawResolutionPopup(string label, int value)
    {
        int[] options = GetResolutionOptions(value);
        return EditorGUILayout.IntPopup(label, value, System.Array.ConvertAll(options, option => option.ToString()), options);
    }

    // 드롭다운 선택지 — 128 단위로 1024까지, 지금 값이 더 크면 그 값까지
    private int[] GetResolutionOptions(int value)
    {
        int   count   = Mathf.CeilToInt(Mathf.Max(PopupResolution, value) / (float)TileResolution);
        int[] options = new int[count];
        for (int i = 0; i < count; i++) options[i] = (i + 1) * TileResolution;
        return options;
    }

    // 칸 수로 해상도 계산 — 칸 1개당 128
    private void ApplyTileResolution()
    {
        ItemDataDTO_Container item = SelectedItem;
        if (!_autoResolution || item == null || item.TileSizeX <= 0 || item.TileSizeY <= 0) return;

        int x = item.TileSizeX * TileResolution;
        int y = item.TileSizeY * TileResolution;

        if (x == _resolutionX && y == _resolutionY) return;
        _resolutionX = x;
        _resolutionY = y;
        ResizeToFit();
    }

    #endregion


    #region 크기

    // 크기 UI — 현재 크기 · 가장 긴 변 입력 · 변경 후 크기
    private void DrawSizeSettings()
    {
        GUILayout.Label("크기", EditorStyles.boldLabel);
        if (_prefab == null)
        {
            EditorGUILayout.LabelField("현재 크기", "메쉬 · 프리팹을 넣으면 표시");
            return;
        }

        Vector3 size    = GetMeshBounds(_prefab).size * 100f; // m → cm
        float   longest = Mathf.Max(size.x, size.y, size.z);
        SyncTargetSize(longest);

        EditorGUILayout.LabelField("현재 크기", FormatSize(size));

        bool canResize = CanResize(out string reason);
        using (new EditorGUI.DisabledScope(!canResize))
            _targetSize = Mathf.Max(0.1f, EditorGUILayout.FloatField("가장 긴 변 (cm)", _targetSize));

        if (canResize) EditorGUILayout.LabelField("변경 후 크기", FormatSize(size * (_targetSize / longest)));
        else           EditorGUILayout.HelpBox(reason, MessageType.Info);

        if (canResize && IsExistingSizeUnknown())
            EditorGUILayout.HelpBox("기존 메쉬가 끊어져 예전 크기를 알 수 없습니다. 가장 긴 변을 입력해 주세요.", MessageType.Warning);
    }

    // 실제 크기가 바뀌면 목표 크기도 그 값으로 맞춤 — 메쉬 교체면 기존 프리팹 크기
    private void SyncTargetSize(float longest)
    {
        if (Mathf.Abs(longest - _measuredSize) < SizeTolerance) return;

        _measuredSize = longest;

        float target = longest;
        if (IsReplacePrefab && !IsExistingSizeUnknown())
        {
            Vector3 existingSize = GetMeshBounds(AssetDatabase.LoadAssetAtPath<GameObject>(GetSelectedPrefabPath())).size * 100f; // m → cm
            target = Mathf.Max(existingSize.x, existingSize.y, existingSize.z);
        }
        _targetSize = Mathf.Round(target * 10f) / 10f;
    }

    // 교체할 프리팹의 메쉬가 끊어져 예전 크기를 잴 수 없는지
    private bool IsExistingSizeUnknown()
    {
        if (!IsReplacePrefab) return false;

        return !HasPrefabMesh(GetSelectedPrefabPath());
    }

    // 크기 표시 글자
    private string FormatSize(Vector3 size) => $"{size.x:0.0} × {size.y:0.0} × {size.z:0.0} cm";

    // 크기를 바꿀 수 있는 프리팹인지 — 안 되면 false + 이유
    private bool CanResize(out string reason)
    {
        reason = "";

        PrefabAssetType type = PrefabUtility.GetPrefabAssetType(_prefab);
        if ((!IsModel && type != PrefabAssetType.Regular && type != PrefabAssetType.Variant) || _prefab.transform.parent != null)
        {
            reason = "프리팹 · 모델의 루트만 크기를 바꿀 수 있습니다";
            return false;
        }
        if (IsModel && _itemType != EItemType.Armor && _prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) // Blender 옷은 바닥 메쉬로 잼 (뼈 · 입는 메쉬는 바닥용에서 빠짐)
        {
            reason = "뼈대가 있는 모델(SkinnedMeshRenderer)은 지원하지 않습니다";
            return false;
        }
        if (!IsModel && _prefab.GetComponent<MeshFilter>() != null) // 원본 모델은 프리팹으로 만들 때 빈 루트 아래로 들어감
        {
            reason = "메쉬가 루트에 있습니다 — 빈 루트 아래에 넣어 주세요";
            return false;
        }
        if (GetDrawMeshes(_prefab).Count == 0 || GetMeshBounds(_prefab).size.sqrMagnitude <= 0f) // Blender 한 모델 옷은 뼈 있는 메쉬로 잼
        {
            reason = "크기를 잴 메쉬가 없습니다";
            return false;
        }

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == AssetDatabase.GetAssetPath(_prefab))
        {
            reason = "프리팹 편집 화면을 닫은 뒤 바꿔 주세요";
            return false;
        }
        return true;
    }

    // 플레이어 몸에 붙는 아이템인지 — 무기 · 방어구 · 가방 · 조끼
    private bool IsAttachItem()
    {
        switch (_itemType)
        {
            case EItemType.WeaponMelee:
            case EItemType.Throwable:
            case EItemType.Armor:
                return true;
            case EItemType.Container:
                return _containerType != EContainerType.Case;
            default:
                return false;
        }
    }

    // 슬롯의 기존 프리팹 크기를 바꾸는지
    private bool IsPrefabSizeChanged()
    {
        if (IsModel || !CanResize(out _)) return false;

        Vector3 size = GetMeshBounds(_prefab).size * 100f; // m → cm
        return Mathf.Abs(_targetSize - Mathf.Max(size.x, size.y, size.z)) >= SizeTolerance;
    }

    // 목표 크기를 프리팹에 저장 — 크기가 같거나 바꿀 수 없으면 그대로, 저장 실패면 false (meshOnly면 메쉬 스케일만)
    private bool ApplyPrefabSize(bool meshOnly)
    {
        if (IsModel || !CanResize(out _)) return true; // 원본 모델은 프리팹으로 만든 뒤 적용

        Vector3 size    = GetMeshBounds(_prefab).size * 100f; // m → cm
        float   longest = Mathf.Max(size.x, size.y, size.z);
        if (Mathf.Abs(_targetSize - longest) < SizeTolerance) return true;

        float  ratio = _targetSize / longest;
        string path  = AssetDatabase.GetAssetPath(_prefab);
        bool   saved;

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            ScaleContents(root, ratio, meshOnly);
            PrefabUtility.SaveAsPrefabAsset(root, path, out saved);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        if (!saved)
        {
            EditorUtility.DisplayDialog("크기 변경 실패", $"{path} 저장에 실패했습니다.", "확인");
            return false;
        }

        _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        _measuredSize = 0f; // 바뀐 크기로 다시 잼

        // 카메라 구도 유지 — 거리가 슬라이더 끝이면 비율이 맞지 않아 다시 계산
        if (_distance >= 20f) AutoFitDistance();
        else                  _distance = Mathf.Clamp(_distance * ratio, 0.01f, 20f);

        Debug.Log($"[Tools_ItemMaker] {_prefab.name} 크기 변경 — {longest:0.0}cm → {_targetSize:0.0}cm");
        return true;
    }

    // 루트 원점 기준으로 자식 크기 변경 — 위치는 모두, 스케일은 메쉬가 있는 자식만 (루트 스케일 유지, meshOnly면 위치 유지)
    public static void ScaleContents(GameObject root, float ratio, bool meshOnly)
    {
        foreach (Transform child in root.transform)
        {
            if (!meshOnly) child.localPosition *= ratio;
            if (child.GetComponentInChildren<MeshFilter>(true) != null) child.localScale *= ratio;
        }
    }

    #endregion


    #region 프리팹 만들기

    // 원본 모델(FBX · GLB · glTF) · 메쉬 프리팹일 때만 컨테이너 종류 · 만들어질 프리팹 경로 표시
    private void DrawPrefabCreate()
    {
        if (IsModel && _itemType == EItemType.Container)
        {
            using (new EditorGUI.DisabledScope(SelectedItem != null)) // 시트 아이템은 ContainerType 고정
                _containerType = (EContainerType)EditorGUILayout.EnumPopup("컨테이너 종류", _containerType);
        }

        if (IsModel || SelectedItem != null) // 완성될 프리팹 이름 — ID만 골라도 표시
            EditorGUILayout.LabelField("프리팹 이름", Path.GetFileNameWithoutExtension(GetNewPrefabPath()));
        if (IsModel) EditorGUILayout.LabelField("프리팹 경로", GetNewPrefabPath());

        string wornFloorPath = GetWornFloorPath(); // 옷 — 착용용 프리팹 이름
        if (wornFloorPath != "") EditorGUILayout.LabelField("착용용 프리팹", Path.GetFileNameWithoutExtension(GetWornPrefabPath(wornFloorPath)));
    }

    // 새 프리팹 경로 — 시트 아이템은 PrefabKey, 직접 입력은 Prefab/Item/{타입}/PF_{이름}/PF_{이름} (컨테이너는 PF_{종류}_{이름}, 옷은 Armor/{옷 종류})
    private string GetNewPrefabPath()
    {
        if (SelectedItem != null) return GetSelectedPrefabPath();

        string name = ToItemName(_prefab.name);
        if (_itemType == EItemType.Container && !name.StartsWith($"{_containerType}_"))
            name = $"{_containerType}_{name}";

        string typeFolder = _itemType == EItemType.Armor ? $"Armor/{_armorType}" : _itemType.ToString();
        return $"{ItemPrefabPath}{typeFolder}/PF_{name}/PF_{name}.prefab";
    }

    // 아이콘 저장 폴더 — 시트 아이템은 IconKey 폴더, 게임 프리팹은 그 프리팹 폴더, 원본 모델은 만들 프리팹 폴더
    private string GetIconFolder()
    {
        if (SelectedItem != null) return Path.GetDirectoryName($"Assets/Resources/{SelectedItem.IconKey}").Replace("\\", "/");
        if (_prefab == null) return $"{ItemPrefabPath}{_itemType}";

        string path = IsModel ? GetNewPrefabPath() : AssetDatabase.GetAssetPath(_prefab);
        return Path.GetDirectoryName(path).Replace("\\", "/");
    }

    // 아이템 파일 이름 — 띄어쓰기를 _로
    private static string ToItemName(string name) => name.Trim().Replace(' ', '_');

    // 프리팹을 만들거나 교체할 수 있는 모델인지 — 안 되면 false + 이유 (시트 ID의 아이템만 교체)
    private bool CanCreatePrefab(out string error)
    {
        error = "";
        if (!CanResize(out error)) return false;
        if (IsInOtherTypeFolder(out string folderType))
        {
            string selectedType = GetTypeFolderLabel();
            error = $"이 모델은 {folderType} 폴더에 있습니다.\n지금 선택한 타입은 {selectedType}입니다.\n타입을 확인해 주세요.";
            return false;
        }
        if (!CanMoveModel(out error)) return false;

        string path = GetNewPrefabPath();
        if (!File.Exists(path)) return true;
        if (!IsReplacePrefab) { error = $"이미 있는 프리팹입니다.\n{path}"; return false; }

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == path) { error = "프리팹 편집 화면을 닫은 뒤 교체해 주세요"; return false; }

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (PrefabUtility.GetPrefabAssetType(existing) == PrefabAssetType.Variant) { error = "Variant 프리팹은 메쉬를 교체할 수 없습니다"; return false; }
        if (existing.GetComponent<MeshFilter>() != null) { error = "기존 프리팹의 메쉬가 루트에 있어 교체할 수 없습니다"; return false; }
        return true;
    }

    // 만들기 · 교체 전 확인 창 — 프리팹 경로 · 크기 · 아이콘 이름, 못 하면 이유 표시 후 false
    private bool ConfirmCreatePrefab()
    {
        bool   replace = IsReplacePrefab;
        string title   = replace ? "프리팹 교체" : "프리팹 만들기";
        if (!CanCreatePrefab(out string error))
        {
            EditorUtility.DisplayDialog(title, error, "확인");
            return false;
        }
        if (!ConfirmModelName()) return false;

        string prefab   = GetNewPrefabPath().Substring(ItemPrefabPath.Length);
        string movePath = GetModelMovePath();
        string moveText = movePath != ""
                          ? $"\n원본 이동: {AssetDatabase.GetAssetPath(_prefab).Replace("Assets/", "")} → {movePath.Replace("Assets/1.Assets/", "")}"
                          : "";
        return EditorUtility.DisplayDialog(title, $"{prefab}\n{GetSizeChangeText()}\n{GetIconText()}{moveText}", replace ? "다음" : "만들기", "취소");
    }

    // 슬롯의 기존 프리팹 크기 변경 확인 — 내용 확인 후 한 번 더
    private bool ConfirmResizePrefab()
    {
        string path = AssetDatabase.GetAssetPath(_prefab);
        if (!EditorUtility.DisplayDialog("프리팹 크기 변경", $"{Path.GetFileName(path)}\n{GetSizeChangeText()}\n{GetIconText()}", "다음", "취소")) return false;
        return ConfirmExistingPrefab(path, "크기를", "변경");
    }

    // 이미 있는 프리팹을 바꾸기 전 한 번 더 확인
    private bool ConfirmExistingPrefab(string path, string target, string action)
    {
        string prefabName = Path.GetFileNameWithoutExtension(path);
        return EditorUtility.DisplayDialog("한 번 더 확인", $"이미 프리팹이 있습니다.\n{prefabName}의 {target} 정말 {action}할까요?\n되돌릴 수 없습니다.", action, "취소");
    }

    // 확인 창의 크기 글자
    private string GetSizeChangeText()
    {
        Vector3 size    = GetMeshBounds(_prefab).size * 100f; // m → cm
        float   longest = Mathf.Max(size.x, size.y, size.z);
        string  warning = IsExistingSizeUnknown() ? "예전 크기를 알 수 없음 — 입력한 크기 확인\n" : "";
        return warning + (Mathf.Abs(_targetSize - longest) < SizeTolerance
               ? $"크기 {longest:0.0}cm (변경 없음)"
               : $"크기 {longest:0.0}cm → {_targetSize:0.0}cm");
    }

    // 확인 창의 아이콘 글자
    private string GetIconText()
    {
        return File.Exists($"{SaveFolder}/{_fileName}.png") ? $"아이콘 {_fileName} (덮어쓰기)" : $"아이콘 {_fileName}";
    }

    // 기존 프리팹의 메쉬 자식만 교체 — 루트 스크립트 · 설정 · GUID 유지
    private bool ReplacePrefabMesh()
    {
        string path     = GetSelectedPrefabPath();
        bool   readable = PrepareModelImport();

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        GameObject saved;
        bool       success;
        try
        {
            ReplaceMeshContents(root);
            saved = PrefabUtility.SaveAsPrefabAsset(root, path, out success);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        if (!success)
        {
            EditorUtility.DisplayDialog("프리팹 교체", $"저장에 실패했습니다.\n{path}", "확인");
            return false;
        }

        _prefab = saved;
        _measuredSize = 0f; // 다음 화면 갱신 때 프리팹 크기로 다시 잼
        Debug.Log($"[Tools_ItemMaker] 프리팹 메쉬 교체 → {path}");

        if (!readable)
            EditorUtility.DisplayDialog("Read/Write 확인", "모델의 Read/Write가 꺼져 있습니다.\n외곽선(Outline) 오류가 날 수 있으니 임포트 설정을 확인해 주세요.", "확인");
        return true;
    }

    // 메쉬가 있는 자식을 지우고 새 모델을 넣음 — 기존 메쉬의 위치 · 회전 · 스케일을 이어받음 (끊어진 메쉬는 스케일 제외)
    private void ReplaceMeshContents(GameObject root)
    {
        Transform  oldChild     = GetOldMeshChild(root);
        bool       inherit      = oldChild != null;
        bool       inheritScale = inherit && !IsMeshMissing(oldChild);
        Vector3    oldPos       = inherit ? oldChild.localPosition : Vector3.zero;
        Quaternion oldRot       = inherit ? oldChild.localRotation : Quaternion.identity;
        Vector3    oldScale     = inherit ? oldChild.localScale : Vector3.one;

        List<GameObject> oldMeshes = new List<GameObject>();
        foreach (Transform child in root.transform)
            if (IsOldMeshChild(child)) oldMeshes.Add(child.gameObject);
        foreach (GameObject oldMesh in oldMeshes) DestroyImmediate(oldMesh);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(_prefab, root.scene); // 원본 모델 연결 유지
        model.transform.SetParent(root.transform, false);
        if (inherit)
        {
            model.transform.localPosition = oldPos;
            model.transform.localRotation = oldRot;
            if (inheritScale) model.transform.localScale = oldScale;
        }

        RemoveSkinParts(model); // Blender 옷 — 바닥용에는 뼈 · 입는 메쉬 빼기
        RemoveTPoseMeshes(model); // 가중치 없는 T자 메쉬도 빼기 (착용용 모양)
        ApplyMeshLod(model);
        SetupMeshColliders(model);
        SetItemLayer(root);
    }

    // 교체 대상 메쉬 자식인지 — 렌더러가 있거나 원본 모델이 없어진 자식
    private bool IsOldMeshChild(Transform child)
    {
        return child.GetComponentInChildren<Renderer>(true) != null || PrefabUtility.IsPrefabAssetMissing(child.gameObject);
    }

    // 메쉬가 끊어졌는지 — 원본 모델이 없어졌거나 메쉬가 비어 있음
    private bool IsMeshMissing(Transform child)
    {
        if (PrefabUtility.IsPrefabAssetMissing(child.gameObject)) return true;

        MeshFilter meshFilter = child.GetComponentInChildren<MeshFilter>(true);
        return meshFilter != null && meshFilter.sharedMesh == null;
    }

    // 메쉬 자식이 하나일 때 그 자식 — 없거나 여러 개면 null
    private Transform GetOldMeshChild(GameObject root)
    {
        Transform found = null;
        foreach (Transform child in root.transform)
        {
            if (!IsOldMeshChild(child)) continue;
            if (found != null) return null;
            found = child;
        }
        return found;
    }

    // 미리보기 · 크기 계산 기준 — 메쉬 교체면 기존 메쉬의 위치 · 회전 · 스케일 적용 (끊어진 메쉬는 스케일 제외)
    private Matrix4x4 GetDrawBaseMatrix(GameObject prefab)
    {
        if (prefab != _prefab || !IsReplacePrefab) return Matrix4x4.identity;

        Transform oldChild = GetOldMeshChild(AssetDatabase.LoadAssetAtPath<GameObject>(GetSelectedPrefabPath()));
        if (oldChild == null) return Matrix4x4.identity;

        Vector3 scale = IsMeshMissing(oldChild) ? prefab.transform.localScale : oldChild.localScale;
        return Matrix4x4.TRS(oldChild.localPosition, oldChild.localRotation, scale) * prefab.transform.worldToLocalMatrix;
    }

    // GLB · glTF 메쉬를 LOD 메쉬 에셋으로 교체 — FBX는 임포트 설정으로 처리 (PrepareModelImport)
    private void ApplyMeshLod(GameObject model)
    {
        MeshFilter[]  filters = model.GetComponentsInChildren<MeshFilter>(true);
        HashSet<Mesh> sources = new HashSet<Mesh>();
        foreach (MeshFilter mf in filters)
            if (mf.sharedMesh != null) sources.Add(mf.sharedMesh);

        Dictionary<Mesh, Mesh> lodMeshes = new Dictionary<Mesh, Mesh>();
        foreach (MeshFilter mf in filters)
        {
            Mesh source = mf.sharedMesh;
            if (source == null || !source.isReadable) continue; // 안 읽히면 원본 유지 (Read/Write 경고로 안내)
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source)) is ModelImporter) continue;
            if (AssetDatabase.GetAssetPath(source).EndsWith("_LOD.asset")) continue; // 이미 LOD 메쉬

            if (!lodMeshes.TryGetValue(source, out Mesh lodMesh))
            {
                lodMesh = SaveLodMesh(source, GetLodMeshPath(source, sources.Count > 1));
                lodMeshes[source] = lodMesh;
            }
            mf.sharedMesh = lodMesh;
        }
    }

    // LOD 메쉬 경로 — 원본 모델과 같은 폴더의 {모델}_LOD, 메쉬가 여러 개면 메쉬 이름 추가
    private string GetLodMeshPath(Mesh source, bool useMeshName)
    {
        string sourcePath = AssetDatabase.GetAssetPath(source);
        string name       = Path.GetFileNameWithoutExtension(sourcePath);

        if (useMeshName) name += $"_{source.name}";
        foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
        return $"{Path.GetDirectoryName(sourcePath).Replace("\\", "/")}/{name}_LOD.asset";
    }

    // 모델의 LOD 메쉬 경로 목록
    private List<string> GetModelLodPaths(GameObject model)
    {
        HashSet<Mesh> meshes = new HashSet<Mesh>();
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) meshes.Add(mf.sharedMesh);
        if (meshes.Count == 0) // 뼈 있는 메쉬만 있는 모델 (입는 용 모델) — 착용용을 만들 때 그 메쉬로 LOD를 만듦
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) meshes.Add(smr.sharedMesh);

        List<string> paths = new List<string>();
        foreach (Mesh mesh in meshes) paths.Add(GetLodMeshPath(mesh, meshes.Count > 1));
        return paths;
    }

    // 타입 폴더 — Obj/Item/{타입}, 컨테이너는 Obj/Item/Container/{종류}, 옷은 Obj/Item/Armor/{옷 종류}
    private string GetTypeFolder()
    {
        if (_itemType == EItemType.Container) return $"{ObjPath}/Container/{_containerType}";
        if (_itemType == EItemType.Armor)     return $"{ObjPath}/Armor/{_armorType}";
        return $"{ObjPath}/{_itemType}";
    }

    // 선택한 타입 폴더 글자 — 컨테이너 · 옷은 종류까지
    private string GetTypeFolderLabel()
    {
        if (_itemType == EItemType.Container) return $"Container/{_containerType}";
        if (_itemType == EItemType.Armor)     return $"Armor/{_armorType}";
        return _itemType.ToString();
    }

    // 원본 모델을 옮길 경로 — 시트 ID를 골랐고 Obj/Item 밖이면 어느 폴더든 이동, 아니면 ""
    private string GetModelMovePath()
    {
        if (SelectedItem == null) return ""; // 직접 입력은 타입을 확인할 수 없어 이동 안 함

        string path = AssetDatabase.GetAssetPath(_prefab);
        if (path.StartsWith(ObjPath + "/") || path.StartsWith(MeshPrefabRoot + "/")) return "";

        string modelName = ToItemName(Path.GetFileNameWithoutExtension(path)); // 폴더 · 파일 이름의 띄어쓰기를 _로
        return $"{GetTypeFolder()}/{modelName}/{modelName}{Path.GetExtension(path)}";
    }

    // 모델이 다른 타입의 Obj/Item 폴더에 있는지 — 있으면 true + 그 폴더 이름 (컨테이너 · 옷은 종류까지 구분)
    private bool IsInOtherTypeFolder(out string folderType)
    {
        folderType = "";
        string path = AssetDatabase.GetAssetPath(_prefab);
        string root = path.StartsWith(MeshPrefabRoot + "/") ? MeshPrefabRoot : ObjPath;
        if (!path.StartsWith(root + "/")) return false;

        string[] parts = path.Substring(root.Length + 1).Split('/');
        if (!System.Enum.TryParse(parts[0], out EItemType modelType)) return false; // 타입 폴더가 아님

        if (modelType != _itemType)
        {
            folderType = parts[0];
            return true;
        }

        if (modelType == EItemType.Container && parts.Length > 2
            && System.Enum.TryParse(parts[1], out EContainerType modelContainer) && modelContainer != _containerType)
        {
            folderType = $"Container/{parts[1]}";
            return true;
        }

        if (modelType == EItemType.Armor && parts.Length > 2
            && System.Enum.TryParse(parts[1], out EArmorType modelArmor) && modelArmor != _armorType)
        {
            folderType = $"Armor/{parts[1]}";
            return true;
        }
        return false;
    }

    // 시트 프리팹 이름이 모델 이름으로 끝나는지 — PF_Vest_VestWork · VestWork
    private bool IsModelNameMatched()
    {
        string modelName  = ToItemName(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(_prefab)));
        string prefabName = Path.GetFileNameWithoutExtension(GetSelectedPrefabPath());
        return prefabName.EndsWith("_" + modelName, System.StringComparison.Ordinal);
    }

    // 옮길 모델의 이름이 시트 ID와 다르면 경고 창
    private bool ConfirmModelName()
    {
        if (GetModelMovePath() == "" || IsModelNameMatched()) return true;

        string modelName = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(_prefab));
        return EditorUtility.DisplayDialog("모델 이름 확인", $"선택한 아이템과 모델 이름이 다릅니다.\n아이템: {SelectedItem.ID}\n모델: {modelName}\n계속할까요?", "계속", "취소");
    }

    // 메쉬가 쓰는 머티리얼 · 텍스처 중 바로 위 폴더가 같은 파일 (.gltf는 .bin 포함) — 메쉬 프리팹은 그 폴더의 하위와 모델까지
    private List<string> GetModelFolderDependencies(GameObject model)
    {
        string modelPath   = AssetDatabase.GetAssetPath(model);
        string modelFolder = Path.GetDirectoryName(modelPath).Replace("\\", "/");
        bool   isPrefab    = model == _prefab && IsMeshPrefab; // 일반 모델의 메쉬 프리팹 — 하위 폴더 · 모델까지

        HashSet<string> paths = new HashSet<string>();
        foreach (string path in AssetDatabase.GetDependencies(modelPath, true))
        {
            if (path == modelPath) continue;

            bool inFolder = isPrefab ? path.StartsWith(modelFolder + "/") : Path.GetDirectoryName(path).Replace("\\", "/") == modelFolder;
            if (!inFolder) continue;

            System.Type assetType  = AssetDatabase.GetMainAssetTypeAtPath(path);
            bool        isMeshFile = isPrefab && (assetType == typeof(GameObject) || assetType == typeof(Mesh));
            if (isMeshFile || assetType == typeof(Material) || (assetType != null && typeof(Texture).IsAssignableFrom(assetType)))
                paths.Add(path);
        }

        foreach (string gltfPath in new List<string>(paths) { modelPath })
        {
            if (Path.GetExtension(gltfPath).ToLower() != ".gltf") continue;

            string gltfFolder = Path.GetDirectoryName(gltfPath).Replace("\\", "/");
            foreach (Match match in Regex.Matches(File.ReadAllText(gltfPath), "\"uri\"\\s*:\\s*\"([^\"]+)\""))
            {
                string rawUri = match.Groups[1].Value;
                if (rawUri.StartsWith("data:")) continue;

                string uri  = System.Uri.UnescapeDataString(rawUri);
                string path = $"{gltfFolder}/{uri}";
                if (!uri.Contains("/") && !uri.Contains("\\") && File.Exists(path)) paths.Add(path);
            }
        }
        return new List<string>(paths);
    }

    // 모델과 함께 옮길 파일 — 원본 폴더 안의 LOD · 머티리얼 · 텍스처 (이동 전 경로)
    private List<string> GetModelFollowPaths(GameObject model)
    {
        string          modelFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(model)).Replace("\\", "/");
        HashSet<string> paths       = new HashSet<string>(GetModelFolderDependencies(model));

        foreach (string lodPath in GetModelLodPaths(model))
            if (lodPath.StartsWith(modelFolder + "/") && File.Exists(lodPath)) paths.Add(lodPath);

        // 같은 아이템의 텍스처 (T_{이름}_*) — 모델 안에 담긴 노멀처럼 모델이 쓰지 않아도 함께 옮김
        string itemName = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(model));
        if (itemName.EndsWith("_Worn")) itemName = itemName.Substring(0, itemName.Length - "_Worn".Length);
        foreach (string file in Directory.GetFiles(modelFolder, $"T_{itemName}_*"))
            if (!file.EndsWith(".meta")) paths.Add(file.Replace("\\", "/"));
        return new List<string>(paths);
    }

    // 함께 옮길 파일의 목적지 — 원본 폴더 기준 하위 폴더 구조 유지
    private string GetFollowMovePath(GameObject model, string path, string moveFolder)
    {
        string modelFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(model)).Replace("\\", "/");
        return $"{moveFolder}/{path.Substring(modelFolder.Length + 1)}";
    }

    // 원본 모델을 옮길 수 있는지
    private bool CanMoveModel(out string error) => CanMoveModel(_prefab, GetModelMovePath(), out error);

    // 목적지에 같은 이름의 모델 · LOD · 머티리얼 · 텍스처 파일이 없는지 — 있으면 false + 이유
    private bool CanMoveModel(GameObject model, string movePath, out string error)
    {
        error = "";
        if (movePath == "") return true;

        if (!AssetDatabase.GetAssetPath(model).StartsWith("Assets/")) { error = "Packages 안의 모델은 옮길 수 없습니다.\nAssets 폴더로 복사한 뒤 넣어 주세요."; return false; }
        if (File.Exists(movePath)) { error = $"옮길 위치에 같은 이름의 파일이 있습니다.\n{movePath}"; return false; }

        string moveFolder = Path.GetDirectoryName(movePath).Replace("\\", "/");
        foreach (string followPath in GetModelFollowPaths(model))
        {
            string moveFollowPath = GetFollowMovePath(model, followPath, moveFolder);
            if (File.Exists(moveFollowPath)) { error = $"옮길 위치에 같은 이름의 파일이 있습니다.\n{moveFollowPath}"; return false; }
        }
        return true;
    }

    // 원본 모델을 타입 폴더로 이동
    private bool MoveModelToItemFolder() => MoveModelToItemFolder(ref _prefab, GetModelMovePath());

    // 모델을 movePath로 이동 — 옆의 LOD · 머티리얼 · 텍스처 파일도 함께 (GUID 유지), 경로가 비면 그대로
    private bool MoveModelToItemFolder(ref GameObject model, string movePath, List<string> followPaths = null)
    {
        if (movePath == "") return true;

        string       modelPath  = AssetDatabase.GetAssetPath(model);
        string       moveFolder = Path.GetDirectoryName(movePath).Replace("\\", "/");
        if (followPaths == null) followPaths = GetModelFollowPaths(model); // 이동 전 경로로 계산 (미리 계산한 목록이 있으면 그것을 씀)
        Dictionary<string, string> followMoves = new Dictionary<string, string>();
        foreach (string followPath in followPaths)
            if (File.Exists(followPath)) followMoves[followPath] = GetFollowMovePath(model, followPath, moveFolder); // 앞의 모델과 함께 이미 옮겨진 파일 제외

        EnsureFolder(moveFolder);
        foreach (string followMovePath in followMoves.Values)
            EnsureFolder(Path.GetDirectoryName(followMovePath).Replace("\\", "/"));

        string error;
        AssetDatabase.StartAssetEditing(); // 전부 옮긴 뒤 한 번에 임포트
        try
        {
            error = AssetDatabase.MoveAsset(modelPath, movePath);
            if (string.IsNullOrEmpty(error))
            {
                foreach (KeyValuePair<string, string> followMove in followMoves)
                {
                    error = AssetDatabase.MoveAsset(followMove.Key, followMove.Value);
                    if (!string.IsNullOrEmpty(error)) break;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        GameObject movedModel = AssetDatabase.LoadAssetAtPath<GameObject>(movePath);
        if (movedModel != null) model = movedModel;

        if (!string.IsNullOrEmpty(error))
        {
            EditorUtility.DisplayDialog("원본 이동 실패", error, "확인");
            return false;
        }

        Debug.Log($"[Tools_ItemMaker] 원본 이동 → {movePath}");
        return true;
    }

    // 폴더가 없으면 상위 폴더부터 생성
    private void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    // LOD 메쉬 저장 — 이미 있으면 같은 파일에 다시 생성 (GUID 유지)
    private Mesh SaveLodMesh(Mesh source, string path)
    {
        Mesh existing  = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            Mesh generated = BuildLodMesh(source, Path.GetFileNameWithoutExtension(path));
            AssetDatabase.CreateAsset(generated, path);
            return generated;
        }

        // 기존 파일 — 비우고 원본을 직접 채운 뒤 그 자리에서 LOD 생성 (CopySerialized는 메쉬 내용을 바꾸지 못해 예전 메쉬가 남았음)
        existing.lodCount = 1; // LOD가 있으면 삼각형을 바꿀 수 없음
        existing.Clear();
        existing.name        = Path.GetFileNameWithoutExtension(path);
        existing.indexFormat = source.indexFormat;
        existing.vertices    = source.vertices;
        existing.normals     = source.normals;
        existing.tangents    = source.tangents;
        existing.uv          = source.uv;
        existing.uv2         = source.uv2;
        existing.colors      = source.colors;
        existing.boneWeights = source.boneWeights;
        existing.bindposes   = source.bindposes;
        existing.subMeshCount = source.subMeshCount;
        for (int s = 0; s < source.subMeshCount; s++) existing.SetTriangles(source.GetTriangles(s), s, false);
        existing.RecalculateBounds();
        MeshLodUtility.GenerateMeshLods(existing, -1);
        if (existing.vertexCount != source.vertexCount)
            Debug.LogWarning($"[Tools_ItemMaker] LOD 메쉬 정점 수가 원본과 다름 — {path} ({existing.vertexCount} ↔ {source.vertexCount})");

        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssetIfDirty(existing);
        return existing;
    }

    // 원본을 복사해 Mesh LOD 생성
    private Mesh BuildLodMesh(Mesh source, string meshName)
    {
        Mesh mesh = Instantiate(source);
        mesh.name = meshName;
        MeshLodUtility.GenerateMeshLods(mesh, -1);
        return mesh;
    }

    // 메쉬마다 MeshCollider + Convex — 다른 콜라이더는 끔 (옷은 BoxCollider)
    private void SetupMeshColliders(GameObject model)
    {
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;

            if (_itemType == EItemType.Armor)
            {
                SetupArmorCollider(mf);
                continue;
            }

            foreach (Collider other in mf.GetComponents<Collider>())
                if (!(other is MeshCollider)) other.enabled = false;

            MeshCollider meshCollider = mf.GetComponent<MeshCollider>();
            if (meshCollider == null) meshCollider = mf.gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = mf.sharedMesh;
            meshCollider.convex     = true;
        }
    }

    // 옷 콜라이더 — 메쉬 크기에 맞는 BoxCollider, 다른 콜라이더는 끔 (Convex 면 수 한도 초과 방지)
    private void SetupArmorCollider(MeshFilter mf)
    {
        foreach (Collider other in mf.GetComponents<Collider>())
            if (!(other is BoxCollider)) other.enabled = false;

        BoxCollider box = mf.GetComponent<BoxCollider>();
        if (box == null) box = mf.gameObject.AddComponent<BoxCollider>();
        box.enabled = true;
        box.center  = mf.sharedMesh.bounds.center;
        box.size    = mf.sharedMesh.bounds.size;
    }

    // 자식까지 전부 Item Layer
    private void SetItemLayer(GameObject root)
    {
        int itemLayer = LayerMask.NameToLayer("Item");
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = itemLayer;
    }

    // 원본 모델로 아이템 프리팹 생성 — 성공하면 툴이 새 프리팹으로 바뀜 (타입 · 파일 이름 · 카메라는 설정한 값 유지)
    private bool CreateItemPrefab()
    {
        string path = GetNewPrefabPath();

        bool readable = PrepareModelImport();

        EnsureFolder(Path.GetDirectoryName(path).Replace("\\", "/")); // 근접 무기는 OneHand · TwoHand 폴더까지

        // 열린 씬을 건드리지 않게 임시 씬에서 조립
        Scene      previewScene = EditorSceneManager.NewPreviewScene();
        GameObject saved;
        bool       success;
        try
        {
            GameObject root = BuildItemRoot(previewScene, Path.GetFileNameWithoutExtension(path));
            saved = PrefabUtility.SaveAsPrefabAsset(root, path, out success);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        if (!success)
        {
            EditorUtility.DisplayDialog("프리팹 만들기", $"저장에 실패했습니다.\n{path}", "확인");
            return false;
        }

        _prefab = saved;
        _measuredSize = 0f; // 다음 화면 갱신 때 프리팹 크기로 다시 잼
        Debug.Log($"[Tools_ItemMaker] 프리팹 생성 → {path}");

        if (!readable)
            EditorUtility.DisplayDialog("Read/Write 확인", "모델의 Read/Write가 꺼져 있습니다.\n외곽선(Outline) 오류가 날 수 있으니 임포트 설정을 확인해 주세요.", "확인");
        return true;
    }

    // 원본 모델 Read/Write 확인
    private bool PrepareModelImport() => PrepareModelImport(ref _prefab);

    // 메쉬 Read/Write 확인 — FBX는 Read/Write · Mesh LOD가 꺼져 있으면 켜고 다시 임포트, 그래도 안 읽히면 false
    private bool PrepareModelImport(ref GameObject model)
    {
        string modelPath  = AssetDatabase.GetAssetPath(model);
        bool   reimported = false;
        foreach (string path in AssetDatabase.GetDependencies(modelPath, true)) // 메쉬 프리팹이면 안쪽의 FBX까지
        {
            if (!path.StartsWith("Assets/")) continue;
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer) || (importer.isReadable && importer.generateMeshLods)) continue;

            importer.isReadable       = true;
            importer.generateMeshLods = true;
            importer.SaveAndReimport();
            reimported = true;
        }
        if (reimported) model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);

        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && !mf.sharedMesh.isReadable) return false;
        return true;
    }

    // 빈 루트 + 모델 자식 조립 — 공통 · 타입별 컴포넌트, 메쉬 콜라이더, Layer
    private GameObject BuildItemRoot(Scene scene, string rootName)
    {
        GameObject root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<Interactable_Item>();
        root.AddComponent<Rigidbody>();
        AddTypeComponents(root);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(_prefab, scene); // 원본 모델 연결 유지
        model.transform.SetParent(root.transform, false);

        RemoveSkinParts(model); // Blender 옷 — 바닥용에는 뼈 · 입는 메쉬 빼기
        RemoveTPoseMeshes(model); // 가중치 없는 T자 메쉬도 빼기 (착용용 모양)
        ApplyMeshLod(model);
        SetupMeshColliders(model);
        SetItemLayer(root);

        return root;
    }

    // 타입별 컴포넌트 — 무기는 그립 · 홀스터 포인트, 컨테이너는 장착 스크립트
    private void AddTypeComponents(GameObject root)
    {
        switch (_itemType)
        {
            case EItemType.WeaponMelee:
                root.AddComponent<EquipItem_Weapon_Melee>();
                AddWeaponPoints(root);
                break;
            case EItemType.Throwable: // 오른쪽 허리 칸 · 오른손 — 무기처럼 그립 · 홀스터 포인트
                root.AddComponent<EquipItem_Weapon>();
                AddWeaponPoints(root);
                break;
            case EItemType.Container:
                if (_containerType == EContainerType.Bag)  root.AddComponent<EquipItem_Container_Bag>();
                if (_containerType == EContainerType.Vest) root.AddComponent<EquipItem_Container_Vest>();
                break;
            case EItemType.Armor: // 바닥용 — 입는 스크립트는 착용용 프리팹(_Worn)에
                break;
        }
    }

    // 무기 그립 · 홀스터 기준점 추가
    private void AddWeaponPoints(GameObject root)
    {
        foreach (string pointName in new[] { "GripPoint_R", "GripPoint_L", "HolsterPoint", "HolsterPoint_R", "HolsterPoint_L" })
            AddPoint(root, pointName);
    }

    // 루트 원점에 빈 자식 포인트 추가
    private void AddPoint(GameObject root, string pointName)
    {
        GameObject point = new GameObject(pointName);
        point.transform.SetParent(root.transform, false);
    }

    #endregion


    #region 착용용 프리팹

    // 착용용 프리팹 경로 — 바닥 프리팹 옆의 PF_{이름}_Worn
    private static string GetWornPrefabPath(string floorPath) => floorPath.Substring(0, floorPath.Length - ".prefab".Length) + "_Worn.prefab";

    // 착용용을 만들 바닥 프리팹 경로 — 옷이 아니거나 착용용 프리팹 자체면 ""
    private string GetWornFloorPath()
    {
        if (_itemType != EItemType.Armor || _prefab == null) return "";

        string path = IsModel ? GetNewPrefabPath() : AssetDatabase.GetAssetPath(_prefab);
        if (!path.StartsWith(ItemPrefabPath + "Armor/") || path.EndsWith("_Worn.prefab")) return "";
        return path;
    }

    // 이번 Bake에서 착용용을 만들거나 바꾸는지 — 착용용이 없을 때, 모델을 새로 넣었을 때 (착용용도 같은 모델을 씀)
    private bool NeedsWornBuild(string floorPath)
    {
        if (floorPath == "") return false;
        if (!File.Exists(GetWornPrefabPath(floorPath))) return true;
        return IsModel;
    }

    // 바닥 프리팹의 맞춘 값을 착용용에 복사하는지 — 새 착용용을 같은 모델로 만들 때만
    private bool CanCopyFit(string floorPath)
    {
        if (IsModel || File.Exists(GetWornPrefabPath(floorPath))) return false;

        GameObject floor = AssetDatabase.LoadAssetAtPath<GameObject>(floorPath);
        return floor != null && floor.GetComponent<EquipItem_Armor>() != null;
    }

    // 바닥 프리팹 메쉬 자식의 원본 모델 — 없으면 null
    private GameObject GetFloorSourceModel(GameObject floor)
    {
        Transform child = floor != null ? GetOldMeshChild(floor) : null;
        return child != null ? PrefabUtility.GetCorrespondingObjectFromOriginalSource(child.gameObject) : null;
    }

    // 바닥용과 입는 용 모델을 따로 두는 옷 종류 — 상의 · 하의 · 겉옷
    private bool IsSeparateWornType() => _itemType == EItemType.Armor && (_armorType == EArmorType.Top || _armorType == EArmorType.Bottom || _armorType == EArmorType.Outer);

    // 바닥 모델과 같은 폴더의 입는 용 모델 ({이름}_Worn) — 없으면 null
    private static GameObject GetSeparateWornModel(GameObject floorModel)
    {
        if (floorModel == null) return null;

        string floorPath = AssetDatabase.GetAssetPath(floorModel);
        string folder    = Path.GetDirectoryName(floorPath).Replace("\\", "/");
        string wornName  = Path.GetFileNameWithoutExtension(floorPath) + "_Worn";
        foreach (string guid in AssetDatabase.FindAssets($"{wornName} t:GameObject", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(path).Replace("\\", "/") != folder || Path.GetFileNameWithoutExtension(path) != wornName) continue; // 하위 폴더 · 비슷한 이름 제외

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (PrefabUtility.GetPrefabAssetType(model) == PrefabAssetType.Model) return model;
        }
        return null;
    }

    // 입는 용 모델 자동 찾기 — 바닥 모델 옆의 {이름}_Worn, 없으면 이미 만든 착용용 프리팹이 쓰는 모델
    private GameObject FindWornModel()
    {
        GameObject found = GetSeparateWornModel(IsModel ? _prefab : GetFloorSourceModel(_prefab));
        if (found != null) return found;

        string floorPath = GetWornFloorPath();
        GameObject worn  = floorPath != "" ? AssetDatabase.LoadAssetAtPath<GameObject>(GetWornPrefabPath(floorPath)) : null;
        return worn != null ? GetFloorSourceModel(worn) : null;
    }

    // 몸에 맞추기가 필요한 착용용인지 — 상의 · 하의 · 겉옷에서 착용용이 없거나 몸에 맞추기에서 저장한 적 없음
    private bool IsWornFitNeeded(string floorPath)
    {
        if (floorPath == "" || _itemType != EItemType.Armor) return false; // 모든 옷 종류 — 모자 · 신발 · 시계도 Bake 전에 맞춤

        GameObject      worn  = AssetDatabase.LoadAssetAtPath<GameObject>(GetWornPrefabPath(floorPath));
        EquipItem_Armor armor = worn != null ? worn.GetComponent<EquipItem_Armor>() : null;
        return armor == null || armor.ColliderFitBody == null; // 저장하면 맞춘 기준 몸이 기록됨
    }

    // Bake 전에 착용용만 만들고 몸에 맞추기 화면 열기 (rebuild: 있어도 지우고 다시 만듦)
    private void BuildWornAndFit(bool rebuild)
    {
        string     floorPath = GetWornFloorPath();
        GameObject wornModel = IsSeparateWornType() ? _wornModel : IsModel ? _prefab : GetFloorSourceModel(_prefab); // 모자 · 신발 · 시계는 바닥 모델 그대로
        if (floorPath == "" || wornModel == null) return;

        string wornPath = GetWornPrefabPath(floorPath);
        if (IsModel && SelectedItem != null && !IsModelNameMatched()
            && !EditorUtility.DisplayDialog("모델 이름 확인", $"모델 이름이 아이템과 다릅니다.\n아이템: {SelectedItem.ID}\n모델: {_prefab.name}\n계속할까요?", "계속", "취소"))
            return;
        if (rebuild || !File.Exists(wornPath))
        {
            if (rebuild && !ConfirmWornPrefab(floorPath, false)) return;
            if (!rebuild && !CanBuildWorn(floorPath, out string error))
            {
                EditorUtility.DisplayDialog("착용용 프리팹", error, "확인");
                return;
            }

            EnsureFolder(Path.GetDirectoryName(wornPath).Replace("\\", "/")); // 바닥 프리팹보다 먼저 만들 때
            if (!BuildWornPrefab(floorPath, wornModel, false)) return;
            RefreshItemLabels();
        }
        Tools_EquipItemSetting.OpenWithPrefab(wornPath, true);
    }

    // 착용용을 만들 수 있는지 — 안 되면 false + 이유
    private bool CanBuildWorn(string floorPath, out string error)
    {
        error = "";
        string wornPath = GetWornPrefabPath(floorPath);

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == wornPath) { error = "착용용 프리팹 편집 화면을 닫은 뒤 Bake해 주세요"; return false; }

        if (!IsModel && GetFloorSourceModel(_prefab) == null) error = "바닥 프리팹의 원본 모델을 찾지 못했습니다";
        else if (IsSeparateWornType() && _wornModel == null) error = "입는 용 모델 (_Worn) 칸에 모델을 넣어 주세요";
        else if (IsSeparateWornType() && PrefabUtility.GetPrefabAssetType(_wornModel) != PrefabAssetType.Model) error = "입는 용 모델 칸에는 원본 모델(FBX · GLB)을 넣어 주세요";
        return error == "";
    }

    // 착용용 확인 창 — 만들기 · 교체 내용, 못 하면 이유 표시 후 false
    private bool ConfirmWornPrefab(string floorPath, bool copyFit)
    {
        if (!CanBuildWorn(floorPath, out string error))
        {
            EditorUtility.DisplayDialog("착용용 프리팹", error, "확인");
            return false;
        }

        string wornPath = GetWornPrefabPath(floorPath);
        bool   exists   = File.Exists(wornPath);
        GameObject floorModel = IsModel ? _prefab : GetFloorSourceModel(_prefab);
        bool   skinned  = ArmorSkinImport.GetSkin(IsSeparateWornType() ? _wornModel : floorModel) != null; // Blender 옷 (상의 · 하의 · 겉옷은 입는 용 모델 기준)
        string model    = skinned ? "Blender 가중치로 입는 메쉬 만듦" : "일반 모델로 만듦";
        string fitText  = skinned ? $"{Tools_EquipItemSetting.GetWornMeshName(wornPath)} 생성 · 교체 (몸에 맞추기 필요 없음)"
                        : exists ? "기존 착용용을 지우고 새로 만듭니다 — 맞춘 값 · 피부 간격 · 몸 숨김 거리 초기화"
                        : copyFit ? "바닥 프리팹의 맞춘 값을 복사합니다"
                        : "Equip Item Setting에서 맞춰 주세요";

        string message = $"{Path.GetFileNameWithoutExtension(wornPath)}\n{model}\n{fitText}";
        if (!EditorUtility.DisplayDialog("착용용 프리팹", message, exists ? "다음" : "만들기", "취소")) return false;
        return !exists || ConfirmExistingPrefab(wornPath, "프리팹을", "재생성");
    }

    // 착용용 프리팹 만들기 · 메쉬 교체 — EquipItem_Armor + 모델, 바닥 메쉬와 같은 위치 · 회전 · 크기 (실패면 false)
    private bool BuildWornPrefab(string floorPath, GameObject wornModel, bool copyFit)
    {
        string     wornPath = GetWornPrefabPath(floorPath);
        GameObject floor    = AssetDatabase.LoadAssetAtPath<GameObject>(floorPath);
        bool       exists   = File.Exists(wornPath);
        if (exists && !AssetDatabase.DeleteAsset(wornPath)) // 기존 착용용은 지우고 새로 만듦 — 맞춘 값 · 간격 · 숨김 거리를 이어받지 않음
        {
            EditorUtility.DisplayDialog("착용용 프리팹", $"기존 착용용 프리팹을 지우지 못했습니다.\n{wornPath}", "확인");
            return false;
        }
        exists = false;

        // Blender 옷 — Blender 가중치 그대로 입는 메쉬를 먼저 만듦 (실패면 프리팹을 건드리지 않음)
        bool     skinned    = ArmorSkinImport.GetSkin(wornModel) != null;
        Mesh     wornMesh   = null;
        string[] wornBones  = null;
        int[]    hiddenBody = null;
        float    hideDistance = 0f;
        int[]    vertexBodyTriangles = null;
        int[]    coverBodyTriangles  = null;
        if (skinned && !SaveSkinWornMesh(wornPath, wornModel, out wornMesh, out wornBones, out hiddenBody, out hideDistance)) return false;
        if (skinned && !ArmorBodyHide.ComputeLayerData(wornMesh, out vertexBodyTriangles, out coverBodyTriangles)) return false; // 겹쳐 입기 정보 (취소)

        Scene      previewScene = default;
        GameObject root;
        if (exists) root = PrefabUtility.LoadPrefabContents(wornPath);
        else
        {
            previewScene = EditorSceneManager.NewPreviewScene(); // 열린 씬을 건드리지 않게 임시 씬에서 조립
            root = new GameObject(Path.GetFileNameWithoutExtension(wornPath));
            SceneManager.MoveGameObjectToScene(root, previewScene);
        }

        bool success;
        try
        {
            EquipItem_Armor armor = root.GetComponent<EquipItem_Armor>();
            if (armor == null) armor = root.AddComponent<EquipItem_Armor>();

            List<GameObject> oldMeshes = new List<GameObject>();
            foreach (Transform child in root.transform)
                if (IsOldMeshChild(child)) oldMeshes.Add(child.gameObject);
            foreach (GameObject oldMesh in oldMeshes) DestroyImmediate(oldMesh);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(wornModel, root.scene); // 원본 모델 연결 유지
            model.transform.SetParent(root.transform, false);
            if (skinned) RemoveSkinParts(model); // 착용용에는 바닥 메쉬만 (재질용) — 입는 메쉬는 WornMesh
            bool isTPoseWorn = !skinned && KeepTPoseMeshes(model); // 가중치 없는 T자 메쉬가 있으면 착용용은 T자 모양만

            Transform floorMesh = floor != null ? GetOldMeshChild(floor) : null; // Bake 전에 착용용만 먼저 만들 때는 바닥 프리팹이 없음
            if (floorMesh != null)
            {
                model.transform.SetLocalPositionAndRotation(floorMesh.localPosition, floorMesh.localRotation);
                model.transform.localScale = floorMesh.localScale;
            }

            if (!isTPoseWorn && floorMesh != null && wornModel == GetFloorSourceModel(floor)) CopyMeshes(floorMesh, model.transform); // 같은 모델 — 바닥의 LOD 메쉬 그대로 (T자 착용용은 메쉬가 달라 새로 LOD)
            else ApplyMeshLod(model);

            if (skinned)
            {
                armor.SetFit(wornMesh, wornBones, Vector3.zero, Quaternion.identity, default, default); // Blender 가중치 — 맞춘 위치 · 팔 자세 없음
                armor.SetFitBones(new List<FArmorFitBone>());
                armor.SetBodyHide(hiddenBody, hideDistance);
                armor.SetLayerData(vertexBodyTriangles, coverBodyTriangles);
            }
            else if (copyFit) CopyArmorFit(floor.GetComponent<EquipItem_Armor>(), armor);

            PrefabUtility.SaveAsPrefabAsset(root, wornPath, out success);
        }
        finally
        {
            if (exists) PrefabUtility.UnloadPrefabContents(root);
            else        EditorSceneManager.ClosePreviewScene(previewScene);
        }

        if (!success)
        {
            EditorUtility.DisplayDialog("착용용 프리팹", $"저장에 실패했습니다.\n{wornPath}", "확인");
            return false;
        }

        Debug.Log($"[Tools_ItemMaker] 착용용 프리팹 {(exists ? "메쉬 교체" : "생성")} → {wornPath}");
        return true;
    }

    // 같은 구조의 모델끼리 메쉬 복사 — 자식 순서대로
    private static void CopyMeshes(Transform from, Transform to)
    {
        MeshFilter[] source = from.GetComponentsInChildren<MeshFilter>(true);
        MeshFilter[] target = to.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < Mathf.Min(source.Length, target.Length); i++) target[i].sharedMesh = source[i].sharedMesh;
    }

    // 바닥 프리팹에 저장된 맞춘 값 복사 — 입는 메쉬 · 위치 · 팔 자세 · 본
    private static void CopyArmorFit(EquipItem_Armor from, EquipItem_Armor to)
    {
        to.SetFit(from.WornMesh, from.WornBoneNames, from.FitPosition, from.FitRotation, from.FitArm_L, from.FitArm_R);
        to.SetFitBones(from.FitBones != null ? new List<FArmorFitBone>(from.FitBones) : new List<FArmorFitBone>());
        to.SetFitSmoothness(from.FitSmoothness);
    }

    // Blender 옷의 입는 메쉬 저장 — 착용용 옆 WornMesh_{이름}.asset (Mesh LOD 포함) + 숨길 몸 삼각형, 실패면 이유 표시 후 false
    private bool SaveSkinWornMesh(string wornPath, GameObject model, out Mesh wornMesh, out string[] boneNames, out int[] hiddenBody, out float hideDistance)
    {
        wornMesh   = null;
        hiddenBody = null;

        // 다시 Bake해도 Equip Item Setting에서 저장한 뚫림 수정 간격 · 몸 숨기기 거리를 그대로 적용
        GameObject      existing      = AssetDatabase.LoadAssetAtPath<GameObject>(wornPath);
        EquipItem_Armor existingArmor = existing != null ? existing.GetComponent<EquipItem_Armor>() : null;
        float           clipGap       = existingArmor != null ? existingArmor.FitClipGap * 0.001f : 0f; // mm → m
        hideDistance                  = existingArmor != null ? existingArmor.HideBodyDistance : 0f;    // cm

        Mesh built = ArmorSkinImport.Build(model, clipGap, out boneNames, out string error);
        if (built == null)
        {
            if (error != ArmorWeightBuilder.CanceledError) EditorUtility.DisplayDialog("착용용 프리팹", error, "확인");
            return false;
        }

        hiddenBody = ArmorBodyHide.Compute(built, hideDistance * 0.01f); // cm → m
        if (hiddenBody == null) { DestroyImmediate(built); return false; } // 취소

        string meshPath = $"{Path.GetDirectoryName(wornPath).Replace('\\', '/')}/{Tools_EquipItemSetting.GetWornMeshName(wornPath)}.asset";
        wornMesh = ArmorSkinImport.SaveWornMesh(built, meshPath);
        DestroyImmediate(built);
        return true;
    }

    // Blender 옷 — 모델 인스턴스에서 뼈 있는 메쉬와 뼈대를 뺌 (바닥 메쉬만 남김)
    // 바닥 메쉬가 따로 없는 한 모델 옷(하의 · 모자 · 신발)은 뼈 있는 메쉬를 일반 메쉬로 바꿔 남김
    private static void RemoveSkinParts(GameObject model)
    {
        bool hasFloorMesh = model.GetComponentInChildren<MeshFilter>(true) != null;
        foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin == null) continue; // 앞에서 같이 지워짐

            Transform armature = GetTopChild(model.transform, skin.rootBone);
            if (armature != null && armature != skin.transform && !skin.transform.IsChildOf(armature)) DestroyImmediate(armature.gameObject);

            if (!hasFloorMesh) // 같은 메쉬 · 재질로 일반 메쉬 — 뼈 없이 입은 모양 그대로
            {
                GameObject meshObject = skin.gameObject;
                Mesh       mesh       = skin.sharedMesh;
                Material[] materials  = skin.sharedMaterials;
                DestroyImmediate(skin); // 같은 오브젝트에 MeshRenderer와 함께 둘 수 없음
                meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                meshObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }
            else if (skin.transform == model.transform) DestroyImmediate(skin); // 루트에 붙은 메쉬면 컴포넌트만
            else                                        DestroyImmediate(skin.gameObject);
        }
    }

    // 가중치 없는 T자 메쉬인지 — 이름이 _TPose로 끝나는 일반 메쉬 (착용용 모양으로만 씀)
    private static bool IsTPoseMesh(Transform target) => target.name.EndsWith("_TPose") && target.GetComponent<MeshFilter>() != null && target.GetComponent<SkinnedMeshRenderer>() == null;

    // 바닥용 — T자 메쉬 빼기 (다른 메쉬가 있을 때만, 바닥에는 기본 자세만)
    private static void RemoveTPoseMeshes(GameObject model)
    {
        List<GameObject> tposes   = new List<GameObject>();
        bool             hasOther = false;
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (IsTPoseMesh(mf.transform) && mf.transform != model.transform) tposes.Add(mf.gameObject);
            else hasOther = true;
        }
        if (!hasOther) return;
        foreach (GameObject tpose in tposes) DestroyImmediate(tpose);
    }

    // 착용용 — T자 메쉬만 남기고 기본 자세 메쉬 빼기, T자 메쉬가 없으면 그대로 false
    private static bool KeepTPoseMeshes(GameObject model)
    {
        List<Transform> tposes = new List<Transform>();
        List<MeshFilter> others = new List<MeshFilter>();
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (IsTPoseMesh(mf.transform)) tposes.Add(mf.transform);
            else others.Add(mf);
        }
        if (tposes.Count == 0) return false;

        foreach (MeshFilter other in others)
        {
            if (other == null) continue; // 앞에서 같이 지워짐
            if (other.transform == model.transform || tposes.Exists(tpose => tpose.IsChildOf(other.transform))) // 루트 · T자 메쉬의 부모면 컴포넌트만
            {
                DestroyImmediate(other.GetComponent<MeshRenderer>());
                DestroyImmediate(other);
            }
            else DestroyImmediate(other.gameObject);
        }
        return true;
    }

    // root 바로 아래 자식 중 target을 품은 것 — target이 없거나 root 자신이면 null
    private static Transform GetTopChild(Transform root, Transform target)
    {
        if (target == null || target == root) return null;
        while (target.parent != null && target.parent != root) target = target.parent;
        return target.parent == root ? target : null;
    }

    #endregion


    // 미리보기 렌더링 + 마우스 드래그/스크롤 입력 처리
    private void DrawPreview(Rect rect)
    {
        Event e = Event.current;

        // 오른쪽 · 가운데 버튼 드래그로 위치 이동 — 마우스를 따라오도록 화면 높이 기준으로 환산
        if (e.type == EventType.MouseDrag && (e.button == 1 || e.button == 2) && rect.Contains(e.mousePosition))
        {
            float viewHeight = 2f * Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad); // 거리 1에서 화면 세로 크기
            _panOffset.x -= e.delta.x / rect.height * viewHeight;
            _panOffset.y += e.delta.y / rect.height * viewHeight;
            e.Use();
            Repaint();
        }

        // 드래그로 회전
        if (e.type == EventType.MouseDrag && rect.Contains(e.mousePosition))
        {
            _rotation.y += e.delta.x * 0.5f;
            _rotation.x -= e.delta.y * 0.5f;
            Repaint();
        }

        // 스크롤로 줌
        if (e.type == EventType.ScrollWheel && rect.Contains(e.mousePosition))
        {
            _distance = Mathf.Clamp(_distance * (1f + e.delta.y * ScrollZoomRate), 0.01f, 20f);
            e.Use();
            Repaint();
        }

        _preview.BeginPreview(rect, GUIStyle.none);
        SetupCamera(_preview);
        DrawMeshes(_prefab);
        _preview.camera.Render();
        Texture tex = _preview.EndPreview();

        GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, true);

        // 아이콘에 찍히는 범위 외곽선 — 영역 바깥에 표시
        const float lineWidth = 2f;
        Color lineColor = new Color(1f, 0.85f, 0.2f);
        EditorGUI.DrawRect(new Rect(rect.x - lineWidth, rect.y - lineWidth, rect.width + lineWidth * 2f, lineWidth), lineColor);
        EditorGUI.DrawRect(new Rect(rect.x - lineWidth, rect.yMax, rect.width + lineWidth * 2f, lineWidth), lineColor);
        EditorGUI.DrawRect(new Rect(rect.x - lineWidth, rect.y, lineWidth, rect.height), lineColor);
        EditorGUI.DrawRect(new Rect(rect.xMax, rect.y, lineWidth, rect.height), lineColor);
    }


    // 카메라 위치·방향·라이트 설정
    private void SetupCamera(PreviewRenderUtility p)
    {
        p.camera.backgroundColor = Color.clear;
        p.camera.fieldOfView     = _fov;

        Bounds  bounds = GetMeshBounds(_prefab);
        Vector3 center = bounds.center;

        Quaternion rot = Quaternion.Euler(_rotation.x, _rotation.y, 0);
        p.camera.transform.position = center + rot * (Vector3.back * _distance);
        p.camera.transform.LookAt(center);
        p.camera.transform.Rotate(0f, 0f, _rotation.z, Space.Self); // 롤 — 카메라를 앞 방향 축으로 돌려 화면 속 아이템을 기울임
        p.camera.transform.position += (p.camera.transform.right * _panOffset.x + p.camera.transform.up * _panOffset.y) * _distance; // 위치 이동 — 방향은 그대로

        p.lights[0].intensity           = 1.4f;
        p.lights[0].transform.rotation = p.camera.transform.rotation * Quaternion.Euler(_lightAngle.x, _lightAngle.y, 0); // 카메라 기준
        p.lights[1].intensity           = 0.5f;
        p.lights[1].transform.rotation = p.camera.transform.rotation * Quaternion.Euler(20f, -_lightAngle.y, 0); // 반대쪽 보조광
    }


    // 프리팹의 MeshFilter 전체를 DrawMesh로 렌더링
    private void DrawMeshes(GameObject prefab)
    {
        Matrix4x4 baseMatrix = GetDrawBaseMatrix(prefab);
        foreach ((Mesh mesh, Renderer renderer) in GetDrawMeshes(prefab)) // 뼈 없는 메쉬, 없으면 뼈 있는 메쉬
        {
            Matrix4x4 matrix = baseMatrix * renderer.transform.localToWorldMatrix;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                Material mat = i < renderer.sharedMaterials.Length ? renderer.sharedMaterials[i] : null;
                if (mat != null)
                    _preview.DrawMesh(mesh, matrix, mat, i);
            }
        }
    }


    #region Bake 결과

    // 선택한 무기의 시트 HandType — 모르면 null
    private EWeaponHandType? GetSelectedHandType()
    {
        ItemDataDTO_Container item = SelectedItem;
        if (item == null || !File.Exists(GetItemDataPath())) return null;

        try
        {
            ItemDataList<ItemDataDTO_Weapon> data = JsonUtility.FromJson<ItemDataList<ItemDataDTO_Weapon>>(File.ReadAllText(GetItemDataPath()));
            ItemDataDTO_Weapon weapon = data?.Items?.Find(entry => entry.ID == item.ID);
            if (weapon != null && System.Enum.TryParse(weapon.HandType, out EWeaponHandType handType)) return handType;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Tools_ItemMaker] HandType 읽기 실패: {e.Message}");
        }
        return null;
    }

    // 직접 맞춰야 할 항목 — 새로 만들거나 메쉬 · 크기를 바꾼 장착 프리팹만
    private List<string> GetManualFixList(bool needsCheck)
    {
        List<string> fixes = new List<string>();
        if (!IsAttachItem()) return fixes;

        if (_itemType != EItemType.WeaponMelee)
        {
            if (needsCheck) fixes.Add(_itemType == EItemType.Armor ? "몸에 맞는 위치 · 크기" : "몸에 붙는 위치 (프리팹 원점)");
            return fixes;
        }

        EWeaponHandType? handType = GetSelectedHandType();
        if (needsCheck)
        {
            fixes.Add("GripPoint_R: 오른손에 쥐는 위치");
            if (handType != EWeaponHandType.TwoHand) fixes.Add("GripPoint_L: 왼손 위치"); // 양손 무기는 오른손만
            fixes.Add(handType == EWeaponHandType.TwoHand ? "HolsterPoint: 등에 멜 위치" : handType == EWeaponHandType.OneHand ? "HolsterPoint_R · L: 허리에 찰 위치" : "HolsterPoint · _R · _L: 등 · 허리에 넣을 위치");
        }
        return fixes;
    }

    // Bake 결과 창 — 직접 맞출 항목이 있으면 안내 + 프리팹 열기 (옷은 착용용 프리팹)
    private void ShowBakeResult(string folder, string prefabInfo, bool isNewPrefab, bool isChanged, string fitPath)
    {
        List<string> fixes = GetManualFixList(isNewPrefab || isChanged);
        if (fixes.Count == 0)
        {
            EditorUtility.DisplayDialog("Bake 완료", $"Bake 완료!\n{folder}{prefabInfo}", "확인");
            return;
        }

        string saved   = isNewPrefab ? "프리팹을 만들었습니다." : isChanged ? "프리팹을 변경했습니다." : "Bake를 마쳤습니다.";
        string request = isChanged ? "위치를 확인해 주세요" : "직접 맞춰 주세요";
        string list    = "· " + string.Join("\n· ", fixes);
        if (EditorUtility.DisplayDialog("직접 수정 필요", $"{_prefab.name}\n{saved}\n\n{request}\n{list}\n\nEquip Item Setting으로 넘어가시겠습니까?", "Equip Item Setting으로 이동", "나중에")
            && !Tools_EquipItemSetting.OpenWithPrefab(fitPath))
            AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<GameObject>(fitPath)); // Equip Item Setting 대상이 아니면 프리팹 열기
    }

    #endregion


    // Bake — 프리팹 만들기 · 교체, 원본 이동, 크기 적용 (아이콘은 SaveIcon, 옷 착용용은 Bake 전 몸에 맞추기)
    private void Bake()
    {
        if (_prefab == null || _preview == null || string.IsNullOrEmpty(_fileName)) return; // 실행 전에 창을 닫거나 비움

        // 원본 모델이면 만들 내용 먼저 확인 — 취소 · 불가면 아무 파일도 안 만듦
        bool   createPrefab  = IsModel;
        bool   replacePrefab = IsReplacePrefab;
        bool   resizePrefab  = IsPrefabSizeChanged();
        string prefabPath    = createPrefab ? GetNewPrefabPath() : "";
        string wornFloorPath = GetWornFloorPath();            // 옷 — 착용용을 만들 바닥 프리팹
        bool   buildWorn     = _itemType != EItemType.Armor && NeedsWornBuild(wornFloorPath); // 옷은 모든 종류가 Bake 전에 착용용을 만들고 맞춤
        bool   copyFit       = buildWorn && CanCopyFit(wornFloorPath);
        if (IsWornFitNeeded(wornFloorPath))
        {
            EditorUtility.DisplayDialog("몸에 맞추기 필요", "몸에 맞추기를 먼저 저장해 주세요.\n(Bake 위의 몸에 맞추기 단계)", "확인");
            return;
        }
        if (createPrefab && !ConfirmCreatePrefab()) return;
        if (replacePrefab && !ConfirmExistingPrefab(prefabPath, "메쉬를", "교체")) return;
        if (resizePrefab && !ConfirmResizePrefab()) return;
        if (buildWorn && !ConfirmWornPrefab(wornFloorPath, copyFit)) return;

        // 상의 · 하의 · 겉옷의 입는 용 모델 — 바닥 모델을 옮기기 전에 찾음
        bool   useSeparateWorn = IsSeparateWornType() && _wornModel != null;
        string floorMovePath   = createPrefab ? GetModelMovePath() : ""; // 옮긴 뒤에는 "" — 입는 용 모델 목적지 계산용
        List<string> wornFollow = useSeparateWorn && floorMovePath != "" ? GetModelFollowPaths(_wornModel) : null; // 바닥 모델을 옮기면 같이 쓰던 텍스처가 빠져 그 뒤에 계산하면 노멀 등을 놓침

        // 원본 모델을 타입 폴더로 이동 (이미 그 위치면 그대로)
        if (createPrefab && !MoveModelToItemFolder()) return;

        // 입는 용 모델도 바닥 모델과 같은 폴더로 (그 모델이 쓰는 텍스처 포함, Obj/Item 안에 있으면 그대로)
        string separateWornPath = useSeparateWorn ? AssetDatabase.GetAssetPath(_wornModel) : "";
        if (useSeparateWorn && floorMovePath != "" && !separateWornPath.StartsWith(ObjPath + "/"))
        {
            string separateWornMove = $"{Path.GetDirectoryName(floorMovePath).Replace("\\", "/")}/{ToItemName(Path.GetFileNameWithoutExtension(separateWornPath))}{Path.GetExtension(separateWornPath)}";
            if (!MoveModelToItemFolder(ref _wornModel, separateWornMove, wornFollow)) return;
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(_wornModel), ImportAssetOptions.ForceUpdate); // 바닥 모델이 먼저 데려간 텍스처를 다시 찾음 (옮기기만 하면 빠진 채로 남음)
        }

        // 착용용 모델 — 바닥과 같은 모델 (Blender 옷은 그 안의 뼈 있는 메쉬로 입는 메쉬)
        GameObject wornModel = buildWorn ? (IsModel ? _prefab : GetFloorSourceModel(_prefab)) : null;

        // 원본 모델이면 프리팹 교체 또는 생성
        if (replacePrefab)
        {
            if (!ReplacePrefabMesh()) return;
        }
        else if (createPrefab && !CreateItemPrefab()) return;

        // 입력한 크기를 프리팹에 먼저 적용
        if ((createPrefab || resizePrefab) && !ApplyPrefabSize(replacePrefab)) return; // 교체는 메쉬만 — 손 · 등 기준점 유지

        // 옷 착용용 프리팹 — 바닥 메쉬 크기를 맞춘 뒤
        if (buildWorn && !BuildWornPrefab(wornFloorPath, wornModel, copyFit)) return;

        Debug.Log($"[Tools_ItemMaker] Bake 완료 — {_fileName}");
        RefreshItemLabels(); // 만든 프리팹 상태 바로 표시
        string folder     = SaveFolder;
        string prefabInfo = createPrefab ? $"\n프리팹: {prefabPath}" : "";
        if (!File.Exists($"{folder}/{_fileName}.png")) prefabInfo += "\n아이콘 없음 — 아이콘 만들기로 만들어 주세요";
        if (buildWorn) prefabInfo += $"\n착용용: {GetWornPrefabPath(wornFloorPath)}";
        string fitPath = wornFloorPath != "" && File.Exists(GetWornPrefabPath(wornFloorPath)) ? GetWornPrefabPath(wornFloorPath) : AssetDatabase.GetAssetPath(_prefab); // 옷은 착용용에서 맞춤
        bool fitDone = _itemType == EItemType.Armor; // 옷은 Bake 전에 몸에 맞추기를 저장함 — 직접 수정 안내 없음
        ShowBakeResult(folder, prefabInfo, createPrefab && !replacePrefab && !fitDone, (replacePrefab || resizePrefab || (buildWorn && !copyFit)) && !fitDone, fitPath);
        Repaint();
    }

    // 아이콘 PNG 저장 + Sprite로 임포트 설정 — 미리보기 구도 그대로, 같은 파일이 있으면 덮어쓸지 확인 (취소하면 false)
    private bool SaveIcon()
    {
        if (_prefab == null || _preview == null || string.IsNullOrEmpty(_fileName)) return false; // 실행 전에 창을 닫거나 비움

        string folder = SaveFolder;
        string path   = $"{folder}/{_fileName}.png";
        if (File.Exists(path) && !EditorUtility.DisplayDialog("덮어쓰기", $"{_fileName}.png 파일이 이미 있습니다.\n덮어쓸까요?", "덮어쓰기", "취소"))
            return false;

        // PreviewRenderUtility는 EndStaticPreview에서 알파를 버림
        // → 검은/흰 배경으로 각각 렌더 후 Natural Matte로 알파 역산
        Texture2D onBlack = RenderStatic(Color.black);
        Texture2D onWhite = RenderStatic(Color.white);
        Texture2D result  = ExtractAlpha(onBlack, onWhite);
        DestroyImmediate(onBlack);
        DestroyImmediate(onWhite);

        // 폴더 없으면 생성
        if (!Directory.Exists(folder))
            Directory.CreateDirectory(folder);

        File.WriteAllBytes(path, result.EncodeToPNG());
        DestroyImmediate(result);

        // Refresh 후 Sprite 타입으로 임포트 설정
        AssetDatabase.Refresh();
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType         = TextureImporterType.Sprite;
            importer.spriteImportMode    = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled       = true; // UI에서 축소될 때 부드럽게
            importer.SaveAndReimport();
        }
        else
        {
            Debug.LogWarning($"[Tools_ItemMaker] TextureImporter를 찾지 못했습니다: {path}");
        }

        Debug.Log($"[Tools_ItemMaker] 저장 완료 → {path}");
        RefreshItemLabels(); // 아이콘 상태 바로 표시
        EditorUtility.DisplayDialog("아이콘", $"{_fileName}.png 저장 완료!\n{folder}", "확인");
        Repaint();
        return true;
    }

    // 지정 배경색으로 정적 렌더 후 Texture2D 반환
    private Texture2D RenderStatic(Color bgColor)
    {
        _preview.BeginStaticPreview(new Rect(0, 0, _resolutionX, _resolutionY));
        SetupCamera(_preview);
        _preview.camera.backgroundColor = bgColor; // SetupCamera 이후 덮어씀
        DrawMeshes(_prefab);
        _preview.camera.Render();
        return _preview.EndStaticPreview();
    }

    // Natural Matte: 검은/흰 배경 결과로 정확한 알파·RGB 계산
    private Texture2D ExtractAlpha(Texture2D onBlack, Texture2D onWhite)
    {
        Color[] b      = onBlack.GetPixels();
        Color[] w      = onWhite.GetPixels();
        Color[] output = new Color[b.Length];

        for (int i = 0; i < b.Length; i++)
        {
            // alpha = 1 - 채널별 (흰배경 - 검은배경) 평균
            float alpha = 1f - Mathf.Clamp01((w[i].r - b[i].r + w[i].g - b[i].g + w[i].b - b[i].b) / 3f);

            // 알파가 있으면 프리멀티플라이 제거, 없으면 투명
            output[i] = alpha > 0.001f
                ? new Color(b[i].r / alpha, b[i].g / alpha, b[i].b / alpha, alpha)
                : Color.clear;
        }

        Texture2D result = new Texture2D(_resolutionX, _resolutionY, TextureFormat.RGBA32, false);
        result.SetPixels(output);
        result.Apply();
        return result;
    }


    // 모델 AABB 계산 (프리팹 계층의 MeshFilter 기준)
    private Bounds GetMeshBounds(GameObject prefab) => CalculateMeshBounds(prefab, GetDrawBaseMatrix(prefab));

    // 기준 행렬을 적용한 모델 AABB — Equip Item Setting 크기 계산과 공용
    public static Bounds CalculateMeshBounds(GameObject prefab, Matrix4x4 baseMatrix)
    {
        bool   first = true;
        Bounds b     = new Bounds();

        foreach ((Mesh mesh, Renderer renderer) in GetDrawMeshes(prefab))
        {
            Bounds world = TransformBounds(mesh.bounds, baseMatrix * renderer.transform.localToWorldMatrix);
            if (first) { b = world; first = false; }
            else        b.Encapsulate(world);
        }

        return first ? new Bounds(Vector3.zero, Vector3.one) : b;
    }

    // 그리고 잴 메쉬 — 뼈 없는 메쉬, 없으면 뼈 있는 메쉬 (Blender 한 모델 옷 — 바닥용도 그 메쉬로 만듦)
    private static List<(Mesh mesh, Renderer renderer)> GetDrawMeshes(GameObject prefab)
    {
        List<(Mesh, Renderer)> list = new List<(Mesh, Renderer)>();
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>())
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh != null && mr != null) list.Add((mf.sharedMesh, mr));
        }
        if (list.Exists(item => !IsTPoseMesh(item.Item2.transform))) list.RemoveAll(item => IsTPoseMesh(item.Item2.transform)); // 기본 자세가 있으면 T자 메쉬(착용용 모양)는 빼고 그림 · 잼
        if (list.Count > 0) return list;

        foreach (SkinnedMeshRenderer skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin.sharedMesh != null) list.Add((skin.sharedMesh, skin));
        return list;
    }

    // 로컬 Bounds → 월드 Bounds 변환 (8개 꼭짓점 변환 후 재계산)
    private static Bounds TransformBounds(Bounds local, Matrix4x4 m)
    {
        Vector3 c = local.center;
        Vector3 e = local.extents;

        Vector3[] corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            corners[i] = m.MultiplyPoint3x4(c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z));
        }

        Bounds result = new Bounds(corners[0], Vector3.zero);
        for (int i = 1; i < 8; i++) result.Encapsulate(corners[i]);
        return result;
    }

    // 모델 크기에 맞게 카메라 거리 자동 계산
    private void AutoFitDistance()
    {
        if (_prefab == null) return;
        Bounds b    = GetMeshBounds(_prefab);
        float  size = b.size.magnitude;
        _distance = size / (2f * Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad)) * 1.2f;
        Repaint();
    }
}
