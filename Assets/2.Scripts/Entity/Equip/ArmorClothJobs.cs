using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// 옷-몸 접촉(ArmorClothCollision)의 준비 · 프레임 계산 — Burst 잡
public static class ArmorClothJobs
{
    public const int StateStop   = 0; // 더 밀 곳이 없어 남은 패스를 건너뜀
    public const int StateMoved  = 1; // 이번 계산에서 밀린 그룹이 있음
    public const int StateUpload = 2; // 메쉬를 다시 올려야 함
    public const int StatePushed = 3; // 이번 패스에 밀린 그룹 수
    public const int StateCount  = 4;
    public const int RangeCount  = 64; // 이웃에게 나눠 주기를 병렬로 돌릴 때 그룹 번호를 나누는 구간 수 (최대)
    private const int RangeMinShift = 6; // 한 구간의 그룹은 64개부터 — 작은 옷을 잘게 나누면 잡을 돌리는 비용이 더 큼

    // 구간 크기 (2의 거듭제곱) — 구간 = 그룹 번호 >> shift, 모든 그룹이 RangeCount 구간 안에 들어가게
    public static int RangeShift(int groups)
    {
        int shift = RangeMinShift;
        while ((groups - 1) >> shift >= RangeCount) shift++;
        return shift;
    }

    // 구간의 첫 그룹 번호
    public static int RangeLow(int range, int shift, int groups) => math.min(range << shift, groups);

    // 캐릭터 기준 공간의 캡슐
    public struct Capsule
    {
        public float3 A, B;
        public float  Radius;
    }

    // 밀어내기를 나눠 받는 이웃 그룹과 거리 가중치
    public struct Neighbor
    {
        public int   Index;
        public float Weight;
    }

    // 그룹에 닿은 면의 법선 합 (면이 넓을수록 큼)
    public static void AccumulateFaceNormals(NativeArray<int> faces, NativeArray<int> representatives, NativeArray<float3> vertices, NativeArray<float3> sums)
    {
        for (int i = 0; i < sums.Length; i++) sums[i] = float3.zero;
        for (int i = 0; i + 2 < faces.Length; i += 3)
        {
            int a = faces[i], b = faces[i + 1], c = faces[i + 2];
            float3 p = vertices[representatives[a]];
            float3 n = ArmorFitMath.Cross(vertices[representatives[b]] - p, vertices[representatives[c]] - p);
            sums[a] += n;
            sums[b] += n;
            sums[c] += n;
        }
    }

    // 같은 위치와 웨이트를 가진 UV 이음매는 함께 움직인다.
    [BurstCompile(CompileSynchronously = true)]
    public struct GroupJob : IJob
    {
        [ReadOnly] public NativeArray<float3>     Rest, SourceNormals;
        [ReadOnly] public NativeArray<BoneWeight> Weights;
        public bool HasNormals;
        public int  BoneCount;
        public NativeArray<int>    Slots;      // 해시 표 (그룹 번호 + 1) — 0으로 시작
        public NativeArray<int>    GroupOf;    // 정점 → 그룹
        public NativeArray<int>    First;      // 그룹의 첫 정점
        public NativeArray<float3> NormalSums; // 그룹에 속한 정점 법선의 합
        public NativeArray<int>    Result;     // [0] 그룹 수 · [1] 본 번호가 모두 본 목록 안이면 1

        public void Execute()
        {
            int mask = Slots.Length - 1, groups = 0, valid = 1;
            for (int i = 0; i < Rest.Length; i++)
            {
                float3     point = Rest[i];
                BoneWeight w     = Weights[i];
                if (!ArmorFitMath.InRange(w, BoneCount)) valid = 0;

                uint hash = ArmorCellGrid.HashPoint(point)
                          ^ ArmorCellGrid.Mix((uint)w.boneIndex0 * 0x9E3779B1u ^ (uint)w.boneIndex1 * 0x85EBCA77u
                                            ^ math.asuint(w.weight0 == 0f ? 0f : w.weight0) * 0xC2B2AE3Du);
                for (int slot = (int)(hash & (uint)mask); ; slot = (slot + 1) & mask)
                {
                    int id = Slots[slot];
                    if (id == 0)
                    {
                        Slots[slot]            = ++groups;
                        First[groups - 1]      = i;
                        NormalSums[groups - 1] = float3.zero;
                        GroupOf[i]             = groups - 1;
                        break;
                    }
                    int other = First[id - 1];
                    if (!SamePoint(Rest[other], point) || !SameWeight(Weights[other], w)) continue;
                    GroupOf[i] = id - 1;
                    break;
                }
                if (HasNormals) NormalSums[GroupOf[i]] += SourceNormals[i];
            }
            Result[0] = groups;
            Result[1] = valid;
        }

        private static bool SamePoint(float3 a, float3 b)
        {
            return a.x == b.x && a.y == b.y && a.z == b.z;
        }

        private static bool SameWeight(in BoneWeight a, in BoneWeight b)
        {
            return a.boneIndex0 == b.boneIndex0 && a.boneIndex1 == b.boneIndex1 && a.boneIndex2 == b.boneIndex2 && a.boneIndex3 == b.boneIndex3
                && a.weight0 == b.weight0 && a.weight1 == b.weight1 && a.weight2 == b.weight2 && a.weight3 == b.weight3;
        }
    }

    // 그룹별 기준 위치 · 가중치 · 접촉 방향과 기준 자세의 면 법선
    [BurstCompile(CompileSynchronously = true)]
    public struct PrepareJob : IJob
    {
        [ReadOnly] public NativeArray<float3>     Rest, NormalSums;
        [ReadOnly] public NativeArray<BoneWeight> Weights;
        [ReadOnly] public NativeArray<int>        GroupOf, Representatives;
        public NativeArray<int>        Faces; // 정점 번호로 들어와 그룹 번호로 바뀐다
        public NativeArray<float3>     GroupRest, GroupNormals, InitialFaceNormals;
        public NativeArray<BoneWeight> GroupWeights;
        public NativeArray<bool>       Candidate;

        public void Execute()
        {
            for (int g = 0; g < GroupRest.Length; g++)
            {
                int vertex = Representatives[g];
                GroupRest[g]    = Rest[vertex];
                GroupWeights[g] = Weights[vertex];
                GroupNormals[g] = NormalSums[g];
                Candidate[g]    = true; // 몸 법선이 없어 거리를 못 재면 전부 검사
            }
            for (int i = 0; i < Faces.Length; i++) Faces[i] = GroupOf[Faces[i]];
            AccumulateFaceNormals(Faces, Representatives, Rest, InitialFaceNormals);
        }
    }

    // 안쪽을 향한 옷 면(안감 등)의 접촉 방향 뒤집기 — 기준 자세에서 가장 가까운 몸 표면 법선과 반대면 바깥으로 (몸을 관통해 반대편으로 밀지 않게)
    [BurstCompile(CompileSynchronously = true)]
    public struct GuideJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> GroupRest, InitialFaceNormals;
        [ReadOnly] public NativeArray<float3> BodyCellPoints; // 칸 순서의 몸 정점
        [ReadOnly] public NativeArray<float3> BodyNormals;    // 몸 법선 (정점 번호 순)
        [ReadOnly] public NativeArray<int3>   Keys;
        [ReadOnly] public NativeArray<int>    Ids, CellStart, Items;
        public float CellSize, ContactRange;
        public NativeArray<float3> GroupNormals;
        public NativeArray<bool>   Candidate;

        public void Execute(int g)
        {
            float3 point   = GroupRest[g];
            int3   center  = ArmorCellGrid.CellOf(point, CellSize);
            int    nearest = -1;
            float  best    = float.MaxValue;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                int cell = ArmorCellGrid.Find(Keys, Ids, center + new int3(x, y, z));
                if (cell < 0) continue;
                for (int k = CellStart[cell], end = CellStart[cell + 1]; k < end; k++)
                {
                    float d = ArmorFitMath.SqrMagnitude(BodyCellPoints[k] - point);
                    if (d < best) { best = d; nearest = Items[k]; }
                }
            }
            Candidate[g] = nearest >= 0 && best <= ContactRange * ContactRange; // 몸과 가까운 그룹만 접촉 검사
            if (nearest < 0) return; // 몸에서 먼 곳 — 접촉 검사 거리 밖

            float3 direction = ArmorFitMath.SqrMagnitude(GroupNormals[g]) > 1e-8f ? GroupNormals[g] : InitialFaceNormals[g];
            if (ArmorFitMath.Dot(direction, BodyNormals[nearest]) < 0f) GroupNormals[g] = -direction;
        }
    }

    // 접촉 샘플 — 면 + 정점만, 몸과 가까운 그룹이 포함된 것만 (모서리 샘플은 비용 대비 효과가 작아 뺌)
    [BurstCompile(CompileSynchronously = true)]
    public struct SampleListJob : IJob
    {
        [ReadOnly] public NativeArray<int>  Faces;
        [ReadOnly] public NativeArray<bool> Candidate;
        public NativeArray<int3> Samples; // 그룹 번호 셋 (정점 샘플은 뒤 둘이 -1) — 길이는 면 수 + 그룹 수 이상
        public NativeArray<int>  Count;   // [0] — 샘플 수

        public void Execute()
        {
            int count = 0;
            for (int i = 0; i + 2 < Faces.Length; i += 3)
            {
                int a = Faces[i], b = Faces[i + 1], c = Faces[i + 2];
                if (Candidate[a] || Candidate[b] || Candidate[c]) Samples[count++] = new int3(a, b, c);
            }
            for (int i = 0; i < Candidate.Length; i++)
                if (Candidate[i]) Samples[count++] = new int3(i, -1, -1);
            Count[0] = count;
        }
    }

    // 이웃 목록 만들기 — 기준 자세에서 FieldRadius 안의 그룹과 거리 가중치 (멀수록 작음, 자기 자신 포함), 처음 한 번
    // 이웃 목록 만들기 1 — 그룹별 이웃 수 (전체 · 그룹 번호 구간별)
    [BurstCompile(CompileSynchronously = true)]
    public struct NeighborCountJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> GroupRest, CellPoints;
        [ReadOnly] public NativeArray<int3>   Keys;
        [ReadOnly] public NativeArray<int>    Ids, CellStart, Items;
        public float Radius;
        public int   RangeShift, Ranges; // 구간 = 그룹 번호 >> RangeShift · 쓰는 구간 수
        [WriteOnly] public NativeArray<int> Counts;
        [NativeDisableParallelForRestriction] public NativeArray<int> RangeStart; // [구간 * 그룹 수 + 그룹] — 여기서는 구간별 이웃 수

        public void Execute(int g)
        {
            float3 point  = GroupRest[g];
            int3   center = ArmorCellGrid.CellOf(point, Radius);
            int    count  = 0;
            var    ranges = new FixedList512Bytes<int> { Length = Ranges };
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                int cell = ArmorCellGrid.Find(Keys, Ids, center + new int3(x, y, z));
                if (cell < 0) continue;
                for (int k = CellStart[cell], end = CellStart[cell + 1]; k < end; k++)
                {
                    if (ArmorFitMath.Distance(CellPoints[k], point) >= Radius) continue;
                    count++;
                    int range = Items[k] >> RangeShift;
                    ranges[range] = ranges[range] + 1;
                }
            }
            Counts[g] = count;
            int groups = GroupRest.Length;
            for (int r = 0; r < Ranges; r++) RangeStart[r * groups + g] = ranges[r];
        }
    }

    // 이웃 목록 만들기 2 — 그룹별 이웃 수를 목록 시작 위치로 (NeighborStart[그룹] ~ NeighborStart[그룹 + 1])
    [BurstCompile(CompileSynchronously = true)]
    public struct NeighborStartJob : IJob
    {
        [ReadOnly] public NativeArray<int> Counts;
        public NativeArray<int> NeighborStart;

        public void Execute()
        {
            int total = 0;
            for (int g = 0; g < Counts.Length; g++)
            {
                NeighborStart[g] = total;
                total += Counts[g];
            }
            NeighborStart[Counts.Length] = total;
        }
    }

    // 이웃 목록 만들기 3 — 이웃 그룹과 거리 가중치 (멀수록 작음), 아무도 안 밀렸을 때의 가중치 합. 한 그룹의 이웃은 그룹 번호 구간별로 모아 둔다
    [BurstCompile(CompileSynchronously = true)]
    public struct NeighborFillJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> GroupRest, CellPoints;
        [ReadOnly] public NativeArray<int3>   Keys;
        [ReadOnly] public NativeArray<int>    Ids, CellStart, Items, NeighborStart;
        public float Radius;
        public int   RangeShift, Ranges; // 구간 = 그룹 번호 >> RangeShift · 쓰는 구간 수
        [NativeDisableParallelForRestriction] public NativeArray<Neighbor> Neighbors;
        [NativeDisableParallelForRestriction] public NativeArray<int>      RangeStart; // 구간별 이웃 수 → 구간별 시작 위치 ([구간 수 * 그룹 수 + 그룹] = 끝)
        [WriteOnly] public NativeArray<float> BaseWeight;

        public void Execute(int g)
        {
            int groups = GroupRest.Length;
            var cursor = new FixedList512Bytes<int> { Length = Ranges };
            int at     = NeighborStart[g];
            for (int r = 0; r < Ranges; r++)
            {
                int slot = r * groups + g, count = RangeStart[slot];
                RangeStart[slot] = at;
                cursor[r] = at;
                at += count;
            }
            RangeStart[Ranges * groups + g] = at;

            float3 point  = GroupRest[g];
            int3   center = ArmorCellGrid.CellOf(point, Radius);
            float  sum    = 0f;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                int cell = ArmorCellGrid.Find(Keys, Ids, center + new int3(x, y, z));
                if (cell < 0) continue;
                for (int k = CellStart[cell], end = CellStart[cell + 1]; k < end; k++)
                {
                    float distance = ArmorFitMath.Distance(CellPoints[k], point);
                    if (distance >= Radius) continue;
                    float weight = 1f - distance / Radius;
                    int   index  = Items[k], range = index >> RangeShift;
                    Neighbors[cursor[range]] = new Neighbor { Index = index, Weight = weight };
                    cursor[range] = cursor[range] + 1;
                    sum += weight; // 아무도 안 밀렸을 때 — 모두 비중 1
                }
            }
            BaseWeight[g] = sum;
        }
    }

    // 그룹별 스키닝 행렬과 현재 자세의 위치 · 접촉 방향
    [BurstCompile(CompileSynchronously = true)]
    public struct SkinJob : IJob
    {
        [ReadOnly] public NativeArray<float4x4>   BoneMatrices;
        [ReadOnly] public NativeArray<BoneWeight> GroupWeights;
        [ReadOnly] public NativeArray<float3>     GroupRest, GroupNormals, InitialFaceNormals;
        public int Quality; // 정점당 섞는 본 수 (1 · 2 · 그 밖은 4)
        public NativeArray<float4x4> SkinMatrices;
        public NativeArray<float3>   Positions, Targets, Directions;

        public void Execute()
        {
            for (int i = 0; i < GroupRest.Length; i++)
            {
                BoneWeight w    = GroupWeights[i];
                float4x4   skin = default;
                if (Quality == 1) skin = BoneMatrices[w.boneIndex0];
                else if (Quality == 2)
                {
                    float sum = w.weight0 + w.weight1;
                    if (!(sum > 1e-8f)) sum = 1e-8f;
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
                skin.c3.w = 1f;
                SkinMatrices[i] = skin;

                float3 position = ArmorFitMath.MultiplyPoint(skin, GroupRest[i]);
                Positions[i] = position;
                Targets[i]   = position;
                float3 direction = ArmorFitMath.SqrMagnitude(GroupNormals[i]) > 1e-8f ? GroupNormals[i] : InitialFaceNormals[i];
                Directions[i] = ArmorFitMath.Normalize(ArmorFitMath.MultiplyVector(skin, direction));
            }
        }

        private void Accumulate(ref float4x4 result, int bone, float weight)
        {
            if (weight <= 0f) return;
            float4x4 m = BoneMatrices[bone];
            result.c0 += new float4(m.c0.xyz * weight, 0f);
            result.c1 += new float4(m.c1.xyz * weight, 0f);
            result.c2 += new float4(m.c2.xyz * weight, 0f);
            result.c3 += new float4(m.c3.xyz * weight, 0f);
        }
    }

    // 본 기반 캡슐 목록과 옷 표면 샘플의 접촉을 병렬로 검사한다.
    [BurstCompile(CompileSynchronously = true)]
    public struct ContactJob : IJobParallelFor
    {
        private const float Clearance = 0.003f; // 캡슐 표면 위의 접촉 간격 (m)

        [ReadOnly] public NativeArray<int3>    Samples;
        [ReadOnly] public NativeArray<float3>  Targets, Directions;
        [ReadOnly] public NativeArray<bool>    Moved;
        [ReadOnly] public NativeArray<Capsule> Capsules;
        [ReadOnly] public NativeArray<int>     State;
        public int Pass;
        [WriteOnly] public NativeArray<float3> Pushes;

        public void Execute(int index)
        {
            float3 bestPush = float3.zero;
            int3   sample   = Samples[index];
            int    a = sample.x, b = sample.y, c = sample.z;
            // 두 번째 패스부터는 앞 패스에서 옮겨진 그룹이 걸린 샘플만
            bool active = State[StateStop] == 0 && !(Pass > 0 && !Moved[a] && (b < 0 || !Moved[b]) && (c < 0 || !Moved[c]));
            if (active)
            {
                float3 point = Targets[a], normal = Directions[a];
                if (b >= 0) { point += Targets[b]; normal += Directions[b]; }
                if (c >= 0) { point += Targets[c]; normal += Directions[c]; }
                point = c >= 0 ? point / 3f : b >= 0 ? point * 0.5f : point;
                float3 guide = ArmorFitMath.Normalize(normal);
                bool hasGuide = math.lengthsq(guide) > 0.25f;

                float bestDepth = 0f;
                for (int i = 0; i < Capsules.Length; i++)
                {
                    Capsule cap = Capsules[i];
                    float3 ab = cap.B - cap.A;
                    float abLenSq = math.lengthsq(ab);
                    float t = abLenSq > 1e-10f ? math.saturate(math.dot(point - cap.A, ab) / abLenSq) : 0f;
                    float3 closest = cap.A + ab * t;
                    float3 delta   = point - closest;
                    float  distSq  = math.lengthsq(delta);
                    float  targetR = cap.Radius + Clearance;
                    if (distSq >= targetR * targetR) continue;

                    float  dist = math.sqrt(distSq);
                    float3 dir  = dist > 1e-5f ? delta / dist : math.normalizesafe(guide);
                    if (hasGuide && math.dot(dir, guide) < -0.25f) continue; // 반대쪽 표면으로 오탐 방지

                    float depth = targetR - dist;
                    if (depth > bestDepth)
                    {
                        bestDepth = depth;
                        bestPush  = dir * depth;
                    }
                }
            }
            Pushes[index] = bestPush;
        }
    }

    // 샘플의 밀어내기를 그룹에 모은다 (한 패스) — 밀린 곳이 없으면 남은 패스를 건너뜀
    [BurstCompile(CompileSynchronously = true)]
    public struct LargestPushJob : IJob
    {
        [ReadOnly] public NativeArray<int3>   Samples;
        [ReadOnly] public NativeArray<float3> Pushes;
        public float MaxMove;
        public NativeArray<float3> LargestPush;
        public NativeArray<float3> ClampedPush;  // 밀린 그룹이 이웃에게 나눠 줄 양 (PushedGroups 와 같은 순서)
        public NativeArray<int>    PushedGroups;
        public NativeArray<int>    State;

        public void Execute()
        {
            if (State[StateStop] != 0) return;
            int groups = LargestPush.Length;
            for (int i = 0; i < groups; i++) LargestPush[i] = float3.zero;

            bool found = false;
            for (int i = 0; i < Samples.Length; i++)
            {
                float3 push      = Pushes[i];
                float  magnitude = ArmorFitMath.SqrMagnitude(push);
                if (magnitude < 1e-8f) continue;
                found = true;
                int3 sample = Samples[i];
                int  a = sample.x, b = sample.y, c = sample.z;
                if (magnitude > ArmorFitMath.SqrMagnitude(LargestPush[a])) LargestPush[a] = push;
                if (b >= 0 && magnitude > ArmorFitMath.SqrMagnitude(LargestPush[b])) LargestPush[b] = push;
                if (c >= 0 && magnitude > ArmorFitMath.SqrMagnitude(LargestPush[c])) LargestPush[c] = push;
            }
            if (!found)
            {
                State[StateStop] = 1;
                return;
            }
            State[StateMoved] = 1;

            int pushed = 0;
            for (int i = 0; i < groups; i++)
            {
                if (!(ArmorFitMath.SqrMagnitude(LargestPush[i]) > 1e-8f)) continue;
                PushedGroups[pushed] = i;
                ClampedPush[pushed]  = ArmorFitMath.ClampMagnitude(LargestPush[i], MaxMove);
                pushed++;
            }
            State[StatePushed] = pushed;
        }
    }

    // 밀린 그룹의 밀어내기를 이웃에게 나눠 준 뒤 목표 위치를 옮긴다 (한 패스) — 그룹 번호 구간마다 따로 돌려도 한 그룹이 받는 순서는 같다
    [BurstCompile(CompileSynchronously = true)]
    public struct SpreadJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3>   Positions, ClampedPush;
        [ReadOnly] public NativeArray<int>      PushedGroups, RangeStart, State;
        [ReadOnly] public NativeArray<Neighbor> Neighbors;
        [ReadOnly] public NativeArray<float>    BaseWeight;
        public float MaxMove, PushedInfluence;
        public int   RangeShift;
        [NativeDisableParallelForRestriction] public NativeArray<float4> PushSum; // xyz 이웃에게서 받은 밀어내기 합 · w 밀린 이웃 때문에 늘어난 가중치
        [NativeDisableParallelForRestriction] public NativeArray<float3> Targets;
        [NativeDisableParallelForRestriction] public NativeArray<bool>   Moved;

        public void Execute(int range)
        {
            if (State[StateStop] != 0) return;
            int groups = Targets.Length;
            int low = RangeLow(range, RangeShift, groups), high = RangeLow(range + 1, RangeShift, groups);
            if (low >= high) return;

            // 밀린 그룹만 이웃에게 밀어내기를 나눠 줌 — 이웃 쪽 가중 평균 = PushSum / (BaseWeight + PushWeight), 밀린 그룹 비중 PushedInfluence
            for (int i = low; i < high; i++) PushSum[i] = float4.zero;
            int   pushed = State[StatePushed];
            int   row    = range * groups;
            float extra  = PushedInfluence - 1f; // 비중 1 → PushedInfluence 로 늘어난 몫
            for (int p = 0; p < pushed; p++)
            {
                int group = PushedGroups[p];
                int k = RangeStart[row + group], end = RangeStart[row + groups + group]; // 이 구간에 속한 이웃만
                if (k >= end) continue;
                float3 push = ClampedPush[p];
                for (; k < end; k++)
                {
                    Neighbor neighbor = Neighbors[k];
                    float w = neighbor.Weight;
                    PushSum[neighbor.Index] += new float4(push * (w * PushedInfluence), w * extra);
                }
            }

            for (int i = low; i < high; i++)
            {
                float4 sum    = PushSum[i];
                float3 spread = ArmorFitMath.SqrMagnitude(sum.xyz) > 0f ? sum.xyz / (BaseWeight[i] + sum.w) : float3.zero; // 이웃 가중 평균
                float3 offset = Targets[i] - Positions[i] + spread;
                float3 target = Positions[i] + ArmorFitMath.ClampMagnitude(offset, MaxMove); // 큰 삼각형이 몸을 관통할 때 누적돼 튀는 것 방지
                Moved[i]   = ArmorFitMath.SqrMagnitude(target - Targets[i]) > 1e-10f;
                Targets[i] = target;
            }
        }
    }

    // 밀린 양을 옷 메쉬 좌표로 되돌려 정점 · 법선 · 탄젠트를 만든다
    [BurstCompile(CompileSynchronously = true)]
    public struct FinishJob : IJob
    {
        [ReadOnly] public NativeArray<float4x4> SkinMatrices;
        [ReadOnly] public NativeArray<float3>   Positions, Rest, SourceNormals, InitialFaceNormals;
        [ReadOnly] public NativeArray<float4>   SourceTangents;
        [ReadOnly] public NativeArray<int>      GroupOf, Representatives, Faces;
        public bool WasDeformed, HasNormals, HasTangents;
        public NativeArray<float3>     Targets, Output, OutputNormals, UpdatedFaceNormals;
        public NativeArray<float4>     OutputTangents;
        public NativeArray<quaternion> NormalRotations;
        public NativeArray<int>        State;

        public void Execute()
        {
            if (State[StateMoved] == 0 && !WasDeformed) return; // 충돌 없음 + 이전 프레임도 변형 없음 — 메쉬 재업로드 생략
            State[StateUpload] = 1;

            for (int i = 0; i < Targets.Length; i++)
            {
                float3 delta = Targets[i] - Positions[i];
                Targets[i] = ArmorFitMath.SqrMagnitude(delta) > 1e-12f ? ArmorFitMath.InverseMultiplyVector(SkinMatrices[i], delta) : float3.zero;
            }
            for (int i = 0; i < Output.Length; i++) Output[i] = Rest[i] + Targets[GroupOf[i]];
            if (!HasNormals) return;

            // 면이 기운 만큼 법선 · 탄젠트도 돌린다
            AccumulateFaceNormals(Faces, Representatives, Output, UpdatedFaceNormals);
            for (int i = 0; i < NormalRotations.Length; i++)
            {
                float3 from = InitialFaceNormals[i], to = UpdatedFaceNormals[i];
                NormalRotations[i] = math.all(from == to) || ArmorFitMath.SqrMagnitude(from) < 1e-16f || ArmorFitMath.SqrMagnitude(to) < 1e-16f
                    ? quaternion.identity : ArmorFitMath.FromToRotation(from, to);
            }
            for (int i = 0; i < Output.Length; i++)
            {
                quaternion turn = NormalRotations[GroupOf[i]];
                OutputNormals[i] = ArmorFitMath.Rotate(turn, SourceNormals[i]);
                if (!HasTangents) continue;
                float4 tangent = SourceTangents[i];
                OutputTangents[i] = new float4(ArmorFitMath.Rotate(turn, tangent.xyz), tangent.w);
            }
        }
    }
}
