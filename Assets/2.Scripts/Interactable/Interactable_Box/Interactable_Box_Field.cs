using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct FItemEntry
{
    public string ID;  // 아이템 ID
    public int Count;  // 개수 (스택 수량)
}

// 필드 상자 — 씬에 배치, 첫 방문 때 SpawnItems로 채움 · 칸 자동 확장 · BoxId 자동 입력 (SpawnItems가 비면 방 종류 × 상자 종류의 파밍 목록에서 뽑음)
public class Interactable_Box_Field : Interactable_Box
{
    [field: Header("파밍")]
    [field: Tooltip("상자 종류 — 부모 방(LootRoom)의 종류와 함께 파밍 목록을 고름 (SpawnItems가 있으면 안 씀)")]
    [field: SerializeField] public ELootContainer LootContainer { get; private set; } = ELootContainer.Shelf;

    protected override bool CanExpandGrid => true; // 칸이 모자라면 늘림

    // 여닫기 소리 — 상자 종류를 여닫는 방식으로 묶음
    protected override ELootSoundType SoundType => LootContainer switch
    {
        ELootContainer.Desk or ELootContainer.Counter or ELootContainer.Cabinet                                  => ELootSoundType.Drawer,
        ELootContainer.Locker or ELootContainer.CoinLocker or ELootContainer.Kitchen or ELootContainer.Medicine => ELootSoundType.MetalDoor,
        ELootContainer.Fridge => ELootSoundType.Fridge,
        ELootContainer.Crate  => ELootSoundType.Cardboard,
        ELootContainer.Bag    => ELootSoundType.Bag,
        _                     => ELootSoundType.Shelf, // 매대 · 선반 · 바닥
    };
    public LootRoom Room => GetComponentInParent<LootRoom>(true); // 부모 방 (없으면 null = 공통 All)




    #region BoxId 발급

#if UNITY_EDITOR
    // BoxId 자동 입력 — 에디터에서 바뀔 때마다 확인
    private void OnValidate()
    {
        SetBoxId();
    }
#endif

    // BoxId 정하기 — 씬 파일 안의 오브젝트 번호 사용 (복사하면 새 번호, 에디터 전용)
    protected override void SetBoxId()
    {
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // 프리팹 원본은 제외
        if (!gameObject.scene.IsValid()) return;                         // 씬에 없음

        UnityEditor.GlobalObjectId gid = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if (gid.targetObjectId == 0) return; // 한 번도 저장 안 된 새 씬

        // 프리팹 인스턴스는 인스턴스 번호까지 붙임 (같은 프리팹끼리 겹치지 않게)
        string id = gid.targetPrefabId == 0 ? $"Box_{gid.targetObjectId}" : $"Box_{gid.targetPrefabId}_{gid.targetObjectId}";
        if (BoxId == id) return;

        BoxId = id;
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this); // 프리팹 인스턴스면 덮어쓴 값으로 기록 (안 하면 씬에 안 남음)
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
#endif
    }

    #endregion
}
