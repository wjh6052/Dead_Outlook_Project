using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UI_ContextMenu : MonoBehaviour
{
    private Button Btn_Info;  // 정보 보기
    private Button Btn_Opne;   // 열기
    private Button Btn_Use;   // 사용
    private Button Btn_Split; // 분할
    private Button Btn_Drop;  // 버리기

    private UI_ItemIcon TargetItemIcon; // 우클릭된 아이콘

    private void Awake()
    {
        Btn_Info    = gameObject.transform.Find("Btn_Info").GetComponent<Button>();
        Btn_Opne    = gameObject.transform.Find("Btn_Opne").GetComponent<Button>();
        Btn_Use     = gameObject.transform.Find("Btn_Use").GetComponent<Button>();
        Btn_Split   = gameObject.transform.Find("Btn_Split").GetComponent<Button>();
        Btn_Drop    = gameObject.transform.Find("Btn_Drop").GetComponent<Button>();

        Btn_Info.onClick.AddListener(OnInfo);
        Btn_Opne.onClick.AddListener(OnOpne);
        Btn_Use.onClick.AddListener(OnUse);
        Btn_Split.onClick.AddListener(OnSplit);
        Btn_Drop.onClick.AddListener(OnDrop);
    }

    public void Init(UI_ItemIcon itemIcon, Vector2 position)
    {
        TargetItemIcon = itemIcon;
        transform.position = position;

        Item item = itemIcon.ItemData;
        // 컨테이너(가방 등)만 열기 버튼 표시
        Btn_Opne.gameObject.SetActive(item.CanOpen);
        // 음식 / 의료 아이템만 사용 버튼 표시
        Btn_Use.gameObject.SetActive(item.CanUse);
        // 무기·방어구·컨테이너는 분할 불가
        Btn_Split.gameObject.SetActive(item.HasAmount);
        // 수량이 1 이하면 분할 버튼 비활성화
        Btn_Split.interactable = item.CanSplit;
    }

    private void Update()
    {
        if (!Mouse.current.leftButton.wasPressedThisFrame && !Mouse.current.rightButton.wasPressedThisFrame) return;

        // 클릭 위치가 컨텍스트 메뉴 영역 밖이면 파괴
        if (!RectTransformUtility.RectangleContainsScreenPoint(
                GetComponent<RectTransform>(), Mouse.current.position.ReadValue()))
            Destroy(gameObject);
    }



    // 상세 보기 버튼
    private void OnInfo()
    {
        Mgr_UI.Inst.ShowItemInfoWindow(TargetItemIcon.ItemData, TargetItemIcon.Inventory.Data); // 아이템이 있는 칸도 전달 (창에서 사용)
        Destroy(gameObject);
    }

    // 열기(가방) 버튼
    private void OnOpne()
    {
        Mgr_UI.Inst.ShowContainerWindow(TargetItemIcon.ItemData); // 가방 · 주머니 있는 옷
        Destroy(gameObject);
    }

    // 사용 버튼
    private void OnUse()
    {
        Mgr_PlayerController.Inst.UseItem(TargetItemIcon.ItemData, TargetItemIcon.Inventory.Data); // 사용 · 메뉴 닫기는 Mgr_PlayerController에서 (아이템이 있는 칸도 전달)

        Destroy(gameObject);
    }

    // 분할 버튼
    private void OnSplit()
    {
        Mgr_UI.Inst.ShowSplitWindow(TargetItemIcon);
        Destroy(gameObject);
    }

    // 버리기 버튼
    private void OnDrop()
    {
        Item item = TargetItemIcon.ItemData;

        // 칸 데이터에서 빼고 생성 — 그리드는 OnChanged로 다시 그림 (장착 칸은 Data가 없음(null) → 장착 해제)
        InventoryComponent owner = TargetItemIcon.Inventory is UI_EquipSlot slot ? slot.Owner : Character_Player.Inst.InventoryComp; // 장착 칸은 그 칸의 주인이 해제 (좀비 장착 칸 등)
        owner.DropItem(TargetItemIcon.Inventory.Data, item);

        Destroy(gameObject);
    }
    
}
