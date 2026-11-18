using UnityEngine;

// 장착 칸 종류
public enum EEquipSlotType
{
    Vest,
    Bag,
    Weapon1,
    Weapon2
}

public class InventoryComponent : MonoBehaviour
{
    #region 변수 — 데이터

    public System.Action OnEquipChanged; // 장착이 바뀌면 호출 (UI 다시 그리기)

    [Tooltip("주머니 인벤토리 데이터 (고정)")]
    public InventoryData  PocketData;  // 주머니 인벤토리 데이터 (고정)
    [Tooltip("현재 장착된 조끼 아이템")]
    [SerializeReference] public Item_Container VestItem;    // 현재 장착된 조끼 아이템 (SerializeReference — 비면 null 유지)
    [Tooltip("현재 장착된 가방 아이템")]
    [SerializeReference] public Item_Container BagItem;     // 현재 장착된 가방 아이템
    [Tooltip("1번 슬롯에 장착된 무기 아이템")]
    [SerializeReference] public Item           Weapon_1_Item; // 현재 장착된 무기 1
    [Tooltip("2번 슬롯에 장착된 무기 아이템")]
    [SerializeReference] public Item           Weapon_2_Item; // 현재 장착된 무기 2

    #endregion


    #region 변수 — 몸에 표시된 오브젝트

    [Tooltip("WeaponSocket_1에 생성된 무기 오브젝트")]
    public EquipItem_Weapon Weapon_1; // 현재 WeaponSocket_1에 장착된 무기 오브젝트
    [Tooltip("WeaponSocket_2에 생성된 무기 오브젝트")]
    public EquipItem_Weapon Weapon_2; // 현재 WeaponSocket_2에 장착된 무기 오브젝트

    [Tooltip("BagSocket에 생성된 가방 오브젝트")]
    public EquipItem_Container_Bag BagObject; // 현재 BagSocket에 장착된 가방 오브젝트

    [Tooltip("VestSocket에 생성된 조끼 오브젝트")]
    public EquipItem_Container_Vest VestObject; // 현재 VestSocket에 장착된 조끼 오브젝트

    #endregion


    #region 변수 — 내부

    private IInventory InventoryOwner; // 같은 오브젝트의 IInventory 구현체
    private Character_Player Owner;    // 인벤토리 소유 플레이어 — Character_Player.Awake에서 Init으로 전달
    private System.Collections.Generic.List<InventoryData> WeightWatched = new System.Collections.Generic.List<InventoryData>(); // 무게 갱신용으로 구독 중인 칸 (주머니 · 조끼 · 가방 · 그 안의 가방)

    #endregion



    #region Unity

    private void Awake()
    {
        InventoryOwner = GetComponent<IInventory>();
    }


    private System.Collections.IEnumerator Start()
    {
        // 소켓에 오브젝트 제거 — MeshComp는 Character_Player.Awake에서 세팅되므로 Start에서 접근
        foreach (Transform child in InventoryOwner.MeshComp.HandSocket_R) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.WeaponSocket_1) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.WeaponSocket_2) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.BagSocket) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.VestSocket) Destroy(child.gameObject);

        yield return null;
    }

    private void OnDestroy()
    {
        // 무게 갱신 구독 해제
        foreach (InventoryData data in WeightWatched) data.OnChanged -= OnInventoryChanged;
        WeightWatched.Clear();
    }

    #endregion



    #region 초기화

    // 소유 플레이어 설정 — Character_Player.Awake에서 호출
    public void Init(Character_Player owner)
    {
        Owner = owner;
        RefreshWeightWatch(); // 칸이 바뀌면 무게 갱신
    }

    #endregion



    #region 무게

    // 무게 구독 다시 걸기 — 주머니 · 조끼 · 가방과 그 안에 든 가방 칸까지 모두 (구성이 바뀔 때마다)
    private void RefreshWeightWatch()
    {
        foreach (InventoryData data in WeightWatched) data.OnChanged -= OnInventoryChanged;
        WeightWatched.Clear();

        Watch(PocketData);
        if (VestItem != null) Watch(VestItem.ContainerInventory);
        if (BagItem  != null) Watch(BagItem.ContainerInventory);
    }

    // 칸 하나 구독 — 안에 든 가방 칸도 이어서
    private void Watch(InventoryData data)
    {
        data.OnChanged += OnInventoryChanged;
        WeightWatched.Add(data);

        foreach (Item item in data.Items)
            if (item is Item_Container container) Watch(container.ContainerInventory);
    }

    // 구독 중인 칸이 바뀜 — 가방이 들어오거나 나갔을 수 있으니 구독 다시 걸고 무게 갱신
    private void OnInventoryChanged()
    {
        RefreshWeightWatch();
        OnItemChanged();
    }


    // 아이템 변경 — 줍기 · 장착 · 드래그 이동 · 버리기 · 수량 변경 시 호출
    // 소지한 모든 아이템의 무게를 합산해 플레이어의 CarryWeight에 적용
    public void OnItemChanged()
    {
        float weight = 0f;

        // 주머니
        foreach (Item item in PocketData.Items)
        {
            if (item is Item_Container container) weight += container.GetTotalWeight(); // 컨테이너는 안의 아이템까지 계산
            else                                  weight += item.Weight * item.Amount;
        }

        // 조끼 · 가방 — 자체 무게 + 안의 아이템
        if (VestItem != null) weight += VestItem.GetTotalWeight();
        if (BagItem  != null) weight += BagItem.GetTotalWeight();

        // 무기
        if (Weapon_1_Item != null) weight += Weapon_1_Item.Weight;
        if (Weapon_2_Item != null) weight += Weapon_2_Item.Weight;

        Owner.CarryWeight = weight;
        //Debug.Log($"[InventoryComponent] 아이템 변경 — 소지 무게: {weight}kg");
    }

    #endregion



    #region 아이템 — 넣기 · 사용 · 버리기

    // 장착 슬롯 자동 장착 시도 → Pocket → Vest → Bag 순서로 아이템 추가
    public bool TryAddItem(Item item)
    {
        if (TryEquip(item)) return true; // 장착은 SetWeapon · SetBag · SetVest에서 OnItemChanged 호출

        // 무게는 각 칸의 OnChanged 구독으로 갱신
        return PocketData.TryAddItem(item)
            || VestItem?.ContainerInventory.TryAddItem(item) == true
            || BagItem?.ContainerInventory.TryAddItem(item)  == true;
    }

    // 아이템 지급 — 최대 스택씩 나눠 인벤토리에 넣고, 못 넣은 만큼 플레이어 앞에 스폰, 없는 ID면 false (테스트 탭 · Mgr_Test)
    public bool GiveItem(string id, int count)
    {
        Item data = Mgr_Item.Inst.GetItemData(id);
        if (data == null) { Debug.LogWarning($"[InventoryComponent] 없는 아이템 ID — {id}"); return false; }

        Vector3 front = Owner.transform.position + Owner.transform.forward * 1.5f + Vector3.up * 0.5f; // 플레이어 앞
        int     stack = Mathf.Max(1, data.MaxStack);                                                   // MaxStack 0이면 무한 반복 방지

        int left = count;
        while (left > 0)
        {
            Item item = Mgr_Item.Inst.GetItem(id);
            item.SetAmount(Mathf.Min(left, stack));
            left -= item.Amount;

            if (!TryAddItem(item)) Mgr_Item.Inst.SpawnItem(item, front); // 공간 없음 — 남은 수량 그대로 스폰
        }
        return true;
    }

    // 아이템 count개 소모 — 0개 되면 from 칸에서 삭제 (from이 없으면 주머니 · 조끼 · 가방(안의 가방 포함)에서 찾기)
    public void ConsumeItem(Item item, int count, InventoryData from = null)
    {
        item.DecreaseAmount(count);

        if (item.Amount <= 0)
        {
            // 아이템이 있던 칸 (상자 칸 포함) — 사용 중에 옮겨져서 없으면 내 칸에서 찾기
            if (from == null || !from.RemoveItem(item))
            {
                // 주머니 · 조끼 · 가방과 그 안의 가방 칸까지 찾아서 삭제 (삭제하면 구독 목록이 바뀌니 복사본으로 돌기)
                foreach (InventoryData data in new System.Collections.Generic.List<InventoryData>(WeightWatched))
                    if (data.RemoveItem(item)) break;
            }
        }

        OnItemChanged();
    }

    // 아이템 버리기 — from에서 빼고 플레이어 발밑에 생성 (from이 null이면 장착 중인 아이템 → 해제)
    public void DropItem(InventoryData from, Item item)
    {
        if (from != null) from.RemoveItem(item);
        else
        {
            foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType)))
                if (GetEquip(slot) == item) { SetEquip(slot, null); break; }
        }

        Vector3 pos = Owner.transform.position;
        pos.y += 0.3f;
        Mgr_Item.Inst.SpawnItem(item, pos); // 무게는 칸 OnChanged 구독 · 장착 해제에서 갱신
    }

    #endregion



    #region 장착 — 판단 · 이동

    // 맞는 장착 칸이 비었으면 장착 — 조끼 · 가방 · 무기(1번 → 2번), 장착하면 true
    public bool TryEquip(Item item)
    {
        foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType))) // 조끼 → 가방 → 무기 1 → 무기 2
        {
            if (!CanEquip(slot, item)) continue;
            SetEquip(slot, item);
            return true;
        }
        return false;
    }

    // 그 칸에 장착된 아이템 (없으면 null)
    public Item GetEquip(EEquipSlotType slot)
    {
        switch (slot)
        {
            case EEquipSlotType.Vest:    return VestItem;
            case EEquipSlotType.Bag:     return BagItem;
            case EEquipSlotType.Weapon1: return Weapon_1_Item;
            case EEquipSlotType.Weapon2: return Weapon_2_Item;
            default:                     return null;
        }
    }

    // 그 칸에 장착할 수 있는지 — 칸이 비었고 종류가 맞아야 함
    public bool CanEquip(EEquipSlotType slot, Item item)
    {
        if (item == null || GetEquip(slot) != null) return false;

        switch (slot)
        {
            case EEquipSlotType.Weapon1:
            case EEquipSlotType.Weapon2:
                return item.ItemType == EItemType.WeaponMelee || item.ItemType == EItemType.WeaponRanged;
            case EEquipSlotType.Vest:
                return item is Item_Container vest && vest.ContainerType == EContainerType.Vest;
            case EEquipSlotType.Bag:
                return item is Item_Container bag && bag.ContainerType == EContainerType.Bag;
            default:
                return false;
        }
    }

    // from 칸의 item을 그 칸에 장착 — 장착하면 true
    public bool Equip(EEquipSlotType slot, InventoryData from, Item item)
    {
        if (!CanEquip(slot, item)) return false;

        from?.RemoveItem(item);
        SetEquip(slot, item);
        return true;
    }

    // 장착 칸끼리 옮기기 (예: 무기 1 → 무기 2) — 옮기면 true
    public bool MoveEquip(EEquipSlotType fromSlot, EEquipSlotType toSlot)
    {
        Item item = GetEquip(fromSlot);
        if (!CanEquip(toSlot, item)) return false;

        SetEquip(fromSlot, null);
        SetEquip(toSlot, item);
        return true;
    }

    // 장착 해제 후 to 칸 (x, y)에 놓기 — 배치 · 가방 안에 넣기 (InventoryData/DropItemAt), 놓으면 true
    public bool UnequipDrop(EEquipSlotType slot, InventoryData to, int x, int y, bool rotated)
    {
        Item item = GetEquip(slot);
        if (item == null || to.GetDropResult(item, x, y, rotated, out _, out _, out _) == EDropResult.None) return false; // 놓을 수 없으면 해제 안 함

        SetEquip(slot, null);
        return to.DropItemAt(null, item, x, y, rotated);
    }

    #endregion



    #region 장착 — 실행 (몸에 표시)

    // 그 칸에 장착 / 해제 (item이 null이면 해제) — SetVest · SetBag · SetWeapon으로 연결
    public void SetEquip(EEquipSlotType slot, Item item)
    {
        switch (slot)
        {
            case EEquipSlotType.Vest:    SetVest(item as Item_Container); break;
            case EEquipSlotType.Bag:     SetBag(item as Item_Container);  break;
            case EEquipSlotType.Weapon1: SetWeapon(true,  item);          break;
            case EEquipSlotType.Weapon2: SetWeapon(false, item);          break;
        }
    }

    // 무기 장착/해제 — isFirst: true=1번 슬롯, false=2번 슬롯 / item이 null이면 해제
    public void SetWeapon(bool isFirst, Item item)
    {
        if (isFirst)
        {
            Weapon_1_Item = item;
            if (Weapon_1 != null)
                Destroy(Weapon_1.gameObject); // 기존 무기 오브젝트 제거

            if (item != null)
            {
                // 아이템 프리팹을 WeaponSocket_1에 소환 후 EquipItem_Weapon 컴포넌트 초기화
                Weapon_1 = Instantiate(item.Prefab, InventoryOwner.MeshComp.WeaponSocket_1).GetComponent<EquipItem_Weapon>();
                Weapon_1.InitEquip(item, gameObject);
                Weapon_1.AttachToHolster(InventoryOwner.MeshComp.WeaponSocket_1); // 홀스터 포인트 기준으로 위치 보정
            }
        }
        else
        {
            Weapon_2_Item = item;
            if (Weapon_2 != null)
                Destroy(Weapon_2.gameObject); // 기존 무기 오브젝트 제거

            if (item != null)
            {
                // 아이템 프리팹을 WeaponSocket_2에 소환 후 EquipItem_Weapon 컴포넌트 초기화
                Weapon_2 = Instantiate(item.Prefab, InventoryOwner.MeshComp.WeaponSocket_2).GetComponent<EquipItem_Weapon>();
                Weapon_2.InitEquip(item, gameObject);
                Weapon_2.AttachToHolster(InventoryOwner.MeshComp.WeaponSocket_2); // 홀스터 포인트 기준으로 위치 보정
            }
        }

        InventoryOwner.WeaponSlotUpdate();
        OnItemChanged();
        OnEquipChanged?.Invoke();
    }

    // 가방 장착/해제 — item이 null이면 해제 / 장착하면 가방 오브젝트를 BagSocket에 표시
    public void SetBag(Item_Container item)
    {
        BagItem = item;
        RefreshWeightWatch(); // 가방 칸이 바뀌면 무게 갱신 (이전 가방 구독은 해제)
        OnItemChanged(); // 데이터 변경 직후 호출 — 아래 오브젝트 생성은 중간에 return될 수 있음
        OnEquipChanged?.Invoke();
        if (BagObject != null)
            Destroy(BagObject.gameObject); // 기존 가방 오브젝트 제거
        BagObject = null;

        if (item == null) return;

        // 아이템 프리팹을 BagSocket에 소환
        GameObject bagObject = Instantiate(item.Prefab, InventoryOwner.MeshComp.BagSocket);
        BagObject = bagObject.GetComponent<EquipItem_Container_Bag>();
        if (BagObject == null)
        {
            // 가방 컴포넌트가 없는 프리팹 — 데이터 장착은 유지하고 등에 보이는 오브젝트만 생략
            Debug.LogWarning($"{bagObject.name}에 EquipItem_Container_Bag이 없습니다 ({item.ID})");
            Destroy(bagObject);
            return;
        }

        // 등에 멘 가방은 바닥 아이템이 아니므로 줍기 · 물리 · 충돌 비활성화 (EquipItem)
        BagObject.InitEquip(item, gameObject);
        BagObject.AttachToHolster(InventoryOwner.MeshComp.BagSocket); // 홀스터 포인트 기준으로 위치 보정
    }

    // 조끼 장착/해제 — item이 null이면 해제 / 장착하면 조끼 오브젝트를 VestSocket에 표시
    public void SetVest(Item_Container item)
    {
        VestItem = item;
        RefreshWeightWatch(); // 조끼 칸이 바뀌면 무게 갱신 (이전 조끼 구독은 해제)
        OnItemChanged(); // 데이터 변경 직후 호출 — 아래 오브젝트 생성은 중간에 return될 수 있음
        OnEquipChanged?.Invoke();
        if (VestObject != null)
            Destroy(VestObject.gameObject); // 기존 조끼 오브젝트 제거
        VestObject = null;

        if (item == null) return;

        // 아이템 프리팹을 VestSocket에 소환
        GameObject vestObject = Instantiate(item.Prefab, InventoryOwner.MeshComp.VestSocket);
        VestObject = vestObject.GetComponent<EquipItem_Container_Vest>();
        if (VestObject == null)
        {
            // 조끼 컴포넌트가 없는 프리팹 — 데이터 장착은 유지하고 몸에 보이는 오브젝트만 생략
            Debug.LogWarning($"{vestObject.name}에 EquipItem_Container_Vest가 없습니다 ({item.ID})");
            Destroy(vestObject);
            return;
        }

        // 입은 조끼는 바닥 아이템이 아니므로 줍기 · 물리 · 충돌 비활성화 (EquipItem)
        VestObject.InitEquip(item, gameObject);
        VestObject.AttachToHolster(InventoryOwner.MeshComp.VestSocket); // 홀스터 포인트 기준으로 위치 보정
    }

    #endregion



    #region 저장 · 초기화

    // 저장된 인벤토리로 채우기 — 주머니 · 장착 (Mgr_Game/C_LoadPlayerData에서 호출 — 게임 시작)
    public void LoadInventory(FPlayerInventorySave save)
    {
        ClearInventory(); // 지금 들고 있는 것 비우기 — 장착 칸까지

        // 주머니 — 저장된 위치 그대로 (가방 안 아이템까지)
        Mgr_Item.Inst.LoadItems(PocketData, save.Pocket);
        PocketData.OnChanged?.Invoke(); // 무게 갱신

        // 장착 — 조끼 · 가방이면 안의 아이템 채운 뒤 장착 (몸에 표시까지)
        foreach (FEquipSave equip in save.Equips)
        {
            Item item = Mgr_Item.Inst.GetItem(equip.ID);
            if (item == null) { Debug.LogWarning($"[InventoryComponent] 없는 아이템 ID: {equip.ID} ({equip.Slot})"); continue; }

            if (item is Item_Container container) Mgr_Item.Inst.LoadItems(container.ContainerInventory, equip.Contents);
            SetEquip(equip.Slot, item);
        }
    }

    // 모든 인벤토리 초기화 — 사망 시 아이템 손실 처리
    public void ClearInventory()
    {
        // 주머니 초기화
        PocketData.Items.Clear();
        PocketData.OnChanged?.Invoke();

        // 조끼 초기화
        if (VestItem != null)
        {
            VestItem.ContainerInventory.Items.Clear();
            VestItem.ContainerInventory.OnChanged?.Invoke();
            SetVest(null); // 조끼 해제 — 몸의 조끼 오브젝트도 제거
        }

        // 가방 초기화
        if (BagItem != null)
        {
            BagItem.ContainerInventory.Items.Clear();
            BagItem.ContainerInventory.OnChanged?.Invoke();
            SetBag(null); // 가방 해제 — 등의 가방 오브젝트도 제거
        }

        // 무기 해제
        SetWeapon(true,  null);
        SetWeapon(false, null);
    }

    #endregion
}
