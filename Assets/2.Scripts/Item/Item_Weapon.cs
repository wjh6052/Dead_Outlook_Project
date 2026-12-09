using UnityEngine;

public enum EWeaponType
{
    Melee,  // 근접무기
}

public enum EWeaponHandType
{
    OneHand, // 한손무기
    TwoHand, // 양손무기
}

[System.Serializable]
public class Item_Weapon : Item
{
    [field: SerializeField] public EWeaponType     WeaponType  { get; private set; } // 무기 종류 (근접/원거리)
    [field: SerializeField] public EWeaponHandType HandType    { get; private set; } // 한손 · 양손
    [field: SerializeField] public float           Damage      { get; private set; } // 공격 데미지
    [field: SerializeField] public float           AttackSpeed { get; private set; } // 공격 쿨타임 (초)
    [field: SerializeField] public float           MaxDurability { get; private set; } // 최대 내구도 (0 = 닳지 않음)
    [field: SerializeField] public float           Durability    { get; private set; } // 현재 내구도
    [field: SerializeField] public float           RepairAmount  { get; private set; } // 수리 재료 1개로 회복하는 내구도 (0 = 수리 불가)

    public bool IsBroken => MaxDurability > 0f && Durability <= 0f; // 다 닳음 — 공격은 되지만 데미지가 줄어듦
    public float CurrentDamage => IsBroken ? Damage * BrokenDamageRate : Damage; // 실제 데미지 — 다 닳으면 10%

    private const float BrokenDamageRate = 0.1f; // 다 닳은 무기 데미지 비율
    public const int    WearMin = 1;             // 공격 성공 한 번에 닳는 최소량
    public const int    WearMax = 10;            // 공격 성공 한 번에 닳는 최대량

    public Item_Weapon(EItemType itemType, ERarity rarity, string id, string name, string description,
                       float weight, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                       EWeaponType weaponType, EWeaponHandType handType, float damage, float attackSpeed,
                       float maxDurability = 0f, float repairAmount = 0f)
        : base(itemType, rarity, id, name, description, weight, 1, tileSizeX, tileSizeY, icon, prefab)
    {
        WeaponType  = weaponType;
        HandType    = handType;
        Damage      = damage;
        AttackSpeed = attackSpeed;
        MaxDurability = maxDurability;
        Durability    = maxDurability;
        RepairAmount  = repairAmount;
    }

    // 내구도 감소 — 닳는 무기만, 0 아래로는 안 내려감
    public void Wear(float amount)
    {
        if (MaxDurability <= 0f) return;
        Durability = Mathf.Max(0f, Durability - amount);
    }

    // 공격 성공 — WearMin ~ WearMax 무작위로 닳음 (일반 공격 · 암살)
    public void WearOnHit() => Wear(Random.Range(WearMin, WearMax + 1));

    // 내구도 회복 — 최대까지 (수리)
    public void Repair(float amount)
    {
        if (MaxDurability <= 0f) return;
        Durability = Mathf.Min(MaxDurability, Durability + amount);
    }

    // 저장할 내구도 — 닳는 무기만 한 칸 (아니면 비어 있음)
    public System.Collections.Generic.List<float> GetSaveDurability() => MaxDurability > 0f ? new System.Collections.Generic.List<float> { Durability } : new System.Collections.Generic.List<float>();

    // 저장된 내구도 불러오기 — 없으면 새 무기 그대로
    public void LoadDurability(System.Collections.Generic.List<float> saved)
    {
        if (MaxDurability <= 0f || saved == null || saved.Count == 0) return;
        Durability = Mathf.Clamp(saved[0], 0f, MaxDurability);
    }
}
