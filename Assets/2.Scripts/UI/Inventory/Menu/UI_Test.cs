using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 테스트 탭 패널 (어드민 전용) — 아이템 목록에서 골라 개수만큼 지급 (지급은 InventoryComponent/GiveItem)
public class UI_Test : MonoBehaviour, IUI_MenuPanel
{
    [Tooltip("아이템 줄이 들어갈 부모 (스크롤 Content, Vertical Layout Group)")] [SerializeField] private Transform      ItemList;
    [Tooltip("개수 입력칸 (1~99)")]                                              [SerializeField] private TMP_InputField Count_Input;
    [Tooltip("지급 버튼 (아이템을 골라야 켜짐)")]                                [SerializeField] private Button         Give_Button;

    private const int MaxCount = 99; // 한 번에 지급할 수 있는 최대 개수

    private UI_TestItem ItemPrefab;   // 아이템 줄 프리팹
    private UI_TestItem SelectedItem; // 지금 고른 줄 (없으면 null)


    private void Awake()
    {
        ItemPrefab = Resources.Load<UI_TestItem>("Prefab/UI/Menu/Test/PF_UI_TestItem");
        if (ItemPrefab == null) Debug.LogError("[UI_Test] 프리팹 없음 — Prefab/UI/Menu/Test/PF_UI_TestItem");

        Give_Button.onClick.AddListener(OnClickGive);

        Count_Input.contentType    = TMP_InputField.ContentType.IntegerNumber; // 숫자만
        Count_Input.characterLimit = 2;                                         // 99까지
        Count_Input.onEndEdit.AddListener(_ => Count_Input.text = ReadCount().ToString()); // 입력 끝나면 1~99로 맞춤
    }

    // 테스트 탭 열 때 — 아이템 줄 다시 만들기 (EItemType 순 → 이름순), 선택 · 개수 초기화 (UI_Menu에서 생성 직후 호출)
    public void Init()
    {
        foreach (Transform child in ItemList)
        {
            child.gameObject.SetActive(false); // 삭제 전 레이아웃에서 빼기
            Destroy(child.gameObject);
        }

        SelectItem(null);          // 선택 비우기 · 지급 버튼 끄기
        Count_Input.text = "1";

        if (ItemPrefab == null) return;
        foreach (Item item in Mgr_Item.Inst.GetAllItems().OrderBy(i => i.ItemType).ThenBy(i => i.Name))
            Instantiate(ItemPrefab, ItemList).Init(item, SelectItem);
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
}
