using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 본 맞춤 화면 — 패널 버튼 · Scene 뷰 본 · 당기는 범위 표시
[InitializeOnLoad]
public static class ArmorFitBonePanel
{
    private const float BoneHandleSize  = 0.06f;  // 본 구체 크기 비율
    private const float BonePickScale   = 1.4f;   // 구체 클릭 범위 배율
    private const float BoneLineWidth   = 2f;     // 본 선 굵기
    private const float MinReachCm      = 1f;     // 범위 슬라이더 최소 (cm)
    private const float MaxReachCm      = 80f;    // 범위 슬라이더 최대 (cm)
    private const float MaxExtendCm     = 80f;    // 캡슐 길이 슬라이더 최대 (cm)
    private const float MaxBoxCm        = 150f;   // 박스 가로 · 깊이 슬라이더 최대 (cm)
    private const float MaxOffsetMm     = 50f;    // 간격 슬라이더 최대 (mm, ±)
    private const float SelectedAlpha   = 0.95f;  // 선택한 본의 캡슐 진하기
    private const float MirrorAlpha     = 0.4f;   // 반대쪽 본의 캡슐 진하기
    private const float AllAlpha        = 0.25f;  // 전체 표시 때 캡슐 진하기
    private const float OutsideDotSize  = 0.012f; // 범위 밖 정점 점 크기 비율
    private const int   MaxOutsideDots  = 3000;   // 한 번에 그릴 범위 밖 정점 수

    private static bool ShowOutsidePoints = true; // Scene 뷰에 범위 밖 정점(빨간 점) 표시

    private static readonly Color CenterColor   = new Color(0.3f, 0.95f, 0.45f); // 가운데 본
    private static readonly Color LeftColor     = new Color(0.3f, 0.65f, 1f);    // 왼쪽 본
    private static readonly Color RightColor    = new Color(1f, 0.4f, 0.4f);     // 오른쪽 본
    private static readonly Color SelectedColor = new Color(1f, 0.9f, 0.2f);     // 선택한 본
    private static readonly Color OutsideColor  = new Color(1f, 0.1f, 0.1f);     // 범위 밖 정점

    private static readonly string[] ShapeLabels = { "캡슐", "박스" }; // 모양 선택 (EArmorFitShape 순서)
    private static readonly float[] CapsuleRings = { 1f / 6f, 0.5f, 5f / 6f, 1f }; // 측정 단면과 끝 단면의 위치

    private const float MinRangeSize = 0.01f; // 스케일로 줄일 수 있는 최소 크기 (m)

    // 스케일 시작 때의 범위 값
    private struct FScaleStart
    {
        public float   Radius;      // 캡슐 반지름
        public float   Width;       // 박스 가로
        public float   Depth;       // 박스 깊이
        public float   StartExtend; // 본 시작 쪽 길이
        public float   EndExtend;   // 본 끝 쪽 길이
        public float   Length;      // 범위 전체 높이
        public Vector3 BoxSize;     // 추가 박스 크기
    }

    private static Transform LastReachTarget; // 직전에 범위를 표시한 본
    private static Transform   ScaleTarget;    // 스케일 중인 본 · 추가 박스 (없으면 null)
    private static FScaleStart ScaleStart;     // 스케일 시작 값
    private static bool        IsToolsHidden;  // 이 화면이 Unity 기본 도구를 숨겼는지


    static ArmorFitBonePanel()
    {
        Tools_EquipItemSetting.ArmorBoneFitCreator = (clothRoot, body, armorType, armor) => new ArmorFitBones(clothRoot, body, armorType, armor);
        SceneView.duringSceneGui += DrawScene;
    }

    private static bool AdjustVolumes; // 상세 편집 중에만 씬 핸들 표시

    // 패널 UI
    public static void DrawGUI(ArmorFitBones fit)
    {
        EditorGUILayout.Space(4);
        AdjustVolumes = EditorGUILayout.Foldout(AdjustVolumes, "부위별 콜라이더 조절", true);
        if (!AdjustVolumes) return;

        using (new EditorGUI.DisabledScope(fit.IsLocked))
        {
            GUILayout.BeginHorizontal();
            fit.IsSymmetric = GUILayout.Toggle(fit.IsSymmetric, "좌우 대칭");
            fit.ShowBody    = GUILayout.Toggle(fit.ShowBody, "마네킹 표시");
            fit.ShowReach   = GUILayout.Toggle(fit.ShowReach, "당기는 범위");
            GUILayout.EndHorizontal();

            if (fit.CanUseLegs) // 겉옷 · 상의 — 허벅지 · 종아리 본
            {
                bool useLegs = GUILayout.Toggle(fit.UseLegs, new GUIContent("다리 본", "허벅지 · 종아리 본 추가 — 긴 옷 밑단이 다리를 따라가게"));
                if (useLegs != fit.UseLegs) EditorApplication.delayCall += () => SetUseLegs(fit, useLegs);
            }

            DrawBoneRow(fit, bone => bone.Mirror == null);
            DrawBoneRow(fit, bone => bone.Mirror != null && bone.IsLeft && !ArmorFitBones.IsLegPart(bone.Human));  // 왼팔
            DrawBoneRow(fit, bone => bone.Mirror != null && !bone.IsLeft && !ArmorFitBones.IsLegPart(bone.Human)); // 오른팔
            DrawBoneRow(fit, bone => bone.Mirror != null && bone.IsLeft && ArmorFitBones.IsLegPart(bone.Human));   // 왼다리
            DrawBoneRow(fit, bone => bone.Mirror != null && !bone.IsLeft && ArmorFitBones.IsLegPart(bone.Human));  // 오른다리

            DrawReachSettings(fit);

            GUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(fit.IsGizmoLocked)) // T 포즈 기준 — 착용 결과 보기는 T 포즈에서만
                if (GUILayout.Button("본 초기화", GUILayout.Height(26))) EditorApplication.delayCall += () => ResetBones(fit);

            GUILayout.EndHorizontal();
        }


    }

    // 본 버튼 한 줄
    private static void DrawBoneRow(ArmorFitBones fit, System.Predicate<ArmorFitBones.FFitBone> filter)
    {
        if (!fit.Bones.Exists(filter)) return;

        GUILayout.BeginHorizontal();
        foreach (ArmorFitBones.FFitBone bone in fit.Bones)
        {
            if (!filter(bone)) continue;

            bool isSelected = Selection.activeTransform == bone.Fit;
            if (GUILayout.Toggle(isSelected, bone.Actual.name, "Button", GUILayout.MinWidth(0)) && !isSelected) fit.Select(bone);
        }
        GUILayout.EndHorizontal();
    }

    // 선택한 본의 범위 슬라이더 · 자동 계산 · 범위 밖 정점 수
    private static void DrawReachSettings(ArmorFitBones fit)
    {
        ArmorFitBones.FFitBone selected    = fit.Bones.Find(bone => bone.Fit == Selection.activeTransform);
        ArmorFitBones.FFitBox  selectedBox = fit.Boxes.Find(box => box.Box == Selection.activeTransform);

        // 선택이 바뀌면 입력칸 커서를 풀어, 이전 값이 새 본에 들어가지 않게
        bool isSameBone = Selection.activeTransform == LastReachTarget;
        if (!isSameBone)
        {
            LastReachTarget = Selection.activeTransform;
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
        }

        if (selectedBox != null) DrawExtraBox(fit, selectedBox, isSameBone);
        else if (selected != null)
        {
            DrawBoneReach(fit, selected, isSameBone);
            DrawBoxButtons(fit, selected, null);
        }
        else
        {
            EditorGUILayout.LabelField("모양", "-");
            EditorGUILayout.LabelField("범위 (cm)", "-");
            EditorGUILayout.LabelField("본 시작 쪽 (cm)", "-");
            EditorGUILayout.LabelField("본 끝 쪽 (cm)", "-");
        }

        EditorGUI.BeginChangeCheck();
        float smoothness = EditorGUILayout.Slider(new GUIContent("부드러움", "범위가 겹치는 곳을 섞는 정도 — 0 선명, 1 부드럽게"), fit.Smoothness, 0f, 1f);
        if (EditorGUI.EndChangeCheck()) fit.SetSmoothness(Mathf.Round(smoothness * 100f) / 100f);

        using (new EditorGUI.DisabledScope(fit.IsGizmoLocked)) // 몸을 재는 계산 — T 포즈에서만
            if (GUILayout.Button("범위 자동 계산")) EditorApplication.delayCall += () => AutoReach(fit);
        EditorGUILayout.LabelField("크기 조절", "Scene 뷰에서 R (스케일 도구)");
        EditorGUI.BeginChangeCheck();
        ShowOutsidePoints = EditorGUILayout.ToggleLeft($"범위 밖 정점 표시 ({fit.OutsidePoints.Count:N0}개)", ShowOutsidePoints);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
    }

    // 선택한 본의 슬라이더 — 사용자가 직접 조작할 때만 값 적용
    private static void DrawBoneReach(ArmorFitBones fit, ArmorFitBones.FFitBone bone, bool canApply)
    {
        EditorGUI.BeginChangeCheck();
        int shape = EditorGUILayout.Popup("모양", (int)bone.Shape, ShapeLabels);
        if (EditorGUI.EndChangeCheck() && canApply)
        {
            fit.SetShape(bone, (EArmorFitShape)shape);
            SceneView.RepaintAll();
        }

        if (bone.Shape == EArmorFitShape.Box) DrawBoxSize(fit, bone, canApply);
        else
        {
            EditorGUI.BeginChangeCheck();
            float reach = EditorGUILayout.Slider("범위 (cm)", bone.Radius * 100f, MinReachCm, MaxReachCm);
            if (EditorGUI.EndChangeCheck() && canApply && IsUserEditing())
            {
                fit.SetRadius(bone, Mathf.Round(reach * 10f) / 1000f);
                SceneView.RepaintAll();
            }
        }

        float boneLength = fit.GetBoneLength(bone) * 100f;
        float startCm    = bone.StartExtend * 100f;
        float endCm      = bone.EndExtend * 100f;

        EditorGUI.BeginChangeCheck();
        float nextStart = EditorGUILayout.Slider("본 시작 쪽 (cm)", startCm, -Mathf.Max(0f, boneLength + endCm), MaxExtendCm);
        float nextEnd   = EditorGUILayout.Slider("본 끝 쪽 (cm)", endCm, -Mathf.Max(0f, boneLength + startCm), MaxExtendCm);
        if (EditorGUI.EndChangeCheck() && canApply && IsUserEditing())
        {
            fit.SetExtend(bone, Mathf.Round(nextStart * 10f) / 1000f, Mathf.Round(nextEnd * 10f) / 1000f);
            SceneView.RepaintAll();
        }

        EditorGUI.BeginChangeCheck();
        float offset = EditorGUILayout.Slider(new GUIContent("간격 (mm)", "이 본을 따르는 옷을 본에서 밀어냄 (+) · 당김 (-) — 자동 맞춤 미리보기와 저장에 적용"), bone.Offset * 1000f, -MaxOffsetMm, MaxOffsetMm);
        if (EditorGUI.EndChangeCheck() && canApply && IsUserEditing()) fit.SetOffset(bone, Mathf.Round(offset) / 1000f);
    }

    // 박스 가로 · 깊이 슬라이더
    private static void DrawBoxSize(ArmorFitBones fit, ArmorFitBones.FFitBone bone, bool canApply)
    {
        EditorGUI.BeginChangeCheck();
        float width = EditorGUILayout.Slider("가로 (cm)", bone.Width * 100f, MinReachCm, MaxBoxCm);
        float depth = EditorGUILayout.Slider("깊이 (cm)", bone.Depth * 100f, MinReachCm, MaxBoxCm);
        if (EditorGUI.EndChangeCheck() && canApply && IsUserEditing())
        {
            fit.SetBoxSize(bone, Mathf.Round(width * 10f) / 1000f, Mathf.Round(depth * 10f) / 1000f);
            SceneView.RepaintAll();
        }
    }

    // 본의 추가 박스 드롭다운 · 박스 추가 — 첫 항목은 본, 고르면 바로 선택 (selectedBox: 지금 고른 박스, 본이면 null)
    private static void DrawBoxButtons(ArmorFitBones fit, ArmorFitBones.FFitBone bone, ArmorFitBones.FFitBox selectedBox)
    {
        List<ArmorFitBones.FFitBox> boxes = fit.Boxes.FindAll(box => box.Bone == bone);
        string[] labels = new string[boxes.Count + 1];
        labels[0] = $"본 ({bone.Actual.name})";
        for (int i = 0; i < boxes.Count; i++) labels[i + 1] = $"{(boxes[i].IsSphere ? "구" : "박스")} {i + 1}";

        GUILayout.BeginHorizontal();
        int current = selectedBox != null ? boxes.IndexOf(selectedBox) + 1 : 0;
        using (new EditorGUI.DisabledScope(boxes.Count == 0))
        {
            int next = EditorGUILayout.Popup("추가 박스", current, labels);
            if (next != current) Selection.activeTransform = next == 0 ? bone.Fit : boxes[next - 1].Box;
        }
        using (new EditorGUI.DisabledScope(fit.IsGizmoLocked)) // 본 위치에 만들어짐 — T 포즈에서만
        {
            if (GUILayout.Button("박스 추가", GUILayout.Width(70))) EditorApplication.delayCall += () => AddBox(fit, bone);
            if (GUILayout.Button("구 추가", GUILayout.Width(60))) EditorApplication.delayCall += () => AddBox(fit, bone, true);
        }
        GUILayout.EndHorizontal();
    }

    // 추가 박스 — 박스 드롭다운 · 크기 슬라이더 · 삭제
    private static void DrawExtraBox(ArmorFitBones fit, ArmorFitBones.FFitBox box, bool canApply)
    {
        DrawBoxButtons(fit, box.Bone, box);

        if (box.IsSphere) // 구 — 지름 하나
        {
            EditorGUI.BeginChangeCheck();
            float diameter = EditorGUILayout.Slider("지름 (cm)", box.Size.x * 100f, MinReachCm, MaxBoxCm);
            if (EditorGUI.EndChangeCheck() && canApply && IsUserEditing())
            {
                fit.SetBoxExtraSize(box, Vector3.one * (Mathf.Round(diameter * 10f) / 1000f));
                SceneView.RepaintAll();
            }

            using (new EditorGUI.DisabledScope(fit.IsGizmoLocked))
                if (GUILayout.Button("구 삭제")) EditorApplication.delayCall += () => RemoveBox(fit, box);
            return;
        }

        EditorGUI.BeginChangeCheck();
        float width  = EditorGUILayout.Slider("가로 (cm)", box.Size.x * 100f, MinReachCm, MaxBoxCm);
        float height = EditorGUILayout.Slider("높이 (cm)", box.Size.y * 100f, MinReachCm, MaxBoxCm);
        float depth  = EditorGUILayout.Slider("깊이 (cm)", box.Size.z * 100f, MinReachCm, MaxBoxCm);
        if (EditorGUI.EndChangeCheck() && canApply && IsUserEditing())
        {
            fit.SetBoxExtraSize(box, new Vector3(Mathf.Round(width * 10f), Mathf.Round(height * 10f), Mathf.Round(depth * 10f)) / 1000f);
            SceneView.RepaintAll();
        }

        using (new EditorGUI.DisabledScope(fit.IsGizmoLocked))
            if (GUILayout.Button("박스 삭제")) EditorApplication.delayCall += () => RemoveBox(fit, box);
    }

    // 박스 추가 (sphere: 구)
    private static void AddBox(ArmorFitBones fit, ArmorFitBones.FFitBone bone, bool sphere = false)
    {
        if (fit.IsDisposed || fit.IsGizmoLocked) return;

        fit.AddBox(bone, sphere);
        SceneView.RepaintAll();
    }

    // 박스 삭제
    private static void RemoveBox(ArmorFitBones fit, ArmorFitBones.FFitBox box)
    {
        if (fit.IsDisposed || fit.IsGizmoLocked || !fit.Boxes.Contains(box)) return;

        fit.RemoveBox(box);
        SceneView.RepaintAll();
    }

    // 슬라이더를 끌거나 입력칸에 입력 중인지
    private static bool IsUserEditing() => GUIUtility.hotControl != 0 || EditorGUIUtility.editingTextField;

    // 범위 자동 계산
    private static void AutoReach(ArmorFitBones fit)
    {
        if (fit.IsDisposed || fit.IsGizmoLocked) return;

        fit.AutoReach();
        SceneView.RepaintAll();
    }

    // 다리 본 켜기 · 끄기
    private static void SetUseLegs(ArmorFitBones fit, bool useLegs)
    {
        if (fit.IsDisposed) return;

        fit.SetUseLegs(useLegs);
        SceneView.RepaintAll();
    }

    // 본 초기화
    private static void ResetBones(ArmorFitBones fit)
    {
        if (fit.IsDisposed || fit.IsGizmoLocked) return;

        fit.ResetBones();
        SceneView.RepaintAll();
    }

    // Scene 뷰 본 표시 — 구체를 누르면 선택
    private static void DrawScene(SceneView view)
    {
        if (!AdjustVolumes || !(StageUtility.GetCurrentStage() is EquipItemSettingStage stage) || !(stage.BoneFit is ArmorFitBones fit) || fit.IsDisposed || fit.IsGizmoLocked)
        {
            SetToolsHidden(false);
            return;
        }

        CompareFunction savedTest = Handles.zTest;
        Color           savedColor = Handles.color;
        Handles.zTest = CompareFunction.Always; // 옷 안의 본도 보이게

        if (fit.ShowReach) DrawReach(fit);
        DrawScaleHandle(fit);

        foreach (ArmorFitBones.FFitBone bone in fit.Bones)
        {
            bool    isSelected = Selection.activeTransform == bone.Fit;
            Vector3 position   = bone.Fit.position;
            float   size       = HandleUtility.GetHandleSize(position) * BoneHandleSize;

            Handles.color = isSelected ? SelectedColor : GetBoneColor(bone);
            Handles.DrawLine(position, fit.GetTailPosition(bone), BoneLineWidth);

            if (isSelected) continue; // 선택한 본은 이동 도구를 가리지 않게
            if (Handles.Button(position, Quaternion.identity, size, size * BonePickScale, Handles.SphereHandleCap)) fit.Select(bone);
        }

        foreach (ArmorFitBones.FFitBox box in fit.Boxes) // 추가 박스는 가운데 네모를 누르면 선택
        {
            if (Selection.activeTransform == box.Box) continue;

            Vector3 position = box.Box.position;
            float   size     = HandleUtility.GetHandleSize(position) * BoneHandleSize;
            Handles.color = GetBoneColor(box.Bone);
            if (Handles.Button(position, box.Box.rotation, size, size * BonePickScale, Handles.CubeHandleCap)) Selection.activeTransform = box.Box;
        }

        Handles.color = savedColor;
        Handles.zTest = savedTest;
    }

    // 스케일 도구(R) — 본 · 추가 박스를 고르면 기본 손잡이 대신 범위 방향의 손잡이로 범위 크기만 조절 (본은 그대로)
    private static void DrawScaleHandle(ArmorFitBones fit)
    {
        ArmorFitBones.FFitBone bone = fit.Bones.Find(item => item.Fit == Selection.activeTransform);
        ArmorFitBones.FFitBox  box  = fit.Boxes.Find(item => item.Box == Selection.activeTransform);
        bool isScale = Tools.current == Tool.Scale && (bone != null || box != null);
        SetToolsHidden(isScale); // 본에 스케일이 걸리면 자식 본까지 늘어남
        if (!isScale)
        {
            ScaleTarget = null;
            return;
        }

        Vector3    center;
        Quaternion rotation;
        if (box != null)
        {
            center   = box.Box.position;
            rotation = box.Box.rotation;
        }
        else
        {
            fit.GetBoxFrame(bone, out Vector3 up, out _, out Vector3 forward);
            center   = (fit.GetCapsuleStart(bone) + fit.GetCapsuleEnd(bone)) * 0.5f;
            rotation = Quaternion.LookRotation(forward, up);
        }

        EditorGUI.BeginChangeCheck();
        Vector3 scale = Handles.ScaleHandle(Vector3.one, center, rotation, HandleUtility.GetHandleSize(center)); // 드래그 시작부터의 배율
        if (!EditorGUI.EndChangeCheck())
        {
            if (GUIUtility.hotControl == 0) ScaleTarget = null;
            return;
        }

        Transform target = box != null ? box.Box : bone.Fit;
        if (ScaleTarget != target)
        {
            ScaleTarget = target;
            ScaleStart  = CaptureScaleStart(fit, bone, box);
        }

        if (box != null && box.IsSphere) // 구 — 가장 많이 바뀐 축 배율로 지름 조절
        {
            float factor = scale.x;
            if (Mathf.Abs(scale.y - 1f) > Mathf.Abs(factor - 1f)) factor = scale.y;
            if (Mathf.Abs(scale.z - 1f) > Mathf.Abs(factor - 1f)) factor = scale.z;
            fit.SetBoxExtraSize(box, Vector3.one * Mathf.Max(ScaleStart.BoxSize.x * factor, MinRangeSize));
        }
        else if (box != null) fit.SetBoxExtraSize(box, Vector3.Max(Vector3.Scale(ScaleStart.BoxSize, scale), Vector3.one * MinRangeSize));
        else             ApplyBoneScale(fit, bone, scale);
        SceneView.RepaintAll();
    }

    // 스케일 시작 값 기록
    private static FScaleStart CaptureScaleStart(ArmorFitBones fit, ArmorFitBones.FFitBone bone, ArmorFitBones.FFitBox box)
    {
        if (box != null) return new FScaleStart { BoxSize = box.Size };

        return new FScaleStart
        {
            Radius      = bone.Radius,
            Width       = bone.Width,
            Depth       = bone.Depth,
            StartExtend = bone.StartExtend,
            EndExtend   = bone.EndExtend,
            Length      = Mathf.Max(0f, fit.GetBoneLength(bone) + bone.StartExtend + bone.EndExtend),
        };
    }

    // 본 범위에 배율 적용 — 가로(X) · 깊이(Z) · 높이(Y, 양 끝을 같은 만큼), 캡슐은 X · Z 중 더 바뀐 쪽이 반지름
    private static void ApplyBoneScale(ArmorFitBones fit, ArmorFitBones.FFitBone bone, Vector3 scale)
    {
        float delta = (Mathf.Max(0f, ScaleStart.Length * scale.y) - ScaleStart.Length) * 0.5f;
        fit.SetExtend(bone, ScaleStart.StartExtend + delta, ScaleStart.EndExtend + delta);

        if (bone.Shape == EArmorFitShape.Box)
        {
            fit.SetBoxSize(bone, Mathf.Max(MinRangeSize, ScaleStart.Width * scale.x), Mathf.Max(MinRangeSize, ScaleStart.Depth * scale.z));
            return;
        }

        float side = Mathf.Abs(scale.x - 1f) >= Mathf.Abs(scale.z - 1f) ? scale.x : scale.z;
        fit.SetRadius(bone, Mathf.Max(MinRangeSize, ScaleStart.Radius * side));
    }

    // Unity 기본 이동 · 회전 · 스케일 손잡이 숨김 — 이 화면이 숨긴 것만 되돌림
    private static void SetToolsHidden(bool isHidden)
    {
        if (isHidden == IsToolsHidden) return;

        Tools.hidden  = isHidden;
        IsToolsHidden = isHidden;
    }

    // 본 색 — 가운데 · 왼쪽 · 오른쪽
    private static Color GetBoneColor(ArmorFitBones.FFitBone bone)
    {
        return bone.Mirror == null ? CenterColor : bone.IsLeft ? LeftColor : RightColor;
    }

    // 당기는 범위 — 선택한 본은 진하게, 반대쪽은 연하게, 선택이 없으면 전체를 연하게
    private static void DrawReach(ArmorFitBones fit)
    {
        ArmorFitBones.FFitBone selected    = fit.Bones.Find(bone => bone.Fit == Selection.activeTransform);
        ArmorFitBones.FFitBox  selectedBox = fit.Boxes.Find(box => box.Box == Selection.activeTransform);

        foreach (ArmorFitBones.FFitBone bone in fit.Bones)
        {
            float alpha = selectedBox != null ? (bone == selectedBox.Bone ? MirrorAlpha : 0f)
                        : selected == null ? AllAlpha : bone == selected ? SelectedAlpha : bone == selected.Mirror ? MirrorAlpha : 0f;
            if (alpha <= 0f) continue;

            Color color = bone == selected ? SelectedColor : GetBoneColor(bone);
            color.a = alpha;
            Handles.color = color;
            if (bone.Shape == EArmorFitShape.Box) DrawBox(fit, bone);
            else DrawCapsule(fit.GetCapsuleStart(bone), fit.GetCapsuleEnd(bone), bone.Radius, bone.RadiusProfile);
        }

        foreach (ArmorFitBones.FFitBox box in fit.Boxes) // 추가 박스 — 선택한 박스 · 선택한 본의 박스는 진하게
        {
            bool  isSelected = box == selectedBox || (selectedBox == null && box.Bone == selected);
            float alpha = selectedBox != null ? (box == selectedBox ? SelectedAlpha : box == selectedBox.Mirror ? MirrorAlpha : 0f)
                        : selected == null ? AllAlpha : box.Bone == selected ? SelectedAlpha : box.Bone == selected.Mirror ? MirrorAlpha : 0f;
            if (alpha <= 0f) continue;

            Color color = isSelected ? SelectedColor : GetBoneColor(box.Bone);
            color.a = alpha;
            Handles.color = color;
            if (box.IsSphere) DrawCapsule(box.Box.position, box.Box.position, box.Size.x * 0.5f, Vector3.zero);
            else DrawBoxWire(box.Box.position, box.Box.right, box.Box.up, box.Box.forward, box.Size);
        }

        if (Event.current.type != EventType.Repaint) return;

        Transform space = fit.MeshTransform;
        if (!ShowOutsidePoints || space == null || fit.OutsidePoints.Count == 0) return;

        Handles.color = OutsideColor;
        int step = Mathf.Max(1, fit.OutsidePoints.Count / MaxOutsideDots);
        for (int i = 0; i < fit.OutsidePoints.Count; i += step)
        {
            Vector3 point = space.TransformPoint(fit.OutsidePoints[i]);
            Handles.DotHandleCap(0, point, Quaternion.identity, HandleUtility.GetHandleSize(point) * OutsideDotSize, EventType.Repaint);
        }
    }

    // 박스 와이어 — 높이가 없으면 1cm 두께
    private static void DrawBox(ArmorFitBones fit, ArmorFitBones.FFitBone bone)
    {
        fit.GetBoxFrame(bone, out Vector3 up, out Vector3 right, out Vector3 forward);
        Vector3 start  = fit.GetCapsuleStart(bone);
        Vector3 end    = fit.GetCapsuleEnd(bone);
        float   length = Vector3.Distance(start, end);
        Vector3 center = (start + end) * 0.5f;
        DrawBoxWire(center, right, up, forward, new Vector3(bone.Width, length, bone.Depth));
    }

    // 박스 와이어 — 가운데 · 방향 · 가로 · 높이 · 깊이
    private static void DrawBoxWire(Vector3 center, Vector3 right, Vector3 up, Vector3 forward, Vector3 size)
    {
        Vector3 x = right * (size.x * 0.5f), y = up * Mathf.Max(size.y * 0.5f, 0.005f), z = forward * (size.z * 0.5f);
        Vector3[] corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = center + ((i & 1) == 0 ? -x : x) + ((i & 2) == 0 ? -y : y) + ((i & 4) == 0 ? -z : z);

        for (int i = 0; i < 8; i++)
        {
            for (int bit = 1; bit < 8; bit <<= 1)
                if ((i & bit) == 0) Handles.DrawLine(corners[i], corners[i | bit]);
        }
    }

    // 캡슐 와이어 — 길이가 없으면 구
    private static void DrawCapsule(Vector3 start, Vector3 end, float radius, Vector3 profile)
    {
        Vector3 line = end - start;
        float startRadius = radius * ArmorFitBoneWeights.RadiusAt(profile, 0f);
        float length = line.magnitude;
        if (length == 0f)
        {
            Handles.DrawWireDisc(start, Vector3.right, startRadius);
            Handles.DrawWireDisc(start, Vector3.up, startRadius);
            Handles.DrawWireDisc(start, Vector3.forward, startRadius);
            return;
        }

        Vector3 axis  = line / length;
        Vector3 sideA = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 sideB = Vector3.Cross(sideA, axis).normalized;

        Vector3 previous = start;
        float previousRadius = startRadius;
        bool uniform = profile.x == profile.y && profile.y == profile.z;
        Handles.DrawWireDisc(start, axis, startRadius);
        foreach (float t in CapsuleRings)
        {
            if (uniform && t < 1f) continue;
            Vector3 center = Vector3.Lerp(start, end, t);
            float ringRadius = radius * ArmorFitBoneWeights.RadiusAt(profile, t);
            Handles.DrawWireDisc(center, axis, ringRadius);
            Handles.DrawLine(previous + sideA * previousRadius, center + sideA * ringRadius);
            Handles.DrawLine(previous - sideA * previousRadius, center - sideA * ringRadius);
            Handles.DrawLine(previous + sideB * previousRadius, center + sideB * ringRadius);
            Handles.DrawLine(previous - sideB * previousRadius, center - sideB * ringRadius);
            previous = center;
            previousRadius = ringRadius;
        }

        Handles.DrawWireArc(end, sideB, sideA, 180f, previousRadius);   // 끝쪽 반구
        Handles.DrawWireArc(end, -sideA, sideB, 180f, previousRadius);
        Handles.DrawWireArc(start, sideB, sideA, -180f, startRadius); // 시작쪽 반구
        Handles.DrawWireArc(start, -sideA, sideB, -180f, startRadius);
    }
}
