using System.Collections.Generic;
using UnityEngine;

// 같은 뼈에 걸리는 몸과 옷의 단면을 비교해 원본 옷의 바인드 자세에서 보정한다.
public static class ArmorBodyFit
{
    private static readonly HashSet<string> NoScaleBones = new HashSet<string> { "neck_01", "head" }; // 단면 크기를 맞추지 않고 위치만 따라갈 본 — 마네킹 목은 로봇 관절, 다른 몸은 머리가 별도 메쉬라 비율이 옷 크기 기준이 안 됨
    private const float SpreadRadius = 0.03f;  // 몸 안 정점을 옮긴 양이 주변 옷감에 퍼지는 반경 (m) — 겹친 옷감이 같이 올라가 층 순서 유지
    private const float SpreadCell   = 0.015f; // 퍼뜨릴 때 쓰는 칸 크기 (m)
    private const int   DetailSmoothCount  = 30;   // 주름 유지 — 맞춤 이동량을 이웃끼리 평균내는 횟수
    private const float DetailWeakStrength = 0.3f; // 주름 유지 세기 — 강한 본 목록에 없는 본 (골반 · 배 · 허리)
    private static readonly HashSet<string> DetailStrongBones = new HashSet<string> {
        "spine_03", "neck_01", "clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r",
        "hand_l", "hand_r", "thigh_l", "thigh_r", "calf_l", "calf_r" }; // 주름 유지 세기 1인 본 (가슴 위 · 어깨 · 팔꿈치 · 손목 · 무릎)

    private static readonly Dictionary<(Mesh, Mesh, Mesh, EArmorType), Mesh> Cache = new();

    private struct Section
    {
        public Vector3 Min, Max;
        public int Count;

        public void Add(Vector3 point)
        {
            if (Count++ == 0) { Min = Max = point; return; }
            Min = Vector3.Min(Min, point);
            Max = Vector3.Max(Max, point);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearCache()
    {
        foreach (Mesh mesh in Cache.Values)
            if (mesh != null) Object.Destroy(mesh);
        Cache.Clear();
    }

    public static Mesh Fit(Mesh garment, Transform[] bones, SkinnedMeshRenderer body, Mesh bodyMesh, EArmorType type, bool cache, Mesh referenceBody = null)
    {
        if (garment == null || bodyMesh == null || !garment.isReadable || !bodyMesh.isReadable) return garment;
        bool separateHead = false;
        if (type == EArmorType.Hat && body.transform.parent != null)
        {
            foreach (Transform part in body.transform.parent)
            {
                if (part == body.transform || !part.TryGetComponent(out SkinnedMeshRenderer head) ||
                    head.sharedMesh == null || !head.sharedMesh.isReadable) continue;
                string partName = head.sharedMesh.name.ToLowerInvariant();
                if ((!partName.Contains("face") && !partName.Contains("head")) || partName.Contains("hair")) continue;
                body = head;
                bodyMesh = head.sharedMesh;
                separateHead = true;
                break;
            }
        }
        var key = (garment, bodyMesh, referenceBody, type);
        if (cache && Cache.TryGetValue(key, out Mesh stored) && stored != null) return stored;

        Matrix4x4[] sourceBind = garment.bindposes;
        Matrix4x4[] targetBind = bodyMesh.bindposes;
        Transform[] bodyBones = body.bones;
        if (sourceBind.Length != bones.Length || targetBind.Length != bodyBones.Length) return garment;
        var targetIndices = new Dictionary<Transform, int>();
        for (int i = 0; i < bodyBones.Length; i++)
            if (bodyBones[i] != null) targetIndices[bodyBones[i]] = i;

        Vector3[] points = garment.vertices;
        BoneWeight[] weights = garment.boneWeights;
        if (points.Length == 0 || weights.Length != points.Length) return garment;
        Section[] clothSections = Measure(points, weights, sourceBind);
        Section[] skinSections = Measure(bodyMesh.vertices, bodyMesh.boneWeights, targetBind);
        // 저장할 때 WornBoneNames와 기준 몸의 bindposes는 같은 본 순서다.
        Section[] referenceSections = null;
        if (!separateHead && referenceBody != null && referenceBody.isReadable && referenceBody.bindposeCount == bones.Length)
            referenceSections = Measure(referenceBody.vertices, referenceBody.boneWeights, referenceBody.bindposes);
        var fittedBind = referenceSections == null ? null : (Matrix4x4[])sourceBind.Clone();
        var corrections = new Matrix4x4[bones.Length];
        var normals = new Matrix4x4[bones.Length];
        var toBody = new Matrix4x4[bones.Length];
        float ease = type == EArmorType.Outer ? 1.13f : type == EArmorType.Bottom ? 1.07f : 1.045f;
        for (int i = 0; i < bones.Length; i++)
        {
            corrections[i] = normals[i] = Matrix4x4.identity;
            if (bones[i] == null || !targetIndices.TryGetValue(bones[i], out int index))
            {
                if (clothSections[i].Count != 0) return garment;
                toBody[i] = Matrix4x4.identity;
                continue;
            }
            toBody[i] = targetBind[index].inverse * sourceBind[i];
            if (referenceSections != null)
            {
                Section reference = referenceSections[i], target = skinSections[index];
                Vector3 scaleRatio = Vector3.one;
                Vector3 translation = Vector3.zero;
                if (reference.Count >= 6 && target.Count >= 6)
                {
                    Vector3 span = reference.Max - reference.Min, targetSpan = target.Max - target.Min;
                    bool keepSize = NoScaleBones.Contains(bones[i].name) || type == EArmorType.Shoes; // 목 · 머리는 위치만 (신발은 마네킹 발이 작아 비율이 기준이 안 됨)
                    for (int axis = 0; axis < 3; axis++)
                        if (!keepSize && span[axis] > 0.0001f && targetSpan[axis] > 0.0001f)
                            scaleRatio[axis] = Mathf.Clamp(targetSpan[axis] / span[axis], 0.25f, 4f);
                    translation = (target.Min + target.Max - Vector3.Scale(reference.Min + reference.Max, scaleRatio)) * 0.5f;
                }
                corrections[i] = targetBind[index].inverse * Matrix4x4.TRS(translation, Quaternion.identity, scaleRatio) * sourceBind[i];
                normals[i] = corrections[i].inverse.transpose;
                fittedBind[i] = targetBind[index];
                continue;
            }
            Section cloth = clothSections[i], skin = skinSections[index];
            if (cloth.Count < 6 || skin.Count < 6) continue;
            // 본 로컬 X는 길이 축이다. 해당 부위를 충분히 덮는 옷에서만 길이를 맞춘다.
            Vector3 scale = Vector3.one;
            Vector3 offset = Vector3.zero;
            for (int axis = 0; axis <= 2; axis++)
            {
                float clothSpan = cloth.Max[axis] - cloth.Min[axis];
                float skinSpan = skin.Max[axis] - skin.Min[axis];
                if (skinSpan <= 0.00001f || clothSpan < skinSpan * 0.45f) continue; // 한 면만 덮는 장식
                bool length = axis == 0;
                if (length && (type == EArmorType.Hat || type == EArmorType.Wrist || clothSpan < skinSpan * 0.7f || clothSpan > skinSpan * 1.4f)) continue;
                float ratio = length ? Mathf.Clamp(skinSpan / clothSpan, 0.88f, 1.14f)
                                     : Mathf.Clamp(ease * skinSpan / clothSpan, 0.65f, 1.55f);
                float clothCenter = (cloth.Min[axis] + cloth.Max[axis]) * 0.5f;
                float skinCenter = (skin.Min[axis] + skin.Max[axis]) * 0.5f;
                scale[axis] = ratio;
                offset[axis] = Mathf.Clamp(skinCenter - clothCenter, -skinSpan * 0.16f, skinSpan * 0.16f) + clothCenter * (1f - ratio);
            }
            corrections[i] = sourceBind[i].inverse * Matrix4x4.TRS(offset, Quaternion.identity, scale) * sourceBind[i];
            normals[i] = corrections[i].inverse.transpose;
        }
        if (type == EArmorType.Shoes && referenceSections != null) // 신발은 발목 보정으로 한 덩어리 — 몸마다 발가락 · 종아리 관절 위치가 달라 부위별로 어긋나지 않게
        {
            int footLeft = -1, footRight = -1;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                if (bones[i].name == "foot_l") footLeft = i;
                else if (bones[i].name == "foot_r") footRight = i;
            }
            foreach (int foot in new[] { footLeft, footRight })
            {
                if (foot < 0 || !targetIndices.TryGetValue(bones[foot], out int footIndex)) continue;
                string side = bones[foot].name.Substring(bones[foot].name.Length - 2); // "_l" · "_r"
                int ball = System.Array.FindIndex(bones, bone => bone != null && bone.name == "ball" + side);
                int ballIndex = ball >= 0 && targetIndices.TryGetValue(bones[ball], out int found) ? found : -1;
                Section reference = MeasureFoot(referenceBody.vertices, referenceBody.boneWeights, referenceBody.bindposes, foot, ball);
                Section target    = MeasureFoot(bodyMesh.vertices, bodyMesh.boneWeights, targetBind, footIndex, ballIndex);
                if (reference.Count < 6 || target.Count < 6) continue;

                Section shoe = MeasureShoe(points, weights, sourceBind[foot], bones, side);
                if (shoe.Count < 6) continue;

                // 마네킹 발과 신발의 간격 유지 — 신발 크기에 발 크기 차이만큼 더함
                Vector3 shoeSpan = shoe.Max - shoe.Min;
                Vector3 sizeChange = (target.Max - target.Min) - (reference.Max - reference.Min);
                Vector3 scaleRatio = Vector3.one;
                for (int axis = 0; axis < 3; axis++)
                    if (shoeSpan[axis] > 0.0001f)
                        scaleRatio[axis] = Mathf.Clamp((shoeSpan[axis] + sizeChange[axis]) / shoeSpan[axis], 0.5f, 2f);

                // 발 뼈 X = 위, Y = 앞 — 발바닥 · 뒤꿈치 쪽 간격을 마네킹과 같게, 좌우는 가운데
                Vector3 newMin = target.Min - (reference.Min - shoe.Min);
                newMin.z = (target.Min.z + target.Max.z - reference.Min.z - reference.Max.z + shoe.Min.z + shoe.Max.z) * 0.5f - shoeSpan.z * scaleRatio.z * 0.5f;
                Vector3 translation = newMin - Vector3.Scale(shoe.Min, scaleRatio);
                corrections[foot] = targetBind[footIndex].inverse * Matrix4x4.TRS(translation, Quaternion.identity, scaleRatio) * sourceBind[foot];
                normals[foot] = corrections[foot].inverse.transpose;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                int foot = bones[i].name.EndsWith("_l") ? footLeft : bones[i].name.EndsWith("_r") ? footRight : -1;
                if (foot < 0 || foot == i) continue;
                corrections[i] = corrections[foot];
                normals[i] = normals[foot];
            }
        }

        Vector3[] vertexNormals = garment.normals;
        Vector4[] tangents = garment.tangents;
        Vector3[] original = (Vector3[])points.Clone(); // 주름 유지 기준 (단면 보정 전)
        for (int i = 0; i < points.Length; i++)
        {
            BoneWeight w = weights[i];
            Matrix4x4 deform = Blend(corrections, w);
            points[i] = deform.MultiplyPoint3x4(points[i]);
            if (vertexNormals.Length == points.Length)
                vertexNormals[i] = Blend(normals, w).MultiplyVector(vertexNormals[i]).normalized;
            if (tangents.Length == points.Length)
            {
                Vector3 dir = deform.MultiplyVector((Vector3)tangents[i]);
                if (vertexNormals.Length == points.Length) dir = Vector3.ProjectOnPlane(dir, vertexNormals[i]);
                dir.Normalize();
                tangents[i] = new Vector4(dir.x, dir.y, dir.z, tangents[i].w);
            }
        }
        // 기준 몸이 있으면 정점은 이미 새 몸의 바인드 공간에 있다.
        int[] skinToCloth = null;
        if (fittedBind != null && (type == EArmorType.Top || type == EArmorType.Outer || type == EArmorType.Bottom)) // 하의도 — 앉을 때 엉덩이 · 사타구니가 허벅지를 따라가 몸이 나오지 않게
        {
            skinToCloth = new int[bodyBones.Length];
            var clothIndices = new Dictionary<Transform, int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) clothIndices[bones[i]] = i;
            for (int i = 0; i < bodyBones.Length; i++)
            {
                skinToCloth[i] = -1;
                for (Transform bone = bodyBones[i]; bone != null; bone = bone.parent)
                    if (clothIndices.TryGetValue(bone, out int index)) { skinToCloth[i] = index; break; }
            }
        }
        int[] clothParents = skinToCloth == null ? null : GetParentIndices(bones); // 몸 가중치는 같은 줄기의 뼈만 받음 (안쪽 허벅지가 반대쪽 다리를 따르지 않게)
        bool flexible = type == EArmorType.Top || type == EArmorType.Outer || type == EArmorType.Bottom;
        // 마네킹에서 새 몸의 바인드 공간으로 옮기는 변환은 보존한다.
        Vector3[] fitBase = flexible && fittedBind != null ? (Vector3[])points.Clone() : original;
        ClearSkinSurface(points, weights, fittedBind == null ? toBody : null, bodyMesh, type,
            separateHead ? 0.24f : 1.7f, skinToCloth, skinToCloth == null ? null : garment.triangles, clothParents);
        if (flexible)
        {
            PreserveDetail(fitBase, points, weights, garment.triangles, bones); // 본마다 단면 비율이 달라도 겹친 주름이 엇갈리지 않게
            ClearSkinSurface(points, weights, fittedBind == null ? toBody : null, bodyMesh, type,
                separateHead ? 0.24f : 1.7f, skinToCloth, skinToCloth == null ? null : garment.triangles, clothParents); // 부드럽게 하며 몸 안으로 들어간 곳만 다시 올림
            float localHeight = Mathf.Max(bodyMesh.bounds.size.x, bodyMesh.bounds.size.y, bodyMesh.bounds.size.z);
            if (fittedBind == null)
            {
                // 옷과 몸의 임포트 단위가 다른 경우에도 같은 물리 폭으로 보정한다.
                int bone = weights[0].boneIndex0;
                float scale = toBody[bone].MultiplyVector(Vector3.right).magnitude;
                if (scale > 0.00001f) localHeight /= scale;
            }
            var field = new DisplacementField();
            field.Begin(Mathf.Max(0.00001f, 0.045f * localHeight / 1.7f));
            for (int i = 0; i < points.Length; i++) field.Add(fitBase[i], points[i] - fitBase[i]);
            for (int i = 0; i < points.Length; i++) points[i] = fitBase[i] + field.Sample(fitBase[i]);
        }
        Mesh result = Object.Instantiate(garment);
        result.name = garment.name + "_Fit_" + bodyMesh.name;
        result.vertices = points;
        if (fittedBind != null) result.bindposes = fittedBind;
        if (skinToCloth != null) result.boneWeights = weights;
        if (vertexNormals.Length == points.Length) result.normals = vertexNormals;
        if (tangents.Length == points.Length) result.tangents = tangents;
        result.RecalculateBounds();
        if (cache) Cache[key] = result;
        return result;
    }

    // 서로 닿아 있는 천의 겉감과 안감에 연속적인 이동량을 적용한다.
    internal sealed class DisplacementField
    {
        private readonly Dictionary<Vector3Int, Vector4> Cells = new();
        private float InverseSize;

        public void Begin(float cellSize)
        {
            Cells.Clear();
            InverseSize = 1f / cellSize;
        }

        public void Add(Vector3 point, Vector3 displacement, float influence = 1f)
        {
            Vector3 grid = point * InverseSize;
            Vector3Int cell = Vector3Int.FloorToInt(grid);
            Vector3 fraction = grid - (Vector3)cell;
            Vector4 sample = new Vector4(displacement.x, displacement.y, displacement.z, 1f) * influence;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3Int offset = new Vector3Int(corner & 1, (corner >> 1) & 1, corner >> 2);
                float weight = CornerWeight(fraction, offset);
                if (weight <= 0f) continue;
                Vector3Int key = cell + offset;
                Cells.TryGetValue(key, out Vector4 sum);
                Cells[key] = sum + weight * sample;
            }
        }

        public Vector3 Sample(Vector3 point)
        {
            Vector3 grid = point * InverseSize;
            Vector3Int cell = Vector3Int.FloorToInt(grid);
            Vector3 fraction = grid - (Vector3)cell;
            Vector3 result = Vector3.zero;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3Int offset = new Vector3Int(corner & 1, (corner >> 1) & 1, corner >> 2);
                if (Cells.TryGetValue(cell + offset, out Vector4 sum) && sum.w > 0f)
                    result += (Vector3)sum * (CornerWeight(fraction, offset) / sum.w);
            }
            return result;
        }

        private static float CornerWeight(Vector3 fraction, Vector3Int offset)
        {
            return (offset.x == 0 ? 1f - fraction.x : fraction.x)
                 * (offset.y == 0 ? 1f - fraction.y : fraction.y)
                 * (offset.z == 0 ? 1f - fraction.z : fraction.z);
        }
    }

    // 관절 사이와 가슴처럼 단면 보정 후에도 몸 안에 남는 옷감은 실제 몸 표면까지 옮긴다.
    private static void ClearSkinSurface(Vector3[] points, BoneWeight[] weights, Matrix4x4[] toBody, Mesh body, EArmorType type, float approximateSize, int[] skinToCloth, int[] clothTriangles, int[] clothParents = null)
    {
        Vector3[] surface = body.vertices, surfaceNormals = body.normals;
        int[] triangles = body.triangles;
        if (surface.Length != surfaceNormals.Length || triangles.Length == 0) return;
        Vector3 size = body.bounds.size;
        float unitsToMeters = approximateSize / Mathf.Max(0.01f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
        for (int i = 0; i < surface.Length; i++) surface[i] *= unitsToMeters;
        Bounds bounds = new Bounds(body.bounds.center * unitsToMeters, size * unitsToMeters);
        var grid = ArmorSurfaceGrid.BuildGrid(surface, triangles);
        var visited = new int[triangles.Length / 3];
        float gap = type == EArmorType.Outer ? 0.017f : 0.004f;
        BoneWeight[] bodyWeights = skinToCloth == null ? null : body.boneWeights;
        var influence = skinToCloth == null ? null : new Dictionary<int, float>(16);
        var poses      = new Matrix4x4[points.Length]; // 정점별 몸 공간 변환 (가중치를 섞기 전)
        var bodyPoints = new Vector3[points.Length];   // 몸 공간 정점 (m)
        var pushes     = new Vector3[points.Length];   // 몸 밖으로 옮길 양 (몸 공간, m) — 모은 뒤 퍼뜨려 적용
        bool anyPush   = false;
        for (int i = 0; i < points.Length; i++)
        {
            Matrix4x4 pose = toBody == null ? Matrix4x4.identity : Blend(toBody, weights[i]);
            Vector3 point = pose.MultiplyPoint3x4(points[i]) * unitsToMeters;
            poses[i]      = pose;
            bodyPoints[i] = point;
            ArmorSurfaceGrid.FindClosest(point, bounds, grid, surface, triangles, visited, i + 1, out int nearest, out Vector3 bary, 0.09f);
            if (nearest < 0) continue;
            int a = triangles[nearest * 3], b = triangles[nearest * 3 + 1], c = triangles[nearest * 3 + 2];
            Vector3 normal = (surfaceNormals[a] * bary.x + surfaceNormals[b] * bary.y + surfaceNormals[c] * bary.z).normalized;
            Vector3 contact = surface[a] * bary.x + surface[b] * bary.y + surface[c] * bary.z;
            Vector3 delta = point - contact;
            if (bodyWeights != null && bodyWeights.Length == surface.Length)
            {
                // 몸에 가까운 천은 같은 관절 움직임을 따르고 헐거운 부분은 기존 웨이트로 이어진다.
                float follow = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.015f, 0.085f, delta.magnitude));
                if (follow > 0f)
                {
                    influence.Clear();
                    BoneWeight owner = weights[i]; // 원래 따르던 뼈 — 이 줄기의 몸 가중치만 받음
                    AddWeights(influence, owner, 1f - follow, null);
                    AddWeights(influence, bodyWeights[a], follow * bary.x, skinToCloth, owner, clothParents);
                    AddWeights(influence, bodyWeights[b], follow * bary.y, skinToCloth, owner, clothParents);
                    AddWeights(influence, bodyWeights[c], follow * bary.z, skinToCloth, owner, clothParents);
                    weights[i] = StrongestWeights(influence, weights[i]);
                }
            }
            if (Vector3.Dot(delta, normal) >= 0f && delta.sqrMagnitude >= gap * gap) continue;
            pushes[i] = normal * gap - delta;
            anyPush   = true;
        }
        if (anyPush) SpreadPushes(points, poses, bodyPoints, pushes, unitsToMeters);

        // 꼭짓점 사이의 넓은 옷 면도 둥근 어깨와 옆구리를 가로지를 수 있다.
        if (clothTriangles == null) return;
        var offsets = new Vector3[points.Length];
        var counts = new int[points.Length];
        int stamp = points.Length;
        for (int pass = 0; pass < 3; pass++)
        {
            bool moved = false;
            for (int i = 0; i < clothTriangles.Length; i += 3)
            {
                int u = clothTriangles[i], v = clothTriangles[i + 1], w = clothTriangles[i + 2];
                Vector3 center = (points[u] + points[v] + points[w]) * (unitsToMeters / 3f);
                ArmorSurfaceGrid.FindClosest(center, bounds, grid, surface, triangles, visited, ++stamp, out int t, out Vector3 bary, 0.04f);
                if (t < 0) continue;
                int a = triangles[3 * t], b = triangles[3 * t + 1], c = triangles[3 * t + 2];
                Vector3 normal = (surfaceNormals[a] * bary.x + surfaceNormals[b] * bary.y + surfaceNormals[c] * bary.z).normalized;
                Vector3 contact = surface[a] * bary.x + surface[b] * bary.y + surface[c] * bary.z;
                float missing = gap - Vector3.Dot(center - contact, normal);
                if (missing <= 0.0002f) continue;
                Vector3 offset = normal * (missing / unitsToMeters);
                offsets[u] += offset; offsets[v] += offset; offsets[w] += offset;
                counts[u]++; counts[v]++; counts[w]++;
                moved = true;
            }
            if (!moved) break;
            for (int i = 0; i < points.Length; i++)
            {
                if (counts[i] == 0) continue;
                points[i] += offsets[i] / counts[i];
                offsets[i] = Vector3.zero;
                counts[i] = 0;
            }
        }
    }

    // 주름 디테일 유지 — 맞춤 이동량만 이웃끼리 부드럽게 해서 원본 주름에 더함, 정점마다 본 세기만큼 (델타 머시 방식)
    private static void PreserveDetail(Vector3[] original, Vector3[] fitted, BoneWeight[] weights, int[] triangles, Transform[] bones)
    {
        // 같은 위치의 정점(UV 이음매)은 함께 움직임
        int count   = original.Length;
        var groupOf = new int[count];
        var keys    = new Dictionary<Vector3, int>(count);
        var first   = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            if (!keys.TryGetValue(original[i], out int group))
            {
                group = first.Count;
                keys.Add(original[i], group);
                first.Add(i);
            }
            groupOf[i] = group;
        }

        int groups  = first.Count;
        var linked  = new HashSet<int>[groups];
        for (int g = 0; g < groups; g++) linked[g] = new HashSet<int>();
        for (int t = 0; t + 2 < triangles.Length; t += 3)
        {
            int a = groupOf[triangles[t]], b = groupOf[triangles[t + 1]], c = groupOf[triangles[t + 2]];
            linked[a].Add(b); linked[a].Add(c);
            linked[b].Add(a); linked[b].Add(c);
            linked[c].Add(a); linked[c].Add(b);
        }
        var neighbors = new int[groups][];
        for (int g = 0; g < groups; g++)
        {
            linked[g].Remove(g);
            neighbors[g] = new int[linked[g].Count];
            linked[g].CopyTo(neighbors[g]);
        }

        // 맞춤 이동량을 부드럽게 — 크기 · 위치는 새 몸을 따르고 주름 모양은 원본 그대로
        var move = new Vector3[groups];
        var next = new Vector3[groups];
        for (int g = 0; g < groups; g++) move[g] = fitted[first[g]] - original[first[g]];
        for (int pass = 0; pass < DetailSmoothCount; pass++)
        {
            for (int g = 0; g < groups; g++)
            {
                int[] around = neighbors[g];
                if (around.Length == 0) { next[g] = move[g]; continue; }
                Vector3 sum = Vector3.zero;
                foreach (int j in around) sum += move[j];
                next[g] = Vector3.Lerp(move[g], sum / around.Length, 0.5f);
            }
            (move, next) = (next, move);
        }

        // 본별 세기를 가중치로 섞어 적용
        var strength = new float[bones.Length];
        for (int b = 0; b < bones.Length; b++)
            strength[b] = bones[b] != null && DetailStrongBones.Contains(bones[b].name) ? 1f : DetailWeakStrength;
        for (int i = 0; i < count; i++)
        {
            BoneWeight w = weights[i];
            float s = strength[w.boneIndex0] * w.weight0 + strength[w.boneIndex1] * w.weight1
                    + strength[w.boneIndex2] * w.weight2 + strength[w.boneIndex3] * w.weight3;
            fitted[i] = Vector3.Lerp(fitted[i], original[i] + move[groupOf[i]], s);
        }
    }

    // 옮길 양을 주변 옷감에 퍼뜨려 적용 — 반경 안에서 거리만큼 줄인 가장 큰 값 (안감만 올라가 겉감을 뚫지 않게)
    private static void SpreadPushes(Vector3[] points, Matrix4x4[] poses, Vector3[] bodyPoints, Vector3[] pushes, float unitsToMeters)
    {
        var grid = new Dictionary<Vector3Int, List<int>>();
        for (int i = 0; i < pushes.Length; i++)
        {
            if (pushes[i] == Vector3.zero) continue;
            Vector3Int key = Vector3Int.FloorToInt(bodyPoints[i] / SpreadCell);
            if (!grid.TryGetValue(key, out List<int> list)) grid.Add(key, list = new List<int>());
            list.Add(i);
        }

        int reach = Mathf.CeilToInt(SpreadRadius / SpreadCell);
        for (int i = 0; i < points.Length; i++)
        {
            Vector3    best       = Vector3.zero;
            float      bestLength = 0f;
            Vector3Int center     = Vector3Int.FloorToInt(bodyPoints[i] / SpreadCell);
            for (int x = -reach; x <= reach; x++)
            for (int y = -reach; y <= reach; y++)
            for (int z = -reach; z <= reach; z++)
            {
                if (!grid.TryGetValue(center + new Vector3Int(x, y, z), out List<int> list)) continue;
                foreach (int j in list)
                {
                    float distance = Vector3.Distance(bodyPoints[i], bodyPoints[j]);
                    if (distance >= SpreadRadius) continue;
                    Vector3 push   = pushes[j] * (1f - Mathf.SmoothStep(0f, 1f, distance / SpreadRadius));
                    float   length = push.sqrMagnitude;
                    if (length > bestLength) { best = push; bestLength = length; }
                }
            }
            if (bestLength > 0f) points[i] += poses[i].inverse.MultiplyVector(best / unitsToMeters);
        }
    }

    private static void AddWeights(Dictionary<int, float> values, BoneWeight w, float amount, int[] map, BoneWeight owner = default, int[] parents = null)
    {
        Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1);
        Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);

        void Add(int index, float weight)
        {
            if (weight * amount <= 0f) return;
            if (map != null) index = map[index];
            if (index < 0) return;
            if (parents != null && !IsOwnerChain(index, owner, parents)) return; // 다른 줄기의 뼈 (반대쪽 다리 등)
            values.TryGetValue(index, out float previous);
            values[index] = previous + weight * amount;
        }
    }

    // 옷 뼈마다 옷 뼈 목록 안의 가장 가까운 부모 번호 — 없으면 -1
    private static int[] GetParentIndices(Transform[] bones)
    {
        var indices = new Dictionary<Transform, int>();
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null) indices[bones[i]] = i;

        var parents = new int[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            parents[i] = -1;
            if (bones[i] == null) continue;
            for (Transform bone = bones[i].parent; bone != null; bone = bone.parent)
                if (indices.TryGetValue(bone, out int index)) { parents[i] = index; break; }
        }
        return parents;
    }

    // 뼈가 정점이 가장 크게 따르던 뼈와 같은 줄기인지 — 같은 뼈, 그 부모 쪽, 그 자식 쪽 (골반을 조금 따르는 정점이 양쪽 다리를 다 받지 않게 가장 큰 뼈 하나만 기준)
    private static bool IsOwnerChain(int bone, BoneWeight owner, int[] parents)
    {
        int main = owner.boneIndex0;
        float best = owner.weight0;
        if (owner.weight1 > best) { main = owner.boneIndex1; best = owner.weight1; }
        if (owner.weight2 > best) { main = owner.boneIndex2; best = owner.weight2; }
        if (owner.weight3 > best) { main = owner.boneIndex3; }

        for (int b = bone; b >= 0; b = parents[b]) if (b == main) return true; // main이 bone의 부모 쪽 (또는 같은 뼈)
        for (int b = main; b >= 0; b = parents[b]) if (b == bone) return true; // bone이 main의 부모 쪽
        return false;
    }

    private static BoneWeight StrongestWeights(Dictionary<int, float> values, BoneWeight fallback)
    {
        System.Span<int> indices = stackalloc int[4];
        System.Span<float> weights = stackalloc float[4];
        indices.Clear();
        weights.Clear();
        foreach (var entry in values)
        {
            for (int rank = 0; rank < 4; rank++)
            {
                if (entry.Value <= weights[rank]) continue;
                for (int next = 3; next > rank; next--)
                {
                    indices[next] = indices[next - 1];
                    weights[next] = weights[next - 1];
                }
                indices[rank] = entry.Key;
                weights[rank] = entry.Value;
                break;
            }
        }
        float sum = weights[0] + weights[1] + weights[2] + weights[3];
        if (sum <= 0f) return fallback;
        return new BoneWeight {
            boneIndex0 = indices[0], weight0 = weights[0] / sum,
            boneIndex1 = indices[1], weight1 = weights[1] / sum,
            boneIndex2 = indices[2], weight2 = weights[2] / sum,
            boneIndex3 = indices[3], weight3 = weights[3] / sum
        };
    }

    private static Section[] Measure(Vector3[] vertices, BoneWeight[] weights, Matrix4x4[] bind)
    {
        var sections = new Section[bind.Length];
        if (weights.Length != vertices.Length) return sections;
        for (int i = 0; i < vertices.Length; i++)
        {
            BoneWeight w = weights[i];
            if (w.weight0 > 0f) sections[w.boneIndex0].Add(bind[w.boneIndex0].MultiplyPoint3x4(vertices[i]));
            if (w.weight1 >= 0.25f) sections[w.boneIndex1].Add(bind[w.boneIndex1].MultiplyPoint3x4(vertices[i]));
        }
        return sections;
    }

    // 발 전체 범위 — 발목 · 발가락 뼈를 따르는 정점을 발목 뼈 기준으로 (ball: 없으면 -1)
    private static Section MeasureFoot(Vector3[] vertices, BoneWeight[] weights, Matrix4x4[] bind, int foot, int ball)
    {
        var section = new Section();
        if (weights.Length != vertices.Length) return section;
        for (int i = 0; i < vertices.Length; i++)
        {
            BoneWeight w = weights[i];
            bool first  = w.weight0 > 0f && (w.boneIndex0 == foot || w.boneIndex0 == ball);
            bool second = w.weight1 >= 0.25f && (w.boneIndex1 == foot || w.boneIndex1 == ball);
            if (first || second) section.Add(bind[foot].MultiplyPoint3x4(vertices[i]));
        }
        return section;
    }

    // 한쪽 신발 범위 — 이름이 side("_l" · "_r")로 끝나는 본을 주로 따르는 정점을 발목 뼈 기준으로
    private static Section MeasureShoe(Vector3[] vertices, BoneWeight[] weights, Matrix4x4 footBind, Transform[] bones, string side)
    {
        var section = new Section();
        for (int i = 0; i < vertices.Length; i++)
        {
            Transform bone = bones[weights[i].boneIndex0];
            if (weights[i].weight0 > 0f && bone != null && bone.name.EndsWith(side)) section.Add(footBind.MultiplyPoint3x4(vertices[i]));
        }
        return section;
    }

    private static Matrix4x4 Blend(Matrix4x4[] values, BoneWeight w)
    {
        if (w.weight0 <= 0f) return Matrix4x4.identity;
        if (w.weight0 >= 0.99999f) return values[w.boneIndex0];
        Matrix4x4 a = values[w.boneIndex0], b = values[w.boneIndex1];
        Matrix4x4 c = values[w.boneIndex2], d = values[w.boneIndex3];
        Matrix4x4 result = Matrix4x4.identity;
        for (int col = 0; col < 4; col++)
            result.SetColumn(col, a.GetColumn(col) * w.weight0 + b.GetColumn(col) * w.weight1
                                + c.GetColumn(col) * w.weight2 + d.GetColumn(col) * w.weight3);
        return result;
    }
}
