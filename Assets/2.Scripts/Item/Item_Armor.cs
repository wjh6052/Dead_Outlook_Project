using UnityEngine;

// 옷 종류
public enum EArmorType
{
    Hat,    // 모자
    Outer,  // 겉옷
    Top,    // 상의
    Bottom, // 하의
    Shoes,  // 신발
    Wrist,  // 손목 (시계)
}

// 발 종류 — 발소리 구분 (신발이 없으면 맨발)
public enum EFootwearType
{
    Barefoot,   // 맨발
    Sneakers,   // 운동화
    DressShoes, // 구두
    Boots,      // 부츠
    Slippers,   // 슬리퍼
}

[System.Serializable]
public class Item_Armor : Item
{
    [field: SerializeField] public EArmorType ArmorType { get; private set; } // 옷 종류
    [field: SerializeField] public EFootwearType FootwearType { get; private set; } // 발 종류 (신발만, 나머지는 Barefoot)
    [field: SerializeField] public GameObject WornPrefab { get; private set; } // 착용용 프리팹 (PF_{이름}_Worn)
    public void SetWornPrefab(GameObject wornPrefab) { WornPrefab = wornPrefab; }
    [field: SerializeField] public InventoryData PocketInventory { get; private set; } // 주머니 칸 (하의 · 겉옷, 0×0 = 주머니 없음)
    public override InventoryData InnerInventory => PocketInventory.GridWidth > 0 && PocketInventory.GridHeight > 0 ? PocketInventory : null; // 주머니가 있을 때만
    [field: SerializeField] public float Defense       { get; private set; } // 받는 데미지 감소 % (입은 옷끼리 더함)
    [field: SerializeField] public float MaxDurability { get; private set; } // 최대 내구도 (0 = 닳지 않음)
    [field: SerializeField] public float Durability    { get; private set; } // 현재 내구도
    [field: SerializeField] public float RepairAmount  { get; private set; } // 천 1개로 회복하는 내구도 (0 = 천으로 수리 불가)
    [field: SerializeField] public int   TearCloth     { get; private set; } // 찢으면 나오는 천 개수 (새 옷 기준, 0 = 찢을 수 없음)
    public bool  IsBroken       => MaxDurability > 0f && Durability <= 0f; // 다 닳음 — 입을 수는 있지만 방어 없음
    public float CurrentDefense => IsBroken ? 0f : Defense;                  // 지금 막아 주는 % (망가지면 0)

    public Item_Armor(ERarity rarity, string id, string name, string description,
                      float weight, int maxStack, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                      EArmorType armorType, EFootwearType footwearType, float defense, float maxDurability, float repairAmount, int tearCloth, int gridWidth, int gridHeight)
        : base(EItemType.Armor, rarity, id, name, description, weight, maxStack, tileSizeX, tileSizeY, icon, prefab)
    {
        ArmorType       = armorType;
        FootwearType    = footwearType;
        Defense         = defense;
        MaxDurability   = maxDurability;
        Durability      = maxDurability;
        RepairAmount    = repairAmount;
        TearCloth       = tearCloth;
        PocketInventory = new InventoryData
        {
            GridWidth  = gridWidth,
            GridHeight = gridHeight
        };
    }

    // PocketInventory를 독립적으로 복사
    public override Item Copy()
    {
        Item_Armor copy = (Item_Armor)base.Copy(); // 이벤트 비우기 포함
        copy.PocketInventory = new InventoryData
        {
            GridWidth  = PocketInventory.GridWidth,
            GridHeight = PocketInventory.GridHeight
        };
        return copy;
    }

    // 내구도 감소 — 닳는 옷만, 0 아래로는 안 내려감 (맞을 때 InventoryComponent_Player/WearArmors)
    public void Wear(float amount)
    {
        if (MaxDurability <= 0f) return;
        Durability = Mathf.Max(0f, Durability - amount);
    }

    // 내구도 회복 — 최대까지 (수리, InventoryComponent_Player/Repair)
    public void Repair(float amount)
    {
        if (MaxDurability <= 0f) return;
        Durability = Mathf.Min(MaxDurability, Durability + amount);
    }

    // 찢으면 나오는 천 개수 — 새 옷 기준 × 남은 내구도 비율 (찢을 수 있는 옷이면 최소 1)
    public int GetTearClothCount()
    {
        if (TearCloth <= 0) return 0;
        float ratio = MaxDurability > 0f ? Durability / MaxDurability : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(TearCloth * ratio));
    }

    // 저장할 내구도 — 닳는 옷만 한 칸 (아니면 비어 있음)
    public System.Collections.Generic.List<float> GetSaveDurability() => MaxDurability > 0f ? new System.Collections.Generic.List<float> { Durability } : new System.Collections.Generic.List<float>();

    // 저장된 내구도 적용 — 비어 있으면 (예전 세이브) 최대 그대로
    public void LoadDurability(System.Collections.Generic.List<float> saved)
    {
        if (MaxDurability <= 0f || saved == null || saved.Count == 0) return;
        Durability = Mathf.Clamp(saved[0], 0f, MaxDurability);
    }
}
