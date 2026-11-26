using UnityEngine;

public enum EWeaponMeleeType
{
    Fist = 0, // 주먹
    TwoHand_Blunt = 1, // 두손 둔기
    Knife = 3, // 나이프
    Blunt_Weapon = 4, // 둔기
}

[System.Serializable]
public class Item_Weapon_Melee : Item_Weapon
{
    [field: SerializeField] public EWeaponMeleeType WeaponMeleeType { get; private set; } // 무기 종류

    public Item_Weapon_Melee(ERarity rarity, string id, string name, string description,
                             float weight, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                             EWeaponType weaponType, EWeaponMeleeType weaponMeleeType, EWeaponHandType handType, float damage, float attackSpeed)
        : base(EItemType.WeaponMelee, rarity, id, name, description, weight, tileSizeX, tileSizeY, icon, prefab,
               weaponType, handType, damage, attackSpeed)
    {
        WeaponMeleeType = weaponMeleeType;
    }
}
