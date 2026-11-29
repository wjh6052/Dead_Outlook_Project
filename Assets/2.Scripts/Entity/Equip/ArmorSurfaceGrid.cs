using System.Collections.Generic;
using UnityEngine;

// 에디터와 장착 시점에 공용으로 쓰는 몸 표면 검색.
public static class ArmorSurfaceGrid
{
    private const float CellSize      = 0.04f;  // 몸 삼각형을 나누는 칸 크기 (m)
    private const long  GridOffset    = 1L << 20; // 칸 번호를 양수로 옮기는 값

    // 칸 좌표 → 하나의 키
    public static long PackKey(int x, int y, int z)
    {
        return ((x + GridOffset) << 42) | ((y + GridOffset) << 21) | (z + GridOffset);
    }

    // 몸 삼각형을 칸에 나눠 담기
    public static Dictionary<long, List<int>> BuildGrid(Vector3[] vertices, int[] triangles)
    {
        Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        for (int t = 0; t < triangles.Length / 3; t++)
        {
            Vector3 a = vertices[triangles[t * 3]], b = vertices[triangles[t * 3 + 1]], c = vertices[triangles[t * 3 + 2]];
            Vector3 min = Vector3.Min(a, Vector3.Min(b, c));
            Vector3 max = Vector3.Max(a, Vector3.Max(b, c));

            for (int x = ToCell(min.x); x <= ToCell(max.x); x++)
                for (int y = ToCell(min.y); y <= ToCell(max.y); y++)
                    for (int z = ToCell(min.z); z <= ToCell(max.z); z++)
                    {
                        long key = PackKey(x, y, z);
                        if (!grid.TryGetValue(key, out List<int> cell)) grid[key] = cell = new List<int>();
                        cell.Add(t);
                    }
        }
        return grid;
    }

    // 좌표 → 칸 번호
    private static int ToCell(float value) => Mathf.FloorToInt(value / CellSize);

    // 가장 가까운 몸 삼각형 찾기 — 가까운 칸부터 바깥으로 넓혀 감
    public static void FindClosest(Vector3 point, Bounds bounds, Dictionary<long, List<int>> grid, Vector3[] vertices, int[] triangles, int[] visited, int stamp, out int triangle, out Vector3 barycentric, float maxDistance = float.PositiveInfinity)
    {
        triangle    = -1;
        barycentric = Vector3.zero;
        float bestSqr = maxDistance * maxDistance;

        int cx = ToCell(point.x), cy = ToCell(point.y), cz = ToCell(point.z);
        Vector3 inCell = point - new Vector3(cx, cy, cz) * CellSize;
        float margin = Mathf.Min(Mathf.Min(inCell.x, Mathf.Min(inCell.y, inCell.z)),
            CellSize - Mathf.Max(inCell.x, Mathf.Max(inCell.y, inCell.z)));
        int maxRing = Mathf.CeilToInt(Mathf.Min(maxDistance, Mathf.Sqrt(bounds.SqrDistance(point)) + bounds.size.magnitude) / CellSize) + 1;

        for (int ring = 0; ring <= maxRing; ring++)
        {
            for (int dx = -ring; dx <= ring; dx++)
            {
                for (int dy = -ring; dy <= ring; dy++)
                {
                    bool isShell = Mathf.Abs(dx) == ring || Mathf.Abs(dy) == ring;
                    int  step    = isShell ? 1 : Mathf.Max(1, ring * 2); // 안쪽 기둥은 위 · 아래 끝 칸만

                    for (int dz = -ring; dz <= ring; dz += step)
                    {
                        Vector3 cellCenter = new Vector3(dx + 0.5f, dy + 0.5f, dz + 0.5f) * CellSize;
                        Vector3 diff = inCell - cellCenter;
                        float x = Mathf.Max(Mathf.Abs(diff.x) - CellSize * 0.5f, 0f);
                        float y = Mathf.Max(Mathf.Abs(diff.y) - CellSize * 0.5f, 0f);
                        float z = Mathf.Max(Mathf.Abs(diff.z) - CellSize * 0.5f, 0f);
                        if (x * x + y * y + z * z >= bestSqr) continue;
                        if (!grid.TryGetValue(PackKey(cx + dx, cy + dy, cz + dz), out List<int> cell)) continue;

                        foreach (int t in cell)
                        {
                            if (visited[t] == stamp) continue;
                            visited[t] = stamp;

                            Vector3 weights = ClosestOnTriangle(point, vertices[triangles[t * 3]], vertices[triangles[t * 3 + 1]], vertices[triangles[t * 3 + 2]], out Vector3 closest);
                            float   sqr     = (closest - point).sqrMagnitude;
                            if (sqr >= bestSqr) continue;

                            bestSqr     = sqr;
                            triangle    = t;
                            barycentric = weights;
                        }
                    }
                }
            }

            float reach = ring * CellSize + margin; // 이 거리 안은 전부 확인함
            if (triangle >= 0 && bestSqr <= reach * reach) return;
        }
    }

    // 삼각형 위의 가장 가까운 점 — 세 꼭짓점 비율 반환
    private static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 closest)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) { closest = a; return new Vector3(1f, 0f, 0f); }

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) { closest = b; return new Vector3(0f, 1f, 0f); }

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f)
        {
            float v = d1 / (d1 - d3);
            closest = a + ab * v;
            return new Vector3(1f - v, v, 0f);
        }

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) { closest = c; return new Vector3(0f, 0f, 1f); }

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f)
        {
            float w = d2 / (d2 - d6);
            closest = a + ac * w;
            return new Vector3(1f - w, 0f, w);
        }

        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
        {
            float w = (d4 - d3) / (d4 - d3 + (d5 - d6));
            closest = b + (c - b) * w;
            return new Vector3(0f, 1f - w, w);
        }

        float denominator = 1f / (va + vb + vc);
        float faceV = vb * denominator, faceW = vc * denominator;
        closest = a + ab * faceV + ac * faceW;
        return new Vector3(1f - faceV - faceW, faceV, faceW);
    }
}
