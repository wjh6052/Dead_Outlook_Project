using UnityEngine;
using UnityEngine.UI;

public class UI_EquipSlot : UI_ItemGrid
{
    [Header("장착 슬롯 설정")]
    [SerializeField] private EEquipSlotType SlotType;
    public EEquipSlotType Type => SlotType; // 칸 종류

    public UI_ItemIcon  EquippedIcon { get; private set; } // 현재 장착 슬롯의 아이콘
    public InventoryComponent Owner { get; private set; }   // 이 칸의 주인 인벤토리 (플레이어 · 좀비)
    private UI_ItemSlot         Slot;         // 고정 슬롯

    // 칸 준비 — owner는 이 칸의 주인 인벤토리 (장착 판단 · 요청을 보낼 곳)
    public void Setup(InventoryComponent owner)
    {
        Owner = owner;

        // 기존 아이콘 오브젝트 제거
        if (EquippedIcon != null)
        {
            Destroy(EquippedIcon.gameObject);
            EquippedIcon = null;
        }

        Slot        = transform.Find("EquipSlot").GetComponent<UI_ItemSlot>();
        Slot.Init(this, 0, 0);
        Slots       = new UI_ItemSlot[1, 1];
        OccupiedBy  = new UI_ItemIcon[1, 1];
        Slots[0, 0] = Slot;
    }

    // 데이터대로 표시 — 기존 아이콘 정리 후 MainCanvas 아래에 생성, MoveTo로 슬롯으로 이동 (콜백 없음)
    public void Show(Item item)
    {
        if (EquippedIcon != null && EquippedIcon.ItemData == item) return; // 이미 같은 아이템 표시 중

        if (EquippedIcon != null)
        {
            Destroy(EquippedIcon.gameObject);
            EquippedIcon     = null;
            OccupiedBy[0, 0] = null;
        }
        if (item == null) return;

        UI_ItemIcon icon = Instantiate(Mgr_UI.Inst.IconPrefab, Mgr_UI.Inst.MainCanvas.transform);
        icon.Init(item, null);
        icon.MoveTo(this, Slot.transform, this);
        EquippedIcon     = icon;
        OccupiedBy[0, 0] = icon;
    }




    #region UI_ItemIcon에서 호출
    // 드래그 중 슬롯 위에 올렸을 때 호출 — 장착 가능 여부에 따라 초록/빨강 하이라이트 (판단은 InventoryComponent/CanEquip)
    public override void HighlightSlots(int x, int y, Item item, bool rotated)
    {
        bool canEquip = Owner.CanEquip(SlotType, item);
        if (!canEquip && UI_ItemIcon.BeingDragged != null && UI_ItemIcon.BeingDragged.Inventory is UI_EquipSlot fromEquip)
            canEquip = Owner.CanSwapEquip(fromEquip.Type, SlotType, fromEquip.Owner); // 장착 칸끼리 바꾸기
        ESlotHighlight highlight = canEquip ? ESlotHighlight.Valid : ESlotHighlight.Invalid;
        Slot.SetHighlight(highlight);

        // 장착된 아이콘이 칸을 덮으니 배경도 같은 색 (끌고 있는 자기 자신 제외)
        if (EquippedIcon != null && EquippedIcon != UI_ItemIcon.BeingDragged) EquippedIcon.SetHighlight(highlight);
    }

    // 드롭 시 호출 — 데이터 장착만 요청, 장착되면 끌던 아이콘 삭제 (칸은 OnEquipChanged로 다시 그림)
    public override bool TryDrop(Item item, int x, int y, bool rotated, UI_ItemGrid source, UI_ItemIcon sourceIcon) // 장착 칸은 방향 무관
    {
        InventoryComponent inventory = Owner;

        bool changed = source is UI_EquipSlot fromEquip
            ? inventory.MoveEquip(fromEquip.Type, SlotType, fromEquip.Owner) // 장착 칸끼리 (왼쪽 ↔ 오른쪽 허리) · 좀비 ↔ 플레이어 장착 칸
            : inventory.Equip(SlotType, source.Data, item);

        if (changed && source.Data != null && source.Data.Items.Contains(item)) return false; // 묶음에서 1개만 장착됨 — 남은 묶음 아이콘은 제자리로
        if (changed) Destroy(sourceIcon.gameObject);
        return changed;
    }
    #endregion
}
