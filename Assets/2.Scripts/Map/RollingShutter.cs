using UnityEngine;
using UnityEngine.Serialization;

[ExecuteAlways, DisallowMultipleComponent]
public sealed class RollingShutter : MonoBehaviour
{
    [field: Tooltip("셔터 저장용 ID — 씬 오브젝트 번호로 자동 입력")]
    [field: SerializeField] public string ShutterId { get; private set; }

    [field: SerializeField, Range(0, 100), InspectorName("닫힘 정도 (%)"), FormerlySerializedAs("ClosedPercent")]
    [field: Tooltip("0이면 완전히 열리고 100이면 셔터가 바닥까지 내려옵니다.")]
    public int ClosedPercent { get; private set; }

    [SerializeField, InspectorName("크기 (Size, m)")]
    [Tooltip("부모 좌표계 기준 셔터 외곽 치수입니다. X는 가로, Y는 높이, Z는 두께이며 테두리와 충돌체에도 적용됩니다.")]
    private Vector3 Size = -Vector3.one;

    [SerializeField, HideInInspector, Tooltip("셔터 판 하단을 원점으로 하는 이동 충돌체")]
    private BoxCollider Curtain;

    [SerializeField, HideInInspector, Tooltip("상단 케이스 아래에서 바닥까지의 거리(m)")]
    private float OpeningHeight;

    private void OnEnable()
    {
        ApplyPosition();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ClosedPercent = Mathf.Clamp(ClosedPercent, 0, 100);
        SetShutterId();
        UnityEditor.EditorApplication.delayCall -= ApplyPosition;
        UnityEditor.EditorApplication.delayCall += ApplyPosition;
    }

    private void OnDisable()
    {
        UnityEditor.EditorApplication.delayCall -= ApplyPosition;
    }
#endif

    private void ApplyPosition()
    {
        if (this == null || !isActiveAndEnabled || Curtain == null || OpeningHeight <= 0f)
            return;

        ApplySize();
        float drop = OpeningHeight * Mathf.Clamp(ClosedPercent, 0, 100) / 100f;
        Transform curtainTransform = Curtain.transform;
        curtainTransform.localPosition = Vector3.down * drop;
        foreach (Transform slat in curtainTransform)
        {
            // 아래쪽 끝이 케이스 밖에 나온 판만 표시해 판의 원래 간격을 유지합니다.
            slat.GetComponent<MeshRenderer>().enabled = slat.localPosition.y < drop;
        }

        Curtain.enabled = drop > 0f;
        if (Curtain.enabled)
        {
            Vector3 size = Curtain.size;
            size.y = drop;
            Curtain.size = size;
            Curtain.center = Vector3.up * (drop * 0.5f);
        }
    }

    private void ApplySize()
    {
        if (!TryGetComponent<MeshFilter>(out var frame) || frame.sharedMesh == null)
            return;

        Vector3 meshSize = frame.sharedMesh.bounds.size;
        if (meshSize.x <= 0f || meshSize.y <= 0f || meshSize.z <= 0f)
            return;

        Vector3 scale = transform.localScale;
        Vector3 direction = new Vector3(Mathf.Sign(scale.x), Mathf.Sign(scale.y), Mathf.Sign(scale.z));
        if (Size.Equals(-Vector3.one))
            Size = Vector3.Scale(meshSize, Vector3.Scale(scale, direction));

        Size = Vector3.Max(Size, Vector3.one * 0.001f);
        Vector3 targetScale = Vector3.Scale(direction, new Vector3(Size.x / meshSize.x, Size.y / meshSize.y, Size.z / meshSize.z));
        if (scale != targetScale)
            transform.localScale = targetScale;
    }

    // 닫힘 정도 바꾸기 — 0~100으로 맞춰 바로 셔터 판 · 충돌체에 적용
    public void SetClosedPercent(int percent)
    {
        ClosedPercent = Mathf.Clamp(percent, 0, 100);
        ApplyPosition();
    }

#if UNITY_EDITOR
    // ShutterId 정하기 — 씬 파일 안의 오브젝트 번호 사용 (복사하면 새 번호, 에디터 전용)
    private void SetShutterId()
    {
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // 프리팹 원본은 제외
        if (!gameObject.scene.IsValid()) return;                         // 씬에 없음

        UnityEditor.GlobalObjectId gid = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if (gid.targetObjectId == 0) return; // 한 번도 저장 안 된 새 씬

        // 프리팹 인스턴스는 인스턴스 번호까지 붙임 (같은 프리팹끼리 겹치지 않게)
        string id = gid.targetPrefabId == 0 ? $"Shutter_{gid.targetObjectId}" : $"Shutter_{gid.targetPrefabId}_{gid.targetObjectId}";
        if (ShutterId == id) return;

        ShutterId = id;
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this); // 프리팹 인스턴스면 덮어쓴 값으로 기록 (안 하면 씬에 안 남음)
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
    }
#endif
}
