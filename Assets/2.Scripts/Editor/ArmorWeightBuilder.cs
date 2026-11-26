using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 옷 웨이트 생성 — 몸 표면의 가까운 웨이트를 옷 메쉬로 복사해 입는 메쉬를 만듦
public static class ArmorWeightBuilder
{
    public const string CanceledError = "취소"; // 사용자가 진행 창에서 취소

    private const float CellSize      = 0.04f;  // 몸 삼각형을 나누는 칸 크기 (m)
    private const float WeldPrecision = 10000f; // 같은 위치로 볼 정밀도 (0.1mm)
    private const int   SmoothCount   = 3;      // 웨이트를 이웃과 섞는 횟수
    private const float SmoothBlend   = 0.5f;   // 이웃 웨이트를 섞는 비율
    private const int   ProgressStep  = 500;    // 진행 창 갱신 간격 (정점)
    private const long  GridOffset    = 1L << 20; // 칸 번호를 양수로 옮기는 값

    public static System.Func<Vector3[], Mesh, bool> VertexFixer; // 웨이트 복사 전 정점 보정, 취소하면 false (ArmorFit 폴더에서 등록, 없어도 동작)


    // 입는 메쉬 만들기 — clothToBody는 옷 → 몸 메쉬 공간, rigidBoneName이 있으면 그 뼈 하나만 따라감, 실패 · 취소면 null
    public static Mesh Build(Mesh cloth, Matrix4x4 clothToBody, SkinnedMeshRenderer body, string rigidBoneName, out string error)
    {
        error = "";
        Mesh bodyMesh  = GetReadable(body.sharedMesh, out bool isBodyCopy);
        Mesh clothMesh = GetReadable(cloth, out bool isClothCopy);
        Mesh posedBody = null; // 지금 자세의 몸 표면
        try
        {
            BoneWeight[] bodyWeights = bodyMesh.boneWeights;
            if (bodyWeights.Length == 0) { error = "몸 메쉬에 웨이트가 없습니다"; return null; }

            posedBody = CreatePosedBody(bodyMesh, body, bodyWeights, out Matrix4x4[] bindposes);

            Vector3[] vertices = clothMesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = clothToBody.MultiplyPoint3x4(vertices[i]);

            if (VertexFixer != null && !VertexFixer(vertices, posedBody))
            {
                error = CanceledError;
                return null;
            }

            int[]   groupOf     = WeldVertices(vertices, out int[] groupFirst); // UV 이음매의 정점은 같은 웨이트
            int[]   boneIndices = new int[groupFirst.Length * 4];
            float[] boneValues  = new float[groupFirst.Length * 4];

            int rigidBone = FindBone(body, rigidBoneName);
            if (rigidBone >= 0)
            {
                for (int g = 0; g < groupFirst.Length; g++)
                {
                    boneIndices[g * 4] = rigidBone;
                    boneValues[g * 4]  = 1f;
                }
            }
            else
            {
                if (!CopyNearestWeights(vertices, groupFirst, posedBody, bodyWeights, body.bones.Length, boneIndices, boneValues))
                {
                    error = CanceledError;
                    return null;
                }
                SmoothWeights(groupOf, groupFirst.Length, clothMesh.triangles, body.bones.Length, boneIndices, boneValues);
            }

            return CreateMesh(clothMesh, bindposes, vertices, clothToBody, groupOf, boneIndices, boneValues);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (posedBody != null) Object.DestroyImmediate(posedBody);
            if (isBodyCopy)  Object.DestroyImmediate(bodyMesh);
            if (isClothCopy) Object.DestroyImmediate(clothMesh);
        }
    }

    // 지금 뼈 자세의 몸 표면 복사본 — bindposes는 이 자세를 옷의 기준 자세로 만든 값
    private static Mesh CreatePosedBody(Mesh bodyMesh, SkinnedMeshRenderer body, BoneWeight[] weights, out Matrix4x4[] bindposes)
    {
        Transform[] bones       = body.bones;
        Matrix4x4[] bodyBind    = bodyMesh.bindposes;
        Matrix4x4   bodyToWorld = body.transform.localToWorldMatrix;
        Matrix4x4   worldToBody = body.transform.worldToLocalMatrix;

        Matrix4x4[] skinning = new Matrix4x4[bones.Length];
        bindposes = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            skinning[i]  = worldToBody * bones[i].localToWorldMatrix * bodyBind[i];
            bindposes[i] = bones[i].worldToLocalMatrix * bodyToWorld;
        }

        Vector3[] vertices = bodyMesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3    source = vertices[i];
            BoneWeight weight = weights[i];
            vertices[i] = skinning[weight.boneIndex0].MultiplyPoint3x4(source) * weight.weight0
                        + skinning[weight.boneIndex1].MultiplyPoint3x4(source) * weight.weight1
                        + skinning[weight.boneIndex2].MultiplyPoint3x4(source) * weight.weight2
                        + skinning[weight.boneIndex3].MultiplyPoint3x4(source) * weight.weight3;
        }

        Mesh posed = Object.Instantiate(bodyMesh);
        posed.vertices = vertices;
        posed.RecalculateBounds();
        return posed;
    }

    // 읽을 수 있는 메쉬 — 읽기 꺼진 메쉬는 메모리 복사본만 켬 (원본 에셋은 그대로)
    public static Mesh GetReadable(Mesh mesh, out bool isCopy)
    {
        isCopy = !mesh.isReadable;
        if (!isCopy) return mesh;

        Mesh copy = Object.Instantiate(mesh);
        SerializedObject serialized = new SerializedObject(copy);
        serialized.FindProperty("m_IsReadable").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return copy;
    }

    // 이름으로 몸의 뼈 번호 찾기 — 없으면 -1
    private static int FindBone(SkinnedMeshRenderer body, string boneName)
    {
        if (string.IsNullOrEmpty(boneName)) return -1;

        Transform[] bones = body.bones;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null && bones[i].name == boneName) return i;
        return -1;
    }

    // 같은 위치의 정점 묶기 — 정점별 묶음 번호 반환, groupFirst는 묶음별 첫 정점
    public static int[] WeldVertices(Vector3[] vertices, out int[] groupFirst)
    {
        int[] groupOf = new int[vertices.Length];
        List<int> firsts = new List<int>();
        Dictionary<long, int> groups = new Dictionary<long, int>(vertices.Length);

        for (int i = 0; i < vertices.Length; i++)
        {
            long key = PackKey(Mathf.RoundToInt(vertices[i].x * WeldPrecision), Mathf.RoundToInt(vertices[i].y * WeldPrecision), Mathf.RoundToInt(vertices[i].z * WeldPrecision));
            if (!groups.TryGetValue(key, out int group))
            {
                group = firsts.Count;
                groups[key] = group;
                firsts.Add(i);
            }
            groupOf[i] = group;
        }

        groupFirst = firsts.ToArray();
        return groupOf;
    }

    // 칸 좌표 → 하나의 키
    public static long PackKey(int x, int y, int z)
    {
        return ((x + GridOffset) << 42) | ((y + GridOffset) << 21) | (z + GridOffset);
    }

    // 묶음마다 가장 가까운 몸 표면의 웨이트 복사 — 취소하면 false
    private static bool CopyNearestWeights(Vector3[] vertices, int[] groupFirst, Mesh bodyMesh, BoneWeight[] bodyWeights, int boneCount, int[] boneIndices, float[] boneValues)
    {
        Vector3[] bodyVertices  = bodyMesh.vertices;
        int[]     bodyTriangles = bodyMesh.triangles;
        Bounds    bounds        = bodyMesh.bounds;
        Dictionary<long, List<int>> grid = BuildGrid(bodyVertices, bodyTriangles);

        int[]     visited = new int[bodyTriangles.Length / 3]; // 이번 정점에서 이미 본 삼각형
        float[]   sum     = new float[boneCount];
        List<int> touched = new List<int>(12);

        for (int g = 0; g < groupFirst.Length; g++)
        {
            if (g % ProgressStep == 0
                && EditorUtility.DisplayCancelableProgressBar("옷 웨이트 복사", $"{g} / {groupFirst.Length}", (float)g / groupFirst.Length))
                return false;

            Vector3 point = vertices[groupFirst[g]];
            FindClosest(point, bounds, grid, bodyVertices, bodyTriangles, visited, g + 1, out int triangle, out Vector3 barycentric);

            AddWeight(sum, touched, bodyWeights[bodyTriangles[triangle * 3]],     barycentric.x);
            AddWeight(sum, touched, bodyWeights[bodyTriangles[triangle * 3 + 1]], barycentric.y);
            AddWeight(sum, touched, bodyWeights[bodyTriangles[triangle * 3 + 2]], barycentric.z);
            WriteTopWeights(sum, touched, g, boneIndices, boneValues);
        }
        return true;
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
    public static void FindClosest(Vector3 point, Bounds bounds, Dictionary<long, List<int>> grid, Vector3[] vertices, int[] triangles, int[] visited, int stamp, out int triangle, out Vector3 barycentric)
    {
        triangle    = -1;
        barycentric = Vector3.zero;
        float bestSqr = float.MaxValue;

        int cx = ToCell(point.x), cy = ToCell(point.y), cz = ToCell(point.z);
        int maxRing = Mathf.CeilToInt((Mathf.Sqrt(bounds.SqrDistance(point)) + bounds.size.magnitude) / CellSize) + 1;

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

            float reach = ring * CellSize; // 이 거리 안은 전부 확인함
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

    // 뼈별 합계에 웨이트 더하기
    private static void AddWeight(float[] sum, List<int> touched, BoneWeight weight, float factor)
    {
        AddBone(sum, touched, weight.boneIndex0, weight.weight0 * factor);
        AddBone(sum, touched, weight.boneIndex1, weight.weight1 * factor);
        AddBone(sum, touched, weight.boneIndex2, weight.weight2 * factor);
        AddBone(sum, touched, weight.boneIndex3, weight.weight3 * factor);
    }

    // 뼈 하나 더하기
    private static void AddBone(float[] sum, List<int> touched, int bone, float value)
    {
        if (value <= 0f) return;
        if (sum[bone] <= 0f) touched.Add(bone);
        sum[bone] += value;
    }

    // 합계에서 큰 순서로 4개만 저장 · 합 1로 맞춤
    private static void WriteTopWeights(float[] sum, List<int> touched, int group, int[] boneIndices, float[] boneValues)
    {
        touched.Sort((a, b) => sum[b].CompareTo(sum[a]));

        int   count = Mathf.Min(4, touched.Count);
        float total = 0f;
        for (int i = 0; i < count; i++) total += sum[touched[i]];

        for (int i = 0; i < 4; i++)
        {
            boneIndices[group * 4 + i] = i < count ? touched[i] : 0;
            boneValues[group * 4 + i]  = i < count ? sum[touched[i]] / total : 0f;
        }

        foreach (int bone in touched) sum[bone] = 0f;
        touched.Clear();
    }

    // 이웃 정점과 웨이트를 섞어 옷이 찢어지지 않게 함 (count = 섞는 횟수)
    public static void SmoothWeights(int[] groupOf, int groupCount, int[] triangles, int boneCount, int[] boneIndices, float[] boneValues, int count = SmoothCount)
    {
        List<int>[] neighbors = new List<int>[groupCount];
        for (int g = 0; g < groupCount; g++) neighbors[g] = new List<int>(6);
        for (int t = 0; t < triangles.Length; t += 3)
        {
            int a = groupOf[triangles[t]], b = groupOf[triangles[t + 1]], c = groupOf[triangles[t + 2]];
            AddNeighbor(neighbors, a, b);
            AddNeighbor(neighbors, b, c);
            AddNeighbor(neighbors, c, a);
        }

        int[]     nextIndices = new int[boneIndices.Length];
        float[]   nextValues  = new float[boneValues.Length];
        float[]   sum         = new float[boneCount];
        List<int> touched     = new List<int>(16);

        for (int pass = 0; pass < count; pass++)
        {
            for (int g = 0; g < groupCount; g++)
            {
                List<int> around = neighbors[g];
                float selfShare     = around.Count > 0 ? 1f - SmoothBlend : 1f;
                float neighborShare = around.Count > 0 ? SmoothBlend / around.Count : 0f;

                AddGroup(sum, touched, g, boneIndices, boneValues, selfShare);
                foreach (int other in around) AddGroup(sum, touched, other, boneIndices, boneValues, neighborShare);
                WriteTopWeights(sum, touched, g, nextIndices, nextValues);
            }

            System.Array.Copy(nextIndices, boneIndices, boneIndices.Length);
            System.Array.Copy(nextValues, boneValues, boneValues.Length);
        }
    }

    // 이웃 등록 — 양쪽으로, 중복 없이
    public static void AddNeighbor(List<int>[] neighbors, int a, int b)
    {
        if (a == b || neighbors[a].Contains(b)) return;

        neighbors[a].Add(b);
        neighbors[b].Add(a);
    }

    // 묶음 하나의 웨이트를 비율만큼 더하기
    private static void AddGroup(float[] sum, List<int> touched, int group, int[] boneIndices, float[] boneValues, float share)
    {
        for (int i = 0; i < 4; i++)
            AddBone(sum, touched, boneIndices[group * 4 + i], boneValues[group * 4 + i] * share);
    }

    // 몸 공간의 정점 · 웨이트로 입는 메쉬 생성
    public static Mesh CreateMesh(Mesh source, Matrix4x4[] bindposes, Vector3[] vertices, Matrix4x4 clothToBody, int[] groupOf, int[] boneIndices, float[] boneValues)
    {
        Mesh mesh = new Mesh { name = source.name + "_Worn" };
        mesh.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices    = vertices;

        bool isMirrored = clothToBody.determinant < 0f; // 음수 스케일이면 면 방향을 뒤집음

        Matrix4x4 normalMatrix = clothToBody.inverse.transpose;
        Vector3[] normals = source.normals;
        for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
        if (normals.Length > 0) mesh.normals = normals;

        Vector4[] tangents = source.tangents;
        for (int i = 0; i < tangents.Length; i++)
        {
            Vector3 direction = clothToBody.MultiplyVector(tangents[i]).normalized;
            tangents[i] = new Vector4(direction.x, direction.y, direction.z, isMirrored ? -tangents[i].w : tangents[i].w);
        }
        if (tangents.Length > 0) mesh.tangents = tangents;

        if (source.uv.Length > 0)       mesh.uv       = source.uv;
        if (source.uv2.Length > 0)      mesh.uv2      = source.uv2;
        if (source.colors32.Length > 0) mesh.colors32 = source.colors32;

        mesh.subMeshCount = source.subMeshCount;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            int[] triangles = source.GetTriangles(s);
            if (isMirrored)
                for (int t = 0; t < triangles.Length; t += 3)
                    (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
            mesh.SetTriangles(triangles, s, false);
        }

        BoneWeight[] weights = new BoneWeight[vertices.Length];
        for (int i = 0; i < weights.Length; i++)
        {
            int g = groupOf[i] * 4;
            weights[i] = new BoneWeight
            {
                boneIndex0 = boneIndices[g],     weight0 = boneValues[g],
                boneIndex1 = boneIndices[g + 1], weight1 = boneValues[g + 1],
                boneIndex2 = boneIndices[g + 2], weight2 = boneValues[g + 2],
                boneIndex3 = boneIndices[g + 3], weight3 = boneValues[g + 3],
            };
        }
        mesh.boneWeights = weights;
        mesh.bindposes   = bindposes;

        if (normals.Length == 0) mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
