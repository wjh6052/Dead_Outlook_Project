using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct FItemEntry
{
    public string ID;  // 아이템 ID
    public int Count;  // 개수 (스택 수량)
}

// 필드 상자 — 씬에 배치, 첫 방문 때 SpawnItems로 채움 · 칸 자동 확장 · BoxId 자동 입력
public class Interactable_Box_Field : Interactable_Box
{
    [Header("필드 상자")]
    [Tooltip("처음 생성할 아이템 목록 (ID · 개수)")]
    [SerializeField] private List<FItemEntry> SpawnItems;

    private const int MaxExpandCount = 100; // 칸 자동 확장 최대 횟수 (무한 반복 방지)





    #region 첫 스폰

    // SpawnItems로 아이템 생성 — MaxStack 초과 시 여러 칸으로 나눠 넣음
    public void SpawnBoxItems()
    {
        int startWidth  = BoxInventory.GridWidth;
        int startHeight = BoxInventory.GridHeight;

        foreach (FItemEntry entry in SpawnItems)
        {
            int remain = entry.Count;
            while (remain > 0)
            {
                Item item = Mgr_Item.Inst.GetItem(entry.ID);
                if (item == null) { Debug.LogError($"[Interactable_Box_Field] 없는 아이템 ID: {entry.ID} ({name})"); break; }

                int amount = Mathf.Min(remain, item.MaxStack);
                item.SetAmount(amount);

                // 칸이 부족하면 확장 후 재시도
                int expandCount = 0;
                while (!BoxInventory.TryAddItem(item))
                {
                    if (++expandCount > MaxExpandCount) { Debug.LogError($"[Interactable_Box_Field] 칸 확장 실패: {entry.ID} ({name})"); return; }
                    ExpandGrid(item);
                }
                remain -= amount;
            }
        }

        //if (BoxInventory.GridWidth != startWidth || BoxInventory.GridHeight != startHeight)
        //    Debug.LogWarning($"[Interactable_Box] 칸 자동 확장: {startWidth}×{startHeight} → {BoxInventory.GridWidth}×{BoxInventory.GridHeight} ({name})");
    }


    // 칸 확장 — 아이템 가로가 부족하거나 가로 ≤ 세로면 가로 +2, 아니면 세로 +2 (정사각형에 가깝게)
    private void ExpandGrid(Item item)
    {
        if (item.TileSizeX > BoxInventory.GridWidth || BoxInventory.GridWidth <= BoxInventory.GridHeight)
            BoxInventory.GridWidth  += 2;
        else
            BoxInventory.GridHeight += 2;
    }

    #endregion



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
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
#endif
    }

    #endregion
}
