using System.Collections;
using UnityEngine;

// 소음 파동 시각화 — LineRenderer로 원형 링이 퍼지며 페이드 아웃
[RequireComponent(typeof(LineRenderer))]
public class NoiseWave : MonoBehaviour
{
    [Header("파동 모양")]
    [Tooltip("원을 구성하는 점 개수 (클수록 부드러움)")]
    [SerializeField, Range(8, 128)] private int Segments = 64;

    [Tooltip("파동 선 두께 (m)")]
    [SerializeField, Range(0.01f, 1f)] private float LineWidth = 0.05f;

    [Tooltip("파동 지속 시간 (초)")]
    [SerializeField, Min(0.05f)] private float Duration = 1f;

    [Header("색상 · 투명도")]
    [Tooltip("파동 색상 (투명도는 아래 Alpha로 조절)")]
    [SerializeField] private Color WaveColor = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Tooltip("시작 투명도 (0 = 완전 투명, 1 = 불투명) — 퍼질수록 이 값에서 0으로 흐려짐")]
    [SerializeField, Range(0f, 1f)] private float Alpha = 0.5f;

    [Header("에디터 미리보기")]
    [Tooltip("미리보기 재생 시 최대 반지름 (m)")]
    [SerializeField, Min(0.5f)] private float PreviewRadius = 8f;

    [Tooltip("프리팹 · 씬 뷰 중앙에 크기 비교용 기준 마네킹 기즈모 표시")]
    [SerializeField] private bool ShowMannequinGizmo = true;

    private LineRenderer Lr;

#if UNITY_EDITOR
    private const string MannequinPath       = "Assets/1.Assets/Player/Humanoid_Bot/Models/Mannequin_GPT.prefab"; // 기준 마네킹
    private const float  PreviewIdleProgress = 0.1f; // 재생 종료 · 대기 시 돌아올 지점 (10%)

    private static Mesh StandingMannequinMesh; // 굳힌 마네킹 메쉬 (에디터 켜 있는 동안 재사용)

    private bool   IsPreviewPlaying;
    private double PreviewStartTime;

    public bool IsEditorPreviewPlaying => IsPreviewPlaying;
#endif

    // ============================
    // Unity 기본 함수
    // ============================

    private void Awake()
    {
        SetupLineRenderer();
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        StopEditorPreview();
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        Segments      = Mathf.Clamp(Segments, 8, 128);
        LineWidth     = Mathf.Clamp(LineWidth, 0.01f, 1f);
        Duration      = Mathf.Max(0.05f, Duration);
        Alpha         = Mathf.Clamp01(Alpha);
        PreviewRadius = Mathf.Max(0.5f, PreviewRadius);

        // 인스펙터 값 수정 시 현재 두께 · 투명도를 10% 지점 링으로 즉시 확인
        if (!Application.isPlaying && !IsPreviewPlaying && gameObject.scene.IsValid())
        {
            SetupLineRenderer();
            ApplyWaveFrame(PreviewRadius * PreviewIdleProgress, CalcFadeAlpha(PreviewIdleProgress));
            UnityEditor.SceneView.RepaintAll();
        }
    }

    // 에디터(프리팹 · 씬 뷰)에서 파동 1회 재생
    public void PlayEditorPreviewOnce()
    {
        if (Application.isPlaying || !gameObject.scene.IsValid()) return;

        SetupLineRenderer();
        IsPreviewPlaying = true;
        PreviewStartTime = UnityEditor.EditorApplication.timeSinceStartup;

        UnityEditor.EditorApplication.update -= UpdateEditorPreview;
        UnityEditor.EditorApplication.update += UpdateEditorPreview;

        ApplyWaveFrame(0f, Alpha);
        UnityEditor.SceneView.RepaintAll();
    }

    // 에디터 미리보기 정지
    public void StopEditorPreview()
    {
        IsPreviewPlaying = false;
        UnityEditor.EditorApplication.update -= UpdateEditorPreview;
    }

    private void UpdateEditorPreview()
    {
        if (this == null || !isActiveAndEnabled || Application.isPlaying || !gameObject.scene.IsValid())
        {
            StopEditorPreview();
            return;
        }

        double elapsed  = UnityEditor.EditorApplication.timeSinceStartup - PreviewStartTime;
        float  duration = Mathf.Max(0.05f, Duration);
        float  progress = Mathf.Clamp01((float)(elapsed / duration));

        ApplyWaveFrame(Mathf.Lerp(0f, PreviewRadius, progress), CalcFadeAlpha(progress));
        UnityEditor.SceneView.RepaintAll();

        // 1회 재생이 끝나면 10% 지점으로 되돌리고 정지
        if (progress >= 1f)
        {
            ApplyWaveFrame(PreviewRadius * PreviewIdleProgress, CalcFadeAlpha(PreviewIdleProgress));
            UnityEditor.SceneView.RepaintAll();
            StopEditorPreview();
        }
    }

    // 프리팹 · 씬 뷰 중앙에 크기 비교용 마네킹 표시 (에디터 전용)
    private void OnDrawGizmos()
    {
        if (Application.isPlaying || !ShowMannequinGizmo) return;
        if (!TryGetStandingMannequinMesh(out Mesh mesh)) return;

        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.35f);
        Gizmos.DrawMesh(mesh, transform.position, transform.rotation);
        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.8f);
        Gizmos.DrawWireMesh(mesh, transform.position, transform.rotation);
    }

    // 서 있는 기준 마네킹 메쉬 — 처음 한 번만 굳혀서 캐싱 (SleepPointGizmo와 동일 방식)
    private static bool TryGetStandingMannequinMesh(out Mesh mesh)
    {
        if (StandingMannequinMesh != null) { mesh = StandingMannequinMesh; return true; }
        mesh = null;

        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(MannequinPath);
        if (prefab == null) return false;

        UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var combine = new System.Collections.Generic.List<CombineInstance>();
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh baked = new Mesh();
                smr.BakeMesh(baked, true);
                for (int i = 0; i < baked.subMeshCount; i++)
                    combine.Add(new CombineInstance { mesh = baked, subMeshIndex = i, transform = smr.transform.localToWorldMatrix });
            }
            if (combine.Count == 0) return false;

            StandingMannequinMesh = new Mesh { name = "NoiseWaveGizmo_Mannequin", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            StandingMannequinMesh.CombineMeshes(combine.ToArray(), true, true);
            StandingMannequinMesh.RecalculateNormals();
            mesh = StandingMannequinMesh;
            return true;
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
    }
#endif

    private void SetupLineRenderer()
    {
        if (Lr == null) Lr = GetComponent<LineRenderer>();
        if (Lr == null) return;

        Lr.positionCount = Segments + 1;
        Lr.loop          = true;
        Lr.useWorldSpace = false;
        Lr.startWidth    = LineWidth;
        Lr.endWidth      = LineWidth;
    }

    // ============================
    // 파동
    // ============================

    // radius   : 파동이 퍼질 최대 반지름 (m)
    // duration : 파동 지속 시간 (초) — Duration 변수 사용
    public void Init(float radius)
    {
        SetupLineRenderer();
        StartCoroutine(C_PlayWave(radius, Duration));
    }

    private IEnumerator C_PlayWave(float radius, float duration)
    {
        duration = Mathf.Max(0.05f, duration);

        // 확장하며 페이드 — 반지름 0 → radius, 사거리 끝에 가까울수록 투명 (Alpha → 0)
        float t = 0f;
        while (t < duration)
        {
            float progress = t / duration;
            ApplyWaveFrame(Mathf.Lerp(0f, radius, progress), CalcFadeAlpha(progress));
            t += Time.deltaTime;
            yield return null;
        }

        Destroy(gameObject);
    }

    // 진행도(0~1)에 따른 투명도 — 시작 Alpha에서 끝으로 갈수록 빠르게 0으로
    private float CalcFadeAlpha(float progress) => Alpha * (1f - progress * progress);

    private void ApplyWaveFrame(float radius, float alpha)
    {
        if (Lr == null) return;

        if (Lr.positionCount != Segments + 1) Lr.positionCount = Segments + 1;
        Lr.startWidth = LineWidth;
        Lr.endWidth   = LineWidth;

        UpdateCircle(radius);

        Color c = new Color(WaveColor.r, WaveColor.g, WaveColor.b, alpha);
        Lr.startColor = c;
        Lr.endColor   = c;
    }

    private void UpdateCircle(float radius)
    {
        for (int i = 0; i <= Segments; i++)
        {
            float   angle = i * 2f * Mathf.PI / Segments;
            Vector3 pos   = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Lr.SetPosition(i, pos);
        }
    }
}
