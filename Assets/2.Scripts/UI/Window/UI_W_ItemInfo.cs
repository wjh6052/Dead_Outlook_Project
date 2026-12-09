using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 아이템 상세 정보 창 콘텐츠
// - 인벤토리 컨텍스트 메뉴 -> 상세보기 버튼으로 열림
// - 아이콘, 설명, 아이템 타입별 스탯을 표시
public class UI_W_ItemInfo : MonoBehaviour, IUI_WindowContent
{
    public UI_Window Window { get; set; }
    [SerializeField] private Vector2 _windowSize = new Vector2(800, 700);
    public Vector2 WindowSize => _windowSize;

    // UI 참조
    private Image           Icon_BackImage; // 아이콘 배경 (희귀도 색상 적용)
    private Image           Icon_Image;     // 아이템 아이콘
    private TextMeshProUGUI Description_TMP; // 설명 텍스트

    [Header("음식 신선도")]
    [Tooltip("신선도 목록 칸 전체 (음식일 때만 켬)")]
    [SerializeField] private GameObject      Freshness_Scroll;
    [Tooltip("신선도 줄이 들어갈 부모 (스크롤 Content)")]
    [SerializeField] private Transform       Freshness_Content;
    [Tooltip("신선도 한 줄 프리팹")]
    [SerializeField] private UI_FreshnessRow FreshnessRowPrefab;

    // 아이템 데이터를 받아 UI 초기화 (from은 아이템이 있는 칸 — 창에서 사용할 때)
    public void Init(Item item, InventoryData from)
    {
        Icon_BackImage  = transform.Find("Icon_BackImage").GetComponent<Image>();
        Icon_Image      = Icon_BackImage.transform.Find("Icon_Image").GetComponent<Image>();
        Description_TMP = transform.Find("Description_TMP").GetComponent<TextMeshProUGUI>();

        // 공통 — 희귀도 색상, 아이콘
        Color rarityColor = Mgr_UI.Inst.GetRarityColor(item.Rarity);
        rarityColor.a = 0.4f; // 검은 창 위에 진한 희귀도 색으로 표시
        Icon_BackImage.color = rarityColor;
        Icon_Image.sprite    = item.Icon;

        // 3D 미리보기 — 모델을 찾지 못하면 아이콘 표시
        UI_ItemPreview preview = Icon_BackImage.transform.Find("Preview_Image").GetComponent<UI_ItemPreview>();
        Icon_Image.gameObject.SetActive(!preview.Init(item.Prefab));

        // 음식이면 신선도 목록
        Freshness_Scroll.SetActive(item is Item_Food);
        if (item is Item_Food foodItem) CreateFreshnessRows(foodItem, from);

        // 타입별 스탯을 설명 앞에 먼저 출력
        Description_TMP.text = "";

        // 공통 — 무게 (가방은 자체 / 안의 아이템 포함, 주머니 있는 옷도) · 최대 개수 · 크기
        bool isPartialFood = item is Item_Food partialFood && partialFood.CanEatPartial; // 나눠 먹는 음식 — 남은 양만큼 무게
        Description_TMP.text += item.InnerInventory != null || isPartialFood
            ? $"무게 : {item.Weight:0.0} kg / {item.GetTotalWeight():0.0} kg\n"
            : $"무게 : {item.Weight:0.0} kg\n";
        Description_TMP.text += $"최대 개수 : {item.MaxStack}\n";
        Description_TMP.text += $"크기 : {item.TileSizeX} × {item.TileSizeY}\n\n";
        switch (item.ItemType)
        {
            case EItemType.General:
                break;
            case EItemType.WeaponMelee:
                Item_Weapon_Melee melee = item as Item_Weapon_Melee;
                Description_TMP.text += melee.IsBroken // 다 닳으면 실제 데미지 (원래 값)
                    ? $"데미지 : {melee.CurrentDamage:0.##} (원래 {melee.Damage:0.##})\n"
                    : $"데미지 : {melee.Damage:0.##}\n";
                Description_TMP.text += $"무기 종류 : {GetMeleeTypeName(melee.WeaponMeleeType)}\n";
                Description_TMP.text += $"잡는 방식 : {GetHandTypeName(melee.HandType)}\n";
                if (melee.MaxDurability > 0f) // 닳는 무기만 — 다 닳으면 망가짐 표시
                    Description_TMP.text += $"내구도 : {melee.Durability:0} / {melee.MaxDurability:0}{(melee.IsBroken ? " (망가짐)" : "")}\n";
                Description_TMP.text += "\n";
                break;
            case EItemType.Armor:
                Item_Armor armorItem = item as Item_Armor;
                if (armorItem.MaxDurability > 0f) // 닳는 옷만 — 다 닳으면 망가짐 표시
                    Description_TMP.text += $"내구도 : {armorItem.Durability:0} / {armorItem.MaxDurability:0}{(armorItem.IsBroken ? " (망가짐)" : "")}\n";
                InventoryData pocket = item.InnerInventory; // 주머니 있는 옷만
                if (pocket != null) Description_TMP.text += $"주머니 가로 : {pocket.GridWidth}    세로 : {pocket.GridHeight}    총칸 : {pocket.GridWidth * pocket.GridHeight}\n\n";
                break;
            case EItemType.Tool:
                break;
            case EItemType.Food:
                Item_Food food = item as Item_Food;
                if (food.HungerAmount != 0f) Description_TMP.text += $"배고픔 회복 : {food.HungerAmount:0.##}\n"; // 0이면 줄 생략
                if (food.ThirstAmount != 0f) Description_TMP.text += $"목마름 회복 : {food.ThirstAmount:0.##}\n";
                Description_TMP.text += $"먹는 시간 : {food.UseTime:0.##}초\n\n";
                break;
            case EItemType.Medical:
                Item_Medical medical = item as Item_Medical;
                if (medical.HealAmount != 0f) Description_TMP.text += $"체력 회복 : {medical.HealAmount:0.##}\n"; // 0이면 줄 생략
                Description_TMP.text += $"사용 시간 : {medical.UseTime:0.##}초\n\n";
                break;
            case EItemType.Container:
                Item_Container container = item as Item_Container;
                Description_TMP.text += $"가로 : {container.GridWidth}    세로 : {container.GridHeight}    총칸 : {container.GridWidth * container.GridHeight}\n\n";
                break;
            default:
                break;
        }

        // 공통 — 아이템 설명
        Description_TMP.text += item.Description;
    }

    // 신선도 줄 만들기 — 개당 한 줄 (부패한 것이 위), 사용하면 그 음식을 먹고 창 닫기
    private void CreateFreshnessRows(Item_Food food, InventoryData from)
    {
        for (int i = 0; i < food.Freshness.Count; i++)
        {
            float value = food.Freshness[i]; // 버튼마다 자기 값
            string remain = food.CanEatPartial && i < food.Durability.Count ? $"  남은 양 : {Mathf.CeilToInt(food.Durability[i])} / {food.MaxDurability:0}" : ""; // 나눠 먹는 음식만
            UI_FreshnessRow row = Instantiate(FreshnessRowPrefab, Freshness_Content);
            row.Init($"신선도 : {Mathf.FloorToInt(value)}({GetFoodStateName(Item_Food.GetFoodState(value))}){remain}", () =>
            {
                Mgr_PlayerController.Inst.UseItem(food, from, value);
                Window.WindowClose(); // 먹으면 목록이 바뀌니 닫기
            });
        }
    }

    // 음식 상태 → 표시 이름
    private string GetFoodStateName(EFoodState state)
    {
        switch (state)
        {
            case EFoodState.Fresh:   return "신선";
            case EFoodState.Normal:  return "보통";
            case EFoodState.Spoiled: return "상함";
            case EFoodState.Rotten:  return "썩음";
            default:                 return "";
        }
    }

    // 근접 무기 종류 → 표시 이름
    private string GetMeleeTypeName(EWeaponMeleeType type)
    {
        switch (type)
        {
            case EWeaponMeleeType.Fist:  return "주먹";
            case EWeaponMeleeType.TwoHand_Blunt: return "두손 둔기";
            case EWeaponMeleeType.Knife: return "나이프";
            case EWeaponMeleeType.Blunt_Weapon: return "둔기";
            default:                     return "";
        }
    }

    // 한손 · 양손 → 표시 이름
    private string GetHandTypeName(EWeaponHandType type)
    {
        switch (type)
        {
            case EWeaponHandType.OneHand: return "한손";
            case EWeaponHandType.TwoHand: return "양손";
            default:                      return "";
        }
    }
}
