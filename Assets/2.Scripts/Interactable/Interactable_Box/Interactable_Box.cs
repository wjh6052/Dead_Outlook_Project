using UnityEngine;

// 상자 공통 부모 — 상자 ID · 내용, 열기, 저장된 내용 불러오기
public abstract class Interactable_Box : Interactable
{
    [field: Header("상자")]
    [field: Tooltip("상자 저장용 ID — 같은 맵 안에서 겹치면 안 됨 (예: Pharmacy_Shelf_01)")]
    [field: SerializeField] public string BoxId { get; protected set; } // 상자 ID

    [field: Tooltip("상자 인벤토리 데이터 (칸 크기 · 아이템)")]
    [field: SerializeField] public InventoryData BoxInventory { get; private set; } // 상자 인벤토리 데이터




    public override void Interact()
    {
        Mgr_PlayerController.Inst.OpenBox(BoxInventory); // 열린 상자 기억 + 메뉴 열기 (상자 칸은 UI_Inventory가 읽어서 표시)
    }



    #region 로드

    // 저장된 내용으로 상자 채우기 — 칸 크기 설정 후 아이템을 저장된 위치에 배치
    public void LoadBoxItems(FBoxSave save)
    {
        BoxInventory.Items.Clear();
        BoxInventory.GridWidth  = save.GridWidth;
        BoxInventory.GridHeight = save.GridHeight;

        Mgr_Item.Inst.LoadItems(BoxInventory, save.Items); // 저장된 위치 그대로 (자동 배치 X) · 가방 안 아이템까지
    }

    #endregion




    #region BoxId 발급

    // BoxId 정하기 — 자식이 반드시 구현
    protected abstract void SetBoxId();

    #endregion
}
