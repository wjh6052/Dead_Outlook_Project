using UnityEngine;

// 좀비 구역 — 트리거 박스 범위 · 마리 수 · 저장용 ID
[RequireComponent(typeof(BoxCollider))]
public class ZombieZone : MonoBehaviour
{
    [field: Tooltip("구역 저장용 ID — 추가할 때 자동 발급")]
    [field: SerializeField] public string ZoneId { get; private set; } // 구역 ID

    [field: Tooltip("이 구역의 좀비 마리 수")]
    [field: SerializeField, Min(0)] public int ZombieCount { get; private set; } // 마리 수



    private void Awake()
    {
        GetComponent<BoxCollider>().enabled = false; // 범위 지정 전용 — 플레이 중 물리 판정 제외
    }



#if UNITY_EDITOR
    // ZoneId 자동 입력 — 에디터에서 바뀔 때마다 확인
    private void OnValidate()
    {
        SetZoneId();
    }

    // ZoneId 정하기 — 씬 파일 안의 오브젝트 번호 사용 (복사하면 새 번호, 프리팹 원본 제외)
    private void SetZoneId()
    {
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // 프리팹 원본은 제외
        if (!gameObject.scene.IsValid()) return;                         // 씬에 없음

        UnityEditor.GlobalObjectId gid = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if (gid.targetObjectId == 0) return; // 한 번도 저장 안 된 새 씬

        // 프리팹 인스턴스는 인스턴스 번호까지 붙임 (같은 프리팹끼리 겹치지 않게)
        string id = gid.targetPrefabId == 0 ? $"Zone_{gid.targetObjectId}" : $"Zone_{gid.targetPrefabId}_{gid.targetObjectId}";
        if (ZoneId == id) return;

        ZoneId = id;
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this); // 프리팹 인스턴스면 덮어쓴 값으로 기록
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
    }
#endif
}
