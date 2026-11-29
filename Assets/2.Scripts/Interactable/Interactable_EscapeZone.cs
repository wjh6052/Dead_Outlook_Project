using UnityEngine;

// 필드 탈출 존 — 플레이어가 일정 시간 머물면 출격 지도 열기 (닫으면 구역을 나갔다 들어와야 다시 시작)
// 구역 안에서 상호작용(F)하면 대기 시작 — 공격받거나 · 시작 위치에서 멀어지거나 · 구역을 나가면 취소
public class Interactable_EscapeZone : Interactable
{
    [Tooltip("귀환 타이머 — Max = 상호작용 후 기다리는 시간 (초)")]
    [SerializeField] private FTimer Escape_Timer = new FTimer { Max = 5f }; // 귀환 타이머 (Max = 대기 시간)
    [Tooltip("대기 중 상호작용한 위치에서 이 거리(m)보다 멀어지면 취소")]
    [SerializeField] private float CancelDistance = 3f;
    [Tooltip("true면 플레이어 위치 기준으로 UI 표시 (메쉬 없는 넓은 탈출 구역용), false면 오브젝트 메쉬 앞면 기준")]
    [SerializeField] private bool FollowPlayerUI = false;

    private bool IsPlayerInZone = false;
    private bool IsEscaping = false;  // 대기 중 (상호작용 후 타이머 진행)
    private Vector3 StartPosition;    // 상호작용한 플레이어 위치
    private UI_EscapeTimer TimerUI; // 표시 중인 탈출 타이머 UI

    public override bool CanInteract => base.CanInteract && IsPlayerInZone && !IsEscaping; // 구역 안 · 대기 전에만
    public override Vector3 InteractUIPosition => FollowPlayerUI && Character_Player.Inst != null ? Character_Player.Inst.transform.position + InteractUIOffset : base.InteractUIPosition;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        IsPlayerInZone = true;
        Mgr_PlayerController.Inst.SetEscapeZone(this); // 구역 안에서는 레이가 구역을 못 맞힘 — 등록해서 포커스
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        IsPlayerInZone = false;
        if (Mgr_PlayerController.Inst.CurrentEscapeZone == this) Mgr_PlayerController.Inst.SetEscapeZone(null);
        CancelEscape();
    }

    private void Update()
    {
        if (!IsEscaping) return;

        // 잡힘 · 사망 · 시작 위치에서 멀어짐 — 취소
        EPlayState state = Mgr_PlayerController.Inst.PlayState;
        if (state == EPlayState.Grabbed || state == EPlayState.Dead
            || Vector3.Distance(Character_Player.Inst.transform.position, StartPosition) > CancelDistance)
        {
            CancelEscape();
            return;
        }

        Escape_Timer.Tick();
        if (TimerUI != null) TimerUI.UpdateTimer(Escape_Timer); // ?.는 삭제된 UI를 못 거름

        if (Escape_Timer.IsReached)
        {
            StopEscape();
            if (Mgr_Game.Inst.IsAdmin) Mgr_PlayerController.Inst.OpenDeployMap(); // 어드민: 지도에서 선택
            else                       Mgr_Game.Inst.ChangeScene(EScene.Hideout); // 일반: 확인 창 없이 바로 은신처로 귀환
        }
    }

    private void OnDisable()
    {
        StopEscape(); // 맵이 내려가도 공격 구독 · 타이머 UI 정리
    }

    // F — 대기 시작 (탈출 타이머 UI 표시, 공격받으면 취소)
    public override void Interact()
    {
        if (!CanInteract) return;

        IsEscaping    = true;
        StartPosition = Character_Player.Inst.transform.position;
        Escape_Timer.Reset();
        TimerUI = Mgr_UI.Inst.ShowEscapeTimer();
        Character_Player.Inst.OnDamaged += CancelEscape;
        OnLoseFocus(); // 대기 중에는 F 안내 숨김
    }

    // 대기 취소 — 알림 표시
    private void CancelEscape()
    {
        if (!IsEscaping) return;
        StopEscape();
        Mgr_UI.Inst.ShowSystemMessage("귀환이 취소되었습니다");
    }

    // 대기 끝 — 타이머 · UI · 공격 구독 정리
    private void StopEscape()
    {
        if (!IsEscaping) return;
        IsEscaping = false;
        Escape_Timer.Reset();
        Mgr_UI.Inst.HideEscapeTimer();
        TimerUI = null;
        if (Character_Player.Inst != null) Character_Player.Inst.OnDamaged -= CancelEscape;
    }
}
