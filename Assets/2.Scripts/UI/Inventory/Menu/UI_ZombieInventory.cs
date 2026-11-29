using UnityEngine;
using UnityEngine.UI;

// 좀비 인벤토리 패널 — 장착 7칸 · 옷 주머니 · 가방 칸 (뒤지는 좀비가 있으면 UI_Inventory가 상자 칸 자리에 생성)
public class UI_ZombieInventory : MonoBehaviour
{
    [Header("EquipSlot")]
    [Tooltip("모자 칸")]   [SerializeField] private UI_EquipSlot Hat_EquipSlot;
    [Tooltip("겉옷 칸")]   [SerializeField] private UI_EquipSlot Outer_EquipSlot;
    [Tooltip("상의 칸")]   [SerializeField] private UI_EquipSlot Top_EquipSlot;
    [Tooltip("하의 칸")]   [SerializeField] private UI_EquipSlot Bottom_EquipSlot;
    [Tooltip("신발 칸")]   [SerializeField] private UI_EquipSlot Shoes_EquipSlot;
    [Tooltip("손목 칸")]   [SerializeField] private UI_EquipSlot Wrist_EquipSlot;
    [Tooltip("가방 칸")]   [SerializeField] private UI_EquipSlot Bag_EquipSlot;

    [Header("ItemGrid")]
    [Tooltip("하의 주머니 칸")]                       [SerializeField] private UI_ItemGrid Bottom_ItemGrid;
    [Tooltip("겉옷 주머니 칸")]                       [SerializeField] private UI_ItemGrid Outer_ItemGrid;
    [Tooltip("가방 안 칸")]                           [SerializeField] private UI_ItemGrid Bag_ItemGrid;

    [Header("Section")]
    [Tooltip("하의 주머니 묶음 (제목 + 칸, 주머니가 없으면 숨김)")]    [SerializeField] private UI_InventorySection Bottom_Section;
    [Tooltip("겉옷 주머니 묶음 (제목 + 칸, 주머니가 없으면 숨김)")]    [SerializeField] private UI_InventorySection Outer_Section;
    [Tooltip("가방 제목 · 칸 묶음 (가방이 없으면 숨김)")]             [SerializeField] private UI_InventorySection Bag_Section;

    private InventoryComponent_Zombie Zombie_Inventory; // 표시할 좀비 인벤토리


    private void OnDestroy()
    {
        if (Zombie_Inventory != null) Zombie_Inventory.OnEquipChanged -= ShowEquip; // 패널 삭제 시 구독 해제
    }

    // 좀비 인벤토리 표시 — 장착 칸 준비 · 장착 변경 구독 · 그리기 (UI_Inventory/ShowZombie에서 생성 직후 호출)
    public void Init(InventoryComponent_Zombie inventory)
    {
        Zombie_Inventory = inventory;

        Hat_EquipSlot.Setup(inventory);
        Outer_EquipSlot.Setup(inventory);
        Top_EquipSlot.Setup(inventory);
        Bottom_EquipSlot.Setup(inventory);
        Shoes_EquipSlot.Setup(inventory);
        Wrist_EquipSlot.Setup(inventory);
        Bag_EquipSlot.Setup(inventory);

        inventory.OnEquipChanged += ShowEquip; // 장착이 바뀌면 장착 칸 · 가방 칸 다시 그림

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform); // 칸 크기 먼저 계산 — 장착 아이콘이 칸 크기를 복사하므로
        ShowEquip();
    }

    // 장착 칸 · 옷 주머니 · 가방 칸 표시 (열 때 · 장착 변경 시)
    private void ShowEquip()
    {
        Hat_EquipSlot.Show(Zombie_Inventory.Hat_Item);
        Outer_EquipSlot.Show(Zombie_Inventory.Outer_Item);
        Top_EquipSlot.Show(Zombie_Inventory.Top_Item);
        Bottom_EquipSlot.Show(Zombie_Inventory.Bottom_Item);
        Shoes_EquipSlot.Show(Zombie_Inventory.Shoes_Item);
        Wrist_EquipSlot.Show(Zombie_Inventory.Wrist_Item);
        Bag_EquipSlot.Show(Zombie_Inventory.BagItem);

        // 옷 주머니 — 입었고 주머니가 있을 때만 (묶음 표시 · 접힘은 UI_InventorySection)
        Bottom_Section.Show(Zombie_Inventory.Bottom_Item?.InnerInventory != null);
        Bottom_ItemGrid.Init(Zombie_Inventory.Bottom_Item?.InnerInventory);
        Outer_Section.Show(Zombie_Inventory.Outer_Item?.InnerInventory != null);
        Outer_ItemGrid.Init(Zombie_Inventory.Outer_Item?.InnerInventory);

        Bag_Section.Show(Zombie_Inventory.BagItem != null);
        Bag_ItemGrid.Init(Zombie_Inventory.BagItem?.ContainerInventory);
    }
}
