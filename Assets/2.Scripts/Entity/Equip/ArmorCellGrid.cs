using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

// 점을 칸으로 나눠 가까운 점을 찾는 해시 격자 — Burst 잡에서 Dictionary<Vector3Int, List<int>> 대신 쓴다 (칸 안의 점은 넣은 순서).
public static class ArmorCellGrid
{
    // 칸 count개를 담는 해시 표 크기 (2의 거듭제곱, 절반 이하만 채움)
    public static int TableSize(int count)
    {
        return math.ceilpow2(math.max(16, count * 2));
    }

    // 점이 들어가는 칸 — Vector3Int.FloorToInt(point / cellSize)
    public static int3 CellOf(float3 point, float cellSize)
    {
        return (int3)math.floor(point / cellSize);
    }

    // 위치가 같은 점을 묶을 때 쓰는 해시 값 (-0과 0은 같은 값)
    public static uint HashPoint(float3 point)
    {
        uint3 bits = math.asuint(math.select(point, float3.zero, point == 0f));
        return Mix(bits.x * 0x9E3779B1u ^ bits.y * 0x85EBCA77u ^ bits.z * 0xC2B2AE3Du);
    }

    public static uint Mix(uint hash)
    {
        hash ^= hash >> 15;
        hash *= 0x2C1B3C6Du;
        hash ^= hash >> 12;
        return hash;
    }

    private static int Slot(int3 cell, int mask)
    {
        return (int)(Mix((uint)cell.x * 0x8DA6B343u ^ (uint)cell.y * 0xD8163841u ^ (uint)cell.z * 0xCB1AB31Fu) & (uint)mask);
    }

    // 칸 번호 찾기 — 없으면 -1 (ids에는 번호 + 1, 0은 빈 자리)
    public static int Find(NativeArray<int3> keys, NativeArray<int> ids, int3 cell)
    {
        int mask = ids.Length - 1;
        for (int slot = Slot(cell, mask); ; slot = (slot + 1) & mask)
        {
            int id = ids[slot];
            if (id == 0) return -1;
            if (math.all(keys[slot] == cell)) return id - 1;
        }
    }

    // 칸 번호 찾기 — 없으면 새 번호로 추가 (count: 지금까지의 칸 수)
    public static int FindOrAdd(NativeArray<int3> keys, NativeArray<int> ids, int3 cell, ref int count)
    {
        int mask = ids.Length - 1;
        for (int slot = Slot(cell, mask); ; slot = (slot + 1) & mask)
        {
            int id = ids[slot];
            if (id == 0)
            {
                keys[slot] = cell;
                ids[slot]  = ++count;
                return count - 1;
            }
            if (math.all(keys[slot] == cell)) return id - 1;
        }
    }

    // 점 count개를 칸별로 묶기 — 칸 번호 c의 점은 items[cellStart[c]] ~ items[cellStart[c + 1] - 1] (번호 오름차순), 칸 수를 돌려준다
    // keys · ids 길이는 TableSize(count), cellStart 길이는 count + 1 이상
    public static int Build(NativeArray<float3> points, int count, float cellSize, NativeArray<int3> keys, NativeArray<int> ids, NativeArray<int> cellStart, NativeArray<int> items)
    {
        for (int i = 0; i < ids.Length; i++) ids[i] = 0;
        for (int i = 0; i <= count; i++) cellStart[i] = 0;

        int cells = 0;
        for (int i = 0; i < count; i++)
            cellStart[FindOrAdd(keys, ids, CellOf(points[i], cellSize), ref cells) + 1]++;
        for (int c = 0; c < cells; c++) cellStart[c + 1] += cellStart[c];

        // 칸마다 시작 위치를 밀며 채운 뒤 한 칸씩 되돌린다
        for (int i = 0; i < count; i++)
            items[cellStart[Find(keys, ids, CellOf(points[i], cellSize))]++] = i;
        for (int c = cells; c > 0; c--) cellStart[c] = cellStart[c - 1];
        cellStart[0] = 0;
        return cells;
    }

    // 모든 점을 칸별로 묶는 잡 — CellPoints는 칸 순서로 늘어놓은 위치 (찾을 때 연속으로 읽음)
    [BurstCompile(CompileSynchronously = true)]
    public struct BuildJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Points;
        public float CellSize;
        public NativeArray<int3>   Keys;
        public NativeArray<int>    Ids, CellStart, Items;
        public NativeArray<float3> CellPoints;

        public void Execute()
        {
            Build(Points, Points.Length, CellSize, Keys, Ids, CellStart, Items);
            for (int k = 0; k < Points.Length; k++) CellPoints[k] = Points[Items[k]];
        }
    }
}
