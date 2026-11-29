using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// 소음 종류 — 종류별 값은 Mgr_Noise의 종류별 변수에서
public enum ENoiseType
{
    Walk,      // 걷기 발소리
    Run,       // 뛰기 발소리
    CrouchRun, // 웅크려 뛰기 발소리
    GlassBreak, // 유리 깨짐 (던진 유리병)
}

// 소음 종류별 값
[System.Serializable]
public struct FNoiseSetting
{
    [Tooltip("발소리 보폭 (m) — 이만큼 걸을 때마다 한 번 (발소리가 아니면 안 씀)")]
    public float      Stride;    // 보폭
    [Tooltip("소음 세기 — 거리에 따라 약해진 값이 HearThreshold 이상이면 좀비가 반응")]
    public float      Intensity; // 세기
    [Tooltip("소음 사거리 (m) — NavMesh 경로 거리, 끝에서 세기 0")]
    public float      Radius;    // 사거리
}

public class Mgr_Noise : MonoBehaviour
{
    [field: Header("좀비 청력")]
    [field: Tooltip("좀비가 반응하는 최소 세기 — 거리에 따라 약해진 세기가 이 값 이상이어야 경계")]
    [field: SerializeField] public float HearThreshold { get; private set; } = 3f;

    [Header("소음 종류별 값 — 반응 거리 = 사거리 × (1 − HearThreshold ÷ 세기)")]
    [Tooltip("걷기 발소리 (부산역 기준 약 4m에서 반응)")]
    [SerializeField] private FNoiseSetting WalkNoise      = new FNoiseSetting { Stride = 2.7f, Intensity = 6f,  Radius = 8f };
    [Tooltip("뛰기 발소리 (약 15m에서 반응)")]
    [SerializeField] private FNoiseSetting RunNoise       = new FNoiseSetting { Stride = 3.3f, Intensity = 12f, Radius = 20f };
    [Tooltip("웅크려 뛰기 발소리 (약 2.4m에서 반응)")]
    [SerializeField] private FNoiseSetting CrouchRunNoise = new FNoiseSetting { Stride = 2.7f, Intensity = 5f,  Radius = 6f };
    [Tooltip("유리 깨짐 — 던진 유리병 (약 15m에서 반응, 보폭은 안 씀)")]
    [SerializeField] private FNoiseSetting GlassBreakNoise = new FNoiseSetting { Intensity = 12f, Radius = 20f };

    private NoiseWave WavePrefab;   // 파동 프리팹

    public static Mgr_Noise Inst;

    // 싱글톤 등록 — 소음 준비는 Mgr_Game이 C_NoiseMgrSetUp으로 실행
    private void Awake()
    {
        Inst = this;
    }

    // 준비 — 파동 프리팹 불러오기, 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기)
    public IEnumerator C_NoiseMgrSetUp(System.Action<bool> onComplete)
    {
        // 파동 프리팹 확인 — 없으면 알림 후 키 입력 시 게임 종료
        WavePrefab = Resources.Load<NoiseWave>("Prefab/PF_NoiseWave");
        if (WavePrefab == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("소음 준비 실패 — Resources/Prefab/PF_NoiseWave 없음 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        onComplete?.Invoke(true);
    }

    // ============================
    // 소음
    // ============================

    // 종류별 값
    public FNoiseSetting GetSetting(ENoiseType type)
    {
        switch (type)
        {
            case ENoiseType.Run:       return RunNoise;
            case ENoiseType.CrouchRun: return CrouchRunNoise;
            case ENoiseType.GlassBreak: return GlassBreakNoise;
            default:                   return WalkNoise;
        }
    }

    // 종류로 소음 — 그 종류의 세기 · 사거리로 MakeNoise
    public void MakeNoise(GameObject source, ENoiseType type)
    {
        FNoiseSetting setting = GetSetting(type);
        MakeNoise(source, setting.Intensity, setting.Radius);
    }

    // source    : 소음을 발생시킨 오브젝트
    // intensity : 소음 강도 — 거리에 따라 약해진 값이 HearThreshold(기본 3) 이상이면 좀비가 반응 (종류별 값은 WalkNoise 등)
    // radius    : 소음이 전달되는 거리 (m)
    public void MakeNoise(GameObject source, float intensity, float radius)
    {
        // 파동 생성 — 어드민일 때만 보임 (발소리처럼 자주 나는 소음 확인용)
        if (Mgr_Game.Inst.IsAdmin)
        {
            NoiseWave wave = Instantiate(WavePrefab, source.transform.position, Quaternion.identity);
            wave.Init(radius);
        }

        // 반경 내 콜라이더 검색
        Collider[] colliders = Physics.OverlapSphere(source.transform.position, radius);

        NavMeshPath path = new NavMeshPath();

        System.Collections.Generic.HashSet<INoiseListener> heard = new System.Collections.Generic.HashSet<INoiseListener>(); // 콜라이더가 여럿이어도 한 번만

        foreach (Collider col in colliders)
        {
            // 소리를 듣는 대상 없으면 즉시 건너뜀 (NavMesh 계산 생략) — 좀비 · 소음 테스트 원기둥
            INoiseListener listener = col.GetComponent<INoiseListener>();
            if (listener == null || !heard.Add(listener)) continue;

            // NavMesh 경로 계산 (벽·장애물 우회 경로)
            bool found = NavMesh.CalculatePath(source.transform.position, col.transform.position, NavMesh.AllAreas, path);

            // 경로가 없거나 완전히 도달 불가능하면 무시
            if (!found || path.status != NavMeshPathStatus.PathComplete) continue;

            // 실제 경로 거리가 radius를 초과하면 무시
            float pathLength = GetPathLength(path);
            if (pathLength > radius) continue;

            // 소음 전달 — 멀수록 약해짐 (소리 난 곳 그대로 → 사거리 끝 0)
            listener.OnNoiseDetected(source.transform.position, intensity * (1f - pathLength / radius), pathLength);
        }
    }

    // NavMesh 경로의 총 거리 계산
    private float GetPathLength(NavMeshPath path)
    {
        float length = 0f;
        for (int i = 1; i < path.corners.Length; i++)
            length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        return length;
    }
}
