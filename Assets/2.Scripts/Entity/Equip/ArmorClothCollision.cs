using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// 애니메이션으로 이동한 옷과 몸 사이의 마찰 없는 단방향 접촉 제약
[ExecuteAlways, DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class ArmorClothCollision : MonoBehaviour
{
    private const float MaxMove = 0.03f; // 한 정점이 밀릴 수 있는 총 거리 (m) — 넘으면 잘못 판단한 접촉으로 보고 줄임

    private static readonly Dictionary<(SkinnedMeshRenderer, Mesh), PosedBody> Bodies = new();
    private SkinnedMeshRenderer Garment;
    private PosedBody Body;
    private Mesh Source, Working;
    private Transform[] Bones;
    private Matrix4x4[] BindPoses, BoneMatrices, SkinMatrices;
    private Vector3[] Rest, GroupNormals, Positions, Directions, Targets, Output;
    private Vector3[] SamplePoints, SampleNormals, Pushes, LargestPush;
    private Vector3[] SourceNormals, OutputNormals, InitialFaceNormals, UpdatedFaceNormals;
    private Vector4[] SourceTangents, OutputTangents;
    private Quaternion[] NormalRotations;
    private (int A, int B, int C)[] ContactSamples;
    private int[] ActiveSamples;
    private bool[] Moved;
    private int LastRevision = -1;
    private int LastQuality;
    private BoneWeight[] Weights;
    private int[] GroupOf, Representatives, Faces;
    private readonly ArmorBodyFit.DisplacementField ContactField = new(); // 현재 자세의 천 이동량

    // 같은 캐릭터에 겹쳐 입은 옷들이 현재 몸의 스키닝과 공간 탐색 자료를 공유한다.
    private sealed class PosedBody
    {
        public readonly SkinnedMeshRenderer Skin;
        public readonly Mesh Original;
        public readonly Surface Shape;
        public int Users;
        public int Revision;
        public Matrix4x4 WorldToCollision;
        private readonly Mesh Baked;
        private readonly List<Vector3> Buffer;
        private readonly Vector3[] Points, Normals;
        private int LastFrame = -1;
        private readonly Transform[] Bones;
        private readonly Matrix4x4[] PreviousPose;
        private readonly float[] ShapeWeights;
        private Matrix4x4 PreviousRoot;
        private int PreviousQuality;

        public PosedBody(SkinnedMeshRenderer skin, Mesh original)
        {
            Skin = skin;
            Original = original;
            Baked = new Mesh { name = "Cloth body surface", hideFlags = HideFlags.HideAndDontSave };
            Points = new Vector3[original.vertexCount];
            Normals = new Vector3[Points.Length];
            Buffer = new List<Vector3>(Points.Length);
            Shape = new Surface(original.triangles, Points.Length);
            Bones = skin.bones;
            PreviousPose = new Matrix4x4[Bones.Length];
            ShapeWeights = new float[original.blendShapeCount];
        }

        public bool Prepare()
        {
            if (Skin == null || Skin.sharedMesh == null || Skin.sharedMesh.vertexCount != Points.Length) return false;
            if (Application.IsPlaying(Skin.gameObject) && LastFrame == Time.frameCount) return true;
            LastFrame = Time.frameCount;
            Matrix4x4 localToWorld = Skin.localToWorldMatrix;
            WorldToCollision = Matrix4x4.TRS(Skin.transform.position, Skin.transform.rotation, Vector3.one).inverse;
            Matrix4x4 localToCollision = WorldToCollision * localToWorld;
            int quality = InfluenceCount(Skin);
            bool changed = Revision == 0 || !PreviousRoot.Equals(localToCollision) || quality != PreviousQuality;
            PreviousRoot = localToCollision;
            PreviousQuality = quality;
            for (int i = 0; i < Bones.Length; i++)
            {
                Matrix4x4 pose = Bones[i] != null ? WorldToCollision * Bones[i].localToWorldMatrix : localToCollision;
                changed |= !PreviousPose[i].Equals(pose);
                PreviousPose[i] = pose;
            }
            for (int i = 0; i < ShapeWeights.Length; i++)
            {
                float value = Skin.GetBlendShapeWeight(i);
                changed |= ShapeWeights[i] != value;
                ShapeWeights[i] = value;
            }
            if (!changed) return true;
            Skin.BakeMesh(Baked);
            Baked.GetVertices(Buffer);
            if (Buffer.Count != Points.Length) return false;
            bool unitScale = localToCollision == Matrix4x4.identity;
            if (unitScale) Buffer.CopyTo(Points);
            else for (int i = 0; i < Points.Length; i++) Points[i] = localToCollision.MultiplyPoint3x4(Buffer[i]);
            Baked.GetNormals(Buffer);
            if (unitScale && Buffer.Count == Normals.Length) Buffer.CopyTo(Normals);
            else
            {
                Matrix4x4 normalMatrix = localToCollision.inverse.transpose;
                for (int i = 0; i < Normals.Length; i++)
                    Normals[i] = i < Buffer.Count ? normalMatrix.MultiplyVector(Buffer[i]).normalized : Vector3.zero;
            }
            Shape.Update(Points, Normals);
            Revision++;
            return true;
        }

        public void Dispose()
        {
            Shape.Dispose();
            ReleaseMesh(Baked);
        }
    }

    public void Initialize(SkinnedMeshRenderer garment, SkinnedMeshRenderer body, Mesh originalBody)
    {
        Clear();
        Garment = garment;
        if (garment == null || body == null || originalBody == null || !originalBody.isReadable) return;
        var key = (body, originalBody);
        if (!Bodies.TryGetValue(key, out Body))
        {
            Body = new PosedBody(body, originalBody);
            Bodies.Add(key, Body);
        }
        Body.Users++;
        SetSourceMesh(garment.sharedMesh);
    }

    public void SetSourceMesh(Mesh mesh)
    {
        if (Garment == null) return;
        if (Source == mesh && Working != null) return;
        Garment.sharedMesh = mesh;
        ReleaseMesh(Working);
        Working = null;
        Source = mesh;
        LastRevision = -1;
        if (mesh == null || !mesh.isReadable || Body == null) return;
        Rest = mesh.vertices;
        SourceNormals = mesh.normals;
        SourceTangents = mesh.tangents;
        OutputNormals = new Vector3[SourceNormals.Length];
        OutputTangents = new Vector4[SourceTangents.Length];
        Weights = mesh.boneWeights;
        Bones = Garment.bones;
        BindPoses = mesh.bindposes;
        if (Rest.Length == 0 || Weights.Length != Rest.Length || Bones.Length == 0 || BindPoses.Length != Bones.Length) return;

        // 같은 위치와 웨이트를 가진 UV 이음매는 함께 움직인다.
        var groups = new Dictionary<(Vector3, BoneWeight), int>(Rest.Length);
        var first = new List<int>(Rest.Length);
        var normals = new List<Vector3>(Rest.Length);
        GroupOf = new int[Rest.Length];
        for (int i = 0; i < Rest.Length; i++)
        {
            var key = (Rest[i], Weights[i]);
            if (!groups.TryGetValue(key, out int group))
            {
                group = first.Count;
                groups.Add(key, group);
                first.Add(i);
                normals.Add(Vector3.zero);
            }
            GroupOf[i] = group;
            if (SourceNormals.Length == Rest.Length) normals[group] += SourceNormals[i];
        }
        GroupNormals = normals.ToArray();
        Representatives = first.ToArray();
        int count = first.Count;
        SkinMatrices = new Matrix4x4[count];
        BoneMatrices = new Matrix4x4[Bones.Length];
        Positions = new Vector3[count];
        Targets = new Vector3[count];
        Directions = new Vector3[count];
        Output = new Vector3[Rest.Length];
        Faces = mesh.triangles;
        for (int i = 0; i < Faces.Length; i++) Faces[i] = GroupOf[Faces[i]];
        var samplesList = new List<(int, int, int)>(Faces.Length * 2);
        var edges = new HashSet<(int, int)>();
        void AddEdge(int a, int b)
        {
            var edge = (Mathf.Min(a, b), Mathf.Max(a, b));
            if (edges.Add(edge)) samplesList.Add((edge.Item1, edge.Item2, -1));
        }
        for (int i = 0; i < Faces.Length; i += 3)
        {
            int a = Faces[i], b = Faces[i + 1], c = Faces[i + 2];
            samplesList.Add((a, b, c));
            AddEdge(a, b);
            AddEdge(b, c);
            AddEdge(c, a);
        }
        for (int i = 0; i < count; i++) samplesList.Add((i, -1, -1));
        ContactSamples = samplesList.ToArray();
        int samples = ContactSamples.Length;
        ActiveSamples = new int[samples];
        Pushes = new Vector3[samples];
        SamplePoints = new Vector3[samples];
        SampleNormals = new Vector3[samples];
        LargestPush = new Vector3[count];
        Moved = new bool[count];
        InitialFaceNormals = new Vector3[count];
        UpdatedFaceNormals = new Vector3[count];
        NormalRotations = new Quaternion[count];
        AccumulateFaceNormals(Rest, InitialFaceNormals);
        OrientGuides(); // 안감 등 안쪽 면의 접촉 방향을 바깥으로
        Working = Instantiate(mesh);
        Working.name = mesh.name + "_Contact";
        Working.hideFlags = HideFlags.HideAndDontSave;
        Working.MarkDynamic();
        Garment.sharedMesh = Working;
    }

    private void LateUpdate()
    {
        if (Application.IsPlaying(gameObject)) SolveContacts();
    }
    private void OnDestroy() => Clear();

    public void SolveContacts()
    {
        if (Working == null || Body == null || !Body.Prepare()) return;
        int quality = InfluenceCount(Garment);
        if (LastRevision == Body.Revision && LastQuality == quality) return;
        LastRevision = Body.Revision;
        LastQuality = quality;
        for (int i = 0; i < Bones.Length; i++)
            BoneMatrices[i] = Body.WorldToCollision * (Bones[i] != null ? Bones[i].localToWorldMatrix * BindPoses[i] : Garment.localToWorldMatrix);
        for (int i = 0; i < Representatives.Length; i++)
        {
            int vertex = Representatives[i];
            Matrix4x4 skin = Matrix4x4.zero;
            BoneWeight w = Weights[vertex];
            if (quality == 1) skin = BoneMatrices[w.boneIndex0];
            else if (quality == 2)
            {
                float sum = Mathf.Max(w.weight0 + w.weight1, 1e-8f);
                Accumulate(ref skin, w.boneIndex0, w.weight0 / sum);
                Accumulate(ref skin, w.boneIndex1, w.weight1 / sum);
            }
            else
            {
                Accumulate(ref skin, w.boneIndex0, w.weight0);
                Accumulate(ref skin, w.boneIndex1, w.weight1);
                Accumulate(ref skin, w.boneIndex2, w.weight2);
                Accumulate(ref skin, w.boneIndex3, w.weight3);
            }
            skin.m33 = 1f;
            SkinMatrices[i] = skin;
            Positions[i] = Targets[i] = skin.MultiplyPoint3x4(Rest[vertex]);
            Vector3 direction = GroupNormals[i].sqrMagnitude > 1e-8f ? GroupNormals[i] : InitialFaceNormals[i];
            Directions[i] = skin.MultiplyVector(direction).normalized;
        }
        ProjectContactSamples();
        for (int i = 0; i < Targets.Length; i++)
        {
            Vector3 delta = Targets[i] - Positions[i];
            Targets[i] = delta.sqrMagnitude > 1e-12f ? SkinMatrices[i].inverse.MultiplyVector(delta) : Vector3.zero;
        }
        for (int i = 0; i < Output.Length; i++) Output[i] = Rest[i] + Targets[GroupOf[i]];
        Working.SetVertices(Output);
        UpdateShading();
    }

    private void ProjectContactSamples()
    {
        // Check the cloth edges and faces as well as the vertices bordering each contact.
        for (int pass = 0; pass < 3; pass++)
        {
            int count = 0;
            for (int i = 0; i < ContactSamples.Length; i++)
            {
                var (a, b, c) = ContactSamples[i];
                if (pass > 0 && !Moved[a] && (b < 0 || !Moved[b]) && (c < 0 || !Moved[c])) continue;
                Vector3 point = Targets[a], normal = Directions[a];
                if (b >= 0) { point += Targets[b]; normal += Directions[b]; }
                if (c >= 0) { point += Targets[c]; normal += Directions[c]; }
                SamplePoints[count] = c >= 0 ? point / 3f : b >= 0 ? point * 0.5f : point;
                SampleNormals[count] = normal.normalized;
                ActiveSamples[count++] = i;
            }
            if (count == 0) break;
            Body.Shape.Contacts(SamplePoints, SampleNormals, count, Pushes);
            System.Array.Clear(LargestPush, 0, LargestPush.Length);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Vector3 push = Pushes[i];
                float magnitude = push.sqrMagnitude;
                if (magnitude < 1e-8f) continue;
                found = true;
                var (a, b, c) = ContactSamples[ActiveSamples[i]];
                if (magnitude > LargestPush[a].sqrMagnitude) LargestPush[a] = push;
                if (b >= 0 && magnitude > LargestPush[b].sqrMagnitude) LargestPush[b] = push;
                if (c >= 0 && magnitude > LargestPush[c].sqrMagnitude) LargestPush[c] = push;
            }
            if (!found) break;
            ContactField.Begin(0.045f);
            for (int i = 0; i < Targets.Length; i++)
            {
                Vector3 push = Vector3.ClampMagnitude(LargestPush[i], MaxMove);
                ContactField.Add(Positions[i], push, push.sqrMagnitude > 1e-8f ? 4f : 1f);
            }
            for (int i = 0; i < Targets.Length; i++)
            {
                Vector3 offset = Targets[i] - Positions[i] + ContactField.Sample(Positions[i]);
                Vector3 target = Positions[i] + Vector3.ClampMagnitude(offset, MaxMove); // 큰 삼각형이 몸을 관통할 때 누적돼 튀는 것 방지
                Moved[i] = (target - Targets[i]).sqrMagnitude > 1e-10f;
                Targets[i] = target;
            }
        }
    }

    private static int InfluenceCount(SkinnedMeshRenderer skin)
    {
        return skin.quality == SkinQuality.Auto ? (int)QualitySettings.skinWeights : (int)skin.quality;
    }

    // 안쪽을 향한 옷 면(안감 등)의 접촉 방향 뒤집기 — 기준 자세에서 가장 가까운 몸 표면 법선과 반대면 바깥으로 (몸을 관통해 반대편으로 밀지 않게)
    private void OrientGuides()
    {
        const float Cell = 0.06f; // 가까운 몸 정점을 찾는 칸 크기 (m) — 주변 1칸까지 검사
        Vector3[] bodyVertices = Body.Original.vertices;
        Vector3[] bodyNormals  = Body.Original.normals;
        if (bodyNormals.Length != bodyVertices.Length) return;

        var grid = new Dictionary<Vector3Int, List<int>>();
        for (int i = 0; i < bodyVertices.Length; i++)
        {
            Vector3Int key = Vector3Int.FloorToInt(bodyVertices[i] / Cell);
            if (!grid.TryGetValue(key, out List<int> list)) grid.Add(key, list = new List<int>());
            list.Add(i);
        }

        for (int g = 0; g < Representatives.Length; g++)
        {
            Vector3    point  = Rest[Representatives[g]];
            Vector3Int center = Vector3Int.FloorToInt(point / Cell);
            int   nearest = -1;
            float best    = float.MaxValue;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if (!grid.TryGetValue(center + new Vector3Int(x, y, z), out List<int> list)) continue;
                foreach (int v in list)
                {
                    float d = (bodyVertices[v] - point).sqrMagnitude;
                    if (d < best) { best = d; nearest = v; }
                }
            }
            if (nearest < 0) continue; // 몸에서 먼 곳 — 접촉 검사 거리 밖

            Vector3 direction = GroupNormals[g].sqrMagnitude > 1e-8f ? GroupNormals[g] : InitialFaceNormals[g];
            if (Vector3.Dot(direction, bodyNormals[nearest]) < 0f) GroupNormals[g] = -direction;
        }
    }

    private void AccumulateFaceNormals(Vector3[] vertices, Vector3[] sums)
    {
        System.Array.Clear(sums, 0, sums.Length);
        for (int i = 0; i < Faces.Length; i += 3)
        {
            int a = Faces[i], b = Faces[i+1], c = Faces[i+2];
            Vector3 p = vertices[Representatives[a]];
            Vector3 n = Vector3.Cross(vertices[Representatives[b]] - p, vertices[Representatives[c]] - p);
            sums[a] += n;
            sums[b] += n;
            sums[c] += n;
        }
    }

    private void UpdateShading()
    {
        if (SourceNormals.Length != Output.Length) return;
        AccumulateFaceNormals(Output, UpdatedFaceNormals);
        for (int i = 0; i < NormalRotations.Length; i++)
        {
            Vector3 from = InitialFaceNormals[i], to = UpdatedFaceNormals[i];
            NormalRotations[i] = from.Equals(to) || from.sqrMagnitude < 1e-16f || to.sqrMagnitude < 1e-16f
                ? Quaternion.identity : Quaternion.FromToRotation(from, to);
        }
        for (int i = 0; i < Output.Length; i++)
        {
            Quaternion turn = NormalRotations[GroupOf[i]];
            OutputNormals[i] = turn * SourceNormals[i];
            if (SourceTangents.Length != Output.Length) continue;
            Vector4 tangent = SourceTangents[i];
            Vector3 axis = turn * new Vector3(tangent.x, tangent.y, tangent.z);
            OutputTangents[i] = new Vector4(axis.x, axis.y, axis.z, tangent.w);
        }
        Working.SetNormals(OutputNormals);
        if (SourceTangents.Length == Output.Length) Working.SetTangents(OutputTangents);
    }

    private void Accumulate(ref Matrix4x4 result, int bone, float weight)
    {
        if (weight <= 0f) return;
        ref Matrix4x4 m = ref BoneMatrices[bone];
        result.m00 += m.m00 * weight;
        result.m01 += m.m01 * weight;
        result.m02 += m.m02 * weight;
        result.m03 += m.m03 * weight;
        result.m10 += m.m10 * weight;
        result.m11 += m.m11 * weight;
        result.m12 += m.m12 * weight;
        result.m13 += m.m13 * weight;
        result.m20 += m.m20 * weight;
        result.m21 += m.m21 * weight;
        result.m22 += m.m22 * weight;
        result.m23 += m.m23 * weight;
    }

    private void Clear()
    {
        if (Garment != null && Working != null && Garment.sharedMesh == Working) Garment.sharedMesh = Source;
        ReleaseMesh(Working);
        Working = null;
        Source = null;
        Garment = null;
        if (Body != null && --Body.Users == 0)
        {
            Bodies.Remove((Body.Skin, Body.Original));
            Body.Dispose();
        }
        Body = null;
    }

    private static void ReleaseMesh(Mesh mesh)
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    // 현재 자세의 몸 삼각형을 색인하고, 옷의 표면 샘플을 병렬로 검사한다.
    private sealed class Surface
    {
        private const int LeafSize = 8;
        private const float SearchDistance = 0.11f; // 몸 안쪽에서 찾을 최대 거리 (m)
        private const float Clearance = 0.003f; // 피부 위의 접촉 간격 (m)

        private struct Node
        {
            public float3 Min, Max;
            public int First, Count; // 잎의 삼각형 범위
            public int Left, Right; // 두 자식의 인덱스
        }

        private NativeArray<int> Indices, Order;
        private NativeArray<Node> Nodes;
        private NativeArray<Vector3> Positions, Normals, Points, Guides, Results;
        private int[] InitialIndices; // 첫 자세에서 트리를 나눈 뒤 해제
        private bool Ready, HasNormals;

        public Surface(int[] triangles, int vertexCount)
        {
            InitialIndices = triangles;
            Indices = new NativeArray<int>(triangles, Allocator.Persistent);
            Positions = new NativeArray<Vector3>(vertexCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            Normals = new NativeArray<Vector3>(vertexCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        public void Update(Vector3[] vertices, Vector3[] normals)
        {
            Ready = vertices != null && vertices.Length == Positions.Length && Indices.Length >= 3;
            if (!Ready) return;
            if (!Nodes.IsCreated) BuildTree(vertices);
            NativeArray<Vector3>.Copy(vertices, Positions);
            HasNormals = normals != null && normals.Length == vertices.Length;
            if (HasNormals) NativeArray<Vector3>.Copy(normals, Normals);

            new RefitJob {
                Positions = Positions.Reinterpret<float3>(), Indices = Indices, Order = Order, Nodes = Nodes
            }.Run();
        }

        public void Contacts(Vector3[] points, Vector3[] directions, int count, Vector3[] pushes)
        {
            if (count <= 0) return;
            if (!Ready)
            {
                System.Array.Clear(pushes, 0, count);
                return;
            }
            if (!Points.IsCreated || Points.Length < count)
            {
                ReleaseSamples();
                int capacity = Mathf.NextPowerOfTwo(count);
                Points = new NativeArray<Vector3>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                Guides = new NativeArray<Vector3>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                Results = new NativeArray<Vector3>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }
            NativeArray<Vector3>.Copy(points, 0, Points, 0, count);
            NativeArray<Vector3>.Copy(directions, 0, Guides, 0, count);
            var job = new ContactJob {
                Points = Points.Reinterpret<float3>(), Guides = Guides.Reinterpret<float3>(), Results = Results.Reinterpret<float3>(),
                Positions = Positions.Reinterpret<float3>(), Normals = Normals.Reinterpret<float3>(), HasNormals = HasNormals,
                Indices = Indices, Order = Order, Nodes = Nodes
            };
            job.Schedule(count, 32).Complete();
            NativeArray<Vector3>.Copy(Results, 0, pushes, 0, count);
        }

        private void BuildTree(Vector3[] vertices)
        {
            int count = InitialIndices.Length / 3;
            var order = new int[count];
            var centers = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
                int t = i * 3;
                centers[i] = (vertices[InitialIndices[t]] + vertices[InitialIndices[t + 1]] + vertices[InitialIndices[t + 2]]) / 3f;
            }
            var comparers = new IComparer<int>[3];
            for (int i = 0; i < 3; i++)
            {
                int axis = i;
                comparers[i] = Comparer<int>.Create((a, b) => centers[a][axis].CompareTo(centers[b][axis]));
            }
            var nodes = new List<Node>(2 * Mathf.NextPowerOfTwo((count + LeafSize - 1) / LeafSize) - 1);
            Split(0, count, order, centers, comparers, nodes);
            Nodes = new NativeArray<Node>(nodes.ToArray(), Allocator.Persistent);
            Order = new NativeArray<int>(order, Allocator.Persistent);
            InitialIndices = null;
        }

        private static int Split(int first, int count, int[] order, Vector3[] centers, IComparer<int>[] comparers, List<Node> nodes)
        {
            int index = nodes.Count;
            nodes.Add(new Node { First = first, Count = count });
            if (count <= LeafSize) return index;
            Vector3 min = centers[order[first]], max = min;
            for (int i = first + 1; i < first + count; i++)
            {
                Vector3 p = centers[order[i]];
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Vector3 size = max - min;
            int axis = size.x >= size.y ? 0 : 1;
            if (size.z > size[axis]) axis = 2;
            System.Array.Sort(order, first, count, comparers[axis]);
            int half = count / 2;
            int left = Split(first, half, order, centers, comparers, nodes);
            int right = Split(first + half, count - half, order, centers, comparers, nodes);
            nodes[index] = new Node { Left = left, Right = right };
            return index;
        }

        private void ReleaseSamples()
        {
            if (Points.IsCreated) Points.Dispose();
            if (Guides.IsCreated) Guides.Dispose();
            if (Results.IsCreated) Results.Dispose();
        }

        public void Dispose()
        {
            ReleaseSamples();
            if (Indices.IsCreated) Indices.Dispose();
            if (Order.IsCreated) Order.Dispose();
            if (Nodes.IsCreated) Nodes.Dispose();
            if (Positions.IsCreated) Positions.Dispose();
            if (Normals.IsCreated) Normals.Dispose();
            Ready = false;
        }

        [BurstCompile]
        private struct RefitJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<int> Indices, Order;
            public NativeArray<Node> Nodes;

            public void Execute()
            {
                for (int n = Nodes.Length - 1; n >= 0; n--)
                {
                    Node node = Nodes[n];
                    if (node.Count > 0)
                    {
                        float3 min = Positions[Indices[Order[node.First] * 3]], max = min;
                        for (int i = node.First; i < node.First + node.Count; i++)
                        {
                            int t = Order[i] * 3;
                            float3 a = Positions[Indices[t]], b = Positions[Indices[t + 1]], c = Positions[Indices[t + 2]];
                            min = math.min(min, math.min(a, math.min(b, c)));
                            max = math.max(max, math.max(a, math.max(b, c)));
                        }
                        node.Min = min;
                        node.Max = max;
                    }
                    else
                    {
                        Node a = Nodes[node.Left], b = Nodes[node.Right];
                        node.Min = math.min(a.Min, b.Min);
                        node.Max = math.max(a.Max, b.Max);
                    }
                    Nodes[n] = node;
                }
            }
        }

        [BurstCompile]
        private struct ContactJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Positions, Normals, Points, Guides;
            [ReadOnly] public NativeArray<int> Indices, Order;
            [ReadOnly] public NativeArray<Node> Nodes;
            [WriteOnly] public NativeArray<float3> Results;
            public bool HasNormals;

            private struct Hit
            {
                public float DistanceSquared;
                public float3 Normal;
                public float SignedDistance;
            }

            public void Execute(int index)
            {
                float3 normal;
                float depth;
                Results[index] = Contact(Points[index], Guides[index], out normal, out depth) ? normal * depth : float3.zero;
            }
            private bool Contact(float3 point, float3 guideNormal, out float3 normal, out float depth)
            {
                normal = float3.zero;
                depth = 0f;

                var hit = new Hit { DistanceSquared = SearchDistance * SearchDistance };
                float outsideSquared = float.MaxValue;
                float reverseInsideSquared = float.MaxValue;
                var stack = new FixedList512Bytes<int>();
                stack.Add(0);
                while (stack.Length != 0)
                {
                    int last = stack.Length - 1;
                    Node node = Nodes[stack[last]];
                    stack.RemoveAt(last);
                    if (DistanceToBoxSquared(point, node) > hit.DistanceSquared) continue;
                    if (node.Count > 0)
                    {
                        for (int i = node.First; i < node.First + node.Count; i++)
                            CheckTriangle(Order[i] * 3, point, guideNormal, ref hit, ref outsideSquared, ref reverseInsideSquared);
                        continue;
                    }
                    float left = DistanceToBoxSquared(point, Nodes[node.Left]);
                    float right = DistanceToBoxSquared(point, Nodes[node.Right]);
                    int near = node.Left, far = node.Right;
                    if (left > right) { near = node.Right; far = node.Left; }
                    if (math.max(left, right) <= hit.DistanceSquared) stack.Add(far);
                    if (math.min(left, right) <= hit.DistanceSquared) stack.Add(near);
                }
                bool crossesMedialAxis = reverseInsideSquared <= hit.DistanceSquared;
                bool deepObliqueContact = hit.SignedDistance < -0.012f && math.dot(guideNormal, hit.Normal) < 0.65f;
                if ((crossesMedialAxis || deepObliqueContact) && math.lengthsq(guideNormal) > 0.25f
                    && outsideSquared >= math.min(reverseInsideSquared, hit.DistanceSquared))
                {
                    normal = math.normalizesafe(guideNormal);
                    if (FindExit(point, normal, out depth)) return true;
                }
                if (math.lengthsq(hit.Normal) == 0f || hit.SignedDistance >= Clearance) return false;
                // 반대쪽 면을 지나 먼 피부를 잘못 밀지 않도록 가까운 외부 표면을 우선한다.
                if (outsideSquared + Clearance * Clearance < hit.DistanceSquared) return false;
                normal = hit.Normal;
                depth = Clearance - hit.SignedDistance;
                return true;
            }

            private static float DistanceToBoxSquared(float3 p, Node node)
            {
                return math.lengthsq(math.max(0f, math.max(node.Min - p, p - node.Max)));
            }

            private void CheckTriangle(int t, float3 point, float3 guide, ref Hit hit, ref float outsideSquared, ref float reverseInsideSquared)
            {
                int ia = Indices[t], ib = Indices[t + 1], ic = Indices[t + 2];
                float3 a = Positions[ia], b = Positions[ib], c = Positions[ic];
                float3 ab = b - a, ac = c - a;
                float3 face = math.cross(ab, ac);
                float areaSquared = math.lengthsq(face);
                if (areaSquared < 1e-18f) return;
                float3 ap = point - a;
                float plane = math.dot(ap, face);
                if (plane * plane > hit.DistanceSquared * areaSquared) return;

                float v = math.dot(math.cross(ap, ac), face) / areaSquared;
                float w = math.dot(math.cross(ab, ap), face) / areaSquared;
                float u = 1f - v - w;
                float3 closest;
                if (u >= 0f && v >= 0f && w >= 0f)
                {
                    closest = a + ab * v + ac * w;
                }
                else
                {
                    // 투영점이 삼각형 밖이면 세 변 중 가장 가까운 점을 사용한다.
                    v = math.saturate(math.dot(ap, ab) / math.lengthsq(ab));
                    w = 0f;
                    closest = a + v * ab;
                    float3 bc = c - b;
                    float along = math.saturate(math.dot(point - b, bc) / math.lengthsq(bc));
                    float3 candidate = b + along * bc;
                    if (math.distancesq(point, candidate) < math.distancesq(point, closest))
                    {
                        closest = candidate;
                        v = 1f - along;
                        w = along;
                    }
                    along = math.saturate(math.dot(ap, ac) / math.lengthsq(ac));
                    candidate = a + along * ac;
                    if (math.distancesq(point, candidate) < math.distancesq(point, closest))
                    {
                        closest = candidate;
                        v = 0f;
                        w = along;
                    }
                    u = 1f - v - w;
                }
                float3 offset = point - closest;
                float distanceSquared = math.lengthsq(offset);
                if (distanceSquared > hit.DistanceSquared) return;
                float3 n = !HasNormals ? float3.zero : Normals[ia] * u + Normals[ib] * v + Normals[ic] * w;
                float lengthSquared = math.lengthsq(n);
                n = lengthSquared > 1e-10f ? n / math.sqrt(lengthSquared) : face / math.sqrt(areaSquared);
                float signed = math.dot(offset, n);
                if (math.dot(guide, n) < -0.2f)
                {
                    if (signed > Clearance) outsideSquared = math.min(outsideSquared, distanceSquared);
                    if (signed < 0f) reverseInsideSquared = math.min(reverseInsideSquared, distanceSquared);
                    return;
                }
                if (distanceSquared == hit.DistanceSquared && math.dot(guide, n) < math.dot(guide, hit.Normal)) return;
                hit.DistanceSquared = distanceSquared;
                hit.Normal = n;
                hit.SignedDistance = signed;
            }

            // 팔다리의 중심을 지나쳤으면 옷의 겉방향에서 가장 먼저 만나는 면이 출구인지 검사한다.
            private bool FindExit(float3 origin, float3 direction, out float depth)
            {
                depth = 0f;
                float nearest = SearchDistance, facing = 0f;
                float3 inverse = new float3(1f / direction.x, 1f / direction.y, 1f / direction.z);
                var stack = new FixedList512Bytes<int>();
                stack.Add(0);
                while (stack.Length != 0)
                {
                    int last = stack.Length - 1;
                    Node node = Nodes[stack[last]];
                    stack.RemoveAt(last);
                    float entry = 0f, exit = nearest;
                    if (!CrossesSlab(origin.x, inverse.x, node.Min.x, node.Max.x, ref entry, ref exit)
                        || !CrossesSlab(origin.y, inverse.y, node.Min.y, node.Max.y, ref entry, ref exit)
                        || !CrossesSlab(origin.z, inverse.z, node.Min.z, node.Max.z, ref entry, ref exit)) continue;
                    if (node.Count == 0)
                    {
                        stack.Add(node.Left);
                        stack.Add(node.Right);
                        continue;
                    }
                    for (int i = node.First; i < node.First + node.Count; i++)
                    {
                        int t = Order[i] * 3;
                        int ia = Indices[t], ib = Indices[t + 1], ic = Indices[t + 2];
                        float3 a = Positions[ia], ab = Positions[ib] - a, ac = Positions[ic] - a;
                        float3 h = math.cross(direction, ac);
                        float det = math.dot(ab, h);
                        if (math.abs(det) < 1e-9f) continue;
                        float3 delta = origin - a;
                        float v = math.dot(delta, h) / det;
                        if (v < 0f || v > 1f) continue;
                        float3 q = math.cross(delta, ab);
                        float w = math.dot(direction, q) / det;
                        if (w < 0f || v + w > 1f) continue;
                        float distance = math.dot(ac, q) / det;
                        if (distance < 0f || distance > nearest) continue;
                        float3 n = math.normalizesafe(math.cross(ab, ac));
                        if (HasNormals && math.dot(n, Normals[ia] * (1f - v - w) + Normals[ib] * v + Normals[ic] * w) < 0f)
                            n = -n;
                        nearest = distance;
                        facing = math.dot(direction, n);
                    }
                }
                if (facing < 0.2f) return false; // 몸 밖에서 다른 팔다리로 들어가는 광선
                depth = nearest + Clearance / facing;
                return true;
            }

            private static bool CrossesSlab(float origin, float inverse, float min, float max, ref float entry, ref float exit)
            {
                if (math.isinf(inverse)) return origin >= min && origin <= max;
                float a = (min - origin) * inverse, b = (max - origin) * inverse;
                entry = math.max(entry, math.min(a, b));
                exit = math.min(exit, math.max(a, b));
                return entry <= exit;
            }
        }
    }


}
