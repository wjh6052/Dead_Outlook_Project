using UnityEngine;

// 플레이어 던지기 — 오른손 던지는 아이템 조준 궤적 · 손에서 놓기 (Character_Player/Attack이 넘김)
[RequireComponent(typeof(LineRenderer))]
public class PlayerThrow : MonoBehaviour
{
    [Tooltip("화면 가운데 방향에 더하는 위쪽 비율 — 클수록 높이 던짐")]
    [SerializeField] private float UpwardBias = 0.15f;
    [Tooltip("궤적 점 개수")]
    [SerializeField] private int   TrajectorySteps = 40;
    [Tooltip("궤적 점 사이 시간 (초)")]
    [SerializeField] private float TrajectoryStepTime = 0.05f;

    private const float ThrowTimeout = 2f; // 던지기 시작 뒤 이벤트가 안 오면 (잡힘 등으로 끊김) 던지는 중 해제 (초)

    private Character_Player Player; // 같은 오브젝트의 플레이어
    private LineRenderer     Line;   // 조준 궤적
    private float            ThrowStartTime; // 던지기 동작 시작 시각

    public bool IsThrowing { get; private set; } // 던지기 동작 중 · 아직 손에서 안 놓음

    public Item_Throwable HeldThrowable => Player.CurrentWeapon_R != null ? Player.CurrentWeapon_R.ItemData as Item_Throwable : null; // 오른손에 든 던지는 아이템 (없으면 null)


    private void Awake()
    {
        Player = GetComponent<Character_Player>();
        Line   = GetComponent<LineRenderer>();
        Line.useWorldSpace = true;
        Line.positionCount = 0;
        Line.enabled       = false;
    }

    // 팔을 다 올려 조준 중이면 궤적 표시
    private void LateUpdate()
    {
        if (IsThrowing && (HeldThrowable == null || Time.time - ThrowStartTime > ThrowTimeout)) IsThrowing = false; // 끊긴 던지기 정리

        Item_Throwable item = HeldThrowable;
        bool show = item != null && Player.Animator.IsAim && !Player.HasPendingWeapon && !IsThrowing && Player.Animator.IsThrowReady;
        if (Line.enabled != show) Line.enabled = show;
        if (show) DrawTrajectory(item);
    }


    // 던지기 시도 — 팔을 다 올려 조준 중이면 던지기 동작 시작 (Character_Player/Attack), 손에서 놓기는 이벤트 OnThrowRelease → Release
    public bool TryThrow()
    {
        if (HeldThrowable == null || !Player.Animator.IsAim || Player.HasPendingWeapon) return false;
        if (IsThrowing || !Player.Animator.IsThrowReady) return false; // 던지는 중 · 팔을 아직 다 안 올림

        IsThrowing     = true;
        ThrowStartTime = Time.time;
        Player.Animator.PlayThrowRelease();
        return true;
    }

    // 손에서 놓기 — 날아가는 물건 생성 후 허리 칸 묶음 하나 줄이기 (0개면 칸 · 손 비움)
    public void Release()
    {
        if (!IsThrowing) return; // 던지기 동작에서만
        IsThrowing = false;

        Item_Throwable item = HeldThrowable;
        if (item == null) return;

        ThrownObject.Spawn(item, item.GetNextThrowCount(), GetThrowOrigin(), GetThrowVelocity(item), gameObject); // 맨 앞 개를 던짐
        Mgr_Sound.Inst.PlayAt(ESoundType.Throw, GetThrowOrigin()); // 던지기 소리

        InventoryComponent_Player inventory = Player.InventoryComp;
        if (item.Amount > 1)
        {
            item.SetAmount(item.Amount - 1); // 맨 앞 개가 빠짐
            inventory.OnItemChanged(); // 무게 · UI 갱신
        }
        else inventory.SetEquip(EEquipSlotType.Throwable, null); // 마지막 하나 — 칸 · 손 비움
    }

    // 던지는 위치 — 오른손
    private Vector3 GetThrowOrigin() => Player.MeshComp.HandSocket_R.position;

    // 던지는 속도 — 화면 가운데 방향 + 위쪽 보정, 아이템의 던지는 힘
    private Vector3 GetThrowVelocity(Item_Throwable item)
    {
        Transform cam = Mgr_Camera.Inst.CameraController.MainCamera.transform;
        return (cam.forward + Vector3.up * UpwardBias).normalized * item.ThrowForce;
    }

    // 포물선 궤적 — 부딪히는 곳까지만 (플레이어 레이어 제외)
    private void DrawTrajectory(Item_Throwable item)
    {
        Vector3 origin   = GetThrowOrigin();
        Vector3 velocity = GetThrowVelocity(item);
        int     mask     = ~(1 << gameObject.layer);

        Line.positionCount = TrajectorySteps;
        Vector3 prev = origin;
        Line.SetPosition(0, origin);
        for (int i = 1; i < TrajectorySteps; i++)
        {
            float   t     = i * TrajectoryStepTime;
            Vector3 point = origin + velocity * t + 0.5f * Physics.gravity * t * t;
            if (Physics.Linecast(prev, point, out RaycastHit hit, mask, QueryTriggerInteraction.Ignore))
            {
                Line.SetPosition(i, hit.point);
                Line.positionCount = i + 1; // 부딪힌 곳에서 끝
                return;
            }
            Line.SetPosition(i, point);
            prev = point;
        }
    }
}
