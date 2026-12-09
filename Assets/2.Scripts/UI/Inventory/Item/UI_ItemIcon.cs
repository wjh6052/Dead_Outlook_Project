using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UI_ItemIcon : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public Item ItemData { get; private set; } // 아이템 데이터
    public UI_ItemGrid Inventory { get; private set; } // 소속 인벤토리
    private UI_EquipSlot EquipSlot;                      // 장착 슬롯 아이콘 여부

    private RectTransform Icon_Visual;      // 아이콘 비주얼 루트
    private TextMeshProUGUI Amount_TMP;  // 아이템 수량 텍스트
    private Image IconBack_Image;           // 아이템 배경 이미지
    private Image Icon_Image;               // 아이템 이미지
    private GameObject Hidden_Image;        // 탐색 전 빗금 덮개
    private RectTransform Searching_Image;  // 탐색 중 표시 (버퍼링 원)
    [Tooltip("탐색 중 표시가 도는 속도 (초당 각도)")]
    [SerializeField] private float SpinSpeed = 360f;
    private Color RarityColor;              // 희귀도 배경색 (하이라이트 끝나면 되돌릴 색)
    [SerializeField] private float ImagePadding = 5;



    #region 드래그 변수
    public static UI_ItemIcon BeingDragged { get; private set; } // 현재 드래그 중인 아이콘

    private Vector3          StartPosition;        // 드롭 실패 시 복귀 위치
    private Transform        StartParent;          // 드롭 실패 시 복귀 부모
    private UI_ItemGrid     LastHoveredInventory; // 직전 프레임 호버 인벤토리 (하이라이트 초기화용)
    private UI_ItemSlot      LastHoveredSlot;      // 직전 프레임 호버 슬롯 (회전 시 하이라이트 갱신용)
    private GameObject       GhostIcon;            // 드래그 중 원위치에 표시되는 반투명 고스트
    private bool             DragRotated;          // 드래그 중 방향 (아이콘만 돌림, 데이터는 놓을 때 바뀜)

    CanvasGroup CG; // 드래그 시 레이캐스트 제어용
    #endregion


    // 탐색 중 표시 — 지금 탐색 중인 아이템이면 켜고 돌림
    private void Update()
    {
        if (ItemData == null || Searching_Image == null) return;

        bool searching = ItemData.IsHidden && Character_Player.Inst != null && Character_Player.Inst.Search != null
                      && Character_Player.Inst.Search.SearchingItem == ItemData;
        if (Searching_Image.gameObject.activeSelf != searching) Searching_Image.gameObject.SetActive(searching);
        if (searching) Searching_Image.Rotate(0f, 0f, -SpinSpeed * Time.unscaledDeltaTime);
    }

    // 아이콘 생성 시 호출
    public void Init(Item item, UI_ItemGrid inventory, UI_EquipSlot equipSlot = null)
    {
        // 컴포넌트 설정
        {
            IconBack_Image = transform.Find("IconBack_Image").GetComponent<Image>();
            Icon_Image = transform.Find("Icon_Image").GetComponent<Image>();
            Icon_Visual = Icon_Image.GetComponent<RectTransform>();
            Amount_TMP = transform.Find("Amount_TMP").GetComponent<TextMeshProUGUI>();
            Hidden_Image = transform.Find("Hidden_Image").gameObject;
            Searching_Image = transform.Find("Searching_Image").GetComponent<RectTransform>();
            CG = GetComponent<CanvasGroup>();
        }


        ItemData   = item;
        Inventory  = inventory;
        EquipSlot  = equipSlot;

        // 수량 변경 이벤트 구독
        ItemData.OnAmountChanged += OnAmountChanged;
        ItemData.OnRevealed      += UpdateHidden; // 탐색으로 드러나면 덮개 걷기

        // 아이템 아이콘 설정
        Icon_Image.sprite  = item.Icon;

        // 등급별 색상 조정 (알파 0.3 반투명)
        Color rarityColor = Mgr_UI.Inst.GetRarityColor(item.Rarity);
        rarityColor.a = 0.3f;
        RarityColor = rarityColor;
        IconBack_Image.color = rarityColor;

        // 수량 표시 — 무기/컨테이너/방어구는 숨김
        Amount_TMP.gameObject.SetActive(item.HasAmount || (item is Item_Weapon durableWeapon && durableWeapon.MaxDurability > 0f)); // 닳는 무기는 내구도 %
        UpdateAmount();
        UpdateHidden();

        SetRect(false);
    }

    // 드래그 완료 후 아이콘을 새 인벤토리/부모로 이동 — 인벤토리 참조 갱신 후 SetRect 재적용
    public void MoveTo(UI_ItemGrid inventory, Transform parent, UI_EquipSlot equipSlot = null)
    {
        Inventory = inventory;
        EquipSlot = equipSlot;
        transform.SetParent(parent);
        SetRect(false);
    }

    // 아이콘 RectTransform 위치 및 크기 설정
    public void SetRect(bool isDrag)
    {
        RectTransform rt = GetComponent<RectTransform>();
        bool rotated = isDrag ? DragRotated : ItemData.IsRotated; // 드래그 중엔 아이콘 방향, 아니면 데이터 방향

        if (EquipSlot != null && !isDrag)
        {
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta        = transform.parent.GetComponent<RectTransform>().rect.size;
        }
        else
        {
            int sizeX = rotated ? ItemData.TileSizeY : ItemData.TileSizeX;
            int sizeY = rotated ? ItemData.TileSizeX : ItemData.TileSizeY;

            float cellSize = Mgr_UI.Inst.SlotCellSize;
            float spacing  = Mgr_UI.Inst.SlotSpacing;

            Vector2 anchor = isDrag ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);

            rt.pivot            = anchor;
            rt.anchorMin        = anchor;
            rt.anchorMax        = anchor;
            rt.sizeDelta        = new Vector2(sizeX * cellSize + (sizeX - 1) * spacing,
                                              sizeY * cellSize + (sizeY - 1) * spacing);
            rt.anchoredPosition = new Vector2( ItemData.SlotX * (cellSize + spacing),
                                              -ItemData.SlotY * (cellSize + spacing));

            
        }

        Icon_Visual.localRotation = Quaternion.Euler(0f, 0f, rotated ? -90f : 0f);
        Vector2 naturalSize = rotated ? new Vector2(rt.sizeDelta.y, rt.sizeDelta.x) : rt.sizeDelta;
        Icon_Visual.sizeDelta = naturalSize - Vector2.one * (ImagePadding * 2);
    }

    // 드래그 중 아이템 90도 회전 — 아이콘 모양만 (데이터는 놓을 때 InventoryData/DropItemAt에서), sizeDelta·비주얼 갱신 (피벗/위치 유지)
    public void Rotate()
    {
        DragRotated = !DragRotated;

        int sizeX = DragRotated ? ItemData.TileSizeY : ItemData.TileSizeX;
        int sizeY = DragRotated ? ItemData.TileSizeX : ItemData.TileSizeY;

        float cellSize = Mgr_UI.Inst.SlotCellSize;
        float spacing  = Mgr_UI.Inst.SlotSpacing;
        float w = sizeX * cellSize + (sizeX - 1) * spacing;
        float h = sizeY * cellSize + (sizeY - 1) * spacing;

        RectTransform rt = GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(w, h);

        // 회전 시 Icon_Visual 크기를 반전시켜 이미지가 올바르게 채워지도록
        Icon_Visual.localRotation = Quaternion.Euler(0f, 0f, DragRotated ? -90f : 0f);

        // 하이라이트 즉시 갱신
        if (LastHoveredInventory != null && LastHoveredSlot != null)
            LastHoveredInventory.HighlightSlots(LastHoveredSlot.GridX, LastHoveredSlot.GridY, ItemData, DragRotated);
    }

    // 배경 하이라이트 — Default면 희귀도 색, 그 외는 칸 하이라이트 색 (희귀도 색과 섞이지 않게)
    public void SetHighlight(ESlotHighlight highlight)
    {
        IconBack_Image.color = highlight == ESlotHighlight.Default ? RarityColor : Mgr_UI.Inst.GetHighlightColor(highlight);
    }

    // Amount_TMP 텍스트를 ItemData.Amount 기준으로 갱신 — 1개짜리 나눠 먹는 음식(물병)은 남은 양 %
    public void UpdateAmount()
    {
        if (ItemData is Item_Food food && food.CanEatPartial && food.MaxStack == 1 && food.MaxDurability > 0f)
            Amount_TMP.text = $"{Mathf.RoundToInt(food.GetFrontDurability() / food.MaxDurability * 100f)}%";
        else if (ItemData is Item_Weapon weapon && weapon.MaxDurability > 0f) // 닳는 무기 — 내구도 %
            Amount_TMP.text = $"{Mathf.RoundToInt(weapon.Durability / weapon.MaxDurability * 100f)}%";
        else
            Amount_TMP.text = ItemData.Amount.ToString();
    }

    // 빗금 덮개 — 탐색 전이면 켬
    private void UpdateHidden()
    {
        Hidden_Image.SetActive(ItemData.IsHidden);
    }

    // 수량 변경 시 호출 — 숫자만 갱신 (0개 삭제 · 무게는 데이터 쪽에서)
    private void OnAmountChanged()
    {
        UpdateAmount();
    }

    private void OnDestroy()
    {
        // 오브젝트 파괴 시 이벤트 구독 해제 — 파괴 후 이벤트 호출 방지
        if (ItemData != null)
        {
            ItemData.OnAmountChanged -= OnAmountChanged;
            ItemData.OnRevealed      -= UpdateHidden;
        }
    }

    #region 드래그

    // IBeginDragHandler — 드래그 시작 시 한 번 호출
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (ItemData.IsHidden) { eventData.pointerDrag = null; return; } // 탐색 전 — 끌기 취소 (OnDrag · OnEndDrag 안 옴)

        BeingDragged  = this;
        StartPosition = transform.position;
        StartParent   = transform.parent;
        DragRotated   = ItemData.IsRotated; // 지금 방향에서 시작

        // 원위치에 반투명 고스트 생성
        GhostIcon = Instantiate(gameObject, StartParent);
        CanvasGroup ghostCG = GhostIcon.GetComponent<CanvasGroup>();
        ghostCG.alpha          = 0.4f;
        ghostCG.blocksRaycasts = false;
        ghostCG.interactable   = false;

        SetRect(true);

        CG.blocksRaycasts = false;
        transform.SetParent(Mgr_UI.Inst.MainCanvas.transform);
    }

    // IDragHandler — 드래그 중 매 프레임 호출
    public void OnDrag(PointerEventData eventData)
    {
        transform.position = eventData.position;

        GetUIUnderCursor(eventData, out UI_ItemGrid hoveredInventory, out UI_ItemSlot hoveredSlot);

        // 인벤토리가 바뀌었으면 이전 인벤토리 하이라이트 초기화
        if (LastHoveredInventory != null && LastHoveredInventory != hoveredInventory)
            LastHoveredInventory.ClearHighlights();

        // 슬롯 위에 있으면 하이라이트, 인벤토리 위지만 슬롯 밖이면 초기화
        if (hoveredInventory != null && hoveredSlot != null)
            hoveredInventory.HighlightSlots(hoveredSlot.GridX, hoveredSlot.GridY, ItemData, DragRotated);
        else if (hoveredInventory != null)
            hoveredInventory.ClearHighlights();

        LastHoveredInventory = hoveredInventory;
        LastHoveredSlot      = hoveredSlot;
    }

    // 커서 아래 UI_ItemSlot과 소속 UI_ItemGrid를 탐색
    private void GetUIUnderCursor(PointerEventData eventData, out UI_ItemGrid inventory, out UI_ItemSlot slot)
    {
        inventory = null;
        slot      = null;

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        foreach (var result in results)
        {
            UI_ItemSlot found = result.gameObject.GetComponent<UI_ItemSlot>();
            if (found != null && found.Inventory != null)
            {
                slot      = found;
                inventory = found.Inventory;
                break;
            }
        }
    }

    
    // IEndDragHandler — 드래그 종료 시 한 번 호출
    public void OnEndDrag(PointerEventData eventData)
    {
        BeingDragged = null;
        CG.blocksRaycasts = true;

        if (LastHoveredInventory != null) LastHoveredInventory.ClearHighlights();
        LastHoveredInventory = null;

        // 고스트 제거
        if (GhostIcon != null) Destroy(GhostIcon);

        // 드롭 위치 탐색
        GetUIUnderCursor(eventData, out UI_ItemGrid hoveredInventory, out UI_ItemSlot hoveredSlot);

        if (hoveredInventory != null && hoveredSlot != null &&
            hoveredInventory.TryDrop(ItemData, hoveredSlot.GridX, hoveredSlot.GridY, DragRotated, Inventory, this))
            return; // 성공 — 무게는 InventoryComponent가 칸 OnChanged 구독으로 갱신

        // 드롭 실패 (데이터 변화 없음) → 원래 자리로 복귀 (방향은 데이터 그대로라 되돌릴 것 없음)
        transform.position = StartPosition;
        transform.SetParent(StartParent);
        SetRect(false);
    }

    #endregion


    // IPointerClickHandler — 클릭 시 호출
    public void OnPointerClick(PointerEventData eventData)
    {
        if (ItemData.IsHidden) return; // 탐색 전 — 메뉴 안 띄움

        // 우클릭에만 반응
        if (eventData.button == PointerEventData.InputButton.Right)
            Mgr_UI.Inst.ShowContextMenu(this, eventData.position);
    }

}
