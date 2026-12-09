using UnityEngine;

// 콜라이더 표면 계산 — 모양 값만 써서 꺼진 콜라이더에도 동작
public static class ColliderSurface
{
    // point에서 가장 가까운 표면 지점 — 안쪽 점은 가까운 겉면으로 밀어냄, distance는 안쪽이면 음수
    public static Vector3 GetSurfacePoint(Collider col, Vector3 point, out float distance)
    {
        switch (col)
        {
            case SphereCollider sphere:   return GetSphereSurface(sphere, point, out distance);
            case CapsuleCollider capsule: return GetCapsuleSurface(capsule, point, out distance);
            case BoxCollider box:         return GetBoxSurface(box, point, out distance);
            default:
                Vector3 closest = col.ClosestPoint(point); // 그 밖의 모양은 Unity 계산 (켜진 콜라이더만)
                distance = Vector3.Distance(closest, point);
                return closest;
        }
    }

    private static Vector3 GetSphereSurface(SphereCollider sphere, Vector3 point, out float distance)
    {
        Transform t      = sphere.transform;
        Vector3   scale  = Abs(t.lossyScale);
        Vector3   center = t.TransformPoint(sphere.center);
        float     radius = sphere.radius * Mathf.Max(scale.x, scale.y, scale.z);
        return GetRoundSurface(center, radius, point, t.up, out distance);
    }

    private static Vector3 GetCapsuleSurface(CapsuleCollider capsule, Vector3 point, out float distance)
    {
        Transform t     = capsule.transform;
        Vector3   scale = Abs(t.lossyScale);
        int       dir   = capsule.direction; // 0 X · 1 Y · 2 Z

        Vector3 axis   = t.TransformDirection(dir == 0 ? Vector3.right : dir == 1 ? Vector3.up : Vector3.forward);
        Vector3 side   = t.TransformDirection(dir == 1 ? Vector3.forward : Vector3.up); // 점이 축 위일 때 밀어낼 방향
        float   radius = capsule.radius * (dir == 0 ? Mathf.Max(scale.y, scale.z) : dir == 1 ? Mathf.Max(scale.x, scale.z) : Mathf.Max(scale.x, scale.y));
        float   half   = Mathf.Max(0f, capsule.height * (dir == 0 ? scale.x : dir == 1 ? scale.y : scale.z) * 0.5f - radius); // 가운데서 반구 중심까지

        Vector3 center = t.TransformPoint(capsule.center);
        Vector3 core   = center + axis * Mathf.Clamp(Vector3.Dot(point - center, axis), -half, half); // 축 위 가장 가까운 점
        return GetRoundSurface(core, radius, point, side, out distance);
    }

    private static Vector3 GetBoxSurface(BoxCollider box, Vector3 point, out float distance)
    {
        Transform  t      = box.transform;
        Vector3    half   = Vector3.Scale(box.size * 0.5f, Abs(t.lossyScale)); // 월드 길이 반폭
        Vector3    center = t.TransformPoint(box.center);
        Quaternion rot    = t.rotation;
        Vector3    local  = Quaternion.Inverse(rot) * (point - center); // 박스 축 기준 (월드 길이)

        Vector3 clamped = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));
        bool isInside = Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        if (!isInside)
        {
            distance = (local - clamped).magnitude;
            return center + rot * clamped;
        }

        // 안쪽 — 가장 가까운 면으로
        float dx = half.x - Mathf.Abs(local.x);
        float dy = half.y - Mathf.Abs(local.y);
        float dz = half.z - Mathf.Abs(local.z);
        if (dx <= dy && dx <= dz) { clamped.x = local.x >= 0f ? half.x : -half.x; distance = -dx; }
        else if (dy <= dz)        { clamped.y = local.y >= 0f ? half.y : -half.y; distance = -dy; }
        else                      { clamped.z = local.z >= 0f ? half.z : -half.z; distance = -dz; }
        return center + rot * clamped;
    }

    // 중심에서 반지름만큼 떨어진 표면 — 점이 중심과 겹치면 fallbackDir 쪽
    private static Vector3 GetRoundSurface(Vector3 center, float radius, Vector3 point, Vector3 fallbackDir, out float distance)
    {
        Vector3 offset = point - center;
        float   length = offset.magnitude;
        distance = length - radius;
        return center + (length > 0.00001f ? offset / length : fallbackDir) * radius;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
