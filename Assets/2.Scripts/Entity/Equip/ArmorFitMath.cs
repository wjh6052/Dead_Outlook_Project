using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

// Burst 잡에서 쓰는 수학 함수 — Vector3 · Matrix4x4 · Mathf와 같은 순서로 계산해 잡으로 옮기기 전 결과와 맞춘다.
public static class ArmorFitMath
{
    private const float VectorEpsilon = 0.00001f;                      // Vector3.normalized가 0으로 보는 길이
    public const float  ZeroSqr       = VectorEpsilon * VectorEpsilon; // Vector3 == 가 같다고 보는 거리 제곱

    // Vector3.Dot
    public static float Dot(float3 a, float3 b)
    {
        return a.x * b.x + a.y * b.y + a.z * b.z;
    }

    // Vector3.sqrMagnitude
    public static float SqrMagnitude(float3 v)
    {
        return v.x * v.x + v.y * v.y + v.z * v.z;
    }

    // Vector3.magnitude
    public static float Magnitude(float3 v)
    {
        return math.sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
    }

    // Vector3.Distance
    public static float Distance(float3 a, float3 b)
    {
        float x = a.x - b.x, y = a.y - b.y, z = a.z - b.z;
        return math.sqrt(x * x + y * y + z * z);
    }

    // Vector3.Cross
    public static float3 Cross(float3 a, float3 b)
    {
        return new float3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    }

    // Vector3.normalized — 너무 짧으면 0
    public static float3 Normalize(float3 v)
    {
        float magnitude = Magnitude(v);
        return magnitude > VectorEpsilon ? v / magnitude : float3.zero;
    }

    // Vector3.Min
    public static float3 Min(float3 a, float3 b)
    {
        return new float3(a.x < b.x ? a.x : b.x, a.y < b.y ? a.y : b.y, a.z < b.z ? a.z : b.z);
    }

    // Vector3.Max
    public static float3 Max(float3 a, float3 b)
    {
        return new float3(a.x > b.x ? a.x : b.x, a.y > b.y ? a.y : b.y, a.z > b.z ? a.z : b.z);
    }

    // Vector3.ProjectOnPlane
    public static float3 ProjectOnPlane(float3 vector, float3 planeNormal)
    {
        float sqrMagnitude = Dot(planeNormal, planeNormal);
        if (sqrMagnitude <= 0f) return vector;
        float dot = Dot(vector, planeNormal);
        return new float3(vector.x - planeNormal.x * dot / sqrMagnitude,
                          vector.y - planeNormal.y * dot / sqrMagnitude,
                          vector.z - planeNormal.z * dot / sqrMagnitude);
    }

    // Vector3.ClampMagnitude
    public static float3 ClampMagnitude(float3 v, float maxLength)
    {
        float sqrMagnitude = SqrMagnitude(v);
        if (sqrMagnitude <= maxLength * maxLength) return v;
        float magnitude = math.sqrt(sqrMagnitude);
        return v / magnitude * maxLength;
    }

    // Vector3.Lerp
    public static float3 Lerp(float3 a, float3 b, float t)
    {
        t = Clamp01(t);
        return new float3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
    }

    // Mathf.Clamp01
    public static float Clamp01(float value)
    {
        return value < 0f ? 0f : value > 1f ? 1f : value;
    }

    // Mathf.InverseLerp
    public static float InverseLerp(float a, float b, float value)
    {
        return a != b ? Clamp01((value - a) / (b - a)) : 0f;
    }

    // Mathf.SmoothStep(0, 1, t)
    public static float SmoothStep01(float t)
    {
        t = Clamp01(t);
        return -2f * t * t * t + 3f * t * t;
    }

    // Matrix4x4.MultiplyPoint3x4
    public static float3 MultiplyPoint(in float4x4 m, float3 p)
    {
        return m.c0.xyz * p.x + m.c1.xyz * p.y + m.c2.xyz * p.z + m.c3.xyz;
    }

    // Matrix4x4.MultiplyVector
    public static float3 MultiplyVector(in float4x4 m, float3 v)
    {
        return m.c0.xyz * v.x + m.c1.xyz * v.y + m.c2.xyz * v.z;
    }

    // Matrix4x4.inverse.MultiplyVector — 방향만 되돌리므로 위 3x3만 뒤집는다 (뒤집을 수 없으면 0)
    public static float3 InverseMultiplyVector(in float4x4 m, float3 v)
    {
        float3 c0 = m.c0.xyz, c1 = m.c1.xyz, c2 = m.c2.xyz;
        float3 r0 = Cross(c1, c2), r1 = Cross(c2, c0), r2 = Cross(c0, c1);
        float determinant = Dot(c0, r0);
        if (determinant == 0f) return float3.zero;
        return new float3(Dot(r0, v), Dot(r1, v), Dot(r2, v)) / determinant;
    }

    // 뼈 가중치로 섞은 행렬
    public static float4x4 Blend(NativeArray<float4x4> values, in BoneWeight w)
    {
        if (w.weight0 <= 0f) return float4x4.identity;
        if (w.weight0 >= 0.99999f) return values[w.boneIndex0];
        float4x4 a = values[w.boneIndex0], b = values[w.boneIndex1];
        float4x4 c = values[w.boneIndex2], d = values[w.boneIndex3];
        return new float4x4(
            a.c0 * w.weight0 + b.c0 * w.weight1 + c.c0 * w.weight2 + d.c0 * w.weight3,
            a.c1 * w.weight0 + b.c1 * w.weight1 + c.c1 * w.weight2 + d.c1 * w.weight3,
            a.c2 * w.weight0 + b.c2 * w.weight1 + c.c2 * w.weight2 + d.c2 * w.weight3,
            a.c3 * w.weight0 + b.c3 * w.weight1 + c.c3 * w.weight2 + d.c3 * w.weight3);
    }

    // 가중치의 본 번호가 모두 본 목록 안인지
    public static bool InRange(in BoneWeight w, int boneCount)
    {
        return (uint)w.boneIndex0 < (uint)boneCount && (uint)w.boneIndex1 < (uint)boneCount
            && (uint)w.boneIndex2 < (uint)boneCount && (uint)w.boneIndex3 < (uint)boneCount;
    }

    // Quaternion.FromToRotation — 거의 같은 방향이면 회전 없음
    public static quaternion FromToRotation(float3 from, float3 to)
    {
        float fromLength = Magnitude(from), toLength = Magnitude(to);
        if (fromLength < VectorEpsilon || toLength < VectorEpsilon) return quaternion.identity;

        float3 a = from / fromLength, b = to / toLength;
        float cosine = Dot(a, b);
        if (cosine > 1f - 0.000001f) return quaternion.identity;
        if (cosine < -1f + 0.000001f) // 정반대 — 아무 수직 축으로 반 바퀴
        {
            float3 axis = math.abs(a.x) < 0.9f ? Cross(a, new float3(1f, 0f, 0f)) : Cross(a, new float3(0f, 1f, 0f));
            return new quaternion(new float4(math.normalize(axis), 0f));
        }
        return new quaternion(math.normalize(new float4(Cross(a, b), 1f + cosine)));
    }

    // Quaternion * Vector3
    public static float3 Rotate(quaternion rotation, float3 point)
    {
        float4 q = rotation.value;
        float x = q.x * 2f, y = q.y * 2f, z = q.z * 2f;
        float xx = q.x * x, yy = q.y * y, zz = q.z * z;
        float xy = q.x * y, xz = q.x * z, yz = q.y * z;
        float wx = q.w * x, wy = q.w * y, wz = q.w * z;
        return new float3(
            (1f - (yy + zz)) * point.x + (xy - wz) * point.y + (xz + wy) * point.z,
            (xy + wz) * point.x + (1f - (xx + zz)) * point.y + (yz - wx) * point.z,
            (xz - wy) * point.x + (yz + wx) * point.y + (1f - (xx + yy)) * point.z);
    }
}
