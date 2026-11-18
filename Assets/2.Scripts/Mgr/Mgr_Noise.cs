using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class Mgr_Noise : MonoBehaviour
{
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

    // source    : 소음을 발생시킨 오브젝트
    // intensity : 소음 강도 (0 ~ 1)
    // radius    : 소음이 전달되는 거리 (m)
    public void MakeNoise(GameObject source, float intensity, float radius)
    {
        // 파동 생성
        NoiseWave wave = Instantiate(WavePrefab, source.transform.position, Quaternion.identity);
        wave.Init(radius);

        // 반경 내 콜라이더 검색
        Collider[] colliders = Physics.OverlapSphere(source.transform.position, radius);

        NavMeshPath path = new NavMeshPath();

        foreach (Collider col in colliders)
        {
            // 좀비 태그가 아니면 즉시 건너뜀
            if (!col.CompareTag("Zombie")) continue;

            // AIZombieController 없으면 즉시 건너뜀 (NavMesh 계산 생략)
            AIZombieController zombie = col.GetComponent<AIZombieController>();
            if (zombie == null) continue;

            // NavMesh 경로 계산 (벽·장애물 우회 경로)
            bool found = NavMesh.CalculatePath(source.transform.position, col.transform.position, NavMesh.AllAreas, path);

            // 경로가 없거나 완전히 도달 불가능하면 무시
            if (!found || path.status != NavMeshPathStatus.PathComplete) continue;

            // 실제 경로 거리가 radius를 초과하면 무시
            if (GetPathLength(path) > radius) continue;

            // 소음 전달
            zombie.OnNoiseDetected(source.transform.position, intensity);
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
