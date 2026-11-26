using UnityEngine;

// 필드 탈출 존 — 플레이어가 일정 시간 머물면 출격 지도 열기 (닫으면 구역을 나갔다 들어와야 다시 시작)
public class EscapeZone : MonoBehaviour
{
    [SerializeField] private FTimer Escape_Timer; // 귀환 타이머 (Max = 대기 시간)

    private bool IsPlayerInZone = false;
    private UI_EscapeTimer TimerUI; // 표시 중인 탈출 타이머 UI

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        IsPlayerInZone = true;
        TimerUI = Mgr_UI.Inst.ShowEscapeTimer();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        IsPlayerInZone = false;
        Escape_Timer.Reset();
        Mgr_UI.Inst.HideEscapeTimer();
        TimerUI = null;
    }

    private void Update()
    {
        if (!IsPlayerInZone) return;

        Escape_Timer.Tick();
        if (TimerUI != null) TimerUI.UpdateTimer(Escape_Timer); // ?.는 삭제된 UI를 못 거름

        if (Escape_Timer.IsReached)
        {
            IsPlayerInZone = false;
            Escape_Timer.Reset();
            Mgr_UI.Inst.HideEscapeTimer();
            TimerUI = null;
            Mgr_PlayerController.Inst.OpenDeployMap(); // 갈 곳은 지도에서 고름
        }
    }
}
