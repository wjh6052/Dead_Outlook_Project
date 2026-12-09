using System.Collections.Generic;
using UnityEngine;

// 은신처 보관 가구 — 보관 칸이 있는 가구 (박스 · 냉장고), F를 누르면 열기 (칸 처리는 BoxStorage)
public class Interactable_Hideout_Box : Interactable_Hideout, IBoxStorage
{
    [field: Header("보관 칸")]
    [field: Tooltip("상자 인벤토리 데이터 (칸 크기 · 아이템)")]
    [field: SerializeField] public InventoryData BoxInventory { get; private set; } // 상자 인벤토리 데이터

    [Tooltip("처음 생성할 아이템 목록 (ID · 개수) — 씬에 놓은 가구의 첫 방문 때 채움")]
    [SerializeField] private List<FItemEntry> SpawnItems;

    public override bool HasItems => BoxInventory.Items.Count > 0;


    public override void Interact()
    {
        ELootSoundType sound = BoxType == EHideoutBoxType.Fridge ? ELootSoundType.Fridge : ELootSoundType.Shelf; // 냉장고 · 일반 창고(선반)
        Mgr_PlayerController.Inst.OpenBox(BoxInventory, sound, transform.position); // 열린 상자 기억 + 메뉴 열기 (상자 칸은 UI_Inventory가 읽어서 표시)
    }


    #region 로드

    // 저장된 칸 크기 · 아이템 불러오기
    protected override void LoadContents(FHideoutBoxSave save) => BoxStorage.Load(BoxInventory, save);

    // 처음 아이템 채우기 — 칸이 모자라면 경고 후 중단 (칸 수는 단계 표)
    public override void SpawnBoxItems() => BoxStorage.Spawn(BoxInventory, SpawnItems, false, this);

    #endregion
}
