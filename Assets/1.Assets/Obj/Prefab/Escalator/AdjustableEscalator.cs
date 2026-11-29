using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public sealed class AdjustableEscalator : MonoBehaviour
{
    private const float DefaultLandingLength = 1.2f; // 원본 상·하 승강판 각각의 길이
    private const float MinLandingLength = 0.1f; // 충돌면이 유지되는 최소 승강판 길이
    private const float StraightRailLength = 0.26f; // 원본 손잡이의 수평 직선 구간
    private const float TreadDepth = 0.4f; // 한 단의 수평 길이
    private const float StepRise = 0.23f; // 한 단의 높이
    private const float HalfClearWidth = 0.5f; // 발판 유효 폭의 절반
    private const int DefaultSteps = 20; // 기본 모델의 계단 수
    private const int VertexLimit = 988168; // 참고 모델의 정점 수
    private const float DefaultSlope = 29.9f; // 기본 모델의 경사 각도
    private const float MinSlope = 10f; // 최소 경사 각도
    private const float MaxSlope = 55f; // 최대 경사 각도 (플레이어가 오를 수 있는 범위)
    private const float DefaultWidth = 1.36f; // 기본 모델의 전체 폭 (난간 포함)
    private const float MinWidth = 1f; // 최소 전체 폭
    private const float DefaultGuideWidth = 0.12f; // 기본 철제 가이드 폭
    private const float MinGuideWidth = 0.012f; // 양쪽 둥근 모서리가 겹치지 않는 최소 폭
    private const float DefaultHeight = DefaultSteps * StepRise; // 기본 모델의 높이
    private const float TreadEdgeX = 0.4995f; // 이 안쪽 정점은 발판

    [SerializeField, Delayed]
    [Tooltip("경사 각도(도). 높이를 유지한 채 전체 길이가 이 각도에 맞춰집니다. 10~55도입니다.")]
    private float Slope = DefaultSlope;

    [SerializeField, Delayed]
    [Tooltip("아래 승강판부터 위 승강판까지의 높이(m). 약 0.23m마다 발판 하나가 늘어납니다. 최소 0.23m입니다.")]
    private float Height = DefaultHeight;

    [SerializeField, Delayed, Min(MinLandingLength), InspectorName("출발 수평 길이 (Lower Landing Length)")]
    [Tooltip("아래쪽 입구에서 경사가 시작될 때까지의 수평 거리(m). 기본 1.2m입니다.")]
    private float LowerLandingLength = DefaultLandingLength;

    [SerializeField, Delayed, Min(MinLandingLength), InspectorName("도착 수평 길이 (Upper Landing Length)")]
    [Tooltip("위쪽 경사가 끝나는 지점에서 출구까지의 수평 거리(m). 기본 1.2m입니다.")]
    private float UpperLandingLength = DefaultLandingLength;

    [SerializeField, Delayed]
    [Tooltip("난간을 포함한 전체 폭(m). 난간 모양은 유지하고 발판 폭만 바뀝니다. 최소 1m입니다.")]
    private float Width = DefaultWidth;

    [SerializeField, Delayed, InspectorName("가이드 좌우 폭 (m)")]
    [Tooltip("손잡이 아래 철제 가이드 한 개의 가로 폭(m). 계단 쪽 모서리는 고정되고, 값을 키우면 바깥쪽으로만 넓어집니다. 기본 0.12m, 최소 0.012m입니다.")]
    private float GuideWidth = DefaultGuideWidth;

    [SerializeField, HideInInspector] private Mesh LowerLanding; // 아래 승강판
    [SerializeField, HideInInspector] private Mesh FlightStep; // 반복되는 계단·난간
    [SerializeField, HideInInspector] private Mesh UpperLanding; // 위 승강판
    [SerializeField, HideInInspector] private Mesh DefaultModel; // 기본 길이의 모델 에셋
    [SerializeField, HideInInspector] private Mesh DefaultRamp; // 기본 길이의 충돌 에셋

    private Mesh InstanceModel; // 이 인스턴스에서 생성한 모델
    private Mesh InstanceRamp; // 이 인스턴스에서 생성한 충돌 메시

    private void OnEnable()
    {
        Rebuild();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        Slope = Mathf.Clamp(Slope, MinSlope, MaxSlope); // 범위를 벗어날 때만 보정
        Height = Mathf.Max(StepRise, Height); // 최소 높이 아래만 보정
        LowerLandingLength = ValidLandingLength(LowerLandingLength);
        UpperLandingLength = ValidLandingLength(UpperLandingLength);
        Width = Mathf.Max(MinWidth, Width); // 최소 폭 아래만 보정
        GuideWidth = float.IsFinite(GuideWidth) ? Mathf.Max(MinGuideWidth, GuideWidth) : DefaultGuideWidth;
        UnityEditor.EditorApplication.delayCall -= RebuildAfterInspectorChange;
        UnityEditor.EditorApplication.delayCall += RebuildAfterInspectorChange;
    }

    private void RebuildAfterInspectorChange()
    {
        if (this != null && isActiveAndEnabled)
            Rebuild();
    }
#endif

    private static float ValidLandingLength(float length)
    {
        return float.IsFinite(length) ? Mathf.Max(MinLandingLength, length) : DefaultLandingLength;
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall -= RebuildAfterInspectorChange;
#endif
        if (InstanceModel != null)
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh == InstanceModel)
                filter.sharedMesh = DefaultModel;
            ReleaseMesh(InstanceModel);
            InstanceModel = null;
        }
        if (InstanceRamp != null)
        {
            var collider = GetComponent<MeshCollider>();
            if (collider != null && collider.sharedMesh == InstanceRamp)
                collider.sharedMesh = DefaultRamp;
            ReleaseMesh(InstanceRamp);
            InstanceRamp = null;
        }
    }

    private void Rebuild()
    {
        if (!gameObject.scene.IsValid() || LowerLanding == null || FlightStep == null || UpperLanding == null)
            return;

        int maxSteps = Mathf.Max(1, (VertexLimit - LowerLanding.vertexCount - UpperLanding.vertexCount) / Mathf.Max(1, FlightStep.vertexCount));
        float slope = float.IsNaN(Slope) || float.IsInfinity(Slope) ? DefaultSlope : Mathf.Clamp(Slope, MinSlope, MaxSlope);
        float height = float.IsNaN(Height) || float.IsInfinity(Height) ? DefaultHeight : Mathf.Max(StepRise, Height);
        int stepCount = Mathf.Clamp(Mathf.RoundToInt(height / StepRise), 1, maxSteps); // 높이로 발판 수 결정
        float stepRise = height / stepCount; // 입력 높이에 맞춘 한 단의 높이
        float treadDepth = stepRise / Mathf.Tan(slope * Mathf.Deg2Rad); // 경사에 맞춘 한 단의 수평 길이
        float width = float.IsNaN(Width) || float.IsInfinity(Width) ? DefaultWidth : Mathf.Max(MinWidth, Width);
        float widthOffset = (width - DefaultWidth) * 0.5f; // 양쪽 난간이 밖으로 이동할 거리
        float guideWidth = float.IsFinite(GuideWidth) ? Mathf.Max(MinGuideWidth, GuideWidth) : DefaultGuideWidth;
        float guideOffset = (guideWidth - DefaultGuideWidth) * 0.5f;
        float lowerLength = ValidLandingLength(LowerLandingLength);
        float upperLength = ValidLandingLength(UpperLandingLength);

        var filter = GetComponent<MeshFilter>();
        var collider = GetComponent<MeshCollider>();
        if (stepCount == DefaultSteps && Mathf.Abs(treadDepth - TreadDepth) < 0.0001f && Mathf.Abs(stepRise - StepRise) < 0.0001f && Mathf.Abs(widthOffset) < 0.0001f && Mathf.Abs(guideOffset) < 0.00001f
            && lowerLength == DefaultLandingLength && upperLength == DefaultLandingLength && DefaultModel != null && DefaultRamp != null)
        {
            filter.sharedMesh = DefaultModel;
            collider.sharedMesh = DefaultRamp;
            return;
        }

        if (InstanceModel == null)
            InstanceModel = NewInstanceMesh("Escalator");
        if (InstanceRamp == null)
            InstanceRamp = NewInstanceMesh("Escalator Walkway");
        collider.sharedMesh = null;
        BuildModel(InstanceModel, stepCount, treadDepth, stepRise, widthOffset, guideOffset, lowerLength, upperLength);
        BuildRamp(InstanceRamp, stepCount, treadDepth, stepRise, HalfClearWidth + widthOffset, lowerLength, upperLength);
        filter.sharedMesh = InstanceModel;
        collider.sharedMesh = InstanceRamp;
    }

    private void BuildModel(Mesh mesh, int stepCount, float treadDepth, float stepRise, float widthOffset, float guideOffset, float lowerLength, float upperLength)
    {
        int vertexCount = LowerLanding.vertexCount + stepCount * FlightStep.vertexCount + UpperLanding.vertexCount;
        var vertices = new List<Vector3>(vertexCount);
        var normals = new List<Vector3>(vertexCount);
        var tangents = new List<Vector4>(vertexCount);
        var uvs = new List<Vector2>(vertexCount);
        var indices = new List<int>[FlightStep.subMeshCount];
        for (int submesh = 0; submesh < indices.Length; submesh++)
            indices[submesh] = new List<int>();

        void Append(Mesh source, Vector3 start, Vector3 repeatOffset, int copies, float scaleZ = 1f, float rise = StepRise, float straightStart = -1f)
        {
            float riseScale = rise / StepRise; // 발판 높이 비율
            float riseShear = (rise - StepRise) / TreadDepth; // 난간 기울기 변화
            bool isLanding = straightStart >= 0f;
            float extension = 0f;
            if (isLanding)
            {
                float length = source == LowerLanding ? lowerLength : upperLength;
                scaleZ = Mathf.Min(1f, length / DefaultLandingLength);
                extension = Mathf.Max(0f, length - DefaultLandingLength);
            }
            var positions = source.vertices;
            var sourceNormals = source.normals;
            var sourceTangents = source.tangents;
            var sourceUVs = source.uv;
            var guideSides = source.uv3; // 철제 가이드의 왼쪽 가장자리는 -1, 오른쪽은 +1
            bool hasGuideSides = guideSides.Length == positions.Length;
            float guideWidthChange = 2f * guideOffset;
            var triangles = new int[indices.Length][];
            for (int submesh = 0; submesh < indices.Length; submesh++)
                triangles[submesh] = source.GetTriangles(submesh);

            for (int copy = 0; copy < copies; copy++)
            {
                int first = vertices.Count;
                Vector3 offset = start + copy * repeatOffset;
                for (int i = 0; i < positions.Length; i++)
                {
                    Vector3 position = positions[i];
                    bool isTread = Mathf.Abs(position.x) < TreadEdgeX;
                    float scaleY = isTread ? riseScale : 1f; // 발판은 수평 유지
                    float shearY = isTread ? 0f : riseShear; // 난간은 기울기만 변경
                    bool outerGuideEdge = hasGuideSides && position.x * guideSides[i].x > 0f;
                    float guideX = outerGuideEdge ? guideSides[i].x * guideWidthChange : 0f;
                    float z = position.z * scaleZ;
                    float depthScale = scaleZ;
                    if (extension > 0f)
                    {
                        // 양끝의 곡선과 빗살판 모양을 보존하면서 가운데 수평 구간만 연장한다.
                        float t = Mathf.Clamp01((position.z - straightStart) / StraightRailLength);
                        z += extension * t;
                        if (t > 0f && t < 1f)
                            depthScale += extension / StraightRailLength;
                    }
                    vertices.Add(new Vector3(position.x + Mathf.Sign(position.x) * widthOffset + guideX, position.y * scaleY + position.z * shearY, z) + offset); // 좌우를 밖으로 이동

                    if (i < sourceNormals.Length)
                    {
                        Vector3 normal = sourceNormals[i];
                        normals.Add(new Vector3(normal.x, normal.y / scaleY, (normal.z - shearY / scaleY * normal.y) / depthScale).normalized); // 늘어난 면의 방향 보정
                    }
                    if (i < sourceTangents.Length)
                    {
                        Vector4 tangent = sourceTangents[i];
                        var direction = new Vector3(tangent.x, tangent.y * scaleY + tangent.z * shearY, tangent.z * depthScale).normalized;
                        tangents.Add(new Vector4(direction.x, direction.y, direction.z, tangent.w));
                    }
                }
                uvs.AddRange(sourceUVs);
                if (isLanding && (extension > 0f || scaleZ != 1f))
                {
                    // 승강판 표면의 홈은 길이가 바뀌어도 같은 간격으로 반복한다.
                    foreach (int index in triangles[0])
                    {
                        var uv = sourceUVs[index];
                        uv.y += vertices[first + index].z - offset.z - positions[index].z;
                        uvs[first + index] = uv;
                    }
                }
                for (int submesh = 0; submesh < indices.Length; submesh++)
                    foreach (int index in triangles[submesh])
                        indices[submesh].Add(first + index);
            }
        }

        var flightStart = Vector3.forward * lowerLength;
        var stepOffset = new Vector3(0f, stepRise, treadDepth);
        Append(LowerLanding, Vector3.zero, Vector3.zero, 1, straightStart: 0.54f);
        Append(FlightStep, flightStart, stepOffset, stepCount, treadDepth / TreadDepth, stepRise);
        Append(UpperLanding, flightStart + stepCount * stepOffset, Vector3.zero, 1, straightStart: 0.40f);

        mesh.Clear();
        mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = indices.Length;
        for (int submesh = 0; submesh < indices.Length; submesh++)
            mesh.SetTriangles(indices[submesh], submesh, false);
        if (tangents.Count == vertexCount)
            mesh.SetTangents(tangents);
        else
            mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    private static void BuildRamp(Mesh mesh, int steps, float treadDepth, float stepRise, float halfWidth, float lowerLength, float upperLength)
    {
        float rise = steps * stepRise;
        float end = lowerLength + steps * treadDepth;
        var sections = new[] { Vector3.zero, Vector3.forward * lowerLength, new Vector3(0, rise, end), new Vector3(0, rise, end + upperLength) };
        var vertices = new Vector3[sections.Length * 4];
        var indices = new List<int>(54);
        for (int i = 0; i < sections.Length; i++)
        {
            int a = 4 * i;
            vertices[a] = sections[i] + Vector3.left * halfWidth;
            vertices[a + 1] = sections[i] + Vector3.right * halfWidth;
            vertices[a + 2] = vertices[a] + Vector3.up;
            vertices[a + 3] = vertices[a + 1] + Vector3.up;
            if (i == sections.Length - 1)
                continue;
            int b = a + 4;
            indices.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
            indices.AddRange(new[] { a, a + 2, b + 2, a, b + 2, b });
            indices.AddRange(new[] { a + 1, b + 1, b + 3, a + 1, b + 3, a + 3 });
        }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.SetTriangles(indices, 0);
    }

    private static Mesh NewInstanceMesh(string meshName)
    {
        return new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
    }

    private static void ReleaseMesh(Mesh mesh)
    {
        if (Application.isPlaying)
            Destroy(mesh);
        else
            DestroyImmediate(mesh);
    }
}
