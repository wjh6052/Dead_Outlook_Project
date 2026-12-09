using System.Collections.Generic;
using UnityEngine;

// 보관 칸을 가진 것 — 필드 상자(Interactable_Box) · 은신처 보관 가구(Interactable_Hideout_Box)
public interface IBoxStorage
{
    InventoryData BoxInventory { get; } // 보관 칸 (칸 크기 · 아이템)
}

// 보관 칸 공용 처리 — 저장된 아이템 불러오기 · 처음 아이템 채우기 (필드 상자 · 은신처 보관 가구가 같이 씀)
public static class BoxStorage
{
    private const int MaxExpandCount = 100; // 칸 자동 확장 최대 횟수 (무한 반복 방지)


    // 저장된 내용으로 상자 채우기 — 칸 크기 설정 후 아이템을 저장된 위치에 배치
    public static void Load(InventoryData inventory, FBoxSave save)
    {
        inventory.Items.Clear();
        inventory.GridWidth  = save.GridWidth;
        inventory.GridHeight = save.GridHeight;

        Mgr_Item.Inst.LoadItems(inventory, save.Items); // 저장된 위치 그대로 (자동 배치 X) · 가방 안 아이템까지
    }

    // 처음 아이템 생성 — MaxStack 초과 시 여러 칸으로 나눠 넣음, 칸이 모자라면 늘리거나(canExpand · 필드) 경고 후 중단(은신처), owner는 로그용 이름
    public static void Spawn(InventoryData inventory, List<FItemEntry> items, bool canExpand, Object owner)
    {
        int startWidth  = inventory.GridWidth;
        int startHeight = inventory.GridHeight;
        if (items == null) return;

        foreach (FItemEntry entry in items)
        {
            int remain = entry.Count;
            while (remain > 0)
            {
                Item item = Mgr_Item.Inst.GetItem(entry.ID);
                if (item == null) { Debug.LogError($"[BoxStorage] 없는 아이템 ID: {entry.ID} ({owner.name})", owner); break; }

                int amount = Mathf.Min(remain, Mathf.Max(1, item.MaxStack)); // MaxStack 0이면 무한 반복 방지
                item.SetAmount(amount);
                item.SetHidden(true); // 스폰 아이템은 탐색 전

                // 칸이 부족하면 확장 후 재시도
                int expandCount = 0;
                while (!inventory.TryAddItem(item))
                {
                    if (!canExpand) { Debug.LogWarning($"[BoxStorage] 칸 부족 — {entry.ID} {remain}개 못 넣음 ({owner.name})", owner); return; }
                    if (++expandCount > MaxExpandCount) { Debug.LogError($"[BoxStorage] 칸 확장 실패: {entry.ID} ({owner.name})", owner); return; }
                    ExpandGrid(inventory, item);
                }
                remain -= amount;
            }
        }

        //if (BoxInventory.GridWidth != startWidth || BoxInventory.GridHeight != startHeight)
        //    Debug.LogWarning($"[Interactable_Box] 칸 자동 확장: {startWidth}×{startHeight} → {BoxInventory.GridWidth}×{BoxInventory.GridHeight} ({name})");
    }

    // 칸 확장 — 아이템 가로가 부족하거나 가로 ≤ 세로면 가로 +2, 아니면 세로 +2 (정사각형에 가깝게)
    private static void ExpandGrid(InventoryData inventory, Item item)
    {
        if (item.TileSizeX > inventory.GridWidth || inventory.GridWidth <= inventory.GridHeight)
            inventory.GridWidth  += 2;
        else
            inventory.GridHeight += 2;
    }
}
