using System.Collections.Generic;
using UnityEngine;

public class Interactable : MonoBehaviour
{
    [Header("상호작용 표시")]
    [SerializeField] public Vector3 InteractUIOffset = new Vector3(0f, 0f, 0f); // Interact UI가 표시될 오프셋
                                                                                // true면 레이캐스트 감지에서 제외 — 상호작용 불가 상태 (아웃라인·UI·Interact 모두 차단)
                                                                                // 값 변경 시 Rigidbody 중력 자동 연동

    [SerializeField] public string InteractText;                               // 상호작용 UI에 표시될 텍스트

    private bool _isDisabled;
    public bool IsDisabled
    {
        get => _isDisabled;
        set
        {
            _isDisabled = value;
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = !value;
                rb.isKinematic = true;
            }
        }
    }

    public virtual bool CanInteract => !IsDisabled; // 상호작용 가능 여부 — 자식이 조건을 덧붙일 수 있음
    public virtual float HoldTime => 0f; // F를 누르고 있어야 하는 시간 (초, 0 = 누르면 바로)

    List<Outline> OutlineComps = new List<Outline>(); // 외각선 컴포넌트 목록
    public bool IsInView { get; private set; } // 현재 카메라 시야에 들어와 있는지 여부

    public virtual Vector3 InteractUIPosition => GetMeshFrontPosition(transform);

    // 메쉬 중앙 + 플레이어 방향 바깥 면(+0.03m) + InteractUIOffset 계산 (메쉬 없으면 피벗 기준)
    protected Vector3 GetMeshFrontPosition(Transform root)
    {
        Transform target = root != null ? root : transform;
        if (!TryGetMeshBounds(target, out Bounds bounds))
            return target.position + InteractUIOffset;

        Vector3 center = bounds.center;
        if (Character_Player.Inst != null)
        {
            Vector3 playerPos = Character_Player.Inst.transform.position;
            Vector3 toCenter  = new Vector3(center.x - playerPos.x, 0f, center.z - playerPos.z);
            if (toCenter.sqrMagnitude > 0.0001f)
            {
                Vector3 dir     = toCenter.normalized;
                Vector3 farFrom = center - dir * (bounds.extents.magnitude + 1f); // 바운드 바깥에서 안쪽으로 레이
                Ray     ray     = new Ray(farFrom, dir);
                if (bounds.IntersectRay(ray, out float dist))
                    return ray.GetPoint(dist) - dir * 0.03f + InteractUIOffset;
            }
        }

        return center + InteractUIOffset;
    }

    // 대상과 자식의 켜진 메쉬 렌더러 바운드 합산
    private static bool TryGetMeshBounds(Transform root, out Bounds combined)
    {
        combined = default;
        bool hasBounds = false;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            if (!hasBounds) { combined = r.bounds; hasBounds = true; }
            else            combined.Encapsulate(r.bounds);
        }
        return hasBounds;
    }

    public static List<Interactable> All = new List<Interactable>(); // 씬의 모든 Interactable 목록

    private void Awake()
    {
        All.Add(this);

        OutlineComps.Clear();
        // 외각선 — 메쉬 렌더러가 있는 모든 자식 오브젝트에 추가
        foreach (Renderer mr in GetComponentsInChildren<Renderer>())
        {
            if (!(mr is MeshRenderer) && !(mr is SkinnedMeshRenderer)) continue; // 뼈로 움직이는 메쉬(좀비)도 포함
            Outline outline = mr.GetComponent<Outline>(); // 겹친 Interactable이 먼저 붙인 외곽선은 같이 씀
            if (outline == null) outline = mr.gameObject.AddComponent<Outline>();
            outline.OutlineMode  = Outline.Mode.OutlineVisible;
            outline.OutlineColor = Color.white;
            outline.OutlineWidth = 3f;
            outline.enabled      = false;
            OutlineComps.Add(outline);
        }
        if (gameObject.CompareTag("Untagged")) gameObject.tag = "Interactable"; // 이미 태그가 있으면 유지 (좀비 등)
    }

    private void OnDestroy()
    {
        All.Remove(this);
    }

    // 카메라 시야 상태 갱신 — Mgr_PlayerController에서 호출
    public void UpdateViewState(Camera cam, Plane[] frustumPlanes)
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return;

        // 카메라 프러스텀 안에 있는지 확인
        bool inFrustum = GeometryUtility.TestPlanesAABB(frustumPlanes, col.bounds);

        // 벽에 막히지 않는지 확인 (플레이어 레이어 제외)
        bool hasLOS = false;
        if (inFrustum)
        {
            int     playerLayer = Character_Player.Inst.gameObject.layer;
            int     layerMask   = ~(1 << playerLayer);
            Vector3 dir         = cam.transform.position - transform.position;
            hasLOS = !Physics.Raycast(transform.position, dir.normalized, dir.magnitude, layerMask);
        }

        bool visible = inFrustum && hasLOS;
        if (visible == IsInView) return;

        IsInView = visible;
        if (IsInView) OnEnterView();
        else          OnExitView();
    }

    // 카메라 시야에 들어왔을 때 호출
    public virtual void OnEnterView() { }

    // 카메라 시야에서 벗어났을 때 호출
    public virtual void OnExitView() { }

    // 레이가 이 오브젝트에 맞기 시작할 때 호출
    public virtual void OnFocus()
    {
        foreach (Outline outline in OutlineComps) outline.enabled = true;
        Mgr_UI.Inst.ShowInteractUI(true, this, GetInteractText());
    }

    // 상호작용 UI에 표시될 문구 — 기본은 InteractText, 자식이 바꿀 수 있음
    public virtual string GetInteractText() => InteractText;

    // 레이가 이 오브젝트에서 벗어날 때 호출
    public virtual void OnLoseFocus()
    {
        foreach (Outline outline in OutlineComps) outline.enabled = false;
        Mgr_UI.Inst.ShowInteractUI(false);
    }

    // 플레이어가 F키를 눌렀을 때 호출 — 서브클래스에서 override
    public virtual void Interact() { }

    [Header("디버그")]
    public bool ShowInteractUIOffsetGizmo = false; // 씬 뷰에서 InteractUIOffset 디버그 표시 여부

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!ShowInteractUIOffsetGizmo) return;

        // InteractUI가 표시될 위치를 씬 뷰에서 시각화 — 메쉬 안쪽에 묻혀도 보이도록 ZTest 무시
        Vector3 uiPos = InteractUIPosition;
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(uiPos, 0.04f);

        var prevZTest = UnityEditor.Handles.zTest;
        UnityEditor.Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
        UnityEditor.Handles.color = Color.yellow;
        UnityEditor.SceneView sv = UnityEditor.SceneView.currentDrawingSceneView;
        Vector3 normal = sv != null && sv.camera != null ? sv.camera.transform.forward : Vector3.up;
        UnityEditor.Handles.DrawSolidDisc(uiPos, normal, 0.04f);
        UnityEditor.Handles.DrawDottedLine(transform.position, uiPos, 4f);
        UnityEditor.Handles.zTest = prevZTest;
    }
#endif
}
