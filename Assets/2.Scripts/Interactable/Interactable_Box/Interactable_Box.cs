using System.Collections.Generic;
using UnityEngine;

// 상자 공통 부모 — 상자 ID · 내용, 열기, 저장된 내용 불러오기, 처음 아이템 채우기 (필드 상자, 칸 처리는 BoxStorage)
public abstract class Interactable_Box : Interactable, IBoxStorage
{
    [field: Header("상자")]
    [field: Tooltip("상자 저장용 ID — 같은 맵 안에서 겹치면 안 됨 (예: Pharmacy_Shelf_01)")]
    [field: SerializeField] public string BoxId { get; protected set; } // 상자 ID

    [field: Tooltip("상자 인벤토리 데이터 (칸 크기 · 아이템)")]
    [field: SerializeField] public InventoryData BoxInventory { get; private set; } // 상자 인벤토리 데이터

    [Tooltip("처음 생성할 아이템 목록 (ID · 개수)")]
    [SerializeField] private List<FItemEntry> SpawnItems;

    protected virtual bool CanExpandGrid => false; // 칸이 모자라면 늘릴 수 있는지 (필드 상자만 — 은신처 상자는 단계 표 칸 수)
    protected virtual ELootSoundType SoundType => ELootSoundType.Shelf; // 여닫기 소리 종류 (필드 상자는 상자 종류로)
    public bool HasSpawnItems => SpawnItems != null && SpawnItems.Count > 0; // 고정 목록이 있는지 (필드 상자는 있으면 파밍 목록 대신 사용)




    public override void Interact()
    {
        Mgr_PlayerController.Inst.OpenBox(BoxInventory, SoundType, transform.position); // 열린 상자 기억 + 메뉴 열기 (상자 칸은 UI_Inventory가 읽어서 표시)
    }



    #region 로드

    // 저장된 내용으로 상자 채우기 — 칸 크기 설정 후 아이템을 저장된 위치에 배치
    public void LoadBoxItems(FBoxSave save) => BoxStorage.Load(BoxInventory, save);

    #endregion




    #region 첫 스폰

    // SpawnItems로 아이템 생성 — MaxStack 초과 시 여러 칸으로 나눠 넣음, 칸이 모자라면 늘리거나(필드) 경고 후 중단
    public void SpawnBoxItems() => BoxStorage.Spawn(BoxInventory, SpawnItems, CanExpandGrid, this);

    // 받은 목록으로 아이템 생성 — 파밍 목록에서 뽑은 아이템 (필드 상자 첫 방문)
    public void SpawnBoxItems(List<FItemEntry> items) => BoxStorage.Spawn(BoxInventory, items, CanExpandGrid, this);

    #endregion




    #region BoxId 발급

    // BoxId 정하기 — 자식이 반드시 구현
    protected abstract void SetBoxId();

    #endregion
}
