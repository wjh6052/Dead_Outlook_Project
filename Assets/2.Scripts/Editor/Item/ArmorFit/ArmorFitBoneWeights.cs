using System.Collections.Generic;
using UnityEngine;

// 본이 속한 구역 — 다른 구역의 본끼리는 웨이트를 섞지 않음
public enum EArmorFitChain
{
    Body,     // 몸통 · 다리 · 발
    LeftArm,  // 왼팔
    RightArm, // 오른팔
    LeftLeg,  // 왼다리 (신발만)
    RightLeg, // 오른다리 (신발만)
}

// 맞춘 본으로 옷 웨이트 생성 — 캡슐 · 박스 안의 정점만 그 본을 따름
public static class ArmorFitBoneWeights
{
    private const float MinSqrDistance = 0.000001f; // 본 위의 정점에서 0으로 나누지 않기 위한 값
    private const int   MaxInfluence   = 4;         // 정점당 최대 본 수
    private const float ArmSeedRatio   = 0.45f;     // 팔이 몸통 거리의 이 비율보다 가까우면 소매로 확정
    private const float BodySeedRatio  = 0.9f;      // 몸통이 팔 거리의 이 비율보다 가까우면 몸통으로 확정
    private const float ReachPercent   = 0.95f;     // 자동 캡슐 범위에 들어갈 정점 비율
    private const float BoxPercent     = 0.995f;    // 자동 박스의 축마다 들어갈 정점 비율 (세 축을 합쳐 약 98%)
    private const float ReachMargin    = 1.02f;     // 자동 범위 여유
    private const float MinReach       = 0.02f;     // 자동 범위 최소 반지름 (m)
    private const float MinHalfLength  = 0.005f;    // 길이가 없는 박스의 최소 반 길이 (m)
    private const float OtherChainBias = 0.5f;      // 표면으로 이어진 구역이 아닌 범위의 깊이 비율
    private const float ShoulderBlend  = 0.08f;     // 어깨 관절에서 이 거리 안만 clavicle · upperarm을 섞음 (m)
    private const int   MinSmoothCount = 3;         // 부드러움 0일 때 이웃과 섞는 횟수
    private const int   MaxSmoothCount = 9;         // 부드러움 1일 때 이웃과 섞는 횟수

    // 본 구간 하나 — 몸 메쉬 공간
    public struct FBoneSegment
    {
        public int            BoneIndex;     // 몸 메쉬의 뼈 번호
        public Vector3        Start;         // 범위 시작 (늘린 길이 포함)
        public Vector3        End;           // 범위 끝 (늘린 길이 포함)
        public Vector3        Joint;         // 실제 관절 위치 (범위를 늘려도 그대로)
        public EArmorFitChain Chain;         // 본이 속한 구역
        public EArmorFitShape Shape;         // 범위 모양
        public float          Radius;        // 캡슐 반지름 (m)
        public Vector3        RadiusProfile; // 축의 1/6 · 1/2 · 5/6 지점 반지름 배율
        public bool           UseLimbProfile; // 팔다리 단면의 굵기를 측정할지
        public bool           UseBoxCenter;  // 몸통 단면의 중심을 측정할지
        public Vector3        Up;            // 박스 높이 방향 (본 방향)
        public Vector3        Right;         // 박스 가로 방향
        public Vector3        Forward;       // 박스 깊이 방향 (캐릭터 앞)
        public float          HalfWidth;     // 박스 가로의 절반 (m)
        public float          HalfDepth;     // 박스 깊이의 절반 (m)
        public int            ShoulderGroup; // 어깨 묶음 — 같은 번호면 구역이 달라도 섞음 (0 = 없음)
        public bool           IsExtra;       // 본에 더 붙인 박스 — 자동 계산 제외
        public float          Offset;        // 이 본을 따르는 옷을 본에서 밀어낼 거리 (m), 음수면 당김
        public Vector3        BoneEnd;       // 실제 본 선의 끝 (Joint → BoneEnd, 늘린 길이 제외)
    }

    // 자동 계산한 범위 하나
    public struct FReach
    {
        public float Radius;      // 캡슐 반지름 (m)
        public Vector3 RadiusProfile; // 기준 반지름에 곱할 단면별 배율
        public Vector2 BoxCenterOffset; // 관절에서 박스 중심축까지 가로 · 앞 방향 거리 (m)
        public float Width;       // 박스 가로 (m)
        public float Depth;       // 박스 깊이 (m)
        public float StartExtend; // 박스를 본 시작 쪽으로 늘린 길이 (m)
        public float EndExtend;   // 박스를 본 끝 쪽으로 늘린 길이 (m)
    }


    #region 입는 메쉬

    // 몸의 웨이트로 부위를 분리해서 모자에 다리나 팔 정점이 들어가는 일을 피한다.
    public static FReach[] MeasureBody(Vector3[] vertices, BoneWeight[] weights, List<FBoneSegment> segments, bool wrist)
    {
        var result = new FReach[segments.Count];
        int vertexCount = Mathf.Min(vertices.Length, weights.Length);
        for (int i = 0; i < segments.Count; i++)
        {
            FBoneSegment part = segments[i];
            var owned = new List<int>();
            for (int v = 0; v < vertexCount; v++)
                if (weights[v].boneIndex0 == part.BoneIndex && weights[v].weight0 > 0f &&
                    (!wrist || Mathf.Abs(Vector3.Dot(vertices[v] - part.Start, part.Up)) < 0.04f)) owned.Add(v);
            if (owned.Count < 4)
                result[i] = new FReach { Radius = Mathf.Max(0.025f, part.Radius), Width = part.HalfWidth * 2f, Depth = part.HalfDepth * 2f };
            else if (part.Shape == EArmorFitShape.Box)
                result[i] = CalculateBoxReach(vertices, owned, part);
            else
                result[i] = CalculateCapsuleReach(vertices, owned, part);
        }
        return result;
    }

    private static void FitToVolumes(Vector3[] vertices, int[] groupOf, int[] indices, float[] weights, List<FBoneSegment> segments, EArmorType type)
    {
        var parts = new Dictionary<int, FBoneSegment>();
        var radii = new Dictionary<int, List<float>>();
        foreach (var part in segments)
        {
            if (part.IsExtra) continue;
            parts[part.BoneIndex] = part;
            radii[part.BoneIndex] = new List<float>();
        }
        var sampled = new bool[weights.Length / MaxInfluence];
        for (int v = 0; v < vertices.Length; v++)
        {
            int group = groupOf[v];
            if (sampled[group]) continue;
            sampled[group] = true;
            int bone = indices[group * MaxInfluence];
            if (!parts.TryGetValue(bone, out var part)) continue;
            Vector3 radial = vertices[v] - ClosestPointOnSegment(vertices[v], part.Start, part.End, out float t);
            float radius = radial.magnitude / (Mathf.Max(MinReach, part.Radius) * RadiusAt(part.RadiusProfile, t));
            if (part.Shape == EArmorFitShape.Box)
            {
                float x = Vector3.Dot(radial, part.Right) / Mathf.Max(MinReach, part.HalfWidth);
                float z = Vector3.Dot(radial, part.Forward) / Mathf.Max(MinReach, part.HalfDepth);
                radius = Mathf.Sqrt(x * x + z * z);
            }
            radii[bone].Add(radius);
        }
        float ease = type == EArmorType.Outer ? 1.12f : 1.05f;
        var scales = new Dictionary<int, float>();
        foreach (var pair in radii)
            scales[pair.Key] = pair.Value.Count < 4 ? 1f : Mathf.Clamp(ease / Mathf.Max(0.1f, Percentile(pair.Value, 0.7f)), 0.72f, 1.4f);
        for (int v = 0; v < vertices.Length; v++)
        {
            Vector3 shift = Vector3.zero;
            int start = groupOf[v] * MaxInfluence;
            for (int j = start; j < start + MaxInfluence && weights[j] > 0f; j++)
            {
                var part = parts[indices[j]];
                Vector3 radial = vertices[v] - ClosestPointOnSegment(vertices[v], part.Start, part.End, out _);
                if (part.Shape == EArmorFitShape.Box) radial = Vector3.ProjectOnPlane(radial, part.Up);
                shift += radial * ((scales[indices[j]] - 1f) * weights[j]);
            }
            vertices[v] += shift;
        }
    }

    // 입는 메쉬 만들기 — 실패하면 null (smoothness: 범위가 겹치는 곳을 섞는 정도 0 ~ 1)
    public static Mesh Build(Mesh cloth, Matrix4x4 clothToBody, int boneCount, List<FBoneSegment> segments, Matrix4x4[] bindposes, float smoothness, out string error, EArmorType type = EArmorType.Top)
    {
        error = "";
        if (segments.Count == 0)
        {
            error = "맞출 본이 없습니다";
            return null;
        }

        Mesh clothMesh = ArmorWeightBuilder.GetReadable(cloth, out bool isCopy);
        try
        {
            ComputeWeights(clothMesh, clothToBody, boneCount, segments, smoothness, out Vector3[] vertices, out int[] groupOf, out int[] boneIndices, out float[] boneValues);
            FitToVolumes(vertices, groupOf, boneIndices, boneValues, segments, type);
            return ArmorWeightBuilder.CreateMesh(clothMesh, bindposes, vertices, clothToBody, groupOf, boneIndices, boneValues);
        }
        finally
        {
            if (isCopy) Object.DestroyImmediate(clothMesh);
        }
    }

    // 간격 미리보기 — 본 저장과 같은 웨이트로 간격만 적용한 옷 정점 (옷 메쉬 기준), 간격이 없으면 null
    public static Vector3[] BuildOffsetPreview(Mesh cloth, Matrix4x4 clothToBody, int boneCount, List<FBoneSegment> segments, float smoothness)
    {
        if (!segments.Exists(segment => !segment.IsExtra && Mathf.Abs(segment.Offset) > 0f)) return null;

        Mesh clothMesh = ArmorWeightBuilder.GetReadable(cloth, out bool isCopy);
        try
        {
            ComputeWeights(clothMesh, clothToBody, boneCount, segments, smoothness, out Vector3[] vertices, out _, out _, out _);
            Matrix4x4 bodyToCloth = clothToBody.inverse;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = bodyToCloth.MultiplyPoint3x4(vertices[i]);
            return vertices;
        }
        finally
        {
            if (isCopy) Object.DestroyImmediate(clothMesh);
        }
    }

    // 웨이트 계산 — 범위 · 구역 · 이웃 섞기 · 범위 정리 후 간격 적용 (정점은 몸 메쉬 공간)
    private static void ComputeWeights(Mesh clothMesh, Matrix4x4 clothToBody, int boneCount, List<FBoneSegment> segments, float smoothness,
                                       out Vector3[] vertices, out int[] groupOf, out int[] boneIndices, out float[] boneValues)
    {
        vertices = clothMesh.vertices;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = clothToBody.MultiplyPoint3x4(vertices[i]);

        int[] triangles = clothMesh.triangles;
        groupOf     = ArmorWeightBuilder.WeldVertices(vertices, out int[] groupFirst); // UV 이음매의 정점은 같은 웨이트
        boneIndices = new int[groupFirst.Length * MaxInfluence];
        boneValues  = new float[groupFirst.Length * MaxInfluence];
        bool[] isInside = new bool[groupFirst.Length];
        smoothness = Mathf.Clamp01(smoothness);

        EArmorFitChain[] chains = FindChains(vertices, groupOf, groupFirst, triangles, segments);
        for (int g = 0; g < groupFirst.Length; g++)
            isInside[g] = WriteRangeBones(vertices[groupFirst[g]], segments, chains[g], g, boneIndices, boneValues, smoothness);

        ArmorWeightBuilder.SmoothWeights(groupOf, groupFirst.Length, triangles, boneCount, boneIndices, boneValues, Mathf.RoundToInt(Mathf.Lerp(MinSmoothCount, MaxSmoothCount, smoothness)));
        ClampToRanges(vertices, groupFirst, chains, isInside, segments, boneIndices, boneValues, smoothness);
        ApplyOffsets(vertices, groupOf, groupFirst, segments, boneIndices, boneValues);
    }

    // 범위 안의 본 최대 4개 저장 — 가장 깊은 범위의 구역만 섞음 (표면으로 이어진 구역 우선), 범위 밖이면 false
    // smoothness 0: 깊이 ÷ 거리⁴ (본에 가까운 쪽으로 빠르게 쏠림), 1: 깊이의 부드러운 곡선만 (겹친 구간 전체에서 천천히 넘어감)
    private static bool WriteRangeBones(Vector3 point, List<FBoneSegment> segments, EArmorFitChain surfaceChain, int group, int[] boneIndices, float[] boneValues, float smoothness)
    {
        int   deepest      = -1;
        float deepestDepth = 0f;
        for (int s = 0; s < segments.Count; s++)
        {
            float depth = GetDepth(point, segments[s]);
            if (segments[s].Chain != surfaceChain) depth *= OtherChainBias;
            if (depth <= deepestDepth) continue;

            deepestDepth = depth;
            deepest      = s;
        }
        bool inside = deepest >= 0;
        float nearestGap = float.MaxValue;
        if (!inside)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                float gap = SurfaceGap(point, segments[i]);
                if (gap >= nearestGap) continue;
                nearestGap = gap;
                deepest = i;
            }
        }

        FBoneSegment winner = segments[deepest];
        float distancePower = 2f * (1f - smoothness); // 거리 제곱의 지수 — 0이면 거리를 보지 않음
        int   start = group * MaxInfluence;
        int   count = 0;
        float total = 0f;

        foreach (FBoneSegment segment in segments)
        {
            if (segment.Chain != winner.Chain && !CanBlendShoulder(point, segment, winner)) continue;

            float depth = inside ? GetDepth(point, segment)
                                 : Mathf.Clamp01(1f - (SurfaceGap(point, segment) - nearestGap) / Mathf.Lerp(0.025f, 0.08f, smoothness));
            if (depth <= 0f) continue;

            float sqr   = SqrDistanceToSegment(point, segment.Start, segment.End) + MinSqrDistance;
            float curve = Mathf.Lerp(depth, depth * depth * (3f - 2f * depth), smoothness); // 부드러울수록 테두리 · 중심에서 완만한 곡선
            float score = curve / Mathf.Pow(sqr, distancePower); // 테두리에서 0이 되어 범위 밖으로 끊기지 않음

            // 범위가 여러 개인 본은 가장 큰 값 하나만
            int same = -1;
            for (int i = 0; i < count; i++)
                if (boneIndices[start + i] == segment.BoneIndex) same = i;
            if (same >= 0)
            {
                if (boneValues[start + same] >= score) continue;

                for (int i = same; i < count - 1; i++)
                {
                    boneValues[start + i]  = boneValues[start + i + 1];
                    boneIndices[start + i] = boneIndices[start + i + 1];
                }
                count--;
                boneValues[start + count] = 0f;
            }

            int slot = count;
            while (slot > 0 && boneValues[start + slot - 1] < score) slot--;
            if (slot >= MaxInfluence) continue;

            for (int i = Mathf.Min(count, MaxInfluence - 1); i > slot; i--)
            {
                boneValues[start + i]  = boneValues[start + i - 1];
                boneIndices[start + i] = boneIndices[start + i - 1];
            }
            boneValues[start + slot]  = score;
            boneIndices[start + slot] = segment.BoneIndex;
            count = Mathf.Min(count + 1, MaxInfluence);
        }

        for (int i = 0; i < count; i++) total += boneValues[start + i];
        for (int i = 0; i < count; i++) boneValues[start + i] /= total;
        return inside;
    }

    // 콜라이더 밖에서도 가까운 관절들의 표면 거리로 연속적인 가중치를 준다.
    private static float SurfaceGap(Vector3 point, FBoneSegment part)
    {
        if (part.Shape != EArmorFitShape.Box)
        {
            Vector3 axisPoint = ClosestPointOnSegment(point, part.Start, part.End, out float t);
            return Mathf.Max(0f, Vector3.Distance(point, axisPoint) - part.Radius * RadiusAt(part.RadiusProfile, t));
        }
        Vector3 relative = point - (part.Start + part.End) * 0.5f;
        float x = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(relative, part.Right)) - part.HalfWidth);
        float y = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(relative, part.Up)) - Vector3.Distance(part.Start, part.End) * 0.5f);
        float z = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(relative, part.Forward)) - part.HalfDepth);
        return Mathf.Sqrt(x*x + y*y + z*z);
    }

    // 표면을 따라 섞은 뒤, 범위 안의 정점에서 그 범위에 없는 본은 제거
    private static void ClampToRanges(Vector3[] vertices, int[] groupFirst, EArmorFitChain[] chains, bool[] isInside, List<FBoneSegment> segments, int[] boneIndices, float[] boneValues, float smoothness)
    {
        Dictionary<int, List<FBoneSegment>> segmentsOfBone = new Dictionary<int, List<FBoneSegment>>(segments.Count);
        foreach (FBoneSegment segment in segments)
        {
            if (!segmentsOfBone.TryGetValue(segment.BoneIndex, out List<FBoneSegment> list)) segmentsOfBone[segment.BoneIndex] = list = new List<FBoneSegment>(1);
            list.Add(segment);
        }

        for (int g = 0; g < groupFirst.Length; g++)
        {
            if (!isInside[g]) continue;

            Vector3 point = vertices[groupFirst[g]];
            int     start = g * MaxInfluence;
            float   total = 0f;
            for (int i = 0; i < MaxInfluence; i++)
            {
                if (boneValues[start + i] <= 0f) continue;

                if (segmentsOfBone.TryGetValue(boneIndices[start + i], out List<FBoneSegment> list) && list.Exists(segment => GetDepth(point, segment) > 0f))
                {
                    total += boneValues[start + i];
                    continue;
                }
                boneValues[start + i]  = 0f;
                boneIndices[start + i] = 0;
            }

            if (total <= 0f)
            {
                for (int i = 0; i < MaxInfluence; i++) boneValues[start + i] = 0f;
                WriteRangeBones(point, segments, chains[g], g, boneIndices, boneValues, smoothness);
                continue;
            }

            for (int i = 0; i < MaxInfluence; i++) boneValues[start + i] /= total;
            SortInfluence(start, boneIndices, boneValues);
        }
    }

    // 본별 간격 — 정점을 따르는 본의 축에서 수직으로 웨이트만큼 밀기 (음수면 당김, 축을 넘어가지 않게)
    private static void ApplyOffsets(Vector3[] vertices, int[] groupOf, int[] groupFirst, List<FBoneSegment> segments, int[] boneIndices, float[] boneValues)
    {
        Dictionary<int, FBoneSegment> lineOfBone = new Dictionary<int, FBoneSegment>();
        foreach (FBoneSegment segment in segments)
            if (!segment.IsExtra && Mathf.Abs(segment.Offset) > 0f) lineOfBone[segment.BoneIndex] = segment;
        if (lineOfBone.Count == 0) return;

        Vector3[] moves = new Vector3[groupFirst.Length];
        for (int g = 0; g < groupFirst.Length; g++)
        {
            Vector3 point = vertices[groupFirst[g]];
            for (int i = 0; i < MaxInfluence; i++)
            {
                float weight = boneValues[g * MaxInfluence + i];
                if (weight <= 0f || !lineOfBone.TryGetValue(boneIndices[g * MaxInfluence + i], out FBoneSegment segment)) continue;

                Vector3 away     = point - ClosestPointOnSegment(point, segment.Joint, segment.BoneEnd, out _);
                float   distance = away.magnitude;
                if (distance < 0.0001f) continue; // 본 위의 정점은 방향을 알 수 없음

                float amount = Mathf.Max(segment.Offset, -distance * 0.9f); // 당겨도 본 축을 넘지 않게
                moves[g] += away / distance * (amount * weight);
            }
        }

        for (int v = 0; v < vertices.Length; v++) vertices[v] += moves[groupOf[v]];
    }

    // 선분에서 점과 가장 가까운 위치
    private static Vector3 ClosestPointOnSegment(Vector3 point, Vector3 start, Vector3 end, out float ratio)
    {
        Vector3 line   = end - start;
        float   length = line.sqrMagnitude;
        ratio = length > 0f ? Mathf.Clamp01(Vector3.Dot(point - start, line) / length) : 0f;
        return start + line * ratio;
    }

    // 정점 하나의 본을 웨이트 큰 순서로
    private static void SortInfluence(int start, int[] boneIndices, float[] boneValues)
    {
        for (int a = 1; a < MaxInfluence; a++)
        {
            for (int b = a; b > 0 && boneValues[start + b] > boneValues[start + b - 1]; b--)
            {
                (boneValues[start + b], boneValues[start + b - 1])   = (boneValues[start + b - 1], boneValues[start + b]);
                (boneIndices[start + b], boneIndices[start + b - 1]) = (boneIndices[start + b - 1], boneIndices[start + b]);
            }
        }
    }

    #endregion



    #region 범위 계산

    // 본별 자동 범위 — 캡슐은 정점의 95%가 들어가는 반지름, 박스는 축마다 98%가 들어가는 가로 · 깊이 · 높이
    public static FReach[] CalculateReach(Mesh cloth, Matrix4x4 clothToBody, List<FBoneSegment> segments)
    {
        FReach[] reaches = new FReach[segments.Count];
        for (int s = 0; s < reaches.Length; s++)
            reaches[s] = new FReach { Radius = MinReach, Width = MinReach * 2f, Depth = MinReach * 2f };
        if (segments.Count == 0) return reaches;

        Mesh clothMesh = ArmorWeightBuilder.GetReadable(cloth, out bool isCopy);
        try
        {
            Vector3[] vertices = clothMesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = clothToBody.MultiplyPoint3x4(vertices[i]);

            int[]            groupOf = ArmorWeightBuilder.WeldVertices(vertices, out int[] groupFirst);
            EArmorFitChain[] chains  = FindChains(vertices, groupOf, groupFirst, clothMesh.triangles, segments);

            List<int>[] owned = new List<int>[segments.Count];
            for (int s = 0; s < owned.Length; s++) owned[s] = new List<int>();

            for (int g = 0; g < groupFirst.Length; g++)
            {
                Vector3 point   = vertices[groupFirst[g]];
                int     best    = -1;
                float   bestSqr = float.MaxValue;
                for (int s = 0; s < segments.Count; s++)
                {
                    if (segments[s].IsExtra || segments[s].Chain != chains[g]) continue;

                    float sqr = SqrDistanceToSegment(point, segments[s].Start, segments[s].End);
                    if (sqr >= bestSqr) continue;

                    bestSqr = sqr;
                    best    = s;
                }
                if (best >= 0) owned[best].Add(groupFirst[g]);
            }

            for (int s = 0; s < segments.Count; s++)
            {
                if (owned[s].Count == 0) continue;
                reaches[s] = segments[s].Shape == EArmorFitShape.Box
                    ? CalculateBoxReach(vertices, owned[s], segments[s])
                    : CalculateCapsuleReach(vertices, owned[s], segments[s]);
            }
            return reaches;
        }
        finally
        {
            if (isCopy) Object.DestroyImmediate(clothMesh);
        }
    }

    // 캡슐 자동 반지름
    private static FReach CalculateCapsuleReach(Vector3[] vertices, List<int> owned, FBoneSegment segment)
    {
        List<float> distances = new List<float>(owned.Count);
        bool measureBands = segment.UseLimbProfile && (segment.End - segment.Start).sqrMagnitude > MinSqrDistance;
        var bands = measureBands ? new[] { new List<float>(), new List<float>(), new List<float>() } : null;
        foreach (int index in owned)
        {
            Vector3 point = vertices[index];
            Vector3 axisPoint = ClosestPointOnSegment(point, segment.Start, segment.End, out float t);
            float distance = Vector3.Distance(point, axisPoint);
            distances.Add(distance);
            if (measureBands) bands[Mathf.Min(2, (int)(t * 3f))].Add(distance);
        }

        var result = new FReach { Radius = Mathf.Max(MinReach, Percentile(distances, ReachPercent) * ReachMargin) };
        if (!measureBands) return result;

        Vector3 radii = Vector3.zero;
        for (int i = 0; i < bands.Length; i++)
            if (bands[i].Count >= 4) radii[i] = Mathf.Max(MinReach, Percentile(bands[i], ReachPercent) * ReachMargin);
        if (radii == Vector3.zero) return result;

        // 표본이 부족한 구간은 인접 단면에서 보간하고, 끝에서는 가장 가까운 굵기를 유지한다.
        if (radii.y == 0f) radii.y = radii.x > 0f && radii.z > 0f ? (radii.x + radii.z) * 0.5f : Mathf.Max(radii.x, radii.z);
        if (radii.x == 0f) radii.x = radii.y;
        if (radii.z == 0f) radii.z = radii.y;
        result.Radius = Mathf.Max(radii.x, Mathf.Max(radii.y, radii.z));
        result.RadiusProfile = radii / result.Radius;
        return result;
    }

    // 박스 자동 크기 — 가로 · 깊이와 본 양 끝 너머로 늘릴 길이
    private static FReach CalculateBoxReach(Vector3[] vertices, List<int> owned, FBoneSegment segment)
    {
        List<float> sides  = new List<float>(owned.Count);
        List<float> fronts = new List<float>(owned.Count);
        List<float> heights = new List<float>(owned.Count);
        Vector3 origin = segment.UseBoxCenter ? segment.Joint : segment.Start;
        foreach (int index in owned)
        {
            Vector3 offset = vertices[index] - origin;
            float side = Vector3.Dot(offset, segment.Right);
            float front = Vector3.Dot(offset, segment.Forward);
            sides.Add(segment.UseBoxCenter ? side : Mathf.Abs(side));
            fronts.Add(segment.UseBoxCenter ? front : Mathf.Abs(front));
            heights.Add(Vector3.Dot(vertices[index] - segment.Start, segment.Up));
        }

        float length = Vector3.Dot(segment.End - segment.Start, segment.Up);
        float low    = Percentile(heights, 1f - BoxPercent);
        float high   = Percentile(heights, BoxPercent);
        float sideMax = Percentile(sides, BoxPercent);
        float frontMax = Percentile(fronts, BoxPercent);
        float sideMin = segment.UseBoxCenter ? Percentile(sides, 1f - BoxPercent) : -sideMax;
        float frontMin = segment.UseBoxCenter ? Percentile(fronts, 1f - BoxPercent) : -frontMax;
        return new FReach
        {
            Width       = Mathf.Max(MinReach * 2f, (sideMax - sideMin) * ReachMargin),
            Depth       = Mathf.Max(MinReach * 2f, (frontMax - frontMin) * ReachMargin),
            BoxCenterOffset = new Vector2((sideMin + sideMax) * 0.5f, (frontMin + frontMax) * 0.5f),
            StartExtend = Mathf.Max(0f, -low * ReachMargin),
            EndExtend   = Mathf.Max(0f, (high - length) * ReachMargin),
        };
    }

    // 목록의 비율 위치 값 (정렬함)
    private static float Percentile(List<float> values, float ratio)
    {
        values.Sort();
        int index = Mathf.Clamp(Mathf.CeilToInt(values.Count * ratio) - 1, 0, values.Count - 1);
        return values[index];
    }

    // 어떤 범위에도 들어가지 않는 정점 — 옷 메쉬 기준 위치
    public static List<Vector3> FindOutside(Mesh cloth, Matrix4x4 clothToBody, List<FBoneSegment> segments)
    {
        List<Vector3> result = new List<Vector3>();
        Mesh clothMesh = ArmorWeightBuilder.GetReadable(cloth, out bool isCopy);
        try
        {
            Vector3[] source   = clothMesh.vertices;
            Vector3[] vertices = new Vector3[source.Length];
            for (int i = 0; i < source.Length; i++) vertices[i] = clothToBody.MultiplyPoint3x4(source[i]);

            ArmorWeightBuilder.WeldVertices(vertices, out int[] groupFirst);
            foreach (int first in groupFirst)
            {
                bool isInside = false;
                foreach (FBoneSegment segment in segments)
                {
                    if (GetDepth(vertices[first], segment) <= 0f) continue;

                    isInside = true;
                    break;
                }
                if (!isInside) result.Add(source[first]);
            }
            return result;
        }
        finally
        {
            if (isCopy) Object.DestroyImmediate(clothMesh);
        }
    }

    // 구역 나누기 — 확실한 정점을 먼저 정하고, 애매한 정점은 메쉬 표면으로 이어진 구역을 따름
    private static EArmorFitChain[] FindChains(Vector3[] vertices, int[] groupOf, int[] groupFirst, int[] triangles, List<FBoneSegment> segments)
    {
        int groupCount = groupFirst.Length;
        EArmorFitChain[] chains = new EArmorFitChain[groupCount];
        bool[]           isSet  = new bool[groupCount];
        Queue<int>       queue  = new Queue<int>();

        for (int g = 0; g < groupCount; g++)
        {
            Vector3 point = vertices[groupFirst[g]];
            float bodyDistance = float.MaxValue, armDistance = float.MaxValue;
            EArmorFitChain nearestArm = EArmorFitChain.LeftArm;

            foreach (FBoneSegment segment in segments)
            {
                float distance = Mathf.Sqrt(SqrDistanceToSegment(point, segment.Start, segment.End));
                if (segment.Chain == EArmorFitChain.Body) bodyDistance = Mathf.Min(bodyDistance, distance);
                else if (distance < armDistance)
                {
                    armDistance = distance;
                    nearestArm  = segment.Chain;
                }
            }

            if (armDistance < bodyDistance * ArmSeedRatio)      chains[g] = nearestArm;
            else if (bodyDistance < armDistance * BodySeedRatio) chains[g] = EArmorFitChain.Body;
            else continue;

            isSet[g] = true;
            queue.Enqueue(g);
        }

        List<int>[] neighbors = BuildNeighbors(groupOf, groupCount, triangles);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            foreach (int next in neighbors[current])
            {
                if (isSet[next]) continue;

                chains[next] = chains[current];
                isSet[next]  = true;
                queue.Enqueue(next);
            }
        }
        return chains; // 이어진 곳이 없는 조각은 몸통(기본값)
    }

    #endregion



    #region 공용 계산

    // 묶음별 이웃 목록
    private static List<int>[] BuildNeighbors(int[] groupOf, int groupCount, int[] triangles)
    {
        List<int>[] neighbors = new List<int>[groupCount];
        for (int g = 0; g < groupCount; g++) neighbors[g] = new List<int>(6);
        for (int t = 0; t < triangles.Length; t += 3)
        {
            int a = groupOf[triangles[t]], b = groupOf[triangles[t + 1]], c = groupOf[triangles[t + 2]];
            ArmorWeightBuilder.AddNeighbor(neighbors, a, b);
            ArmorWeightBuilder.AddNeighbor(neighbors, b, c);
            ArmorWeightBuilder.AddNeighbor(neighbors, c, a);
        }
        return neighbors;
    }

    // 범위 안 깊이 — 중심 1, 테두리 0, 밖이면 0
    private static float GetDepth(Vector3 point, FBoneSegment segment)
    {
        return Mathf.Clamp01(1f - GetNormalizedDistance(point, segment));
    }

    // 범위 크기로 나눈 거리 — 1 이하면 범위 안
    private static float GetNormalizedDistance(Vector3 point, FBoneSegment segment)
    {
        if (segment.Shape == EArmorFitShape.Box)
        {
            if (segment.HalfWidth <= 0f || segment.HalfDepth <= 0f) return float.MaxValue;

            Vector3 offset = point - segment.Start;
            float   length = Vector3.Dot(segment.End - segment.Start, segment.Up);
            float   half   = Mathf.Max(length * 0.5f, MinHalfLength);
            float   height = Mathf.Abs(Vector3.Dot(offset, segment.Up) - length * 0.5f) / half;
            float   side   = Mathf.Abs(Vector3.Dot(offset, segment.Right)) / segment.HalfWidth;
            float   front  = Mathf.Abs(Vector3.Dot(offset, segment.Forward)) / segment.HalfDepth;
            return Mathf.Max(height, side, front);
        }

        if (segment.Radius <= 0f) return float.MaxValue;
        Vector3 axisPoint = ClosestPointOnSegment(point, segment.Start, segment.End, out float t);
        return Vector3.Distance(point, axisPoint) / (segment.Radius * RadiusAt(segment.RadiusProfile, t));
    }

    // 세 단면 사이를 선형 보간하고 양 끝은 가장 가까운 단면을 유지한다. 기존 캡슐은 배율 1이다.
    public static float RadiusAt(Vector3 profile, float t)
    {
        if (profile.x <= 0f || profile.y <= 0f || profile.z <= 0f) return 1f;
        float band = t * 3f - 0.5f;
        return band <= 1f ? Mathf.Lerp(profile.x, profile.y, band) : Mathf.Lerp(profile.y, profile.z, band - 1f);
    }

    // 어깨 관절 근처에서 같은 쪽 clavicle과 upperarm을 섞을 수 있는지
    private static bool CanBlendShoulder(Vector3 point, FBoneSegment a, FBoneSegment b)
    {
        if (a.ShoulderGroup == 0 || a.ShoulderGroup != b.ShoulderGroup) return false;

        FBoneSegment arm = a.Chain != EArmorFitChain.Body ? a : b;
        return (point - arm.Joint).sqrMagnitude < ShoulderBlend * ShoulderBlend;
    }

    // 점과 선분 사이 거리의 제곱
    private static float SqrDistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
    {
        return (ClosestPointOnSegment(point, start, end, out _) - point).sqrMagnitude;
    }

    #endregion
}
