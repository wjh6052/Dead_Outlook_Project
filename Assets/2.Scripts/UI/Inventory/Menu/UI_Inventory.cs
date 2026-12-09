using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class UI_Inventory : MonoBehaviour, IUI_MenuPanel
{
    InventoryComponent_Player Player_Inventory;

    [Header("EquipSlot")]
    [SerializeField] private UI_EquipSlot Vest_EquipSlot;
    [SerializeField] private UI_EquipSlot Bag_EquipSlot;
    [FormerlySerializedAs("Weapon_1_EquipSlot")]
    [SerializeField] private UI_EquipSlot Hip_R_EquipSlot;
    [FormerlySerializedAs("Weapon_2_EquipSlot")]
    [SerializeField] private UI_EquipSlot Hip_L_EquipSlot;
    [SerializeField] private UI_EquipSlot Back_EquipSlot;
    [Tooltip("던지는 아이템 칸")]
    [SerializeField] private UI_EquipSlot Throwable_EquipSlot;
    [SerializeField] private UI_EquipSlot Hat_EquipSlot;
    [SerializeField] private UI_EquipSlot Outer_EquipSlot;
    [SerializeField] private UI_EquipSlot Top_EquipSlot;
    [SerializeField] private UI_EquipSlot Bottom_EquipSlot;
    [SerializeField] private UI_EquipSlot Shoes_EquipSlot;
    [Tooltip("손목 칸")] [SerializeField] private UI_EquipSlot Wrist_EquipSlot;


    [Header("ItemGrid")]
    [Tooltip("하의 주머니 칸")]
    [FormerlySerializedAs("Pocket_ItemGrid")]
    [SerializeField] private UI_ItemGrid Bottom_ItemGrid;
    [Tooltip("겉옷 주머니 칸")]
    [SerializeField] private UI_ItemGrid Outer_ItemGrid;
    [SerializeField] private UI_ItemGrid Vest_ItemGrid;
    [SerializeField] private UI_ItemGrid Bag_ItemGrid;

    [Header("Section")]
    [Tooltip("하의 주머니 묶음 (제목 + 칸, 주머니가 없으면 숨김)")]
    [SerializeField] private UI_InventorySection Bottom_Section;
    [Tooltip("겉옷 주머니 묶음 (제목 + 칸, 주머니가 없으면 숨김)")]
    [SerializeField] private UI_InventorySection Outer_Section;
    [Tooltip("조끼 묶음 (제목 + 칸, 조끼가 없으면 숨김)")]
    [SerializeField] private UI_InventorySection Vest_Section;
    [Tooltip("가방 묶음 (제목 + 칸, 가방이 없으면 숨김)")]
    [SerializeField] private UI_InventorySection Bag_Section;

    [Header("Box_ItemGrid")]
    [SerializeField] private UI_ItemGrid Box_ItemGrid;

    private const string ZombiePanelPath = "Prefab/UI/Menu/Inventory/PF_UI_Loot_Zombie"; // 좀비 패널 프리팹 (Resources)
    private const string WaterPurifierPanelPath = "Prefab/UI/Menu/Inventory/PF_UI_WaterPurifier"; // 정수기 패널 프리팹 (Resources)


    private void OnDestroy()
    {
        if (Player_Inventory != null) Player_Inventory.OnEquipChanged -= ShowEquip; // 패널 삭제 시 구독 해제
    }

    // UI_Menu에서 생성 직후 호출 — 장착 칸 준비 · 장착 변경 구독 · 그리기
    public void Init()
    {
        Player_Inventory = Character_Player.Inst.InventoryComp;

        Vest_EquipSlot.Setup(Player_Inventory);
        Bag_EquipSlot.Setup(Player_Inventory);
        Hip_R_EquipSlot.Setup(Player_Inventory);
        Hip_L_EquipSlot.Setup(Player_Inventory);
        Back_EquipSlot.Setup(Player_Inventory);
        Throwable_EquipSlot.Setup(Player_Inventory);
        Hat_EquipSlot.Setup(Player_Inventory);
        Outer_EquipSlot.Setup(Player_Inventory);
        Top_EquipSlot.Setup(Player_Inventory);
        Bottom_EquipSlot.Setup(Player_Inventory);
        Shoes_EquipSlot.Setup(Player_Inventory);
        Wrist_EquipSlot.Setup(Player_Inventory);

        Player_Inventory.OnEquipChanged += ShowEquip; // 장착이 바뀌면 장착 칸 · 조끼 · 가방 칸 다시 그림

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform); // 칸 크기 먼저 계산 — 장착 아이콘이 칸 크기를 복사하므로
        ShowEquip();

        ShowBox(Mgr_PlayerController.Inst.OpenedBox); // 열어 둔 상자가 있으면 상자 칸 (탭을 바꿔 다시 생성돼도 유지)
        ShowZombie(Mgr_PlayerController.Inst.OpenedZombie); // 뒤지는 좀비가 있으면 좀비 패널
        ShowWaterPurifier(Mgr_PlayerController.Inst.OpenedWaterPurifier); // 열어 둔 정수기가 있으면 정수기 패널
    }

    // 장착 칸 · 조끼 · 가방 칸 표시 (열 때 · 장착 변경 시)
    private void ShowEquip()
    {
        // 장착 칸 — 데이터대로 다시 그림
        Vest_EquipSlot.Show(Player_Inventory.VestItem);
        Bag_EquipSlot.Show(Player_Inventory.BagItem);
        Hip_R_EquipSlot.Show(Player_Inventory.Hip_R_Item);
        Hip_L_EquipSlot.Show(Player_Inventory.Hip_L_Item);
        Back_EquipSlot.Show(Player_Inventory.Back_Item);
        Throwable_EquipSlot.Show(Player_Inventory.Throwable_Item);
        Hat_EquipSlot.Show(Player_Inventory.Hat_Item);
        Outer_EquipSlot.Show(Player_Inventory.Outer_Item);
        Top_EquipSlot.Show(Player_Inventory.Top_Item);
        Bottom_EquipSlot.Show(Player_Inventory.Bottom_Item);
        Shoes_EquipSlot.Show(Player_Inventory.Shoes_Item);
        Wrist_EquipSlot.Show(Player_Inventory.Wrist_Item);

        // 옷 주머니 — 입었고 주머니가 있을 때만 (묶음 표시 · 접힘은 UI_InventorySection)
        Bottom_Section.Show(Player_Inventory.Bottom_Item?.InnerInventory != null);
        Bottom_ItemGrid.Init(Player_Inventory.Bottom_Item?.InnerInventory);
        Outer_Section.Show(Player_Inventory.Outer_Item?.InnerInventory != null);
        Outer_ItemGrid.Init(Player_Inventory.Outer_Item?.InnerInventory);
        Vest_Section.Show(Player_Inventory.VestItem != null);
        Vest_ItemGrid.Init(Player_Inventory.VestItem?.ContainerInventory);
        Bag_Section.Show(Player_Inventory.BagItem != null);
        Bag_ItemGrid.Init(Player_Inventory.BagItem?.ContainerInventory);
    }

    // 상자 인벤토리 표시 — null이면 패널 숨김, 데이터가 있으면 해당 인벤토리 표시
    private void ShowBox(InventoryData data = null)
    {
        Box_ItemGrid.gameObject.SetActive(data != null);
        if (data != null) Box_ItemGrid.Init(data);

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Box_ItemGrid.transform.parent); // 상자 칸 크기로 패널 바로 맞춤
    }

    // 좀비 패널 표시 — 상자 칸 자리에 생성 (메뉴가 닫히면 같이 삭제), null이면 생성 안 함
    private void ShowZombie(InventoryComponent_Zombie zombie)
    {
        if (zombie == null) return;

        UI_ZombieInventory prefab = Resources.Load<UI_ZombieInventory>(ZombiePanelPath);
        if (prefab == null) { Debug.LogError($"[UI_Inventory] 프리팹 없음 — {ZombiePanelPath}"); return; }

        Box_ItemGrid.gameObject.SetActive(false);
        UI_ZombieInventory panel = Instantiate(prefab, Box_ItemGrid.transform.parent);
        panel.Init(zombie);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Box_ItemGrid.transform.parent); // 좀비 패널 크기로 맞춤
    }

    // 정수기 패널 표시 — 상자 칸 자리에 생성 (메뉴가 닫히면 같이 삭제), null이면 생성 안 함
    private void ShowWaterPurifier(Interactable_Hideout_WaterPurifier purifier)
    {
        if (purifier == null) return;

        UI_WaterPurifier prefab = Resources.Load<UI_WaterPurifier>(WaterPurifierPanelPath);
        if (prefab == null) { Debug.LogError($"[UI_Inventory] 프리팹 없음 — {WaterPurifierPanelPath}"); return; }

        Box_ItemGrid.gameObject.SetActive(false);
        UI_WaterPurifier panel = Instantiate(prefab, Box_ItemGrid.transform.parent);
        panel.Init(purifier);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Box_ItemGrid.transform.parent); // 정수기 패널 크기로 맞춤
    }


}
