using UnityEngine;

// 소음 테스트 원기둥 — 소리를 들으면 머리 위 WUI에 받은 세기 · 원래 세기 · 거리 표시 (Test_Scene 확인용)
public class NoiseTestTarget : MonoBehaviour, INoiseListener
{
    [Tooltip("WUI를 띄울 높이 (m) — 원기둥 위")]
    [SerializeField] private float WUIHeight = 1.3f;

    private const string WUIPath = "Prefab/WUI/PF_WUI_NoiseTest"; // 표시 프리팹 (Resources)

    private WUI_NoiseTest WUI; // 지금 떠 있는 표시 (없으면 null)


    // 소리 들음 — 표시가 없으면 생성, 있으면 새 값으로 갱신 (원래 세기는 거리 감쇠 전 값으로 역산)
    public void OnNoiseDetected(Vector3 position, float intensity, float distance)
    {
        if (WUI == null)
        {
            WUI_NoiseTest prefab = Resources.Load<WUI_NoiseTest>(WUIPath);
            if (prefab == null) { Debug.LogWarning($"[NoiseTestTarget] 표시 프리팹 없음 — Resources/{WUIPath}"); return; }
            WUI = Instantiate(prefab, transform.position + Vector3.up * WUIHeight, Quaternion.identity, transform);
        }
        WUI.Show(intensity, distance);
    }
}
