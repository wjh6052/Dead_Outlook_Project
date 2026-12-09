using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// 옷 맞춤(ArmorBodyFit)의 정점별 계산 — Burst 잡
public static class ArmorBodyFitJobs
{
    // 한 본을 따르는 정점들의 범위 (본 로컬)
    public struct BoneBounds
    {
        public float3 Min, Max;
        public int    Count;
    }

    // 본별 단면 범위 재기 — 가장 크게 따르는 본과 가중치 0.25 이상인 두 번째 본에 넣는다
    [BurstCompile(CompileSynchronously = true)]
    public struct MeasureJob : IJob
    {
        [ReadOnly] public NativeArray<float3>     Vertices;
        [ReadOnly] public NativeArray<BoneWeight> Weights;
        [ReadOnly] public NativeArray<float4x4>   Bind;
        public NativeArray<BoneBounds> Sections; // 본별 범위
        public NativeArray<int>        Valid;    // [0] — 모든 정점의 본 번호가 본 목록 안이면 1

        public void Execute()
        {
            int bones = Bind.Length;
            for (int i = 0; i < bones; i++) Sections[i] = default;

            int valid = 1;
            for (int i = 0; i < Vertices.Length; i++)
            {
                BoneWeight w = Weights[i];
                if (!ArmorFitMath.InRange(w, bones)) { valid = 0; continue; }
                if (w.weight0 > 0f) Add(w.boneIndex0, ArmorFitMath.MultiplyPoint(Bind[w.boneIndex0], Vertices[i]));
                if (w.weight1 >= 0.25f) Add(w.boneIndex1, ArmorFitMath.MultiplyPoint(Bind[w.boneIndex1], Vertices[i]));
            }
            Valid[0] = valid;
        }

        private void Add(int bone, float3 point)
        {
            BoneBounds section = Sections[bone];
            if (section.Count++ == 0) section.Min = section.Max = point;
            else
            {
                section.Min = ArmorFitMath.Min(section.Min, point);
                section.Max = ArmorFitMath.Max(section.Max, point);
            }
            Sections[bone] = section;
        }
    }

    // 본별 보정 행렬을 가중치로 섞어 정점 · 법선 · 탄젠트에 적용
    [BurstCompile(CompileSynchronously = true)]
    public struct DeformJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<BoneWeight> Weights;
        [ReadOnly] public NativeArray<float4x4>   Corrections, NormalMatrices;
        public bool HasNormals, HasTangents;
        public NativeArray<float3> Points, Normals;
        public NativeArray<float4> Tangents;

        public void Execute(int i)
        {
            BoneWeight w = Weights[i];
            float4x4 deform = ArmorFitMath.Blend(Corrections, w);
            Points[i] = ArmorFitMath.MultiplyPoint(deform, Points[i]);

            float3 normal = float3.zero;
            if (HasNormals)
            {
                float4x4 turn = ArmorFitMath.Blend(NormalMatrices, w);
                normal = ArmorFitMath.Normalize(ArmorFitMath.MultiplyVector(turn, Normals[i]));
                Normals[i] = normal;
            }
            if (HasTangents)
            {
                float4 tangent = Tangents[i];
                float3 dir = ArmorFitMath.MultiplyVector(deform, tangent.xyz);
                if (HasNormals) dir = ArmorFitMath.ProjectOnPlane(dir, normal);
                dir = ArmorFitMath.Normalize(dir);
                Tangents[i] = new float4(dir, tangent.w);
            }
        }
    }

    // 옷 정점을 몸 공간(m)으로 옮기기 — UsePose가 꺼져 있으면 이미 몸의 바인드 공간
    [BurstCompile(CompileSynchronously = true)]
    public struct BodyPointJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3>     Points;
        [ReadOnly] public NativeArray<BoneWeight> Weights;
        [ReadOnly] public NativeArray<float4x4>   ToBody;
        public bool  UsePose;
        public float UnitsToMeters;
        [WriteOnly] public NativeArray<float4x4> Poses;      // 정점별 몸 공간 변환 (가중치를 섞기 전) — UsePose일 때만
        [WriteOnly] public NativeArray<float3>   BodyPoints; // 몸 공간 정점 (m)

        public void Execute(int i)
        {
            if (!UsePose)
            {
                BodyPoints[i] = Points[i] * UnitsToMeters;
                return;
            }
            float4x4 pose = ArmorFitMath.Blend(ToBody, Weights[i]);
            Poses[i]      = pose;
            BodyPoints[i] = ArmorFitMath.MultiplyPoint(pose, Points[i]) * UnitsToMeters;
        }
    }

    // 몸 안에 있거나 간격보다 가까운 정점을 몸 밖으로 옮길 양 (몸 공간, m)
    [BurstCompile(CompileSynchronously = true)]
    public struct PushJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> BodyPoints, Surface, SurfaceNormals, Bary;
        [ReadOnly] public NativeArray<int>    Nearest, Triangles;
        public float Gap;
        [WriteOnly] public NativeArray<float3> Pushes;

        public void Execute(int i)
        {
            float3 push    = float3.zero;
            int    nearest = Nearest[i];
            if (nearest >= 0)
            {
                float3 bary = Bary[i];
                int a = Triangles[nearest * 3], b = Triangles[nearest * 3 + 1], c = Triangles[nearest * 3 + 2];
                float3 normal  = ArmorFitMath.Normalize(SurfaceNormals[a] * bary.x + SurfaceNormals[b] * bary.y + SurfaceNormals[c] * bary.z);
                float3 contact = Surface[a] * bary.x + Surface[b] * bary.y + Surface[c] * bary.z;
                float3 delta   = BodyPoints[i] - contact;
                if (!(ArmorFitMath.Dot(delta, normal) >= 0f && ArmorFitMath.SqrMagnitude(delta) >= Gap * Gap))
                    push = normal * Gap - delta;
            }
            Pushes[i] = push;
        }
    }

    // 몸에 가까운 천은 같은 관절 움직임을 따르고 헐거운 부분은 기존 웨이트로 이어진다.
    [BurstCompile(CompileSynchronously = true)]
    public struct FollowJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3>     BodyPoints, Surface, Bary;
        [ReadOnly] public NativeArray<int>        Nearest, Triangles;
        [ReadOnly] public NativeArray<int>        SkinToCloth;  // 몸 본 → 옷 본 (없으면 -1)
        [ReadOnly] public NativeArray<int>        ClothParents; // 옷 본 → 옷 본 목록 안의 부모 (없으면 -1)
        [ReadOnly] public NativeArray<BoneWeight> BodyWeights;
        public NativeArray<BoneWeight> Weights;

        public void Execute(int i)
        {
            int nearest = Nearest[i];
            if (nearest < 0) return;
            float3 bary = Bary[i];
            int a = Triangles[nearest * 3], b = Triangles[nearest * 3 + 1], c = Triangles[nearest * 3 + 2];
            float3 contact = Surface[a] * bary.x + Surface[b] * bary.y + Surface[c] * bary.z;
            float3 delta   = BodyPoints[i] - contact;
            float  follow  = 1f - ArmorFitMath.SmoothStep01(ArmorFitMath.InverseLerp(0.015f, 0.085f, ArmorFitMath.Magnitude(delta)));
            if (!(follow > 0f)) return;

            var bones   = new FixedList128Bytes<int>();   // 넣은 순서를 지키는 본 번호 목록 (최대 16개)
            var amounts = new FixedList128Bytes<float>(); // 본별 가중치 합
            BoneWeight owner = Weights[i]; // 원래 따르던 뼈 — 이 줄기의 몸 가중치만 받음
            AddWeights(ref bones, ref amounts, owner, 1f - follow, false, owner);
            AddWeights(ref bones, ref amounts, BodyWeights[a], follow * bary.x, true, owner);
            AddWeights(ref bones, ref amounts, BodyWeights[b], follow * bary.y, true, owner);
            AddWeights(ref bones, ref amounts, BodyWeights[c], follow * bary.z, true, owner);
            Weights[i] = StrongestWeights(ref bones, ref amounts, owner);
        }

        private void AddWeights(ref FixedList128Bytes<int> bones, ref FixedList128Bytes<float> amounts, in BoneWeight w, float amount, bool fromBody, in BoneWeight owner)
        {
            Add(ref bones, ref amounts, w.boneIndex0, w.weight0, amount, fromBody, owner);
            Add(ref bones, ref amounts, w.boneIndex1, w.weight1, amount, fromBody, owner);
            Add(ref bones, ref amounts, w.boneIndex2, w.weight2, amount, fromBody, owner);
            Add(ref bones, ref amounts, w.boneIndex3, w.weight3, amount, fromBody, owner);
        }

        private void Add(ref FixedList128Bytes<int> bones, ref FixedList128Bytes<float> amounts, int index, float weight, float amount, bool fromBody, in BoneWeight owner)
        {
            if (weight * amount <= 0f) return;
            if (fromBody)
            {
                index = SkinToCloth[index];
                if (index < 0) return;
                if (!IsOwnerChain(index, owner)) return; // 다른 줄기의 뼈 (반대쪽 다리 등)
            }
            else if (index < 0) return;

            for (int k = 0; k < bones.Length; k++)
            {
                if (bones[k] != index) continue;
                amounts[k] = amounts[k] + weight * amount;
                return;
            }
            bones.Add(index);
            amounts.Add(weight * amount);
        }

        // 뼈가 정점이 가장 크게 따르던 뼈와 같은 줄기인지 — 같은 뼈, 그 부모 쪽, 그 자식 쪽 (골반을 조금 따르는 정점이 양쪽 다리를 다 받지 않게 가장 큰 뼈 하나만 기준)
        private bool IsOwnerChain(int bone, in BoneWeight owner)
        {
            int main = owner.boneIndex0;
            float best = owner.weight0;
            if (owner.weight1 > best) { main = owner.boneIndex1; best = owner.weight1; }
            if (owner.weight2 > best) { main = owner.boneIndex2; best = owner.weight2; }
            if (owner.weight3 > best) { main = owner.boneIndex3; }

            for (int b = bone; b >= 0; b = ClothParents[b]) if (b == main) return true; // main이 bone의 부모 쪽 (또는 같은 뼈)
            for (int b = main; b >= 0; b = ClothParents[b]) if (b == bone) return true; // bone이 main의 부모 쪽
            return false;
        }

        private static BoneWeight StrongestWeights(ref FixedList128Bytes<int> bones, ref FixedList128Bytes<float> amounts, in BoneWeight fallback)
        {
            int4   indices = int4.zero;
            float4 weights = float4.zero;
            for (int entry = 0; entry < bones.Length; entry++)
            {
                float value = amounts[entry];
                for (int rank = 0; rank < 4; rank++)
                {
                    if (value <= weights[rank]) continue;
                    for (int next = 3; next > rank; next--)
                    {
                        indices[next] = indices[next - 1];
                        weights[next] = weights[next - 1];
                    }
                    indices[rank] = bones[entry];
                    weights[rank] = value;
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
    }

    // 옮길 양이 있는 정점만 칸별로 묶기 — 퍼뜨릴 때 주변 칸의 정점만 본다
    [BurstCompile(CompileSynchronously = true)]
    public struct SpreadGridJob : IJob
    {
        [ReadOnly] public NativeArray<float3> BodyPoints, Pushes;
        public float CellSize;
        public NativeArray<int3>   Keys;
        public NativeArray<int>    Ids, CellStart, Items;
        public NativeArray<float3> PushedPoints, PushedPushes; // 옮길 양이 있는 정점의 위치 · 옮길 양 (정점 번호 순)
        public NativeArray<float3> CellPoints, CellPushes;     // 같은 값을 칸 순서로 (칸 안은 정점 번호 순)
        public NativeArray<int>    Pushed;                     // [0] — 옮길 양이 있는 정점 수

        public void Execute()
        {
            int pushed = 0;
            for (int i = 0; i < Pushes.Length; i++)
            {
                if (ArmorFitMath.SqrMagnitude(Pushes[i]) < ArmorFitMath.ZeroSqr) continue; // Vector3 == zero 와 같은 기준
                PushedPoints[pushed] = BodyPoints[i];
                PushedPushes[pushed] = Pushes[i];
                pushed++;
            }
            Pushed[0] = pushed;
            if (pushed == 0) return;

            ArmorCellGrid.Build(PushedPoints, pushed, CellSize, Keys, Ids, CellStart, Items);
            for (int k = 0; k < pushed; k++)
            {
                CellPoints[k] = PushedPoints[Items[k]];
                CellPushes[k] = PushedPushes[Items[k]];
            }
        }
    }

    // 옮길 양을 주변 옷감에 퍼뜨려 적용 — 반경 안에서 거리만큼 줄인 가장 큰 값 (안감만 올라가 겉감을 뚫지 않게)
    [BurstCompile(CompileSynchronously = true)]
    public struct SpreadJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3>   BodyPoints, CellPoints, CellPushes;
        [ReadOnly] public NativeArray<float4x4> Poses;
        [ReadOnly] public NativeArray<int3>     Keys;
        [ReadOnly] public NativeArray<int>      Ids, CellStart;
        public bool  UsePose;
        public int   Reach;
        public float CellSize, Radius, UnitsToMeters;
        public NativeArray<float3> Points;

        public void Execute(int i)
        {
            float3 point      = BodyPoints[i];
            float3 best       = float3.zero;
            float  bestLength = 0f;
            int3   center     = ArmorCellGrid.CellOf(point, CellSize);
            for (int x = -Reach; x <= Reach; x++)
            for (int y = -Reach; y <= Reach; y++)
            for (int z = -Reach; z <= Reach; z++)
            {
                int cell = ArmorCellGrid.Find(Keys, Ids, center + new int3(x, y, z));
                if (cell < 0) continue;
                for (int k = CellStart[cell], end = CellStart[cell + 1]; k < end; k++)
                {
                    float distance = ArmorFitMath.Distance(point, CellPoints[k]);
                    if (distance >= Radius) continue;
                    float3 push   = CellPushes[k] * (1f - ArmorFitMath.SmoothStep01(distance / Radius));
                    float  length = ArmorFitMath.SqrMagnitude(push);
                    if (length > bestLength) { best = push; bestLength = length; }
                }
            }
            if (!(bestLength > 0f)) return;
            float3 move = best / UnitsToMeters;
            Points[i] += UsePose ? ArmorFitMath.InverseMultiplyVector(Poses[i], move) : move;
        }
    }

    // 옷 삼각형 가운데를 몸 공간(m)으로
    [BurstCompile(CompileSynchronously = true)]
    public struct TriangleCenterJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> Points;
        [ReadOnly] public NativeArray<int>    Triangles;
        public float Scale; // 단위 변환 / 3
        [WriteOnly] public NativeArray<float3> Centers;

        public void Execute(int index)
        {
            int i = index * 3;
            Centers[index] = (Points[Triangles[i]] + Points[Triangles[i + 1]] + Points[Triangles[i + 2]]) * Scale;
        }
    }

    // 몸 표면보다 낮은 옷 면을 꼭짓점째 올린다 — 꼭짓점마다 걸린 면의 평균만큼
    [BurstCompile(CompileSynchronously = true)]
    public struct TriangleLiftJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Centers, Surface, SurfaceNormals, Bary;
        [ReadOnly] public NativeArray<int>    Nearest, Triangles, ClothTriangles;
        public float Gap, UnitsToMeters;
        public NativeArray<float3> Points, Offsets; // Offsets · Counts는 0으로 시작해 0으로 끝난다
        public NativeArray<int>    Counts;
        public NativeArray<int>    Moved;           // [0] — 올린 면이 있으면 1

        public void Execute()
        {
            bool moved = false;
            for (int index = 0; index < Centers.Length; index++)
            {
                int t = Nearest[index];
                if (t < 0) continue;
                float3 bary = Bary[index];
                int a = Triangles[3 * t], b = Triangles[3 * t + 1], c = Triangles[3 * t + 2];
                float3 normal  = ArmorFitMath.Normalize(SurfaceNormals[a] * bary.x + SurfaceNormals[b] * bary.y + SurfaceNormals[c] * bary.z);
                float3 contact = Surface[a] * bary.x + Surface[b] * bary.y + Surface[c] * bary.z;
                float3 center  = Centers[index];
                float  missing = Gap - ArmorFitMath.Dot(center - contact, normal);
                if (missing <= 0.0002f) continue;

                int i = index * 3;
                int u = ClothTriangles[i], v = ClothTriangles[i + 1], w = ClothTriangles[i + 2];
                float3 offset = normal * (missing / UnitsToMeters);
                Offsets[u] += offset; Offsets[v] += offset; Offsets[w] += offset;
                Counts[u]++; Counts[v]++; Counts[w]++;
                moved = true;
            }
            Moved[0] = moved ? 1 : 0;
            if (!moved) return;
            for (int i = 0; i < Points.Length; i++)
            {
                if (Counts[i] == 0) continue;
                Points[i] += Offsets[i] / Counts[i];
                Offsets[i] = float3.zero;
                Counts[i]  = 0;
            }
        }
    }

    // 같은 위치의 정점(UV 이음매)을 한 그룹으로 묶고 그룹끼리 삼각형으로 이어진 이웃을 모은다
    [BurstCompile(CompileSynchronously = true)]
    public struct DetailGroupJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Original, Fitted;
        [ReadOnly] public NativeArray<int>    Triangles;
        public NativeArray<int>    Slots;                        // 해시 표 (그룹 번호 + 1) — 0으로 시작
        public NativeArray<int>    GroupOf, First;               // 정점 → 그룹 · 그룹의 첫 정점
        public NativeArray<int>    NeighborStart, NeighborCount; // 그룹별 이웃 목록 위치 · 개수
        public NativeArray<int>    NeighborIndex;                // 이웃 그룹 (처음 이어진 순서, 길이 = 삼각형 배열 * 2)
        public NativeArray<float3> Move;                         // 그룹별 맞춤 이동량
        public NativeArray<int>    Groups;                       // [0] — 그룹 수

        public void Execute()
        {
            int count  = Original.Length;
            int mask   = Slots.Length - 1;
            int groups = 0;
            for (int i = 0; i < count; i++)
            {
                float3 point = Original[i];
                for (int slot = (int)(ArmorCellGrid.HashPoint(point) & (uint)mask); ; slot = (slot + 1) & mask)
                {
                    int id = Slots[slot];
                    if (id == 0)
                    {
                        Slots[slot]   = ++groups;
                        First[groups - 1] = i;
                        GroupOf[i]    = groups - 1;
                        break;
                    }
                    float3 other = Original[First[id - 1]];
                    if (other.x == point.x && other.y == point.y && other.z == point.z)
                    {
                        GroupOf[i] = id - 1;
                        break;
                    }
                }
            }
            Groups[0] = groups;

            // 삼각형마다 꼭짓점 그룹에 나머지 둘을 이웃 후보로 — 그룹당 후보 수를 세고 자리를 잡는다
            for (int g = 0; g <= groups; g++) NeighborStart[g] = 0;
            for (int t = 0; t + 2 < Triangles.Length; t += 3)
            {
                NeighborStart[GroupOf[Triangles[t]] + 1]     += 2;
                NeighborStart[GroupOf[Triangles[t + 1]] + 1] += 2;
                NeighborStart[GroupOf[Triangles[t + 2]] + 1] += 2;
            }
            for (int g = 0; g < groups; g++) NeighborStart[g + 1] += NeighborStart[g];
            for (int t = 0; t + 2 < Triangles.Length; t += 3)
            {
                int a = GroupOf[Triangles[t]], b = GroupOf[Triangles[t + 1]], c = GroupOf[Triangles[t + 2]];
                Push(a, b); Push(a, c);
                Push(b, a); Push(b, c);
                Push(c, a); Push(c, b);
            }
            for (int g = groups; g > 0; g--) NeighborStart[g] = NeighborStart[g - 1];
            NeighborStart[0] = 0;

            // 겹친 후보와 자기 자신을 빼고 처음 나온 순서로 남긴다
            for (int g = 0; g < groups; g++)
            {
                int begin = NeighborStart[g], end = NeighborStart[g + 1], write = begin;
                for (int k = begin; k < end; k++)
                {
                    int neighbor = NeighborIndex[k];
                    if (neighbor == g) continue;
                    bool seen = false;
                    for (int j = begin; j < write; j++)
                        if (NeighborIndex[j] == neighbor) { seen = true; break; }
                    if (!seen) NeighborIndex[write++] = neighbor;
                }
                NeighborCount[g] = write - begin;
                Move[g] = Fitted[First[g]] - Original[First[g]];
            }
        }

        private void Push(int group, int neighbor)
        {
            NeighborIndex[NeighborStart[group]++] = neighbor;
        }
    }

    // 맞춤 이동량을 이웃 그룹 평균과 반씩 섞기 (한 번)
    [BurstCompile(CompileSynchronously = true)]
    public struct DetailSmoothJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> Move;
        [ReadOnly] public NativeArray<int>    NeighborStart, NeighborCount, NeighborIndex;
        [WriteOnly] public NativeArray<float3> Next;

        public void Execute(int g)
        {
            int count = NeighborCount[g];
            if (count == 0) { Next[g] = Move[g]; return; }
            float3 sum = float3.zero;
            for (int k = NeighborStart[g], end = k + count; k < end; k++) sum += Move[NeighborIndex[k]];
            Next[g] = ArmorFitMath.Lerp(Move[g], sum / count, 0.5f);
        }
    }

    // 본별 세기를 가중치로 섞어 적용
    [BurstCompile(CompileSynchronously = true)]
    public struct DetailApplyJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3>     Original, Move;
        [ReadOnly] public NativeArray<int>        GroupOf;
        [ReadOnly] public NativeArray<BoneWeight> Weights;
        [ReadOnly] public NativeArray<float>      Strength; // 본별 주름 유지 세기
        public NativeArray<float3> Fitted;

        public void Execute(int i)
        {
            BoneWeight w = Weights[i];
            float s = Strength[w.boneIndex0] * w.weight0 + Strength[w.boneIndex1] * w.weight1
                    + Strength[w.boneIndex2] * w.weight2 + Strength[w.boneIndex3] * w.weight3;
            Fitted[i] = ArmorFitMath.Lerp(Fitted[i], Original[i] + Move[GroupOf[i]], s);
        }
    }

    // 서로 닿아 있는 천의 겉감과 안감에 연속적인 이동량을 적용한다.
    [BurstCompile(CompileSynchronously = true)]
    public struct FieldJob : IJob
    {
        private const float MaxGrid = 1e9f; // 이보다 먼 칸 좌표(또는 NaN)는 칸에 넣지 않는다

        [ReadOnly] public NativeArray<float3> Base; // 이동 전 위치
        public NativeArray<float3> Points;          // 이동 후 위치 → 칸에서 다시 읽은 위치
        public float InverseSize;                   // 1 / 칸 크기

        public void Execute()
        {
            // 칸 수 어림 — 정점이 닿는 칸은 정점 범위의 꼭짓점 칸뿐
            int    count = Base.Length;
            bool   any   = false;
            float3 low   = float3.zero, high = float3.zero;
            for (int i = 0; i < count; i++)
            {
                float3 grid = Base[i] * InverseSize;
                if (!math.all(math.abs(grid) < MaxGrid)) continue;
                if (!any) { low = high = grid; any = true; continue; }
                low  = math.min(low, grid);
                high = math.max(high, grid);
            }
            int     limit    = count * 8;
            double3 span     = math.floor((double3)high) - math.floor((double3)low) + 2.0;
            double  estimate = span.x * span.y * span.z;
            int     maxCells = estimate >= 1.0 && estimate < limit ? (int)estimate : limit;

            var keys = new NativeArray<int3>(ArmorCellGrid.TableSize(maxCells), Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var ids  = new NativeArray<int>(keys.Length, Allocator.Temp);
            var sums = new NativeArray<float4>(maxCells, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            int cells = 0;
            for (int i = 0; i < count; i++)
            {
                float3 grid = Base[i] * InverseSize;
                if (!math.all(math.abs(grid) < MaxGrid)) continue;
                int3   cell     = (int3)math.floor(grid);
                float3 fraction = grid - (float3)cell;
                float4 sample   = new float4(Points[i] - Base[i], 1f);
                for (int corner = 0; corner < 8; corner++)
                {
                    int3  offset = new int3(corner & 1, (corner >> 1) & 1, corner >> 2);
                    float weight = CornerWeight(fraction, offset);
                    if (weight <= 0f) continue;
                    int before = cells;
                    int id = ArmorCellGrid.FindOrAdd(keys, ids, cell + offset, ref cells);
                    float4 sum = cells != before ? float4.zero : sums[id];
                    sums[id] = sum + weight * sample;
                }
            }
            for (int i = 0; i < count; i++)
            {
                float3 grid = Base[i] * InverseSize;
                if (!math.all(math.abs(grid) < MaxGrid)) { Points[i] = float.NaN; continue; }
                int3   cell     = (int3)math.floor(grid);
                float3 fraction = grid - (float3)cell;
                float3 result   = float3.zero;
                for (int corner = 0; corner < 8; corner++)
                {
                    int3 offset = new int3(corner & 1, (corner >> 1) & 1, corner >> 2);
                    int  id     = ArmorCellGrid.Find(keys, ids, cell + offset);
                    if (id < 0) continue;
                    float4 sum = sums[id];
                    if (sum.w > 0f) result += sum.xyz * (CornerWeight(fraction, offset) / sum.w);
                }
                Points[i] = Base[i] + result;
            }
        }

        private static float CornerWeight(float3 fraction, int3 offset)
        {
            return (offset.x == 0 ? 1f - fraction.x : fraction.x)
                 * (offset.y == 0 ? 1f - fraction.y : fraction.y)
                 * (offset.z == 0 ? 1f - fraction.z : fraction.z);
        }
    }
}
