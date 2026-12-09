using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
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
    private static readonly Dictionary<Mesh, Section[]> SectionCache = new(); // 몸 메쉬별 본 단면 캐시 (본 번호가 잘못된 메쉬는 null)
    private static readonly Dictionary<(Mesh, float), BodyGridData> BodyGridCache = new(); // 몸 메쉬별 플랫 표면 그리드 캐시

    static ArmorBodyFit()
    {
        System.AppDomain.CurrentDomain.DomainUnload += (_, _) => ClearCache();
#if UNITY_EDITOR
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ClearCache;
#endif
    }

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

    // 맞춤 한 번에 쓰는 네이티브 배열 — Fit이 끝나면 한꺼번에 해제
    private sealed class FitWork : System.IDisposable
    {
        public NativeArray<float3>     Points;       // 옷 정점 (옷 메쉬 좌표)
        public NativeArray<BoneWeight> Weights;      // 옷 가중치
        public NativeArray<float4x4>   ToBody;       // 옷 본 → 몸 바인드 공간
        public NativeArray<int>        Triangles;    // 옷 삼각형
        public NativeArray<int>        SkinToCloth;  // 몸 본 → 옷 본 (Follow일 때만)
        public NativeArray<int>        ClothParents; // 옷 본 → 옷 본 목록 안의 부모 (Follow일 때만)
        public bool UsePose; // 정점을 ToBody로 몸 공간에 옮겨 검사 (기준 몸이 없을 때)
        public bool Follow;  // 몸 가중치를 따르고 옷 면도 올림 (기준 몸이 있는 상의 · 겉옷 · 하의)

        public NativeArray<float4x4> Poses;      // 정점별 몸 공간 변환 (가중치를 섞기 전)
        public NativeArray<float3>   BodyPoints; // 몸 공간 정점 (m)
        public NativeArray<float3>   Pushes;     // 몸 밖으로 옮길 양 (몸 공간, m) — 모은 뒤 퍼뜨려 적용
        public NativeArray<float3>   Bary;       // 가장 가까운 몸 삼각형 안의 위치
        public NativeArray<int>      Nearest;    // 가장 가까운 몸 삼각형 (없으면 -1)
        public NativeArray<float3>   PushedPoints, PushedPushes, CellPoints, CellPushes; // 옮길 양을 퍼뜨릴 때 쓰는 칸 자료
        public NativeArray<int3>     CellKeys;
        public NativeArray<int>      CellIds, CellStart, CellItems, Counter;
        public NativeArray<float3>   TriQuery, TriBary, Offsets; // 옷 면 올리기 (Follow일 때만)
        public NativeArray<int>      TriNearest, Counts;

        private readonly List<System.IDisposable> Owned = new();

        public NativeArray<T> Own<T>(NativeArray<T> array) where T : struct
        {
            Owned.Add(array);
            return array;
        }

        // 몸 표면 검사에 쓰는 배열 준비 — UsePose · Follow · Triangles를 정한 뒤 호출
        public void PrepareSurface(int count)
        {
            const NativeArrayOptions Raw = NativeArrayOptions.UninitializedMemory;
            BodyPoints   = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            Bary         = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            Pushes       = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            PushedPoints = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            PushedPushes = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            CellPoints   = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            CellPushes   = Own(new NativeArray<float3>(count, Allocator.TempJob, Raw));
            Poses        = Own(new NativeArray<float4x4>(UsePose ? count : 1, Allocator.TempJob, Raw));
            Nearest      = Own(new NativeArray<int>(count, Allocator.TempJob, Raw));
            CellKeys     = Own(new NativeArray<int3>(ArmorCellGrid.TableSize(count), Allocator.TempJob, Raw));
            CellIds      = Own(new NativeArray<int>(CellKeys.Length, Allocator.TempJob, Raw));
            CellStart    = Own(new NativeArray<int>(count + 1, Allocator.TempJob, Raw));
            CellItems    = Own(new NativeArray<int>(count, Allocator.TempJob, Raw));
            Counter      = Own(new NativeArray<int>(1, Allocator.TempJob));
            if (!Follow) return;

            int triCount = Triangles.Length / 3;
            TriQuery   = Own(new NativeArray<float3>(triCount, Allocator.TempJob, Raw));
            TriBary    = Own(new NativeArray<float3>(triCount, Allocator.TempJob, Raw));
            TriNearest = Own(new NativeArray<int>(triCount, Allocator.TempJob, Raw));
            Offsets    = Own(new NativeArray<float3>(count, Allocator.TempJob));
            Counts     = Own(new NativeArray<int>(count, Allocator.TempJob));
        }

        public void Dispose()
        {
            foreach (System.IDisposable array in Owned) array.Dispose();
            Owned.Clear();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearCache()
    {
        foreach (Mesh mesh in Cache.Values)
            if (mesh != null) Object.Destroy(mesh);
        Cache.Clear();
        SectionCache.Clear();
        foreach (BodyGridData grid in BodyGridCache.Values)
            grid.Dispose();
        BodyGridCache.Clear();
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
        int count = points.Length;
        using var work = new FitWork(); // 정점별 계산은 Burst 잡 — 결과는 끝에 points · weights로 되돌린다
        work.Points  = work.Own(new NativeArray<Vector3>(points, Allocator.TempJob)).Reinterpret<float3>();
        work.Weights = work.Own(new NativeArray<BoneWeight>(weights, Allocator.TempJob));
        NativeArray<float4x4> nativeSourceBind = work.Own(new NativeArray<Matrix4x4>(sourceBind, Allocator.TempJob)).Reinterpret<float4x4>();
        Section[] clothSections = Measure(work.Points, work.Weights, nativeSourceBind);
        Section[] skinSections = GetCachedSections(bodyMesh, targetBind);
        if (clothSections == null || skinSections == null) return garment; // 본 번호가 본 목록을 벗어난 메쉬
        // 저장할 때 WornBoneNames와 기준 몸의 bindposes는 같은 본 순서다.
        Section[] referenceSections = null;
        if (!separateHead && referenceBody != null && referenceBody.isReadable && referenceBody.bindposeCount == bones.Length)
            referenceSections = GetCachedSections(referenceBody, referenceBody.bindposes);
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
            Vector3[]    referenceVertices = referenceBody.vertices,    bodyVertices = bodyMesh.vertices; // 발마다 다시 읽지 않게 한 번만
            BoneWeight[] referenceWeights  = referenceBody.boneWeights, bodyWeights  = bodyMesh.boneWeights;
            Matrix4x4[]  referenceBind     = referenceBody.bindposes;
            foreach (int foot in new[] { footLeft, footRight })
            {
                if (foot < 0 || !targetIndices.TryGetValue(bones[foot], out int footIndex)) continue;
                string side = bones[foot].name.Substring(bones[foot].name.Length - 2); // "_l" · "_r"
                int ball = System.Array.FindIndex(bones, bone => bone != null && bone.name == "ball" + side);
                int ballIndex = ball >= 0 && targetIndices.TryGetValue(bones[ball], out int found) ? found : -1;
                Section reference = MeasureFoot(referenceVertices, referenceWeights, referenceBind, foot, ball);
                Section target    = MeasureFoot(bodyVertices, bodyWeights, targetBind, footIndex, ballIndex);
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
        bool hasNormals = vertexNormals.Length == count, hasTangents = tangents.Length == count;
        NativeArray<float3> nativeNormals  = work.Own(new NativeArray<Vector3>(vertexNormals, Allocator.TempJob)).Reinterpret<float3>();
        NativeArray<float4> nativeTangents = work.Own(new NativeArray<Vector4>(tangents, Allocator.TempJob)).Reinterpret<float4>();
        NativeArray<float3> original = work.Own(new NativeArray<float3>(work.Points, Allocator.TempJob)); // 주름 유지 기준 (단면 보정 전)
        new ArmorBodyFitJobs.DeformJob
        {
            Weights        = work.Weights,
            Corrections    = work.Own(new NativeArray<Matrix4x4>(corrections, Allocator.TempJob)).Reinterpret<float4x4>(),
            NormalMatrices = work.Own(new NativeArray<Matrix4x4>(normals, Allocator.TempJob)).Reinterpret<float4x4>(),
            HasNormals     = hasNormals,
            HasTangents    = hasTangents,
            Points         = work.Points,
            Normals        = nativeNormals,
            Tangents       = nativeTangents
        }.Schedule(count, 256).Complete();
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
        NativeArray<float3> fitBase = flexible && fittedBind != null ? work.Own(new NativeArray<float3>(work.Points, Allocator.TempJob)) : original;
        work.UsePose = fittedBind == null;
        work.ToBody  = work.Own(new NativeArray<Matrix4x4>(toBody, Allocator.TempJob)).Reinterpret<float4x4>();
        work.Follow  = skinToCloth != null;
        if (skinToCloth != null)
        {
            work.SkinToCloth  = work.Own(new NativeArray<int>(skinToCloth, Allocator.TempJob));
            work.ClothParents = work.Own(new NativeArray<int>(clothParents, Allocator.TempJob));
        }
        if (flexible) work.Triangles = work.Own(new NativeArray<int>(garment.triangles, Allocator.TempJob));
        work.PrepareSurface(count);
        ClearSkinSurface(work, bodyMesh, type, separateHead ? 0.24f : 1.7f);
        if (flexible)
        {
            PreserveDetail(fitBase, work, bones); // 본마다 단면 비율이 달라도 겹친 주름이 엇갈리지 않게
            ClearSkinSurface(work, bodyMesh, type, separateHead ? 0.24f : 1.7f); // 부드럽게 하며 몸 안으로 들어간 곳만 다시 올림
            float localHeight = Mathf.Max(bodyMesh.bounds.size.x, bodyMesh.bounds.size.y, bodyMesh.bounds.size.z);
            if (fittedBind == null)
            {
                // 옷과 몸의 임포트 단위가 다른 경우에도 같은 물리 폭으로 보정한다.
                int bone = weights[0].boneIndex0;
                float scale = toBody[bone].MultiplyVector(Vector3.right).magnitude;
                if (scale > 0.00001f) localHeight /= scale;
            }
            new ArmorBodyFitJobs.FieldJob
            {
                Base        = fitBase,
                Points      = work.Points,
                InverseSize = 1f / Mathf.Max(0.00001f, 0.045f * localHeight / 1.7f)
            }.Run();
        }
        work.Points.Reinterpret<Vector3>().CopyTo(points);
        Mesh result = Object.Instantiate(garment);
        result.name = garment.name + "_Fit_" + bodyMesh.name;
        result.vertices = points;
        if (fittedBind != null) result.bindposes = fittedBind;
        if (skinToCloth != null)
        {
            work.Weights.CopyTo(weights);
            result.boneWeights = weights;
        }
        if (hasNormals)
        {
            nativeNormals.Reinterpret<Vector3>().CopyTo(vertexNormals);
            result.normals = vertexNormals;
        }
        if (hasTangents)
        {
            nativeTangents.Reinterpret<Vector4>().CopyTo(tangents);
            result.tangents = tangents;
        }
        result.RecalculateBounds();
        if (cache) Cache[key] = result;
        return result;
    }

    // 관절 사이와 가슴처럼 단면 보정 후에도 몸 안에 남는 옷감은 실제 몸 표면까지 옮긴다.
    private static void ClearSkinSurface(FitWork work, Mesh body, EArmorType type, float approximateSize)
    {
        BodyGridData grid = GetBodyGrid(body, approximateSize);
        if (grid == null) return;

        int   count         = work.Points.Length;
        float unitsToMeters = grid.UnitsToMeters;
        float gap           = type == EArmorType.Outer ? 0.017f : 0.004f;

        new ArmorBodyFitJobs.BodyPointJob
        {
            Points        = work.Points,
            Weights       = work.Weights,
            ToBody        = work.ToBody,
            UsePose       = work.UsePose,
            UnitsToMeters = unitsToMeters,
            Poses         = work.Poses,
            BodyPoints    = work.BodyPoints
        }.Schedule(count, 256).Complete();

        grid.FindClosestBatch(work.BodyPoints, 0.09f, work.Nearest, work.Bary);

        if (work.Follow && grid.HasBoneWeights)
        {
            new ArmorBodyFitJobs.FollowJob
            {
                BodyPoints   = work.BodyPoints,
                Surface      = grid.NativeSurface,
                Bary         = work.Bary,
                Nearest      = work.Nearest,
                Triangles    = grid.NativeTriangles,
                SkinToCloth  = work.SkinToCloth,
                ClothParents = work.ClothParents,
                BodyWeights  = grid.NativeBoneWeights,
                Weights      = work.Weights
            }.Schedule(count, 128).Complete();
        }
        new ArmorBodyFitJobs.PushJob
        {
            BodyPoints     = work.BodyPoints,
            Surface        = grid.NativeSurface,
            SurfaceNormals = grid.NativeNormals,
            Bary           = work.Bary,
            Nearest        = work.Nearest,
            Triangles      = grid.NativeTriangles,
            Gap            = gap,
            Pushes         = work.Pushes
        }.Schedule(count, 256).Complete();

        // 옮길 양을 주변 옷감에 퍼뜨려 적용
        new ArmorBodyFitJobs.SpreadGridJob
        {
            BodyPoints   = work.BodyPoints,
            Pushes       = work.Pushes,
            CellSize     = SpreadCell,
            Keys         = work.CellKeys,
            Ids          = work.CellIds,
            CellStart    = work.CellStart,
            Items        = work.CellItems,
            PushedPoints = work.PushedPoints,
            PushedPushes = work.PushedPushes,
            CellPoints   = work.CellPoints,
            CellPushes   = work.CellPushes,
            Pushed       = work.Counter
        }.Run();
        if (work.Counter[0] > 0)
        {
            new ArmorBodyFitJobs.SpreadJob
            {
                BodyPoints    = work.BodyPoints,
                CellPoints    = work.CellPoints,
                CellPushes    = work.CellPushes,
                Poses         = work.Poses,
                Keys          = work.CellKeys,
                Ids           = work.CellIds,
                CellStart     = work.CellStart,
                UsePose       = work.UsePose,
                Reach         = Mathf.CeilToInt(SpreadRadius / SpreadCell),
                CellSize      = SpreadCell,
                Radius        = SpreadRadius,
                UnitsToMeters = unitsToMeters,
                Points        = work.Points
            }.Schedule(count, 32).Complete();
        }

        // 꼭짓점 사이의 넓은 옷 면도 둥근 어깨와 옆구리를 가로지를 수 있다.
        if (!work.Follow || work.Triangles.Length < 3) return;
        int   triCount = work.Triangles.Length / 3;
        float scale    = unitsToMeters / 3f;
        for (int pass = 0; pass < 3; pass++)
        {
            new ArmorBodyFitJobs.TriangleCenterJob
            {
                Points    = work.Points,
                Triangles = work.Triangles,
                Scale     = scale,
                Centers   = work.TriQuery
            }.Schedule(triCount, 512).Complete();

            grid.FindClosestBatch(work.TriQuery, 0.04f, work.TriNearest, work.TriBary);

            new ArmorBodyFitJobs.TriangleLiftJob
            {
                Centers        = work.TriQuery,
                Surface        = grid.NativeSurface,
                SurfaceNormals = grid.NativeNormals,
                Bary           = work.TriBary,
                Nearest        = work.TriNearest,
                Triangles      = grid.NativeTriangles,
                ClothTriangles = work.Triangles,
                Gap            = gap,
                UnitsToMeters  = unitsToMeters,
                Points         = work.Points,
                Offsets        = work.Offsets,
                Counts         = work.Counts,
                Moved          = work.Counter
            }.Run();
            if (work.Counter[0] == 0) break;
        }
    }

    // 주름 디테일 유지 — 맞춤 이동량만 이웃끼리 부드럽게 해서 원본 주름에 더함, 정점마다 본 세기만큼 (델타 머시 방식)
    private static void PreserveDetail(NativeArray<float3> original, FitWork work, Transform[] bones)
    {
        const NativeArrayOptions Raw = NativeArrayOptions.UninitializedMemory;
        int count = original.Length;
        var slots         = new NativeArray<int>(ArmorCellGrid.TableSize(count), Allocator.TempJob);
        var groupOf       = new NativeArray<int>(count, Allocator.TempJob, Raw);
        var first         = new NativeArray<int>(count, Allocator.TempJob, Raw);
        var neighborStart = new NativeArray<int>(count + 1, Allocator.TempJob, Raw);
        var neighborCount = new NativeArray<int>(count, Allocator.TempJob, Raw);
        var neighborIndex = new NativeArray<int>(Mathf.Max(1, work.Triangles.Length * 2), Allocator.TempJob, Raw);
        var move          = new NativeArray<float3>(count, Allocator.TempJob, Raw);
        var next          = new NativeArray<float3>(count, Allocator.TempJob, Raw);
        var groupCount    = new NativeArray<int>(1, Allocator.TempJob);
        var strength      = new NativeArray<float>(bones.Length, Allocator.TempJob, Raw);
        try
        {
            // 같은 위치의 정점(UV 이음매)은 함께 움직임
            new ArmorBodyFitJobs.DetailGroupJob
            {
                Original      = original,
                Fitted        = work.Points,
                Triangles     = work.Triangles,
                Slots         = slots,
                GroupOf       = groupOf,
                First         = first,
                NeighborStart = neighborStart,
                NeighborCount = neighborCount,
                NeighborIndex = neighborIndex,
                Move          = move,
                Groups        = groupCount
            }.Run();
            int groups = groupCount[0];

            // 맞춤 이동량을 부드럽게 — 크기 · 위치는 새 몸을 따르고 주름 모양은 원본 그대로
            JobHandle smoothing = default;
            for (int pass = 0; pass < DetailSmoothCount; pass++)
            {
                smoothing = new ArmorBodyFitJobs.DetailSmoothJob
                {
                    Move          = move,
                    NeighborStart = neighborStart,
                    NeighborCount = neighborCount,
                    NeighborIndex = neighborIndex,
                    Next          = next
                }.Schedule(groups, 512, smoothing);
                (move, next) = (next, move);
            }
            smoothing.Complete();

            // 본별 세기를 가중치로 섞어 적용
            for (int b = 0; b < bones.Length; b++)
                strength[b] = bones[b] != null && DetailStrongBones.Contains(bones[b].name) ? 1f : DetailWeakStrength;
            new ArmorBodyFitJobs.DetailApplyJob
            {
                Original = original,
                Move     = move,
                GroupOf  = groupOf,
                Weights  = work.Weights,
                Strength = strength,
                Fitted   = work.Points
            }.Schedule(count, 256).Complete();
        }
        finally
        {
            slots.Dispose();
            groupOf.Dispose();
            first.Dispose();
            neighborStart.Dispose();
            neighborCount.Dispose();
            neighborIndex.Dispose();
            move.Dispose();
            next.Dispose();
            groupCount.Dispose();
            strength.Dispose();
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

    // 본별 단면 범위 — 가중치 수가 정점과 다르면 빈 범위, 본 번호가 본 목록을 벗어나면 null
    private static Section[] Measure(NativeArray<float3> vertices, NativeArray<BoneWeight> weights, NativeArray<float4x4> bind)
    {
        var sections = new Section[bind.Length];
        if (weights.Length != vertices.Length) return sections;
        var bounds = new NativeArray<ArmorBodyFitJobs.BoneBounds>(Mathf.Max(1, bind.Length), Allocator.TempJob);
        var valid  = new NativeArray<int>(1, Allocator.TempJob);
        try
        {
            new ArmorBodyFitJobs.MeasureJob { Vertices = vertices, Weights = weights, Bind = bind, Sections = bounds, Valid = valid }.Run();
            if (valid[0] == 0) return null;
            for (int i = 0; i < sections.Length; i++)
                sections[i] = new Section { Min = bounds[i].Min, Max = bounds[i].Max, Count = bounds[i].Count };
            return sections;
        }
        finally
        {
            bounds.Dispose();
            valid.Dispose();
        }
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
        var sideBone = new bool[bones.Length]; // 본 이름을 정점마다 읽지 않게 미리 확인
        for (int b = 0; b < bones.Length; b++) sideBone[b] = bones[b] != null && bones[b].name.EndsWith(side);
        for (int i = 0; i < vertices.Length; i++)
            if (weights[i].weight0 > 0f && sideBone[weights[i].boneIndex0]) section.Add(footBind.MultiplyPoint3x4(vertices[i]));
        return section;
    }

    // 몸 메쉬별 본 단면 캐시 조회
    private static Section[] GetCachedSections(Mesh mesh, Matrix4x4[] bind)
    {
        if (SectionCache.TryGetValue(mesh, out Section[] cached)) return cached;
        var vertices = new NativeArray<Vector3>(mesh.vertices, Allocator.TempJob);
        var weights  = new NativeArray<BoneWeight>(mesh.boneWeights, Allocator.TempJob);
        var binds    = new NativeArray<Matrix4x4>(bind, Allocator.TempJob);
        try
        {
            cached = Measure(vertices.Reinterpret<float3>(), weights, binds.Reinterpret<float4x4>());
        }
        finally
        {
            vertices.Dispose();
            weights.Dispose();
            binds.Dispose();
        }
        SectionCache[mesh] = cached;
        return cached;
    }

    // 몸 메쉬별 플랫 표면 그리드 캐시 조회
    private static BodyGridData GetBodyGrid(Mesh body, float approximateSize)
    {
        var key = (body, approximateSize);
        if (BodyGridCache.TryGetValue(key, out BodyGridData cached)) return cached;
        cached = BodyGridData.Build(body, approximateSize);
        if (cached != null) BodyGridCache[key] = cached;
        return cached;
    }

    // 몸 표면 삼각형을 플랫 3D 배열로 색인해 Burst 병렬 근접 탐색을 수행한다.
    private sealed class BodyGridData
    {
        private const float DefaultCellSize = 0.04f;
        private const int   MaxCells        = 262144;

        public readonly float UnitsToMeters;
        public readonly bool  HasBoneWeights; // 몸 가중치가 정점마다 있는지

        private readonly float3 GridMin;
        private readonly float  CellSize;
        private readonly int3   GridDims;

        public NativeArray<float3>     NativeSurface, NativeNormals; // 몸 표면 정점 (m) · 법선
        public NativeArray<int>        NativeTriangles;
        public NativeArray<BoneWeight> NativeBoneWeights;
        private NativeArray<int>       CellStart, CellCount, CellTris;

        private BodyGridData(Vector3[] surface, Vector3[] normals, int[] triangles, BoneWeight[] boneWeights, float unitsToMeters,
            float3 gridMin, float cellSize, int3 gridDims, int[] cellStart, int[] cellCount, int[] cellTris)
        {
            UnitsToMeters  = unitsToMeters;
            HasBoneWeights = boneWeights.Length == surface.Length;
            GridMin        = gridMin;
            CellSize       = cellSize;
            GridDims       = gridDims;

            NativeSurface     = new NativeArray<Vector3>(surface, Allocator.Persistent).Reinterpret<float3>();
            NativeNormals     = new NativeArray<Vector3>(normals, Allocator.Persistent).Reinterpret<float3>();
            NativeTriangles   = new NativeArray<int>(triangles, Allocator.Persistent);
            NativeBoneWeights = new NativeArray<BoneWeight>(boneWeights, Allocator.Persistent);
            CellStart         = new NativeArray<int>(cellStart, Allocator.Persistent);
            CellCount         = new NativeArray<int>(cellCount, Allocator.Persistent);
            CellTris          = new NativeArray<int>(cellTris, Allocator.Persistent);
        }

        public static BodyGridData Build(Mesh body, float approximateSize)
        {
            Vector3[] surface = body.vertices;
            Vector3[] normals = body.normals;
            int[]     tris    = body.triangles;
            if (surface.Length != normals.Length || tris.Length < 3) return null;

            Vector3 size = body.bounds.size;
            float unitsToMeters = approximateSize / Mathf.Max(0.01f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            Vector3 min = surface[0] * unitsToMeters;
            Vector3 max = min;
            for (int i = 0; i < surface.Length; i++)
            {
                Vector3 p = surface[i] * unitsToMeters;
                surface[i] = p;
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            float cellSize = DefaultCellSize;
            Vector3 extent = max - min + Vector3.one * 0.002f;
            int nx, ny, nz;
            while (true)
            {
                nx = Mathf.Max(1, Mathf.CeilToInt(extent.x / cellSize));
                ny = Mathf.Max(1, Mathf.CeilToInt(extent.y / cellSize));
                nz = Mathf.Max(1, Mathf.CeilToInt(extent.z / cellSize));
                if ((long)nx * ny * nz <= MaxCells) break;
                cellSize *= 1.5f;
            }

            int totalCells = nx * ny * nz;
            var counts = new int[totalCells];
            int triCount = tris.Length / 3;
            float invCell = 1f / cellSize;

            // 1패스 — 셀별 삼각형 개수 집계
            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = surface[tris[t * 3]], b = surface[tris[t * 3 + 1]], c = surface[tris[t * 3 + 2]];
                Vector3 tMin = Vector3.Min(a, Vector3.Min(b, c));
                Vector3 tMax = Vector3.Max(a, Vector3.Max(b, c));
                int x0 = Mathf.Clamp(Mathf.FloorToInt((tMin.x - min.x) * invCell), 0, nx - 1);
                int x1 = Mathf.Clamp(Mathf.FloorToInt((tMax.x - min.x) * invCell), 0, nx - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((tMin.y - min.y) * invCell), 0, ny - 1);
                int y1 = Mathf.Clamp(Mathf.FloorToInt((tMax.y - min.y) * invCell), 0, ny - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((tMin.z - min.z) * invCell), 0, nz - 1);
                int z1 = Mathf.Clamp(Mathf.FloorToInt((tMax.z - min.z) * invCell), 0, nz - 1);
                for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                {
                    int row = (z * ny + y) * nx;
                    for (int x = x0; x <= x1; x++) counts[row + x]++;
                }
            }

            var starts = new int[totalCells];
            int totalEntries = 0;
            for (int i = 0; i < totalCells; i++)
            {
                starts[i] = totalEntries;
                totalEntries += counts[i];
            }

            var cellTris = new int[Mathf.Max(1, totalEntries)];
            var cursor   = (int[])starts.Clone();

            // 2패스 — 플랫 배열에 삼각형 인덱스 채우기
            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = surface[tris[t * 3]], b = surface[tris[t * 3 + 1]], c = surface[tris[t * 3 + 2]];
                Vector3 tMin = Vector3.Min(a, Vector3.Min(b, c));
                Vector3 tMax = Vector3.Max(a, Vector3.Max(b, c));
                int x0 = Mathf.Clamp(Mathf.FloorToInt((tMin.x - min.x) * invCell), 0, nx - 1);
                int x1 = Mathf.Clamp(Mathf.FloorToInt((tMax.x - min.x) * invCell), 0, nx - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((tMin.y - min.y) * invCell), 0, ny - 1);
                int y1 = Mathf.Clamp(Mathf.FloorToInt((tMax.y - min.y) * invCell), 0, ny - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((tMin.z - min.z) * invCell), 0, nz - 1);
                int z1 = Mathf.Clamp(Mathf.FloorToInt((tMax.z - min.z) * invCell), 0, nz - 1);
                for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                {
                    int row = (z * ny + y) * nx;
                    for (int x = x0; x <= x1; x++) cellTris[cursor[row + x]++] = t;
                }
            }

            return new BodyGridData(surface, normals, tris, body.boneWeights, unitsToMeters,
                min, cellSize, new int3(nx, ny, nz), starts, counts, cellTris);
        }

        public void FindClosestBatch(NativeArray<float3> queryPoints, float maxDistance, NativeArray<int> outTri, NativeArray<float3> outBary)
        {
            var job = new ClosestSurfaceJob
            {
                QueryPoints = queryPoints,
                Surface     = NativeSurface,
                Triangles   = NativeTriangles,
                CellStart   = CellStart,
                CellCount   = CellCount,
                CellTris    = CellTris,
                GridMin     = GridMin,
                CellSize    = CellSize,
                GridDims    = GridDims,
                MaxDistance = maxDistance,
                OutTri      = outTri,
                OutBary     = outBary
            };
            job.Schedule(queryPoints.Length, 64).Complete();
        }

        public void Dispose()
        {
            if (NativeSurface.IsCreated) NativeSurface.Dispose();
            if (NativeNormals.IsCreated) NativeNormals.Dispose();
            if (NativeTriangles.IsCreated) NativeTriangles.Dispose();
            if (NativeBoneWeights.IsCreated) NativeBoneWeights.Dispose();
            if (CellStart.IsCreated) CellStart.Dispose();
            if (CellCount.IsCreated) CellCount.Dispose();
            if (CellTris.IsCreated) CellTris.Dispose();
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    private struct ClosestSurfaceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> QueryPoints, Surface;
        [ReadOnly] public NativeArray<int>    Triangles, CellStart, CellCount, CellTris;
        public float3 GridMin;
        public float  CellSize;
        public int3   GridDims;
        public float  MaxDistance;

        [WriteOnly] public NativeArray<int>    OutTri;
        [WriteOnly] public NativeArray<float3> OutBary;

        public void Execute(int index)
        {
            float3 point = QueryPoints[index];
            int    bestTri  = -1;
            float3 bestBary = float3.zero;
            float  bestSqr  = MaxDistance * MaxDistance;

            int3   c      = (int3)math.floor((point - GridMin) / CellSize);
            float3 inCell = point - (GridMin + (float3)c * CellSize);
            float  margin = math.min(math.min(inCell.x, math.min(inCell.y, inCell.z)),
                CellSize - math.max(inCell.x, math.max(inCell.y, inCell.z)));
            int maxRing = (int)math.ceil(MaxDistance / CellSize) + 1;
            int nx = GridDims.x, ny = GridDims.y, nz = GridDims.z;

            for (int ring = 0; ring <= maxRing; ring++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    int gx = c.x + dx;
                    if (gx < 0 || gx >= nx) continue;

                    for (int dy = -ring; dy <= ring; dy++)
                    {
                        int gy = c.y + dy;
                        if (gy < 0 || gy >= ny) continue;

                        bool isShell = math.abs(dx) == ring || math.abs(dy) == ring;
                        int  step    = isShell ? 1 : math.max(1, ring * 2);

                        for (int dz = -ring; dz <= ring; dz += step)
                        {
                            int gz = c.z + dz;
                            if (gz < 0 || gz >= nz) continue;

                            float3 cellCenter = new float3(dx + 0.5f, dy + 0.5f, dz + 0.5f) * CellSize;
                            float3 diff = math.max(math.abs(inCell - cellCenter) - CellSize * 0.5f, 0f);
                            if (math.lengthsq(diff) >= bestSqr) continue;

                            int cellIdx = (gz * ny + gy) * nx + gx;
                            int count   = CellCount[cellIdx];
                            if (count == 0) continue;

                            int start = CellStart[cellIdx];
                            for (int k = 0; k < count; k++)
                            {
                                int t = CellTris[start + k];
                                float3 bary = ClosestOnTriangle(point, Surface[Triangles[t * 3]], Surface[Triangles[t * 3 + 1]], Surface[Triangles[t * 3 + 2]], out float3 closest);
                                float  sqr  = math.lengthsq(closest - point);
                                if (sqr >= bestSqr) continue;

                                bestSqr  = sqr;
                                bestTri  = t;
                                bestBary = bary;
                            }
                        }
                    }
                }

                float reach = ring * CellSize + margin;
                if (bestTri >= 0 && bestSqr <= reach * reach) break;
            }

            OutTri[index]  = bestTri;
            OutBary[index] = bestBary;
        }

        private static float3 ClosestOnTriangle(float3 p, float3 a, float3 b, float3 c, out float3 closest)
        {
            float3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = math.dot(ab, ap), d2 = math.dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { closest = a; return new float3(1f, 0f, 0f); }

            float3 bp = p - b;
            float d3 = math.dot(ab, bp), d4 = math.dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { closest = b; return new float3(0f, 1f, 0f); }

            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float v = d1 / (d1 - d3);
                closest = a + ab * v;
                return new float3(1f - v, v, 0f);
            }

            float3 cp = p - c;
            float d5 = math.dot(ab, cp), d6 = math.dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { closest = c; return new float3(0f, 0f, 1f); }

            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float w = d2 / (d2 - d6);
                closest = a + ac * w;
                return new float3(1f - w, 0f, w);
            }

            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
            {
                float w = (d4 - d3) / (d4 - d3 + (d5 - d6));
                closest = b + (c - b) * w;
                return new float3(0f, 1f - w, w);
            }

            float denom = 1f / (va + vb + vc);
            float faceV = vb * denom, faceW = vc * denom;
            closest = a + ab * faceV + ac * faceW;
            return new float3(1f - faceV - faceW, faceV, faceW);
        }
    }
}
