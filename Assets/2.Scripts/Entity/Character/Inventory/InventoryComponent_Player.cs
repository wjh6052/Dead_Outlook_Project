using UnityEngine;

// 플레이어 인벤토리 — 공통(InventoryComponent)에 조끼 · 무기 3칸 · 무게 · 지급 · 저장 불러오기를 더함
public class InventoryComponent_Player : InventoryComponent
{
    #region 변수 — 데이터

    [Tooltip("현재 장착된 조끼 아이템")]
    [SerializeReference] public Item_Container VestItem;    // 현재 장착된 조끼 아이템 (SerializeReference — 비면 null 유지)
    [Tooltip("오른쪽 허리에 장착된 한손 무기 아이템")]
    [SerializeReference] public Item           Hip_R_Item; // 현재 오른쪽 허리 무기
    [Tooltip("왼쪽 허리에 장착된 한손 무기 아이템")]
    [SerializeReference] public Item           Hip_L_Item; // 현재 왼쪽 허리 무기
    [Tooltip("등에 장착된 양손 무기 아이템")]
    [SerializeReference] public Item           Back_Item;  // 현재 등 무기
    [Tooltip("던지는 아이템 칸에 장착된 아이템")]
    [SerializeReference] public Item           Throwable_Item; // 현재 던지는 아이템

    #endregion


    #region 변수 — 몸에 표시된 오브젝트

    [Tooltip("오른쪽 허리 칸에 생성된 무기 오브젝트")]
    public EquipItem_Weapon Weapon_Hip_R; // 현재 오른쪽 허리 칸의 무기 오브젝트
    [Tooltip("왼쪽 허리 칸에 생성된 무기 오브젝트")]
    public EquipItem_Weapon Weapon_Hip_L; // 현재 왼쪽 허리 칸의 무기 오브젝트
    [Tooltip("등 칸에 생성된 무기 오브젝트")]
    public EquipItem_Weapon Weapon_Back;  // 현재 등 칸의 무기 오브젝트
    [Tooltip("던지는 아이템 칸에 생성된 오브젝트")]
    public EquipItem_Weapon Weapon_Throwable; // 현재 던지는 아이템 칸의 오브젝트

    [Tooltip("VestSocket에 생성된 조끼 오브젝트")]
    public EquipItem_Container_Vest VestObject; // 현재 VestSocket에 장착된 조끼 오브젝트

    #endregion


    #region 변수 — 내부

    private IInventory InventoryOwner; // 같은 오브젝트의 IInventory 구현체
    private Character_Player Owner;    // 인벤토리 소유 플레이어 — Character_Player.Awake에서 Init으로 전달
    private System.Collections.Generic.List<InventoryData> WeightWatched = new System.Collections.Generic.List<InventoryData>(); // 무게 갱신용으로 구독 중인 칸 (주머니 · 조끼 · 가방 · 그 안의 가방)
    private const string PhoneID = "General_Phone"; // 시간을 볼 수 있는 휴대폰 아이템 ID
    private const string ClothID     = "General_Cloth";     // 천 — 수리 재료 · 찢으면 나옴
    private const string SewingKitID = "General_SewingKit"; // 바느질 도구 — 있어야 수리 가능 (닳지 않음)
    private const string ScissorsID  = "General_Scissors";  // 가위 — 있으면 옷 찢기가 빨라짐
    private const string DuctTapeID  = "General_DuctTape";  // 덕트 테이프 — 무기 수리 재료

    #endregion



    #region Unity

    protected override void Awake()
    {
        base.Awake();
        InventoryOwner = GetComponent<IInventory>();
    }


    private System.Collections.IEnumerator Start()
    {
        // 소켓에 오브젝트 제거 — MeshComp는 Character_Player.Awake에서 세팅되므로 Start에서 접근
        foreach (Transform child in InventoryOwner.MeshComp.HandSocket_R) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.BackSocket) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.HipSocket_R) Destroy(child.gameObject);
        foreach (Transform child in InventoryOwner.MeshComp.HipSocket_L) Destroy(child.gameObject);
        if (InventoryOwner.MeshComp.ThrowableSocket != null) foreach (Transform child in InventoryOwner.MeshComp.ThrowableSocket) Destroy(child.gameObject);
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



    #region 내용 변경 알림

    // 가방 · 옷이 바뀜 — 무게 구독 다시 걸고 무게 갱신
    protected override void OnContentsChanged()
    {
        RefreshWeightWatch();
        OnItemChanged();
    }

    #endregion



    #region 무게

    // 무게 구독 다시 걸기 — 주머니 · 조끼 · 가방과 그 안에 든 가방 칸까지 모두 (구성이 바뀔 때마다)
    private void RefreshWeightWatch()
    {
        foreach (InventoryData data in WeightWatched) data.OnChanged -= OnInventoryChanged;
        WeightWatched.Clear();

        foreach (InventoryData data in GetCarryInventories()) Watch(data); // 옷 주머니 · 조끼 · 가방
    }

    // 칸 하나 구독 — 안에 든 가방 칸도 이어서
    private void Watch(InventoryData data)
    {
        data.OnChanged += OnInventoryChanged;
        WeightWatched.Add(data);

        foreach (Item item in data.Items)
            if (item.InnerInventory != null) Watch(item.InnerInventory); // 가방 · 주머니 있는 옷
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

        // 조끼 · 가방 — 자체 무게 + 안의 아이템
        if (VestItem != null) weight += VestItem.GetTotalWeight();
        if (BagItem  != null) weight += BagItem.GetTotalWeight();

        // 무기
        if (Hip_R_Item != null) weight += Hip_R_Item.Weight;
        if (Hip_L_Item != null) weight += Hip_L_Item.Weight;
        if (Back_Item  != null) weight += Back_Item.Weight;
        if (Throwable_Item != null) weight += Throwable_Item.GetTotalWeight(); // 묶음 수량까지

        // 옷
        if (Hat_Item    != null) weight += Hat_Item.Weight;
        if (Outer_Item  != null) weight += Outer_Item.GetTotalWeight();  // 주머니 안 아이템까지
        if (Top_Item    != null) weight += Top_Item.Weight;
        if (Bottom_Item != null) weight += Bottom_Item.GetTotalWeight(); // 주머니 안 아이템까지
        if (Shoes_Item  != null) weight += Shoes_Item.Weight;
        if (Wrist_Item  != null) weight += Wrist_Item.Weight;

        Owner.CarryWeight = weight;
        //Debug.Log($"[InventoryComponent] 아이템 변경 — 소지 무게: {weight}kg");
    }

    #endregion



    #region 아이템 — 넣기 · 사용

    // 소지 칸으로 쓰는 장착 아이템 — 하의 → 겉옷 → 조끼 → 가방 (넣기 · 무게 · 제작 재료가 같은 순서, InventoryComponent/GetCarryInventories)
    protected override Item[] GetCarryItems() => new Item[] { Bottom_Item, Outer_Item, VestItem, BagItem };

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

    // 시작 아이템 지급 — 시트의 시작 복장을 칸마다 장착 (빈칸 · 장착 불가는 건너뜀) 후 휴대폰 1개 (새 게임, Mgr_Game/C_LoadPlayerData)
    public void GiveStartItems(ECharacterType type)
    {
        // 시작 복장 — 캐릭터 줄은 PlayerModel의 Sheet Name으로 찾음
        FCharacterStartItem row = FindStartEquips(Owner.Model.GetSheetName(type));

        if (row != null)
        {
            foreach (FStartEquip equip in row.Equips)
            {
                Item item = Mgr_Item.Inst.GetItem(equip.ID);
                if (item == null)                  { Debug.LogWarning($"[InventoryComponent] 시작 복장 — 없는 아이템 ID: {equip.ID}"); continue; }
                if (!CanEquip(equip.Slot, item))   { Debug.LogWarning($"[InventoryComponent] 시작 복장 — {equip.Slot} 칸에 장착 불가: {equip.ID}"); continue; }
                SetEquip(equip.Slot, item);
            }
            OnItemChanged(); // 무게 · 주머니 구독 갱신
        }

        // 휴대폰 — 모든 캐릭터 1개 (주머니가 없으면 GiveItem이 앞에 스폰)
        GiveItem(PhoneID, 1);
    }

    // 시작 복장 시트에서 그 캐릭터 줄 찾기 — 파일이 없거나 캐릭터가 없으면 경고 후 null (캐릭터 선택 미리보기도 사용)
    public static FCharacterStartItem FindStartEquips(string sheetName)
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "GameData", "PlayerStatData", "PlayerStartItemData.json"); // {게임 폴더}/GameData/PlayerStatData/PlayerStartItemData.json
        PlayerStartItemDataList data = null;
        if (!System.IO.File.Exists(path)) Debug.LogWarning($"[InventoryComponent] PlayerStartItemData.json 없음 — Tools/Dead Outlook/데이터/구글시트 업데이트 실행 필요: {path}");
        else
        {
            try   { data = JsonUtility.FromJson<PlayerStartItemDataList>(System.IO.File.ReadAllText(path)); }
            catch (System.Exception e) { Debug.LogWarning($"[InventoryComponent] PlayerStartItemData.json 읽기 실패: {path}\n{e.Message}"); }
        }

        FCharacterStartItem row = data?.Characters.Find(character => character.Character == sheetName);
        if (data != null && row == null) Debug.LogWarning($"[InventoryComponent] 시작 복장 시트에 캐릭터 없음 — {sheetName}");
        return row;
    }

    // 휴대폰을 갖고 있는지 — 주머니 · 조끼 · 가방 (고장 난 휴대폰 제외)
    public bool HasPhone()
    {
        foreach (InventoryData data in GetCarryInventories())
            if (data.CountItem(PhoneID) > 0) return true;
        return false;
    }

    // 입은 옷의 받는 데미지 감소 % 합 — 망가진 옷은 0 (Character_Player/TakeDamage에서 상한 적용)
    public float GetArmorDefense()
    {
        float sum = 0f;
        foreach (Item_Armor armor in GetWornArmors()) sum += armor.CurrentDefense;
        return sum;
    }

    // 맞았을 때 입은 옷마다 내구도 감소 (Character_Player/TakeDamage)
    public void WearArmors(float amount)
    {
        foreach (Item_Armor armor in GetWornArmors()) armor.Wear(amount);
    }

    // 수리할 수 있는지 — 천으로 고치는 옷 · 닳음 · 소지품에 바느질 도구와 천 (안 되면 이유), 무기는 덕트 테이프만
    public bool CanRepair(Item item, out string error)
    {
        error = "";
        if (item is Item_Weapon weapon)
        {
            if (weapon.MaxDurability <= 0f || weapon.RepairAmount <= 0f) { error = "수리할 수 없는 무기입니다"; return false; }
            if (weapon.Durability >= weapon.MaxDurability)               { error = "닳지 않은 무기입니다"; return false; }
            if (CountCarryItem(DuctTapeID) <= 0)                         { error = "덕트 테이프가 없습니다"; return false; }
            return true;
        }
        if (!(item is Item_Armor armor) || armor.MaxDurability <= 0f || armor.RepairAmount <= 0f) { error = "천으로 수리할 수 없는 옷입니다"; return false; }
        if (armor.Durability >= armor.MaxDurability) { error = "닳지 않은 옷입니다"; return false; }
        if (CountCarryItem(SewingKitID) <= 0)        { error = "바느질 도구가 없습니다"; return false; }
        if (CountCarryItem(ClothID) <= 0)            { error = "천이 없습니다"; return false; }
        return true;
    }

    // 수리 — 소지품의 천 1개를 쓰고 그 옷의 수리량만큼 회복 (안 되면 false와 이유), 무기는 덕트 테이프 1개
    public bool Repair(Item item, out string error)
    {
        if (!CanRepair(item, out error)) return false;

        string materialID = item is Item_Weapon ? DuctTapeID : ClothID; // 수리 재료
        foreach (InventoryData data in GetCarryInventories())
            if (data.RemoveItem(materialID, 1) > 0) break;
        if (item is Item_Weapon weapon) weapon.Repair(weapon.RepairAmount);
        else ((Item_Armor)item).Repair(((Item_Armor)item).RepairAmount);
        OnItemChanged(); // 무게 · 칸 다시 그리기
        return true;
    }

    // 찢을 수 있는지 — 찢을 수 있는 옷 · 입지 않은 칸에 있음 · 주머니가 비어 있음 (안 되면 이유)
    public bool CanTear(Item item, InventoryData from, out string error)
    {
        error = "";
        if (!(item is Item_Armor armor) || armor.TearCloth <= 0) { error = "찢을 수 없는 옷입니다"; return false; }
        if (from == null)                                       { error = "입고 있는 옷은 벗은 뒤에 찢을 수 있습니다"; return false; }
        if (item.InnerInventory != null && item.InnerInventory.Items.Count > 0) { error = "주머니를 비운 뒤에 찢을 수 있습니다"; return false; }
        return true;
    }

    // 가위를 갖고 있는지 — 옷 찢기 빠르게
    public bool HasScissors() => CountCarryItem(ScissorsID) > 0;

    // 찢기 완료 — 옷을 칸에서 빼고 천 지급 (칸이 없으면 앞에 스폰, Character_Player/C_Tear)
    public void FinishTear(Item_Armor armor, InventoryData from)
    {
        int cloth = armor.GetTearClothCount();
        if (!from.RemoveItem(armor)) return; // 그 사이 옮겨졌거나 사라짐 — 천 안 줌
        OnItemChanged();
        GiveItem(ClothID, cloth);
    }

    // 소지품(주머니 · 조끼 · 가방)의 그 아이템 개수
    private int CountCarryItem(string id)
    {
        int count = 0;
        foreach (InventoryData data in GetCarryInventories()) count += data.CountItem(id);
        return count;
    }

    // 입은 옷 — 모자 · 겉옷 · 상의 · 하의 · 신발 · 손목 (빈 칸 제외)
    private System.Collections.Generic.List<Item_Armor> GetWornArmors()
    {
        System.Collections.Generic.List<Item_Armor> list = new System.Collections.Generic.List<Item_Armor>();
        foreach (Item_Armor armor in new[] { Hat_Item, Outer_Item, Top_Item, Bottom_Item, Shoes_Item, Wrist_Item })
            if (armor != null) list.Add(armor);
        return list;
    }

    // 시간을 볼 수 있는지 — 손목시계를 찼거나 휴대폰이 있음 (시계 보기 · 일차 연출)
    public bool HasTimeDevice() => Wrist_Item != null || HasPhone();

    #endregion



    #region 장착 — 판단 · 이동

    // 그 칸에 장착된 아이템 (없으면 null) — 조끼 · 무기, 나머지는 부모
    public override Item GetEquip(EEquipSlotType slot)
    {
        switch (slot)
        {
            case EEquipSlotType.Vest:    return VestItem;
            case EEquipSlotType.Hip_R:   return Hip_R_Item;
            case EEquipSlotType.Hip_L:   return Hip_L_Item;
            case EEquipSlotType.Back:    return Back_Item;
            case EEquipSlotType.Throwable: return Throwable_Item;
            default:                     return base.GetEquip(slot);
        }
    }

    // 그 칸의 무기 오브젝트 (없으면 null)
    public EquipItem_Weapon GetWeapon(EEquipSlotType slot)
    {
        switch (slot)
        {
            case EEquipSlotType.Hip_R: return Weapon_Hip_R;
            case EEquipSlotType.Hip_L: return Weapon_Hip_L;
            case EEquipSlotType.Back:  return Weapon_Back;
            case EEquipSlotType.Throwable: return Weapon_Throwable;
            default:                   return null;
        }
    }

    // 무기 오브젝트가 장착된 칸
    public EEquipSlotType GetWeaponSlot(EquipItem_Weapon weapon)
    {
        if (weapon == Weapon_Hip_L) return EEquipSlotType.Hip_L;
        if (weapon == Weapon_Throwable) return EEquipSlotType.Throwable;
        return weapon == Weapon_Back ? EEquipSlotType.Back : EEquipSlotType.Hip_R;
    }

    // 양손 무기인지
    private bool IsTwoHand(Item item) => item is Item_Weapon weapon && weapon.HandType == EWeaponHandType.TwoHand;

    // 무기를 넣어둘 소켓 — 칸에 맞는 허리 · 등
    public Transform GetHolsterSocket(EEquipSlotType slot)
    {
        MeshComponent mesh = InventoryOwner.MeshComp;
        if (slot == EEquipSlotType.Back) return mesh.BackSocket;
        if (slot == EEquipSlotType.Throwable) return mesh.ThrowableSocket != null ? mesh.ThrowableSocket : mesh.HipSocket_R; // 소켓이 아직 없는 모델은 오른쪽 허리
        return slot == EEquipSlotType.Hip_R ? mesh.HipSocket_R : mesh.HipSocket_L;
    }

    // 무기를 등 · 허리에 부착 — 위치에 맞는 홀스터 포인트 기준
    public void AttachWeaponToHolster(EquipItem_Weapon weapon, EEquipSlotType slot)
    {
        Transform socket = GetHolsterSocket(slot);
        if (slot == EEquipSlotType.Back) weapon.AttachToHolster(socket);
        else                             weapon.AttachToHip(socket, slot == EEquipSlotType.Hip_R || slot == EEquipSlotType.Throwable); // 던지는 아이템도 오른쪽 홀스터 포인트
    }

    // 예전 세이브의 칸 보정 — 허리 칸에 저장된 양손 무기는 등으로, 던지는 아이템은 던지는 아이템 칸으로
    protected override EEquipSlotType GetLoadSlot(EEquipSlotType slot, Item item)
    {
        if (item is Item_Throwable) return EEquipSlotType.Throwable;
        bool isHip = slot == EEquipSlotType.Hip_R || slot == EEquipSlotType.Hip_L;
        return isHip && IsTwoHand(item) ? EEquipSlotType.Back : slot;
    }

    // 그 칸에 장착할 수 있는지 — 칸이 비었고 종류가 맞아야 함 (조끼 · 무기, 나머지는 부모)
    public override bool CanEquip(EEquipSlotType slot, Item item)
    {
        if (item == null) return false;

        bool isWeapon = item.ItemType == EItemType.WeaponMelee;
        switch (slot)
        {
            case EEquipSlotType.Hip_R: // 오른쪽 허리 — 한손 무기만
                return GetEquip(slot) == null && isWeapon && !IsTwoHand(item);
            case EEquipSlotType.Throwable: // 던지는 아이템 칸 — 던지는 아이템만 (오른손 전용)
                return GetEquip(slot) == null && item is Item_Throwable;
            case EEquipSlotType.Hip_L: // 왼쪽 허리 — 한손 무기만
                return GetEquip(slot) == null && isWeapon && !IsTwoHand(item);
            case EEquipSlotType.Back: // 등 — 양손 무기만
                return GetEquip(slot) == null && isWeapon && IsTwoHand(item);
            case EEquipSlotType.Vest:
                return GetEquip(slot) == null && item is Item_Container vest && vest.ContainerType == EContainerType.Vest;
            default:
                return base.CanEquip(slot, item);
        }
    }

    // 두 칸을 서로 바꿀 수 있는지 — 같은 플레이어의 오른쪽 ↔ 왼쪽 허리, 두 칸 모두 차 있을 때만
    public override bool CanSwapEquip(EEquipSlotType fromSlot, EEquipSlotType toSlot, InventoryComponent from)
    {
        if (from != null && from != this) return false;

        bool isHipPair = (fromSlot == EEquipSlotType.Hip_R && toSlot == EEquipSlotType.Hip_L)
                      || (fromSlot == EEquipSlotType.Hip_L && toSlot == EEquipSlotType.Hip_R);
        return isHipPair && GetEquip(fromSlot) != null && GetEquip(toSlot) != null;
    }

    #endregion



    #region 장착 — 실행 (몸에 표시)

    // 그 칸에 장착 / 해제 (item이 null이면 해제) — 조끼 · 무기, 나머지(가방 · 옷)는 부모
    public override void SetEquip(EEquipSlotType slot, Item item)
    {
        switch (slot)
        {
            case EEquipSlotType.Vest:    SetVest(item as Item_Container); break;
            case EEquipSlotType.Hip_R:
            case EEquipSlotType.Hip_L:
            case EEquipSlotType.Back:
            case EEquipSlotType.Throwable: SetWeapon(slot, item);         break;
            default:                     base.SetEquip(slot, item);       break;
        }
    }

    // 무기 장착/해제 — 허리 · 등 칸 / item이 null이면 해제
    public void SetWeapon(EEquipSlotType slot, Item item)
    {
        SetWeaponItem(slot, item);

        EquipItem_Weapon oldWeapon = GetWeapon(slot);
        if (oldWeapon != null)
        {
            InventoryOwner.OnWeaponRemoved(oldWeapon); // 손에 들고 있었으면 기록 정리
            Destroy(oldWeapon.gameObject); // 기존 무기 오브젝트 제거
            SetWeaponObject(slot, null);
        }

        if (item != null)
        {
            // 아이템 프리팹을 홀스터 소켓에 소환 후 EquipItem_Weapon 컴포넌트 초기화
            EquipItem_Weapon weapon = Instantiate(item.Prefab, GetHolsterSocket(slot)).GetComponent<EquipItem_Weapon>();
            SetWeaponObject(slot, weapon);
            weapon.InitEquip(item, gameObject);
            AttachWeaponToHolster(weapon, slot); // 홀스터 포인트 기준으로 위치 보정
        }

        InventoryOwner.WeaponSlotUpdate();
        OnItemChanged();
        OnEquipChanged?.Invoke();
    }

    // 칸의 무기 아이템 기록
    private void SetWeaponItem(EEquipSlotType slot, Item item)
    {
        if (slot == EEquipSlotType.Hip_R)      Hip_R_Item = item;
        else if (slot == EEquipSlotType.Hip_L) Hip_L_Item = item;
        else if (slot == EEquipSlotType.Back)  Back_Item  = item;
        else if (slot == EEquipSlotType.Throwable) Throwable_Item = item;
    }

    // 칸의 무기 오브젝트 기록
    private void SetWeaponObject(EEquipSlotType slot, EquipItem_Weapon weapon)
    {
        if (slot == EEquipSlotType.Hip_R)      Weapon_Hip_R = weapon;
        else if (slot == EEquipSlotType.Hip_L) Weapon_Hip_L = weapon;
        else if (slot == EEquipSlotType.Back)  Weapon_Back  = weapon;
        else if (slot == EEquipSlotType.Throwable) Weapon_Throwable = weapon;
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

    // 저장된 인벤토리로 채우기 — 장착 (Mgr_Game/C_LoadPlayerData에서 호출 — 게임 시작)
    public void LoadInventory(FPlayerInventorySave save)
    {
        ClearInventory(); // 지금 들고 있는 것 비우기 — 장착 칸까지

        // 장착 — 조끼 · 가방 · 주머니 있는 옷이면 안의 아이템 채운 뒤 장착 (몸에 표시까지)
        LoadEquips(save.Equips);
    }

    // 모든 인벤토리 초기화 — 사망 시 아이템 손실 처리
    public void ClearInventory()
    {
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
        SetWeapon(EEquipSlotType.Hip_R, null);
        SetWeapon(EEquipSlotType.Hip_L, null);
        SetWeapon(EEquipSlotType.Back,  null);
        SetWeapon(EEquipSlotType.Throwable, null);

        // 옷 해제
        SetArmor(EEquipSlotType.Hat,    null);
        SetArmor(EEquipSlotType.Outer,  null);
        SetArmor(EEquipSlotType.Top,    null);
        SetArmor(EEquipSlotType.Bottom, null);
        SetArmor(EEquipSlotType.Shoes,  null);
        SetArmor(EEquipSlotType.Wrist,  null);
    }

    #endregion
}
