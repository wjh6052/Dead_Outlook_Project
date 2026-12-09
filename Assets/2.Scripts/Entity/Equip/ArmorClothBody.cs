using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// 같은 캐릭터에 겹쳐 입은 옷들이 본 기반 캡슐 충돌 데이터를 공유한다.
public sealed class ArmorClothBody
{
    public const float GuideCell = 0.06f; // 가까운 몸 정점을 찾는 칸 크기 (m) — 주변 1칸까지 검사

    private static readonly HashSet<string> CapsuleBones = new HashSet<string>
    {
        "pelvis", "spine_01", "spine_02", "spine_03",
        "clavicle_l", "clavicle_r",
        "upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r",
        "thigh_l", "thigh_r", "calf_l", "calf_r"
    }; // 캡슐을 생성할 주요 본 목록

    private struct LocalCapsule
    {
        public Transform Bone;
        public Vector3   A, B;
        public float     Radius;
    }

    public readonly SkinnedMeshRenderer Skin;
    public readonly Mesh Original;
    public int Users;
    public int Revision;
    public Matrix4x4 WorldToCollision;
    public NativeArray<ArmorClothJobs.Capsule> Capsules; // 캐릭터 기준 공간의 캡슐 — 자세가 바뀐 프레임에 갱신
    public NativeArray<float3> GuidePoints;  // 칸 순서로 늘어놓은 기준 자세의 몸 정점
    public NativeArray<float3> GuideNormals; // 몸 법선 (정점 번호 순)
    public NativeArray<int3>   GuideKeys;
    public NativeArray<int>    GuideIds, GuideStart, GuideItems;
    private bool GuideChecked, HasGuide; // 몸 정점 격자를 만들어 봤는지 · 쓸 수 있는지
    private JobHandle Readers;           // 캡슐을 읽는 예약된 계산
    private int LastFrame = -1;
    private readonly LocalCapsule[] LocalCapsules;
    private readonly Matrix4x4[] PreviousPose;
    private Matrix4x4 PreviousRoot;
    private int PreviousQuality;

    public ArmorClothBody(SkinnedMeshRenderer skin, Mesh original)
    {
        Skin = skin;
        Original = original;
        LocalCapsules = BuildCapsules(skin, original);
        PreviousPose = new Matrix4x4[LocalCapsules.Length];
        if (LocalCapsules.Length > 0)
            Capsules = new NativeArray<ArmorClothJobs.Capsule>(LocalCapsules.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
    }

    public bool Prepare()
    {
        if (Skin == null || Skin.sharedMesh == null || LocalCapsules.Length == 0) return false;
        if (Application.IsPlaying(Skin.gameObject) && LastFrame == Time.frameCount) return true;
        LastFrame = Time.frameCount;

        Matrix4x4 localToWorld = Skin.localToWorldMatrix;
        WorldToCollision = Matrix4x4.TRS(Skin.transform.position, Skin.transform.rotation, Vector3.one).inverse;
        Matrix4x4 localToCollision = WorldToCollision * localToWorld;
        int quality = InfluenceCount(Skin);
        bool changed = Revision == 0 || !PreviousRoot.Equals(localToCollision) || quality != PreviousQuality;
        PreviousRoot = localToCollision;
        PreviousQuality = quality;

        for (int i = 0; i < LocalCapsules.Length; i++)
        {
            Transform bone = LocalCapsules[i].Bone;
            Matrix4x4 pose = bone != null ? WorldToCollision * bone.localToWorldMatrix : localToCollision;
            changed |= !PreviousPose[i].Equals(pose);
            PreviousPose[i] = pose;
        }
        if (!changed) return true;

        Readers.Complete(); // 예약된 계산이 캡슐을 읽고 있으면 끝난 뒤에 갱신
        Readers = default;
        for (int i = 0; i < LocalCapsules.Length; i++)
        {
            ref LocalCapsule local = ref LocalCapsules[i];
            Matrix4x4 pose = PreviousPose[i];
            float scale = (((Vector3)pose.GetColumn(0)).magnitude + ((Vector3)pose.GetColumn(1)).magnitude + ((Vector3)pose.GetColumn(2)).magnitude) / 3f;
            Capsules[i] = new ArmorClothJobs.Capsule
            {
                A      = pose.MultiplyPoint3x4(local.A),
                B      = pose.MultiplyPoint3x4(local.B),
                Radius = local.Radius * scale
            };
        }
        Revision++;
        return true;
    }

    // 캡슐을 읽는 계산을 예약했음을 알림 — 다음 갱신 전에 끝나길 기다린다
    public void AddReader(JobHandle handle)
    {
        Readers = JobHandle.CombineDependencies(Readers, handle);
    }

    // 기준 자세의 몸 정점을 칸별로 묶기 — 옷의 접촉 방향을 정할 때 가장 가까운 몸 정점을 찾는다 (처음 한 번, 몸 법선이 없으면 false)
    public bool PrepareGuide()
    {
        if (GuideChecked) return HasGuide;
        GuideChecked = true;
        Vector3[] bodyVertices = Original.vertices;
        Vector3[] bodyNormals  = Original.normals;
        if (bodyNormals.Length != bodyVertices.Length) return false;

        const NativeArrayOptions Raw = NativeArrayOptions.UninitializedMemory;
        int count = bodyVertices.Length;
        GuideNormals = new NativeArray<Vector3>(bodyNormals, Allocator.Persistent).Reinterpret<float3>();
        GuidePoints  = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        GuideKeys    = new NativeArray<int3>(ArmorCellGrid.TableSize(count), Allocator.Persistent, Raw);
        GuideIds     = new NativeArray<int>(GuideKeys.Length, Allocator.Persistent, Raw);
        GuideStart   = new NativeArray<int>(count + 1, Allocator.Persistent, Raw);
        GuideItems   = new NativeArray<int>(count, Allocator.Persistent, Raw);
        var points = new NativeArray<Vector3>(bodyVertices, Allocator.TempJob);
        new ArmorCellGrid.BuildJob
        {
            Points     = points.Reinterpret<float3>(),
            CellSize   = GuideCell,
            Keys       = GuideKeys,
            Ids        = GuideIds,
            CellStart  = GuideStart,
            Items      = GuideItems,
            CellPoints = GuidePoints
        }.Run();
        points.Dispose();
        HasGuide = true;
        return true;
    }

    public void Dispose()
    {
        Readers.Complete();
        Readers = default;
        if (Capsules.IsCreated) Capsules.Dispose();
        if (GuidePoints.IsCreated) GuidePoints.Dispose();
        if (GuideNormals.IsCreated) GuideNormals.Dispose();
        if (GuideKeys.IsCreated) GuideKeys.Dispose();
        if (GuideIds.IsCreated) GuideIds.Dispose();
        if (GuideStart.IsCreated) GuideStart.Dispose();
        if (GuideItems.IsCreated) GuideItems.Dispose();
        HasGuide = false;
    }

    public static int InfluenceCount(SkinnedMeshRenderer skin)
    {
        return skin.quality == SkinQuality.Auto ? (int)QualitySettings.skinWeights : (int)skin.quality;
    }

    // 기준 몸 메쉬의 본별 정점 분포로 로컬 캡슐을 자동 생성
    private static LocalCapsule[] BuildCapsules(SkinnedMeshRenderer skin, Mesh original)
    {
        Transform[]  bones     = skin.bones;
        Matrix4x4[]  bindposes = original.bindposes;
        Vector3[]    vertices  = original.vertices;
        BoneWeight[] weights   = original.boneWeights;
        if (bones == null || bindposes.Length != bones.Length || vertices.Length == 0 || weights.Length != vertices.Length)
            return System.Array.Empty<LocalCapsule>();

        // 주요 본별로 주 가중치(>= 0.5)를 받는 정점을 본 로컬 좌표로 수집
        var bonePoints = new List<Vector3>[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null && CapsuleBones.Contains(bones[i].name))
                bonePoints[i] = new List<Vector3>(128);

        for (int v = 0; v < vertices.Length; v++)
        {
            BoneWeight w = weights[v];
            if (w.weight0 < 0.5f || w.boneIndex0 < 0 || w.boneIndex0 >= bones.Length) continue;
            List<Vector3> list = bonePoints[w.boneIndex0];
            if (list == null) continue;
            list.Add(bindposes[w.boneIndex0].MultiplyPoint3x4(vertices[v]));
        }

        var result = new List<LocalCapsule>(CapsuleBones.Count);
        for (int i = 0; i < bones.Length; i++)
        {
            List<Vector3> pts = bonePoints[i];
            if (pts == null || pts.Count < 8) continue;

            Vector3 min = pts[0], max = pts[0];
            for (int p = 1; p < pts.Count; p++)
            {
                min = Vector3.Min(min, pts[p]);
                max = Vector3.Max(max, pts[p]);
            }

            Vector3 center = (min + max) * 0.5f;
            Vector3 span   = max - min;

            // 가장 긴 축을 캡슐 길이 축, 나머지 두 축 중 작은 쪽을 기준으로 반지름 계산 (몸통 타원·팔다리 원통 모두 대응)
            int major = span.x >= span.y ? (span.x >= span.z ? 0 : 2) : (span.y >= span.z ? 1 : 2);
            int minorA = (major + 1) % 3;
            int minorB = (major + 2) % 3;
            float radius = Mathf.Min(span[minorA], span[minorB]) * 0.47f;
            if (radius < 1e-4f) continue;

            float halfLen = Mathf.Max(0f, span[major] * 0.5f - radius);
            Vector3 axis = Vector3.zero;
            axis[major] = 1f;

            result.Add(new LocalCapsule
            {
                Bone   = bones[i],
                A      = center - axis * halfLen,
                B      = center + axis * halfLen,
                Radius = radius
            });
        }
        return result.ToArray();
    }
}
