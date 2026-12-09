using System;
using UnityEngine;

public enum EItemType // 아이템 타입 열거형
{
    General,      // 기타
    WeaponMelee,  // 근접무기
    Armor,        // 방어구
    Tool,         // 도구
    Food,         // 음식
    Medical,      // 의료
    Container,    // 컨테이너 (가방, 벨트, 상자 등)
    Throwable     // 던지는 아이템 (유리병 등, 오른쪽 허리 칸)
}

public enum ERarity // 희귀도 열거형
{
    Normal,     // 노멀
    Rare,       // 레어
    Epic,       // 에픽
    Unique,     // 유니크
    Legendary   // 레전더리
}

// 모든 아이템의 공통 데이터 — Weapon, Armor 등이 상속받는 베이스 클래스
[System.Serializable]
public class Item
{
    [field: SerializeField] public EItemType  ItemType    { get; private set; } // 아이템 타입
    [field: SerializeField] public ERarity    Rarity      { get; private set; } // 희귀도
    [field: SerializeField] public string     ID          { get; private set; } // 아이템 고유 코드
    [field: SerializeField] public string     Name        { get; private set; } // 아이템 이름
    [field: SerializeField] public string     Description { get; private set; } // 아이템 설명
    [field: SerializeField] public float      Weight      { get; private set; } // 무게 (kg)
    [field: SerializeField] public int        MaxStack    { get; private set; } // 최대 스택 수량
    [field: SerializeField] public int        TileSizeX   { get; private set; } // 인벤토리 격자 가로 크기
    [field: SerializeField] public int        TileSizeY   { get; private set; } // 인벤토리 격자 세로 크기
    [field: SerializeField] public int        Amount      { get; private set; } // 현재 보유 수량
    [field: SerializeField] public int        SlotX       { get; private set; } // 인벤토리 그리드 X 위치
    [field: SerializeField] public int        SlotY       { get; private set; } // 인벤토리 그리드 Y 위치
    [field: SerializeField] public bool       IsRotated   { get; private set; } // 90도 회전 여부
    [field: SerializeField] public Sprite     Icon        { get; private set; } // UI 아이콘 스프라이트
    [field: SerializeField] public GameObject Prefab      { get; private set; } // 필드 드롭 프리팹
    [field: SerializeField] public bool       IsHidden    { get; private set; } // 탐색 전 — 빗금으로 가려짐 (스폰 아이템만)

    public bool CanOpen   => InnerInventory != null;                                      // 열기 가능 (가방 · 조끼 · 주머니 있는 옷)
    public bool CanUse    => ItemType == EItemType.Food || ItemType == EItemType.Medical; // 사용 가능 (음식 · 의료)
    public bool HasAmount => ItemType != EItemType.WeaponMelee
                          && ItemType != EItemType.Armor       && ItemType != EItemType.Container; // 수량 개념 있음 (수량 표시 · 분할 버튼)
    public bool CanSplit  => HasAmount && Amount > 1;                                     // 지금 분할 가능 (2개 이상)
    public virtual InventoryData InnerInventory => null;                                  // 안쪽 칸 (가방 · 조끼 · 주머니 있는 옷), 없으면 null

    // 생성자
    public Item(EItemType itemType, ERarity rarity, string id, string name, string description,
                float weight, int maxStack, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab)
    {
        ItemType    = itemType;
        Rarity      = rarity;
        ID          = id;
        Name        = name;
        Description = description;
        Weight      = weight;
        MaxStack    = maxStack;
        TileSizeX   = tileSizeX;
        TileSizeY   = tileSizeY;
        Amount      = 1;
        Icon        = icon;
        Prefab      = prefab;
    }

    public Action OnMoved;         // 아이템이 다른 그리드로 이동할 때 호출
    public Action OnAmountChanged; // 수량이 변경될 때 호출
    public Action OnRevealed;      // 탐색으로 드러날 때 호출

    // 동일한 새 인스턴스 반환
    public virtual Item Copy()
    {
        Item copy = (Item)MemberwiseClone();
        copy.OnMoved         = null; // 원본 구독(아이콘 · 가방 창)까지 복사되지 않게 비움
        copy.OnAmountChanged = null;
        copy.OnRevealed      = null;
        return copy;
    }

    // 숨김 설정 — 숨김에서 풀리면 OnRevealed 호출
    public void SetHidden(bool hidden)
    {
        bool revealed = IsHidden && !hidden;
        IsHidden = hidden;
        if (revealed) OnRevealed?.Invoke();
    }

    // 인벤토리 그리드 위치 설정
    public void SetSlot(int x, int y)
    {
        SlotX = x;
        SlotY = y;
    }

    // 회전 상태 토글
    public void ToggleRotation()
    {
        IsRotated = !IsRotated;
    }

    // 수량 직접 설정
    public virtual void SetAmount(int amount)
    {
        Amount = Mathf.Clamp(amount, 0, MaxStack);
    }

    // 수량 추가 — MaxStack 초과 불가
    public virtual void AddAmount(int amount)
    {
        Amount = Mathf.Min(Amount + amount, MaxStack);
    }

    // 수량 감소 — 0 미만 불가
    public virtual void DecreaseAmount(int amount)
    {
        Amount = Mathf.Max(Amount - amount, 0);
        OnAmountChanged?.Invoke();
    }

    // 다른 묶음으로 count개 옮기기 — 합치기 · 나누기에 사용 (음식은 개당 신선도도 같이)
    public virtual void MoveAmountTo(Item target, int count)
    {
        target.AddAmount(count);
        DecreaseAmount(count);
    }

    // 완전히 합칠 수 있는지 확인 (green)
    public bool CanStackWith(Item other)
    {
        return other != null && ID == other.ID && Amount + other.Amount <= MaxStack;
    }

    // 부분적으로 합칠 수 있는지 확인 (yellow)
    public bool CanPartialStack(Item other)
    {
        return other != null && ID == other.ID && other.Amount < other.MaxStack && Amount + other.Amount > other.MaxStack;
    }

    // 가방 자체 무게 + 내부 아이템 총 무게 반환 (안쪽 칸이 없으면 무게 × 수량)
    public virtual float GetTotalWeight()
    {
        if (InnerInventory == null) return Weight * Amount;

        float total = Weight;
        foreach (Item item in InnerInventory.Items)
            total += item.GetTotalWeight(); // 안에 든 컨테이너는 그 안의 아이템까지 계산
        return total;
    }

    // 이 가방 안(몇 겹이든)에 그 칸이 있는지 — 가방을 자기 안에 넣지 못하게
    public bool Contains(InventoryData data)
    {
        if (InnerInventory == null) return false;
        if (InnerInventory == data) return true;
        foreach (Item item in InnerInventory.Items)
            if (item.Contains(data)) return true;
        return false;
    }
}
