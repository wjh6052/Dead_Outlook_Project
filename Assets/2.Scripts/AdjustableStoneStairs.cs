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
    private const float EntryLength = 0.45f, ExitLength = 1.2f;
    public const float DefaultLandingLength = 1.65f; // 새 중간참의 실제 길이(m)
    private const float OriginalStepRise = OriginalHeight / OriginalStepCount;
    private const float OriginalStepGoing = (OriginalLength - EntryLength - ExitLength - DefaultLandingLength) / (OriginalStepCount - 2);
    private const float OriginalLeftEdge = 0.976f; // 원본 왼쪽 끝
    private const float OriginalWidth = 4.283898f - OriginalLeftEdge; // 원본 시작 쪽 폭

    public enum EFlightDirection { Straight, Left, Right, Switchback, LeftSwitchback }

    [Serializable]
    public struct Flight
    {
        [Min(0), Tooltip("이 구간의 단수입니다. 0이면 높이를 올리지 않고 연결합니다.")] public int Steps;
        [Tooltip("직전 구간의 진행 방향을 기준으로 고릅니다.")] public EFlightDirection Direction;
        [Min(0f), Tooltip("이 구간 앞에 놓이는 중간참의 실제 길이(m)입니다.")] public float LandingLength;
        [Tooltip("이 구간의 참과 계단 왼쪽에 난간과 충돌면을 만듭니다.")] public bool LeftRailing;
        [Tooltip("이 구간의 참과 계단 오른쪽에 난간과 충돌면을 만듭니다.")] public bool RightRailing;
        internal float RunLength(float stepGoing) => Steps * stepGoing; // 디딤판을 합한 수평 길이(m)
    }

    [SerializeField, HideInInspector] private List<Flight> Flights = new List<Flight> { new Flight { Steps = OriginalStepCount, LandingLength = EntryLength, LeftRailing = true, RightRailing = true } }; // 아래에서 위로 이어지는 구간
    [SerializeField, HideInInspector] private bool HasFlightSettings; // 참과 난간을 구간 목록에 저장했는지 여부
    [SerializeField, HideInInspector] private bool EditedFlights; // 기존 배치의 목록 편집 여부
    [SerializeField, HideInInspector] private bool HasFlightLandingLengths; // 구간별 길이가 저장된 목록인지 여부
    [SerializeField, HideInInspector] private float TotalHeight; // 기존 인스턴스에 저장된 높이

    [Header("계단 치수")]
    [SerializeField, Delayed, Min(0.01f), InspectorName("단높이 (Step Height, cm)")]
    [Tooltip("인접한 두 디딤판 사이의 수직 높이(cm)입니다. 모든 구간에 적용합니다.")]
    private float StepHeightCm = OriginalStepRise * 100f;

    [SerializeField, Delayed, Min(0.01f), InspectorName("디딤판 깊이 (Tread Depth, cm)")]
    [Tooltip("한 단이 진행 방향으로 차지하는 수평 깊이(cm)입니다. 모든 구간에 적용합니다.")]
    private float TreadDepthCm = OriginalStepGoing * 100f;

    [SerializeField, Delayed, Min(1f), InspectorName("계단 폭 (Width)")]
    [Tooltip("모든 계단 구간의 로컬 폭(m)입니다. 가운데를 기준으로 양쪽 가장자리를 같은 거리만큼 조절합니다. 기본 약 3.31m, 최소 1m입니다.")]
    private float Width = OriginalWidth;

    [SerializeField, HideInInspector] private int LandingCount = -1; // 기존 인스턴스에 저장된 중간참 수

    [SerializeField, HideInInspector] private float MiddleLandingLength = DefaultLandingLength; // 이전 씬·프리팹의 공통 참 길이

    [SerializeField, HideInInspector] private bool SwitchbackAtFirstLanding; // 기존 되돌이 계단의 첫 중간참

    [SerializeField, HideInInspector] private float LowerLandingLength = EntryLength; // 기존 배치의 출발 참
    [SerializeField, HideInInspector] private float UpperLandingLength = ExitLength; // 기존 배치의 도착 참

    [Header("계단 하부")]
    [SerializeField, InspectorName("계단 하부 채우기 (Fill Underside)")]
    [Tooltip("켜면 계단 아래를 출발 바닥의 기초까지 채웁니다. 끄면 계단 경사를 따라 하부를 만듭니다.")]
    private bool FillUnderside;

    [SerializeField, Delayed, Min(0.01f), InspectorName("계단 하부 두께 (Slab Thickness)")]
    [Tooltip("보행면 아래 수직 두께(m)입니다. 하부를 채우면 출발 바닥 아래의 기초 두께로 사용합니다.")]
    private float SlabThickness = 0.34f;

    private float StepRise => StepHeightCm / 100f; // 단높이(m)
    private float StepGoing => TreadDepthCm / 100f; // 디딤판 깊이(m)
    private float Rise; // 월드 단높이에 대응하는 로컬 높이
    private float LayoutLength; // 양 끝 수평부를 포함한 실제 로컬 길이
    public float CurrentTotalLength
    {
        get
        {
            var flights = GetFlights();
            float length = 0f;
            for (int i = 0; i < flights.Count; i++)
            {
                length += flights[i].LandingLength;
                length += flights[i].RunLength(StepGoing);
            }
            return length;
        }
    }
    public float CurrentTotalHeight
    {
        get
        {
            var flights = GetFlights();
            int steps = 0;
            for (int i = 0; i < flights.Count; i++)
                steps += flights[i].Steps;
            return steps * StepRise;
        }
    }
    private readonly List<LandingTurn> Turns = new List<LandingTurn>(); // 아래에서 위 순서로 기록한 회전참
    private bool HasLegacyLayout => LandingCount >= 0 || TotalHeight > 0f || SwitchbackAtFirstLanding;
    public bool UsesLegacyFlights => HasLegacyLayout && !EditedFlights;

    private Vector2 BuiltScale; // 마지막 생성 시의 높이·진행 방향 배율
    private Matrix4x4 BuiltAxes; // 회전과 위치를 제외한 본체의 월드 축
    private Matrix4x4 CollisionSpace; // 부모의 비균일 배율로 기울어진 축을 물리 메시 좌표로 변환

    [SerializeField, HideInInspector] private bool LeftRailingEnabled = true; // 기존 배치의 왼쪽 난간
    [SerializeField, HideInInspector] private bool RightRailingEnabled = true; // 기존 배치의 오른쪽 난간

    [Header("난간")]
    [SerializeField, InspectorName("도착 끝 모서리 난간 (Arrival Edge Railing)")]
    [Tooltip("켜면 측면 난간이 도착 계단참의 끝 모서리를 따라 반대편까지 이어집니다. 양쪽 난간을 켜면 하나로 연결됩니다.")]
    private bool BendArrivalHandrails;

    [SerializeField, HideInInspector] private StairPart Stone = new StairPart(); // 계단 원본과 보행 충돌면
    [SerializeField, HideInInspector] private StairPart LeftRail = new StairPart(); // 왼쪽 난간
    [SerializeField, HideInInspector] private StairPart RightRail = new StairPart(); // 오른쪽 난간

    private void Reset()
    {
        HasFlightSettings = true;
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
        StepHeightCm = float.IsFinite(StepHeightCm) ? Mathf.Max(0.01f, StepHeightCm) : OriginalStepRise * 100f;
        TreadDepthCm = float.IsFinite(TreadDepthCm) ? Mathf.Max(0.01f, TreadDepthCm) : OriginalStepGoing * 100f;
        MiddleLandingLength = float.IsFinite(MiddleLandingLength) ? Mathf.Max(0f, MiddleLandingLength) : 0f;
        Width = float.IsFinite(Width) ? Mathf.Max(1f, Width) : OriginalWidth;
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

        BuiltAxes = Stone.Axes;
        BuiltScale = new Vector2(BuiltAxes.GetColumn(1).magnitude, BuiltAxes.GetColumn(2).magnitude);
        var scale = Stone.MeshScale;
        if (Mathf.Abs(scale.x) < 0.00001f || Mathf.Abs(scale.y) < 0.00001f || Mathf.Abs(scale.z) < 0.00001f)
            return;
        CollisionSpace = Matrix4x4.Scale(new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)) * BuiltAxes;
        var leftRanges = new List<Vector2>();
        var rightRanges = new List<Vector2>();
        var profile = BuildLayout(out var fronts, leftRanges, rightRanges);
        Stone.Prepare();
        LeftRail.Prepare();
        RightRail.Prepare();
        if (LayoutLength > 0f)
            BuildStone(Stone.Model, fronts, profile);
        else
            Stone.Model.Clear();
        BuildStoneCollision(Stone.Collision, profile);
        Stone.Apply();
        if (LayoutLength > 0f && CollisionSpace != Matrix4x4.identity)
        {
            Physics.SyncTransforms();
            if (Stone.ColliderIncludesShear())
            {
                // 물리 엔진이 부모의 기울어진 축까지 적용한 경우 이중 보정을 제거한다.
                CollisionSpace = Matrix4x4.identity;
                Stone.Prepare();
                BuildStoneCollision(Stone.Collision, profile);
                Stone.Apply();
            }
        }
        BuildRail(LeftRail, false, leftRanges, rightRanges, profile, fronts);
        BuildRail(RightRail, true, rightRanges, leftRanges, profile, fronts);
        LeftRail.Apply();
        RightRail.Apply();
    }

    private int LegacySteps(float verticalScale) => Mathf.Max(0, Mathf.FloorToInt(
        ((TotalHeight > 0f ? TotalHeight : OriginalHeight) * verticalScale + 0.00001f) / OriginalStepRise));

    private int LegacyLandings(int steps) => Mathf.Clamp(LandingCount >= 0 ? LandingCount : 2, 0, Mathf.Max(0, steps - 1));

    public IReadOnlyList<Flight> GetFlights()
    {
        if (HasFlightSettings && !UsesLegacyFlights) return Flights;

        bool legacy = UsesLegacyFlights;
        bool oldEndpoints = HasLegacyLayout || HasFlightLandingLengths || EditedFlights || Flights.Count > 1 ||
            LowerLandingLength != EntryLength || UpperLandingLength != ExitLength || !LeftRailingEnabled || !RightRailingEnabled || BendArrivalHandrails;
        int steps = legacy ? LegacySteps(Stone.IsBound ? Stone.Axes.GetColumn(1).magnitude : 1f) : 0;
        int count = legacy ? LegacyLandings(steps) + 1 : Flights.Count;
        var result = new List<Flight>(count + 1);
        for (int i = 0; i < count; i++)
        {
            var flight = legacy ? new Flight
            {
                Steps = steps / count + (i < steps % count ? 1 : 0),
                Direction = i == 1 && SwitchbackAtFirstLanding ? EFlightDirection.Switchback : EFlightDirection.Straight
            } : Flights[i];
            if (i == 0) flight.LandingLength = LowerLandingLength;
            else if (legacy || !HasFlightLandingLengths) flight.LandingLength = MiddleLandingLength;
            flight.LeftRailing = LeftRailingEnabled;
            flight.RightRailing = RightRailingEnabled;
            result.Add(flight);
        }
        if (oldEndpoints && UpperLandingLength > 0f)
            result.Add(new Flight { LandingLength = UpperLandingLength, LeftRailing = LeftRailingEnabled, RightRailing = RightRailingEnabled });
        return result;
    }

    private List<Vector2> BuildLayout(out float[] fronts, List<Vector2> leftRanges, List<Vector2> rightRanges)
    {
        var flights = GetFlights();
        Rise = StepRise / BuiltScale.x;
        var distances = new List<float> { 0f };
        var profile = new List<Vector2> { Vector2.zero };
        Turns.Clear();
        int completed = 0;
        float distance = 0f;
        void AddRange(List<Vector2> ranges, float start, float end)
        {
            if (end <= start) return;
            int last = ranges.Count - 1;
            if (last >= 0 && ranges[last].y == start)
                ranges[last] = new Vector2(ranges[last].x, end);
            else
                ranges.Add(new Vector2(start, end));
        }
        var frame = Matrix4x4.identity;
        for (int i = 0; i < flights.Count; i++)
        {
            var flight = flights[i];
            float start = distance / BuiltScale.y;
            distance += flight.LandingLength;
            float end = distance / BuiltScale.y;
            if (i > 0 && end > start && flight.Direction != EFlightDirection.Straight)
            {
                var turn = new LandingTurn(this, start, end, completed * Rise, flight.Direction, frame);
                Turns.Add(turn);
                frame = turn.After;
            }
            int count = flights[i].Steps;
            // 첫 단과 한 단짜리 구간도 수직 턱 없이 오를 수 있게 경사를 연결한다.
            if (end > profile[profile.Count - 1].x)
                profile.Add(new Vector2(end, completed * Rise));
            for (int step = 0; step < count; step++)
                distances.Add((distance + step * StepGoing) / BuiltScale.y);
            completed += count;
            distance += flights[i].RunLength(StepGoing);
            float flightEnd = distance / BuiltScale.y;
            if (count > 0) profile.Add(new Vector2(flightEnd, completed * Rise));
            if (flight.LeftRailing) AddRange(leftRanges, start, flightEnd);
            if (flight.RightRailing) AddRange(rightRanges, start, flightEnd);
        }
        LayoutLength = distance / BuiltScale.y;
        distances.Add(LayoutLength);
        fronts = distances.ToArray();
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

    private float WidthChange => (Width - OriginalWidth) * 0.5f; // 한쪽으로 넓어지는 거리
    private float LeftEdge => OriginalLeftEdge - WidthChange;
    private float RightEdge => LeftEdge + Width;
    private float RailX(bool right) => right ? RightEdge - 0.095f : LeftEdge + 0.095f;
    private float BottomHeight(float walkHeight) => (FillUnderside ? 0f : walkHeight) - SlabThickness / BuiltScale.x;
    private Matrix4x4 FrameAt(float z)
    {
        for (int i = Turns.Count - 1; i >= 0; i--)
            if (z >= Turns[i].End) return Turns[i].After;
        return Matrix4x4.identity;
    }

    private sealed class LandingTurn
    {
        internal readonly float Start, End, Height, Left, Right, Far, ExitNear; // 진입 구간 좌표에서의 참 치수
        internal readonly float ExitFar; // 90° 회전한 출구의 바깥 끝
        internal readonly EFlightDirection Direction; // 다음 계단 방향
        internal bool IsSwitchback => Direction == EFlightDirection.Switchback || Direction == EFlightDirection.LeftSwitchback;
        internal bool TurnsLeft => Direction == EFlightDirection.Left || Direction == EFlightDirection.LeftSwitchback;
        internal readonly Matrix4x4 Before, After; // 진입·출구 구간 좌표 변환
        private readonly float WidthScale; // 폭을 진입 축 길이로 환산하는 비율

        internal LandingTurn(AdjustableStoneStairs stairs, float start, float end, float height, EFlightDirection direction, Matrix4x4 before)
        {
            Start = start;
            End = end;
            Height = height;
            Direction = direction;
            Before = before;
            Left = stairs.LeftEdge;
            Right = stairs.RightEdge;
            WidthScale = stairs.BuiltAxes.GetColumn(0).magnitude / stairs.BuiltScale.y;
            Vector3 origin, target;
            var rotation = Matrix4x4.identity;
            if (IsSwitchback)
            {
                float gap = 0.12f / stairs.BuiltAxes.GetColumn(0).magnitude;
                ExitNear = TurnsLeft ? Left - gap : Right + gap;
                Far = end;
                origin = new Vector3(TurnsLeft ? Left : Right, 0f, end);
                target = new Vector3(ExitNear, 0f, start);
                rotation.m00 = rotation.m22 = -1f;
            }
            else
            {
                float sign = direction == EFlightDirection.Right ? 1f : -1f;
                float exitWidth = (Right - Left) * WidthScale;
                Far = end;
                ExitNear = Mathf.Max(start, end - exitWidth);
                ExitFar = Mathf.Max(end, start + exitWidth);
                origin = new Vector3(sign > 0f ? Left : Right, 0f, end);
                target = new Vector3(sign > 0f ? Right : Left, 0f, ExitFar);
                rotation.m00 = rotation.m22 = 0f;
                rotation.m02 = sign / WidthScale;
                rotation.m20 = -sign * WidthScale;
            }
            After = before * Matrix4x4.Translate(target) * rotation * Matrix4x4.Translate(-origin);
        }

        internal void RailCorners(AdjustableStoneStairs stairs, bool right, float y, List<Vector3> path)
        {
            float x = stairs.RailX(right);
            if (IsSwitchback)
            {
                float inset = Mathf.Min(0.095f, (End - Start) * 0.25f);
                bool inner = right != TurnsLeft;
                float z = inner ? Start + inset : End - inset;
                path.Add(Before.MultiplyPoint3x4(new Vector3(x, y, z)));
                float returnX = ExitNear + (TurnsLeft ? Left : Right) - x;
                path.Add(Before.MultiplyPoint3x4(new Vector3(returnX, y, z)));
            }
            else
            {
                float edgeOffset = Direction == EFlightDirection.Right ? x - Left : Right - x;
                float exitZ = ExitFar - edgeOffset * WidthScale;
                bool outside = right == (Direction == EFlightDirection.Left);
                float cornerZ = outside && ExitFar > Far
                    ? Far - Mathf.Min(edgeOffset * WidthScale, (Far - Start) * 0.25f)
                    : exitZ;
                path.Add(Before.MultiplyPoint3x4(new Vector3(x, y, cornerZ)));
            }
        }
    }

    private void AddTurnLanding(Geometry shape, LandingTurn turn)
    {
        float top = turn.Height, bottom = BottomHeight(top);
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int normalAxis)
        {
            int Point(Vector3 p)
            {
                var uv = normalAxis == 1 ? new Vector2(p.x, p.z) : new Vector2(normalAxis == 0 ? p.z : p.x, p.y);
                return shape.Vertex(turn.Before.MultiplyPoint3x4(p), uv);
            }
            shape.Quad(Point(a), Point(b), Point(c), Point(d), 0);
        }
        void Panel(float l, float r, float near, float farLeft, float farRight, bool leftWall, bool rightWall, bool nearWall, bool farWall)
        {
            var a = new Vector3(l, top, near);
            var b = new Vector3(l, top, farLeft);
            var c = new Vector3(r, top, farRight);
            var d = new Vector3(r, top, near);
            var down = Vector3.up * (bottom - top);
            Face(a, b, c, d, 1);
            Face(d + down, c + down, b + down, a + down, 1);
            if (farWall) Face(b + down, c + down, c, b, 2);
            if (leftWall) Face(a + down, b + down, b, a, 0);
            if (rightWall) Face(d, c, c + down, d + down, 0);
            if (nearWall) Face(a + down, a, d, d + down, 2);
        }
        if (turn.IsSwitchback)
        {
            // 앞면은 두 계단이 연결되는 곳을 열고 두 구간 사이의 틈만 마감한다.
            float gapLeft = turn.TurnsLeft ? turn.ExitNear : turn.Right;
            float gapRight = turn.TurnsLeft ? turn.Left : turn.ExitNear;
            Panel(gapLeft - Width, gapLeft, turn.Start, turn.Far, turn.Far, true, false, false, true);
            Panel(gapLeft, gapRight, turn.Start, turn.Far, turn.Far, false, false, true, true);
            Panel(gapRight, gapRight + Width, turn.Start, turn.Far, turn.Far, false, true, false, true);
        }
        else
        {
            if (turn.ExitNear > turn.Start)
                Panel(turn.Left, turn.Right, turn.Start, turn.ExitNear, turn.ExitNear, true, true, false, false);
            // 짧은 참은 출구 쪽 모서리만 연장해 다음 구간의 전폭과 같은 변을 공유한다.
            bool exitsRight = turn.Direction == EFlightDirection.Right;
            Panel(turn.Left, turn.Right, turn.ExitNear, exitsRight ? turn.Far : turn.ExitFar,
                exitsRight ? turn.ExitFar : turn.Far, exitsRight, !exitsRight, false, true);
        }
    }

    private void BuildStone(Mesh mesh, float[] fronts, List<Vector2> profile)
    {
        var shape = new Geometry();
        var frame = Matrix4x4.identity;
        int turnIndex = 0;
        int Pair(float z, float y, bool vertical = false)
        {
            float right = RightEdge;
            int left = shape.Vertex(frame.MultiplyPoint3x4(new Vector3(LeftEdge, y, z)), new Vector2(LeftEdge, vertical ? y : z));
            shape.Vertex(frame.MultiplyPoint3x4(new Vector3(right, y, z)), new Vector2(right, vertical ? y : z));
            return left;
        }
        void Band(int near, int far, int material = 0)
        {
            shape.Quad(near, far, far + 1, near + 1, material);
        }
        void Side(float z0, float z1, float h, float bevel, float bevelDepth, float bottom0, float bottom1, bool right, bool hasRiser)
        {
            int Point(float z, float y) => shape.Vertex(frame.MultiplyPoint3x4(new Vector3(right ? RightEdge : LeftEdge, y, z)), new Vector2(z, y));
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
            if (end <= z0) continue;
            while (nextCorner < profile.Count - 1 && profile[nextCorner].x <= z0)
                nextCorner++;
            float z1 = Mathf.Min(end, profile[nextCorner].x);
            if (i == 0 && Turns.Count > 0 && Turns[0].Start == 0f) z1 = 0f;
            float detailScale = Mathf.Min(1f, (z1 - z0) / 0.10f);
            float bevelDepth = i == 0 ? 0f : bevelHeight * detailScale;
            if (i == 0)
            {
                if (z1 > z0) Band(Pair(z0, h), Pair(z1, h));
            }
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

            if (z1 > z0) Enclose(z0, z1, h, bevelHeight, bevelDepth, i != 0);
            // 0단 구간에서는 두 단 사이에 여러 참이 이어질 수 있다.
            while (z1 < end)
            {
                if (turnIndex < Turns.Count && z1 == Turns[turnIndex].Start)
                {
                    var turn = Turns[turnIndex++];
                    z1 = turn.End;
                    frame = turn.After;
                    previousBottom = Pair(z1, BottomHeight(turn.Height));
                }
                else
                {
                    while (nextCorner < profile.Count - 1 && profile[nextCorner].x <= z1)
                        nextCorner++;
                    float next = Mathf.Min(end, profile[nextCorner].x);
                    Band(Pair(z1, h), Pair(next, h));
                    Enclose(z1, next, h, 0f, 0f, false);
                    z1 = next;
                }
            }
        }
        float top = steps * Rise;
        Band(Pair(LayoutLength, top, true), Pair(LayoutLength, BottomHeight(top), true));
        frame = Matrix4x4.identity;
        Band(Pair(0f, BottomHeight(0f), true), Pair(0f, 0f, true));
        foreach (var turn in Turns) AddTurnLanding(shape, turn);
        shape.Write(mesh, 2);
    }

    private void BuildStoneCollision(Mesh mesh, List<Vector2> profile)
    {
        var shape = new Geometry();
        int turnIndex = 0;
        for (int i = 0; i < profile.Count && LayoutLength > 0f; i++)
        {
            float z = profile[i].x, y = profile[i].y;
            var frame = FrameAt(z);
            float bottom = BottomHeight(y);
            int ring = shape.Vertex(frame.MultiplyPoint3x4(new Vector3(LeftEdge, y, z)), Vector2.zero);
            shape.Vertex(frame.MultiplyPoint3x4(new Vector3(RightEdge, y, z)), Vector2.zero);
            shape.Vertex(frame.MultiplyPoint3x4(new Vector3(RightEdge, bottom, z)), Vector2.zero);
            shape.Vertex(frame.MultiplyPoint3x4(new Vector3(LeftEdge, bottom, z)), Vector2.zero);
            if (i == 0) shape.Quad(ring, ring + 1, ring + 2, ring + 3);
            else if (turnIndex < Turns.Count && z == Turns[turnIndex].End)
                turnIndex++;
            else
            {
                for (int j = 0; j < 4; j++)
                {
                    int k = (j + 1) % 4;
                    shape.Quad(ring - 4 + j, ring + j, ring + k, ring - 4 + k);
                }
            }
            if (i == profile.Count - 1) shape.Quad(ring + 3, ring + 2, ring + 1, ring);
        }
        foreach (var turn in Turns) AddTurnLanding(shape, turn);
        if (CollisionSpace != Matrix4x4.identity) shape.TransformPositions(CollisionSpace);
        shape.Write(mesh, 1, false);
    }

    private static void AddRailCollision(Geometry shape, List<Vector3> path)
    {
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

    private void BuildRail(StairPart rail, bool right, List<Vector2> ranges, List<Vector2> oppositeRanges, List<Vector2> profile, float[] fronts)
    {
        rail.SetRailEnabled(ranges.Count > 0);
        var shape = new Geometry();
        var collision = new Geometry();
        foreach (var range in ranges)
        {
            var corners = profile.FindAll(p => p.x >= range.x && p.x <= range.y);
            var turns = Turns.FindAll(t => t.Start >= range.x && t.End <= range.y);
            bool wrap = BendArrivalHandrails && range.y == LayoutLength;
            bool joined = wrap && oppositeRanges.Count > 0 && oppositeRanges[oppositeRanges.Count - 1].y == range.y;
            AddRailSpan(shape, collision, right, corners, turns, fronts, wrap, joined);
        }
        shape.Write(rail.Model, 2);
        if (CollisionSpace != Matrix4x4.identity) collision.TransformPositions(CollisionSpace);
        collision.Write(rail.Collision, 1, false);
    }

    private void AddRailSpan(Geometry shape, Geometry collision, bool right, List<Vector2> profile, List<LandingTurn> turns, float[] fronts, bool wrap, bool joined)
    {
        Vector3 Point(float z, float offset) => FrameAt(z).MultiplyPoint3x4(new Vector3(RailX(right), WalkHeight(profile, z) + offset, z));

        float begin = profile[0].x, end = profile[profile.Count - 1].x;
        float firstStraight = turns.Count == 0 ? end - begin : turns[0].Start - begin;
        float lastStraight = turns.Count == 0 ? end - begin : end - turns[turns.Count - 1].End;
        float start = begin + Mathf.Min(0.044f, (profile[1].x - begin) * 0.25f, firstStraight * 0.25f);
        float finish = end - Mathf.Min(0.081f, (end - profile[profile.Count - 2].x) * 0.25f, lastStraight * 0.25f);
        float turn = Mathf.Min(0.047f, (finish - start) * 0.05f, firstStraight * 0.25f);
        float firstPost = begin + Mathf.Min(0.205f, (end - begin) * 0.04f, firstStraight * 0.75f);
        bool ownsEdge = wrap && (!joined || !right);
        float lastPost = wrap ? finish : end - Mathf.Min(0.27f, (end - begin) * 0.04f, lastStraight * 0.75f);
        float endStart = wrap ? finish - Mathf.Min(0.05f / BuiltScale.y, (finish - start) * 0.2f, (finish - profile[profile.Count - 2].x) * 0.5f, lastStraight * 0.25f) : finish;
        float nearX = RailX(right), farX = RailX(!right);
        float topFloor = WalkHeight(profile, finish);
        void WrapEdge(List<Vector3> path, float height)
        {
            var first = Point(endStart, height);
            var corner = Point(finish, height);
            float afterX = Mathf.MoveTowards(nearX, farX, Mathf.Min(0.05f / BuiltAxes.GetColumn(0).magnitude, Mathf.Abs(farX - nearX) * 0.2f));
            var after = FrameAt(finish).MultiplyPoint3x4(new Vector3(afterX, topFloor + height, finish));
            path.Add(first);
            for (int i = 1; endStart < finish && i <= 4; i++)
            {
                float t = i * 0.25f;
                path.Add(Vector3.Lerp(Vector3.Lerp(first, corner, t), Vector3.Lerp(corner, after, t), t));
            }
            path.Add(FrameAt(finish).MultiplyPoint3x4(new Vector3(joined ? (nearX + farX) * 0.5f : farX, topFloor + height, finish)));
        }
        var upper = new List<Vector3> { Point(start, 0.72f), Point(start, 0.85f), Point(start + turn, 0.90f) };
        var lower = new List<Vector3> { Point(firstPost, 0.47f) };
        var floorPath = new List<Vector3> { Point(start, 0f) };
        int turnIndex = 0;
        foreach (var corner in profile)
        {
            if (corner.x > start && corner.x < finish) floorPath.Add(Point(corner.x, 0f));
            if (corner.x > start + turn && corner.x < endStart)
                upper.Add(Point(corner.x, 0.90f));
            if (corner.x > firstPost && corner.x < (wrap ? endStart : lastPost))
                lower.Add(Point(corner.x, 0.47f));
            if (turnIndex < turns.Count && corner.x == turns[turnIndex].Start)
            {
                var landing = turns[turnIndex++];
                landing.RailCorners(this, right, corner.y, floorPath);
                landing.RailCorners(this, right, corner.y + 0.90f, upper);
                landing.RailCorners(this, right, corner.y + 0.47f, lower);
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
            z = Mathf.Clamp(z, begin, end);
            Post(FrameAt(z).MultiplyPoint3x4(new Vector3(RailX(right), tread * Rise, z)), Point(z, 0.895f));
        }
        if (turns.Count > 0)
        {
            float spanStart = firstPost;
            void FlightSupports(float a, float b, bool arrival)
            {
                if (b <= a) return;
                int spans = Mathf.Max(1, Mathf.CeilToInt((b - a) * BuiltScale.y / 1.2f));
                for (int i = 0; i <= spans; i++)
                {
                    if ((i == 0 && a != firstPost) || (i == spans && !arrival)) continue;
                    FlightPost(Mathf.Lerp(a, b, i / (float)spans), arrival && i == spans);
                }
            }
            foreach (var landing in turns)
            {
                FlightSupports(spanStart, landing.Start, false);
                var path = new List<Vector3> { Point(landing.Start, 0f) };
                landing.RailCorners(this, right, landing.Height, path);
                path.Add(Point(landing.End, 0f));
                bool inner = right != landing.TurnsLeft;
                if (!inner) Post(path[0], path[0] + Vector3.up * 0.895f);
                for (int j = 1; j < path.Count; j++)
                {
                    float length = BuiltAxes.MultiplyVector(path[j] - path[j - 1]).magnitude;
                    int spans = Mathf.Max(1, Mathf.CeilToInt(length / 1.2f));
                    for (int k = 1; k <= spans; k++)
                    {
                        if (inner && j == path.Count - 1 && k == spans) continue;
                        var foot = Vector3.Lerp(path[j - 1], path[j], k / (float)spans);
                        Post(foot, foot + Vector3.up * 0.895f);
                    }
                }
                spanStart = landing.End;
            }
            FlightSupports(spanStart, lastPost, true);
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
                var foot = FrameAt(finish).MultiplyPoint3x4(new Vector3(Mathf.Lerp(nearX, farX, i / (float)spans), topFloor, finish));
                Post(foot, foot + Vector3.up * 0.895f);
            }
        }
        floorPath.Add(Point(finish, 0f));
        AddRailCollision(collision, floorPath);
        if (ownsEdge)
        {
            var frame = FrameAt(finish);
            AddRailCollision(collision, new List<Vector3> {
                frame.MultiplyPoint3x4(new Vector3(nearX, topFloor, finish)),
                frame.MultiplyPoint3x4(new Vector3(farX, topFloor, finish))
            });
        }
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
            Collider.sharedMesh = Collision.vertexCount > 0 ? Collision : null;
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
