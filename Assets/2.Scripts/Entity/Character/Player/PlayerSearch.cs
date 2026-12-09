using System.Collections.Generic;
using UnityEngine;

// 탐색 — 상자 · 시체 창이 열려 있는 동안 숨은 아이템(스폰 아이템)을 하나씩 드러냄
public class PlayerSearch : MonoBehaviour
{
    public Item   SearchingItem { get; private set; } // 지금 탐색 중인 아이템 (없으면 null)
    private float SearchTime;                          // 지금 아이템을 본 시간 (초)

    private readonly List<Item> Candidates = new List<Item>(); // 탐색 순서대로 모은 아이템 (매 프레임 재사용)
    private readonly List<Item> Equips     = new List<Item>(); // 시체 장착 아이템 (매 프레임 재사용)
    private readonly List<Item> SortBuffer = new List<Item>(); // 칸 정렬용 (매 프레임 재사용)




    private void Update()
    {
        Item next = FindNextHidden();
        if (next != SearchingItem)
        {
            SearchingItem = next; // 창이 닫히거나 대상이 바뀌면 처음부터
            SearchTime    = 0f;
        }
        if (SearchingItem == null) return;

        SearchTime += Time.deltaTime;
        if (SearchTime < Mgr_Item.Inst.GetSearchTime(SearchingItem.Rarity)) return;

        SearchingItem.SetHidden(false);
        SearchingItem = null;
        SearchTime    = 0f;
    }

    // 다음에 드러낼 숨은 아이템 — 열린 상자 또는 뒤지는 시체에서, 없으면 null
    private Item FindNextHidden()
    {
        Mgr_PlayerController controller = Mgr_PlayerController.Inst;
        if (controller == null) return null;

        // 인벤토리 탭을 보고 있을 때만 (다른 탭이면 상자는 열린 채로 탐색만 멈춤)
        UI_Menu menu = Mgr_UI.Inst != null && Mgr_UI.Inst.SceneUI != null ? Mgr_UI.Inst.UI_Menu : null; // UI 씬 등록 전이면 없음
        if (menu == null || !menu.gameObject.activeInHierarchy || menu.CurrentTab != EMenuTab.Inventory) return null;

        Candidates.Clear();
        if (controller.OpenedBox != null)
            AddInOrder(controller.OpenedBox);
        else if (controller.OpenedZombie != null)
        {
            // 시체 — 장착 칸 먼저, 그다음 각 장착 아이템의 주머니 · 가방 안
            Equips.Clear();
            foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType)))
            {
                Item equip = controller.OpenedZombie.GetEquip(slot);
                if (equip != null) Equips.Add(equip);
            }
            Candidates.AddRange(Equips);
            foreach (Item equip in Equips)
                if (equip.InnerInventory != null) AddInOrder(equip.InnerInventory);
        }

        foreach (Item item in Candidates)
            if (item.IsHidden) return item;
        return null;
    }

    // 칸 안 아이템을 위쪽 줄 · 왼쪽부터 추가
    private void AddInOrder(InventoryData data)
    {
        SortBuffer.Clear();
        SortBuffer.AddRange(data.Items);
        SortBuffer.Sort((a, b) => a.SlotY != b.SlotY ? a.SlotY.CompareTo(b.SlotY) : a.SlotX.CompareTo(b.SlotX));
        Candidates.AddRange(SortBuffer);
    }
}
