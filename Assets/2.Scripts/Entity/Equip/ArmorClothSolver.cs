using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// 옷 한 벌의 접촉 계산 자료 — 그룹 · 접촉 샘플 · 이웃은 옷을 입을 때 한 번 만들고, 프레임마다 잡으로 밀린 정점을 구한다
public sealed class ArmorClothSolver : System.IDisposable
{
    private const float MaxMove = 0.03f; // 한 정점이 밀릴 수 있는 총 거리 (m) — 넘으면 잘못 판단한 접촉으로 보고 줄임
    private const float ContactRange    = 0.05f; // 기준 자세에서 몸과 이 거리 안인 그룹만 접촉 검사 (m)
    private const float FieldRadius     = 0.09f; // 밀어내기를 이웃 그룹에 나눠 주는 반경 (m)
    private const float PushedInfluence = 4f;    // 밀린 그룹이 섞일 때의 비중 (밀리지 않은 그룹은 1)
    private const int   PassCount       = 3;     // 한 프레임에 접촉을 다시 검사하는 횟수

    private bool HasNormals, HasTangents; // 원본 메쉬에 정점마다 법선 · 탄젠트가 있는지
    private NativeArray<float3>     Rest, SourceNormals;
    private NativeArray<float4>     SourceTangents;
    private NativeArray<int>        GroupOf, Representatives, Faces; // 정점 → 그룹 · 그룹의 첫 정점 · 면 (그룹 번호)
    private NativeArray<float3>     GroupRest, GroupNormals;         // 그룹의 기준 위치 · 접촉 방향
    private NativeArray<BoneWeight> GroupWeights;
    private NativeArray<float3>     InitialFaceNormals, UpdatedFaceNormals;
    private NativeArray<quaternion> NormalRotations;
    private NativeArray<int3>       ContactSamples;                  // 접촉 샘플 — 그룹 번호 셋 (정점 샘플은 뒤 둘이 -1)
    private NativeArray<ArmorClothJobs.Neighbor> Neighbors;          // 이웃 그룹 · 이웃 가중치 (한 그룹의 이웃은 그룹 번호 구간별로 모여 있음)
    private NativeArray<int>        RangeStart;                      // 그룹의 이웃 목록에서 구간별 시작 위치 — [구간 * 그룹 수 + 그룹]
    private int                     RangeShift, Ranges;              // 구간 = 그룹 번호 >> RangeShift · 쓰는 구간 수
    private NativeArray<float>      BaseWeight;                      // 아무도 안 밀렸을 때의 가중치 합
    private NativeArray<Matrix4x4>  BoneMatrices;
    private NativeArray<float4x4>   SkinMatrices;
    private NativeArray<float3>     Positions, Directions, Targets;
    private NativeArray<float3>     Pushes, LargestPush;
    private NativeArray<float4>     PushSum;                         // 이번 패스에 이웃에게서 받은 밀어내기 합 (xyz) · 밀린 이웃 때문에 늘어난 가중치 (w)
    private NativeArray<int>        PushedGroups;                    // 이번 패스에 밀린 그룹
    private NativeArray<float3>     ClampedPush;                     // 밀린 그룹이 이웃에게 나눠 줄 양 (PushedGroups 와 같은 순서)
    private NativeArray<bool>       Moved;
    private NativeArray<float3>     Output, OutputNormals;
    private NativeArray<float4>     OutputTangents;
    private NativeArray<int>        State;
    private JobHandle Handle; // 예약한 프레임 계산

    private ArmorClothSolver() { }

    // 옷 메쉬로 접촉 계산 자료 만들기 — 쓸 수 없는 메쉬면 null
    public static ArmorClothSolver Create(Mesh mesh, int boneCount, ArmorClothBody body)
    {
        Vector3[]    rest    = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        if (rest.Length == 0 || weights.Length != rest.Length) return null;

        var solver = new ArmorClothSolver();
        var temporary = new List<System.IDisposable>(); // 만드는 동안만 쓰는 배열
        bool built = false;
        try
        {
            built = solver.Build(mesh, rest, weights, boneCount, body, temporary);
        }
        finally
        {
            foreach (System.IDisposable array in temporary) array.Dispose();
            if (!built) solver.Dispose();
        }
        return built ? solver : null;
    }

    private static NativeArray<T> Keep<T>(List<System.IDisposable> temporary, NativeArray<T> array) where T : struct
    {
        temporary.Add(array);
        return array;
    }

    private bool Build(Mesh mesh, Vector3[] rest, BoneWeight[] weights, int boneCount, ArmorClothBody body, List<System.IDisposable> temporary)
    {
        const NativeArrayOptions Raw = NativeArrayOptions.UninitializedMemory;
        int vertexCount = rest.Length;
        Vector3[] normals  = mesh.normals;
        Vector4[] tangents = mesh.tangents;
        HasNormals     = normals.Length == vertexCount;
        HasTangents    = tangents.Length == vertexCount;
        Rest           = new NativeArray<Vector3>(rest, Allocator.Persistent).Reinterpret<float3>();
        SourceNormals  = new NativeArray<Vector3>(normals, Allocator.Persistent).Reinterpret<float3>();
        SourceTangents = new NativeArray<Vector4>(tangents, Allocator.Persistent).Reinterpret<float4>();
        GroupOf        = new NativeArray<int>(vertexCount, Allocator.Persistent, Raw);
        Faces          = new NativeArray<int>(mesh.triangles, Allocator.Persistent);

        // 같은 위치와 웨이트를 가진 UV 이음매는 함께 움직인다.
        NativeArray<BoneWeight> nativeWeights = Keep(temporary, new NativeArray<BoneWeight>(weights, Allocator.TempJob));
        NativeArray<int>        first         = Keep(temporary, new NativeArray<int>(vertexCount, Allocator.TempJob, Raw));
        NativeArray<float3>     normalSums    = Keep(temporary, new NativeArray<float3>(vertexCount, Allocator.TempJob, Raw));
        NativeArray<int>        result        = Keep(temporary, new NativeArray<int>(2, Allocator.TempJob));
        new ArmorClothJobs.GroupJob
        {
            Rest          = Rest,
            SourceNormals = SourceNormals,
            Weights       = nativeWeights,
            HasNormals    = HasNormals,
            BoneCount     = boneCount,
            Slots         = Keep(temporary, new NativeArray<int>(ArmorCellGrid.TableSize(vertexCount), Allocator.TempJob)),
            GroupOf       = GroupOf,
            First         = first,
            NormalSums    = normalSums,
            Result        = result
        }.Run();
        if (result[1] == 0) return false; // 본 번호가 본 목록을 벗어난 메쉬
        int count = result[0];

        Representatives    = new NativeArray<int>(count, Allocator.Persistent, Raw);
        NativeArray<int>.Copy(first, Representatives, count);
        GroupRest          = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        GroupNormals       = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        GroupWeights       = new NativeArray<BoneWeight>(count, Allocator.Persistent, Raw);
        InitialFaceNormals = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        UpdatedFaceNormals = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        NormalRotations    = new NativeArray<quaternion>(count, Allocator.Persistent, Raw);
        NativeArray<bool> candidate = Keep(temporary, new NativeArray<bool>(count, Allocator.TempJob, Raw)); // 접촉 검사 대상 그룹 (기준 자세에서 몸과 가까움)
        new ArmorClothJobs.PrepareJob
        {
            Rest               = Rest,
            NormalSums         = normalSums,
            Weights            = nativeWeights,
            GroupOf            = GroupOf,
            Representatives    = Representatives,
            Faces              = Faces,
            GroupRest          = GroupRest,
            GroupNormals       = GroupNormals,
            InitialFaceNormals = InitialFaceNormals,
            GroupWeights       = GroupWeights,
            Candidate          = candidate
        }.Run();

        // 안감 등 안쪽 면의 접촉 방향을 바깥으로 · 몸과 가까운 그룹 고르기
        if (body.PrepareGuide())
        {
            new ArmorClothJobs.GuideJob
            {
                GroupRest          = GroupRest,
                InitialFaceNormals = InitialFaceNormals,
                BodyCellPoints     = body.GuidePoints,
                BodyNormals        = body.GuideNormals,
                Keys               = body.GuideKeys,
                Ids                = body.GuideIds,
                CellStart          = body.GuideStart,
                Items              = body.GuideItems,
                CellSize           = ArmorClothBody.GuideCell,
                ContactRange       = ContactRange,
                GroupNormals       = GroupNormals,
                Candidate          = candidate
            }.Schedule(count, 64).Complete();
        }

        // 접촉 샘플 — 면 + 정점만, 몸과 가까운 그룹이 포함된 것만 (모서리 샘플은 비용 대비 효과가 작아 뺌)
        NativeArray<int3> samples = Keep(temporary, new NativeArray<int3>(Faces.Length / 3 + count, Allocator.TempJob, Raw));
        new ArmorClothJobs.SampleListJob { Faces = Faces, Candidate = candidate, Samples = samples, Count = result }.Run();
        int sampleCount = result[0];
        ContactSamples = new NativeArray<int3>(sampleCount, Allocator.Persistent, Raw);
        NativeArray<int3>.Copy(samples, ContactSamples, sampleCount);
        Pushes = new NativeArray<float3>(sampleCount, Allocator.Persistent, Raw);

        // 밀어내기를 나눠 줄 이웃 목록
        NativeArray<int3>   keys       = Keep(temporary, new NativeArray<int3>(ArmorCellGrid.TableSize(count), Allocator.TempJob, Raw));
        NativeArray<int>    ids        = Keep(temporary, new NativeArray<int>(keys.Length, Allocator.TempJob, Raw));
        NativeArray<int>    cellStart  = Keep(temporary, new NativeArray<int>(count + 1, Allocator.TempJob, Raw));
        NativeArray<int>    items      = Keep(temporary, new NativeArray<int>(count, Allocator.TempJob, Raw));
        NativeArray<float3> cellPoints = Keep(temporary, new NativeArray<float3>(count, Allocator.TempJob, Raw));
        NativeArray<int>    counts     = Keep(temporary, new NativeArray<int>(count, Allocator.TempJob, Raw));
        new ArmorCellGrid.BuildJob
        {
            Points     = GroupRest,
            CellSize   = FieldRadius,
            Keys       = keys,
            Ids        = ids,
            CellStart  = cellStart,
            Items      = items,
            CellPoints = cellPoints
        }.Run();
        RangeShift = ArmorClothJobs.RangeShift(count);
        Ranges     = ((count - 1) >> RangeShift) + 1;
        RangeStart = new NativeArray<int>((Ranges + 1) * count, Allocator.Persistent, Raw);
        new ArmorClothJobs.NeighborCountJob
        {
            GroupRest  = GroupRest,
            CellPoints = cellPoints,
            Keys       = keys,
            Ids        = ids,
            CellStart  = cellStart,
            Items      = items,
            Radius     = FieldRadius,
            RangeShift = RangeShift,
            Ranges     = Ranges,
            Counts     = counts,
            RangeStart = RangeStart
        }.Schedule(count, 32).Complete();
        NativeArray<int> neighborStart = Keep(temporary, new NativeArray<int>(count + 1, Allocator.TempJob, Raw)); // 그룹별 이웃 목록 — neighborStart[i] ~ neighborStart[i + 1]
        new ArmorClothJobs.NeighborStartJob { Counts = counts, NeighborStart = neighborStart }.Run();
        Neighbors  = new NativeArray<ArmorClothJobs.Neighbor>(neighborStart[count], Allocator.Persistent, Raw);
        BaseWeight = new NativeArray<float>(count, Allocator.Persistent, Raw);
        new ArmorClothJobs.NeighborFillJob
        {
            GroupRest     = GroupRest,
            CellPoints    = cellPoints,
            Keys          = keys,
            Ids           = ids,
            CellStart     = cellStart,
            Items         = items,
            NeighborStart = neighborStart,
            Radius        = FieldRadius,
            RangeShift    = RangeShift,
            Ranges        = Ranges,
            Neighbors     = Neighbors,
            RangeStart    = RangeStart,
            BaseWeight    = BaseWeight
        }.Schedule(count, 32).Complete();

        BoneMatrices   = new NativeArray<Matrix4x4>(boneCount, Allocator.Persistent, Raw);
        SkinMatrices   = new NativeArray<float4x4>(count, Allocator.Persistent, Raw);
        Positions      = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        Directions     = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        Targets        = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        LargestPush    = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        PushSum        = new NativeArray<float4>(count, Allocator.Persistent, Raw);
        PushedGroups   = new NativeArray<int>(count, Allocator.Persistent, Raw);
        ClampedPush    = new NativeArray<float3>(count, Allocator.Persistent, Raw);
        Moved          = new NativeArray<bool>(count, Allocator.Persistent);
        Output         = new NativeArray<float3>(vertexCount, Allocator.Persistent, Raw);
        OutputNormals  = new NativeArray<float3>(SourceNormals.Length, Allocator.Persistent, Raw);
        OutputTangents = new NativeArray<float4>(SourceTangents.Length, Allocator.Persistent, Raw);
        State          = new NativeArray<int>(ArmorClothJobs.StateCount, Allocator.Persistent);
        return true;
    }

    // 이번 자세의 접촉 계산 예약 — boneMatrices: 옷 본마다 캐릭터 기준 공간으로 가는 스키닝 행렬
    public JobHandle Schedule(Matrix4x4[] boneMatrices, int quality, bool wasDeformed, NativeArray<ArmorClothJobs.Capsule> capsules)
    {
        Handle.Complete();
        BoneMatrices.CopyFrom(boneMatrices);
        State[ArmorClothJobs.StateStop]   = 0;
        State[ArmorClothJobs.StateMoved]  = 0;
        State[ArmorClothJobs.StateUpload] = 0;

        JobHandle handle = new ArmorClothJobs.SkinJob
        {
            BoneMatrices       = BoneMatrices.Reinterpret<float4x4>(),
            GroupWeights       = GroupWeights,
            GroupRest          = GroupRest,
            GroupNormals       = GroupNormals,
            InitialFaceNormals = InitialFaceNormals,
            Quality            = quality,
            SkinMatrices       = SkinMatrices,
            Positions          = Positions,
            Targets            = Targets,
            Directions         = Directions
        }.Schedule();
        // Check the cloth edges and faces as well as the vertices bordering each contact.
        for (int pass = 0; pass < PassCount; pass++)
        {
            handle = new ArmorClothJobs.ContactJob
            {
                Samples    = ContactSamples,
                Targets    = Targets,
                Directions = Directions,
                Moved      = Moved,
                Capsules   = capsules,
                State      = State,
                Pass       = pass,
                Pushes     = Pushes
            }.Schedule(ContactSamples.Length, 256, handle);
            handle = new ArmorClothJobs.LargestPushJob
            {
                Samples      = ContactSamples,
                Pushes       = Pushes,
                MaxMove      = MaxMove,
                LargestPush  = LargestPush,
                ClampedPush  = ClampedPush,
                PushedGroups = PushedGroups,
                State        = State
            }.Schedule(handle);
            handle = new ArmorClothJobs.SpreadJob
            {
                Positions       = Positions,
                ClampedPush     = ClampedPush,
                PushedGroups    = PushedGroups,
                RangeStart      = RangeStart,
                State           = State,
                Neighbors       = Neighbors,
                BaseWeight      = BaseWeight,
                MaxMove         = MaxMove,
                PushedInfluence = PushedInfluence,
                RangeShift      = RangeShift,
                PushSum         = PushSum,
                Targets         = Targets,
                Moved           = Moved
            }.Schedule(Ranges, 1, handle);
        }
        Handle = new ArmorClothJobs.FinishJob
        {
            SkinMatrices       = SkinMatrices,
            Positions          = Positions,
            Rest               = Rest,
            SourceNormals      = SourceNormals,
            InitialFaceNormals = InitialFaceNormals,
            SourceTangents     = SourceTangents,
            GroupOf            = GroupOf,
            Representatives    = Representatives,
            Faces              = Faces,
            WasDeformed        = wasDeformed,
            HasNormals         = HasNormals,
            HasTangents        = HasTangents,
            Targets            = Targets,
            Output             = Output,
            OutputNormals      = OutputNormals,
            UpdatedFaceNormals = UpdatedFaceNormals,
            OutputTangents     = OutputTangents,
            NormalRotations    = NormalRotations,
            State              = State
        }.Schedule(handle);
        return Handle;
    }

    // 예약한 계산이 끝나길 기다림 — 메쉬를 다시 올려야 하면 true (deformed: 이번에 밀린 정점이 있는지)
    public bool Complete(out bool deformed)
    {
        Handle.Complete();
        deformed = State[ArmorClothJobs.StateMoved] != 0;
        return State[ArmorClothJobs.StateUpload] != 0;
    }

    // 계산한 정점 · 법선 · 탄젠트를 메쉬에 올림
    public void Upload(Mesh mesh)
    {
        mesh.SetVertices(Output);
        if (!HasNormals) return;
        mesh.SetNormals(OutputNormals);
        if (HasTangents) mesh.SetTangents(OutputTangents);
    }

    public void Dispose()
    {
        Handle.Complete();
        Handle = default;
        if (Rest.IsCreated) Rest.Dispose();
        if (SourceNormals.IsCreated) SourceNormals.Dispose();
        if (SourceTangents.IsCreated) SourceTangents.Dispose();
        if (GroupOf.IsCreated) GroupOf.Dispose();
        if (Representatives.IsCreated) Representatives.Dispose();
        if (Faces.IsCreated) Faces.Dispose();
        if (GroupRest.IsCreated) GroupRest.Dispose();
        if (GroupNormals.IsCreated) GroupNormals.Dispose();
        if (GroupWeights.IsCreated) GroupWeights.Dispose();
        if (InitialFaceNormals.IsCreated) InitialFaceNormals.Dispose();
        if (UpdatedFaceNormals.IsCreated) UpdatedFaceNormals.Dispose();
        if (NormalRotations.IsCreated) NormalRotations.Dispose();
        if (ContactSamples.IsCreated) ContactSamples.Dispose();
        if (Neighbors.IsCreated) Neighbors.Dispose();
        if (RangeStart.IsCreated) RangeStart.Dispose();
        if (BaseWeight.IsCreated) BaseWeight.Dispose();
        if (BoneMatrices.IsCreated) BoneMatrices.Dispose();
        if (SkinMatrices.IsCreated) SkinMatrices.Dispose();
        if (Positions.IsCreated) Positions.Dispose();
        if (Directions.IsCreated) Directions.Dispose();
        if (Targets.IsCreated) Targets.Dispose();
        if (Pushes.IsCreated) Pushes.Dispose();
        if (LargestPush.IsCreated) LargestPush.Dispose();
        if (PushSum.IsCreated) PushSum.Dispose();
        if (PushedGroups.IsCreated) PushedGroups.Dispose();
        if (ClampedPush.IsCreated) ClampedPush.Dispose();
        if (Moved.IsCreated) Moved.Dispose();
        if (Output.IsCreated) Output.Dispose();
        if (OutputNormals.IsCreated) OutputNormals.Dispose();
        if (OutputTangents.IsCreated) OutputTangents.Dispose();
        if (State.IsCreated) State.Dispose();
    }
}
