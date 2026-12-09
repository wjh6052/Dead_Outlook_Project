using UnityEngine;
using KinematicCharacterController;
using KINEMATION.Shared.KAnimationCore.Runtime.Core;
using KINEMATION.MotionWarping.Runtime.Core;
using KINEMATION.MotionWarping.Runtime.Utility;

// 이동 속도 상태
public enum ESpeedType
{
    Idle,  // 정지
    Walk,  // 걷기
    Run,   // 뛰기
}

// 자세 상태
public enum EStanceType
{
    Stand,  // 서있음
    Crouch, // 웅크림
}

// 걸음 종류별 이동 설정 (CAS 예제의 걸음 설정과 같은 구성)
[System.Serializable]
public struct FMoveGait
{
    [Tooltip("이동 속도 (m/s)")]
    public float Velocity;
    [Tooltip("빨라질 때 속도가 목표를 따라가는 빠르기")]
    public float Acceleration;
    [Tooltip("느려질 때 속도가 목표를 따라가는 빠르기")]
    public float Deceleration;
    [Tooltip("이동 방향으로 몸이 도는 속도")]
    public float RotationSpeed;
}

public class PlayerMovement : MonoBehaviour, ICharacterController
{
    #region 입력 (Mgr_PlayerController에서 매 프레임 설정)
    public Vector2 MoveInput    { get; set; } // 이동 입력 (WASD)
    public bool    bRunInput    { get; set; } // 달리기 버튼
    public bool    bJump        { get; set; } // 점프 버튼
    public bool    bAim         { get; set; } // 조준 버튼
    private bool   IsAiming => bAim; // 앉은 상태에서는 조준 무시 → 앉아서도 조준 (웅크림 8방향 다리 · Aim Move Tree)
    public bool    bCrouchInput { get; set; } // 웅크리기 버튼

    #endregion

    #region 상태
    [field: Tooltip("현재 이동 속도 (m/s)")]
    [field: SerializeField] public float CurrentSpeed { get; private set; } // 현재 이동 속도 (m/s)
    [field: Tooltip("자세 상태 (Stand / Crouch)")]
    [field: SerializeField] public EStanceType StanceType   { get; private set; } // 자세 상태 (Stand / Crouch / Air)
    [field: Tooltip("이동 속도 상태 (Idle / Walk / Run)")]
    [field: SerializeField] public ESpeedType  SpeedType    { get; private set; } // 이동 속도 상태 (Idle / Walk / Run)
    [field: Tooltip("지면 접촉 여부")]
    [field: SerializeField] public bool        bIsGrounded  { get; private set; } // 지면 접촉 여부
    public Collider GroundCollider => KCC.GroundingStatus.GroundCollider; // 밟고 있는 충돌체 (공중이면 null)
    [field: Tooltip("좀비에게 잡혀 있는지 여부")]
    [field: SerializeField] public bool        IsGrabbed    { get; private set; } // 좀비에게 잡혀 있는지 여부
    [field: Tooltip("고정 여부 — 로딩 중 이동 · 중력 정지")]
    [field: SerializeField] public bool        IsFrozen     { get; private set; }
    public void SetFreeze(bool isFrozen) { IsFrozen = isFrozen; }
    public Transform IgnoreCollisionRoot { get; private set; } // 이 오브젝트 아래 충돌체와는 안 부딪힘 (자는 동안 잠자리, 없으면 null)
    public Vector3? AutoMoveDirection { get; private set; } // 코드가 대신 걷는 월드 방향 — 있으면 카메라 대신 이 방향 (잠자리로 걸어가기, 없으면 null)
    public void SetAutoMove(Vector3? direction) { AutoMoveDirection = direction; }
    public void SetIgnoreCollision(Transform root) { IgnoreCollisionRoot = root; }

    #endregion


    [Header("이동")]
    [Tooltip("걷기 설정 (CAS 예제의 조깅 값)")]
    [SerializeField] private FMoveGait WalkGait = new FMoveGait { Velocity = 3f, Acceleration = 1.8f, Deceleration = 1.5f, RotationSpeed = 5f };
    [Tooltip("달리기 설정 (CAS 예제의 질주 값)")]
    [SerializeField] private FMoveGait RunGait  = new FMoveGait { Velocity = 5f, Acceleration = 1.7f, Deceleration = 2f, RotationSpeed = 4f };
    [Tooltip("입력을 놓았을 때 멈추는 빠르기")]
    [SerializeField] private float IdleDeceleration = 50f;

    [Header("웅크리기")]
    [Tooltip("웅크리며 걷기 설정 (CAS 예제의 앉아 걷기 값)")]
    [SerializeField] private FMoveGait CrouchGait    = new FMoveGait { Velocity = 1.1f, Acceleration = 2.2f, Deceleration = 2f, RotationSpeed = 4f };
    [Tooltip("웅크리며 뛰기 설정 (CAS 예제에 없음 — 속도만 우리 값)")]
    [SerializeField] private FMoveGait CrouchRunGait = new FMoveGait { Velocity = 3f, Acceleration = 2.2f, Deceleration = 2f, RotationSpeed = 4f };
    [Tooltip("서 있을 때 캡슐 높이 (m)")]
    [SerializeField] private float StandHeight  = 2f; // 기립 시 캡슐 높이 (m)
    [Tooltip("웅크렸을 때 캡슐 높이 (m)")]
    [SerializeField] private float CrouchHeight = 1f; // 웅크리기 시 캡슐 높이 (m)

    [Header("점프")]
    [Tooltip("점프 시 위로 가해지는 힘")]
    [SerializeField] private float JumpForce = 5f; // 점프 시 위로 가해지는 힘

    [Header("회전")]
    [Tooltip("조준 중 몸이 카메라 방향으로 도는 속도 — 높을수록 즉각 회전")]
    [SerializeField] private float AimRotationSpeed = 10f;
    [Tooltip("카메라 쪽으로 머리 · 목이 좌우로 먼저 돌아가는 최대 각도 (도)")]
    [SerializeField] private float LookMaxHeadYaw = 50f;
    public float GetLookMaxHeadYaw() => LookMaxHeadYaw;
    [Tooltip("머리 각도를 넘으면 허리 · 가슴이 더 돌아가는 최대 각도 (도) — 머리 + 허리를 넘으면 더 돌아보지 않음 (서 있을 때 몸은 돌리지 않음)")]
    [SerializeField] private float LookMaxBodyYaw = 30f;
    public float GetLookMaxBodyYaw() => LookMaxBodyYaw;

    private bool bPrevCrouch;    // 이전 프레임 웅크리기 버튼 상태 — 상승 엣지 감지용
    private bool bPrevJump;      // 이전 프레임 점프 버튼 상태 — 상승 엣지 감지용
    private bool bPrevGrounded;  // 이전 프레임 지면 접촉 여부 — 착지 감지용
    [HideInInspector] public bool doJump; // 이번 프레임 점프 실행 플래그

    private Vector3 RootMotionVelocity; // 루트 모션 속도 캐시 — OnAnimatorMove에서 갱신

    private FMoveGait ActiveGait;        // 지금 쓰는 걸음 설정
    private int       PrevGaitRank = -1; // 이전 걸음 순위 (0 정지 · 1 앉아 걷기 · 2 앉아 뛰기 · 3 걷기 · 4 뛰기)
    private Vector3   MoveVelocity;      // 서서히 따라가는 수평 이동 속도

    // 위치 맞춤 (암살 등) — 정해진 시간 동안 목표 위치 · 방향으로 미끄러지듯 이동 (StartAlign)
    private Vector3    AlignOffset;         // 시작 → 목표 위치 차이 (수평)
    private Quaternion AlignStartRotation;  // 시작 방향
    private Quaternion AlignTargetRotation; // 목표 방향
    private float      AlignDuration;       // 맞추는 시간
    private float      AlignTime;           // 지난 시간 (AlignDuration 이상이면 끝)

    [Header("위치 맞춤 (Motion Warping)")]
    [Tooltip("암살 위치 맞춤을 맡는 CAS Motion Warping — 플레이어와 떨어진 대리 오브젝트에 붙임 (대리 위치를 KCC가 따라감)")]
    [SerializeField] private MotionWarpingComponent Warp;
    public bool IsWarping => Warp != null && Warp.IsActive(); // 워핑 재생 중
    private static readonly int HashRootMotionTag = UnityEngine.Animator.StringToHash("RootMotion"); // 루트 모션으로 이동할 애니메이터 상태 태그

    private Character_Player        Player;   // 플레이어 엔티티
    private KinematicCharacterMotor KCC;      // KCC 물리 처리 컴포넌트
    private PlayerAnimator          Animator; // 애니메이터 — AfterCharacterUpdate에서 값 전달
    private Animator                Anim;     // Unity Animator — deltaPosition 접근용

    private void Awake()
    {
        Player   = GetComponent<Character_Player>();
        KCC      = GetComponent<KinematicCharacterMotor>();
        Animator = GetComponent<PlayerAnimator>();
        Anim     = GetComponentInChildren<Animator>(); // Animator는 자식 모델에 있음
        KCC.CharacterController = this; // KCC가 이 스크립트를 컨트롤러로 사용하도록 등록
    }

    private void Start()
    {
        if (Anim != null) UpdateStandHeight(Anim.transform); // 시작 모델 키에 맞춰 캡슐 높이 조절
    }

    // 모델이 바뀌면 새 Animator로 (PlayerModel/ChangeModel)
    public void RebindModel(Animator newAnim)
    {
        Anim = newAnim;
        if (Anim != null) UpdateStandHeight(Anim.transform); // 새 모델 키에 맞춰 캡슐 높이 조절
    }

    // 모델의 몸 · 얼굴 메쉬 정점으로 실제 키를 측정해 StandHeight와 KCC 캡슐 높이 갱신
    private void UpdateStandHeight(Transform modelRoot)
    {
        if (modelRoot == null) return;

        float minY = float.MaxValue;
        float maxY = float.MinValue;
        Mesh  baked = null;

        foreach (SkinnedMeshRenderer smr in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (smr.sharedMesh == null) continue;
            if (smr.GetComponentInParent<EquipItem>() != null) continue; // 착용한 옷 · 장비 제외
            if (smr.name.IndexOf("hair", System.StringComparison.OrdinalIgnoreCase) >= 0) continue; // 머리카락 제외

            Vector3[] verts;
            Matrix4x4 toModel = modelRoot.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            if (smr.sharedMesh.isReadable)
            {
                verts = smr.sharedMesh.vertices; // 애니메이션 자세와 무관한 기준 키
            }
            else
            {
                if (baked == null) baked = new Mesh();
                smr.BakeMesh(baked);
                verts = baked.vertices;
            }

            for (int i = 0; i < verts.Length; i++)
            {
                float y = toModel.MultiplyPoint3x4(verts[i]).y;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        if (baked != null) Destroy(baked);

        float height = maxY - minY;
        if (height <= 0.5f || height > 3f) return; // 비정상 측정값 무시

        StandHeight = height;
        if (KCC != null && StanceType != EStanceType.Crouch)
            KCC.SetCapsuleDimensions(KCC.Capsule.radius, StandHeight, StandHeight * 0.5f);
    }

    // Apply Root Motion 대신 Unity가 호출 — 루트 모션 델타를 KCC 속도로 변환해 캐싱
    // 모델의 PlayerAnimationEvents.OnAnimatorMove에서 호출
    public void UpdateRootMotion()
    {
        if (Time.deltaTime <= 0f) return; // 히트 스톱 등 게임 시간 정지 — 0으로 나누기 방지 (이전 속도 유지)
        RootMotionVelocity = Anim.deltaPosition / Time.deltaTime;
    }

    // 웅크리기 토글 — 조건 확인 후 SetCrouch 호출
    private void TryToggleCrouch()
    {
        if (StanceType != EStanceType.Crouch)
            SetCrouch(true);
        else if (CanStandUp())
            SetCrouch(false);
    }

    // 웅크리기 상태 설정 — 캡슐 크기·StanceType·카메라 높이 일괄 처리
    private void SetCrouch(bool isCrouching)
    {
        if (isCrouching)
        {
            StanceType = EStanceType.Crouch;
            KCC.SetCapsuleDimensions(KCC.Capsule.radius, CrouchHeight, CrouchHeight * 0.5f);
        }
        else
        {
            StanceType = EStanceType.Stand;
            KCC.SetCapsuleDimensions(KCC.Capsule.radius, StandHeight, StandHeight * 0.5f);
        }
        Player.SetCrouching(isCrouching);
    }

    // 머리 위 공간 확인 — 캡슐 캐스트로 일어설 공간이 있는지 검사
    private bool CanStandUp()
    {
        float   r      = KCC.Capsule.radius;
        Vector3 bottom = KCC.TransientPosition + Vector3.up * r;           // 캡슐 하단 구체 중심
        Vector3 top    = KCC.TransientPosition + Vector3.up * (StandHeight - r); // 캡슐 상단 구체 중심
        int     mask   = 1 << 0;                                              // Default 레이어만 체크
        return !Physics.CheckCapsule(bottom, top, r - 0.01f, mask, QueryTriggerInteraction.Ignore);
    }

    // 카메라 방향 기준으로 이동 입력을 월드 방향으로 변환
    public Vector3 GetDesiredMoveDirection()
    {
        if (MoveInput.sqrMagnitude < 0.01f) return Vector3.zero; // 입력 없으면 zero 반환
        if (AutoMoveDirection.HasValue) return AutoMoveDirection.Value; // 코드가 대신 걷는 중

        // 카메라의 forward/right를 수평면에 투영해 Y축 회전만 반영
        Transform cam     = Camera.main.transform;
        Vector3   forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3   right   = Vector3.ProjectOnPlane(cam.right,   Vector3.up).normalized;

        return (forward * MoveInput.y + right * MoveInput.x).normalized;
    }

    // 대상 위치를 향해 즉시 회전 — 높이 차이는 무시하고 수평으로만 회전
    public void LookAt(Vector3 targetPosition)
    {
        Vector3 dir = Vector3.ProjectOnPlane(targetPosition - KCC.TransientPosition, Vector3.up);
        if (dir.sqrMagnitude < 0.0001f) return; // 같은 위치면 방향을 정할 수 없음

        KCC.SetRotation(Quaternion.LookRotation(dir)); // KCC가 회전을 관리하므로 transform 대신 KCC로 지정
    }

    // 지정한 위치 · 방향으로 즉시 이동 — KCC가 위치를 관리하므로 transform 대신 KCC로 지정 (맵 이동 스폰 등)
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        KCC.SetPositionAndRotation(position, rotation);
        KCC.BaseVelocity = Vector3.zero; // 로딩 중 떨어지던 속도 초기화 — 스폰 자리에서 새로 시작
    }

    // 위치 맞춤 시작 — duration초 동안 목표 위치 · 방향으로 미끄러지듯 이동 (Character_Player.Assassinate에서 호출)
    public void StartAlign(Vector3 position, Quaternion rotation, float duration)
    {
        AlignOffset         = Vector3.ProjectOnPlane(position - KCC.TransientPosition, Vector3.up);
        AlignStartRotation  = KCC.TransientRotation;
        AlignTargetRotation = rotation;
        AlignDuration       = Mathf.Max(duration, 0.01f);
        AlignTime           = 0f;
    }

    // 워핑 위치 맞춤 시작 — 루트 모션을 늘이고 줄여 클립 앞부분 안에 목표 위치 · 방향에 도착 (Character_Player.Assassinate에서 호출)
    // position · rotation : 클립 시작 때 서 있어야 할 자리 (암살은 좀비 등 뒤)
    public bool StartWarp(MotionWarpingAsset asset, Vector3 position, Quaternion rotation)
    {
        if (Warp == null || asset == null) return false;

        Warp.transform.SetPositionAndRotation(KCC.TransientPosition, KCC.TransientRotation); // 대리를 지금 자리에서 출발
        Warp.Play(asset, new[] { new WarpPoint { position = position, rotation = rotation } });
        return true;
    }

    // 이번 프레임 몫의 위치 맞춤 속도 — 시간 안에 정확히 목표에 도착 (UpdateVelocity에서 호출)
    private Vector3 GetAlignVelocity(float deltaTime)
    {
        if (AlignTime >= AlignDuration || deltaTime <= 0f) return Vector3.zero;

        float step = Mathf.Min(deltaTime, AlignDuration - AlignTime); // 마지막 프레임은 남은 시간만큼
        AlignTime += deltaTime;
        return AlignOffset * (step / AlignDuration) / deltaTime;
    }

    // 잡힘 — Character_Player.OnGrabbed에서 호출
    // grabberPosition : 잡은 좀비의 위치 (회전 방향 계산용)
    public void OnGrabbed(Vector3 grabberPosition)
    {
        IsGrabbed = true;
        SetCrouch(false);         // 웅크리기 — 선 자세로 초기화
        LookAt(grabberPosition);  // 좀비 방향으로 즉시 회전
    }

    // 잡힘 종료 — Character_Player.OnGrabEnd에서 호출
    public void OnGrabEnd()
    {
        IsGrabbed = false;
    }

    // 현재 재생 중인 상태에 RootMotion 태그가 있는지 확인 — 전환 중이면 다음 상태도 확인
    private bool IsRootMotionState()
    {
        for (int layer = 0; layer < Anim.layerCount; layer++)
        {
            if (Anim.GetCurrentAnimatorStateInfo(layer).tagHash == HashRootMotionTag) return true;
            if (Anim.IsInTransition(layer) && Anim.GetNextAnimatorStateInfo(layer).tagHash == HashRootMotionTag) return true;
        }
        return false;
    }

    // 자세 + 속도 상태로 걸음 설정 선택 — 걸음이 바뀔 때만 갱신 (CAS 예제와 같음)
    private void UpdateActiveGait()
    {
        bool isCrouch = StanceType == EStanceType.Crouch;
        int  rank     = SpeedType == ESpeedType.Idle ? 0
                      : isCrouch ? (SpeedType == ESpeedType.Run ? 2 : 1)
                      :            (SpeedType == ESpeedType.Run ? 4 : 3);
        if (rank == PrevGaitRank) return;

        FMoveGait prevGait = ActiveGait;
        ActiveGait = rank switch
        {
            1 => CrouchGait,
            2 => CrouchRunGait,
            3 => WalkGait,
            4 => RunGait,
            _ => new FMoveGait(),
        };
        if      (rank == 0)           ActiveGait.Deceleration = IdleDeceleration;      // 멈출 때는 빠르게
        else if (PrevGaitRank > rank) ActiveGait.Deceleration = prevGait.Deceleration; // 느린 걸음으로 내려올 때는 이전 걸음의 감속
        PrevGaitRank = rank;
    }


    #region KCC — 매 프레임 호출
    // KCC 업데이트 전 호출 — 입력 전처리, 상태 변경 등 선행 작업
    public void BeforeCharacterUpdate(float deltaTime)
    {
        // 웅크리기 — 버튼을 누른 첫 프레임(상승 엣지)에만 토글
        if (bCrouchInput && !bPrevCrouch) TryToggleCrouch();
        bPrevCrouch = bCrouchInput;

        // 점프 — 지면에 있고 버튼을 누른 첫 프레임에만 실행
        doJump    = bJump && bIsGrounded && !bPrevJump
                 && (StanceType == EStanceType.Crouch || Player.Stamina.Current >= Player.StaminaJumpCost); // 스태미나가 점프 소모량보다 적으면 점프 불가 (웅크린 상태는 일어서기만 하므로 검사 안 함)
        bPrevJump = bJump;

        // 이동 속도 상태 결정
        if      (MoveInput.sqrMagnitude < 0.01f) SpeedType = ESpeedType.Idle;
        else if (bRunInput && !Player.IsExhausted)  SpeedType = ESpeedType.Run; // 탈진 상태면 걷기
        else                                      SpeedType = ESpeedType.Walk;
        UpdateActiveGait();

        // 뛰는 중이면 스태미나 소모 (웅크리며 뛰기 포함)
        if (SpeedType == ESpeedType.Run)
            Player.Stamina.Add(-Player.StaminaRunCost * deltaTime);
    }

    // 캐릭터 속도 결정 — 이동·점프·중력 등 currentVelocity 값을 직접 설정
    public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
    {
        if (IsFrozen) // 고정 중 — 이동 · 중력 정지 (위치 맞춤은 시간만 진행)
        {
            // 땅에 안 닿았으면 아래로만 중력 — 스폰 직후 바닥에 붙어 낙하 자세로 보이지 않게
            currentVelocity = KCC.GroundingStatus.IsStableOnGround ? Vector3.zero : Vector3.up * (currentVelocity.y + Physics.gravity.y * deltaTime);
            MoveVelocity = Vector3.zero;
            GetAlignVelocity(deltaTime);
            return;
        }

        // 워핑 중 — 대리 오브젝트의 수평 위치를 따라감 (높이는 지면 · 중력), 암살이 끊기면 멈춤
        if (IsWarping)
        {
            if (!Animator.IsAssassinatePlaying()) Warp.Stop();
            else if (deltaTime > 0f)
            {
                Vector3 delta = Vector3.ProjectOnPlane(Warp.transform.position - KCC.TransientPosition, Vector3.up);
                float   fall  = KCC.GroundingStatus.IsStableOnGround ? 0f : currentVelocity.y + Physics.gravity.y * deltaTime;
                currentVelocity = delta / deltaTime + Vector3.up * fall;
                MoveVelocity = Vector3.zero;
                return;
            }
        }

        if (KCC.GroundingStatus.IsStableOnGround)
        {
            // RootMotion 태그 상태면 루트 모션 속도 사용 — 애니메이션의 XZ 이동을 KCC에 전달
            if (IsRootMotionState())
            {
                currentVelocity = RootMotionVelocity + GetAlignVelocity(deltaTime); // 위치 맞춤 중이면 그 몫을 더함
                MoveVelocity = Vector3.zero;
                return;
            }

            // 자세 + 속도 상태 조합으로 현재 속도 결정
            CurrentSpeed = ActiveGait.Velocity;
            CurrentSpeed *= Player.GetMoveSpeedMultiplier(); // 디버프 이동 속도 감소 (배고픔 · 초과적)

            // 속도가 목표를 서서히 따라감 — 빨라질 때 가속, 느려질 때 감속 (CAS 예제와 같음)
            Vector3 targetVelocity = GetDesiredMoveDirection() * CurrentSpeed;
            float   interpSpeed    = targetVelocity.sqrMagnitude > MoveVelocity.sqrMagnitude ? ActiveGait.Acceleration : ActiveGait.Deceleration;
            MoveVelocity.x = KMath.FloatInterp(MoveVelocity.x, targetVelocity.x, interpSpeed, deltaTime);
            MoveVelocity.z = KMath.FloatInterp(MoveVelocity.z, targetVelocity.z, interpSpeed, deltaTime);
            currentVelocity = MoveVelocity;
            currentVelocity += GetAlignVelocity(deltaTime); // 위치 맞춤 — 루트 모션 상태로 바뀌기 전 첫 프레임

            if (doJump)
            {
                if (StanceType == EStanceType.Crouch) TryToggleCrouch(); // 웅크린 상태면 일어서기만
                else
                {
                    KCC.ForceUnground();                       // KCC의 지면 고정 해제
                    currentVelocity += Vector3.up * JumpForce; // 위로 힘 적용
                    Player.Stamina.Add(-Player.StaminaJumpCost); // 점프 스태미나 소모
                }
            }
        }
        else
        {
            // 공중 — 중력 누적
            currentVelocity += Physics.gravity * deltaTime;
            MoveVelocity = Vector3.ProjectOnPlane(currentVelocity, Vector3.up); // 착지 때 수평 속도를 이어받음
            GetAlignVelocity(deltaTime); // 공중이면 위치 맞춤은 건너뜀 (시간만 진행)
        }
    }

    // 캐릭터 회전 결정 — currentRotation 값을 직접 설정
    public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
    {
        // 위치 맞춤 중 — 시작 방향 → 목표 방향 (UpdateVelocity보다 먼저 불리므로 이번 프레임 시간까지 포함)
        if (AlignTime < AlignDuration)
        {
            currentRotation = Quaternion.Slerp(AlignStartRotation, AlignTargetRotation, Mathf.Clamp01((AlignTime + deltaTime) / AlignDuration));
            return;
        }

        // 워핑 중 — 대리 오브젝트 방향
        if (IsWarping)
        {
            currentRotation = Warp.transform.rotation;
            return;
        }

        // 조준 중이면 카메라 방향, 아니면 이동 방향으로 회전
        Vector3 lookDir = IsAiming ? Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up)
                                   : GetDesiredMoveDirection();
        float   speed   = IsAiming ? AimRotationSpeed : ActiveGait.RotationSpeed;
        if (lookDir.sqrMagnitude < 0.01f) return; // 서 있음 — 몸은 돌리지 않음 (머리 · 허리 시선만, CAS 예제와 같음)

        currentRotation = Quaternion.Slerp(currentRotation, Quaternion.LookRotation(lookDir), KMath.ExpDecayAlpha(speed, deltaTime));
    }

    // 착지 판정 직후 호출 — 착지 이벤트 처리 (사운드, 이펙트 등)
    public void PostGroundingUpdate(float deltaTime) { }

    // KCC 업데이트 후 호출 — 상태 갱신, 디버그 값 반영 등 후처리
    public void AfterCharacterUpdate(float deltaTime)
    {
        bIsGrounded = KCC.GroundingStatus.IsStableOnGround;

        if (!bIsGrounded)
        {
            if (StanceType == EStanceType.Crouch) SetCrouch(false); // 웅크린 채로 공중 진입 시 즉시 일어서기
        }
        else if (!bPrevGrounded) SetCrouch(false); // 착지 순간 Stand로 복귀
        bPrevGrounded = bIsGrounded;

        Animator.UpdateAnimator(StanceType, SpeedType, bIsGrounded, IsAiming, doJump, MoveInput, IsGrabbed);
    }
    #endregion


    #region KCC — 충돌 콜백
    // 특정 콜라이더와 충돌할지 여부 — false 반환 시 통과 (예: 아군 관통)
    public bool IsColliderValidForCollisions(Collider coll) { return (IgnoreCollisionRoot == null || !coll.transform.IsChildOf(IgnoreCollisionRoot)) && !Player.IsGrabPassCollider(coll); } // 무시할 오브젝트 아래 충돌체 · 잡고 있는 좀비는 통과

    // 바닥 착지 시 호출 — 착지 사운드, 이펙트 등
    public void OnGroundHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport) { }

    // 이동 중 벽·장애물 충돌 시 호출 — 충돌 사운드, 속도 감소 등
    public void OnMovementHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport) { }

    // 충돌 안정성 커스터마이징 — 경사면을 바닥으로 인정할지 등
    public void ProcessHitStabilityReport(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, Vector3 atCharacterPosition, Quaternion atCharacterRotation, ref HitStabilityReport hitStabilityReport) { }

    // 이동 외 물리 충돌 감지 시 호출 — 날아오는 물체에 맞았을 때 등
    public void OnDiscreteCollisionDetected(Collider hitCollider) { }
    #endregion
}
