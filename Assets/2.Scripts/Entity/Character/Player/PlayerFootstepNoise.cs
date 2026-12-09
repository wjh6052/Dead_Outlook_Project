using UnityEngine;

// 플레이어 발소리 소음 — 걸은 거리가 보폭을 넘을 때마다 Mgr_Noise로 소음 (값은 Mgr_Noise, 웅크려 걷기 · 공중 · 잡힘은 소리 없음)
public class PlayerFootstepNoise : MonoBehaviour
{
    private const float TeleportDistance = 2f; // 한 프레임에 이보다 멀리 움직이면 순간 이동 (맵 이동 · 스폰) — 걸음으로 안 셈

    [Tooltip("걷기 보폭 (m) — 이만큼 걸을 때마다 발소리 소음 한 번")]
    [SerializeField] private float WalkStride      = 2.7f;
    [Tooltip("뛰기 보폭 (m)")]
    [SerializeField] private float RunStride       = 3.3f;
    [Tooltip("웅크려 뛰기 보폭 (m)")]
    [SerializeField] private float CrouchRunStride = 2.7f;

    private PlayerMovement Movement;     // 자세 · 속도 · 땅 · 잡힘 상태
    private InventoryComponent_Player Inventory; // 신발 칸 확인
    private Vector3        LastPosition; // 지난 프레임 위치
    private float          Walked;       // 지난 발소리 뒤로 걸은 거리 (m)


    private void Awake()
    {
        Movement  = GetComponent<PlayerMovement>();
        Inventory = GetComponent<InventoryComponent_Player>();
    }

    private void Start()
    {
        LastPosition = transform.position;
    }

    // 걸은 거리 쌓기 → 보폭을 넘으면 소음
    private void Update()
    {
        Vector3 delta = transform.position - LastPosition;
        delta.y      = 0f; // 수평 거리만
        LastPosition = transform.position;

        if (!TryGetStepType(out ENoiseType type)) { Walked = 0f; return; } // 소리 안 나는 상태
        float stride = type == ENoiseType.Run ? RunStride : type == ENoiseType.CrouchRun ? CrouchRunStride : WalkStride; // 걸음 종류별 보폭
        if (delta.magnitude > TeleportDistance) return;

        Walked += delta.magnitude;
        if (Walked < stride) return;

        Walked -= stride;
        Mgr_Noise.Inst.MakeNoise(gameObject, type);

        // 발소리 — 소음과 같은 때, 신은 신발 종류로 (신발 없으면 맨발) · 걷기는 PlayerFootstepSound가 발 닿을 때
        // 지금 안 씀 — 뛰기 · 웅크려 뛰기 소리 넣을 때 되살림
        // if (type == ENoiseType.Walk) return;
        // Mgr_Sound.Inst.PlayFootstep(type, GetFootwear(), transform.position);
    }

    // 신은 신발의 발 종류 — 신발 없으면 맨발
    public EFootwearType GetFootwear()
    {
        return Inventory != null && Inventory.GetEquip(EEquipSlotType.Shoes) is Item_Armor shoes ? shoes.FootwearType : EFootwearType.Barefoot;
    }

    // 지금 걸음의 소음 종류 — 소리가 안 나면 false (멈춤 · 웅크려 걷기 · 공중 · 잡힘 · 로딩)
    public bool TryGetStepType(out ENoiseType type)
    {
        type = ENoiseType.Walk;
        if (Mgr_Game.Inst == null || Mgr_Game.Inst.GameState != EGameState.Play || Mgr_Noise.Inst == null) return false;
        if (!Movement.bIsGrounded || Movement.IsGrabbed || Movement.SpeedType == ESpeedType.Idle) return false;

        bool isCrouch = Movement.StanceType == EStanceType.Crouch;
        bool isRun    = Movement.SpeedType == ESpeedType.Run;
        if (isCrouch && !isRun) return false; // 웅크려 걷기 — 소리 없음

        type = isCrouch ? ENoiseType.CrouchRun : isRun ? ENoiseType.Run : ENoiseType.Walk;
        return true;
    }
}
