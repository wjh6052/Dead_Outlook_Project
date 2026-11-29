using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// 옷 본 맞춤 — 마네킹 뼈를 복사한 본을 옷에 맞추고, 본 저장으로 입는 메쉬 생성
public class ArmorFitBones : IArmorBoneFit
{
    private const string SymmetricKey = "DeadOutlook_ArmorFit_BoneSymmetric"; // 좌우 대칭 저장 키
    private const float  StubLength   = 0.05f;    // 끝 뼈의 길이 (m)
    private const float  SameDistance = 0.00001f; // 같은 위치로 볼 거리
    private const float  SameAngle    = 0.01f;    // 같은 회전으로 볼 각도
    private const string ReachKey      = "DeadOutlook_ArmorFit_ShowReach"; // 당기는 범위 표시 저장 키
    private const float  DefaultRadius = 0.08f;   // 메쉬가 없을 때 캡슐 반지름 (m) · 처음 시작 범위
    private const double ReachDelay    = 0.15;    // 범위 밖 정점 다시 계산 간격 (초)
    private const double OffsetPreviewDelay = 0.3; // 간격 미리보기 다시 계산 간격 (초)

    private static readonly HumanBodyBones[] UpperBones =
    {
        HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck,
        HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
        HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
    }; // 겉옷 · 상의 본

    private static readonly HumanBodyBones[] LowerBones =
    {
        HumanBodyBones.Hips,
        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
        HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
    }; // 하의 본

    private static readonly HumanBodyBones[] ShoeBones =
    {
        HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
        HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
    }; // 신발 본 — 종아리는 부츠 목이 따라가게

    private static readonly HumanBodyBones[] LegBones =
    {
        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
    }; // 겉옷 · 상의의 다리 본 (다리 본 체크)

    // 맞춤 본 하나
    public class FFitBone
    {
        public HumanBodyBones Human; // 휴머노이드 뼈 종류
        public Transform Fit;        // 사용자가 움직이는 본
        public Transform Actual;     // 마네킹의 실제 뼈
        public Collider Volume;      // 맞춤 화면의 부위별 콜라이더
        public Transform ActualTail; // 실제 뼈의 끝 방향 뼈
        public FFitBone  TailBone;   // 끝 방향의 맞춤 본 (없으면 null)
        public FFitBone  Mirror;     // 반대쪽 본 (가운데 본은 null)
        public FFitBone  Parent;     // 부모 맞춤 본 (없으면 null)
        public int       BodyIndex;  // 몸 메쉬의 뼈 번호
        public bool      IsLeft;     // 왼쪽 본인지
        public EArmorFitChain Chain; // 본이 속한 구역
        public Vector3    RestPosition;      // 실제 뼈의 T 포즈 위치
        public Quaternion RestRotation;      // 실제 뼈의 T 포즈 회전
        public Quaternion RestLocalRotation; // 실제 뼈의 T 포즈 로컬 회전
        public Vector3    RestLocalPosition; // 실제 뼈의 T 포즈 로컬 위치
        public Vector3    RestAxis;          // T 포즈의 뼈 끝 방향 (뼈 기준)
        public float      Radius;            // 메쉬를 당기는 캡슐 반지름 (m)
        public Vector3    RadiusProfile;     // 시작 · 중간 · 끝 구간 반지름 배율 (모두 0이면 단일 반지름)
        public float      StartExtend;       // 캡슐을 본 시작 쪽으로 늘린 길이 (m)
        public float      EndExtend;         // 캡슐을 본 끝 쪽으로 늘린 길이 (m)
        public int        ShoulderGroup;     // 어깨 묶음 — clavicle · upperarm (0 = 없음)
        public EArmorFitShape Shape;         // 당기는 범위 모양
        public float      Width;             // 박스 가로 (m)
        public float      Depth;             // 박스 깊이 (m)
        public Vector2    BoxCenterOffset;   // 본 축 기준 박스 중심의 오른쪽 · 앞쪽 거리 (m)
        public float      Offset;            // 이 본을 따르는 옷을 본에서 밀어낼 거리 (m), 음수면 당김
    }

    // 본에 더 붙인 박스 하나
    public class FFitBox
    {
        public Transform Box;    // 사용자가 움직이는 박스 (본의 자식)
        public FFitBone  Bone;   // 붙인 본
        public FFitBox   Mirror; // 반대쪽 박스 (없으면 null)
        public Vector3   Size;   // 가로 · 높이 · 깊이 (m)
        public bool      IsSphere; // 동그란 범위 (Size X = 지름)
    }

    // 본 상태 기록 — 옷 메쉬 기준
    private struct FBoneState
    {
        public Vector3[]    Positions; // 위치
        public Quaternion[] Rotations; // 회전
        public float[]      Radii;     // 캡슐 반지름
        public Vector3[]    RadiusProfiles; // 구간별 반지름 배율
        public float[]      StartExtends; // 본 시작 쪽 길이
        public float[]      EndExtends;   // 본 끝 쪽 길이
        public EArmorFitShape[] Shapes;   // 모양
        public float[]      Widths;       // 박스 가로
        public float[]      Depths;       // 박스 깊이
        public Vector2[]    BoxCenterOffsets; // 박스 중심
        public float[]      Offsets;      // 간격
        public Vector3[]    BoxPositions; // 추가 박스 위치 (본 기준)
        public Quaternion[] BoxRotations; // 추가 박스 회전 (본 기준)
        public Vector3[]    BoxSizes;     // 추가 박스 크기
        public float        Smoothness;   // 부드러움
        public Vector3      Scale;     // 옷 크기
    }

    private static readonly Vector3 DefaultBoxSize = new Vector3(0.2f, 0.1f, 0.2f); // 추가 박스 기본 크기 (m)
    private static readonly Vector3 DefaultSphereSize = Vector3.one * 0.12f;        // 추가 구 기본 지름 (m)
    private const float SphereHalfLength = 0.0005f; // 구를 길이 없는 캡슐로 넘길 때 반 길이 (m) — 0이면 계산에서 0으로 나눔

    public List<FFitBone> Bones { get; } = new List<FFitBone>(); // 맞춤 본 목록 (부모 먼저)
    public List<FFitBox>  Boxes { get; } = new List<FFitBox>();  // 추가 박스 목록
    public float Smoothness { get; private set; } // 범위가 겹치는 곳을 섞는 정도 (0 선명 ~ 1 부드럽게)
    public void SetSmoothness(float smoothness) { Smoothness = Mathf.Clamp01(smoothness); }
    public bool IsPreview  { get; private set; } // 동작 미리보기 중인지
    public bool IsPreviewEditable { get; private set; } // 착용 결과 보기 중 패널 값 수정 허용 (동작 재생 중이 아닐 때)
    public bool IsPreviewGizmoEditable { get; private set; } // 착용 결과 보기 중 Scene 뷰 끌기 · 몸을 재는 버튼 허용 (T 포즈일 때)
    public void SetPreviewEditable(bool editable, bool gizmoEditable) { IsPreviewEditable = editable; IsPreviewGizmoEditable = editable && gizmoEditable; }
    public bool IsLocked      => IsPreview && !IsPreviewEditable;      // 패널 값 수정 잠금
    public bool IsGizmoLocked => IsPreview && !IsPreviewGizmoEditable; // 본 · 범위 끌기 · 자동 계산 · 박스 잠금 (T 포즈 기준이라)
    public bool IsDisposed { get; private set; } // 화면이 닫혔는지
    public bool IsSymmetric
    {
        get => EditorPrefs.GetBool(SymmetricKey, true);
        set => EditorPrefs.SetBool(SymmetricKey, value);
    } // 좌우 대칭
    public bool ShowBody
    {
        get => IsBodyVisible;
        set
        {
            if (value == IsBodyVisible) return;

            IsBodyVisible = value;
            if (IsPreview) return;

            Body.enabled = value;
            if (value) ApplyBodyPose();
            else       RestoreBodyPose();
        }
    } // 마네킹 표시 — 켜면 맞춘 본의 자세
    public bool ShowReach
    {
        get => EditorPrefs.GetBool(ReachKey, true);
        set => EditorPrefs.SetBool(ReachKey, value);
    } // 당기는 범위 표시
    public List<Vector3> OutsidePoints { get; } = new List<Vector3>(); // 어떤 캡슐에도 없는 정점 (옷 메쉬 기준)
    public Transform MeshTransform
    {
        get
        {
            MeshFilter filter = ClothRoot != null ? ClothRoot.GetComponentInChildren<MeshFilter>(true) : null;
            return filter != null ? filter.transform : null;
        }
    } // 옷 메쉬의 Transform

    public bool CanSave    => BakedMesh != null && IsSameState(BakedState);
    public bool HasChanges => !IsSameState(OpenState);
    public bool IsOffsetPreview => OffsetPreviewObject != null; // 간격 미리보기 옷을 보여 주는 중인지
    public bool CanUseLegs => ArmorType == EArmorType.Outer || ArmorType == EArmorType.Top; // 다리 본을 켤 수 있는 옷인지
    public bool UseLegs    => Bones.Exists(bone => IsLegBone(bone.Human));                   // 다리 본이 있는지

    private readonly Transform           ClothRoot; // 옷 메쉬 오브젝트
    private readonly SkinnedMeshRenderer Body;      // 마네킹 몸
    private readonly Transform           BoneRoot;  // 본의 부모 — 옷의 위치 · 회전만 따라감 (크기 제외)
    private readonly Transform           Character; // 마네킹 — 박스 앞뒤 방향 기준
    private readonly Animator            Animator;  // 마네킹 애니메이터 — 뼈 찾기
    private readonly EArmorType          ArmorType; // 옷 종류

    private bool       IsBodyVisible;   // 마네킹 표시 체크 (기본 꺼짐)
    private Mesh       BakedMesh;       // 본 저장 결과
    private FBoneState BakedState;      // 본 저장 때의 상태
    private FBoneState OpenState;       // 화면을 열 때의 상태
    private Transform  TrackedTransform; // 대칭을 위해 지켜보는 본
    private Vector3    TrackedPosition; // 지켜보는 본의 직전 위치
    private Quaternion TrackedRotation; // 지켜보는 본의 직전 회전
    private FBoneState ReachState;      // 범위 밖 정점을 계산한 때의 상태
    private double     NextReachTime;   // 다음 범위 계산 시각
    private Transform  PreviewSelection; // 미리보기 전에 선택했던 본
    private GameObject   OffsetPreviewObject;   // 간격 미리보기 옷 (저장 안 됨)
    private Mesh         OffsetPreviewMesh;     // 간격 미리보기 메쉬
    private MeshRenderer HiddenClothRenderer;   // 미리보기 동안 숨긴 원래 옷 렌더러
    private FBoneState   OffsetPreviewState;    // 미리보기를 계산한 때의 상태
    private double       NextOffsetPreviewTime; // 다음 미리보기 계산 시각



    // 본 생성 — 저장된 본이 있으면 복원 후 바로 본 저장 상태로
    public ArmorFitBones(Transform clothRoot, SkinnedMeshRenderer body, EArmorType armorType, EquipItem_Armor armor)
    {
        ClothRoot = clothRoot;
        Body      = body;

        GameObject rootObject = new GameObject("Fit_Bones") { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(rootObject, clothRoot.gameObject.scene);
        BoneRoot = rootObject.transform;
        Animator  = body.GetComponentInParent<Animator>();
        Character = Animator.transform;
        BoneRoot.SetParent(Character, false);
        BoneRoot.SetPositionAndRotation(Character.position, Character.rotation);
        ArmorType = armorType;
        CreateBones(Animator, GetBoneList(armorType));

        SetSmoothness(armor.FitSmoothness);
        bool hasSaved = armor.ColliderFitBody == body.sharedMesh && armor.FitBones != null && armor.FitBones.Count > 0;
        MeshRenderer clothRenderer = clothRoot.GetComponentInChildren<MeshRenderer>(true);
        Transform hip = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        bool longCoat = armorType == EArmorType.Outer && hip != null && clothRenderer != null && clothRenderer.bounds.min.y < hip.position.y - 0.12f;
        if (CanUseLegs && (hasSaved ? HasSavedLegs(armor.FitBones) : longCoat)) CreateBones(Animator, LegBones); // 다리 본을 켜고 저장한 옷
        SetDefaultReach(Bones);
        if (hasSaved) RestoreBones(armor.FitBones);
        else AutoReach();

        IsBodyVisible = Body.enabled = true;
        OpenState = CaptureState();
        RefreshReach();
        Undo.undoRedoPerformed   += OnUndoRedo;
        EditorApplication.update += OnEditorUpdate;
    }

    // 화면을 닫을 때 정리
    public void Dispose()
    {
        IsDisposed = true;
        Undo.undoRedoPerformed   -= OnUndoRedo;
        EditorApplication.update -= OnEditorUpdate;
        ClearOffsetPreview(true);
        RestoreBodyPose();
        if (BakedMesh != null) Object.DestroyImmediate(BakedMesh);
        BakedMesh = null;
        if (BoneRoot != null) Object.DestroyImmediate(BoneRoot.gameObject);
    }

    public void DrawGUI() => ArmorFitBonePanel.DrawGUI(this);



    #region 본 생성

    // 옷 종류별 본 목록
    private static HumanBodyBones[] GetBoneList(EArmorType armorType)
    {
        switch (armorType)
        {
            case EArmorType.Bottom: return LowerBones;
            case EArmorType.Shoes:  return ShoeBones;
            case EArmorType.Hat:    return new[] { HumanBodyBones.Head };
            case EArmorType.Wrist:  return new[] { HumanBodyBones.LeftLowerArm };
            default:                return UpperBones;
        }
    }

    // 마네킹 뼈 위치에 맞춤 본 생성 — 뼈 계층 유지, 이미 있는 본에 이어 붙임
    private void CreateBones(Animator animator, HumanBodyBones[] humanBones)
    {
        Transform[] bodyBones = Body.bones;
        Dictionary<HumanBodyBones, FFitBone> byHuman = new Dictionary<HumanBodyBones, FFitBone>();
        Dictionary<Transform, FFitBone>      byBone  = new Dictionary<Transform, FFitBone>();
        List<FFitBone>                       added   = new List<FFitBone>();
        foreach (FFitBone existing in Bones)
        {
            byHuman[existing.Human] = existing;
            byBone[existing.Actual] = existing;
        }

        foreach (HumanBodyBones human in humanBones)
        {
            if (byHuman.ContainsKey(human)) continue;

            Transform actual = animator.GetBoneTransform(human);
            if (actual == null) continue;

            int bodyIndex = System.Array.IndexOf(bodyBones, actual);
            if (bodyIndex < 0) continue;

            GameObject boneObject = new GameObject($"Fit_{actual.name}") { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(boneObject, ClothRoot.gameObject.scene);
            FFitBone parentBone = FindParentBone(actual, byBone);
            boneObject.transform.SetParent(parentBone != null ? parentBone.Fit : BoneRoot, true);
            boneObject.transform.SetPositionAndRotation(actual.position, actual.rotation);

            FFitBone bone = new FFitBone
            {
                Human     = human,
                Fit       = boneObject.transform,
                Actual    = actual,
                Parent    = parentBone,
                BodyIndex = bodyIndex,
                IsLeft    = human.ToString().StartsWith("Left"),
                Chain     = GetChain(human),
                RestPosition      = actual.position,
                RestRotation      = actual.rotation,
                RestLocalRotation = actual.localRotation,
                RestLocalPosition = actual.localPosition,
                ShoulderGroup     = GetShoulderGroup(human),
                Shape             = GetDefaultShape(human),
            };
            Bones.Add(bone);
            added.Add(bone);
            byHuman[human] = bone;
            byBone[actual] = bone;
        }

        foreach (FFitBone bone in added)
        {
            HumanBodyBones tail = GetTailBone(bone.Human);
            if (tail != HumanBodyBones.LastBone)
            {
                bone.ActualTail = animator.GetBoneTransform(tail);
                byHuman.TryGetValue(tail, out bone.TailBone);
            }

            if (byHuman.TryGetValue(GetMirrorBone(bone.Human), out FFitBone mirror) && mirror != bone)
            {
                bone.Mirror   = mirror;
                mirror.Mirror = bone;
            }

            Transform actual = bone.Actual;
            Vector3   offset = bone.ActualTail != null
                ? bone.ActualTail.position - actual.position
                : (actual.position - actual.parent.position).normalized * StubLength;
            bone.RestAxis = Quaternion.Inverse(actual.rotation) * offset;
        }
    }

    // 다리 본인지 (다리 본 체크로 켜고 끄는 본)
    private static bool IsLegBone(HumanBodyBones human) => System.Array.IndexOf(LegBones, human) >= 0;

    // 다리 부위인지 — 허벅지 · 종아리 · 발 · 발가락 (패널 버튼 줄 나누기)
    public static bool IsLegPart(HumanBodyBones human)
    {
        switch (human)
        {
            case HumanBodyBones.LeftUpperLeg:  case HumanBodyBones.RightUpperLeg:
            case HumanBodyBones.LeftLowerLeg:  case HumanBodyBones.RightLowerLeg:
            case HumanBodyBones.LeftFoot:      case HumanBodyBones.RightFoot:
            case HumanBodyBones.LeftToes:      case HumanBodyBones.RightToes:
                return true;
            default:
                return false;
        }
    }

    // 저장된 본에 다리 본이 있는지
    private bool HasSavedLegs(List<FArmorFitBone> saved)
    {
        foreach (HumanBodyBones human in LegBones)
        {
            Transform actual = Animator.GetBoneTransform(human);
            if (actual != null && saved.Exists(entry => entry.BoneName == actual.name)) return true;
        }
        return false;
    }

    // 다리 본 켜기 · 끄기 — 켜면 새 다리 본만 자동 범위, 끄면 다리 본 · 붙인 박스 삭제 후 마네킹 다리 복원
    public void SetUseLegs(bool useLegs)
    {
        if (!CanUseLegs || IsPreview || useLegs == UseLegs) return;

        RestoreBodyPose(); // 새 본은 T 포즈 뼈 위치에서 시작
        if (useLegs)
        {
            CreateBones(Animator, LegBones);
            AutoReach(false); // 새 다리 본은 마네킹 단면에서 측정
        }
        else
        {
            foreach (FFitBox box in Boxes.FindAll(item => IsLegBone(item.Bone.Human))) DestroyBox(box);
            foreach (FFitBone bone in Bones.FindAll(item => IsLegBone(item.Human)))
            {
                if (bone.Fit != null) Object.DestroyImmediate(bone.Fit.gameObject);
                Bones.Remove(bone);
            }
        }

        if (IsBodyVisible) ApplyBodyPose();
        Track(GetFitTransform(Selection.activeTransform));
        NextReachTime = 0;
        SceneView.RepaintAll();
    }

    // 가장 가까운 부모 맞춤 본 — 없으면 null
    private FFitBone FindParentBone(Transform actual, Dictionary<Transform, FFitBone> byBone)
    {
        for (Transform parent = actual.parent; parent != null; parent = parent.parent)
            if (byBone.TryGetValue(parent, out FFitBone bone)) return bone;
        return null;
    }

    // 어깨 묶음 번호 — 구역이 달라도 clavicle과 upperarm은 섞음
    private static int GetShoulderGroup(HumanBodyBones bone)
    {
        switch (bone)
        {
            case HumanBodyBones.LeftShoulder:
            case HumanBodyBones.LeftUpperArm:
                return 1;
            case HumanBodyBones.RightShoulder:
            case HumanBodyBones.RightUpperArm:
                return 2;
            default:
                return 0;
        }
    }

    // 기본 범위 모양 — 목 · 머리는 박스, 나머지는 캡슐
    private static EArmorFitShape GetDefaultShape(HumanBodyBones bone)
    {
        switch (bone)
        {
            case HumanBodyBones.Neck:
            case HumanBodyBones.Head:
                return EArmorFitShape.Box;
            default:
                return EArmorFitShape.Capsule;
        }
    }

    // 뼈가 속한 구역 — 팔만 몸통과 분리
    private static EArmorFitChain GetChain(HumanBodyBones bone)
    {
        switch (bone)
        {
            case HumanBodyBones.LeftUpperArm:
            case HumanBodyBones.LeftLowerArm:
            case HumanBodyBones.LeftHand:
                return EArmorFitChain.LeftArm;
            case HumanBodyBones.RightUpperArm:
            case HumanBodyBones.RightLowerArm:
            case HumanBodyBones.RightHand:
                return EArmorFitChain.RightArm;
            default:
                return EArmorFitChain.Body;
        }
    }

    // 웨이트 계산용 구역 — 신발은 왼발 · 오른발을 섞지 않게 나눔
    private EArmorFitChain GetSegmentChain(FFitBone bone)
    {
        if (ArmorType != EArmorType.Shoes) return bone.Chain;
        return bone.IsLeft ? EArmorFitChain.LeftLeg : EArmorFitChain.RightLeg;
    }

    // 뼈가 향하는 다음 뼈
    private static HumanBodyBones GetTailBone(HumanBodyBones bone)
    {
        switch (bone)
        {
            case HumanBodyBones.Hips:          return HumanBodyBones.Spine;
            case HumanBodyBones.Spine:         return HumanBodyBones.Chest;
            case HumanBodyBones.Chest:         return HumanBodyBones.UpperChest;
            case HumanBodyBones.UpperChest:    return HumanBodyBones.Neck;
            case HumanBodyBones.Neck:          return HumanBodyBones.Head;
            case HumanBodyBones.LeftShoulder:  return HumanBodyBones.LeftUpperArm;
            case HumanBodyBones.LeftUpperArm:  return HumanBodyBones.LeftLowerArm;
            case HumanBodyBones.LeftLowerArm:  return HumanBodyBones.LeftHand;
            case HumanBodyBones.LeftHand:      return HumanBodyBones.LeftMiddleProximal;
            case HumanBodyBones.RightShoulder: return HumanBodyBones.RightUpperArm;
            case HumanBodyBones.RightUpperArm: return HumanBodyBones.RightLowerArm;
            case HumanBodyBones.RightLowerArm: return HumanBodyBones.RightHand;
            case HumanBodyBones.RightHand:     return HumanBodyBones.RightMiddleProximal;
            case HumanBodyBones.LeftUpperLeg:  return HumanBodyBones.LeftLowerLeg;
            case HumanBodyBones.LeftLowerLeg:  return HumanBodyBones.LeftFoot;
            case HumanBodyBones.LeftFoot:      return HumanBodyBones.LeftToes;
            case HumanBodyBones.RightUpperLeg: return HumanBodyBones.RightLowerLeg;
            case HumanBodyBones.RightLowerLeg: return HumanBodyBones.RightFoot;
            case HumanBodyBones.RightFoot:     return HumanBodyBones.RightToes;
            default:                           return HumanBodyBones.LastBone;
        }
    }

    // 반대쪽 뼈 — 가운데 뼈는 자기 자신
    private static HumanBodyBones GetMirrorBone(HumanBodyBones bone)
    {
        string boneName = bone.ToString();
        if (boneName.StartsWith("Left"))  boneName = "Right" + boneName.Substring(4);
        else if (boneName.StartsWith("Right")) boneName = "Left" + boneName.Substring(5);
        return (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), boneName);
    }

    #endregion



    #region 본 조작

    // 본의 부모를 옷의 위치 · 회전에 맞춤
    private void FollowCloth()
    {
        if (ClothRoot == null || BoneRoot == null) return;
        if (BoneRoot.position == Character.position && BoneRoot.rotation == Character.rotation) return;
        BoneRoot.SetPositionAndRotation(Character.position, Character.rotation);
        if (TrackedTransform != null) Track(TrackedTransform); // 옷을 따라간 이동은 대칭에 넣지 않음
    }

    // 옷 크기 변경 — 본은 마네킹 관절 기준이라 크기를 따라가지 않고 제자리 유지
    public void KeepBonesInPlace(System.Action resize)
    {
        FollowCloth();

        Vector3[]    positions = new Vector3[Bones.Count];
        Quaternion[] rotations = new Quaternion[Bones.Count];
        for (int i = 0; i < Bones.Count; i++)
        {
            positions[i] = Bones[i].Fit.position;
            rotations[i] = Bones[i].Fit.rotation;
        }

        resize();
        FollowCloth();

        for (int i = 0; i < Bones.Count; i++) // 부모부터
            Bones[i].Fit.SetPositionAndRotation(positions[i], rotations[i]);
        if (TrackedTransform != null) Track(TrackedTransform);
    }

    // 본 선택
    public void Select(FFitBone bone)
    {
        Selection.activeTransform = bone.Fit;
    }

    // 본을 마네킹 위치로 되돌림
    public void ResetBones()
    {
        foreach (FFitBone bone in Bones)
        {
            Undo.RecordObject(bone.Fit, "본 초기화");
            bone.Fit.SetPositionAndRotation(bone.RestPosition, bone.RestRotation);
        }
        Track(TrackedTransform);
        AutoReach(); // 처음 연 상태와 같은 몸 기준 범위로
    }

    // 본에 박스 추가 — 마네킹 방향으로 세움, 좌우 대칭이면 반대쪽 본에도 (sphere: 동그란 범위)
    public FFitBox AddBox(FFitBone bone, bool sphere = false)
    {
        Vector3 size = sphere ? DefaultSphereSize : DefaultBoxSize;
        FFitBox box = CreateBox(bone, size, sphere);
        box.Box.SetPositionAndRotation(bone.Fit.position, Character.rotation);

        if (IsSymmetric && bone.Mirror != null)
        {
            FFitBox mirror = CreateBox(bone.Mirror, size, sphere);
            mirror.Box.SetPositionAndRotation(bone.Mirror.Fit.position, Character.rotation);
            box.Mirror    = mirror;
            mirror.Mirror = box;
        }
        Selection.activeTransform = box.Box;
        return box;
    }

    // 박스 삭제 — 좌우 대칭이면 반대쪽도, 삭제 후 붙인 본 선택
    public void RemoveBox(FFitBox box)
    {
        FFitBox mirror = box.Mirror;
        DestroyBox(box);
        if (mirror != null)
        {
            if (IsSymmetric) DestroyBox(mirror);
            else             mirror.Mirror = null;
        }
        Selection.activeTransform = box.Bone.Fit;
    }

    // 추가 박스 크기 변경 — 좌우 대칭이면 반대쪽도
    public void SetBoxExtraSize(FFitBox box, Vector3 size)
    {
        if (box.IsSphere) size = Vector3.one * size.x; // 구는 둥근 모양 유지
        box.Size = size;
        if (IsSymmetric && box.Mirror != null) box.Mirror.Size = size;
    }

    // 본의 자식으로 박스 오브젝트 생성
    private FFitBox CreateBox(FFitBone bone, Vector3 size, bool sphere = false)
    {
        GameObject boxObject = new GameObject($"{(sphere ? "Fit_Sphere_" : "Fit_Box_")}{bone.Actual.name}") { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(boxObject, ClothRoot.gameObject.scene);
        boxObject.transform.SetParent(bone.Fit, false);

        FFitBox box = new FFitBox { Box = boxObject.transform, Bone = bone, Size = size, IsSphere = sphere };
        Boxes.Add(box);
        return box;
    }

    // 박스 오브젝트 제거
    private void DestroyBox(FFitBox box)
    {
        Boxes.Remove(box);
        if (box.Box != null) Object.DestroyImmediate(box.Box.gameObject);
    }

    // 캡슐 반지름 변경 — 좌우 대칭이면 반대쪽도
    public void SetRadius(FFitBone bone, float radius)
    {
        bone.Radius = radius;
        if (!IsSymmetric || bone.Mirror == null) return;

        bone.Mirror.Radius = radius;
        bone.Mirror.RadiusProfile = bone.RadiusProfile;
    }

    // 캡슐 길이 변경 — 좌우 대칭이면 반대쪽도
    public void SetExtend(FFitBone bone, float startExtend, float endExtend)
    {
        bone.StartExtend = startExtend;
        bone.EndExtend   = endExtend;
        if (!IsSymmetric || bone.Mirror == null) return;

        bone.Mirror.StartExtend = startExtend;
        bone.Mirror.EndExtend   = endExtend;
    }

    // 범위 모양 변경 — 크기는 비슷하게 바꿈, 좌우 대칭이면 반대쪽도
    public void SetShape(FFitBone bone, EArmorFitShape shape)
    {
        ChangeShape(bone, shape);
        if (IsSymmetric && bone.Mirror != null) ChangeShape(bone.Mirror, shape);
    }

    // 본 하나의 모양 변경
    private static void ChangeShape(FFitBone bone, EArmorFitShape shape)
    {
        if (bone.Shape == shape) return;

        if (shape == EArmorFitShape.Box) bone.Width = bone.Depth = Mathf.Max(bone.Radius, DefaultRadius * 0.25f) * 2f;
        else                             bone.Radius = Mathf.Max(bone.Width, bone.Depth) * 0.5f;
        bone.Shape = shape;
    }

    // 간격 변경 — 좌우 대칭이면 반대쪽도
    public void SetOffset(FFitBone bone, float offset)
    {
        bone.Offset = offset;
        if (IsSymmetric && bone.Mirror != null) bone.Mirror.Offset = offset;
    }

    // 박스 가로 · 깊이 변경 — 좌우 대칭이면 반대쪽도
    public void SetBoxSize(FFitBone bone, float width, float depth)
    {
        bone.Width = width;
        bone.Depth = depth;
        if (!IsSymmetric || bone.Mirror == null) return;

        bone.Mirror.Width = width;
        bone.Mirror.Depth = depth;
    }

    // 범위가 없는 본인지
    private static bool NeedsReach(FFitBone bone)
    {
        return bone.Shape == EArmorFitShape.Box ? bone.Width <= 0f || bone.Depth <= 0f : bone.Radius <= 0f;
    }

    // 범위 자동 계산 — 늘린 길이는 0에서 시작, 캡슐은 정점의 95%가 들어가는 반지름, 박스는 가로 · 깊이 · 높이, 좌우 대칭이면 양쪽 평균
    public void AutoReach(bool isAll = true)
    {
        List<FFitBone> targets = Bones.FindAll(bone => isAll || NeedsReach(bone));
        if (Body.sharedMesh == null || !Body.sharedMesh.isReadable)
        {
            SetDefaultReach(targets);
            return;
        }

        FollowCloth();
        Matrix4x4 worldToBody = Body.transform.worldToLocalMatrix;
        Mesh posed = new Mesh();
        ArmorFitBoneWeights.FReach[] reaches;
        try
        {
            ApplyBodyPose();
            Body.BakeMesh(posed);
            reaches = ArmorFitBoneWeights.MeasureBody(posed.vertices, Body.sharedMesh.boneWeights, BuildSegments(worldToBody, true), ArmorType == EArmorType.Wrist);
        }
        finally
        {
            if (!IsBodyVisible) RestoreBodyPose();
            Object.DestroyImmediate(posed);
        }
        for (int i = 0; i < Bones.Count; i++)
        {
            FFitBone bone = Bones[i];
            if (!targets.Contains(bone)) continue;

            bone.BoxCenterOffset = reaches[i].BoxCenterOffset;
            bone.RadiusProfile   = reaches[i].RadiusProfile;
            bone.StartExtend     = reaches[i].StartExtend;
            bone.EndExtend       = reaches[i].EndExtend;
            if (bone.Shape == EArmorFitShape.Box)
            {
                bone.Width = reaches[i].Width;
                bone.Depth = reaches[i].Depth;
            }
            else bone.Radius = reaches[i].Radius;
        }

        if (IsSymmetric)
        {
            foreach (FFitBone bone in targets)
            {
                FFitBone mirror = bone.Mirror;
                if (mirror == null || !bone.IsLeft || !targets.Contains(mirror) || mirror.Shape != bone.Shape) continue;

                if (bone.RadiusProfile != Vector3.zero || mirror.RadiusProfile != Vector3.zero)
                {
                    Vector3 left = bone.Radius * (bone.RadiusProfile == Vector3.zero ? Vector3.one : bone.RadiusProfile);
                    Vector3 right = mirror.Radius * (mirror.RadiusProfile == Vector3.zero ? Vector3.one : mirror.RadiusProfile);
                    Vector3 radii = (left + right) * 0.5f;
                    bone.Radius = mirror.Radius = Mathf.Max(radii.x, Mathf.Max(radii.y, radii.z));
                    bone.RadiusProfile = mirror.RadiusProfile = radii / bone.Radius;
                }
                else bone.Radius = mirror.Radius = (bone.Radius + mirror.Radius) * 0.5f;
                bone.Width       = mirror.Width       = (bone.Width + mirror.Width) * 0.5f;
                bone.Depth       = mirror.Depth       = (bone.Depth + mirror.Depth) * 0.5f;
                bone.StartExtend = mirror.StartExtend = (bone.StartExtend + mirror.StartExtend) * 0.5f;
                bone.EndExtend   = mirror.EndExtend   = (bone.EndExtend + mirror.EndExtend) * 0.5f;
            }
        }
        foreach (FFitBone bone in targets)
        {
            GetCapsule(bone, out Vector3 start, out Vector3 end);
            GetBoxFrame(bone, out Vector3 up, out _, out Vector3 forward);
            SyncCollider(bone, start, end, up, forward);
        }
        NextReachTime = 0;
    }

    // 기본 범위 — 캡슐 반지름 DefaultRadius, 박스 그 두 배, 늘린 길이 0 (처음 열기 · 본 초기화 · 메쉬 없을 때)
    private void SetDefaultReach(List<FFitBone> targets)
    {
        foreach (FFitBone bone in targets)
        {
            bone.Radius      = DefaultRadius;
            bone.RadiusProfile = Vector3.zero;
            bone.Width       = bone.Depth = DefaultRadius * 2f;
            bone.BoxCenterOffset = Vector2.zero;
            bone.StartExtend = bone.EndExtend = 0f;
        }
        NextReachTime = 0; // 범위 밖 정점 다시 계산
    }

    // 범위 밖 정점 다시 계산
    private void RefreshReach()
    {
        ReachState    = CaptureState();
        NextReachTime = EditorApplication.timeSinceStartup + ReachDelay;
        OutsidePoints.Clear();

        MeshFilter filter = ClothRoot.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null) return;

        Matrix4x4 worldToBody = Body.transform.worldToLocalMatrix;
        OutsidePoints.AddRange(ArmorFitBoneWeights.FindOutside(filter.sharedMesh, worldToBody * filter.transform.localToWorldMatrix, BuildSegments(worldToBody)));
        SceneView.RepaintAll();
    }

    // 캡슐 시작 위치 — 본 시작점에서 늘린 길이만큼
    public Vector3 GetCapsuleStart(FFitBone bone)
    {
        GetCapsule(bone, out Vector3 start, out _);
        return start;
    }

    // 캡슐 끝 위치 — 본 끝점에서 늘린 길이만큼
    public Vector3 GetCapsuleEnd(FFitBone bone)
    {
        GetCapsule(bone, out _, out Vector3 end);
        return end;
    }

    // 본 구간 길이 (m)
    public float GetBoneLength(FFitBone bone) => (GetBoneEnd(bone) - bone.Fit.position).magnitude;

    // 본 구간의 끝 — 손은 손목 지점의 구
    private Vector3 GetBoneEnd(FFitBone bone)
    {
        bool isArmEnd = bone.Chain != EArmorFitChain.Body && bone.TailBone == null; // 소매는 손목에서 끝남 — 손 본이 밑단을 잡지 않게
        return isArmEnd ? bone.Fit.position : GetTailPosition(bone);
    }

    // 늘린 길이까지 반영한 캡슐 양 끝 — 길이는 0보다 짧아지지 않음
    private void GetCapsule(FFitBone bone, out Vector3 start, out Vector3 end, bool measuring = false)
    {
        Vector3 axis = (GetTailPosition(bone) - bone.Fit.position).normalized;
        float startExtend = measuring ? 0f : bone.StartExtend;
        float endExtend   = measuring ? 0f : bone.EndExtend;
        start = bone.Fit.position - axis * startExtend;
        end   = GetBoneEnd(bone) + axis * endExtend;

        if (ArmorType == EArmorType.Wrist)
        {
            end = GetTailPosition(bone) + axis * endExtend;
            start = end - axis * (0.03f + startExtend + endExtend);
        }

        if (Vector3.Dot(end - start, axis) < 0f) start = end = (start + end) * 0.5f;
        if (!measuring && bone.Shape == EArmorFitShape.Box && bone.BoxCenterOffset != Vector2.zero)
        {
            GetBoxFrame(bone, out _, out Vector3 right, out Vector3 forward);
            Vector3 offset = right * bone.BoxCenterOffset.x + forward * bone.BoxCenterOffset.y;
            start += offset;
            end += offset;
        }
    }

    // 본 구간 목록 — 몸 메쉬 공간
    private List<ArmorFitBoneWeights.FBoneSegment> BuildSegments(Matrix4x4 worldToBody, bool measuring = false)
    {
        List<ArmorFitBoneWeights.FBoneSegment> segments = new List<ArmorFitBoneWeights.FBoneSegment>(Bones.Count);
        foreach (FFitBone bone in Bones)
        {
            GetBoxFrame(bone, out Vector3 up, out Vector3 right, out Vector3 forward);
            GetCapsule(bone, out Vector3 a, out Vector3 b, measuring);
            if (!measuring) SyncCollider(bone, a, b, up, forward);
            segments.Add(new ArmorFitBoneWeights.FBoneSegment
            {
                BoneIndex     = bone.BodyIndex,
                Start         = worldToBody.MultiplyPoint3x4(a),
                End           = worldToBody.MultiplyPoint3x4(b),
                Joint         = worldToBody.MultiplyPoint3x4(bone.Fit.position),
                Chain         = GetSegmentChain(bone),
                Shape         = bone.Shape,
                Radius        = bone.Radius,
                RadiusProfile = measuring ? Vector3.zero : bone.RadiusProfile,
                UseLimbProfile = ArmorType != EArmorType.Wrist && (IsLegBone(bone.Human)
                    || bone.Human == HumanBodyBones.LeftUpperArm || bone.Human == HumanBodyBones.RightUpperArm
                    || bone.Human == HumanBodyBones.LeftLowerArm || bone.Human == HumanBodyBones.RightLowerArm),
                UseBoxCenter = bone.Human == HumanBodyBones.Hips || bone.Human == HumanBodyBones.Spine
                    || bone.Human == HumanBodyBones.Chest || bone.Human == HumanBodyBones.UpperChest,
                Up            = worldToBody.MultiplyVector(up).normalized,
                Right         = worldToBody.MultiplyVector(right).normalized,
                Forward       = worldToBody.MultiplyVector(forward).normalized,
                HalfWidth     = bone.Width * 0.5f,
                HalfDepth     = bone.Depth * 0.5f,
                ShoulderGroup = bone.ShoulderGroup,
                Offset        = bone.Offset,
                BoneEnd       = worldToBody.MultiplyPoint3x4(GetBoneEnd(bone)),
            });
        }

        foreach (FFitBox box in Boxes)
        {
            Vector3 center = box.Box.position;
            if (box.IsSphere) // 구 — 아주 짧은 캡슐 (반지름 = 지름 / 2)
            {
                Vector3 tiny = box.Box.up * SphereHalfLength;
                segments.Add(new ArmorFitBoneWeights.FBoneSegment
                {
                    BoneIndex     = box.Bone.BodyIndex,
                    Start         = worldToBody.MultiplyPoint3x4(center - tiny),
                    End           = worldToBody.MultiplyPoint3x4(center + tiny),
                    Joint         = worldToBody.MultiplyPoint3x4(box.Bone.Fit.position),
                    Chain         = GetSegmentChain(box.Bone),
                    Shape         = EArmorFitShape.Capsule,
                    Radius        = box.Size.x * 0.5f,
                    ShoulderGroup = box.Bone.ShoulderGroup,
                    IsExtra       = true,
                    Offset        = box.Bone.Offset,
                    BoneEnd       = worldToBody.MultiplyPoint3x4(GetBoneEnd(box.Bone)),
                });
                continue;
            }
            Vector3 half   = box.Box.up * (box.Size.y * 0.5f);
            segments.Add(new ArmorFitBoneWeights.FBoneSegment
            {
                BoneIndex     = box.Bone.BodyIndex,
                Start         = worldToBody.MultiplyPoint3x4(center - half),
                End           = worldToBody.MultiplyPoint3x4(center + half),
                Joint         = worldToBody.MultiplyPoint3x4(box.Bone.Fit.position),
                Chain         = GetSegmentChain(box.Bone),
                Shape         = EArmorFitShape.Box,
                Up            = worldToBody.MultiplyVector(box.Box.up).normalized,
                Right         = worldToBody.MultiplyVector(box.Box.right).normalized,
                Forward       = worldToBody.MultiplyVector(box.Box.forward).normalized,
                HalfWidth     = box.Size.x * 0.5f,
                HalfDepth     = box.Size.z * 0.5f,
                ShoulderGroup = box.Bone.ShoulderGroup,
                IsExtra       = true,
                Offset        = box.Bone.Offset,
                BoneEnd       = worldToBody.MultiplyPoint3x4(GetBoneEnd(box.Bone)),
            });
        }
        return segments;
    }

    private void SyncCollider(FFitBone bone, Vector3 start, Vector3 end, Vector3 up, Vector3 forward)
    {
        bool box = bone.Shape == EArmorFitShape.Box;
        if (bone.Volume == null || box != (bone.Volume is BoxCollider))
        {
            if (bone.Volume != null) Object.DestroyImmediate(bone.Volume.gameObject);
            var go = new GameObject(bone.Actual.name + "_FitCollider") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(go, bone.Fit.gameObject.scene);
            go.transform.SetParent(bone.Fit, false);
            bone.Volume = box ? (Collider)go.AddComponent<BoxCollider>() : go.AddComponent<CapsuleCollider>();
            bone.Volume.enabled = false; // 게임 물리에 참여하지 않는 편집용 볼륨
        }
        bone.Volume.transform.SetPositionAndRotation((start + end) * 0.5f, Quaternion.LookRotation(forward, up));
        float length = Vector3.Distance(start, end);
        if (bone.Volume is BoxCollider block) block.size = new Vector3(bone.Width, Mathf.Max(0.01f, length), bone.Depth);
        else if (bone.Volume is CapsuleCollider capsule)
        {
            capsule.radius = bone.Radius; // 측정된 팔 · 다리는 가장 굵은 단면까지 포함
            capsule.height = length + bone.Radius * 2f;
        }
    }

    // 박스 방향 — 높이는 본 방향, 깊이는 마네킹 앞뒤 방향
    public void GetBoxFrame(FFitBone bone, out Vector3 up, out Vector3 right, out Vector3 forward)
    {
        up = GetTailPosition(bone) - bone.Fit.position;
        if (up.sqrMagnitude < SameDistance * SameDistance) up = GetAimedRotation(bone) * bone.RestAxis;
        up = up.normalized;

        forward = Vector3.ProjectOnPlane(Character.forward, up);
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(Character.up, up); // 본이 앞을 향하면 위를 깊이로
        forward = forward.normalized;
        right   = Vector3.Cross(up, forward);
    }

    // 끝 위치 — 끝 본이 있으면 그 위치, 없으면 마네킹 뼈 길이만큼
    public Vector3 GetTailPosition(FFitBone bone)
    {
        if (bone.TailBone != null) return bone.TailBone.Fit.position;

        return bone.Fit.position + GetAimedRotation(bone) * bone.RestAxis;
    }

    // 위치로 옮긴 방향까지 반영한 본 회전
    public Quaternion GetAimedRotation(FFitBone bone) => GetAimCorrection(bone) * bone.Fit.rotation;

    // 본 방향 보정값 — 끝 본을 향하도록 돌리고, 자식은 부모가 돌아간 만큼 함께 돌아감
    private Quaternion GetAimCorrection(FFitBone bone)
    {
        Quaternion parent = bone.Parent != null ? GetAimCorrection(bone.Parent) : Quaternion.identity;
        if (bone.TailBone == null) return parent;

        Vector3 placedAxis = bone.TailBone.Fit.position - bone.Fit.position;
        if (placedAxis.sqrMagnitude < SameDistance * SameDistance) return parent; // 본이 겹쳐 방향을 알 수 없음

        return Quaternion.FromToRotation(parent * bone.Fit.rotation * bone.RestAxis, placedAxis) * parent;
    }

    // 마네킹 관절을 맞춘 본의 위치 · 방향으로 (화면 표시용)
    private void ApplyBodyPose()
    {
        bool isChanged = false;
        foreach (FFitBone bone in Bones) // 부모부터
        {
            Quaternion aimed    = GetAimedRotation(bone);
            Vector3    position = bone.Fit.position;
            if (Quaternion.Angle(bone.Actual.rotation, aimed) < SameAngle
                && (bone.Actual.position - position).sqrMagnitude < SameDistance * SameDistance) continue;

            bone.Actual.SetPositionAndRotation(position, aimed);
            isChanged = true;
        }
        if (isChanged) SceneView.RepaintAll();
    }

    // 마네킹을 T 포즈로 되돌림
    private void RestoreBodyPose()
    {
        foreach (FFitBone bone in Bones)
            if (bone.Actual != null) bone.Actual.SetLocalPositionAndRotation(bone.RestLocalPosition, bone.RestLocalRotation);
    }

    // 에디터 갱신 — 좌우 대칭 후 마네킹 자세 반영
    private void OnEditorUpdate()
    {
        SyncMirror();
        if (ClothRoot == null) return;
        if (IsPreview) // 착용 결과 보기 — 자세 · 옷 표시는 그대로, 수정 허용이면 범위 밖 정점만 갱신
        {
            if (IsPreviewGizmoEditable && ShowReach && EditorApplication.timeSinceStartup >= NextReachTime && !IsSameState(ReachState)) RefreshReach();
            return;
        }

        if (IsBodyVisible) ApplyBodyPose();
        if (ShowReach && EditorApplication.timeSinceStartup >= NextReachTime && !IsSameState(ReachState)) RefreshReach();
        UpdateOffsetPreview();
    }

    // 간격 미리보기 갱신 — 간격이 있으면 바뀐 뒤 일정 간격으로 다시 계산, 없으면 원래 옷 표시
    private void UpdateOffsetPreview()
    {
        if (!Bones.Exists(bone => Mathf.Abs(bone.Offset) > 0f))
        {
            if (OffsetPreviewObject != null) ClearOffsetPreview(true);
            return;
        }
        if (EditorApplication.timeSinceStartup < NextOffsetPreviewTime) return;
        if (OffsetPreviewObject != null && IsSameState(OffsetPreviewState)) return;

        RefreshOffsetPreview();
    }

    // 간격을 적용한 옷을 원래 옷 자리에 표시 — 본 저장과 같은 웨이트 계산
    private void RefreshOffsetPreview()
    {
        OffsetPreviewState    = CaptureState();
        NextOffsetPreviewTime = EditorApplication.timeSinceStartup + OffsetPreviewDelay;

        MeshFilter filter = ClothRoot.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null) return;

        Matrix4x4 worldToBody = Body.transform.worldToLocalMatrix;
        Vector3[] positions   = ArmorFitBoneWeights.BuildOffsetPreview(filter.sharedMesh, worldToBody * filter.transform.localToWorldMatrix, Body.bones.Length, BuildSegments(worldToBody), Smoothness);
        if (positions == null)
        {
            ClearOffsetPreview(true);
            return;
        }

        if (OffsetPreviewObject == null) CreateOffsetPreview(filter);
        OffsetPreviewMesh.vertices = positions;
        OffsetPreviewMesh.RecalculateBounds();
        SceneView.RepaintAll();
    }

    // 미리보기 오브젝트 생성 — 원래 옷의 자식, 같은 재질, 원래 옷은 숨김
    private void CreateOffsetPreview(MeshFilter filter)
    {
        Mesh readable = ArmorWeightBuilder.GetReadable(filter.sharedMesh, out bool isCopy);
        OffsetPreviewMesh = Object.Instantiate(readable);
        OffsetPreviewMesh.hideFlags = HideFlags.HideAndDontSave;
        if (isCopy) Object.DestroyImmediate(readable);

        OffsetPreviewObject = new GameObject("Fit_OffsetPreview") { hideFlags = HideFlags.HideAndDontSave };
        SceneManager.MoveGameObjectToScene(OffsetPreviewObject, filter.gameObject.scene);
        OffsetPreviewObject.transform.SetParent(filter.transform, false);
        OffsetPreviewObject.layer = filter.gameObject.layer;
        SceneVisibilityManager.instance.DisablePicking(OffsetPreviewObject, true); // 클릭해도 선택되지 않게

        OffsetPreviewObject.AddComponent<MeshFilter>().sharedMesh = OffsetPreviewMesh;
        MeshRenderer clothRenderer = filter.GetComponent<MeshRenderer>();
        if (clothRenderer == null) return;

        OffsetPreviewObject.AddComponent<MeshRenderer>().sharedMaterials = clothRenderer.sharedMaterials;
        clothRenderer.enabled = false;
        HiddenClothRenderer   = clothRenderer;
    }

    // 미리보기 정리 — showCloth면 숨겼던 원래 옷 다시 표시 (착용 결과 보기 중에는 그대로)
    private void ClearOffsetPreview(bool showCloth)
    {
        if (OffsetPreviewObject != null) Object.DestroyImmediate(OffsetPreviewObject);
        if (OffsetPreviewMesh != null) Object.DestroyImmediate(OffsetPreviewMesh);
        OffsetPreviewObject = null;
        OffsetPreviewMesh   = null;

        if (showCloth && HiddenClothRenderer != null) HiddenClothRenderer.enabled = true;
        HiddenClothRenderer = null;
    }

    // 좌우 대칭 — 선택한 본의 변화량을 반대쪽 본에 거울로 적용
    private void SyncMirror()
    {
        if (IsGizmoLocked || ClothRoot == null) return;
        FollowCloth();

        Transform active = GetFitTransform(Selection.activeTransform);
        if (active != TrackedTransform)
        {
            Track(active);
            return;
        }
        if (active == null) return;

        Vector3    move = active.position - TrackedPosition;
        Quaternion turn = active.rotation * Quaternion.Inverse(TrackedRotation);
        if (move.sqrMagnitude < SameDistance * SameDistance && Quaternion.Angle(active.rotation, TrackedRotation) < SameAngle) return;

        Track(active);
        Transform mirror = GetMirrorTransform(active);
        if (!IsSymmetric || mirror == null) return;

        Undo.RecordObject(mirror, "본 맞춤");
        mirror.position += new Vector3(-move.x, move.y, move.z);
        mirror.rotation  = new Quaternion(turn.x, -turn.y, -turn.z, turn.w) * mirror.rotation;
        SceneView.RepaintAll();
    }

    // 지켜볼 본의 현재 값 기록
    private void Track(Transform target)
    {
        TrackedTransform = target;
        if (target == null) return;

        TrackedPosition = target.position;
        TrackedRotation = target.rotation;
    }

    // 맞춤 본 · 추가 박스인지
    public bool IsFitTransform(Transform target) => GetFitTransform(target) != null;

    // 맞춤 본이나 추가 박스면 그대로, 아니면 null
    private Transform GetFitTransform(Transform target)
    {
        if (target == null) return null;
        return Bones.Exists(bone => bone.Fit == target) || Boxes.Exists(box => box.Box == target) ? target : null;
    }

    // 반대쪽 본 · 박스 — 없으면 null
    private Transform GetMirrorTransform(Transform target)
    {
        FFitBone bone = Bones.Find(item => item.Fit == target);
        if (bone != null) return bone.Mirror?.Fit;

        FFitBox box = Boxes.Find(item => item.Box == target);
        return box?.Mirror?.Box;
    }

    // 되돌리기 후 대칭 기준 갱신
    private void OnUndoRedo()
    {
        if (TrackedTransform != null) Track(TrackedTransform);
    }

    // 동작 미리보기 중 본 숨김 · 잠금
    public void SetPreview(bool isPreview)
    {
        if (isPreview) RestoreBodyPose(); // 재생은 T 포즈 기준
        if (isPreview) ClearOffsetPreview(false); // 원래 옷은 착용 결과 보기가 숨김 — 돌아오면 다시 계산

        bool wasPreview = IsPreview;
        IsPreview    = isPreview;
        if (!isPreview) IsPreviewEditable = IsPreviewGizmoEditable = false; // 보기를 끝내면 다음 보기는 잠금부터
        Body.enabled = isPreview || IsBodyVisible; // 재생 중에는 항상 표시
        if (isPreview && !wasPreview)
        {
            PreviewSelection = GetFitTransform(Selection.activeTransform);
            if (PreviewSelection != null) Selection.activeTransform = ClothRoot;
        }
        Track(null);

        if (isPreview) return;

        if (IsBodyVisible) ApplyBodyPose();
        if (PreviewSelection != null) Selection.activeTransform = PreviewSelection; // 돌아오면 선택했던 본 다시 선택
        PreviewSelection = null;
    }

    #endregion



    #region 본 저장

    // 본 저장 — 마네킹을 T 포즈로 잠시 되돌려 계산 후 자세 복귀
    public bool Bake(out string error)
    {
        bool isPosed = IsBodyVisible && !IsPreview;
        if (isPosed) RestoreBodyPose();

        bool isDone = BakeAtRestPose(out error);

        if (isPosed) ApplyBodyPose();
        return isDone;
    }

    // 지금 본으로 웨이트와 입는 메쉬 생성 (프리팹은 바꾸지 않음)
    private bool BakeAtRestPose(out string error)
    {
        FollowCloth();
        MeshFilter filter = ClothRoot.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null)
        {
            error = "옷 메쉬를 찾지 못했습니다";
            return false;
        }

        Matrix4x4   bodyToWorld = Body.transform.localToWorldMatrix;
        Matrix4x4   worldToBody = Body.transform.worldToLocalMatrix;
        Transform[] bodyBones   = Body.bones;

        Matrix4x4[] bindposes = new Matrix4x4[bodyBones.Length];
        for (int i = 0; i < bodyBones.Length; i++)
            bindposes[i] = bodyBones[i].worldToLocalMatrix * bodyToWorld;

        foreach (FFitBone bone in Bones)
            bindposes[bone.BodyIndex] = Matrix4x4.TRS(bone.Fit.position, GetAimedRotation(bone), bone.Actual.lossyScale).inverse * bodyToWorld; // 맞춘 본 → 실제 뼈로 옮겨짐

        Mesh built = ArmorFitBoneWeights.Build(filter.sharedMesh, worldToBody * filter.transform.localToWorldMatrix, bodyBones.Length, BuildSegments(worldToBody), bindposes, Smoothness, out error, ArmorType);
        if (built == null) return false;

        if (BakedMesh != null) Object.DestroyImmediate(BakedMesh);
        built.hideFlags = HideFlags.HideAndDontSave;
        BakedMesh  = built;
        BakedState = CaptureState();
        return true;
    }

    // 본 저장 결과의 복사본
    public Mesh CreateWornMesh()
    {
        if (BakedMesh == null) return null;

        Mesh copy = Object.Instantiate(BakedMesh);
        copy.name      = BakedMesh.name;
        copy.hideFlags = HideFlags.None;
        return copy;
    }

    // 프리팹에 저장할 본 — 옷 메쉬 기준
    public List<FArmorFitBone> GetFitBones()
    {
        FollowCloth();
        List<FArmorFitBone> result = new List<FArmorFitBone>(Bones.Count);
        foreach (FFitBone bone in Bones)
        {
            result.Add(new FArmorFitBone
            {
                BoneName = bone.Actual.name,
                Position = ClothRoot.InverseTransformPoint(bone.Fit.position),
                Rotation = Quaternion.Inverse(ClothRoot.rotation) * bone.Fit.rotation,
                Radius   = bone.Radius,
                RadiusProfile = bone.RadiusProfile,
                StartExtend = bone.StartExtend,
                EndExtend   = bone.EndExtend,
                Shape       = bone.Shape,
                Width       = bone.Width,
                Depth       = bone.Depth,
                BoxCenterOffset = bone.BoxCenterOffset,
                Boxes       = GetSavedBoxes(bone),
                Offset      = bone.Offset,
            });
        }
        return result;
    }

    // 본에 붙인 박스 — 본 기준
    private List<FArmorFitBox> GetSavedBoxes(FFitBone bone)
    {
        List<FArmorFitBox> result = new List<FArmorFitBox>();
        foreach (FFitBox box in Boxes)
        {
            if (box.Bone != bone) continue;
            result.Add(new FArmorFitBox { Position = box.Box.localPosition, Rotation = box.Box.localRotation, Size = box.Size, IsSphere = box.IsSphere });
        }
        return result;
    }

    // 저장된 본 복원 — 부모부터
    private void RestoreBones(List<FArmorFitBone> saved)
    {
        FollowCloth();
        foreach (FFitBone bone in Bones)
        {
            int index = saved.FindIndex(entry => entry.BoneName == bone.Actual.name);
            if (index < 0) continue;

            bone.Fit.SetPositionAndRotation(ClothRoot.TransformPoint(saved[index].Position), ClothRoot.rotation * saved[index].Rotation);
            bone.Radius      = saved[index].Radius;
            bone.RadiusProfile = saved[index].RadiusProfile;
            bone.BoxCenterOffset = saved[index].BoxCenterOffset;
            bone.StartExtend = saved[index].StartExtend;
            bone.EndExtend   = saved[index].EndExtend;
            bone.Offset      = saved[index].Offset;
            if (saved[index].Boxes != null)
            {
                foreach (FArmorFitBox savedBox in saved[index].Boxes)
                    CreateBox(bone, savedBox.Size, savedBox.IsSphere).Box.SetLocalPositionAndRotation(savedBox.Position, savedBox.Rotation);
            }
            if (saved[index].Width <= 0f && saved[index].Depth <= 0f) continue; // 박스 전에 저장한 본은 기본 모양

            bone.Shape = saved[index].Shape;
            bone.Width = saved[index].Width;
            bone.Depth = saved[index].Depth;
        }
        LinkMirrorBoxes();
    }

    // 좌우 본의 박스를 같은 순서끼리 짝지음
    private void LinkMirrorBoxes()
    {
        foreach (FFitBone bone in Bones)
        {
            if (bone.Mirror == null || !bone.IsLeft) continue;

            List<FFitBox> left  = Boxes.FindAll(box => box.Bone == bone);
            List<FFitBox> right = Boxes.FindAll(box => box.Bone == bone.Mirror);
            for (int i = 0; i < Mathf.Min(left.Count, right.Count); i++)
            {
                left[i].Mirror  = right[i];
                right[i].Mirror = left[i];
            }
        }
    }

    // 지금 본 상태 기록
    private FBoneState CaptureState()
    {
        FollowCloth();
        FBoneState state = new FBoneState
        {
            Positions = new Vector3[Bones.Count],
            Rotations = new Quaternion[Bones.Count],
            Radii     = new float[Bones.Count],
            RadiusProfiles = new Vector3[Bones.Count],
            StartExtends = new float[Bones.Count],
            EndExtends   = new float[Bones.Count],
            Shapes       = new EArmorFitShape[Bones.Count],
            Widths       = new float[Bones.Count],
            Depths       = new float[Bones.Count],
            BoxCenterOffsets = new Vector2[Bones.Count],
            Offsets      = new float[Bones.Count],
            BoxPositions = new Vector3[Boxes.Count],
            BoxRotations = new Quaternion[Boxes.Count],
            BoxSizes     = new Vector3[Boxes.Count],
            Smoothness   = Smoothness,
            Scale     = ClothRoot.lossyScale,
        };

        for (int i = 0; i < Boxes.Count; i++)
        {
            state.BoxPositions[i] = Boxes[i].Box.localPosition;
            state.BoxRotations[i] = Boxes[i].Box.localRotation;
            state.BoxSizes[i]     = Boxes[i].Size;
        }

        for (int i = 0; i < Bones.Count; i++)
        {
            state.Positions[i] = ClothRoot.InverseTransformPoint(Bones[i].Fit.position);
            state.Rotations[i] = Quaternion.Inverse(ClothRoot.rotation) * Bones[i].Fit.rotation;
            state.Radii[i]     = Bones[i].Radius;
            state.RadiusProfiles[i] = Bones[i].RadiusProfile;
            state.StartExtends[i] = Bones[i].StartExtend;
            state.EndExtends[i]   = Bones[i].EndExtend;
            state.Shapes[i]       = Bones[i].Shape;
            state.Widths[i]       = Bones[i].Width;
            state.Depths[i]       = Bones[i].Depth;
            state.BoxCenterOffsets[i] = Bones[i].BoxCenterOffset;
            state.Offsets[i]      = Bones[i].Offset;
        }
        return state;
    }

    // 기록과 지금 상태가 같은지
    private bool IsSameState(FBoneState state)
    {
        if (state.Positions == null || ClothRoot == null) return false;
        if (state.Positions.Length != Bones.Count) return false; // 다리 본을 켜거나 끔
        FollowCloth();
        if ((ClothRoot.lossyScale - state.Scale).sqrMagnitude > SameDistance * SameDistance) return false;

        for (int i = 0; i < Bones.Count; i++)
        {
            if ((ClothRoot.InverseTransformPoint(Bones[i].Fit.position) - state.Positions[i]).sqrMagnitude > SameDistance * SameDistance) return false;
            if (Quaternion.Angle(Quaternion.Inverse(ClothRoot.rotation) * Bones[i].Fit.rotation, state.Rotations[i]) > SameAngle) return false;
            if (Mathf.Abs(Bones[i].Radius - state.Radii[i]) > SameDistance) return false;
            if ((Bones[i].RadiusProfile - state.RadiusProfiles[i]).sqrMagnitude > SameDistance * SameDistance) return false;
            if (Mathf.Abs(Bones[i].StartExtend - state.StartExtends[i]) > SameDistance) return false;
            if (Mathf.Abs(Bones[i].EndExtend - state.EndExtends[i]) > SameDistance) return false;
            if (Bones[i].Shape != state.Shapes[i]) return false;
            if (Mathf.Abs(Bones[i].Width - state.Widths[i]) > SameDistance) return false;
            if (Mathf.Abs(Bones[i].Depth - state.Depths[i]) > SameDistance) return false;
            if ((Bones[i].BoxCenterOffset - state.BoxCenterOffsets[i]).sqrMagnitude > SameDistance * SameDistance) return false;
            if (Mathf.Abs(Bones[i].Offset - state.Offsets[i]) > SameDistance) return false;
        }

        if (Mathf.Abs(Smoothness - state.Smoothness) > SameDistance) return false;
        if (state.BoxPositions.Length != Boxes.Count) return false;
        for (int i = 0; i < Boxes.Count; i++)
        {
            if ((Boxes[i].Box.localPosition - state.BoxPositions[i]).sqrMagnitude > SameDistance * SameDistance) return false;
            if (Quaternion.Angle(Boxes[i].Box.localRotation, state.BoxRotations[i]) > SameAngle) return false;
            if ((Boxes[i].Size - state.BoxSizes[i]).sqrMagnitude > SameDistance * SameDistance) return false;
        }
        return true;
    }

    #endregion
}
