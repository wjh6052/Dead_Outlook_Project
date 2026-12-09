using UnityEngine;

// 은신처 정수기 — 빈 물병(내구도 0~100 미만)을 올려두고 버튼을 누르고 있으면 서서히 채움
public class Interactable_Hideout_WaterPurifier : Interactable_Hideout, IBoxStorage
{
    [field: Header("정수기")]
    [field: Tooltip("물병을 올려두는 슬롯 데이터 (1x2 칸, 물병만 허용)")]
    [field: SerializeField] public InventoryData SlotInventory { get; private set; } = new InventoryData { GridWidth = 1, GridHeight = 2 };

    [field: Tooltip("0%에서 100%까지 물을 채우는 데 걸리는 시간 (초)")]
    [field: SerializeField] public float FillDuration { get; private set; } = 5f;

    public InventoryData BoxInventory => SlotInventory; // 보관 칸 = 물병 칸 (은신처 저장용)
    public override bool HasItems => SlotInventory != null && SlotInventory.Items.Count > 0; // 물병이 있으면 해체 막기

    // 시작할 때 물병 칸 준비
    private void Start()
    {
        InitSlot();
    }

    // 상호작용 — 정수기 패널 열기
    public override void Interact()
    {
        InitSlot();
        Mgr_PlayerController.Inst.OpenWaterPurifier(this);
    }

    // 슬롯 크기 · 물병 전용 필터 보장
    public void InitSlot()
    {
        if (SlotInventory == null) SlotInventory = new InventoryData();
        if (SlotInventory.GridWidth <= 0) SlotInventory.GridWidth = 1;
        if (SlotInventory.GridHeight <= 0) SlotInventory.GridHeight = 2;
        SlotInventory.CanAcceptItem = IsValidBottle;
    }

    // 슬롯에 넣을 수 있는 물병인지 검사
    public bool IsValidBottle(Item item) => item is Item_Food food && food.IsRefillableBottle;

    // 현재 슬롯에 올려진 물병 반환 (없으면 null)
    public Item_Food GetBottle()
    {
        if (SlotInventory == null || SlotInventory.Items.Count == 0) return null;
        return SlotInventory.Items[0] as Item_Food;
    }

    // 현재 슬롯 물병의 물 채움 비율 (0~1)
    public float GetFillRatio()
    {
        Item_Food bottle = GetBottle();
        if (bottle == null || bottle.MaxDurability <= 0f) return 0f;
        return Mathf.Clamp01(bottle.GetFrontDurability() / bottle.MaxDurability);
    }

    // 물을 더 채울 수 있는지 여부
    public bool CanFill()
    {
        Item_Food bottle = GetBottle();
        if (bottle == null || !bottle.IsRefillableBottle) return false;
        return bottle.GetFrontDurability() < bottle.MaxDurability - 0.01f;
    }

    // 홀드 중 매 프레임 호출 — deltaTime만큼 물을 채우고 변화가 있으면 true
    public bool FillStep(float deltaTime)
    {
        if (deltaTime <= 0f || FillDuration <= 0f) return false;
        Item_Food bottle = GetBottle();
        if (bottle == null || !bottle.IsRefillableBottle) return false;
        if (bottle.GetFrontDurability() >= bottle.MaxDurability - 0.01f) return false;

        float amount = bottle.MaxDurability * (deltaTime / FillDuration);
        bottle.RefillFrontDurability(amount);
        return true;
    }

    // 채우기 종료(손 뗌 · 가득 참 · 창 닫힘) 시 무게/UI 갱신 및 자동 저장
    public void FinishFill()
    {
        SlotInventory?.OnChanged?.Invoke();
        if (Mgr_Game.Inst != null) Mgr_Game.Inst.AutoSave();
    }


    #region 로드

    // 저장된 슬롯 내용 불러오기
    protected override void LoadContents(FHideoutBoxSave save)
    {
        InitSlot();
        BoxStorage.Load(SlotInventory, save);
        InitSlot();
    }

    #endregion
}
