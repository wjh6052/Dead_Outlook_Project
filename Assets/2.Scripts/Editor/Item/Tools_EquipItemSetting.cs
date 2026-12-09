using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum EArmorViewPose // 옷 착용 결과 확인 자세
{
    TPose,       // T 포즈
    Crouch,      // 앉기
    TwoHandIdle, // 양손 무기 대기
    TwoHandAim,  // 양손 무기 우클릭
}

// 장착 맞춤 툴 — 가방 · 조끼 · 무기 · 옷을 캐릭터 몸에 맞춰 프리팹에 위치 · 회전 저장
// Tools > Dead Outlook > Equip Item Setting 에서 열기
public class Tools_EquipItemSetting : EditorWindow
{
    private const string ItemPrefabPath      = "Assets/Resources/Prefab/Item";              // 아이템 프리팹 폴더 (하위 폴더 이름 = 아이템 타입)
    private const string PlayerScenePath    = "Assets/0.Scene/Core/Player_Scene.unity";    // 캐릭터가 있는 씬
    private const string TPoseModelPath     = "Assets/1.Assets/Player/Mannequin_GPT/Mannequin_GPT.fbx"; // T 포즈 기준 모델 (휴머노이드 조정 자세)
    private const string StandPoseClipPath      = "Assets/3.Animation/Player/Base Layer/Idle.FBX"; // 무기 전용 대기가 없을 때 서 있는 자세 클립
    private const string PlayerControllerPath   = "Assets/3.Animation/Player/AC_Player_Overlay.controller"; // 무기별 자세 · 공격 상태를 찾을 컨트롤러 (CAS 상체 오버레이)

    private const string ArmorSocketName = "마네킹 원점"; // 옷이 붙는 위치 표시
    private const float  MinSizeRatio      = 0.25f; // 크기 슬라이더 최소 비율
    private const float  MinArmorSizeRatio = 0.05f; // 옷 크기 슬라이더 최소 비율 (원본이 약 1.9m)
    private const int    MaxWornVertices   = 200000; // 입는 메쉬로 만들 수 있는 최대 정점 수
    private const string ArmorFitHelp      = "옷의 크기와 위치를 대략 맞춰 어깨·소매·허리·다리를 마네킹의 해당 부위에 놓으세요. '착용 결과 보기'에서 옷 폭이 몸에 맞춰집니다. 저장된 옷은 게임에서 플레이어 모델을 바꿀 때도 다시 맞춰집니다.";

    private static readonly string[] ArmorPreviewLabels = { "대기", "걷기", "뛰기", "앉기", "앉아서 걷기", "양손 무기 공격" }; // 옷 동작 미리보기 이름
    private static readonly string[] ArmorPreviewPaths =
    {
        "Assets/3.Animation/Player/Base Layer/Idle.FBX",
        "Assets/3.Animation/Player/Base Layer/StrafeWalk/StrafeWalk_F.fbx",
        "Assets/3.Animation/Player/Base Layer/StrafeJog/StrafeJog_F.fbx",
        "Assets/3.Animation/Player/Base Layer/Crouch/Crouch_Idle.fbx",
        "Assets/3.Animation/Player/Base Layer/Crouch/CrouchWalk/CrouchWalk_F.fbx",
        "Assets/3.Animation/Player/Upper Body/Weapon/TwoHand/Attack_TwoHand_GPT.anim",
    }; // 옷 동작 미리보기 클립

    private const int    ArmorStandClip  = 0; // 옷 동작 목록의 대기 번호
    private const int    ArmorCrouchClip = 3; // 옷 동작 목록의 앉기 번호
    private const string UpperClipFolder = "/Upper Body/"; // 상체 전용 클립 폴더

    private static readonly string[] ArmorViewPoseLabels = { "T 포즈", "앉기", "양손 무기 대기", "양손 무기 우클릭" }; // 착용 결과 확인 자세 이름
    private static readonly HumanBodyBones[] LowerBodyBones =
    {
        HumanBodyBones.Hips,
        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
        HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
    }; // 상체 클립이 건드리지 않는 하체 뼈

    private static readonly EItemType[] FitItemTypes = { EItemType.WeaponMelee, EItemType.Container, EItemType.Armor }; // 드롭다운에 보여줄 시트

    public static System.Action ArmorFitGUI; // 옷 맞춤 화면의 추가 설정 (ArmorFit 폴더에서 등록, 없어도 동작)
    public static System.Func<Transform, SkinnedMeshRenderer, EArmorType, EquipItem_Armor, IArmorBoneFit> ArmorBoneFitCreator; // 옷 본 맞춤 생성 (ArmorFit 폴더에서 등록, 없어도 동작)

    [SerializeField] private int SelectedTypeIndex; // 선택한 시트 번호
    [SerializeField] private EWeaponHandType SelectedHandType; // 선택한 무기 손 타입
    [SerializeField] private EArmorType SelectedArmorType; // 선택한 옷 종류
    private readonly List<string> PrefabPaths = new List<string>(); // 선택 가능한 프리팹 경로
    private readonly Dictionary<string, EWeaponHandType> HandTypes = new Dictionary<string, EWeaponHandType>(); // 프리팹 경로별 시트 HandType
    private readonly Dictionary<string, string> MeleeTypes = new Dictionary<string, string>(); // 프리팹 경로별 시트 WeaponMeleeType
    private readonly Dictionary<string, string> ArmorTypes = new Dictionary<string, string>(); // 프리팹 경로별 시트 ArmorType
    private int           SelectedIndex; // 선택한 프리팹 번호
    [SerializeField] private EEquipFitPose SelectedPose; // 선택한 자세

    private EquipItemSettingStage PreviewStage; // 공격 미리보기 중인 화면
    private AnimationClip    PreviewClip;  // 재생 중인 공격 클립
    private float            PreviewTime;      // 클립의 현재 재생 위치 (초)
    private double           PreviewLastTick;  // 직전 갱신 시각
    private bool             IsPreviewPaused;  // 일시정지 중인지
    [SerializeField] private float PreviewSpeed = 1f; // 재생 속도 배율
    [SerializeField] private int SelectedArmorClip; // 선택한 옷 동작
    [SerializeField] private bool IsArmSymmetric = true; // 팔 맞춤 좌우 대칭

    private GameObject PreviewWornObject;     // 옷 미리보기용 입는 메쉬 오브젝트
    private Mesh       PreviewWornMesh;       // 옷 미리보기용 임시 메쉬
    private ArmorClothCollision PreviewClothCollision; // 현재 프레임에서 옷과 몸의 충돌
    private Renderer   PreviewHiddenRenderer; // 미리보기 동안 끈 옷 메쉬
    private bool       IsWornView;            // 착용 결과 보기 중인지
    private bool       PreviewDirty;          // 착용 결과 보기 중 바꾼 값이 있음 — 손을 떼고 잠시 뒤 다시 만듦
    private double     PreviewEditTime;       // 마지막으로 값을 바꾸거나 끈 시각
    private const double PreviewRebuildDelay = 0.5; // 값을 바꾼 뒤 착용 결과를 다시 만들기까지 기다리는 시간 (초)
    [SerializeField] private EArmorViewPose SelectedArmorPose; // 착용 결과 확인 자세
    private bool ShowFitClearance; // 세부 간격 편집 표시
    [SerializeField, Tooltip("현재 자세의 마네킹 윤곽을 옷 너머로 표시합니다.")] private bool ShowBodyOutline;
    [SerializeField, Tooltip("양손 무기의 왼손을 게임처럼 GripPoint_L에 붙여 표시합니다.")] private bool ShowLeftGripIk = true;
    private readonly Renderer[] OutlineBody = new Renderer[1]; // 옷 맞춤 씬의 몸 렌더러
    [SerializeField] private float SkinClipGap; // Blender 옷 뚫림 수정 간격 (mm, 0이면 안 함)
    [SerializeField] private float SkinHideDistance; // Blender 옷 몸 숨기기 거리 (cm, 0이면 안 함)
    private SkinnedMeshRenderer PreviewBody;         // 몸 숨기기 미리보기 중인 몸
    private Mesh                PreviewBodyOriginal; // 미리보기 전 몸 메쉬
    private Mesh                PreviewBodyMesh;     // 미리보기용 숨긴 몸 메쉬
    private float IkPreviewSignature = float.NaN; // 손 IK 미리보기 — 마지막으로 맞춘 상태 값 (그립 · 소켓 · 손이 바뀌면 달라짐)
    private AnimationClip CachedStandClip;    // 상체 클립 아래에 깔 서 있는 자세


    [MenuItem("Tools/Dead Outlook/아이템/아이템 몸에 맞추기")]
    public static void Open()
    {
        GetWindow<Tools_EquipItemSetting>("아이템 몸에 맞추기");
    }

    // 프리팹을 선택한 상태로 창 열기 — 맞출 수 없는 프리팹이면 false (옷 바닥 프리팹은 착용용으로, startFit: 몸 위치 · T자로 맞춤 화면까지 열기)
    public static bool OpenWithPrefab(string prefabPath, bool startFit = false)
    {
        prefabPath = GetWornPath(prefabPath);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null || !IsFitItem(prefab)) return false;

        int typeIndex = System.Array.FindIndex(FitItemTypes, type => prefabPath.StartsWith($"{ItemPrefabPath}/{type}/"));
        if (typeIndex < 0) return false; // 드롭다운에 없는 시트

        Tools_EquipItemSetting window = GetWindow<Tools_EquipItemSetting>("아이템 몸에 맞추기");
        window.SelectedTypeIndex = typeIndex;
        window.LoadHandTypes();
        if (window.HandTypes.TryGetValue(prefabPath, out EWeaponHandType handType)) window.SelectedHandType = handType;
        window.LoadArmorTypes();
        if (window.ArmorTypes.TryGetValue(prefabPath, out string armorTypeName) && System.Enum.TryParse(armorTypeName, out EArmorType armorType)) window.SelectedArmorType = armorType;
        window.LoadPrefabList();

        int index = window.PrefabPaths.IndexOf(prefabPath);
        if (index < 0) return false;

        window.SelectedIndex = index;
        window.Focus();
        window.Repaint();
        if (startFit) EditorApplication.delayCall += () => window.StartFit(prefabPath, EEquipFitMode.Body, EEquipFitPose.TPose); // "몸에 맞추기" 버튼과 같음
        return true;
    }

    private void OnEnable()
    {
        LoadPrefabList();
        SceneView.duringSceneGui += DrawBodyOutline;
        SceneView.duringSceneGui += UpdateLeftGripPreview;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DrawBodyOutline;
        SceneView.duringSceneGui -= UpdateLeftGripPreview;
        StopAttackPreview();
    }

    private void OnFocus()
    {
        LoadPrefabList();
    }

    private void OnInspectorUpdate()
    {
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("아이템 몸에 맞추기", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        if (StageUtility.GetCurrentStage() is EquipItemSettingStage stage) DrawFitting(stage);
        else DrawItemSelect();
    }


    // 아이템 선택 화면
    private void DrawItemSelect()
    {
        // 지워진 프리팹이 있으면 그리기 전에 목록 갱신 — Layout과 Repaint의 칸 수를 맞춤
        if (Event.current.type == EventType.Layout && PrefabPaths.Exists(path => AssetDatabase.LoadAssetAtPath<GameObject>(path) == null))
            LoadPrefabList();

        string[] sheetNames = System.Array.ConvertAll(FitItemTypes, type => $"Item{type}_Sheet");
        int typeIndex = EditorGUILayout.Popup("시트", SelectedTypeIndex, sheetNames);
        if (typeIndex != SelectedTypeIndex)
        {
            SelectedTypeIndex = typeIndex;
            SelectedIndex = 0;
            LoadPrefabList();
        }

        if (IsWeaponSheet())
        {
            EWeaponHandType handType = (EWeaponHandType)EditorGUILayout.Popup("무기 종류", (int)SelectedHandType, new[] { "한손 무기", "양손 무기" });
            if (handType != SelectedHandType)
            {
                SelectedHandType = handType;
                SelectedIndex = 0;
                LoadPrefabList();
            }
        }

        if (IsArmorSheet())
        {
            EArmorType armorType = (EArmorType)EditorGUILayout.EnumPopup("옷 종류", SelectedArmorType);
            if (armorType != SelectedArmorType)
            {
                SelectedArmorType = armorType;
                SelectedIndex = 0;
                LoadPrefabList();
            }
        }

        if (PrefabPaths.Count == 0)
        {
            EditorGUILayout.HelpBox("이 시트에 맞출 수 있는 프리팹이 없습니다.", MessageType.Info);
            return;
        }

        string[] names = new string[PrefabPaths.Count];
        for (int i = 0; i < names.Length; i++)
            names[i] = Path.GetFileNameWithoutExtension(PrefabPaths[i]) + (IsFitComplete(PrefabPaths[i]) ? " ✓" : ""); // 필요한 위치를 다 맞췄으면 체크

        SelectedIndex = EditorGUILayout.Popup("아이템", Mathf.Clamp(SelectedIndex, 0, names.Length - 1), names);

        string     prefabPath = PrefabPaths[SelectedIndex];
        GameObject prefab     = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) // 창을 연 사이 프리팹이 옮겨지거나 삭제됨 — 다음 Layout에서 목록 다시 읽기
        {
            Repaint();
            return;
        }
        bool       hasMesh    = GetMeshChild(prefab.transform) != null;

        EEquipFitMode mode = GetFitModes(prefabPath, prefab)[0]; // 처음에는 오른손 (가방 · 조끼는 몸)
        DrawPoseSettings(prefabPath, null);

        if (!hasMesh)
            EditorGUILayout.HelpBox("메쉬가 없거나 끊어졌습니다. 아이템 메이커에서 다시 Bake해 주세요.", MessageType.Warning);

        using (new EditorGUI.DisabledScope(!hasMesh))
        {
            if (GUILayout.Button("몸에 맞추기", GUILayout.Height(30)))
            {
                EEquipFitPose pose = SelectedPose;
                EditorApplication.delayCall += () => StartFit(prefabPath, mode, pose);
            }
        }
    }

    // 자세 드롭다운 — 무기 종류에 맞는 클립 (맞추는 중이면 바로 적용)
    private void DrawPoseSettings(string prefabPath, EquipItemSettingStage stage)
    {
        List<EEquipFitPose> poses = GetFitPoses(prefabPath);
        if (!poses.Contains(SelectedPose)) SelectedPose = EEquipFitPose.TPose;

        string[] labels = poses.ConvertAll(pose => GetPoseLabel(pose, prefabPath)).ToArray();

        EditorGUI.BeginChangeCheck();
        SelectedPose = poses[EditorGUILayout.Popup("자세", poses.IndexOf(SelectedPose), labels)];

        if (EditorGUI.EndChangeCheck() && stage != null)
        {
            StopAttackPreview();
            ApplyPose(stage.Character, stage.OriginalModel, SelectedPose, stage.PrefabPath);
            SceneView.RepaintAll();
        }
    }

    // 아이템별 자세 목록 — 우클릭은 무기만, 옷은 T 포즈만
    private List<EEquipFitPose> GetFitPoses(string prefabPath)
    {
        if (IsArmorPrefab(prefabPath)) return new List<EEquipFitPose> { EEquipFitPose.TPose };

        List<EEquipFitPose> poses = new List<EEquipFitPose> { EEquipFitPose.TPose, EEquipFitPose.Stand };
        if (GetPoseClip(EEquipFitPose.Aim, prefabPath) != null) poses.Add(EEquipFitPose.Aim);
        return poses;
    }

    // 자세 글자 — 실제로 나오는 클립 이름 포함
    private string GetPoseLabel(EEquipFitPose pose, string prefabPath)
    {
        AnimationClip clip = GetPoseClip(pose, prefabPath);
        switch (pose)
        {
            case EEquipFitPose.Stand: return $"서 있는 포즈 ({(clip != null ? clip.name : "없음")})";
            case EEquipFitPose.Aim:   return $"우클릭 포즈 ({(clip != null ? clip.name : "없음")})";
            default:                  return "T 포즈";
        }
    }

    // 자세의 클립 — 게임과 같은 {무기}_Idle · {무기}_Aim 상태에서 찾음, T 포즈는 null
    private AnimationClip GetPoseClip(EEquipFitPose pose, string prefabPath)
    {
        if (pose == EEquipFitPose.TPose) return null;

        bool hasMelee = MeleeTypes.TryGetValue(prefabPath, out string meleeType);
        if (pose == EEquipFitPose.Aim) return hasMelee ? FindUpperClip($"{meleeType}_Aim") : null;

        AnimationClip weaponIdle = hasMelee ? FindUpperClip($"{meleeType}_Idle") : null;
        if (weaponIdle != null) return weaponIdle;

        string clipName = Path.GetFileNameWithoutExtension(StandPoseClipPath);
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(StandPoseClipPath))
            if (asset is AnimationClip clip && clip.name == clipName) return clip;
        return null;
    }

    // AC_Player_Overlay 상체 레이어에서 상태 이름으로 클립 찾기 — 없으면 null
    private AnimationClip FindUpperClip(string stateName)
    {
        UnityEditor.Animations.AnimatorController controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(PlayerControllerPath);
        if (controller == null) return null;

        return FindClipInMachine(controller.layers[(int)EOverlayLayer.Upper].stateMachine, stateName);
    }

    // 상태 머신과 그 안의 묶음까지 이름으로 클립 찾기
    private AnimationClip FindClipInMachine(UnityEditor.Animations.AnimatorStateMachine machine, string stateName)
    {
        foreach (UnityEditor.Animations.ChildAnimatorState child in machine.states)
            if (child.state.name == stateName) return child.state.motion as AnimationClip;

        foreach (UnityEditor.Animations.ChildAnimatorStateMachine sub in machine.stateMachines)
        {
            AnimationClip clip = FindClipInMachine(sub.stateMachine, stateName);
            if (clip != null) return clip;
        }
        return null;
    }

    // 맞추는 중 화면
    private void DrawFitting(EquipItemSettingStage stage)
    {
        if (stage.BoneFit != null) { DrawColliderFitting(stage); return; }

        EditorGUILayout.LabelField("아이템", Path.GetFileNameWithoutExtension(stage.PrefabPath));
        DrawSizeSettings(stage);
        DrawFitModeSelect(stage);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(stage.PrefabPath);
        EditorGUILayout.LabelField("장착 소켓", GetSocketName(prefab, stage.FitMode));
        bool isArmor = IsArmorPrefab(stage.PrefabPath);
        EditorGUILayout.LabelField("저장 위치", isArmor ? "입는 메쉬 (WornMesh_)" : stage.FitMode == EEquipFitMode.Body ? "메쉬 위치 · 회전" : GetPointName(stage.FitMode));

        DrawPoseSettings(stage.PrefabPath, stage);
        DrawAttackPreview(stage);
        DrawLeftGripIkToggle(stage);
        if (isArmor)
        {
            if (stage.BoneFit != null) stage.BoneFit.DrawGUI();
            else
            {
                DrawArmPose(stage);
                ArmorFitGUI?.Invoke();
            }
            DrawArmorPreview(stage);
        }
        EditorGUILayout.HelpBox(isArmor ? ArmorFitHelp : GetFitHelp(stage.FitMode), MessageType.Info);

        if (GUILayout.Button("대상 다시 선택")) SelectFitTarget(stage);

        EditorGUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("저장", GUILayout.Height(30)))
            EditorApplication.delayCall += () => SaveFit(stage);
        if (GUILayout.Button("취소", GUILayout.Height(30)))
            EditorApplication.delayCall += CancelFit;
        GUILayout.EndHorizontal();
    }

    // 옷 배치와 자동 맞춤을 한 화면에서 확인한다.
    private void DrawColliderFitting(EquipItemSettingStage stage)
    {
        EditorGUILayout.LabelField("옷", Path.GetFileNameWithoutExtension(stage.PrefabPath));
        EditorGUILayout.HelpBox("옷을 마네킹에 대략 맞춰 놓으세요. 자동 맞춤에서 부위별 크기와 관절 가중치를 함께 계산합니다.", MessageType.None);
        EditorGUI.BeginChangeCheck();
        using (new EditorGUI.DisabledScope(IsWornView && !CanEditWornView())) // 착용 결과 보기 중에도 T 포즈 · 정지 상태면 수정
        {
            if (GUILayout.Button("옷 선택 · 배치")) SelectFitTarget(stage);
            DrawArmorSizeSettings(stage);
            stage.BoneFit.DrawGUI();
            ShowFitClearance = EditorGUILayout.Foldout(ShowFitClearance, "피부 간격과 가림", true);
            if (ShowFitClearance)
            {
                SkinClipGap = EditorGUILayout.Slider("피부 간격 (mm)", SkinClipGap, 0f, 15f);
                SkinHideDistance = EditorGUILayout.Slider("몸 숨김 거리 (cm)", SkinHideDistance, 0f, 10f);
            }
        }
        if (EditorGUI.EndChangeCheck() && IsWornView) // 바꾼 값은 손을 뗀 뒤 착용 결과에 반영
        {
            PreviewDirty    = true;
            PreviewEditTime = EditorApplication.timeSinceStartup;
        }
        DrawArmorPreview(stage);

        EditorGUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("저장", GUILayout.Height(30)))
            EditorApplication.delayCall += () => SaveFit(stage);
        if (GUILayout.Button("취소", GUILayout.Height(30)))
            EditorApplication.delayCall += CancelFit;
        GUILayout.EndHorizontal();
    }

    // 크기 슬라이더 — 가장 긴 변 (cm), 비율이 찌그러지지 않도록 스케일 도구는 이동 도구로 전환
    private void DrawSizeSettings(EquipItemSettingStage stage)
    {
        bool isFitSelected = stage.BoneFit != null && stage.BoneFit.IsFitTransform(Selection.activeTransform); // 본 · 추가 박스는 범위 크기를 스케일로 조절
        if (Tools.current == Tool.Scale && !isFitSelected) Tools.current = Tool.Move;
        if (IsArmorPrefab(stage.PrefabPath))
        {
            DrawArmorSizeSettings(stage);
            return;
        }

        float baseSize = stage.BaseSize;
        EditorGUI.BeginChangeCheck();
        float minRatio = IsArmorPrefab(stage.PrefabPath) ? MinArmorSizeRatio : MinSizeRatio;
        float size = EditorGUILayout.Slider("크기 (cm)", baseSize * stage.SizeRatio, Mathf.Max(0.1f, baseSize * minRatio), baseSize * 3f);
        if (!EditorGUI.EndChangeCheck()) return;

        size = Mathf.Round(size * 10f) / 10f;
        stage.ApplySizeRatio(Mathf.Abs(size - baseSize) < 0.05f ? 1f : size / baseSize); // 원래 크기로 돌리면 변경 없음
        SceneView.RepaintAll();
    }

    // 옷 크기 — 전체 · 양옆 · 높이 · 앞뒤 (cm), 동작 미리보기 · 착용 결과 중에는 잠금
    private void DrawArmorSizeSettings(EquipItemSettingStage stage)
    {
        using (new EditorGUI.DisabledScope(PreviewStage == stage))
        {
            Vector3 size        = stage.GetArmorSize();
            Vector3 baseSize    = stage.GetArmorBaseSize();
            float   longest     = Mathf.Max(0.01f, Mathf.Max(size.x, size.y, size.z));
            float   baseLongest = Mathf.Max(0.01f, Mathf.Max(baseSize.x, baseSize.y, baseSize.z));

            GUILayout.Label("크기", EditorStyles.boldLabel);
            float   total = DrawArmorSizeSlider("전체 (cm)", longest, baseLongest);
            Vector3 next  = new Vector3(DrawArmorSizeSlider("양옆 (cm)", size.x, baseSize.x),
                                        DrawArmorSizeSlider("높이 (cm)", size.y, baseSize.y),
                                        DrawArmorSizeSlider("앞뒤 (cm)", size.z, baseSize.z));

            if (total != longest) next = size * (total / longest); // 전체는 비율 유지
            if (GUILayout.Button("크기 초기화")) next = baseSize;

            if (next != size)
            {
                stage.ApplyArmorSize(next);
                SceneView.RepaintAll();
            }
        }
    }

    // 옷 크기 슬라이더 한 줄 — 움직이지 않으면 값 그대로
    private float DrawArmorSizeSlider(string label, float value, float baseValue)
    {
        EditorGUI.BeginChangeCheck();
        float next = EditorGUILayout.Slider(label, value, Mathf.Max(0.1f, baseValue * MinArmorSizeRatio), baseValue * 3f);
        if (!EditorGUI.EndChangeCheck()) return value;

        next = Mathf.Round(next * 10f) / 10f;
        return Mathf.Abs(next - baseValue) < 0.05f ? baseValue : next; // 원래 크기로 돌리면 변경 없음
    }

    // 공격 미리보기 버튼 — 무기 종류별 공격을 손 위치에서 재생
    private void DrawAttackPreview(EquipItemSettingStage stage)
    {
        if (stage.FitMode == EEquipFitMode.Body) return;

        EditorGUILayout.Space(4);
        GUILayout.Label("공격 미리보기", EditorStyles.boldLabel);

        bool          isPlaying = PreviewStage == stage && PreviewClip != null;
        AnimationClip clip      = GetAttackClip(stage);
        string        label     = isPlaying ? "정지"
                                : clip != null ? $"{GetAttackLabel(stage.PrefabPath)} 재생 ({clip.name})"
                                : IsHolsterFitMode(stage.FitMode) ? "손 위치에서 재생할 수 있습니다" : "공격 애니메이션 없음";

        using (new EditorGUI.DisabledScope(!isPlaying && clip == null))
        {
            PreviewSpeed = EditorGUILayout.Slider("재생 속도", PreviewSpeed, 0.1f, 2f);

            if (!isPlaying)
            {
                if (GUILayout.Button(label, GUILayout.Height(26))) StartAttackPreview(stage, clip);
                return;
            }

            DrawPlayingControls(label);
        }
    }

    // 재생 중 조작 — 프레임 · 일시정지 · 정지
    private void DrawPlayingControls(string stopLabel, bool manualOnly = false)
    {
        int frame     = Mathf.RoundToInt(PreviewTime * PreviewClip.frameRate);
        int lastFrame = Mathf.RoundToInt(PreviewClip.length * PreviewClip.frameRate);
        EditorGUI.BeginChangeCheck();
        int selectedFrame = EditorGUILayout.IntSlider("프레임", frame, 0, lastFrame);
        if (EditorGUI.EndChangeCheck()) SetPreviewFrame(selectedFrame);

        GUILayout.BeginHorizontal();
        if (!manualOnly && GUILayout.Button(IsPreviewPaused ? "계속" : "일시정지", GUILayout.Height(26))) IsPreviewPaused = !IsPreviewPaused;
        if (GUILayout.Button(stopLabel, GUILayout.Height(26))) EditorApplication.delayCall += StopAttackPreview;
        GUILayout.EndHorizontal();
    }

    // 팔 맞춤 — 소매가 있는 상의 · 겉옷만, 마네킹 팔을 소매 방향으로 돌림
    private void DrawArmPose(EquipItemSettingStage stage)
    {
        if (stage.ArmPose == null || !stage.ArmPose.IsValid) return;
        if (!ArmorTypes.TryGetValue(stage.PrefabPath, out string armorType)
            || (armorType != nameof(EArmorType.Outer) && armorType != nameof(EArmorType.Top))) return;

        EditorGUILayout.Space(4);
        GUILayout.Label("팔 맞춤", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(PreviewStage == stage)) // 동작 미리보기 · 착용 결과 중에는 잠금
        {
            FArmorArmPose left  = stage.ArmPose.Left;
            FArmorArmPose right = stage.ArmPose.Right;

            EditorGUI.BeginChangeCheck();
            IsArmSymmetric = EditorGUILayout.Toggle("좌우 대칭", IsArmSymmetric);
            if (IsArmSymmetric)
            {
                left  = DrawArmSliders(left);
                right = left;
            }
            else
            {
                GUILayout.Label("왼팔");
                left = DrawArmSliders(left);
                GUILayout.Label("오른팔");
                right = DrawArmSliders(right);
            }

            if (EditorGUI.EndChangeCheck())
            {
                stage.ArmPose.Set(left, right);
                SceneView.RepaintAll();
            }
        }
    }

    // 한쪽 팔 슬라이더
    private FArmorArmPose DrawArmSliders(FArmorArmPose pose)
    {
        pose.ShoulderDown    = EditorGUILayout.Slider("어깨 내림", pose.ShoulderDown, 0f, ArmorArmPose.MaxShoulderDown);
        pose.ShoulderForward = EditorGUILayout.Slider("어깨 앞뒤", pose.ShoulderForward, -ArmorArmPose.MaxShoulderForward, ArmorArmPose.MaxShoulderForward);
        pose.ElbowBend       = EditorGUILayout.Slider("팔꿈치 굽힘", pose.ElbowBend, 0f, ArmorArmPose.MaxElbowBend);
        return pose;
    }

    // 옷 동작 미리보기 — 지금 맞춘 위치로 임시 웨이트를 만들어 반복 재생
    private void DrawArmorPreview(EquipItemSettingStage stage)
    {
        EditorGUILayout.Space(4);
        EditorGUI.BeginChangeCheck();
        ShowBodyOutline = EditorGUILayout.ToggleLeft(new GUIContent("마네킹 윤곽 표시 (Show Body Outline)", "옷에 가려진 몸의 현재 실루엣을 씬 뷰에 표시합니다."), ShowBodyOutline);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();

        if (GUILayout.Button(IsWornView ? "옷 배치로 돌아가기" : "자동 맞춤 · 미리보기", GUILayout.Height(26)))
            EditorApplication.delayCall += () => ToggleWornView(stage);

        using (new EditorGUI.DisabledScope(PreviewStage == stage && PreviewClip != null)) // 동작 재생 중에는 잠금
        {
            EditorGUI.BeginChangeCheck();
            SelectedArmorPose = (EArmorViewPose)EditorGUILayout.Popup("확인 자세", (int)SelectedArmorPose, ArmorViewPoseLabels);
            if (EditorGUI.EndChangeCheck() && IsWornView) ApplyArmorViewPose(stage);

            // 다른 캐릭터 몸으로 확인 — 미리보기 중이면 다시 만들고, 꺼져 있으면 켬 (마네킹은 숨김)
            if (ArmorPreviewBody.DrawPopup())
            {
                if (IsWornView) EditorApplication.delayCall += () => { ToggleWornView(stage); ToggleWornView(stage); };
                else if (ArmorPreviewBody.IsOtherBody) EditorApplication.delayCall += () => ToggleWornView(stage);
            }
        }

        EditorGUILayout.Space(4);
        GUILayout.Label("동작 미리보기", EditorStyles.boldLabel);

        bool isPlaying = PreviewStage == stage && PreviewClip != null;
        using (new EditorGUI.DisabledScope(isPlaying))
            SelectedArmorClip = EditorGUILayout.Popup("동작", Mathf.Clamp(SelectedArmorClip, 0, ArmorPreviewLabels.Length - 1), ArmorPreviewLabels);

        AnimationClip clip = LoadArmorPreviewClip(SelectedArmorClip);
        using (new EditorGUI.DisabledScope(!isPlaying && clip == null))
        {
            if (!isPlaying)
            {
                string label = clip != null ? $"{ArmorPreviewLabels[SelectedArmorClip]} 프레임 보기 ({clip.name})" : "애니메이션 없음";
                if (GUILayout.Button(label, GUILayout.Height(26))) EditorApplication.delayCall += () => StartArmorPreview(stage, clip);
                return;
            }

            DrawPlayingControls("프레임 보기 종료", true);
        }
    }

    private void DrawBodyOutline(SceneView view)
    {
        if (!ShowBodyOutline || Event.current.type != EventType.Repaint || !(StageUtility.GetCurrentStage() is EquipItemSettingStage stage)
            || stage.Character == null || !IsArmorPrefab(stage.PrefabPath) || view.camera.scene != stage.scene) return;

        if (ArmorPreviewBody.Body != null) // 다른 캐릭터 몸으로 확인 중이면 그 몸의 윤곽 (몸 숨기기 없음)
        {
            Handles.DrawOutline(new Renderer[] { ArmorPreviewBody.Body }, new Color(0.1f, 1f, 0.75f), 0f);
            return;
        }

        var body = OutlineBody[0] as SkinnedMeshRenderer;
        if (body == null || body.gameObject.scene != stage.scene)
        {
            body = GetBodySkin(stage, false);
            OutlineBody[0] = body;
        }
        if (body == null) return;

        Mesh visibleMesh = body.sharedMesh;
        bool useFullBody = body == PreviewBody && PreviewBodyOriginal != null && visibleMesh == PreviewBodyMesh;
        try
        {
            if (useFullBody) body.sharedMesh = PreviewBodyOriginal; // 옷 안에 가린 피부까지 윤곽에 포함
            Handles.DrawOutline(OutlineBody, new Color(0.1f, 1f, 0.75f), 0f);
        }
        finally
        {
            if (useFullBody) body.sharedMesh = visibleMesh;
        }
    }

    // 옷 동작 클립 불러오기 — 없으면 null
    private AnimationClip LoadArmorPreviewClip(int index)
    {
        string path     = ArmorPreviewPaths[index];
        string clipName = Path.GetFileNameWithoutExtension(path);
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip && clip.name == clipName) return clip;
        return null;
    }

    // 옷 동작 미리보기 시작 — 옷 메쉬를 끄고 임시 입는 메쉬 표시
    private void StartArmorPreview(EquipItemSettingStage stage, AnimationClip clip)
    {
        if (stage == null || StageUtility.GetCurrentStage() != stage) return;
        StopAttackPreview();

        if (!ShowWornMesh(stage)) return;
        PreviewStage = stage;
        PreviewClip = clip;
        SetPreviewFrame(0);
        EditorApplication.update += WatchWornView;
    }

    // 착용 결과 보기 켜기 · 끄기 — T 포즈 마네킹에 게임과 같은 입는 메쉬 표시
    private void ToggleWornView(EquipItemSettingStage stage)
    {
        if (stage == null || StageUtility.GetCurrentStage() != stage) return;

        bool turnOn = !IsWornView;
        StopAttackPreview();
        if (!turnOn || !ShowWornMesh(stage)) return;

        IsWornView   = true;
        PreviewStage = stage;
        Selection.activeObject = null; // 보는 동안 옷이 움직이지 않게
        EditorApplication.update += WatchWornView;
        ApplyArmorViewPose(stage);
        SceneView.RepaintAll();
        Repaint();
    }

    // 착용 결과를 보다가 화면이 닫히면 정리
    private void WatchWornView()
    {
        if (PreviewStage == null || StageUtility.GetCurrentStage() != PreviewStage) { StopAttackPreview(); return; }

        // 정지 상태면 패널 값 수정 허용 (Scene 뷰 끌기 · 몸을 재는 버튼은 T 포즈에서만), 바꾼 뒤 손을 떼고 잠시 지나면 착용 결과 다시 만들기
        bool editable = CanEditWornView();
        PreviewStage.BoneFit?.SetPreviewEditable(editable, SelectedArmorPose == EArmorViewPose.TPose);
        if (!editable) return;

        double now = EditorApplication.timeSinceStartup;
        if (GUIUtility.hotControl != 0) { PreviewEditTime = now; return; } // 끌거나 입력하는 중
        bool changed = PreviewDirty || (PreviewStage.BoneFit != null && !PreviewStage.BoneFit.CanSave); // 본을 바꾸면 저장된 계산과 달라짐
        if (changed && now - PreviewEditTime >= PreviewRebuildDelay) RebuildWornView(PreviewStage);
    }

    // 착용 결과 보기 중 수정할 수 있는지 — 동작 재생 중이 아닐 때 (확인 자세는 무엇이든)
    private bool CanEditWornView() => IsWornView && PreviewClip == null;

    // 착용 결과를 지금 자세 · 몸 그대로 다시 만들기 — 선택은 유지, 실패하면 보기 종료
    private void RebuildWornView(EquipItemSettingStage stage)
    {
        PreviewDirty = false;
        Object selected = Selection.activeObject;
        ClearWornPreview();
        ApplyPose(stage.Character, stage.OriginalModel, EEquipFitPose.TPose, stage.PrefabPath); // 가중치 계산은 T 포즈 기준 — 다시 만든 뒤 확인 자세로
        stage.ArmPose?.Apply();
        if (!ShowWornMesh(stage))
        {
            StopAttackPreview();
            return;
        }
        ApplyArmorViewPose(stage);
        Selection.activeObject = selected;
        if (stage.BoneFit != null && !stage.BoneFit.CanSave) PreviewEditTime = double.MaxValue; // 다시 만든 뒤에도 계산이 안 맞으면 반복하지 않음 (다음 수정 때 다시)
        SceneView.RepaintAll();
        Repaint();
    }

    // 옷 메쉬를 끄고 임시 입는 메쉬 표시 — 실패하면 false
    private bool ShowWornMesh(EquipItemSettingStage stage)
    {
        MeshFilter          filter = GetArmorFilter(stage);
        SkinnedMeshRenderer body   = GetBodySkin(stage);
        if (filter == null || body == null || !CheckWornVertices(filter.sharedMesh)) return false;

        Transform[] bones = body.bones;
        Mesh originalBody = body.sharedMesh; // 몸 가리기 전 표면
        Mesh mesh;
        if (stage.BoneFit != null)
        {
            mesh = BuildColliderMesh(stage, body);
            if (mesh == null) return false;
            if (!ArmorPreviewBody.IsOtherBody) // 마네킹도 게임과 같은 맞춤 — 몸 숨기기 전의 원래 몸 기준
            {
                Mesh fitted = ArmorBodyFit.Fit(mesh, bones, body, body.sharedMesh, GetFitArmorType(stage.PrefabPath), false, body.sharedMesh);
                if (fitted != mesh) { DestroyImmediate(mesh); mesh = fitted; }
            }
            if (!ArmorPreviewBody.IsOtherBody && !ApplyPreviewBodyHide(body, mesh)) { DestroyImmediate(mesh); return false; } // 다른 몸은 게임처럼 몸 숨기기 없음
        }
        else
        {
            mesh = ArmorWeightBuilder.Build(filter.sharedMesh, body.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix, body, GetRigidBoneName(stage), out _);
            if (mesh == null) return false;
        }
        mesh.hideFlags = HideFlags.HideAndDontSave;

        // 다른 캐릭터 몸으로 확인 — 그 몸에 게임과 같은 방식으로 입힘
        if (ArmorPreviewBody.IsOtherBody)
        {
            stage.BoneFit?.SetPreview(true); // 미리보기 중 본 숨김 — 마네킹을 다시 켜므로 다른 몸을 띄우기 전에
            MeshRenderer otherFloor = filter.GetComponent<MeshRenderer>();
            GameObject   otherWorn  = ArmorPreviewBody.Show(stage, body, mesh, otherFloor.sharedMaterials, GetFitArmorType(stage.PrefabPath), out ArmorClothCollision otherCollision);
            if (otherWorn == null)
            {
                stage.BoneFit?.SetPreview(false);
                DestroyImmediate(mesh);
                return false;
            }

            otherFloor.enabled    = false;
            PreviewWornObject     = otherWorn;
            PreviewWornMesh       = mesh;
            PreviewHiddenRenderer = otherFloor;
            PreviewClothCollision = otherCollision;
            return true;
        }

        GameObject wornObject = EditorUtility.CreateGameObjectWithHideFlags("Worn Preview", HideFlags.HideAndDontSave, typeof(SkinnedMeshRenderer));
        SceneManager.MoveGameObjectToScene(wornObject, stage.ItemRoot.gameObject.scene);
        wornObject.transform.SetParent(stage.ItemRoot, false);

        MeshRenderer floorRenderer = filter.GetComponent<MeshRenderer>();
        SkinnedMeshRenderer skin = wornObject.GetComponent<SkinnedMeshRenderer>();
        skin.sharedMesh          = mesh;
        skin.bones               = bones;
        skin.rootBone            = body.rootBone;
        skin.updateWhenOffscreen = true;
        skin.sharedMaterials     = floorRenderer.sharedMaterials;
        floorRenderer.enabled    = false;

        PreviewWornObject     = wornObject;
        PreviewWornMesh       = mesh;
        PreviewHiddenRenderer = floorRenderer;
        PreviewClothCollision = EquipItem_Armor.AddClothCollision(GetFitArmorType(stage.PrefabPath), skin, body, originalBody);
        stage.BoneFit?.SetPreview(true); // 미리보기 중 본 숨김
        return true;
    }

    private Mesh BuildColliderMesh(EquipItemSettingStage stage, SkinnedMeshRenderer body)
    {
        if (!stage.BoneFit.CanSave && !stage.BoneFit.Bake(out string error))
        {
            if (error != ArmorWeightBuilder.CanceledError) EditorUtility.DisplayDialog("Equip Item Setting", error, "확인");
            return null;
        }

        Mesh mesh = stage.BoneFit.CreateWornMesh();
        if (SkinClipGap <= 0f) return mesh;
        Mesh surface = new Mesh();
        try
        {
            body.BakeMesh(surface);
            Vector3[] vertices = mesh.vertices;
            if (!ArmorClippingFixer.Fix(vertices, surface, SkinClipGap * 0.001f, 0.2f))
            {
                DestroyImmediate(mesh);
                return null;
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }
        finally
        {
            DestroyImmediate(surface);
            EditorUtility.ClearProgressBar(); // 뚫림 수정 진행 창
        }
    }

    // Blender 옷 미리보기 — 숨길 몸 삼각형을 계산해 이 화면의 몸에 적용 (취소하면 false)
    private bool ApplyPreviewBodyHide(SkinnedMeshRenderer body, Mesh wornMesh)
    {
        int[] hidden = ArmorBodyHide.Compute(wornMesh, SkinHideDistance * 0.01f); // cm → m
        if (hidden == null) return false;
        if (hidden.Length == 0) return true;

        PreviewBody         = body;
        PreviewBodyOriginal = body.sharedMesh;
        PreviewBodyMesh     = BodyHide.CreateMesh(PreviewBodyOriginal, hidden);
        PreviewBodyMesh.hideFlags = HideFlags.HideAndDontSave;
        body.sharedMesh     = PreviewBodyMesh;
        return true;
    }

    // 옷 미리보기 정리 — 임시 메쉬 삭제 · 옷 메쉬 다시 표시
    private void ClearWornPreview()
    {
        if (PreviewBody != null && PreviewBodyOriginal != null) PreviewBody.sharedMesh = PreviewBodyOriginal; // 몸 숨기기 되돌림
        if (PreviewBodyMesh != null) DestroyImmediate(PreviewBodyMesh);
        PreviewBody         = null;
        PreviewBodyOriginal = null;
        PreviewBodyMesh     = null;

        if (PreviewWornObject != null) DestroyImmediate(PreviewWornObject);
        if (PreviewWornMesh != null) DestroyImmediate(PreviewWornMesh);
        if (PreviewHiddenRenderer != null) PreviewHiddenRenderer.enabled = true;
        ArmorPreviewBody.Clear(); // 다른 캐릭터 몸 정리 · 마네킹 다시 표시

        PreviewWornObject     = null;
        PreviewWornMesh       = null;
        PreviewHiddenRenderer = null;
        PreviewClothCollision = null;
    }

    // 옷 메쉬 — 없거나 여러 개면 안내 후 null
    private MeshFilter GetArmorFilter(EquipItemSettingStage stage)
    {
        MeshFilter[] filters = System.Array.FindAll(stage.FitTarget.GetComponentsInChildren<MeshFilter>(true), filter => (filter.gameObject.hideFlags & HideFlags.DontSave) == 0); // 간격 미리보기 같은 임시 오브젝트 제외
        if (filters.Length == 1 && filters[0].sharedMesh != null && filters[0].GetComponent<MeshRenderer>() != null) return filters[0];

        EditorUtility.DisplayDialog("Equip Item Setting", "옷 프리팹에는 메쉬가 하나만 있어야 합니다.", "확인");
        return null;
    }

    // 맞춤 화면의 몸 메쉬 — 아이템 쪽 메쉬는 제외
    private SkinnedMeshRenderer GetBodySkin(EquipItemSettingStage stage, bool reportMissing = true)
    {
        foreach (SkinnedMeshRenderer skin in stage.Character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (!skin.transform.IsChildOf(stage.ItemRoot)) return skin;

        if (reportMissing) EditorUtility.DisplayDialog("Equip Item Setting", "캐릭터의 몸 메쉬를 찾지 못했습니다.", "확인");
        return null;
    }

    // 모자는 머리뼈 하나만 따라가도록 — 다른 옷은 빈 값
    private string GetRigidBoneName(EquipItemSettingStage stage)
    {
        if (!ArmorTypes.TryGetValue(stage.PrefabPath, out string armorType)) return "";

        HumanBodyBones bone;
        if      (armorType == nameof(EArmorType.Hat))   bone = HumanBodyBones.Head;
        else if (armorType == nameof(EArmorType.Wrist)) bone = HumanBodyBones.LeftLowerArm; // 시계는 왼쪽 아래팔 — 손을 꺾어도 팔뚝을 따라감
        else return "";

        Transform rigid = stage.Character.GetComponent<Animator>().GetBoneTransform(bone);
        return rigid != null ? rigid.name : "";
    }

    // 입는 메쉬로 만들 수 있는 크기인지 — 너무 크면 안내
    private bool CheckWornVertices(Mesh mesh)
    {
        if (mesh.vertexCount <= MaxWornVertices) return true;

        EditorUtility.DisplayDialog("Equip Item Setting", $"옷 메쉬의 정점이 너무 많습니다 ({mesh.vertexCount:N0}개).\n{MaxWornVertices:N0}개 이하로 줄인 뒤 다시 만들어 주세요.", "확인");
        return false;
    }

    // 저장용 입는 메쉬 만들기 — 프리팹 폴더의 WornMesh_{이름}.asset, 이미 있으면 내용만 교체 (실패 · 취소면 null)
    private Mesh BuildWornMesh(EquipItemSettingStage stage, out string[] boneNames)
    {
        boneNames = null;
        MeshFilter          filter = GetArmorFilter(stage);
        SkinnedMeshRenderer body   = GetBodySkin(stage);
        if (filter == null || body == null || !CheckWornVertices(filter.sharedMesh)) return null;

        string error = "본 저장을 먼저 눌러 주세요.";
        Mesh built = stage.BoneFit != null && stage.BoneFit.CanSave ? stage.BoneFit.CreateWornMesh()
                   : ArmorWeightBuilder.Build(filter.sharedMesh, body.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix, body, GetRigidBoneName(stage), out error);
        if (built == null)
        {
            if (error != ArmorWeightBuilder.CanceledError) EditorUtility.DisplayDialog("Equip Item Setting", error, "확인");
            return null;
        }

        boneNames = System.Array.ConvertAll(body.bones, bone => bone.name);
        string meshName = GetWornMeshName(stage.PrefabPath);
        string meshPath = $"{Path.GetDirectoryName(stage.PrefabPath).Replace('\\', '/')}/{meshName}.asset";
        built.name = meshName;

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(built, meshPath);
            AssetDatabase.SaveAssetIfDirty(built);
            return built;
        }

        EditorUtility.CopySerialized(built, existing);
        DestroyImmediate(built);
        AssetDatabase.SaveAssetIfDirty(existing);
        return existing;
    }

    // 입는 메쉬 이름 — WornMesh_{이름}, 바닥용(PF_이름) · 착용용(PF_이름_Worn) 어느 쪽이든 같은 이름
    public static string GetWornMeshName(string prefabPath)
    {
        string name = Path.GetFileNameWithoutExtension(prefabPath);
        if (name.StartsWith("PF_"))   name = name.Substring(3);
        if (name.EndsWith("_Worn"))   name = name.Substring(0, name.Length - 5);
        return $"WornMesh_{name}";
    }

    // 슬라이더로 고른 프레임으로 이동 — 일시정지 상태로 전환
    private void SetPreviewFrame(int frame)
    {
        if (PreviewStage == null || PreviewClip == null) return;

        IsPreviewPaused = true;
        int lastFrame = Mathf.RoundToInt(PreviewClip.length * PreviewClip.frameRate);
        PreviewTime   = Mathf.Clamp(frame, 0, lastFrame) / PreviewClip.frameRate;

        SamplePreviewClip(PreviewStage.Character, PreviewClip, PreviewTime);
        if (PreviewClothCollision != null) PreviewClothCollision.SolveContacts();
        SceneView.RepaintAll();
        Repaint();
    }

    // 등 · 허리 위치인지
    private bool IsHolsterFitMode(EEquipFitMode mode)
    {
        return mode == EEquipFitMode.HolsterBack || mode == EEquipFitMode.HolsterHip_R || mode == EEquipFitMode.HolsterHip_L;
    }

    // 맞추는 손의 공격 클립 — 게임과 같은 {무기}_Attack_{R · L} 상태에서 찾음
    private AnimationClip GetAttackClip(EquipItemSettingStage stage)
    {
        if (IsHolsterFitMode(stage.FitMode) || !MeleeTypes.TryGetValue(stage.PrefabPath, out string meleeType)) return null;

        return FindUpperClip($"{meleeType}_Attack_{(stage.FitMode == EEquipFitMode.LeftHand ? "L" : "R")}");
    }

    // 공격 이름 — 나이프는 찌르기, 나머지는 휘두르기
    private string GetAttackLabel(string prefabPath)
    {
        return MeleeTypes.TryGetValue(prefabPath, out string meleeType) && meleeType == nameof(EWeaponMeleeType.Knife) ? "찌르기" : "휘두르기";
    }

    // 공격 미리보기 시작
    private void StartAttackPreview(EquipItemSettingStage stage, AnimationClip clip)
    {
        StopAttackPreview();
        // 미리보기 재생 값 설정 · 갱신 시작
        PreviewStage     = stage;
        PreviewClip      = clip;
        PreviewTime      = 0f;
        PreviewLastTick  = EditorApplication.timeSinceStartup;
        IsPreviewPaused  = false;
        EditorApplication.update += UpdateAttackPreview;
    }

    // 공격 미리보기 진행 — 끝나면 고른 자세로 복귀
    private void UpdateAttackPreview()
    {
        if (PreviewStage == null || PreviewClip == null || StageUtility.GetCurrentStage() != PreviewStage)
        {
            StopAttackPreview();
            return;
        }

        double now   = EditorApplication.timeSinceStartup;
        float  delta = (float)(now - PreviewLastTick);
        PreviewLastTick = now;
        if (IsPreviewPaused) return; // 멈춘 자세 유지

        PreviewTime += delta * PreviewSpeed;
        if (PreviewTime >= PreviewClip.length)
        {
            StopAttackPreview();
            return;
        }

        SamplePreviewClip(PreviewStage.Character, PreviewClip, PreviewTime);
        SceneView.RepaintAll();
        Repaint();
    }

    // 공격 미리보기 정지 — 화면이 열려 있으면 고른 자세로 복귀
    private void StopAttackPreview()
    {
        EditorApplication.update -= UpdateAttackPreview;
        EditorApplication.update -= WatchWornView;
        ClearWornPreview();

        EquipItemSettingStage stage = PreviewStage;
        bool wasPlaying = PreviewClip != null || IsWornView;
        PreviewStage = null;
        PreviewClip  = null;
        IsWornView   = false;

        if (!wasPlaying || stage == null || StageUtility.GetCurrentStage() != stage) return;

        ApplyPose(stage.Character, stage.OriginalModel, SelectedPose, stage.PrefabPath);
        stage.ArmPose?.Apply(); // 맞춘 팔 자세로 복귀
        stage.BoneFit?.SetPreview(false); // 본 다시 표시
        SceneView.RepaintAll();
        Repaint();
    }

    // 선택한 시트의 프리팹 목록과 시트 HandType 불러오기
    private void LoadPrefabList()
    {
        LoadHandTypes();
        LoadArmorTypes();

        SelectedTypeIndex = Mathf.Clamp(SelectedTypeIndex, 0, FitItemTypes.Length - 1);
        string folder = $"{ItemPrefabPath}/{FitItemTypes[SelectedTypeIndex]}";

        PrefabPaths.Clear();
        if (!AssetDatabase.IsValidFolder(folder)) return;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            string     path   = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!IsFitItem(prefab)) continue;
            if (IsWeaponSheet() && HandTypes.TryGetValue(path, out EWeaponHandType handType) && handType != SelectedHandType) continue; // 시트에 없는 무기는 양쪽에 표시
            if (IsArmorSheet() && ArmorTypes.TryGetValue(path, out string armorType) && armorType != SelectedArmorType.ToString()) continue; // 시트에 없는 옷은 모든 종류에 표시
            if (IsArmorSheet() && GetWornPath(path) != path) continue; // 착용용이 있는 옷은 착용용만

            PrefabPaths.Add(path);
        }
    }

    // 옷 바닥 프리팹이면 착용용(_Worn) 경로, 착용용이 없거나 옷이 아니면 그대로
    private static string GetWornPath(string prefabPath)
    {
        if (!prefabPath.StartsWith($"{ItemPrefabPath}/{EItemType.Armor}/") || prefabPath.EndsWith("_Worn.prefab")) return prefabPath;

        string wornPath = prefabPath.Substring(0, prefabPath.Length - ".prefab".Length) + "_Worn.prefab";
        return File.Exists(wornPath) ? wornPath : prefabPath;
    }

    // 지금 선택한 시트가 무기 시트인지
    private bool IsWeaponSheet() => FitItemTypes[SelectedTypeIndex] == EItemType.WeaponMelee;

    // 지금 선택한 시트가 옷 시트인지
    private bool IsArmorSheet() => FitItemTypes[SelectedTypeIndex] == EItemType.Armor;

    // 무기 시트 JSON에서 프리팹별 HandType 읽기
    private void LoadHandTypes()
    {
        HandTypes.Clear();
        MeleeTypes.Clear();
        foreach (string sheet in new[] { "WeaponMelee" })
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "ItemData", $"ItemData_{sheet}.json");
            if (!File.Exists(path)) continue;

            try
            {
                ItemDataList<ItemDataDTO_Weapon> data = JsonUtility.FromJson<ItemDataList<ItemDataDTO_Weapon>>(File.ReadAllText(path));
                if (data?.Items == null) continue;

                foreach (ItemDataDTO_Weapon weapon in data.Items)
                {
                    string prefabPath = $"Assets/Resources/{weapon.PrefabKey}.prefab";
                    if (System.Enum.TryParse(weapon.HandType, out EWeaponHandType handType)) HandTypes[prefabPath] = handType;
                    if (!string.IsNullOrEmpty(weapon.WeaponMeleeType)) MeleeTypes[prefabPath] = weapon.WeaponMeleeType;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Tools_EquipItemSetting] HandType 읽기 실패: {path}\n{e.Message}");
            }
        }
    }

    // 옷 시트 JSON에서 프리팹별 ArmorType 읽기 — 바닥용 · 착용용(_Worn) 같은 종류
    private void LoadArmorTypes()
    {
        ArmorTypes.Clear();
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "ItemData", "ItemData_Armor.json");
        if (!File.Exists(path)) return;

        try
        {
            ItemDataList<ItemDataDTO_Armor> data = JsonUtility.FromJson<ItemDataList<ItemDataDTO_Armor>>(File.ReadAllText(path));
            if (data?.Items == null) return;

            foreach (ItemDataDTO_Armor armor in data.Items)
            {
                ArmorTypes[$"Assets/Resources/{armor.PrefabKey}.prefab"]      = armor.ArmorType;
                ArmorTypes[$"Assets/Resources/{armor.PrefabKey}_Worn.prefab"] = armor.ArmorType;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Tools_EquipItemSetting] ArmorType 읽기 실패: {path}\n{e.Message}");
        }
    }

    // 맞출 수 있는 아이템인지 — 가방 · 조끼 · 무기 · 옷
    private static bool IsFitItem(GameObject prefab)
    {
        return prefab.GetComponent<EquipItem_Container_Bag>() != null
            || prefab.GetComponent<EquipItem_Container_Vest>() != null
            || prefab.GetComponent<EquipItem_Weapon>() != null
            || prefab.GetComponent<EquipItem_Armor>() != null;
    }

    // 옷 프리팹인지
    private static bool IsArmorPrefab(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        return prefab != null && prefab.GetComponent<EquipItem_Armor>() != null;
    }

    // Blender 옷인지 — 옷 프리팹의 원본 모델에 뼈 있는 메쉬가 있음

    // 아이템별 맞출 위치 — 양손 무기는 오른손 · 왼손 그립 · 등, 한손 무기는 양손 · 양쪽 허리
    private List<EEquipFitMode> GetFitModes(string prefabPath, GameObject prefab)
    {
        if (prefab.GetComponent<EquipItem_Weapon>() == null) return new List<EEquipFitMode> { EEquipFitMode.Body };

        bool isTwoHand = HandTypes.TryGetValue(prefabPath, out EWeaponHandType handType) && handType == EWeaponHandType.TwoHand;
        if (isTwoHand) return new List<EEquipFitMode> { EEquipFitMode.RightHand, EEquipFitMode.LeftGrip, EEquipFitMode.HolsterBack };

        return new List<EEquipFitMode> { EEquipFitMode.RightHand, EEquipFitMode.LeftHand, EEquipFitMode.HolsterHip_L, EEquipFitMode.HolsterHip_R };
    }

    // 맞출 위치 글자
    private string GetModeLabel(EEquipFitMode mode)
    {
        switch (mode)
        {
            case EEquipFitMode.RightHand: return "오른손";
            case EEquipFitMode.LeftGrip:  return "왼손";
            case EEquipFitMode.LeftHand:  return "왼손";
            case EEquipFitMode.HolsterBack:  return "등";
            case EEquipFitMode.HolsterHip_R: return "오른쪽 허리";
            case EEquipFitMode.HolsterHip_L: return "왼쪽 허리";
            default:                      return "몸";
        }
    }

    // 맞추는 중 안내 글자
    private string GetFitHelp(EEquipFitMode mode)
    {
        switch (mode)
        {
            case EEquipFitMode.RightHand:
                return "Scene 뷰에서 이동(W) · 회전(E)으로 무기를 오른손에 맞추세요.\nGripPoint_R에 저장되며 메쉬는 움직이지 않습니다.";
            case EEquipFitMode.LeftHand:
                return "Scene 뷰에서 이동(W) · 회전(E)으로 무기를 왼손에 맞추세요.\nGripPoint_L에 저장되며 메쉬는 움직이지 않습니다.";
            case EEquipFitMode.LeftGrip:
                return "Scene 뷰에서 GripPoint_L을 왼손이 잡을 곳에 맞추세요.\n왼손이 게임의 왼손 IK와 같은 자리에 붙어 보입니다.";
            case EEquipFitMode.HolsterBack:
                return "Scene 뷰에서 무기를 등 위치에 맞추세요.\nHolsterPoint에 저장됩니다.";
            case EEquipFitMode.HolsterHip_R:
                return "Scene 뷰에서 무기를 오른쪽 허리에 맞추세요.\nHolsterPoint_R에 저장됩니다.";
            case EEquipFitMode.HolsterHip_L:
                return "Scene 뷰에서 무기를 왼쪽 허리에 맞추세요.\nHolsterPoint_L에 저장됩니다.";
            default:
                return "Scene 뷰에서 이동(W) · 회전(E)으로 메쉬를 몸에 맞추세요.\n저장하면 메쉬의 로컬 위치 · 회전만 프리팹에 반영됩니다.";
        }
    }

    // 맞출 위치의 소켓 이름
    private string GetSocketName(GameObject prefab, EEquipFitMode mode)
    {
        switch (mode)
        {
            case EEquipFitMode.RightHand:
            case EEquipFitMode.LeftGrip:  return nameof(MeshComponent.HandSocket_R);
            case EEquipFitMode.LeftHand:  return nameof(MeshComponent.HandSocket_L);
            case EEquipFitMode.HolsterBack:  return nameof(MeshComponent.BackSocket);
            case EEquipFitMode.HolsterHip_R: return nameof(MeshComponent.HipSocket_R);
            case EEquipFitMode.HolsterHip_L: return nameof(MeshComponent.HipSocket_L);
        }

        if (prefab.GetComponent<EquipItem_Armor>() != null) return ArmorSocketName; // 옷은 게임처럼 모델 아래 원점

        return prefab.GetComponent<EquipItem_Container_Bag>() != null ? nameof(MeshComponent.BagSocket) : nameof(MeshComponent.VestSocket);
    }

    // 맞출 위치에 저장되는 기준점 이름
    private string GetPointName(EEquipFitMode mode)
    {
        switch (mode)
        {
            case EEquipFitMode.RightHand:    return nameof(EquipItem_Weapon.GripPoint_R);
            case EEquipFitMode.LeftGrip:
            case EEquipFitMode.LeftHand:     return nameof(EquipItem_Weapon.GripPoint_L);
            case EEquipFitMode.HolsterHip_R: return nameof(EquipItem_Weapon.HolsterPoint_R);
            case EEquipFitMode.HolsterHip_L: return nameof(EquipItem_Weapon.HolsterPoint_L);
            default:                         return nameof(EquipItem.HolsterPoint);
        }
    }

    // 게임과 같은 방식으로 무기를 소켓에 부착
    private void AttachWeapon(EquipItem_Weapon weapon, Transform socket, EEquipFitMode mode)
    {
        switch (mode)
        {
            case EEquipFitMode.RightHand:
            case EEquipFitMode.LeftGrip:     weapon.AttachToHand(socket, false); break;
            case EEquipFitMode.LeftHand:     weapon.AttachToHand(socket, true);  break;
            case EEquipFitMode.HolsterHip_R: weapon.AttachToHip(socket, true);   break;
            case EEquipFitMode.HolsterHip_L: weapon.AttachToHip(socket, false);  break;
            default:                         weapon.AttachToHolster(socket);     break;
        }
    }

    // 메쉬가 있는 직계 자식 — 없거나 여러 개면 null
    private Transform GetMeshChild(Transform root)
    {
        Transform found = null;
        foreach (Transform child in root)
        {
            MeshFilter meshFilter = child.GetComponentInChildren<MeshFilter>(true);
            if (meshFilter == null || meshFilter.sharedMesh == null) continue;
            if (found != null) return null;

            found = child;
        }
        return found;
    }

    // 맞춤 시작 — 화면을 열고 맞출 대상 선택
    private void StartFit(string prefabPath, EEquipFitMode mode, EEquipFitPose pose)
    {
        EquipItemSettingStage stage = OpenFitStage(prefabPath, mode, pose);
        if (stage == null) return;

        if (stage.BoneFit != null)
        {
            EquipItem_Armor armor = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<EquipItem_Armor>();
            SkinClipGap = armor.ColliderFitBody != null ? armor.FitClipGap : Mathf.Max(1f, armor.FitClipGap);
            SkinHideDistance = armor.HideBodyDistance;
        }
        SelectFitTarget(stage);
    }

    // 캐릭터 소켓에 아이템을 붙여 맞춤 화면 열기 — 실패하면 null
    private EquipItemSettingStage OpenFitStage(string prefabPath, EEquipFitMode mode, EEquipFitPose pose)
    {
        GameObject prefab     = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Transform  prefabMesh = GetMeshChild(prefab.transform);
        if (prefabMesh == null) return null;

        string socketName = GetSocketName(prefab, mode);
        Scene  holdScene  = EditorSceneManager.NewPreviewScene(); // 화면을 열기 전 임시 조립
        try
        {
            bool isClothing = prefab.GetComponent<EquipItem_Armor>() != null;
            GameObject character = CreateCharacter(holdScene, out Transform originalModel, isClothing);
            Transform  socket    = character == null ? null
                                 : socketName == ArmorSocketName ? character.transform
                                 : FindChild(character.transform, socketName);
            if (socket == null)
            {
                EditorUtility.DisplayDialog("Equip Item Setting", $"Player_Scene에서 캐릭터나 {socketName}을 찾지 못했습니다.", "확인");
                return null;
            }
            ApplyPose(character, originalModel, pose, prefabPath);

            GameObject item = (GameObject)Instantiate((Object)prefab, holdScene);
            item.name = prefab.name;

            EquipItem equip = item.GetComponent<EquipItem>();
            equip.HolsterPoint = FindChild(item.transform, nameof(EquipItem.HolsterPoint));
            if (equip is EquipItem_Weapon weapon)
            {
                weapon.LinkPoints(); // 에디터 복사본은 Awake가 돌지 않음
                AttachWeapon(weapon, socket, mode); // 게임과 같은 방식으로 부착
            }
            else equip.AttachToHolster(socket);

            Transform meshChild = item.transform.GetChild(prefabMesh.GetSiblingIndex());
            GameObject source = isClothing ? ArmorSkinImport.GetSourceModel(prefab) : null;
            var sourceSkin = ArmorSkinImport.GetSkin(source);
            if (sourceSkin != null && sourceSkin.sharedMesh != null)
            {
                meshChild.gameObject.SetActive(false);
                meshChild = CreateWearTarget(item.transform, source.transform, sourceSkin);
            }
            if (equip is EquipItem_Armor savedArmor && savedArmor.WornMesh != null)
            {
                if (sourceSkin == null || savedArmor.ColliderFitBody != null)
                    meshChild.SetLocalPositionAndRotation(savedArmor.FitPosition, savedArmor.FitRotation);
                if (savedArmor.ColliderFitBody != null) meshChild.localScale = savedArmor.ColliderFitScale;
            }
            Transform fitTarget = GetFitTarget(item.transform, meshChild, mode);
            if (fitTarget == null)
            {
                EditorUtility.DisplayDialog("Equip Item Setting", $"{prefab.name}에 {GetModeLabel(mode)} 기준점이 없습니다.", "확인");
                return null;
            }
            LockObjects(character.transform, fitTarget);

            EquipItemSettingStage stage = CreateInstance<EquipItemSettingStage>();
            Vector3 meshSize = Tools_ItemMaker.CalculateMeshBounds(prefab, Matrix4x4.identity).size * 100f; // m → cm
            stage.SetContents(prefabPath, mode, prefabMesh.GetSiblingIndex(), item.transform, fitTarget, character, originalModel, CreateLights(holdScene), Mathf.Max(meshSize.x, meshSize.y, meshSize.z));

            // 처음 맞추는 옷은 종류별 시작 위치로 (저장 전 변경으로 표시)
            if (equip is EquipItem_Armor newArmor && newArmor.WornMesh == null && sourceSkin == null
                && ArmorTypes.TryGetValue(prefabPath, out string armorTypeName) && System.Enum.TryParse(armorTypeName, out EArmorType armorType))
                ArmorStartPose.Apply(meshChild, character, armorType);

            // 옷은 저장된 팔 자세로 시작
            if (equip is EquipItem_Armor fitArmor)
            {
                EArmorType type = GetFitArmorType(prefabPath);
                stage.SetArmPose(new ArmorArmPose(character.GetComponent<Animator>(), default, default));
                IsArmSymmetric = true;
                SkinnedMeshRenderer bodySkin = GetBodySkin(stage);
                if (bodySkin == null || ArmorBoneFitCreator == null) { DestroyImmediate(stage); return null; }
                stage.SetBoneFit(ArmorBoneFitCreator(meshChild, bodySkin, type, fitArmor));
            }

            StageUtility.GoToStage(stage, true);

            if (StageUtility.GetCurrentStage() == stage) return stage;

            if (stage != null) DestroyImmediate(stage);
            return null;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(holdScene);
        }
    }

    // 착용 원본의 자세와 재질로 편집하고 바닥 아이템은 따로 보존한다.
    private static Transform CreateWearTarget(Transform item, Transform source, SkinnedMeshRenderer skin)
    {
        Matrix4x4 sourceToItem = source.worldToLocalMatrix * skin.transform.localToWorldMatrix;
        Vector3 center = sourceToItem.MultiplyPoint3x4(skin.sharedMesh.bounds.center);
        GameObject target = new GameObject("착용 메시 배치");
        SceneManager.MoveGameObjectToScene(target, item.gameObject.scene);
        target.transform.SetParent(item, false);
        target.transform.localPosition = center;
        GameObject surface = new GameObject(skin.name, typeof(MeshFilter), typeof(MeshRenderer));
        SceneManager.MoveGameObjectToScene(surface, item.gameObject.scene);
        surface.transform.SetParent(target.transform, false);
        surface.transform.SetLocalPositionAndRotation((Vector3)sourceToItem.GetColumn(3) - center, sourceToItem.rotation);
        surface.transform.localScale = sourceToItem.lossyScale;
        surface.GetComponent<MeshFilter>().sharedMesh = skin.sharedMesh;
        surface.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
        return target.transform;
    }

    // 맞출 위치별 기즈모 대상 — 몸은 메쉬, 양손 왼손 그립은 GripPoint_L, 손 · 등 · 허리는 아이템 전체
    private Transform GetFitTarget(Transform itemRoot, Transform meshChild, EEquipFitMode mode)
    {
        switch (mode)
        {
            case EEquipFitMode.Body:
                return meshChild;
            case EEquipFitMode.LeftGrip:
                return FindChild(itemRoot, nameof(EquipItem_Weapon.GripPoint_L));
            default:
                return FindChild(itemRoot, GetPointName(mode)) != null ? itemRoot : null;
        }
    }

    // Player_Scene의 캐릭터 복사 — 스크립트 · 애니메이터는 꺼서 자세 고정
    private GameObject CreateCharacter(Scene targetScene, out Transform originalModel, bool mannequin)
    {
        originalModel = mannequin ? GetTPoseModel() : null;
        if (mannequin)
        {
            if (originalModel == null) return null;
            GameObject reference = (GameObject)Instantiate((Object)originalModel.gameObject, targetScene);
            reference.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (Behaviour behaviour in reference.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
            return reference;
        }

        Scene playerScene = SceneManager.GetSceneByPath(PlayerScenePath);
        bool  wasLoaded   = playerScene.IsValid() && playerScene.isLoaded;
        if (!wasLoaded) playerScene = EditorSceneManager.OpenScene(PlayerScenePath, OpenSceneMode.Additive);

        try
        {
            foreach (GameObject root in playerScene.GetRootGameObjects())
            {
                MeshComponent meshComp = root.GetComponentInChildren<MeshComponent>(true);
                if (meshComp == null) continue;

                Animator animator = meshComp.GetComponentInChildren<Animator>(true);
                if (animator == null) return null;

                originalModel = GetTPoseModel() ?? PrefabUtility.GetCorrespondingObjectFromOriginalSource(animator.transform); // 기준 모델이 없으면 원본 프리팹

                GameObject character = (GameObject)Instantiate((Object)animator.gameObject, targetScene);
                character.name = animator.name;
                character.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                foreach (Behaviour behaviour in character.GetComponentsInChildren<Behaviour>(true))
                    behaviour.enabled = false;
                return character;
            }
            return null;
        }
        finally
        {
            if (!wasLoaded) EditorSceneManager.CloseScene(playerScene, true);
        }
    }

    // 맞춤 화면의 캐릭터에만 자세 적용 — T 포즈로 되돌린 뒤, 고른 자세의 클립 첫 프레임
    private void ApplyPose(GameObject character, Transform originalModel, EEquipFitPose pose, string prefabPath)
    {
        if (originalModel != null) CopyOriginalBones(originalModel, character.transform);

        AnimationClip poseClip = GetPoseClip(pose, prefabPath);
        if (poseClip != null) SampleClip(character, poseClip, 0f);
    }

    // 양손 무기 왼손 IK 미리보기 — GripPoint_L을 움직이거나 자세가 바뀌면 왼팔을 다시 맞춤
    private void UpdateLeftGripPreview(SceneView view)
    {
        if (!(StageUtility.GetCurrentStage() is EquipItemSettingStage stage) || PreviewClip != null) return; // 공격 미리보기 중에는 SamplePreviewClip이 맞춤

        Transform grip = GetLeftGripForIk(stage);
        if (grip == null) return;

        Transform character = stage.Character.transform;
        if (GetIkSignature(character, grip) == IkPreviewSignature) return; // 바뀐 것 없음

        ApplyPose(stage.Character, stage.OriginalModel, SelectedPose, stage.PrefabPath); // 팔을 자세대로 되돌린 뒤 다시 맞춤
        SolveLeftGripIk(character, grip);
        IkPreviewSignature = GetIkSignature(character, grip);
        view.Repaint();
    }

    // 손 IK 미리보기 상태 값 — 그립 · 왼손 소켓 · 두 손 중 하나라도 바뀌면 달라짐
    private float GetIkSignature(Transform character, Transform grip)
    {
        float     signature = 0f;
        Transform socket    = FindChild(character, nameof(MeshComponent.HandSocket_L));
        Transform handLeft  = FindChild(character, "hand_l");
        Transform handRight = FindChild(character, "hand_r");

        if (grip != null)        signature += Vector3.Dot(grip.position, new Vector3(1.1f, 2.3f, 3.7f)) + Quaternion.Dot(grip.rotation, new Quaternion(4.1f, 5.3f, 6.7f, 7.9f));
        if (socket != null)      signature += Vector3.Dot(socket.localPosition, new Vector3(8.3f, 9.1f, 10.7f)) + Quaternion.Dot(socket.localRotation, new Quaternion(11.3f, 12.7f, 13.1f, 14.9f));
        if (handLeft != null)    signature += Vector3.Dot(handLeft.position, new Vector3(15.1f, 16.3f, 17.9f));
        if (handRight != null)   signature += Vector3.Dot(handRight.position, new Vector3(18.7f, 19.3f, 20.9f));
        return signature;
    }

    // 왼손 IK 미리보기를 보일 화면의 GripPoint_L — 양손 무기를 손에 든 화면(오른손 · 왼손)에서 켜져 있을 때만, 아니면 null
    private Transform GetLeftGripForIk(EquipItemSettingStage stage)
    {
        if (!ShowLeftGripIk || !IsLeftGripIkStage(stage) || stage.Character == null || stage.ItemRoot == null) return null;
        return FindChild(stage.ItemRoot, nameof(EquipItem_Weapon.GripPoint_L));
    }

    // 왼손 IK가 쓰이는 화면인지 — 양손 무기의 오른손 · 왼손 맞춤
    private bool IsLeftGripIkStage(EquipItemSettingStage stage)
    {
        if (stage == null || (stage.FitMode != EEquipFitMode.RightHand && stage.FitMode != EEquipFitMode.LeftGrip)) return false;
        return HandTypes.TryGetValue(stage.PrefabPath, out EWeaponHandType handType) && handType == EWeaponHandType.TwoHand;
    }

    // 왼손 IK 미리보기 켜기 · 끄기 — 끄면 클립 자세 그대로 (IK가 있을 때와 비교)
    private void DrawLeftGripIkToggle(EquipItemSettingStage stage)
    {
        if (!IsLeftGripIkStage(stage)) return;

        bool show = EditorGUILayout.Toggle(new GUIContent("왼손 IK 미리보기", "양손 무기의 왼손을 게임처럼 GripPoint_L에 붙여 표시합니다."), ShowLeftGripIk);
        if (show == ShowLeftGripIk) return;

        ShowLeftGripIk = show;
        if (PreviewClip == null) ApplyPose(stage.Character, stage.OriginalModel, SelectedPose, stage.PrefabPath); // 팔을 클립 자세로 — 켰으면 다음 화면 갱신에서 다시 붙음
        SceneView.RepaintAll();
    }

    // 왼팔 두 뼈 IK — 손 뼈 목표는 게임과 같은 계산 (PlayerAnimator/UpdateLeftHandIk)
    private void SolveLeftGripIk(Transform character, Transform grip)
    {
        Transform upper  = FindChild(character, "upperarm_l");
        Transform lower  = FindChild(character, "lowerarm_l");
        Transform hand   = FindChild(character, "hand_l");
        Transform socket = FindChild(character, nameof(MeshComponent.HandSocket_L));
        if (upper == null || lower == null || hand == null || socket == null) return;

        // 손 뼈 자리 = 그립에서 소켓의 손 기준 위치만큼 거꾸로
        Quaternion inverse = Quaternion.Inverse(socket.localRotation);
        SolveArmIk(character, upper, lower, hand, grip.TransformPoint(-(inverse * socket.localPosition)), grip.rotation * inverse);
    }

    // 팔 두 뼈 IK — 어깨 · 팔꿈치를 굽혀 손 뼈를 목표 위치 · 회전에 맞춤
    private void SolveArmIk(Transform character, Transform upper, Transform lower, Transform hand, Vector3 targetPosition, Quaternion targetRotation)
    {
        float upperLength = Vector3.Distance(upper.position, lower.position);
        float lowerLength = Vector3.Distance(lower.position, hand.position);
        float reach       = Mathf.Clamp(Vector3.Distance(upper.position, targetPosition), 0.001f, upperLength + lowerLength - 0.001f); // 팔 길이를 넘으면 다 편 채로

        Vector3 toHand  = hand.position - upper.position;
        Vector3 toElbow = lower.position - upper.position;
        Vector3 axis    = Vector3.Cross(toHand, toElbow); // 팔꿈치가 굽는 축
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(toHand, Vector3.down - character.forward); // 팔이 곧으면 팔꿈치를 뒤 · 아래로
        axis.Normalize();

        float shoulderNow = Vector3.Angle(toHand, toElbow);
        float elbowNow    = Vector3.Angle(upper.position - lower.position, hand.position - lower.position);
        float shoulderNew = Mathf.Acos(Mathf.Clamp((upperLength * upperLength + reach * reach - lowerLength * lowerLength) / (2f * upperLength * reach), -1f, 1f)) * Mathf.Rad2Deg;
        float elbowNew    = Mathf.Acos(Mathf.Clamp((upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength), -1f, 1f)) * Mathf.Rad2Deg;

        upper.rotation = Quaternion.AngleAxis(shoulderNew - shoulderNow, axis) * upper.rotation; // 어깨 — 팔 길이에 맞게
        lower.rotation = Quaternion.AngleAxis(elbowNew - elbowNow, axis) * lower.rotation;       // 팔꿈치 굽힘
        upper.rotation = Quaternion.FromToRotation(hand.position - upper.position, targetPosition - upper.position) * upper.rotation; // 손을 목표 방향으로
        hand.rotation  = targetRotation;
    }

    // 맞춤 화면의 캐릭터에 클립의 한 시점 적용
    private void SampleClip(GameObject character, AnimationClip clip, float time)
    {
        Animator animator = character.GetComponent<Animator>();
        animator.enabled = true;
        clip.SampleAnimation(character, time);
        animator.enabled = false;
        character.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    private EArmorType GetFitArmorType(string prefabPath)
    {
        return ArmorTypes.TryGetValue(prefabPath, out string name) && System.Enum.TryParse(name, out EArmorType type) ? type : SelectedArmorType;
    }

    // 착용 결과 확인 자세 적용 — T 포즈로 되돌린 뒤 고른 자세
    private void ApplyArmorViewPose(EquipItemSettingStage stage)
    {
        ApplyPose(stage.Character, stage.OriginalModel, EEquipFitPose.TPose, stage.PrefabPath);
        stage.ArmPose?.Apply();

        switch (SelectedArmorPose)
        {
            case EArmorViewPose.Crouch:
                AnimationClip crouchClip = LoadArmorPreviewClip(ArmorCrouchClip);
                if (crouchClip != null) SampleClip(stage.Character, crouchClip, 0f);
                break;
            case EArmorViewPose.TwoHandIdle:
                SampleUpperClip(stage.Character, FindUpperClip($"{EWeaponMeleeType.TwoHand_Blunt}_Idle"), 0f);
                break;
            case EArmorViewPose.TwoHandAim:
                SampleUpperClip(stage.Character, FindUpperClip($"{EWeaponMeleeType.TwoHand_Blunt}_Aim"), 0f);
                break;
        }
        ArmorPreviewBody.SyncPose(); // 다른 캐릭터 몸도 같은 자세
        if (PreviewClothCollision != null) PreviewClothCollision.SolveContacts();
        SceneView.RepaintAll();
    }

    // 상체 전용 클립 적용 — 하체는 서 있는 자세 유지 (게임의 Upper Body 레이어와 같음)
    private void SampleUpperClip(GameObject character, AnimationClip clip, float time)
    {
        if (clip == null) return;

        if (CachedStandClip == null) CachedStandClip = LoadArmorPreviewClip(ArmorStandClip);
        if (CachedStandClip != null) SampleClip(character, CachedStandClip, 0f);

        Animator        animator  = character.GetComponent<Animator>();
        List<Transform> lower     = new List<Transform>();
        foreach (HumanBodyBones human in LowerBodyBones)
        {
            Transform bone = animator.GetBoneTransform(human);
            if (bone != null) lower.Add(bone);
        }
        if (lower.Count > 0 && lower[0].parent != character.transform) lower.Add(lower[0].parent); // 골반의 부모 (root)

        Vector3[]    positions = new Vector3[lower.Count];
        Quaternion[] rotations = new Quaternion[lower.Count];
        for (int i = 0; i < lower.Count; i++)
        {
            positions[i] = lower[i].localPosition;
            rotations[i] = lower[i].localRotation;
        }

        SampleClip(character, clip, time);

        for (int i = 0; i < lower.Count; i++)
            lower[i].SetLocalPositionAndRotation(positions[i], rotations[i]);
    }

    // 동작 미리보기 한 프레임 — 옷의 상체 전용 클립은 하체를 유지
    private void SamplePreviewClip(GameObject character, AnimationClip clip, float time)
    {
        if (PreviewWornObject != null && AssetDatabase.GetAssetPath(clip).Contains(UpperClipFolder)) SampleUpperClip(character, clip, time);
        else SampleClip(character, clip, time);

        Transform grip = GetLeftGripForIk(PreviewStage); // 게임처럼 공격 중에도 왼손을 그립에
        if (grip != null) SolveLeftGripIk(character.transform, grip);
        ArmorPreviewBody.SyncPose(); // 다른 캐릭터 몸도 같은 자세
    }

    // T 포즈 기준 모델의 애니메이터 Transform — 없으면 null
    private static Transform GetTPoseModel()
    {
        GameObject model    = AssetDatabase.LoadAssetAtPath<GameObject>(TPoseModelPath);
        Animator   animator = model != null ? model.GetComponentInChildren<Animator>(true) : null;
        return animator != null ? animator.transform : null;
    }

    // 원본 모델의 뼈 값을 같은 이름의 뼈에 복사 — 소켓처럼 원본에 없는 자식은 유지
    private void CopyOriginalBones(Transform source, Transform target)
    {
        foreach (Transform original in source)
        {
            Transform bone = target.Find(original.name);
            if (bone == null) continue;

            bone.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
            bone.localScale = original.localScale;
            CopyOriginalBones(original, bone);
        }
    }

    // 맞춤 화면 조명 — 앞 · 뒤
    private GameObject CreateLights(Scene scene)
    {
        GameObject front = CreateLight(scene, "Fit Light Front", 1.2f, Quaternion.Euler(40f, 160f, 0f));
        GameObject back  = CreateLight(scene, "Fit Light Back", 0.8f, Quaternion.Euler(40f, -20f, 0f));
        back.transform.SetParent(front.transform, true);
        return front;
    }

    // 방향 조명 하나 생성
    private GameObject CreateLight(Scene scene, string lightName, float intensity, Quaternion rotation)
    {
        GameObject lightObject = new GameObject(lightName, typeof(Light));
        SceneManager.MoveGameObjectToScene(lightObject, scene); // 실제 씬 · 프리팹에 남지 않도록 미리보기 씬으로 이동
        Light      light       = lightObject.GetComponent<Light>();
        light.type      = LightType.Directional;
        light.intensity = intensity;
        lightObject.transform.rotation = rotation;
        return lightObject;
    }

    // 맞출 대상 외에는 수정 잠금
    private void LockObjects(Transform target, Transform fitTarget)
    {
        if (target != fitTarget)
        {
            target.gameObject.hideFlags |= HideFlags.NotEditable;
            target.hideFlags            |= HideFlags.NotEditable;
        }
        foreach (Transform child in target) LockObjects(child, fitTarget);
    }

    // 하위 전체에서 이름으로 찾기 — 없으면 null
    private Transform FindChild(Transform root, string childName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == childName) return child;
        return null;
    }

    // 맞출 대상 선택 + 이동 도구 + 화면 맞춤
    private void SelectFitTarget(EquipItemSettingStage stage)
    {
        if (stage.FitTarget == null) return;

        Selection.activeGameObject = stage.FitTarget.gameObject;
        Tools.current = Tool.Move;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
    }

    // 맞출 위치 버튼 — 장착했을 때(손) · 몸에 부착(등 · 허리), 위치가 하나면 글자만 표시
    private void DrawFitModeSelect(EquipItemSettingStage stage)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(stage.PrefabPath);
        List<EEquipFitMode> modes = GetFitModes(stage.PrefabPath, prefab);
        if (modes.Count <= 1)
        {
            EditorGUILayout.LabelField("맞출 위치", GetModeLabel(stage.FitMode));
            return;
        }

        EditorGUILayout.Space(4);
        GUILayout.Label("장착했을 때", EditorStyles.boldLabel);
        bool isOneHand = modes.Contains(EEquipFitMode.LeftHand);
        if (isOneHand) DrawFitModeButtons(stage, EEquipFitMode.LeftHand, EEquipFitMode.RightHand);
        else           DrawFitModeButtons(stage, EEquipFitMode.RightHand, EEquipFitMode.LeftGrip); // 양손 무기는 오른손 · 왼손 그립

        EditorGUILayout.Space(4);
        GUILayout.Label("몸에 부착", EditorStyles.boldLabel);
        if (isOneHand) DrawFitModeButtons(stage, EEquipFitMode.HolsterHip_L, EEquipFitMode.HolsterHip_R);
        else           DrawFitModeButtons(stage, EEquipFitMode.HolsterBack); // 양손 무기는 등만
        EditorGUILayout.Space(4);
    }

    // 맞출 위치 버튼 한 줄 — 지금 위치는 눌린 상태로 표시
    private void DrawFitModeButtons(EquipItemSettingStage stage, params EEquipFitMode[] modes)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(stage.PrefabPath);

        GUILayout.BeginHorizontal();
        foreach (EEquipFitMode mode in modes)
        {
            bool   isCurrent = stage.FitMode == mode;
            string label     = $"{GetModeLabel(mode)} ({GetPointName(mode)})"; // 무기 프리팹 안에서 옮기는 기준점 이름
            if (HasFitValue(prefab, mode)) label += " ✓"; // 저장된 값이 있으면 체크
            if (GUILayout.Toggle(isCurrent, label, "Button", GUILayout.Height(26)) && !isCurrent)
                EditorApplication.delayCall += () => ChangeFitMode(stage, mode);
        }
        GUILayout.EndHorizontal();
    }

    // 아이템에 필요한 위치를 모두 맞췄는지
    private bool IsFitComplete(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return false;

        foreach (EEquipFitMode mode in GetFitModes(prefabPath, prefab))
            if (!HasFitValue(prefab, mode)) return false;
        return true;
    }

    // 그 위치에 저장된 값이 있는지 — 기준점(가방 · 조끼는 메쉬)이 원점이 아니면 있음
    private bool HasFitValue(GameObject prefab, EEquipFitMode mode)
    {
        if (mode == EEquipFitMode.Body)
        {
            EquipItem_Armor armor = prefab.GetComponent<EquipItem_Armor>();
            if (armor != null) return armor.WornMesh != null; // 옷은 입는 메쉬가 있으면 완료

            Transform bodyMesh = GetMeshChild(prefab.transform);
            return bodyMesh != null && bodyMesh.localPosition.sqrMagnitude > 0.0000000001f;
        }

        Transform point = FindChild(prefab.transform, GetPointName(mode));
        if (point == null) return false;
        if (point.localPosition.sqrMagnitude > 0.0000000001f || Quaternion.Angle(point.localRotation, Quaternion.identity) > 0.01f) return true;
        if (mode != EEquipFitMode.RightHand && mode != EEquipFitMode.LeftHand) return false;

        Transform mesh = GetMeshChild(prefab.transform); // 예전 방식으로 메쉬를 옮겨 손에 맞춘 무기
        return mesh != null && mesh.localPosition.sqrMagnitude > 0.0000000001f;
    }

    // 맞출 위치 변경 — 움직인 값이 있으면 저장 여부를 묻고 화면을 다시 열기
    private void ChangeFitMode(EquipItemSettingStage stage, EEquipFitMode mode)
    {
        if (stage == null || StageUtility.GetCurrentStage() != stage) return; // 버튼을 연달아 눌러 이미 바뀐 화면
        StopAttackPreview();

        if (stage.HasUnsavedFit)
        {
            int choice = EditorUtility.DisplayDialogComplex("Equip Item Setting",
                $"{GetModeLabel(stage.FitMode)} 위치에 저장하지 않은 변경이 있습니다.", "저장 후 이동", "취소", "저장 안 함");
            if (choice == 1) return;
            if (choice == 0 && !WriteFit(stage)) return;
        }

        string prefabPath = stage.PrefabPath;
        StageUtility.GoToMainStage();
        StartFit(prefabPath, mode, SelectedPose);
    }

    // 맞춘 값을 프리팹에 저장하고 화면 닫기
    private void SaveFit(EquipItemSettingStage stage)
    {
        if (stage == null || stage.FitTarget == null) return;
        StopAttackPreview();
        if (WriteFit(stage)) StageUtility.GoToMainStage();
    }

    // 맞춘 값을 프리팹에 저장 — 성공하면 true
    private bool WriteFit(EquipItemSettingStage stage)
    {
        Transform  target   = stage.FitTarget;
        Transform  itemRoot = stage.ItemRoot;
        Vector3    position = target.localPosition;
        Quaternion rotation = target.localRotation;

        if (stage.FitMode == EEquipFitMode.LeftGrip)
        {
            position = itemRoot.InverseTransformPoint(target.position);
            rotation = Quaternion.Inverse(itemRoot.rotation) * target.rotation;
        }
        else if (stage.FitMode != EEquipFitMode.Body)
        {
            // 게임의 AttachToSocket 역계산 — 이 위치에 붙으려면 기준점이 있어야 할 곳
            rotation = Quaternion.Inverse(itemRoot.localRotation);
            position = -(rotation * itemRoot.localPosition);
        }

        if (stage.BoneFit != null) return WriteColliderFit(stage);

        // 옷은 저장 전에 입는 메쉬 생성
        Mesh     wornMesh  = null;
        string[] wornBones = null;
        if (IsArmorPrefab(stage.PrefabPath))
        {
            wornMesh = BuildWornMesh(stage, out wornBones);
            if (wornMesh == null) return false; // 안내는 BuildWornMesh에서
        }

        if (!SaveFitValues(stage.PrefabPath, stage.FitMode, stage.MeshIndex, position, rotation, stage.SizeRatio, wornMesh, wornBones, stage.ArmPose, stage.BoneFit?.GetFitBones(), stage.ArmorSizeRatio, stage.BoneFit?.Smoothness))
        {
            EditorUtility.DisplayDialog("Equip Item Setting", "프리팹 저장에 실패했습니다.", "확인");
            return false;
        }

        Debug.Log($"[Tools_EquipItemSetting] 저장 완료 — {Path.GetFileNameWithoutExtension(stage.PrefabPath)} ({GetModeLabel(stage.FitMode)})");
        return true;
    }

    // 자동 맞춤 결과와 부위별 콜라이더를 착용 프리팹에 함께 저장한다.
    private bool WriteColliderFit(EquipItemSettingStage stage)
    {
        SkinnedMeshRenderer body = GetBodySkin(stage);
        Mesh built = BuildColliderMesh(stage, body);
        if (built == null) return false;
        string[] boneNames = System.Array.ConvertAll(body.bones, bone => bone != null ? bone.name : "");
        int[] hidden = ArmorBodyHide.Compute(built, SkinHideDistance * 0.01f); // 옷 밑의 몸 숨기기 (cm → m)
        if (hidden == null) { DestroyImmediate(built); return false; } // 취소

        // 겹쳐 입기 — 바깥 옷이 덮을 때 이 옷 숨기기 · 이 옷이 덮는 곳
        if (!ArmorBodyHide.ComputeLayerData(built, out int[] vertexBodyTriangles, out int[] coverBodyTriangles)) { DestroyImmediate(built); return false; } // 취소

        string meshPath = $"{Path.GetDirectoryName(stage.PrefabPath).Replace('\\', '/')}/{GetWornMeshName(stage.PrefabPath)}.asset";
        Mesh   wornMesh = ArmorSkinImport.SaveWornMesh(built, meshPath);
        DestroyImmediate(built);

        GameObject contents = PrefabUtility.LoadPrefabContents(stage.PrefabPath);
        bool success;
        try
        {
            EquipItem_Armor armor = contents.GetComponent<EquipItem_Armor>();
            armor.SetFit(wornMesh, boneNames, stage.FitTarget.localPosition, stage.FitTarget.localRotation, default, default);
            armor.ColliderFitBody = body.sharedMesh;
            armor.ColliderFitScale = stage.FitTarget.localScale;
            armor.ColliderFitMaterials = stage.FitTarget.GetComponentInChildren<MeshRenderer>(true).sharedMaterials;
            armor.SetFitBones(stage.BoneFit.GetFitBones());
            armor.SetFitSmoothness(stage.BoneFit.Smoothness);
            armor.SetFitClipGap(SkinClipGap);
            armor.SetBodyHide(hidden, SkinHideDistance);
            armor.SetLayerData(vertexBodyTriangles, coverBodyTriangles);
            PrefabUtility.SaveAsPrefabAsset(contents, stage.PrefabPath, out success);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        if (!success)
        {
            EditorUtility.DisplayDialog("Equip Item Setting", "프리팹 저장에 실패했습니다.", "확인");
            return false;
        }

        Debug.Log($"[Tools_EquipItemSetting] 저장 완료 — {Path.GetFileNameWithoutExtension(stage.PrefabPath)} (콜라이더 맞춤, 간격 {SkinClipGap:0.#}mm, 몸 숨기기 {SkinHideDistance:0.#}cm · 삼각형 {hidden.Length:N0}개)");
        return true;
    }

    // 크기 비율을 먼저 적용하고 맞출 위치에 해당하는 값을 프리팹에 저장
    private bool SaveFitValues(string prefabPath, EEquipFitMode mode, int meshIndex, Vector3 position, Quaternion rotation, float sizeRatio, Mesh wornMesh = null, string[] wornBones = null, ArmorArmPose armPose = null, List<FArmorFitBone> fitBones = null, Vector3? armorSizeRatio = null, float? fitSmoothness = null)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Transform root = contents.transform;
            EquipItem_Armor armor = contents.GetComponent<EquipItem_Armor>();
            if (Mathf.Abs(sizeRatio - 1f) > 0.0001f) Tools_ItemMaker.ScaleContents(contents, sizeRatio, armor != null); // 메쉬 · 모든 기준점 같은 비율 (옷은 메쉬 크기만)

            if (armor != null)
            {
                armor.SetFit(wornMesh, wornBones, position, rotation, armPose?.Left ?? default, armPose?.Right ?? default); // 바닥용 메쉬 위치는 그대로
                if (fitBones != null) armor.SetFitBones(fitBones);
                if (fitSmoothness.HasValue) armor.SetFitSmoothness(fitSmoothness.Value);
                if (armorSizeRatio.HasValue) // 옷의 축별 크기를 바닥용 메쉬에도 적용
                {
                    Transform armorMesh = root.GetChild(meshIndex);
                    armorMesh.localScale = Vector3.Scale(armorMesh.localScale, armorSizeRatio.Value);
                }
            }
            else if (mode == EEquipFitMode.Body)
            {
                root.GetChild(meshIndex).SetLocalPositionAndRotation(position, rotation);
            }
            else
            {
                Transform point = FindChild(root, GetPointName(mode));
                if (point == null) return false;
                SetPointPose(root, point, position, rotation);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath, out bool success);
            return success;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // 루트 기준 위치 · 회전으로 기준점 배치
    private void SetPointPose(Transform root, Transform point, Vector3 position, Quaternion rotation)
    {
        point.SetPositionAndRotation(root.TransformPoint(position), root.rotation * rotation);
    }

    // 저장 없이 맞춤 화면 닫기
    private void CancelFit()
    {
        StageUtility.GoToMainStage();
    }
}
