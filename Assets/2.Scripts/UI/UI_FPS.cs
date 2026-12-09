using TMPro;
using UnityEngine;

// 화면 우측 상단 FPS 표시 — 플레이 중일 때만 UpdateInterval마다 소수점 2자리까지 갱신
public class UI_FPS : MonoBehaviour
{
    [Tooltip("FPS를 표시할 텍스트")]
    [SerializeField] private TextMeshProUGUI FPS_TMP;

    [Tooltip("FPS 갱신 주기 (초)")]
    [SerializeField, Min(0f)] private float UpdateInterval = 0.1f;

    private float ElapsedTime; // 누적 경과 시간 (초)
    private int FrameCount;    // 누적 프레임 수

    private void Update()
    {
        if (FPS_TMP == null) return;

        bool isPlaying = Mgr_Game.Inst != null && Mgr_Game.Inst.GameState == EGameState.Play;
        if (FPS_TMP.enabled != isPlaying) FPS_TMP.enabled = isPlaying;
        if (!isPlaying)
        {
            ElapsedTime = 0f;
            FrameCount = 0;
            return;
        }

        ElapsedTime += Time.unscaledDeltaTime;
        FrameCount++;

        if (ElapsedTime >= UpdateInterval)
        {
            float fps = ElapsedTime > 0f ? FrameCount / ElapsedTime : 0f;
            FPS_TMP.text = $"{fps:F2} FPS";
            ElapsedTime = 0f;
            FrameCount = 0;
        }
    }
}
