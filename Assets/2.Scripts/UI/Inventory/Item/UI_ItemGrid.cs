using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UI_ItemGrid : MonoBehaviour
{
    // ── Inspector ────────────────────────────────────────────────────────────
    private RectTransform SlotLayer;
    private RectTransform IconLayer;

    // ── 데이터 ────────────────────────────────────────────────────────────────
    public InventoryData Data { get; private set; }

    // ── 그리드 ────────────────────────────────────────────────────────────────
    private GridLayoutGroup SlotGrid;
    protected UI_ItemSlot[,]  Slots;      // 좌표로 슬롯에 바로 접근 (하이라이트 등)
    protected UI_ItemIcon[,]  OccupiedBy; // 좌표별 점유 아이콘 (칸 → 아이콘 찾기, 하이라이트용 — 배치 판단은 InventoryData)


    private void OnDestroy()
    {
        if (Data != null) Data.OnChanged -= OnDataChanged;
    }

    private void OnDataChanged() => Init(Data);

    public void Init(InventoryData data)
    {
        if (Data != null) Data.OnChanged -= OnDataChanged;
        if (SlotGrid == null)
        {
            SlotLayer = transform.Find("SlotLayer").GetComponent<RectTransform>();
            SlotGrid  = SlotLayer.GetComponent<GridLayoutGroup>();
            SlotGrid.cellSize = Vector2.one * Mgr_UI.Inst.SlotCellSize;
            SlotGrid.spacing  = Vector2.one * Mgr_UI.Inst.SlotSpacing;
        }
        if (IconLayer == null) IconLayer = transform.Find("IconLayer").GetComponent<RectTransform>();

        // 기존 슬롯/아이콘 제거
        foreach (Transform child in SlotLayer) { child.gameObject.SetActive(false); Destroy(child.gameObject); } // 끄고 삭제 (레이아웃에서 바로 빠짐)
        foreach (Transform child in IconLayer) { child.gameObject.SetActive(false); Destroy(child.gameObject); }

        if (data == null) { Data = null; Slots = null; return; }

        Data = data;
        Data.OnChanged += OnDataChanged;

        // 슬롯 생성
        Slots = new UI_ItemSlot[Data.GridWidth, Data.GridHeight];
        SlotGrid.constraintCount = Data.GridWidth;

        for (int y = 0; y < Data.GridHeight; y++)
            for (int x = 0; x < Data.GridWidth; x++)
            {
                UI_ItemSlot slot = Instantiate(Mgr_UI.Inst.SlotPrefab, SlotLayer);
                slot.Init(this, x, y);
                Slots[x, y] = slot;
            }

        // 아이콘 재배치 — 데이터는 읽기만
        OccupiedBy = new UI_ItemIcon[Data.GridWidth, Data.GridHeight];
        foreach (Item item in Data.Items) CreateIcon(item);
    }

    #region UI_ItemIcon에서 호출
    // (x, y) 기준으로 아이템 크기만큼 슬롯 하이라이트 — 판단은 InventoryData/GetDropResult, 여기선 색만 (rotated는 끌면서 돌린 방향)
    public virtual void HighlightSlots(int x, int y, Item item, bool rotated)
    {
        ClearHighlights();

        EDropResult result = Data.GetDropResult(item, x, y, rotated, out Item target, out int anchorX, out int anchorY);
        ESlotHighlight highlight = result == EDropResult.None         ? ESlotHighlight.Invalid
                                 : result == EDropResult.PartialStack ? ESlotHighlight.Partial
                                 :                                      ESlotHighlight.Valid;

        // 다른 아이템 위 (스택 · 가방 안 · 불가) — 그 아이콘 칸 전체
        if (target != null)
        {
            UI_ItemIcon targetIcon = OccupiedBy[x, y];
            if (targetIcon != null) HighlightIconSlots(targetIcon, highlight);
            return;
        }

        // 빈 슬롯 → 배치될 범위
        int sizeX = rotated ? item.TileSizeY : item.TileSizeX;
        int sizeY = rotated ? item.TileSizeX : item.TileSizeY;

        for (int dy = 0; dy < sizeY; dy++)
            for (int dx = 0; dx < sizeX; dx++)
            {
                int nx = anchorX + dx, ny = anchorY + dy;
                if (nx >= 0 && nx < Data.GridWidth && ny >= 0 && ny < Data.GridHeight)
                {
                    Slots[nx, ny].SetHighlight(highlight);

                    // 겹치는 다른 아이콘 배경도 같은 색 (끌고 있는 자기 자신 제외)
                    UI_ItemIcon occupant = OccupiedBy[nx, ny];
                    if (occupant != null && occupant != UI_ItemIcon.BeingDragged) occupant.SetHighlight(highlight);
                }
            }
    }

    // 모든 슬롯 하이라이트 초기화 — 아이콘 배경도 희귀도 색으로
    public void ClearHighlights()
    {
        foreach (UI_ItemSlot slot in Slots)
            slot.SetHighlight(ESlotHighlight.Default);

        if (OccupiedBy == null) return;
        foreach (UI_ItemIcon icon in OccupiedBy)
            if (icon != null) icon.SetHighlight(ESlotHighlight.Default);
    }

    // 아이콘이 점유한 슬롯 전체에 하이라이트 적용
    private void HighlightIconSlots(UI_ItemIcon icon, ESlotHighlight highlight)
    {
        int tx    = icon.ItemData.SlotX;
        int ty    = icon.ItemData.SlotY;
        int tsizX = icon.ItemData.IsRotated ? icon.ItemData.TileSizeY : icon.ItemData.TileSizeX;
        int tsizY = icon.ItemData.IsRotated ? icon.ItemData.TileSizeX : icon.ItemData.TileSizeY;
        for (int dy = 0; dy < tsizY; dy++)
            for (int dx = 0; dx < tsizX; dx++)
                Slots[tx + dx, ty + dy].SetHighlight(highlight);

        icon.SetHighlight(highlight); // 아이콘 배경도 같은 색 (희귀도 색과 섞이지 않게)
    }

    // 드롭 처리 — 데이터 함수 호출만, 데이터가 바뀌면 끌던 아이콘 삭제 후 true (그리드는 OnChanged로 다시 그림) / 안 바뀌면 false (복귀)
    public virtual bool TryDrop(Item item, int x, int y, bool rotated, UI_ItemGrid source, UI_ItemIcon sourceIcon)
    {
        bool changed = source is UI_EquipSlot fromEquip
            ? Character_Player.Inst.InventoryComp.UnequipDrop(fromEquip.Type, Data, x, y, rotated) // 장착 칸에서 끌어옴 — 해제 후 놓기
            : Data.DropItemAt(source.Data, item, x, y, rotated);                                   // 배치 · 스택 · 가방 안 (InventoryData가 판단)

        if (changed) Destroy(sourceIcon.gameObject); // 새로 그린 아이콘이 대신함
        return changed;
    }
    #endregion




    // 아이템 위치(SlotX · SlotY)에 아이콘 생성 + OccupiedBy 등록 — 그리기 전용 (데이터 안 바꿈)
    private void CreateIcon(Item item)
    {
        int x = item.SlotX;
        int y = item.SlotY;
        int sizeX = item.IsRotated ? item.TileSizeY : item.TileSizeX;
        int sizeY = item.IsRotated ? item.TileSizeX : item.TileSizeY;

        // 아이콘 생성 및 OccupiedBy 등록
        UI_ItemIcon icon = Instantiate(Mgr_UI.Inst.IconPrefab, IconLayer);
        icon.Init(item, this);

        for (int dy = 0; dy < sizeY; dy++)
            for (int dx = 0; dx < sizeX; dx++)
                OccupiedBy[x + dx, y + dy] = icon;
    }
}
