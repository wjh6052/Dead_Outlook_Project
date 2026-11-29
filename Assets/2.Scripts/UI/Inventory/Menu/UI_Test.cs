using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 테스트 탭 패널 (어드민 전용) — 아이템 목록에서 골라 개수만큼 지급 (지급은 InventoryComponent/GiveItem)
public class UI_Test : MonoBehaviour, IUI_MenuPanel
{
    [Tooltip("아이템 줄이 들어갈 부모 (스크롤 Content, Vertical Layout Group)")] [SerializeField] private Transform      ItemList;
    [Tooltip("태그 버튼이 들어갈 부모 (Grid Layout Group)")]                    [SerializeField] private Transform      TagList;
    [Tooltip("개수 입력칸 (1~99)")]                                              [SerializeField] private TMP_InputField Count_Input;
    [Tooltip("지급 버튼 (아이템을 골라야 켜짐)")]                                [SerializeField] private Button         Give_Button;

    [Header("스탯 조절")]
    [Tooltip("체력 수치 글자")]             [SerializeField] private TMP_Text HP_Text;
    [Tooltip("체력 깎기 버튼")]             [SerializeField] private Button   HP_Down_Button;
    [Tooltip("체력 회복 버튼")]             [SerializeField] private Button   HP_Up_Button;
    [Tooltip("배고픔 수치 글자")]           [SerializeField] private TMP_Text Hunger_Text;
    [Tooltip("배고픔 깎기 버튼")]           [SerializeField] private Button   Hunger_Down_Button;
    [Tooltip("배고픔 회복 버튼")]           [SerializeField] private Button   Hunger_Up_Button;
    [Tooltip("목마름 수치 글자")]           [SerializeField] private TMP_Text Thirst_Text;
    [Tooltip("목마름 깎기 버튼")]           [SerializeField] private Button   Thirst_Down_Button;
    [Tooltip("목마름 회복 버튼")]           [SerializeField] private Button   Thirst_Up_Button;
    [Tooltip("스태미나 무한 켜기 · 끄기 버튼")] [SerializeField] private Button   InfiniteStamina_Button;
    [Tooltip("스태미나 무한 버튼 글자")]    [SerializeField] private TMP_Text InfiniteStamina_Text;

    [Header("캐릭터 모델")]
    [Tooltip("마네킹으로 바꾸기 버튼")]     [SerializeField] private Button   Mannequin_Button;
    [Tooltip("역무원으로 바꾸기 버튼")]     [SerializeField] private Button   StationAttendant_Button;
    [Tooltip("철도경찰로 바꾸기 버튼")]     [SerializeField] private Button   RailwayPolice_Button;

    private const int   MaxCount = 99;  // 한 번에 지급할 수 있는 최대 개수
    private const float StatStep = 10f; // 버튼 한 번에 바뀌는 스탯 값

    private UI_TestItem ItemPrefab;   // 아이템 줄 프리팹
    private UI_TestItem SelectedItem; // 지금 고른 줄 (없으면 null)
    private Button      TagPrefab;    // 태그 버튼 프리팹
    private readonly List<KeyValuePair<Button, EItemType?>> TagButtons = new List<KeyValuePair<Button, EItemType?>>(); // 만든 태그 버튼 · 종류 (null = 전체)
    private static EItemType? CurrentTag; // 마지막으로 고른 태그 (null = 전체) — 게임을 켜 둔 동안 유지


    private void Awake()
    {
        ItemPrefab = Resources.Load<UI_TestItem>("Prefab/UI/Menu/Test/PF_UI_TestItem");
        if (ItemPrefab == null) Debug.LogError("[UI_Test] 프리팹 없음 — Prefab/UI/Menu/Test/PF_UI_TestItem");
        TagPrefab = Resources.Load<Button>("Prefab/UI/Menu/Test/PF_UI_TestTag");
        if (TagPrefab == null) Debug.LogError("[UI_Test] 프리팹 없음 — Prefab/UI/Menu/Test/PF_UI_TestTag");

        Give_Button.onClick.AddListener(OnClickGive);

        Count_Input.contentType    = TMP_InputField.ContentType.IntegerNumber; // 숫자만
        Count_Input.characterLimit = 2;                                         // 99까지
        Count_Input.onEndEdit.AddListener(_ => Count_Input.text = ReadCount().ToString()); // 입력 끝나면 1~99로 맞춤

        BindStatButton(HP_Down_Button,     EPlayerStatType.HP,     -StatStep);
        BindStatButton(HP_Up_Button,       EPlayerStatType.HP,      StatStep);
        BindStatButton(Hunger_Down_Button, EPlayerStatType.Hunger, -StatStep);
        BindStatButton(Hunger_Up_Button,   EPlayerStatType.Hunger,  StatStep);
        BindStatButton(Thirst_Down_Button, EPlayerStatType.Thirst, -StatStep);
        BindStatButton(Thirst_Up_Button,   EPlayerStatType.Thirst,  StatStep);
        InfiniteStamina_Button.onClick.AddListener(OnClickInfiniteStamina);

        Mannequin_Button.onClick.AddListener(() => OnClickCharacter(ECharacterType.Mannequin));
        StationAttendant_Button.onClick.AddListener(() => OnClickCharacter(ECharacterType.StationAttendant));
        RailwayPolice_Button.onClick.AddListener(() => OnClickCharacter(ECharacterType.RailwayPolice));
    }

    private void Update()
    {
        RefreshStats();
    }

    // 테스트 탭 열 때 — 아이템 줄 다시 만들기 (EItemType 순 → 이름순), 선택 · 개수 초기화 (UI_Menu에서 생성 직후 호출) · 태그 버튼 만들고 마지막 태그로 표시
    public void Init()
    {
        SelectItem(null);          // 선택 비우기 · 지급 버튼 끄기
        Count_Input.text = "1";

        CreateTags();
        ShowItems(CurrentTag);
    }

    // 태그 버튼 만들기 — 전체 + 아이템이 있는 종류만 (EItemType 순)
    private void CreateTags()
    {
        ClearChildren(TagList);
        TagButtons.Clear();
        if (TagPrefab == null) return;

        AddTag("전체", null);
        foreach (EItemType type in Mgr_Item.Inst.GetAllItems().Select(i => i.ItemType).Distinct().OrderBy(t => t))
            AddTag(GetTypeName(type), type);

        if (!TagButtons.Exists(tag => tag.Value == CurrentTag)) CurrentTag = null; // 기억한 종류의 아이템이 없어졌으면 전체
    }

    // 태그 버튼 하나 — 누르면 그 종류만 표시
    private void AddTag(string label, EItemType? type)
    {
        Button button = Instantiate(TagPrefab, TagList);
        button.GetComponentInChildren<TMP_Text>().text = label;
        button.onClick.AddListener(() => ShowItems(type));
        TagButtons.Add(new KeyValuePair<Button, EItemType?>(button, type));
    }

    // 태그의 아이템만 표시 — null이면 전체, 고른 태그 버튼은 눌린 상태(비활성)로
    private void ShowItems(EItemType? type)
    {
        CurrentTag = type;
        foreach (KeyValuePair<Button, EItemType?> tag in TagButtons) tag.Key.interactable = tag.Value != type;

        SelectItem(null);
        ClearChildren(ItemList);

        if (ItemPrefab == null) return;
        foreach (Item item in Mgr_Item.Inst.GetAllItems().Where(i => type == null || i.ItemType == type).OrderBy(i => i.ItemType).ThenBy(i => i.Name))
            Instantiate(ItemPrefab, ItemList).Init(item, SelectItem);
    }

    // 자식 모두 삭제
    private static void ClearChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false); // 삭제 전 레이아웃에서 빼기
            Destroy(child.gameObject);
        }
    }

    // 태그에 쓸 종류 이름
    private static string GetTypeName(EItemType type)
    {
        switch (type)
        {
            case EItemType.General:      return "기타";
            case EItemType.WeaponMelee:  return "근접무기";
            case EItemType.WeaponRanged: return "원거리무기";
            case EItemType.Armor:        return "방어구";
            case EItemType.Tool:         return "도구";
            case EItemType.Food:         return "음식";
            case EItemType.Medical:      return "의료";
            case EItemType.Container:    return "컨테이너";
            default:                     return type.ToString();
        }
    }

    // 아이템 줄 선택 — 이전 줄 선택 풀고 새 줄 선택, 고른 줄 있으면 지급 버튼 켬
    private void SelectItem(UI_TestItem row)
    {
        if (SelectedItem != null) SelectedItem.SetSelected(false);

        SelectedItem = row;
        if (SelectedItem != null) SelectedItem.SetSelected(true);

        Give_Button.interactable = SelectedItem != null;
    }

    // 입력한 개수 — 숫자가 아니면 1, 1~99로 맞춤
    private int ReadCount()
    {
        if (!int.TryParse(Count_Input.text, out int count)) count = 1;
        return Mathf.Clamp(count, 1, MaxCount);
    }

    // 지급 — 고른 아이템을 개수만큼 (공간 없으면 플레이어 앞에 스폰), 결과를 시스템 메시지로
    private void OnClickGive()
    {
        if (SelectedItem == null) return;

        int count = ReadCount();
        Count_Input.text = count.ToString();

        if (Character_Player.Inst.InventoryComp.GiveItem(SelectedItem.ItemData.ID, count))
            Mgr_UI.Inst.ShowSystemMessage($"{SelectedItem.ItemData.Name} {count}개 지급");
    }

    // 스탯 버튼 연결
    private void BindStatButton(Button button, EPlayerStatType type, float amount)
    {
        button.onClick.AddListener(() => Character_Player.Inst.AdjustStat(type, amount));
    }

    // 스태미나 무한 켜기 · 끄기
    private void OnClickInfiniteStamina()
    {
        Character_Player player = Character_Player.Inst;
        player.SetInfiniteStamina(!player.IsInfiniteStamina);
    }

    // 캐릭터 모델 버튼 — 바꾸기는 PlayerModel/ChangeModel, 못 바꾸면 이유 표시
    private void OnClickCharacter(ECharacterType type)
    {
        if (!Character_Player.Inst.GetComponent<PlayerModel>().ChangeModel(type, out string error)) Mgr_UI.Inst.ShowSystemMessage(error);
        else Character_Player.Inst.ApplyCharacterStat(type); // 캐릭터 스탯 배율
    }

    // 스탯 수치 · 스태미나 무한 상태 표시
    private void RefreshStats()
    {
        Character_Player player = Character_Player.Inst;
        if (player == null) return;

        HP_Text.text     = $"체력 {player.HP.Current:0} / {player.HP.Max:0}";
        Hunger_Text.text = $"배고픔 {player.Hunger.Current:0} / {player.Hunger.Max:0}";
        Thirst_Text.text = $"목마름 {player.Thirst.Current:0} / {player.Thirst.Max:0}";
        InfiniteStamina_Text.text = $"스태미나 무한: {(player.IsInfiniteStamina ? "ON" : "OFF")}";
    }
}
