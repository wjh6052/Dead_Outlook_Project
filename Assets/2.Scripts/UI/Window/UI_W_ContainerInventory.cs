using UnityEngine;

public class UI_W_ContainerInventory : MonoBehaviour, IUI_WindowContent
{
    public UI_Window Window     { get; set; }
    public Vector2   WindowSize { get; private set; }

    private UI_ItemGrid ItemGrid;
    private Item        Bag; // 열어 둔 가방 (주머니 있는 옷도)

    private void OnDestroy()
    {
        if (Bag != null) Bag.OnMoved -= OnBagMoved;
    }

    // 열어 둔 가방이 다른 UI_ItemGrid로 이동했다면 닫기
    private void OnBagMoved() => Window.WindowClose();

    public void Init(Item bag)
    {
        Bag = bag;
        Bag.OnMoved += OnBagMoved;

        InventoryData data = bag.InnerInventory; // 가방 칸 · 옷 주머니 칸
        float cell    = Mgr_UI.Inst.SlotCellSize;
        float spacing = Mgr_UI.Inst.SlotSpacing;
        WindowSize = new Vector2(
            data.GridWidth  * cell + (data.GridWidth  - 1) * spacing,
            data.GridHeight * cell + (data.GridHeight - 1) * spacing
        );

        ItemGrid = GetComponentInChildren<UI_ItemGrid>();
        ItemGrid.Init(data);
    }
}
