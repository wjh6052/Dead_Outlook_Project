using System;
using System.Collections.Generic;
using UnityEngine;

// 칸에 놓았을 때 결과 — 하이라이트 · 드롭이 같이 씀 (InventoryData/GetDropResult)
public enum EDropResult
{
    None,          // 놓을 수 없음
    Place,         // 빈 자리에 배치
    Stack,         // 같은 아이템에 전부 합치기
    PartialStack,  // 같은 아이템을 최대까지 채우고 나머지는 제자리
    IntoContainer, // 가방 안에 넣기
}

[System.Serializable]
public class InventoryData
{
    [SerializeField] public int          GridWidth  = 0;              // 그리드 가로 슬롯 수
    [SerializeField] public int          GridHeight = 0;              // 그리드 세로 슬롯 수
    [SerializeField] public List<Item>   Items      = new List<Item>(); // 저장된 아이템 목록

    public Action OnChanged;
    public Func<Item, bool> CanAcceptItem; // 슬롯별 아이템 허용 조건 (null이면 전부 허용)

    // UI 없이 아이템이 들어갈 공간이 있는지 확인 (회전 포함)
    public bool CanAddItem(Item item)
    {
        bool[,] occupied = BuildOccupied();

        return CanFitAtAnyPos(item, occupied, out _, out _) ||
               (item.TileSizeX != item.TileSizeY && CanFitAtAnyPos(item, occupied, out _, out _, rotated: true));
    }

    // UI 없이 기존 스택에 겹치기 후 남은 수량을 첫 번째 빈 자리에 배치
    public bool TryAddItem(Item item)
    {
        // 기존 스택에 겹치기 시도
        foreach (Item placed in Items)
        {
            if (placed.ID != item.ID || placed.Amount >= placed.MaxStack) continue;

            int transfer = Mathf.Min(placed.MaxStack - placed.Amount, item.Amount);
            item.MoveAmountTo(placed, transfer);

            if (item.Amount <= 0) { OnChanged?.Invoke(); return true; }
        }

        // 남은 수량을 빈 자리에 배치
        if (!TryPlaceItem(item)) return false;
        OnChanged?.Invoke();
        return true;
    }

    // 원본 스택에서 count개를 나눠 빈 자리에 새 스택으로 배치 — 자리 없으면 false (스택 합치기 안 함)
    public bool SplitItem(Item item, int count)
    {
        if (count < 1 || count >= item.Amount) return false; // 1 ~ (수량-1)개만 — 원본이 0개가 되지 않게

        Item splitItem = item.Copy();
        splitItem.SetAmount(0); // 빈 묶음 — 자리 찾은 뒤 원본에서 옮김

        if (!TryPlaceItem(splitItem)) return false;

        item.MoveAmountTo(splitItem, count); // 음식은 부패한 것부터
        OnChanged?.Invoke();
        return true;
    }

    // 첫 번째 빈 자리에 배치 — OnChanged는 호출한 쪽에서 (변경이 끝난 뒤 한 번만)
    private bool TryPlaceItem(Item item)
    {
        bool[,] occupied = BuildOccupied();

        // 지금 방향으로 먼저 찾고, 없으면 돌려서 다시 찾기 (정사각형은 돌려도 같음)
        bool rotated = item.IsRotated;
        if (!CanFitAtAnyPos(item, occupied, out int x, out int y, rotated))
        {
            if (item.TileSizeX == item.TileSizeY || !CanFitAtAnyPos(item, occupied, out x, out y, !rotated)) return false;
            item.ToggleRotation(); // 돌려야 들어가는 자리
        }

        item.SetSlot(x, y);
        Items.Add(item);
        return true;
    }

    // 그 ID 아이템의 개수 합계 (여러 스택 합산)
    public int CountItem(string id)
    {
        int count = 0;
        foreach (Item placed in Items)
            if (placed.ID == id) count += placed.Amount;
        return count;
    }

    // 그 ID 아이템을 count개 빼기 — 여러 스택에서 나눠 빼고 0개 된 스택은 삭제, 실제로 뺀 개수 반환
    public int RemoveItem(string id, int count)
    {
        int removed = 0;
        for (int i = Items.Count - 1; i >= 0 && removed < count; i--)
        {
            Item placed = Items[i];
            if (placed.ID != id) continue;

            int take = Mathf.Min(placed.Amount, count - removed);
            placed.DecreaseAmount(take);
            removed += take;

            if (placed.Amount <= 0) Items.Remove(placed); // 다 쓴 스택 삭제 (UI가 이미 지웠으면 그대로)
        }

        if (removed > 0) OnChanged?.Invoke();
        return removed;
    }

    // 그 아이템 하나 빼기 — 빠지면 OnMoved(열린 가방 창 닫기) · OnChanged 호출 후 true
    public bool RemoveItem(Item item)
    {
        if (!Items.Remove(item)) return false;

        item.OnMoved?.Invoke();
        OnChanged?.Invoke();
        return true;
    }

    // (x, y)에 놓으면 어떻게 되는지 — target은 겹친 아이템, anchor는 배치될 왼쪽 위 칸 (rotated는 끌면서 돌린 방향)
    public EDropResult GetDropResult(Item item, int x, int y, bool rotated, out Item target, out int anchorX, out int anchorY)
    {
        int sizeX = rotated ? item.TileSizeY : item.TileSizeX;
        int sizeY = rotated ? item.TileSizeX : item.TileSizeY;
        anchorX = x - sizeX / 2; // 커서 칸이 아이템 가운데
        anchorY = y - sizeY / 2;
        target  = GetItemAt(x, y, item);

        // 탐색 전 아이템 — 끌 수 없고, 그 위에 놓을 수도 없음
        if (item.IsHidden || (target != null && target.IsHidden)) return EDropResult.None;

        // 가방을 자기 안(몇 겹이든)에 넣기 금지
        if (item.Contains(this)) return EDropResult.None;

        // 슬롯 허용 조건 검사 (예: 정수기 슬롯은 물병만)
        if (CanAcceptItem != null && !CanAcceptItem(item)) return EDropResult.None;

        // 가방 위 — 안에 공간이 있으면 넣기 (주머니 있는 옷도)
        if (target?.InnerInventory != null)
            return target.InnerInventory.CanAddItem(item) ? EDropResult.IntoContainer : EDropResult.None;

        // 같은 아이템 위 — 스택
        if (target != null)
        {
            if (item.CanStackWith(target))    return EDropResult.Stack;
            if (item.CanPartialStack(target)) return EDropResult.PartialStack;
        }

        // 빈 자리 — 배치
        return CanPlaceAt(anchorX, anchorY, item, rotated, item) ? EDropResult.Place : EDropResult.None;
    }

    // (x, y)에 놓기 — GetDropResult 결과대로 실행, 바뀌었으면 true (돌린 방향은 배치할 때만 적용)
    public bool DropItemAt(InventoryData from, Item item, int x, int y, bool rotated)
    {
        switch (GetDropResult(item, x, y, rotated, out Item target, out int anchorX, out int anchorY))
        {
            case EDropResult.Place:
                bool toggled = item.IsRotated != rotated;
                if (toggled) item.ToggleRotation();
                if (MoveItem(from, item, anchorX, anchorY)) return true;
                if (toggled) item.ToggleRotation(); // 실패 — 방향 되돌림
                return false;

            case EDropResult.Stack:
            case EDropResult.PartialStack:
                return StackItem(from, item, target);

            case EDropResult.IntoContainer:
                return target.InnerInventory.TakeItem(from, item);

            default:
                return false;
        }
    }

    // (x, y) 칸을 차지한 아이템 — exclude는 빼고, 없으면 null
    public Item GetItemAt(int x, int y, Item exclude = null)
    {
        foreach (Item placed in Items)
        {
            if (placed == exclude) continue;

            int sw = placed.IsRotated ? placed.TileSizeY : placed.TileSizeX;
            int sh = placed.IsRotated ? placed.TileSizeX : placed.TileSizeY;
            if (x >= placed.SlotX && x < placed.SlotX + sw && y >= placed.SlotY && y < placed.SlotY + sh) return placed;
        }
        return null;
    }

    // (x, y)에 item을 rotated 방향으로 놓을 수 있는지 — 범위 · 겹침 확인 (exclude는 계산에서 뺌, 끌고 있는 자기 자신)
    public bool CanPlaceAt(int x, int y, Item item, bool rotated, Item exclude = null)
    {
        int sizeX = rotated ? item.TileSizeY : item.TileSizeX;
        int sizeY = rotated ? item.TileSizeX : item.TileSizeY;

        if (x < 0 || y < 0 || x + sizeX > GridWidth || y + sizeY > GridHeight) return false;

        bool[,] occupied = BuildOccupied(exclude);
        for (int dy = 0; dy < sizeY; dy++)
            for (int dx = 0; dx < sizeX; dx++)
                if (occupied[x + dx, y + dy]) return false;

        return true;
    }

    // from 칸의 item을 이 칸 (x, y)로 옮기기 — from이 null이면 장착 칸에서 온 아이템, 옮기면 true
    public bool MoveItem(InventoryData from, Item item, int x, int y)
    {
        if (!CanPlaceAt(x, y, item, item.IsRotated, item)) return false;

        from?.Items.Remove(item);
        if (from != null && from != this) item.OnMoved?.Invoke(); // 다른 칸으로 옮기면 열린 가방 창 닫기

        item.SetSlot(x, y);
        Items.Add(item);

        NotifyChanged(from);
        return true;
    }

    // item을 이 칸의 target 스택에 합치기 — 완전 스택은 from에서 삭제, 부분 스택은 target을 최대까지 채움, 합쳤으면 true
    public bool StackItem(InventoryData from, Item item, Item target)
    {
        if (item.CanStackWith(target))
        {
            item.MoveAmountTo(target, item.Amount);
            from?.Items.Remove(item);
        }
        else if (item.CanPartialStack(target))
        {
            int space = target.MaxStack - target.Amount;
            item.MoveAmountTo(target, space);
        }
        else return false;

        NotifyChanged(from);
        return true;
    }

    // 다른 칸의 item을 이 칸에 넣기 (스택 합치기 포함) — 다 들어가면 from에서 빼고 true (가방 위에 놓을 때)
    public bool TakeItem(InventoryData from, Item item)
    {
        if (!TryAddItem(item)) return false; // 이 칸 OnChanged는 TryAddItem에서

        if (from != null && from.Items.Remove(item))
        {
            item.OnMoved?.Invoke();
            from.OnChanged?.Invoke();
        }
        return true;
    }

    // 이 칸과 from 칸에 변경 알림 (같은 칸이면 한 번만)
    private void NotifyChanged(InventoryData from)
    {
        if (from != null && from != this) from.OnChanged?.Invoke();
        OnChanged?.Invoke();
    }

    // 차지한 칸 표 — exclude 아이템은 빼고 계산
    private bool[,] BuildOccupied(Item exclude = null)
    {
        bool[,] occupied = new bool[GridWidth, GridHeight];
        foreach (Item placed in Items)
        {
            if (placed == exclude) continue;

            int sw = placed.IsRotated ? placed.TileSizeY : placed.TileSizeX;
            int sh = placed.IsRotated ? placed.TileSizeX : placed.TileSizeY;
            for (int dy = 0; dy < sh; dy++)
                for (int dx = 0; dx < sw; dx++)
                    occupied[placed.SlotX + dx, placed.SlotY + dy] = true;
        }
        return occupied;
    }

    // rotated 방향으로 들어갈 첫 빈 자리 찾기 — 찾으면 posX · posY에 위치
    private bool CanFitAtAnyPos(Item item, bool[,] occupied, out int posX, out int posY, bool rotated = false)
    {
        int sw = rotated ? item.TileSizeY : item.TileSizeX;
        int sh = rotated ? item.TileSizeX : item.TileSizeY;

        for (int y = 0; y <= GridHeight - sh; y++)
        {
            for (int x = 0; x <= GridWidth - sw; x++)
            {
                bool fits = true;
                for (int dy = 0; dy < sh && fits; dy++)
                    for (int dx = 0; dx < sw && fits; dx++)
                        if (occupied[x + dx, y + dy]) fits = false;
                if (fits) { posX = x; posY = y; return true; }
            }
        }
        posX = posY = -1;
        return false;
    }
}
