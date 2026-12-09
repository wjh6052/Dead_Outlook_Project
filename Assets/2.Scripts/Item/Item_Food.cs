using System.Collections.Generic;
using UnityEngine;

// 음식 먹는 애니메이션 종류
public enum EEatType
{
    Eat,   // 먹기
    Drink, // 마시기
}

// 음식 상태 — 신선도 구간
public enum EFoodState
{
    Fresh,   // 신선 (100 ~ 50)
    Normal,  // 보통 (49 ~ 0)
    Spoiled, // 상함 (-1 ~ -50)
    Rotten,  // 썩음 (-51 ~ -100)
}

// 음식 아이템 — 음료도 포함 (배고픔 · 목마름 회복량으로 구분)
[System.Serializable]
public class Item_Food : Item
{
    [field: SerializeField] public float    HungerAmount { get; private set; } // 배고픔 회복량
    [field: SerializeField] public float    ThirstAmount { get; private set; } // 목마름 회복량
    [field: SerializeField] public float    UseTime      { get; private set; } // 먹는 시간 (초)
    [field: SerializeField] public EEatType EatType      { get; private set; } // 먹는 애니메이션 종류
    [field: SerializeField] public float    ExpireHours  { get; private set; } // 유통기한 (시간) — 지나면 썩기 시작, 0 = 안 썩음
    [field: SerializeField] public float    MaxDurability { get; private set; } // 최대 내구도
    [field: SerializeField] public bool     CanEatPartial { get; private set; } // 나눠 먹을 수 있는지

    public bool IsRefillableBottle => EatType == EEatType.Drink && CanEatPartial && MaxStack == 1 && MaxDurability > 0f; // 다 마셔도 남는 물병 여부

    public const float MaxFreshness = 100f;  // 최대 신선도
    public const float MinFreshness = -100f; // 최소 신선도
    [field: SerializeField] public List<float> Freshness { get; private set; } = new List<float>(); // 개당 신선도 (부패한 것이 앞, 개수 = Amount)
    [field: SerializeField] public List<float> Durability { get; private set; } = new List<float>(); // 개당 현재 내구도

    public Item_Food(ERarity rarity, string id, string name, string description,
                     float weight, int maxStack, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                     float hungerAmount, float thirstAmount, float useTime, EEatType eatType, float expireHours,
                     float maxDurability, bool canEatPartial)
        : base(EItemType.Food, rarity, id, name, description, weight, maxStack, tileSizeX, tileSizeY, icon, prefab)
    {
        HungerAmount = hungerAmount;
        ThirstAmount = thirstAmount;
        UseTime      = useTime;
        EatType      = eatType;
        ExpireHours  = expireHours;
        MaxDurability = maxDurability;
        CanEatPartial = canEatPartial;
        SyncFreshness(); // 처음엔 가장 신선
    }


    #region 복사

    // 개당 신선도 목록도 따로 복사 (원본과 같은 목록을 쓰지 않게)
    public override Item Copy()
    {
        Item_Food copy = (Item_Food)base.Copy();
        copy.Freshness = new List<float>(Freshness);
        copy.Durability = new List<float>(Durability);
        return copy;
    }

    #endregion


    #region 수량

    // 수량 설정 — 늘면 최대 신선도로 채움, 줄면 부패한 것부터 뺌
    public override void SetAmount(int amount)
    {
        base.SetAmount(amount);
        SyncFreshness();
    }

    // 수량 추가 — 최대 신선도로 채움
    public override void AddAmount(int amount)
    {
        base.AddAmount(amount);
        SyncFreshness();
    }

    // 수량 감소 — 부패한 것부터 뺌 (수량 변경 알림 전에 목록부터)
    public override void DecreaseAmount(int amount)
    {
        SyncFreshness();
        int count = Mathf.Clamp(amount, 0, Freshness.Count);
        Freshness.RemoveRange(0, count);
        Durability.RemoveRange(0, count);
        base.DecreaseAmount(amount);
        SyncFreshness();
    }

    // 다른 음식 묶음으로 count개 옮기기 — 부패한 것부터, 신선도 · 내구도 값 그대로
    public override void MoveAmountTo(Item target, int count)
    {
        Item_Food food = target as Item_Food;
        if (food == null) { base.MoveAmountTo(target, count); return; } // 음식이 아닌 곳 (없는 경우)

        SyncFreshness();
        count = Mathf.Clamp(count, 0, Amount);
        List<float> moving = Freshness.GetRange(0, Mathf.Min(count, Freshness.Count));
        List<float> movingDurability = Durability.GetRange(0, moving.Count);
        DecreaseAmount(count); // 같은 앞쪽 값들이 빠짐
        food.AddFreshnessUnits(moving, movingDurability);
    }

    // 총 무게 — 나눠 먹는 음식은 개마다 남은 양 비율만큼
    public override float GetTotalWeight()
    {
        if (!CanEatPartial || MaxDurability <= 0f) return base.GetTotalWeight();

        SyncFreshness();
        float total = 0f;
        foreach (float durability in Durability) total += Weight * durability / MaxDurability;
        return total;
    }

    // 신선도 값들을 개수만큼 추가 — 정렬 위치에 넣음
    private void AddFreshnessUnits(List<float> values, List<float> durabilities)
    {
        SyncFreshness();
        base.AddAmount(values.Count); // 수량만 (최대 신선도로 채우지 않음)
        for (int i = 0; i < values.Count; i++) InsertSorted(values[i], durabilities[i]);
        SyncFreshness(); // MaxStack에 걸려 수량이 덜 늘었으면 맞춤
    }

    #endregion


    #region 신선도

    // 개당 신선도 · 내구도 불러오기 — 개수가 다르면(예전 세이브 등) 모자란 만큼 최대값으로 채움
    public void SetFreshness(List<float> values, List<float> durabilities)
    {
        Freshness.Clear();
        Durability.Clear();
        if (values != null)
        {
            for (int i = 0; i < values.Count; i++)
            {
                bool hasDurability = CanEatPartial && durabilities != null && i < durabilities.Count; // 나눠 먹는 음식만 저장값 사용
                float durability = hasDurability ? Mathf.Clamp(durabilities[i], 0f, MaxDurability) : MaxDurability;
                InsertSorted(Mathf.Clamp(values[i], MinFreshness, MaxFreshness), durability);
            }
        }
        SyncFreshness();
    }

    // 저장할 개당 내구도 — 나눠 먹는 음식만
    public List<float> GetSaveDurability() => CanEatPartial ? new List<float>(Durability) : new List<float>();

    // 그 신선도 값의 개를 맨 앞으로 — 다음 수량 감소 때 그 개가 빠짐 (상세보기에서 고른 음식 먹기), 없으면 false
    public bool MoveFreshnessToFront(float value)
    {
        SyncFreshness();
        int index = Freshness.IndexOf(value);
        if (index < 0) return false;

        float durability = Durability[index];
        Freshness.RemoveAt(index);
        Durability.RemoveAt(index);
        Freshness.Insert(0, value);
        Durability.Insert(0, durability);
        return true;
    }

    // 다음에 먹을 개(맨 앞)의 남은 내구도
    public float GetFrontDurability()
    {
        SyncFreshness();
        return Durability.Count > 0 ? Durability[0] : 0f;
    }

    // 맨 앞 개의 내구도 줄이기 — 다 비었으면 true
    public bool UseFrontDurability(float amount)
    {
        SyncFreshness();
        if (Durability.Count == 0) return false;
        Durability[0] = Mathf.Max(0f, Durability[0] - amount);
        return Durability[0] <= 0.01f;
    }

    // 맨 앞 개의 내구도 채우기 — 신선도도 최대치로 갱신, 가득 찼으면 true
    public bool RefillFrontDurability(float amount)
    {
        SyncFreshness();
        if (Durability.Count == 0 || MaxDurability <= 0f) return false;
        Durability[0] = Mathf.Min(MaxDurability, Durability[0] + amount);
        if (Freshness.Count > 0) Freshness[0] = MaxFreshness;
        OnAmountChanged?.Invoke(); // 남은 양 표시 갱신 (아이콘 %)
        return Durability[0] >= MaxDurability - 0.01f;
    }

    // 신선도 → 상태
    public static EFoodState GetFoodState(float freshness)
    {
        if (freshness >= 50f)  return EFoodState.Fresh;
        if (freshness >= 0f)   return EFoodState.Normal;
        if (freshness >= -50f) return EFoodState.Spoiled;
        return EFoodState.Rotten;
    }

    // 정렬 위치에 넣기 — 부패한 것(낮은 값)이 앞
    private void InsertSorted(float value, float durability)
    {
        int index = Freshness.FindIndex(f => f > value);
        if (index < 0) index = Freshness.Count;
        Freshness.Insert(index, value);
        Durability.Insert(index, durability);
    }

    // 목록 개수를 수량에 맞춤 — 모자라면 최대 신선도를 뒤에, 많으면 부패한 것(앞)부터 뺌
    private void SyncFreshness()
    {
        if (Freshness == null) Freshness = new List<float>();
        if (Durability == null) Durability = new List<float>();

        // 내구도 목록을 신선도 개수에 맞춤
        while (Durability.Count < Freshness.Count) Durability.Add(MaxDurability);
        if (Durability.Count > Freshness.Count) Durability.RemoveRange(Freshness.Count, Durability.Count - Freshness.Count);

        while (Freshness.Count < Amount)
        {
            Freshness.Add(MaxFreshness);
            Durability.Add(MaxDurability);
        }

        if (Freshness.Count > Amount)
        {
            int extra = Freshness.Count - Amount;
            Freshness.RemoveRange(0, extra);
            Durability.RemoveRange(0, extra);
        }
    }

    #endregion
}
