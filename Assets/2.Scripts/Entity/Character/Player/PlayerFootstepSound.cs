using UnityEngine;

// 발소리 (걷기 · 뛰기 · 웅크려 걷기 · 웅크려 뛰기) — 발 뼈가 들렸다가 내려와 땅에 닿을 때마다 재생 (소음과 별개, 신발 판단은 PlayerFootstepNoise)
public class PlayerFootstepSound : MonoBehaviour
{
    [Tooltip("발목 뼈가 이 높이(m, 플레이어 위치 기준)보다 올라가면 발을 든 것으로 봄")]
    [SerializeField] private float LiftHeight  = 0.16f;
    [Tooltip("든 발이 이 높이(m)보다 내려오면 밟은 것으로 보고 발소리")]
    [SerializeField] private float PlantHeight = 0.13f;

    private PlayerFootstepNoise Noise;        // 신발 종류
    private PlayerMovement      Movement;     // 자세 · 속도 · 땅 · 잡힘 상태
    private Animator            Anim;         // 자식 모델의 Animator (모델 교체 시 다시 찾음)
    private bool                bLeftLifted;  // 왼발을 든 상태
    private bool                bRightLifted; // 오른발을 든 상태


    private void Awake()
    {
        Noise    = GetComponent<PlayerFootstepNoise>();
        Movement = GetComponent<PlayerMovement>();
    }

    // 애니메이션 적용 뒤 양발 높이 확인
    private void LateUpdate()
    {
        if (Anim == null) Anim = GetComponentInChildren<Animator>(); // Animator는 자식 모델에 있음
        if (Anim == null || Noise == null || Movement == null || Mgr_Sound.Inst == null) return;

        bool canPlay = TryGetFootstepType(out EFootstepType type);
        CheckFoot(HumanBodyBones.LeftFoot,  ref bLeftLifted,  canPlay, type);
        CheckFoot(HumanBodyBones.RightFoot, ref bRightLifted, canPlay, type);
    }

    // 지금 걸음의 발소리 종류 — 소리가 안 나면 false (멈춤 · 공중 · 잡힘 · 로딩)
    private bool TryGetFootstepType(out EFootstepType type)
    {
        type = EFootstepType.Walk;
        if (Mgr_Game.Inst == null || Mgr_Game.Inst.GameState != EGameState.Play) return false;
        if (!Movement.bIsGrounded || Movement.IsGrabbed || Movement.SpeedType == ESpeedType.Idle) return false;

        bool isCrouch = Movement.StanceType == EStanceType.Crouch;
        bool isRun    = Movement.SpeedType == ESpeedType.Run;
        type = isCrouch ? (isRun ? EFootstepType.CrouchRun : EFootstepType.CrouchWalk) : (isRun ? EFootstepType.Run : EFootstepType.Walk);
        return true;
    }

    // 발 하나 — 들림 → 밟음이 되는 순간 발소리
    private void CheckFoot(HumanBodyBones bone, ref bool bLifted, bool canPlay, EFootstepType type)
    {
        Transform foot = Anim.GetBoneTransform(bone);
        if (foot == null) return;

        float height = foot.position.y - transform.position.y;
        if (height > LiftHeight) { bLifted = true; return; }
        if (!bLifted || height > PlantHeight) return;

        bLifted = false;
        if (canPlay) Mgr_Sound.Inst.PlayFootstep(type, Noise.GetFootwear(), foot.position);
    }
}
