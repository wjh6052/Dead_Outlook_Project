using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum EEquipFitMode // 장착 맞춤 위치
{
    Body,      // 가방 · 조끼 몸 위치
    RightHand, // 오른손에 쥐는 위치
    LeftGrip,  // 양손 무기의 왼손 위치
    LeftHand,  // 한손 무기를 왼손에 쥐는 위치
    HolsterBack,  // 등 (양손 무기)
    HolsterHip_R, // 오른쪽 허리 (한손 무기)
    HolsterHip_L  // 왼쪽 허리 (한손 무기)
}

public enum EEquipFitPose // 장착 맞춤 자세
{
    TPose, // T 포즈 (Mannequin_GPT 휴머노이드 조정 자세)
    Stand, // 무기를 들고 서 있는 자세
    Aim    // 무기별 우클릭 자세
}

// Equip Item Setting 전용 화면 — 캐릭터와 아이템을 열린 씬과 분리해서 표시
public class EquipItemSettingStage : PreviewSceneStage
{
    public string        PrefabPath { get; private set; } // 저장할 프리팹 경로
    public EEquipFitMode FitMode    { get; private set; } // 맞출 위치
    public int           MeshIndex  { get; private set; } // 프리팹 안의 메쉬 자식 번호
    public Transform     ItemRoot   { get; private set; } // 소켓에 붙은 아이템 루트
    public Transform     FitTarget  { get; private set; } // 기즈모로 움직일 대상
    public GameObject    Character  { get; private set; } // 화면에 넣을 캐릭터 복사본
    public Transform     OriginalModel { get; private set; } // T 포즈를 가져올 기준 모델 (Mannequin_GPT)

    public float         BaseSize   { get; private set; } // 화면을 열 때 가장 긴 변 (cm)
    public float         SizeRatio  { get; private set; } = 1f; // 화면을 연 뒤 바꾼 크기 비율
    public Vector3       ArmorSizeRatio { get; private set; } = Vector3.one; // 화면을 연 뒤 바꾼 옷의 축별 크기 비율

    public ArmorArmPose  ArmPose    { get; private set; } // 옷 맞춤용 팔 자세 (옷만)
    public void SetArmPose(ArmorArmPose armPose) { ArmPose = armPose; }

    public IArmorBoneFit BoneFit    { get; private set; } // 옷 본 맞춤 (모자 제외)
    public void SetBoneFit(IArmorBoneFit boneFit) { BoneFit = boneFit; }

    public bool HasUnsavedFit => FitTarget != null
                                 && (Mathf.Abs(SizeRatio - 1f) > 0.0001f
                                     || (ArmorSizeRatio - Vector3.one).sqrMagnitude > 0.00000001f
                                     || (ArmPose != null && ArmPose.IsChanged)
                                     || (BoneFit != null && BoneFit.HasChanges)
                                     || (FitTarget.localPosition - StartPosition).sqrMagnitude > 0.0000000001f
                                     || Quaternion.Angle(FitTarget.localRotation, StartRotation) > 0.01f); // 화면을 연 뒤 움직였거나 크기를 바꿨는지

    private GameObject LightObject; // 화면 조명
    private Vector3    StartPosition; // 화면을 열 때 대상 위치
    private Quaternion StartRotation; // 화면을 열 때 대상 회전
    private Vector3    ArmorStartScale;  // 화면을 열 때 옷 메쉬 스케일
    private Vector3    ArmorBaseSize;    // 화면을 열 때 옷 메쉬 축별 크기 (cm)
    private Vector3    ArmorLocalCenter; // 옷 메쉬 중심 (맞출 대상 기준)


    protected override bool OnOpenStage()
    {
        if (!base.OnOpenStage()) return false;

        SceneManager.MoveGameObjectToScene(Character, scene);
        SceneManager.MoveGameObjectToScene(LightObject, scene);

        AssemblyReloadEvents.beforeAssemblyReload += CloseStage;
        EditorApplication.playModeStateChanged    += OnPlayModeChanged;
        return true;
    }

    protected override void OnCloseStage()
    {
        AssemblyReloadEvents.beforeAssemblyReload -= CloseStage;
        EditorApplication.playModeStateChanged    -= OnPlayModeChanged;

        BoneFit?.Dispose();
        BoneFit = null;

        base.OnCloseStage();
    }

    protected override GUIContent CreateHeaderContent()
    {
        return new GUIContent($"Equip Item Setting — {Path.GetFileNameWithoutExtension(PrefabPath)}");
    }


    // 화면에 넣을 내용 설정 — 화면을 열기 전에 호출
    public void SetContents(string prefabPath, EEquipFitMode fitMode, int meshIndex, Transform itemRoot, Transform fitTarget, GameObject character, Transform originalModel, GameObject lightObject, float baseSize)
    {
        BaseSize      = baseSize;
        SizeRatio     = 1f;
        PrefabPath    = prefabPath;
        FitMode       = fitMode;
        MeshIndex     = meshIndex;
        ItemRoot      = itemRoot;
        FitTarget     = fitTarget;
        Character     = character;
        OriginalModel = originalModel;
        LightObject   = lightObject;
        StartPosition = fitTarget.localPosition;
        StartRotation = fitTarget.localRotation;
        if (itemRoot.GetComponent<EquipItem_Armor>() != null) CaptureArmorSize();
    }

    // 옷 메쉬의 시작 크기 · 중심 기록
    private void CaptureArmorSize()
    {
        ArmorSizeRatio  = Vector3.one;
        ArmorStartScale = FitTarget.localScale;

        MeshFilter filter = FitTarget.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null) return;

        Matrix4x4 meshToTarget = FitTarget.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        Bounds    meshBounds   = filter.sharedMesh.bounds;
        Bounds    localBounds  = new Bounds(meshToTarget.MultiplyPoint3x4(meshBounds.min), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3((i & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                                         (i & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                                         (i & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
            localBounds.Encapsulate(meshToTarget.MultiplyPoint3x4(corner));
        }

        Vector3 scale = FitTarget.lossyScale;
        ArmorLocalCenter = localBounds.center;
        ArmorBaseSize    = Vector3.Scale(localBounds.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * 100f; // m → cm
    }

    // 지금 옷 크기 — x 양옆, y 높이, z 앞뒤 (cm)
    public Vector3 GetArmorSize() => ToScreenAxes(Vector3.Scale(ArmorBaseSize, ArmorSizeRatio));

    // 화면을 열 때 옷 크기 — x 양옆, y 높이, z 앞뒤 (cm)
    public Vector3 GetArmorBaseSize() => ToScreenAxes(ArmorBaseSize);

    // 옷 크기 변경 — 옷 중심 유지, 맞춘 본은 제자리
    public void ApplyArmorSize(Vector3 size)
    {
        int[]   axes  = GetScreenAxes();
        Vector3 ratio = ArmorSizeRatio;
        for (int i = 0; i < 3; i++)
            if (ArmorBaseSize[axes[i]] > 0f) ratio[axes[i]] = size[i] / ArmorBaseSize[axes[i]];

        if (BoneFit != null) BoneFit.KeepBonesInPlace(() => SetArmorScale(ratio));
        else                 SetArmorScale(ratio);
    }

    // 스케일 적용 — 커져도 옷 중심은 그 자리
    private void SetArmorScale(Vector3 ratio)
    {
        Vector3 center = FitTarget.TransformPoint(ArmorLocalCenter);
        FitTarget.localScale = Vector3.Scale(ArmorStartScale, ratio);
        FitTarget.position  += center - FitTarget.TransformPoint(ArmorLocalCenter);
        ArmorSizeRatio = ratio;
    }

    // 메쉬 축 값을 화면 기준 (양옆 · 높이 · 앞뒤) 순서로
    private Vector3 ToScreenAxes(Vector3 value)
    {
        int[] axes = GetScreenAxes();
        return new Vector3(value[axes[0]], value[axes[1]], value[axes[2]]);
    }

    // 화면의 양옆 · 높이 · 앞뒤와 가장 가까운 메쉬 축 번호
    private int[] GetScreenAxes()
    {
        Vector3[] screen = { Vector3.right, Vector3.up, Vector3.forward };
        Vector3[] local  = { FitTarget.right, FitTarget.up, FitTarget.forward };
        int[]     axes   = new int[3];
        bool[]    used   = new bool[3];

        for (int i = 0; i < 3; i++)
        {
            int   best    = 0;
            float bestDot = -1f;
            for (int axis = 0; axis < 3; axis++)
            {
                if (used[axis]) continue;

                float dot = Mathf.Abs(Vector3.Dot(screen[i], local[axis]));
                if (dot <= bestDot) continue;

                bestDot = dot;
                best    = axis;
            }
            axes[i]    = best;
            used[best] = true;
        }
        return axes;
    }

    // 화면의 아이템 크기 변경 — 메쉬 · 기준점을 같은 비율로, 기준점은 소켓에 유지
    public void ApplySizeRatio(float ratio)
    {
        float delta = ratio / SizeRatio;
        bool isArmor = ItemRoot.GetComponent<EquipItem_Armor>() != null; // 옷은 제자리에서 크기만
        Tools_ItemMaker.ScaleContents(ItemRoot.gameObject, delta, isArmor);
        ItemRoot.localPosition *= delta;
        SizeRatio = ratio;
    }

    // 플레이 시작 전 맞춤 화면 닫기
    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) CloseStage();
    }

    // 맞춤 화면 닫기
    private void CloseStage()
    {
        StageUtility.GoToMainStage();
    }
}
