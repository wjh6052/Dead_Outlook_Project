using UnityEngine;

// 문 상호작용 — F키로 문을 열고 닫음 (DoorLeaf의 Y축 회전)
public class Interactable_Door : Interactable
{
    [Header("문")]
    [Tooltip("회전할 문짝 오브젝트 (비우면 자식 중 DoorLeaf 자동 탐색)")]
    [SerializeField] private Transform DoorLeaf;

    [Tooltip("열릴 때 Y축 회전 각도 (도) — PF_StationSteelDoor 기본은 -90")]
    [SerializeField] private float OpenAngle = -90f;

    [Tooltip("열리고 닫히는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0.05f)] private float OpenDuration = 0.35f;

    [Tooltip("true면 플레이어 반대 방향으로 열림, false면 항상 OpenAngle 방향으로 열림")]
    [SerializeField] private bool OpenAwayFromPlayer = false;

    [Tooltip("시작할 때 열린 상태로 둘지 여부")]
    [SerializeField] private bool StartOpen = false;

    [Header("상호작용 문구")]
    [Tooltip("문이 열려 있을 때 표시될 문구 (닫혀 있을 때는 InteractText 사용)")]
    [SerializeField] private string CloseText = "닫기";

    public bool IsOpen { get; private set; } // 현재 문이 열린 상태인지
    public bool IsMoving { get; private set; } // 현재 문이 회전 중인지

    private Quaternion ClosedRotation; // 닫힌 상태의 로컬 회전
    private float CurrentAngle; // 현재 열린 각도 (도)
    private float TargetAngle; // 목표 각도 (도)
    private float StartAngle; // 이번 회전 시작 각도 (도)
    private float MoveElapsed; // 이번 회전 경과 시간 (초)
    private float MoveDuration; // 이번 회전 소요 시간 (초)
    private bool IsFocused; // 레이에 감지된 상태인지

    // 상호작용 UI 위치 — DoorLeaf 메쉬 중앙 + 플레이어 방향 앞면 + InteractUIOffset
    public override Vector3 InteractUIPosition => GetMeshFrontPosition(DoorLeaf);

    private void Start()
    {
        if (DoorLeaf == null) DoorLeaf = transform.Find("DoorLeaf");
        if (DoorLeaf == null) DoorLeaf = transform;

        ClosedRotation = DoorLeaf.localRotation;

        if (StartOpen) SetOpen(true, instant: true);
    }

    private void Update()
    {
        if (!IsMoving) return;

        MoveElapsed += Time.deltaTime;
        float t = MoveDuration > 0f ? Mathf.Clamp01(MoveElapsed / MoveDuration) : 1f;
        float eased = Mathf.SmoothStep(0f, 1f, t);

        CurrentAngle = Mathf.Lerp(StartAngle, TargetAngle, eased);
        ApplyAngle(CurrentAngle);

        if (t >= 1f)
        {
            CurrentAngle = TargetAngle;
            ApplyAngle(CurrentAngle);
            IsMoving = false;
        }

        // 포커스 중 문이 움직이면 UI 위치도 따라 이동
        if (IsFocused && Mgr_UI.Inst != null)
            Mgr_UI.Inst.ShowInteractUI(true, this, GetInteractText());
    }

    public override void OnFocus()
    {
        IsFocused = true;
        base.OnFocus();
    }

    public override void OnLoseFocus()
    {
        IsFocused = false;
        base.OnLoseFocus();
    }

    public override string GetInteractText()
    {
        if (IsOpen) return string.IsNullOrEmpty(CloseText) ? "닫기" : CloseText;
        return string.IsNullOrEmpty(InteractText) ? "열기" : InteractText;
    }

    public override void Interact()
    {
        if (!CanInteract) return;
        Toggle();
    }

    // 열기 · 닫기 전환
    public void Toggle() => SetOpen(!IsOpen);

    // 문 열기
    public void Open(bool instant = false) => SetOpen(true, instant);

    // 문 닫기
    public void Close(bool instant = false) => SetOpen(false, instant);

    // 문 상태 설정
    public void SetOpen(bool open, bool instant = false)
    {
        IsOpen = open;
        StartAngle = CurrentAngle;
        TargetAngle = open ? ResolveOpenAngle() : 0f;

        if (instant || OpenDuration <= 0f)
        {
            CurrentAngle = TargetAngle;
            ApplyAngle(CurrentAngle);
            IsMoving = false;
        }
        else
        {
            float fullSpan = Mathf.Max(1f, Mathf.Abs(OpenAngle));
            float remainRatio = Mathf.Clamp01(Mathf.Abs(TargetAngle - StartAngle) / fullSpan);
            MoveDuration = Mathf.Max(0.05f, OpenDuration * remainRatio);
            MoveElapsed = 0f;
            IsMoving = true;
        }

        // 포커스 중이면 문구 즉시 갱신 (열기 ↔ 닫기)
        if (IsFocused && Mgr_UI.Inst != null)
            Mgr_UI.Inst.ShowInteractUI(true, this, GetInteractText());
    }

    // 열릴 각도 계산 — OpenAwayFromPlayer가 켜져 있으면 플레이어 반대쪽으로 열림
    private float ResolveOpenAngle()
    {
        if (!OpenAwayFromPlayer || Character_Player.Inst == null) return OpenAngle;

        Vector3 toPlayer = Character_Player.Inst.transform.position - transform.position;
        float dot = Vector3.Dot(transform.forward, toPlayer);
        float absAngle = Mathf.Abs(OpenAngle);

        // 플레이어가 +Z(앞)에 있으면 -Z쪽(+absAngle), -Z(뒤)에 있으면 +Z쪽(-absAngle)으로 열림
        return dot >= 0f ? absAngle : -absAngle;
    }

    private void ApplyAngle(float angle)
    {
        if (DoorLeaf == null) return;
        DoorLeaf.localRotation = ClosedRotation * Quaternion.Euler(0f, angle, 0f);
    }
}
