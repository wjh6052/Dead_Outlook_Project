using UnityEngine;

public enum EWeaponMeleeType
{
    Fist = 0, // 주먹
    TwoHand_Blunt = 1, // 두손 둔기
    Knife = 3, // 나이프
    Blunt_Weapon = 4, // 둔기
}

// 타격음 종류 — 살 타격 소리 구분 (무기 종류와 별개, 빈 칸은 한손 쇠)
public enum EWeaponHitSoundType
{
    Metal_Tool,  // 한손 쇠 (망치 · 렌치)
    Metal_Rod,   // 가는 쇠 (골프채 · 경찰봉)
    Metal_Heavy, // 무거운 쇠 (쇠지렛대)
    Wood,        // 나무 (방망이)
    Plastic,     // 플라스틱 (손전등 · 경광봉)
    Stab,        // 찌름 (식칼 · 드라이버 · 커터칼)
    Saw,         // 톱날 (손톱)
    Axe,         // 도끼날 (소방 도끼)
}

[System.Serializable]
public class Item_Weapon_Melee : Item_Weapon
{
    [field: SerializeField] public EWeaponMeleeType WeaponMeleeType { get; private set; } // 무기 종류
    [field: SerializeField] public EWeaponHitSoundType HitSoundType { get; private set; } // 타격음 종류 (살 타격 소리)
    public EImpactType BloodImpactType => HitSoundType == EWeaponHitSoundType.Stab || HitSoundType == EWeaponHitSoundType.Saw || HitSoundType == EWeaponHitSoundType.Axe
                                          ? EImpactType.Blood_Slash : EImpactType.Blood_Blunt; // 피 임팩트 종류 — 날붙이는 베기, 나머지는 둔기

    public Item_Weapon_Melee(ERarity rarity, string id, string name, string description,
                             float weight, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                             EWeaponType weaponType, EWeaponMeleeType weaponMeleeType, EWeaponHitSoundType hitSoundType, EWeaponHandType handType, float damage, float attackSpeed,
                             float maxDurability = 0f, float repairAmount = 0f)
        : base(EItemType.WeaponMelee, rarity, id, name, description, weight, tileSizeX, tileSizeY, icon, prefab,
               weaponType, handType, damage, attackSpeed, maxDurability, repairAmount)
    {
        WeaponMeleeType = weaponMeleeType;
        HitSoundType    = hitSoundType;
    }
}
