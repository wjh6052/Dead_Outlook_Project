using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshCollider))]
public sealed class AdjustableStoneStairs : MonoBehaviour
{
    private const int OriginalStepCount = 44;
    private const float OriginalHeight = 7.5f;
    private const float OriginalLength = 15.40086f;
    private const float EntryLength = 0.45f, ExitLength = 1.2f, LandingLength = 1.65f;
    private const float StepRise = OriginalHeight / OriginalStepCount;
    private const float StepGoing = (OriginalLength - EntryLength - ExitLength - LandingLength) / (OriginalStepCount - 2);
    private const float LeftEdge = 0.976f;

    [Header("계단 치수")]
    [SerializeField, Delayed, Min(0.1f), InspectorName("계단 전체 길이 (Total Length)")]
    [Tooltip("계단을 직선으로 펼쳤을 때의 목표 로컬 길이(m)입니다. 단과 중간참을 확보하기에 짧으면 필요한 만큼 늘어납니다.")]
    private float TotalLength = OriginalLength;

    [SerializeField, Delayed, Min(0.1f), InspectorName("계단 전체 높이 (Total Height)")]
    [Tooltip("목표 로컬 높이(m)입니다. 실제 단높이 17.05cm로 들어가는 단수만 만들고 마지막 단 높이에서 수평으로 끝납니다.")]
    private float TotalHeight = OriginalHeight;

    [Header("중간 계단참")]
    [SerializeField, Min(0), InspectorName("계단참 개수 (Landing Count)")]
    [Tooltip("상·하단을 제외한 평평한 계단참 수입니다. 실제 단수에 맞춰 구간을 고르게 나누고 참마다 최소 1.65m를 확보합니다.")]
    private int LandingCount = 1;

    [SerializeField, InspectorName("첫 중간참에서 180° 회전 (Switchback at First Landing)")]
    [Tooltip("첫 중간참에서 오른쪽으로 돌아, 올라온 계단 옆을 반대 방향으로 올라갑니다. 중간참이 없으면 직진합니다.")]
    private bool SwitchbackAtFirstLanding;

    [Header("출발·도착 수평부")]
    [SerializeField, Delayed, Min(0.1f), InspectorName("출발 수평 길이 (Lower Landing Length)")]
    [Tooltip("시작점에서 첫 단 앞까지 평평한 구간의 실제 길이(m)입니다.")]
    private float LowerLandingLength = EntryLength;

    [SerializeField, Delayed, Min(0.1f), InspectorName("도착 수평 길이 (Upper Landing Length)")]
    [Tooltip("마지막 한 단의 디딤판 뒤에서 계단 끝까지 이어지는 평평한 구간의 실제 길이(m)입니다.")]
    private float UpperLandingLength = ExitLength;

    [Header("계단 하부")]
    [SerializeField, InspectorName("계단 하부 채우기 (Fill Underside)")]
    [Tooltip("켜면 계단 아래를 출발 바닥의 기초까지 채웁니다. 끄면 계단 경사를 따라 하부를 만듭니다.")]
    private bool FillUnderside;

    [SerializeField, Delayed, Min(0.01f), InspectorName("계단 하부 두께 (Slab Thickness)")]
    [Tooltip("보행면 아래 수직 두께(m)입니다. 하부를 채우면 출발 바닥 아래의 기초 두께로 사용합니다.")]
    private float SlabThickness = 0.34f;

    private float Rise; // 월드 단높이에 대응하는 로컬 높이
    private float LayoutLength; // 양 끝 수평부를 포함한 실제 로컬 길이
    private float TurnStart, TurnEnd; // 펼친 좌표에서 되돌이참의 시작과 끝
    private float ReturnAxisX; // 복귀 구간을 반 바퀴 돌릴 때 사용하는 X축 위치 합
    private bool IsTurned => TurnEnd > TurnStart;
    private Vector2 BuiltScale; // 마지막 생성 시의 높이·진행 방향 배율
    private Matrix4x4 BuiltAxes; // 회전과 위치를 제외한 본체의 월드 축
    private Matrix4x4 CollisionSpace; // 부모의 비균일 배율로 기울어진 축을 물리 메시 좌표로 변환

    [Header("난간")]
    [SerializeField, InspectorName("왼쪽 난간 (Left Railing)")]
    [Tooltip("왼쪽 난간의 표시와 충돌을 함께 켜거나 끕니다.")]
    private bool LeftRailingEnabled = true;

    [SerializeField, InspectorName("오른쪽 난간 (Right Railing)")]
    [Tooltip("오른쪽 난간의 표시와 충돌을 함께 켜거나 끕니다.")]
    private bool RightRailingEnabled = true;

    [SerializeField, InspectorName("도착 끝 모서리 난간 (Arrival Edge Railing)")]
    [Tooltip("켜면 측면 난간이 도착 계단참의 끝 모서리를 따라 반대편까지 이어집니다. 양쪽 난간을 켜면 하나로 연결됩니다.")]
    private bool BendArrivalHandrails;

    [SerializeField, HideInInspector] private StairPart Stone = new StairPart(); // 계단 원본과 보행 충돌면
    [SerializeField, HideInInspector] private StairPart LeftRail = new StairPart(); // 왼쪽 난간
    [SerializeField, HideInInspector] private StairPart RightRail = new StairPart(); // 오른쪽 난간

    private void Reset()
    {
        var body = transform.Find("StoneFlights");
        Stone.Bind(body != null ? body : transform);
        var owner = body != null ? transform : transform.parent;
        var rails = owner != null ? owner.Find("Handrails") : null;
        if (rails != null)
        {
            LeftRail.Bind(rails.Find("Left"));
            RightRail.Bind(rails.Find("Right"));
        }
    }

    private void OnEnable()
    {
        Rebuild();
    }

    private void Update()
    {
        if (Stone.IsBound && Stone.Axes != BuiltAxes)
            Rebuild();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        LandingCount = Mathf.Max(0, LandingCount);
        TotalLength = float.IsFinite(TotalLength) ? Mathf.Max(0.1f, TotalLength) : OriginalLength;
        TotalHeight = float.IsFinite(TotalHeight) ? Mathf.Max(0.1f, TotalHeight) : OriginalHeight;
        LowerLandingLength = float.IsFinite(LowerLandingLength) ? Mathf.Max(0.1f, LowerLandingLength) : EntryLength;
        UpperLandingLength = float.IsFinite(UpperLandingLength) ? Mathf.Max(0.1f, UpperLandingLength) : ExitLength;
        SlabThickness = float.IsFinite(SlabThickness) ? Mathf.Max(0.01f, SlabThickness) : 0.34f;
        UnityEditor.EditorApplication.delayCall -= RebuildAfterEdit;
        UnityEditor.EditorApplication.delayCall += RebuildAfterEdit;
    }

    private void RebuildAfterEdit()
    {
        if (this != null && isActiveAndEnabled)
            Rebuild();
    }
#endif

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall -= RebuildAfterEdit;
#endif
        Stone.Restore();
        LeftRail.Restore();
        RightRail.Restore();
    }

    private void Rebuild()
    {
        if (!gameObject.scene.IsValid() || !Stone.IsBound || !LeftRail.IsBound || !RightRail.IsBound)
            return;

        LeftRail.SetRailEnabled(LeftRailingEnabled);
        RightRail.SetRailEnabled(RightRailingEnabled);

        BuiltAxes = Stone.Axes;
        BuiltScale = new Vector2(BuiltAxes.GetColumn(1).magnitude, BuiltAxes.GetColumn(2).magnitude);
        var scale = Stone.MeshScale;
        if (Mathf.Abs(scale.x) < 0.00001f || Mathf.Abs(scale.y) < 0.00001f || Mathf.Abs(scale.z) < 0.00001f)
            return;
        CollisionSpace = Matrix4x4.Scale(new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)) * BuiltAxes;
        var profile = BuildLayout(out var fronts);
        Stone.Prepare();
        LeftRail.Prepare();
        RightRail.Prepare();
        BuildStone(Stone.Model, fronts, profile);
        BuildCollision(Stone.Collision, profile, false, false);
        Stone.Apply();
        if (CollisionSpace != Matrix4x4.identity)
        {
            Physics.SyncTransforms();
            if (Stone.ColliderIncludesShear())
            {
                // 물리 엔진이 부모의 기울어진 축까지 적용한 경우 이중 보정을 제거한다.
                CollisionSpace = Matrix4x4.identity;
                Stone.Prepare();
                BuildCollision(Stone.Collision, profile, false, false);
                Stone.Apply();
            }
        }
        BuildRail(LeftRail, false, profile, fronts);
        BuildRail(RightRail, true, profile, fronts);
        LeftRail.Apply();
        RightRail.Apply();
    }

    private List<Vector2> BuildLayout(out float[] fronts)
    {
        float height = TotalHeight * BuiltScale.x;
        Rise = StepRise / BuiltScale.x;
        int steps = Mathf.FloorToInt((height + 0.00001f) / StepRise);
        int landings = Mathf.Clamp(LandingCount, 0, Mathf.Max(0, steps - 1));
        int flights = landings + 1;
        float fixedLength = LowerLandingLength + steps * StepGoing + UpperLandingLength;
        float landing = landings > 0 ? Mathf.Max(LandingLength, (TotalLength * BuiltScale.y - fixedLength) / landings) : 0f;
        fronts = new float[steps + 2];
        var profile = new List<Vector2> { Vector2.zero };
        int completed = 0;
        for (int flight = 0; flight < flights && completed < steps; flight++)
        {
            int count = steps / flights + (flight < steps % flights ? 1 : 0);
            float start = LowerLandingLength + completed * StepGoing + flight * landing;
            // 첫 단과 한 단짜리 구간도 수직 턱 없이 오를 수 있게 경사를 연결한다.
            profile.Add(new Vector2(start / BuiltScale.y, completed * Rise));
            for (int i = 0; i < count; i++)
                fronts[completed + i + 1] = (start + i * StepGoing) / BuiltScale.y;
            completed += count;
            profile.Add(new Vector2((start + count * StepGoing) / BuiltScale.y, completed * Rise));
        }
        LayoutLength = (fixedLength + landings * landing) / BuiltScale.y;
        fronts[steps + 1] = LayoutLength;
        profile.Add(new Vector2(LayoutLength, steps * Rise));
        TurnStart = TurnEnd = 0f;
        if (SwitchbackAtFirstLanding && landings > 0)
        {
            TurnStart = profile[2].x;
            TurnEnd = profile[3].x;
            ReturnAxisX = RightEdge(TurnStart) + RightEdge(TurnEnd) + 0.12f / BuiltAxes.GetColumn(0).magnitude;
        }
        return profile;
    }

    private static float WalkHeight(List<Vector2> profile, float z)
    {
        for (int i = 1; i < profile.Count; i++)
        {
            var a = profile[i - 1];
            var b = profile[i];
            if (z <= b.x)
                return Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, z));
        }
        return profile[profile.Count - 1].y;
    }

    private float RightEdge(float z) => Mathf.Lerp(4.283898f, 3.803898f, z / LayoutLength);
    private float RailX(float z, bool right) => right ? RightEdge(z) - 0.095f : LeftEdge + 0.095f;
    private float BottomHeight(float walkHeight) => (FillUnderside ? 0f : walkHeight) - SlabThickness / BuiltScale.x;
    private Vector3 InFlight(Vector3 p, bool returning) => returning
        ? new Vector3(ReturnAxisX - p.x, p.y, TurnStart - (p.z - TurnEnd))
        : p;

    private void AddTurnLanding(Geometry shape, float top)
    {
        float bottom = BottomHeight(top);
        float[] edges = { LeftEdge, RightEdge(TurnStart), ReturnAxisX - RightEdge(TurnEnd), ReturnAxisX - LeftEdge };
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int normalAxis)
        {
            int Point(Vector3 p)
            {
                var uv = normalAxis == 1 ? new Vector2(p.x, p.z) : new Vector2(normalAxis == 0 ? p.z : p.x, p.y);
                return shape.Vertex(p, uv);
            }
            shape.Quad(Point(a), Point(b), Point(c), Point(d), 0);
        }
        for (int i = 0; i < edges.Length - 1; i++)
        {
            float l = edges[i], r = edges[i + 1];
            var a = new Vector3(l, top, TurnStart);
            var b = new Vector3(l, top, TurnEnd);
            var c = new Vector3(r, top, TurnEnd);
            var d = new Vector3(r, top, TurnStart);
            var down = Vector3.up * (bottom - top);
            Face(a, b, c, d, 1);
            Face(d + down, c + down, b + down, a + down, 1);
            Face(b + down, c + down, c, b, 2);
            if (i == 0) Face(a + down, b + down, b, a, 0);
            if (i == 2) Face(d, c, c + down, d + down, 0);
            // 앞면은 두 계단이 연결되는 곳을 열고 두 구간 사이의 틈만 마감한다.
            if (i == 1) Face(a + down, a, d, d + down, 2);
        }
    }

    private void BuildStone(Mesh mesh, float[] fronts, List<Vector2> profile)
    {
        var shape = new Geometry();
        bool returning = false;
        int Pair(float z, float y, bool vertical = false)
        {
            float right = RightEdge(z);
            int left = shape.Vertex(InFlight(new Vector3(LeftEdge, y, z), returning), new Vector2(LeftEdge, vertical ? y : z));
            shape.Vertex(InFlight(new Vector3(right, y, z), returning), new Vector2(right, vertical ? y : z));
            return left;
        }
        void Band(int near, int far, int material = 0)
        {
            shape.Quad(near, far, far + 1, near + 1, material);
        }
        void Side(float z0, float z1, float h, float bevel, float bevelDepth, float bottom0, float bottom1, bool right, bool hasRiser)
        {
            int Point(float z, float y) => shape.Vertex(InFlight(new Vector3(right ? RightEdge(z) : LeftEdge, y, z), returning), new Vector2(z, y));
            int a = Point(z0, bottom0);
            int b = Point(z1, bottom1);
            int c = Point(z1, h);
            int d = Point(z0 + bevelDepth, h);
            if (right) shape.Quad(a, d, c, b); else shape.Quad(a, b, c, d);
            if (hasRiser)
            {
                int e = Point(z0, h - bevel);
                if (right) shape.Triangle(a, e, d); else shape.Triangle(a, d, e);
            }
        }

        int previousBottom = Pair(0f, BottomHeight(0f));
        void Enclose(float z0, float z1, float h, float bevel, float bevelDepth, bool hasRiser)
        {
            float bottom0 = BottomHeight(WalkHeight(profile, z0));
            float bottom1 = BottomHeight(WalkHeight(profile, z1));
            Side(z0, z1, h, bevel, bevelDepth, bottom0, bottom1, false, hasRiser);
            Side(z0, z1, h, bevel, bevelDepth, bottom0, bottom1, true, hasRiser);
            int nextBottom = Pair(z1, bottom1);
            shape.Quad(previousBottom, previousBottom + 1, nextBottom + 1, nextBottom);
            previousBottom = nextBottom;
        }

        float bevelHeight = Mathf.Min(0.007f, Rise * 0.5f);
        int steps = fronts.Length - 2;
        int nextCorner = 1;
        for (int i = 0; i <= steps; i++)
        {
            float z0 = fronts[i], end = fronts[i + 1], h = i * Rise;
            if (IsTurned && !returning && z0 >= TurnEnd)
            {
                returning = true;
                previousBottom = Pair(z0, BottomHeight(profile[3].y));
            }
            while (nextCorner < profile.Count - 1 && profile[nextCorner].x <= z0)
                nextCorner++;
            float z1 = Mathf.Min(end, profile[nextCorner].x);
            float detailScale = Mathf.Min(1f, (z1 - z0) / 0.10f);
            float bevelDepth = i == 0 ? 0f : bevelHeight * detailScale;
            if (i == 0)
                Band(Pair(z0, h), Pair(z1, h));
            else
            {
                Band(Pair(z0, h - Rise, true), Pair(z0, h - bevelHeight, true));
                Band(Pair(z0, h - bevelHeight), Pair(z0 + bevelDepth, h));
                int nose = Pair(z0 + bevelDepth, h);
                int stripStart = Pair(z0 + 0.027f * detailScale, h);
                int stripEnd = Pair(z0 + 0.067f * detailScale, h);
                Band(nose, stripStart);
                Band(stripStart, stripEnd, 1);
                Band(stripEnd, Pair(z1, h));
            }

            Enclose(z0, z1, h, bevelHeight, bevelDepth, i != 0);
            if (z1 < end && !(IsTurned && z1 == TurnStart && end == TurnEnd))
            {
                Band(Pair(z1, h), Pair(end, h));
                Enclose(z1, end, h, 0f, 0f, false);
            }
        }
        float top = steps * Rise;
        Band(Pair(LayoutLength, top, true), Pair(LayoutLength, BottomHeight(top), true));
        returning = false;
        Band(Pair(0f, BottomHeight(0f), true), Pair(0f, 0f, true));
        if (IsTurned) AddTurnLanding(shape, profile[2].y);
        shape.Write(mesh, 2);
    }

    private float RailFinish(List<Vector2> profile) => LayoutLength - Mathf.Min(0.081f, (LayoutLength - profile[profile.Count - 2].x) * 0.5f);

    private void BuildCollision(Mesh mesh, List<Vector2> profile, bool rail, bool right, bool acrossLanding = false)
    {
        var shape = new Geometry();
        void Section(float z, float x0, float x1, float bottom, float top, bool first, bool last, bool returning = false, bool capStart = true)
        {
            int ring = shape.Vertex(InFlight(new Vector3(x0, top, z), returning), Vector2.zero);
            shape.Vertex(InFlight(new Vector3(x1, top, z), returning), Vector2.zero);
            shape.Vertex(InFlight(new Vector3(x1, bottom, z), returning), Vector2.zero);
            shape.Vertex(InFlight(new Vector3(x0, bottom, z), returning), Vector2.zero);
            if (first)
            {
                if (capStart) shape.Quad(ring, ring + 1, ring + 2, ring + 3);
            }
            else
            {
                for (int j = 0; j < 4; j++)
                {
                    int k = (j + 1) % 4;
                    shape.Quad(ring - 4 + j, ring + j, ring + k, ring - 4 + k);
                }
            }
            if (last)
                shape.Quad(ring + 3, ring + 2, ring + 1, ring);
        }
        if (rail && IsTurned)
            BuildTurnRailCollision(shape, profile, right);
        else
        {
            for (int i = 0; i < profile.Count; i++)
            {
                bool first = i == 0, last = i == profile.Count - 1;
                float z = profile[i].x;
                if (rail && first) z = Mathf.Min(0.044f, profile[1].x * 0.5f);
                if (rail && last) z = RailFinish(profile);
                float x0 = rail ? RailX(z, right) - 0.024f : LeftEdge;
                float x1 = rail ? RailX(z, right) + 0.024f : RightEdge(z);
                float y = profile[i].y;
                bool restart = IsTurned && profile[i].x == TurnEnd;
                Section(z, x0, x1, rail ? y - 0.04f : BottomHeight(y), rail ? y + 0.92f : y,
                    first || restart, last, IsTurned && profile[i].x >= TurnEnd, !restart);
            }
        }
        if (!rail && IsTurned) AddTurnLanding(shape, profile[2].y);
        if (acrossLanding)
        {
            float z = RailFinish(profile);
            float halfDepth = Mathf.Min(0.024f, LayoutLength - z);
            float x0 = RailX(z, false) - 0.024f, x1 = RailX(z, true) + 0.024f;
            float y = profile[profile.Count - 1].y;
            Section(z - halfDepth, x0, x1, y - 0.04f, y + 0.92f, true, false, IsTurned);
            Section(z + halfDepth, x0, x1, y - 0.04f, y + 0.92f, false, true, IsTurned);
        }
        if (CollisionSpace != Matrix4x4.identity)
            shape.TransformPositions(CollisionSpace);
        shape.Write(mesh, 1, false);
    }

    private Vector3 LandingRailCorner(bool right, bool returning, float height)
    {
        float z = returning ? TurnEnd : TurnStart;
        var point = InFlight(new Vector3(RailX(z, right), height, z), returning);
        float inset = Mathf.Min(0.095f, (TurnEnd - TurnStart) * 0.25f);
        point.z = right ? TurnStart + inset : TurnEnd - inset;
        return point;
    }

    private void BuildTurnRailCollision(Geometry shape, List<Vector2> profile, bool right)
    {
        var path = new List<Vector3>(profile.Count + 2);
        for (int i = 0; i < profile.Count; i++)
        {
            float z = profile[i].x, y = profile[i].y;
            if (i == 0) z = Mathf.Min(0.044f, profile[1].x * 0.5f);
            if (i == profile.Count - 1) z = RailFinish(profile);
            path.Add(InFlight(new Vector3(RailX(z, right), y, z), z >= TurnEnd));
            if (z == TurnStart)
            {
                path.Add(LandingRailCorner(right, false, y));
                path.Add(LandingRailCorner(right, true, y));
            }
        }

        Vector3 Side(Vector3 span) => Vector3.Cross(Vector3.up, span).normalized;
        for (int i = 0; i < path.Count; i++)
        {
            var before = i == 0 ? path[1] - path[0] : path[i] - path[i - 1];
            var after = i + 1 == path.Count ? before : path[i + 1] - path[i];
            var side = (Side(before) + Side(after)).normalized;
            var offset = side * (0.024f / Vector3.Dot(side, Side(after)));
            var top = path[i] + Vector3.up * 0.92f;
            var bottom = path[i] - Vector3.up * 0.04f;
            int ring = shape.Vertex(top - offset, Vector2.zero);
            shape.Vertex(top + offset, Vector2.zero);
            shape.Vertex(bottom + offset, Vector2.zero);
            shape.Vertex(bottom - offset, Vector2.zero);
            if (i == 0)
                shape.Quad(ring, ring + 1, ring + 2, ring + 3);
            else
            {
                for (int j = 0; j < 4; j++)
                {
                    int k = (j + 1) % 4;
                    shape.Quad(ring - 4 + j, ring + j, ring + k, ring - 4 + k);
                }
            }
            if (i == path.Count - 1) shape.Quad(ring + 3, ring + 2, ring + 1, ring);
        }
    }

    private void BuildRail(StairPart rail, bool right, List<Vector2> profile, float[] fronts)
    {
        var shape = new Geometry();
        Vector3 Point(float z, float offset) => InFlight(new Vector3(RailX(z, right), WalkHeight(profile, z) + offset, z), IsTurned && z >= TurnEnd);

        float start = Mathf.Min(0.044f, profile[1].x * 0.5f);
        float finish = RailFinish(profile);
        float turn = Mathf.Min(0.047f, (finish - start) * 0.05f);
        float firstPost = Mathf.Min(0.205f, LayoutLength * 0.04f);
        bool wrap = BendArrivalHandrails && (right ? RightRailingEnabled : LeftRailingEnabled);
        bool joined = wrap && LeftRailingEnabled && RightRailingEnabled;
        bool ownsEdge = wrap && (!joined || !right);
        float lastPost = wrap ? finish : LayoutLength - Mathf.Min(0.27f, LayoutLength * 0.04f);
        if (IsTurned)
        {
            turn = Mathf.Min(turn, (TurnStart - start) * 0.5f);
            firstPost = Mathf.Min(firstPost, TurnStart * 0.75f);
            lastPost = Mathf.Max(lastPost, TurnEnd + (finish - TurnEnd) * 0.25f);
        }
        float endStart = wrap ? finish - Mathf.Min(0.05f / BuiltScale.y, (finish - profile[profile.Count - 2].x) * 0.5f) : finish;
        float nearX = RailX(finish, right), farX = RailX(finish, !right);
        float topFloor = profile[profile.Count - 1].y;
        void WrapEdge(List<Vector3> path, float height)
        {
            var first = Point(endStart, height);
            var corner = Point(finish, height);
            float afterX = Mathf.MoveTowards(nearX, farX, Mathf.Min(0.05f / BuiltAxes.GetColumn(0).magnitude, Mathf.Abs(farX - nearX) * 0.2f));
            var after = InFlight(new Vector3(afterX, topFloor + height, finish), IsTurned);
            path.Add(first);
            for (int i = 1; i <= 4; i++)
            {
                float t = i * 0.25f;
                path.Add(Vector3.Lerp(Vector3.Lerp(first, corner, t), Vector3.Lerp(corner, after, t), t));
            }
            path.Add(InFlight(new Vector3(joined ? (nearX + farX) * 0.5f : farX, topFloor + height, finish), IsTurned));
        }
        var upper = new List<Vector3> { Point(start, 0.72f), Point(start, 0.85f), Point(start + turn, 0.90f) };
        var lower = new List<Vector3> { Point(firstPost, 0.47f) };
        foreach (var corner in profile)
        {
            if (corner.x > start + turn && corner.x < endStart)
                upper.Add(Point(corner.x, 0.90f));
            if (corner.x > firstPost && corner.x < (wrap ? endStart : lastPost))
                lower.Add(Point(corner.x, 0.47f));
            if (IsTurned && corner.x == TurnStart)
            {
                upper.Add(LandingRailCorner(right, false, corner.y + 0.90f));
                upper.Add(LandingRailCorner(right, true, corner.y + 0.90f));
                lower.Add(LandingRailCorner(right, false, corner.y + 0.47f));
                lower.Add(LandingRailCorner(right, true, corner.y + 0.47f));
            }
        }
        if (wrap)
        {
            WrapEdge(upper, 0.90f);
            WrapEdge(lower, 0.47f);
        }
        else
        {
            upper.Add(Point(finish, 0.90f));
            lower.Add(Point(lastPost, 0.47f));
        }
        shape.Tube(upper, 8, 0.025f, 0, openAtJoin: joined);
        shape.Tube(lower, 6, 0.016f, 0, openAtJoin: joined);

        float[] postRadii = { 0.055f, 0.055f, 0.031f, 0.031f, 0.020f, 0.020f };
        void Post(Vector3 foot, Vector3 head)
        {
            var post = new List<Vector3> {
                foot + Vector3.up * 0.001f, foot + Vector3.up * 0.014f,
                foot + Vector3.up * 0.014f, foot + Vector3.up * 0.041f,
                foot + Vector3.up * 0.041f, head
            };
            shape.Tube(post, 6, 0.020f, 1, postRadii);
        }
        void FlightPost(float z, bool atArrival)
        {
            int tread = 0;
            while (tread < fronts.Length - 2 && z >= fronts[tread + 1])
                tread++;
            float margin = Mathf.Min(0.056f, (fronts[tread + 1] - fronts[tread]) * 0.45f);
            if (!wrap || !atArrival) z = Mathf.Clamp(z, fronts[tread] + margin, fronts[tread + 1] - margin);
            Post(InFlight(new Vector3(RailX(z, right), tread * Rise, z), IsTurned && z >= TurnEnd), Point(z, 0.895f));
        }
        if (IsTurned)
        {
            int inSpans = Mathf.Max(1, Mathf.CeilToInt((TurnStart - firstPost) * BuiltScale.y / 1.2f));
            int outSpans = Mathf.Max(1, Mathf.CeilToInt((lastPost - TurnEnd) * BuiltScale.y / 1.2f));
            for (int i = 0; i < inSpans; i++)
                FlightPost(Mathf.Lerp(firstPost, TurnStart, i / (float)inSpans), false);
            for (int i = 1; i <= outSpans; i++)
                FlightPost(Mathf.Lerp(TurnEnd, lastPost, i / (float)outSpans), i == outSpans);

            float height = WalkHeight(profile, TurnStart);
            var cornerA = LandingRailCorner(right, false, height);
            var cornerB = LandingRailCorner(right, true, height);
            void Supports(Vector3 a, Vector3 b)
            {
                int spans = Mathf.Max(1, Mathf.CeilToInt(BuiltAxes.MultiplyVector(b - a).magnitude / 1.2f));
                for (int i = 1; i <= spans; i++)
                {
                    var foot = Vector3.Lerp(a, b, i / (float)spans);
                    Post(foot, foot + Vector3.up * 0.895f);
                }
            }
            if (!right)
            {
                var mouth = Point(TurnStart, 0f);
                Post(mouth, mouth + Vector3.up * 0.895f);
                Supports(mouth, cornerA);
            }
            else Post(cornerA, cornerA + Vector3.up * 0.895f);
            Supports(cornerA, cornerB);
            if (!right) Supports(cornerB, Point(TurnEnd, 0f));
        }
        else
        {
            for (int i = 0; i < 13; i++)
                FlightPost(Mathf.Lerp(firstPost, lastPost, i / 12f), i == 12);
        }
        if (ownsEdge)
        {
            float width = Mathf.Abs(farX - nearX) * BuiltAxes.GetColumn(0).magnitude;
            int spans = Mathf.Max(1, Mathf.CeilToInt(width / 1.2f));
            int last = joined ? spans - 1 : spans;
            for (int i = 1; i <= last; i++)
            {
                var foot = InFlight(new Vector3(Mathf.Lerp(nearX, farX, i / (float)spans), topFloor, finish), IsTurned);
                Post(foot, foot + Vector3.up * 0.895f);
            }
        }
        shape.Write(rail.Model, 2);
        BuildCollision(rail.Collision, profile, true, right, ownsEdge);
    }

    [Serializable]
    private sealed class StairPart
    {
        [SerializeField] private MeshFilter Filter; // 표시할 대상
        [SerializeField] private MeshCollider Collider; // 충돌 대상
        [SerializeField] private Mesh OriginalModel; // 기본 형태의 메시
        [SerializeField] private Mesh OriginalCollision; // 기본 형태의 충돌 메시
        [NonSerialized] internal Mesh Model; // 현재 인스턴스의 표시 메시
        [NonSerialized] internal Mesh Collision; // 현재 인스턴스의 충돌 메시

        internal bool IsBound => Filter != null && Collider != null && OriginalModel != null && OriginalCollision != null;
        internal Vector3 MeshScale => Filter.transform.lossyScale; // 물리 엔진의 축별 배율
        internal bool ColliderIncludesShear()
        {
            if (!Collider.enabled) return false;
            var t = Collider.transform;
            var center = Collision.bounds.center;
            var actual = Collider.bounds.center;
            var rigid = t.position + t.rotation * Vector3.Scale(t.lossyScale, center);
            return (actual - t.TransformPoint(center)).sqrMagnitude < (actual - rigid).sqrMagnitude;
        }

        internal Matrix4x4 Axes
        {
            get
            {
                var t = Filter.transform;
                var axes = t.localToWorldMatrix;
                axes.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
                return Matrix4x4.Rotate(Quaternion.Inverse(t.rotation)) * axes;
            }
        }

        internal void SetRailEnabled(bool enabled)
        {
            if (Filter.TryGetComponent<MeshRenderer>(out var renderer))
                renderer.enabled = enabled;
            Collider.enabled = enabled;
        }

        internal void Bind(Transform target)
        {
            Restore();
            if (target == null)
                return;
            Filter = target.GetComponent<MeshFilter>();
            Collider = target.GetComponent<MeshCollider>();
            if (Filter != null) OriginalModel = Filter.sharedMesh;
            if (Collider != null) OriginalCollision = Collider.sharedMesh;
        }

        internal void Prepare()
        {
            if (Model == null)
                Model = new Mesh { name = OriginalModel.name + " (Adjustable)", hideFlags = HideFlags.DontSave };
            if (Collision == null)
                Collision = new Mesh { name = OriginalCollision.name + " (Adjustable)", hideFlags = HideFlags.DontSave };
            if (Collider.sharedMesh == Collision)
                Collider.sharedMesh = null;
        }

        internal void Apply()
        {
            Filter.sharedMesh = Model;
            Collider.sharedMesh = Collision;
        }

        internal void Restore()
        {
            if (IsBound)
            {
                if (Filter.sharedMesh == Model || Filter.sharedMesh == null)
                    Filter.sharedMesh = OriginalModel;
                if (Collider.sharedMesh == Collision || Collider.sharedMesh == null)
                    Collider.sharedMesh = OriginalCollision;
            }
            Release(Model);
            Release(Collision);
            Model = null;
            Collision = null;
        }

        private static void Release(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }

    private sealed class Geometry
    {
        private readonly List<Vector3> Positions = new List<Vector3>(); // 로컬 정점
        private readonly List<Vector2> UV = new List<Vector2>(); // 재질 좌표
        private readonly List<int>[] Indices = { new List<int>(), new List<int>() }; // 재질별 삼각형

        internal int Vertex(Vector3 position, Vector2 uv)
        {
            Positions.Add(position);
            UV.Add(uv);
            return Positions.Count - 1;
        }

        internal void Triangle(int a, int b, int c, int material = 0)
        {
            var indices = Indices[material];
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        internal void Quad(int a, int b, int c, int d, int material = 0)
        {
            Triangle(a, b, c, material);
            Triangle(a, c, d, material);
        }

        internal void Tube(List<Vector3> path, int sides, float radius, int material, float[] radii = null, bool openAtJoin = false)
        {
            int first = Positions.Count;
            float distance = 0f;
            Vector3 previousAlong = Vector3.zero, side = Vector3.right;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 incoming = i > 0 ? path[i] - path[i - 1] : Vector3.zero;
                Vector3 outgoing = i + 1 < path.Count ? path[i + 1] - path[i] : Vector3.zero;
                Vector3 along = (incoming.normalized + outgoing.normalized).normalized;
                if (i == 0)
                {
                    var axis = Mathf.Abs(along.x) > 0.99f ? Vector3.up : Vector3.right;
                    side = Vector3.ProjectOnPlane(axis, along).normalized;
                }
                else
                    side = Quaternion.FromToRotation(previousAlong, along) * side;
                // 끝 모서리 중앙에서 양쪽 파이프의 단면 정점을 일치시킨다.
                if (openAtJoin && i == path.Count - 1)
                    side = Vector3.Cross(Vector3.up, along).normalized;
                Vector3 up = Vector3.Cross(along, side);
                previousAlong = along;
                distance += incoming.magnitude;
                int ring = Positions.Count;
                float r = radii == null ? radius : radii[i];
                for (int j = 0; j < sides; j++)
                {
                    float u = (float)j / sides;
                    float angle = u * 2f * Mathf.PI;
                    Vertex(path[i] + r * (Mathf.Cos(angle) * side + Mathf.Sin(angle) * up), new Vector2(u, distance));
                    if (i > 0)
                    {
                        int next = (j + 1) % sides;
                        Quad(ring - sides + j, ring - sides + next, ring + next, ring + j, material);
                    }
                }
            }
            int capCount = openAtJoin ? 1 : 2;
            for (int end = 0; end < capCount; end++)
            {
                int ring = first + end * (path.Count - 1) * sides;
                int cap = Positions.Count;
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * (2f * Mathf.PI / sides);
                    Vertex(Positions[ring + j], Vector2.one * 0.5f + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.5f);
                }
                for (int j = 1; j < sides - 1; j++)
                {
                    if (end == 0) Triangle(cap, cap + j + 1, cap + j, material);
                    else Triangle(cap, cap + j, cap + j + 1, material);
                }
            }
        }

        internal void TransformPositions(Matrix4x4 matrix)
        {
            for (int i = 0; i < Positions.Count; i++)
                Positions[i] = matrix.MultiplyPoint3x4(Positions[i]);
        }

        internal void Write(Mesh mesh, int materialCount, bool render = true)
        {
            mesh.Clear();
            mesh.indexFormat = Positions.Count > ushort.MaxValue
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(Positions);
            mesh.subMeshCount = materialCount;
            for (int i = 0; i < materialCount; i++)
                mesh.SetTriangles(Indices[i], i, false);
            if (render)
            {
                mesh.SetUVs(0, UV);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
            }
            mesh.RecalculateBounds();
        }
    }
}
