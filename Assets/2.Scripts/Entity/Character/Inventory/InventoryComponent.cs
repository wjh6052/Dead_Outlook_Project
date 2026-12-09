using UnityEngine;

// 장착 칸 종류
public enum EEquipSlotType
{
    Vest,
    Bag,
    Hip_R, // 오른쪽 허리 (한손 무기)
    Hip_L, // 왼쪽 허리 (한손 무기)
    Back,  // 등 (양손 무기)
    Hat,    // 모자
    Outer,  // 겉옷
    Top,    // 상의
    Bottom, // 하의
    Shoes,  // 신발
    Wrist,  // 손목 (시계)
    Throwable // 던지는 아이템 (4번 키, 오른손) — 세이브 번호 유지를 위해 맨 끝
}

// 인벤토리 공통 부모 — 가방 · 옷 칸, 장착 판단 · 이동, 몸에 옷 · 가방 표시 (플레이어 InventoryComponent_Player · 좀비 InventoryComponent_Zombie, 주머니는 입은 옷에서)
public abstract class InventoryComponent : MonoBehaviour
{
    #region 변수 — 데이터

    public System.Action OnEquipChanged; // 장착이 바뀌면 호출 (UI 다시 그리기)

    [Tooltip("현재 장착된 가방 아이템")]
    [SerializeReference] public Item_Container BagItem;     // 현재 장착된 가방 아이템
    [Tooltip("현재 입은 모자")]
    [SerializeReference] public Item_Armor     Hat_Item;    // 현재 모자
    [Tooltip("현재 입은 겉옷")]
    [SerializeReference] public Item_Armor     Outer_Item;  // 현재 겉옷
    [Tooltip("현재 입은 상의")]
    [SerializeReference] public Item_Armor     Top_Item;    // 현재 상의
    [Tooltip("현재 입은 하의")]
    [SerializeReference] public Item_Armor     Bottom_Item; // 현재 하의
    [Tooltip("현재 신은 신발")]
    [SerializeReference] public Item_Armor     Shoes_Item;  // 현재 신발
    [Tooltip("현재 찬 손목 아이템 (시계)")]
    [SerializeReference] public Item_Armor     Wrist_Item;  // 현재 손목

    #endregion


    #region 변수 — 몸에 표시된 오브젝트

    [Tooltip("BagSocket에 생성된 가방 오브젝트")]
    public EquipItem_Container_Bag BagObject; // 현재 BagSocket에 장착된 가방 오브젝트

    private readonly System.Collections.Generic.Dictionary<EEquipSlotType, EquipItem_Armor> ArmorObjects = new System.Collections.Generic.Dictionary<EEquipSlotType, EquipItem_Armor>(); // 칸별로 몸에 표시된 옷 오브젝트

    #endregion


    #region 변수 — 내부

    protected MeshComponent MeshComp; // 같은 오브젝트의 소켓 · 몸 메쉬 — 옷 · 가방 표시용
    private Mesh OriginalBodyMesh;    // 몸 숨기기 전 원래 몸 메쉬 (처음 옷을 바꿀 때 기록)

    #endregion



    #region Unity

    protected virtual void Awake()
    {
        MeshComp = GetComponent<MeshComponent>();
    }

    #endregion



    #region 내용 변경 알림

    // 칸 내용 · 장착이 바뀜 — 자식이 덮어씀 (플레이어는 무게 갱신)
    protected virtual void OnContentsChanged() { }

    #endregion



    #region 아이템 — 넣기

    // 소지 칸으로 쓰는 장착 아이템 — 넣는 순서대로 (하의 → 겉옷 → 가방), 자식이 칸을 더함 (플레이어는 조끼)
    protected virtual Item[] GetCarryItems() => new Item[] { Bottom_Item, Outer_Item, BagItem };

    // 소지 칸 — 넣는 순서대로 (하의 주머니 → 겉옷 주머니 → 조끼 → 가방), 없는 칸은 빠짐
    public System.Collections.Generic.List<InventoryData> GetCarryInventories()
    {
        System.Collections.Generic.List<InventoryData> list = new System.Collections.Generic.List<InventoryData>();
        foreach (Item item in GetCarryItems())
            if (item?.InnerInventory != null) list.Add(item.InnerInventory);
        return list;
    }

    // 장착 슬롯 자동 장착 시도 → 하의 주머니 → 겉옷 주머니 → Vest → Bag 순서로 아이템 추가
    public bool TryAddItem(Item item)
    {
        if (TryEquip(item)) return true; // 장착은 SetWeapon · SetBag · SetVest에서 OnItemChanged 호출

        // 무게는 각 칸의 OnChanged 구독으로 갱신
        foreach (InventoryData data in GetCarryInventories())
            if (data.TryAddItem(item)) return true;
        return false;
    }

    #endregion



    #region 장착 — 불러오기

    // 저장된 장착 칸 채우기 — 조끼 · 가방 · 주머니 있는 옷이면 안의 아이템 채운 뒤 장착 (몸에 표시까지, 비우기는 부르는 쪽에서)
    public void LoadEquips(System.Collections.Generic.List<FEquipSave> equips)
    {
        foreach (FEquipSave equip in equips)
        {
            Item item = Mgr_Item.Inst.GetItem(equip.ID);
            if (item == null) { Debug.LogWarning($"[InventoryComponent] 없는 아이템 ID: {equip.ID} ({equip.Slot})"); continue; }

            if (item.InnerInventory != null) Mgr_Item.Inst.LoadItems(item.InnerInventory, equip.Contents);
            if (item is Item_Armor armor) armor.LoadDurability(equip.Durability); // 옷이면 내구도
            if (item is Item_Weapon weapon) weapon.LoadDurability(equip.Durability); // 무기면 내구도
            if (item is Item_Throwable throwable) throwable.LoadThrowCounts(equip.Durability); // 던지는 아이템이면 던진 횟수
            item.SetHidden(equip.IsHidden); // 탐색 전 여부
            SetEquip(GetLoadSlot(equip.Slot, item), item);
        }
    }

    // 불러올 칸 — 기본은 저장된 칸 그대로 (플레이어는 양손 무기를 등으로)
    protected virtual EEquipSlotType GetLoadSlot(EEquipSlotType slot, Item item) => slot;

    #endregion



    #region 아이템 — 버리기

    // 아이템 버리기 — from에서 빼고 발밑에 생성 (from이 null이면 장착 중인 아이템 → 해제)
    public void DropItem(InventoryData from, Item item)
    {
        if (from != null) from.RemoveItem(item);
        else
        {
            foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType)))
                if (GetEquip(slot) == item) { SetEquip(slot, null); break; }
        }

        Vector3 pos = transform.position;
        pos.y += 0.3f;
        Mgr_Item.Inst.SpawnItem(item, pos); // 무게는 칸 OnChanged 구독 · 장착 해제에서 갱신
    }

    #endregion



    #region 장착 — 판단 · 이동

    // 맞는 장착 칸이 비었으면 장착 — 조끼 · 가방 · 한손 무기(오른쪽 → 왼쪽 허리) · 양손 무기(등), 장착하면 true
    // 묶음은 1개만 장착하고 false — 남은 묶음은 부르는 쪽에서 (TryAddItem)
    public bool TryEquip(Item item)
    {
        foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType))) // 조끼 → 가방 → 오른쪽 허리 → 왼쪽 허리 → 등
        {
            if (!CanEquip(slot, item)) continue;
            if (item.Amount > 1) { SetEquip(slot, SplitOne(item)); return false; } // 장착 칸은 1개만
            SetEquip(slot, item);
            return true;
        }
        return false;
    }

    // 그 칸에 장착된 아이템 (없으면 null) — 가방 · 옷, 자식이 칸을 더함
    public virtual Item GetEquip(EEquipSlotType slot)
    {
        switch (slot)
        {
            case EEquipSlotType.Bag:     return BagItem;
            case EEquipSlotType.Hat:     return Hat_Item;
            case EEquipSlotType.Outer:   return Outer_Item;
            case EEquipSlotType.Top:     return Top_Item;
            case EEquipSlotType.Bottom:  return Bottom_Item;
            case EEquipSlotType.Shoes:   return Shoes_Item;
            case EEquipSlotType.Wrist:   return Wrist_Item;
            default:                     return null;
        }
    }

    // 그 종류의 옷인지
    protected bool IsArmorType(Item item, EArmorType type) => item is Item_Armor armor && armor.ArmorType == type;

    // 그 칸에 장착할 수 있는지 — 칸이 비었고 종류가 맞아야 함 (가방 · 옷, 자식이 칸을 더함)
    public virtual bool CanEquip(EEquipSlotType slot, Item item)
    {
        if (item == null) return false;

        if (GetEquip(slot) != null) return false;

        switch (slot)
        {
            case EEquipSlotType.Bag:
                return item is Item_Container bag && bag.ContainerType == EContainerType.Bag;
            case EEquipSlotType.Hat:    return IsArmorType(item, EArmorType.Hat);
            case EEquipSlotType.Outer:  return IsArmorType(item, EArmorType.Outer);
            case EEquipSlotType.Top:    return IsArmorType(item, EArmorType.Top);
            case EEquipSlotType.Bottom: return IsArmorType(item, EArmorType.Bottom);
            case EEquipSlotType.Shoes:  return IsArmorType(item, EArmorType.Shoes);
            case EEquipSlotType.Wrist:  return IsArmorType(item, EArmorType.Wrist);
            default:
                return false;
        }
    }

    // from 칸의 item을 그 칸에 장착 — 장착하면 true
    public bool Equip(EEquipSlotType slot, InventoryData from, Item item)
    {
        if (!CanEquip(slot, item)) return false;

        if (item.Amount > 1) { SetEquip(slot, SplitOne(item)); return true; } // 장착 칸은 1개만 — 남은 묶음은 원래 칸에
        from?.RemoveItem(item);
        SetEquip(slot, item);
        return true;
    }

    // 묶음에서 1개 떼기 — 개당 값(던진 횟수 등)도 같이 옮김
    private Item SplitOne(Item item)
    {
        Item one = item.Copy();
        one.SetAmount(0);
        item.MoveAmountTo(one, 1);
        return one;
    }

    // 장착 칸끼리 옮기기 (예: 오른쪽 허리 → 왼쪽 허리) — 옮기면 true · from이 있으면 다른 인벤토리의 장착 칸에서 (좀비 ↔ 플레이어)
    public bool MoveEquip(EEquipSlotType fromSlot, EEquipSlotType toSlot, InventoryComponent from = null)
    {
        if (from == null) from = this;
        Item item = from.GetEquip(fromSlot);
        if (!CanEquip(toSlot, item))
        {
            if (!CanSwapEquip(fromSlot, toSlot, from)) return false;

            // 두 칸 서로 바꾸기
            Item toItem = GetEquip(toSlot);
            SetEquip(fromSlot, toItem);
            SetEquip(toSlot, item);
            return true;
        }

        from.SetEquip(fromSlot, null);
        SetEquip(toSlot, item);
        return true;
    }

    // 두 장착 칸의 아이템을 서로 바꿀 수 있는지 — 기본은 불가, 자식이 칸을 정함 (플레이어는 양쪽 허리)
    public virtual bool CanSwapEquip(EEquipSlotType fromSlot, EEquipSlotType toSlot, InventoryComponent from) => false;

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

    // 그 칸에 장착 / 해제 (item이 null이면 해제) — 가방 · 옷, 자식이 칸을 더함
    public virtual void SetEquip(EEquipSlotType slot, Item item)
    {
        switch (slot)
        {
            case EEquipSlotType.Bag:     SetBag(item as Item_Container);  break;
            case EEquipSlotType.Hat:
            case EEquipSlotType.Outer:
            case EEquipSlotType.Top:
            case EEquipSlotType.Bottom:
            case EEquipSlotType.Shoes:
            case EEquipSlotType.Wrist:   SetArmor(slot, item as Item_Armor); break;
        }
    }

    // 옷 장착/해제 — item이 null이면 해제
    public void SetArmor(EEquipSlotType slot, Item_Armor item)
    {
        switch (slot)
        {
            case EEquipSlotType.Hat:    Hat_Item    = item; break;
            case EEquipSlotType.Outer:  Outer_Item  = item; break;
            case EEquipSlotType.Top:    Top_Item    = item; break;
            case EEquipSlotType.Bottom: Bottom_Item = item; break;
            case EEquipSlotType.Shoes:  Shoes_Item  = item; break;
            case EEquipSlotType.Wrist:  Wrist_Item  = item; break;
            default: return; // 옷 칸이 아님
        }

        OnContentsChanged();
        OnEquipChanged?.Invoke();

        // 기존 옷 오브젝트 제거
        if (ArmorObjects.TryGetValue(slot, out EquipItem_Armor oldArmor))
        {
            if (oldArmor != null) Destroy(oldArmor.gameObject);
            ArmorObjects.Remove(slot);
        }

        if (item != null) SpawnArmorObject(slot, item);
        RefreshBodyHide(); // 입은 옷에 맞게 옷 밑의 몸 숨기기
    }

    // 옷 오브젝트를 몸에 표시 — 입는 메쉬가 없거나 뼈가 안 맞으면 데이터 장착만
    private void SpawnArmorObject(EEquipSlotType slot, Item_Armor item)
    {
        if (MeshComp == null || MeshComp.BodyMesh == null) return; // 몸 메쉬 없음 — 데이터 장착만

        EquipItem_Armor armor = SpawnArmorOnBody(item, MeshComp.BodyMesh, OriginalBodyMesh, gameObject, UseClothCollision);
        if (armor != null) ArmorObjects[slot] = armor;
    }

    // 입은 옷에 실행 중 옷-몸 접촉 계산을 붙일지 — 매 프레임 계산이라 무거움 (좀비는 끔)
    protected virtual bool UseClothCollision => true;

    // 착용용 프리팹(_Worn)을 몸 뼈에 연결해 생성 — 입는 메쉬가 없거나 뼈가 안 맞으면 null (캐릭터 선택 미리보기도 사용)
    public static EquipItem_Armor SpawnArmorOnBody(Item_Armor item, SkinnedMeshRenderer body, Mesh originalBody, GameObject owner, bool useClothCollision = true)
    {
        // 입는 메쉬가 없는 옷 — 데이터 장착은 유지하고 몸에 보이는 오브젝트만 생략
        GameObject      wornPrefab  = item is Item_Armor armorItem ? armorItem.WornPrefab : null; // 착용용 프리팹 (_Worn)
        EquipItem_Armor armorPrefab = wornPrefab != null ? wornPrefab.GetComponent<EquipItem_Armor>() : null;
        if (armorPrefab == null || armorPrefab.WornMesh == null)
        {
            Debug.LogWarning($"[InventoryComponent] 입는 메쉬가 없어 몸에 표시하지 않음 — {item.ID}");
            return null;
        }

        // 몸과 같은 모델 아래에 생성 후 플레이어 뼈에 연결
        EquipItem_Armor armor = Instantiate(armorPrefab, body.transform.parent);

        armor.InitEquip(item, owner); // 줍기 · 물리 · 충돌 비활성화
        armor.AttachToSocket(body.transform.parent);
        if (!armor.BindToBody(body, originalBody, useClothCollision))
        {
            Destroy(armor.gameObject); // 뼈가 맞지 않음 — 데이터 장착은 유지
            return null;
        }
        return armor;
    }

    // 모델이 바뀌면 옷을 새 몸에 다시 표시 — 옛 옷 오브젝트 삭제 후 입은 옷마다 다시 생성 (PlayerModel/ChangeModel)
    public void RebuildArmorObjects()
    {
        foreach (EquipItem_Armor armor in ArmorObjects.Values)
            if (armor != null) Destroy(armor.gameObject);
        ArmorObjects.Clear();
        OriginalBodyMesh = null; // 새 몸의 원래 메쉬로 다시 기록

        foreach (EEquipSlotType slot in new[] { EEquipSlotType.Hat, EEquipSlotType.Outer, EEquipSlotType.Top, EEquipSlotType.Bottom, EEquipSlotType.Shoes, EEquipSlotType.Wrist })
            if (GetEquip(slot) is Item_Armor item) SpawnArmorObject(slot, item);
        RefreshBodyHide();
    }

    // 옷 밑의 몸 숨기기 — 몸에 표시된 옷들이 덮는 삼각형을 뺀 몸 메쉬로 교체 (BodyHide)
    private void RefreshBodyHide()
    {
        if (MeshComp == null || MeshComp.BodyMesh == null) return;

        if (OriginalBodyMesh == null) OriginalBodyMesh = MeshComp.BodyMesh.sharedMesh;
        MeshComp.BodyMesh.sharedMesh = MeshComp.CanHideBody ? BodyHide.GetMesh(OriginalBodyMesh, ArmorObjects.Values) : OriginalBodyMesh; // 숨기기 데이터가 이 몸 기준이 아니면 원래 몸

        // 겉옷이 덮는 곳의 상의 숨기기 — 겉옷이 없으면 원래 상의
        if (ArmorObjects.TryGetValue(EEquipSlotType.Top, out EquipItem_Armor top) && top != null)
        {
            ArmorObjects.TryGetValue(EEquipSlotType.Outer, out EquipItem_Armor outer);
            top.SetCoveredBy(outer);
        }
    }

    // 가방 장착/해제 — item이 null이면 해제 / 장착하면 가방 오브젝트를 BagSocket에 표시
    public void SetBag(Item_Container item)
    {
        BagItem = item;
        OnContentsChanged(); // 가방 칸이 바뀌면 무게 갱신 (이전 가방 구독은 해제) · 데이터 변경 직후 호출 — 아래 오브젝트 생성은 중간에 return될 수 있음
        OnEquipChanged?.Invoke();
        if (BagObject != null)
            Destroy(BagObject.gameObject); // 기존 가방 오브젝트 제거
        BagObject = null;

        if (item == null) return;
        if (MeshComp == null || MeshComp.BagSocket == null) return; // 가방 소켓 없음 — 데이터 장착만

        // 아이템 프리팹을 BagSocket에 소환
        GameObject bagObject = Instantiate(item.Prefab, MeshComp.BagSocket);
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
        BagObject.AttachToHolster(MeshComp.BagSocket); // 홀스터 포인트 기준으로 위치 보정
    }

    #endregion
}
