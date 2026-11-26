using System.Collections.Generic;
using UnityEngine;

// 좀비 인벤토리 — 옷 5칸 · 가방 · 주머니 (주머니는 입은 옷에서, 조끼 · 무기 없음), 죽은 뒤 뒤지기로 열림
public class InventoryComponent_Zombie : InventoryComponent
{
    [Header("시험")]
    [Tooltip("시작할 때 넣을 아이템 (ID · 개수) — 맞는 장착 칸에 먼저, 남으면 옷 주머니 · 가방 (옷 · 가방을 먼저 적어야 그 칸에 들어감)")]
    [SerializeField] private List<FItemEntry> StartItems = new List<FItemEntry>();


    private System.Collections.IEnumerator Start()
    {
        // 씬을 미리 열고 플레이하면 아이템 준비 전에 시작됨 — 준비가 끝날 때까지 대기
        yield return new WaitUntil(() => Mgr_Item.Inst != null && Mgr_Item.Inst.IsReady);

        foreach (FItemEntry entry in StartItems)
        {
            Item item = Mgr_Item.Inst.GetItem(entry.ID);
            if (item == null) { Debug.LogWarning($"[InventoryComponent_Zombie] 없는 아이템 ID — {entry.ID}"); continue; }

            item.SetAmount(Mathf.Clamp(entry.Count, 1, Mathf.Max(1, item.MaxStack)));
            if (!TryAddItem(item)) // 장착 → 하의 주머니 → 겉옷 주머니 → 가방
                Debug.LogWarning($"[InventoryComponent_Zombie] 주머니 공간 부족 — {entry.ID}");
        }
    }
}
