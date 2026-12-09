using System.Collections.Generic;
using UnityEngine;

// 던지는 아이템 — 오른쪽 허리 칸에만 장착 · 오른손으로 던짐, 깨질 때 소음 (값은 Mgr_Noise)
[System.Serializable]
public class Item_Throwable : Item
{
    [field: SerializeField] public float      ThrowForce { get; private set; } // 던지는 힘
    [field: SerializeField] public ENoiseType NoiseType  { get; private set; } // 부딪혀 깨질 때 소음 종류
    [field: SerializeField] public int        MaxThrowCount { get; private set; } // 이 횟수만큼 던지면 부서짐 (1 = 한 번 던지면 부서짐)
    [field: SerializeField] public List<int>  ThrowCounts   { get; private set; } = new List<int>(); // 개당 던진 횟수 (많이 던진 것이 앞, 개수 = Amount)

    public Item_Throwable(ERarity rarity, string id, string name, string description,
                          float weight, int maxStack, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                          float throwForce, ENoiseType noiseType, int maxThrowCount)
        : base(EItemType.Throwable, rarity, id, name, description, weight, maxStack, tileSizeX, tileSizeY, icon, prefab)
    {
        ThrowForce = throwForce;
        NoiseType  = noiseType;
        MaxThrowCount = maxThrowCount;
        SyncThrowCounts(); // 처음엔 안 던진 것
    }


    #region 복사

    // 개당 던진 횟수 목록도 따로 복사 (원본과 같은 목록을 쓰지 않게)
    public override Item Copy()
    {
        Item_Throwable copy = (Item_Throwable)base.Copy();
        copy.ThrowCounts = new List<int>(ThrowCounts);
        return copy;
    }

    #endregion


    #region 수량

    // 수량 설정 — 늘면 안 던진 것으로 채움, 줄면 많이 던진 것(앞)부터 뺌
    public override void SetAmount(int amount)
    {
        base.SetAmount(amount);
        SyncThrowCounts();
    }

    // 수량 추가 — 안 던진 것으로 채움
    public override void AddAmount(int amount)
    {
        base.AddAmount(amount);
        SyncThrowCounts();
    }

    // 수량 감소 — 많이 던진 것(앞)부터 뺌 (수량 변경 알림 전에 목록부터)
    public override void DecreaseAmount(int amount)
    {
        SyncThrowCounts();
        ThrowCounts.RemoveRange(0, Mathf.Clamp(amount, 0, ThrowCounts.Count));
        base.DecreaseAmount(amount);
        SyncThrowCounts();
    }

    // 다른 묶음으로 count개 옮기기 — 많이 던진 것부터, 던진 횟수 그대로
    public override void MoveAmountTo(Item target, int count)
    {
        Item_Throwable throwable = target as Item_Throwable;
        if (throwable == null) { base.MoveAmountTo(target, count); return; } // 던지는 아이템이 아닌 곳 (없는 경우)

        SyncThrowCounts();
        count = Mathf.Clamp(count, 0, Amount);
        List<int> moving = ThrowCounts.GetRange(0, Mathf.Min(count, ThrowCounts.Count));
        DecreaseAmount(count); // 같은 앞쪽 값들이 빠짐
        throwable.AddThrowCountUnits(moving);
    }

    // 던진 횟수 값들을 개수만큼 추가 — 정렬 위치에 넣음
    private void AddThrowCountUnits(List<int> values)
    {
        SyncThrowCounts();
        base.AddAmount(values.Count); // 수량만 (안 던진 것으로 채우지 않음)
        foreach (int value in values) InsertSorted(value);
        SyncThrowCounts(); // MaxStack에 걸려 수량이 덜 늘었으면 맞춤
    }

    #endregion


    #region 던진 횟수

    // 다음에 던질 개(맨 앞)를 던진 뒤의 횟수
    public int GetNextThrowCount()
    {
        SyncThrowCounts();
        return (ThrowCounts.Count > 0 ? ThrowCounts[0] : 0) + 1;
    }

    // 그 횟수만큼 던졌으면 부서지는지
    public bool IsBrokenAt(int throwCount) => throwCount >= MaxThrowCount;

    // 저장할 개당 던진 횟수 — 여러 번 던지는 아이템만 (저장 칸은 내구도 목록 재사용)
    public List<float> GetSaveThrowCounts()
    {
        List<float> saves = new List<float>();
        if (MaxThrowCount <= 1) return saves;
        SyncThrowCounts();
        foreach (int count in ThrowCounts) saves.Add(count);
        return saves;
    }

    // 저장된 개당 던진 횟수 불러오기 — 개수가 다르면(예전 세이브 등) 모자란 만큼 안 던진 것으로 채움
    public void LoadThrowCounts(List<float> saved)
    {
        ThrowCounts.Clear();
        if (MaxThrowCount > 1 && saved != null)
            for (int i = 0; i < saved.Count && i < Amount; i++) InsertSorted(Mathf.Max(0, Mathf.RoundToInt(saved[i])));
        SyncThrowCounts();
    }

    // 정렬 위치에 넣기 — 많이 던진 것(큰 값)이 앞
    private void InsertSorted(int value)
    {
        int index = ThrowCounts.FindIndex(c => c < value);
        if (index < 0) index = ThrowCounts.Count;
        ThrowCounts.Insert(index, value);
    }

    // 목록 개수를 수량에 맞춤 — 모자라면 안 던진 것을 뒤에, 많으면 많이 던진 것(앞)부터 뺌
    private void SyncThrowCounts()
    {
        if (ThrowCounts == null) ThrowCounts = new List<int>();
        while (ThrowCounts.Count < Amount) ThrowCounts.Add(0);
        if (ThrowCounts.Count > Amount) ThrowCounts.RemoveRange(0, ThrowCounts.Count - Amount);
    }

    #endregion
}
