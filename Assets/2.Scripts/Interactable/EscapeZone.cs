using UnityEngine;

// 필드 → 은신처 귀환 존 — 플레이어가 일정 시간 머물면 씬 전환
public class EscapeZone : MonoBehaviour
{
    [SerializeField] private EScene TargetScene = EScene.Hideout; // 타이머 완료 시 이동할 씬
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
            Mgr_Game.Inst.ChangeScene(TargetScene);
        }
    }
}
