using UnityEngine;
using UnityEngine.UI;

public class UI_Inventory : MonoBehaviour, IUI_MenuPanel
{
    InventoryComponent Player_Inventory;

    [Header("EquipSlot")]
    [SerializeField] private UI_EquipSlot Vest_EquipSlot;
    [SerializeField] private UI_EquipSlot Bag_EquipSlot;
    [SerializeField] private UI_EquipSlot Weapon_1_EquipSlot;
    [SerializeField] private UI_EquipSlot Weapon_2_EquipSlot;


    [Header("ItemGrid")]
    [SerializeField] private UI_ItemGrid Pocket_ItemGrid;
    [SerializeField] private UI_ItemGrid Vest_ItemGrid;
    [SerializeField] private UI_ItemGrid Bag_ItemGrid;

    [Header("Box_ItemGrid")]
    [SerializeField] private UI_ItemGrid Box_ItemGrid;


    private void OnDestroy()
    {
        if (Player_Inventory != null) Player_Inventory.OnEquipChanged -= ShowEquip; // 패널 삭제 시 구독 해제
    }

    // UI_Menu에서 생성 직후 호출 — 장착 칸 준비 · 장착 변경 구독 · 그리기
    public void Init()
    {
        Player_Inventory = Character_Player.Inst.InventoryComp;

        Vest_EquipSlot.Setup();
        Bag_EquipSlot.Setup();
        Weapon_1_EquipSlot.Setup();
        Weapon_2_EquipSlot.Setup();

        Player_Inventory.OnEquipChanged += ShowEquip; // 장착이 바뀌면 장착 칸 · 조끼 · 가방 칸 다시 그림

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform); // 칸 크기 먼저 계산 — 장착 아이콘이 칸 크기를 복사하므로
        ShowEquip();

        Pocket_ItemGrid.Init(Player_Inventory.PocketData);

        ShowBox(Mgr_PlayerController.Inst.OpenedBox); // 열어 둔 상자가 있으면 상자 칸 (탭을 바꿔 다시 생성돼도 유지)
    }

    // 장착 칸 · 조끼 · 가방 칸 표시 (열 때 · 장착 변경 시)
    private void ShowEquip()
    {
        // 장착 칸 — 데이터대로 다시 그림
        Vest_EquipSlot.Show(Player_Inventory.VestItem);
        Bag_EquipSlot.Show(Player_Inventory.BagItem);
        Weapon_1_EquipSlot.Show(Player_Inventory.Weapon_1_Item);
        Weapon_2_EquipSlot.Show(Player_Inventory.Weapon_2_Item);

        Vest_ItemGrid.gameObject.SetActive(Player_Inventory.VestItem != null);
        Vest_ItemGrid.Init(Player_Inventory.VestItem?.ContainerInventory);
        Bag_ItemGrid.gameObject.SetActive(Player_Inventory.BagItem != null);
        Bag_ItemGrid.Init(Player_Inventory.BagItem?.ContainerInventory);
    }

    // 상자 인벤토리 표시 — null이면 패널 숨김, 데이터가 있으면 해당 인벤토리 표시
    private void ShowBox(InventoryData data = null)
    {
        Box_ItemGrid.gameObject.SetActive(data != null);
        if (data != null) Box_ItemGrid.Init(data);

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Box_ItemGrid.transform.parent); // 상자 칸 크기로 패널 바로 맞춤
    }


}
