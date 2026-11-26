using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 옷 뚫림 수정 — 몸 안쪽이나 간격보다 가까운 옷 정점을 몸 밖으로 밀고 주변도 부드럽게 이동
public static class ArmorClippingFixer
{
    private const float MaxPush      = 0.06f;  // 한 정점을 밀 수 있는 최대 거리 (m)
    private const float FieldCell    = 0.015f; // 보정값을 모으는 칸 크기 (m)
    private const float FieldRadius  = 0.03f;  // 주변 정점까지 따라오는 반경 (m)
    private const float FullInfluence = 0.5f;  // 이 비중 이상이면 보정값을 전부 적용
    private const int   ProgressStep = 500;    // 진행 창 갱신 간격 (정점)

    public static int FixedCount { get; private set; } // 최근 수정한 정점 수
    public static int DeepCount  { get; private set; } // 최대 거리보다 깊이 들어가 있던 정점 수


    // 몸 공간의 옷 정점 수정 — 취소하면 false (maxPush: 한 정점을 밀 수 있는 최대 거리, 0이면 기본값)
    public static bool Fix(Vector3[] vertices, Mesh bodyMesh, float gap, float maxPush = 0f)
    {
        if (maxPush <= 0f) maxPush = MaxPush;
        FixedCount = 0;
        DeepCount  = 0;

        Vector3[] bodyVertices  = bodyMesh.vertices;
        Vector3[] bodyNormals   = bodyMesh.normals;
        int[]     bodyTriangles = bodyMesh.triangles;
        if (bodyNormals.Length == 0) return true; // 안팎을 판단할 수 없음

        int[]     groupOf   = ArmorWeightBuilder.WeldVertices(vertices, out int[] groupFirst); // UV 이음매가 벌어지지 않게 묶어서 이동
        Vector3[] positions = new Vector3[groupFirst.Length];
        for (int g = 0; g < positions.Length; g++) positions[g] = vertices[groupFirst[g]];

        Dictionary<long, List<int>> grid = ArmorWeightBuilder.BuildGrid(bodyVertices, bodyTriangles);
        Bounds bounds  = bodyMesh.bounds;
        int[]  visited = new int[bodyTriangles.Length / 3];
        int    stamp   = 0;

        // 1. 뚫린 정점과 밀어낼 값 찾기
        Vector3[] corrections = new Vector3[positions.Length];
        bool[]    isClipped   = new bool[positions.Length];
        for (int g = 0; g < positions.Length; g++)
        {
            if (g % ProgressStep == 0
                && EditorUtility.DisplayCancelableProgressBar("옷 뚫림 수정", $"검사 {g} / {positions.Length}", (float)g / positions.Length))
                return false;

            if (!GetCorrection(positions[g], gap, maxPush, bounds, grid, bodyVertices, bodyNormals, bodyTriangles, visited, ++stamp, out corrections[g], out bool isDeep)) continue;

            isClipped[g] = true;
            FixedCount++;
            if (isDeep) DeepCount++;
        }
        if (FixedCount == 0) return true;

        // 2. 주변 정점까지 부드럽게 이동
        if (!ApplyField(positions, corrections, isClipped)) return false;

        // 3. 아직 간격이 모자란 정점만 마무리
        for (int g = 0; g < positions.Length; g++)
        {
            if (!isClipped[g]) continue;
            if (GetCorrection(positions[g], gap, maxPush, bounds, grid, bodyVertices, bodyNormals, bodyTriangles, visited, ++stamp, out Vector3 correction, out _))
                positions[g] += correction;
        }

        for (int i = 0; i < vertices.Length; i++) vertices[i] = positions[groupOf[i]];
        return true;
    }

    // 정점 하나의 보정값 — 몸 안쪽이거나 간격보다 가까우면 true
    private static bool GetCorrection(Vector3 point, float gap, float maxPush, Bounds bounds, Dictionary<long, List<int>> grid, Vector3[] bodyVertices, Vector3[] bodyNormals, int[] bodyTriangles, int[] visited, int stamp, out Vector3 correction, out bool isDeep)
    {
        correction = Vector3.zero;
        isDeep     = false;

        ArmorWeightBuilder.FindClosest(point, bounds, grid, bodyVertices, bodyTriangles, visited, stamp, out int triangle, out Vector3 ratio);
        if (triangle < 0) return false;

        int a = bodyTriangles[triangle * 3], b = bodyTriangles[triangle * 3 + 1], c = bodyTriangles[triangle * 3 + 2];
        Vector3 closest = bodyVertices[a] * ratio.x + bodyVertices[b] * ratio.y + bodyVertices[c] * ratio.z;
        Vector3 normal  = (bodyNormals[a] * ratio.x + bodyNormals[b] * ratio.y + bodyNormals[c] * ratio.z).normalized;
        Vector3 delta   = point - closest;

        bool isInside = Vector3.Dot(delta, normal) < 0f;
        if (!isInside && delta.sqrMagnitude >= gap * gap) return false; // 바깥이고 간격도 충분

        correction = closest + normal * gap - point;
        if (correction.sqrMagnitude > maxPush * maxPush)
        {
            correction = correction.normalized * maxPush;
            isDeep     = true;
        }
        return true;
    }

    // 뚫린 정점의 보정값을 칸에 모아 반경 안의 정점에 나눠 적용 — 겉감 · 안감이 함께 움직임, 취소하면 false
    private static bool ApplyField(Vector3[] positions, Vector3[] corrections, bool[] isClipped)
    {
        Dictionary<long, Vector3> sums   = new Dictionary<long, Vector3>();
        Dictionary<long, int>     counts = new Dictionary<long, int>();
        for (int g = 0; g < positions.Length; g++)
        {
            if (!isClipped[g]) continue;

            long key = ArmorWeightBuilder.PackKey(ToCell(positions[g].x), ToCell(positions[g].y), ToCell(positions[g].z));
            sums.TryGetValue(key, out Vector3 sum);
            counts.TryGetValue(key, out int count);
            sums[key]   = sum + corrections[g];
            counts[key] = count + 1;
        }

        int       range = Mathf.CeilToInt(FieldRadius / FieldCell);
        Vector3[] moved = new Vector3[positions.Length];
        for (int g = 0; g < positions.Length; g++)
        {
            if (g % ProgressStep == 0
                && EditorUtility.DisplayCancelableProgressBar("옷 뚫림 수정", $"주변 보정 {g} / {positions.Length}", (float)g / positions.Length))
                return false;

            Vector3 point = positions[g];
            int cx = ToCell(point.x), cy = ToCell(point.y), cz = ToCell(point.z);

            Vector3 total = Vector3.zero;
            float   totalWeight = 0f, maxWeight = 0f;
            for (int x = cx - range; x <= cx + range; x++)
                for (int y = cy - range; y <= cy + range; y++)
                    for (int z = cz - range; z <= cz + range; z++)
                    {
                        long key = ArmorWeightBuilder.PackKey(x, y, z);
                        if (!sums.TryGetValue(key, out Vector3 sum)) continue;

                        Vector3 center   = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * FieldCell;
                        float   distance = Vector3.Distance(point, center);
                        if (distance >= FieldRadius) continue;

                        float falloff = 1f - distance / FieldRadius;
                        float weight  = falloff * falloff;
                        total       += sum / counts[key] * weight;
                        totalWeight += weight;
                        maxWeight    = Mathf.Max(maxWeight, weight);
                    }

            if (totalWeight > 0f) moved[g] = total / totalWeight * Mathf.Clamp01(maxWeight / FullInfluence);
        }

        for (int g = 0; g < positions.Length; g++) positions[g] += moved[g];
        return true;
    }

    // 좌표 → 보정 칸 번호
    private static int ToCell(float value) => Mathf.FloorToInt(value / FieldCell);
}
