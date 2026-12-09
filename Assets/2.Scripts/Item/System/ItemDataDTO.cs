using System;
using System.Collections.Generic;

// JSON 저장용 아이템 데이터 — Sprite/GameObject 대신 키(string)로 저장
// 공통 칸만 가짐 (전용 칸이 없는 General · Tool은 이 클래스 그대로 사용)
[Serializable]
public class ItemDataDTO
{
    public string ItemType;
    public string Rarity;
    public string ID;
    public string Name;
    public string Description;
    public float  Weight;
    public int    MaxStack;
    public int    TileSizeX;
    public int    TileSizeY;
    public string IconKey;
    public string PrefabKey;
}

// Container 전용
[Serializable]
public class ItemDataDTO_Container : ItemDataDTO
{
    public string ContainerType;
    public int    GridWidth;
    public int    GridHeight;
}

// Weapon 전용
[Serializable]
public class ItemDataDTO_Weapon : ItemDataDTO
{
    public string WeaponType;
    public string WeaponMeleeType;
    public string HandType;     // EWeaponHandType 이름 (OneHand · TwoHand)
    public float  Damage;
    public float  AttackSpeed;
    public float  MaxDurability; // 최대 내구도 (0 = 닳지 않음)
    public float  RepairAmount;  // 수리 재료 1개로 회복하는 내구도 (0 = 수리 불가)
    public string HitSoundType;  // EWeaponHitSoundType 이름 (빈 값은 Metal_Tool)
}

// Medical 전용
[Serializable]
public class ItemDataDTO_Medical : ItemDataDTO
{
    public float  HealAmount;
    public float  UseTime;
    public string MedicalType;  // EMedicalType 이름 (Bandage)
}

// Food 전용
[Serializable]
public class ItemDataDTO_Food : ItemDataDTO
{
    public float  HungerAmount;
    public float  ThirstAmount;
    public float  UseTime;
    public string EatType;      // EEatType 이름 (Eat · Drink)
    public float  ExpireHours;  // 유통기한 (시간, 0 = 안 썩음)
    public float  MaxDurability; // 최대 내구도
    public bool   CanEatPartial; // 나눠 먹을 수 있는지
}

// Throwable 전용
[Serializable]
public class ItemDataDTO_Throwable : ItemDataDTO
{
    public float  ThrowForce; // 던지는 힘
    public string NoiseType;  // ENoiseType 이름 (GlassBreak)
    public int    MaxThrowCount; // 이 횟수만큼 던지면 부서짐 (1 = 한 번 던지면 부서짐)
}

// Armor 전용
[Serializable]
public class ItemDataDTO_Armor : ItemDataDTO
{
    public string ArmorType;    // EArmorType 이름 (Hat · Outer · Top · Bottom · Shoes · Wrist)
    public string FootwearType; // EFootwearType 이름 (신발만, 빈 값은 Barefoot)
    public float  Defense;      // 받는 데미지 감소 % (입은 옷끼리 더함)
    public float  MaxDurability; // 최대 내구도 (0 = 닳지 않음)
    public float  RepairAmount; // 천 1개로 회복하는 내구도 (0 = 천으로 수리 불가)
    public int    TearCloth;    // 찢으면 나오는 천 개수 (새 옷 기준, 0 = 찢을 수 없음)
    public int    GridWidth;    // 주머니 가로 칸 (0 = 주머니 없음)
    public int    GridHeight;   // 주머니 세로 칸
}

// 파일 하나(ItemData_{종류}.json)의 아이템 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[Serializable]
public class ItemDataList<T> where T : ItemDataDTO
{
    public List<T> Items = new List<T>();
}
