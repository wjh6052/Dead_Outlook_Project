using System;
using System.Collections.Generic;

// 캐릭터 하나의 스탯 — 실제 값 (PlayerStat_Sheet 한 줄, 빈칸은 -1 = 씬 기본값 사용)
[Serializable]
public class FCharacterStat
{
    public string Character;      // 캐릭터 (A열 그대로)
    public float  MaxHP;          // 최대 체력
    public float  MeleeAttack;    // 근접 공격력 배율 (무기 공격력에 곱함)
    public float  MaxStamina;     // 최대 스태미나
    public float  StaminaRunCost; // 달리기 초당 스태미나 소모
    public float  OverweightLimit; // 과적 시작 무게 (kg)
    public float  HungerDecay;    // 게임 1시간당 배고픔 감소 (적용할 때 초당으로)
    public float  ThirstDecay;    // 게임 1시간당 목마름 감소 (적용할 때 초당으로)
    public float  DamageTaken;    // 받는 데미지 배율 (1 = 기준)
    public float  GrabStrength;   // 잡힘 힘 — 힘겨루기 클릭 한 번에 곱함 (1 = 기준)
}

// 스탯 파일(PlayerStatData.json)의 캐릭터 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[Serializable]
public class PlayerStatDataList
{
    public List<FCharacterStat> Characters = new List<FCharacterStat>();
}

// 시작 장착 하나 — 칸 · 아이템 ID
[Serializable]
public class FStartEquip
{
    public EEquipSlotType Slot; // 장착 칸
    public string         ID;   // 아이템 ID (전체, 예: Armor_White_T-shirt)
}

// 캐릭터 하나의 시작 복장 (PlayerStartItem_Sheet 한 줄, 빈칸은 장착 안 함)
[Serializable]
public class FCharacterStartItem
{
    public string            Character;                              // 캐릭터 (A열 그대로)
    public List<FStartEquip> Equips = new List<FStartEquip>();       // 장착할 칸 · 아이템
}

// 시작 복장 파일(PlayerStartItemData.json)의 캐릭터 목록
[Serializable]
public class PlayerStartItemDataList
{
    public List<FCharacterStartItem> Characters = new List<FCharacterStartItem>();
}
