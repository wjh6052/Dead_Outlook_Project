using UnityEngine;

public class Interactable_Item : Interactable
{
    public Item ItemData;
    public double DropTime; // 마지막으로 사라짐 확률을 굴린 게임 시각 (분) — 필드 버린 아이템 제거용

    public void Init(Item item, Vector3 pos)
    {
        ItemData = item;
        DropTime = Mgr_Time.Inst != null ? Mgr_Time.Inst.TotalMinutes : 0.0; // 지금 버림 (불러온 아이템은 FillDropItems에서 덮어씀)
        transform.position = pos;
        gameObject.layer = LayerMask.NameToLayer("Item");
    }

    private void Start()
    {

    }



    // 상호작용 문구 — InteractText가 비어 있으면 "이름 N개 줍기"
    public override string GetInteractText()
    {
        if (!string.IsNullOrEmpty(InteractText) || ItemData == null) return InteractText;
        return $"{ItemData.Name} {ItemData.Amount}개 줍기";
    }

    public override void Interact()
    {
        if (ItemData == null) return;

        InventoryComponent_Player inv = Character_Player.Inst.InventoryComp;
        if (inv.TryAddItem(ItemData))
        {
            Mgr_UI.Inst.ShowInteractUI(false);
            if (Mgr_Map.Inst.CurrentMap != null) Mgr_Map.Inst.CurrentMap.RemoveDropItem(this); // 현재 맵에서 해제
            Destroy(gameObject);
            Mgr_Game.Inst.AutoSave(); // 은신처면 저장
        }
        // 가방 아이템이 인벤토리에 안 들어갈 경우 인벤토리 열고 가방 창 표시 (주머니 있는 옷도)
        else if (ItemData.InnerInventory != null)
        {
            Mgr_PlayerController.Inst.OnInventory();
            Mgr_UI.Inst.ShowContainerWindow(ItemData);
        }
    }
}
