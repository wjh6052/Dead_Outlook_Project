using UnityEngine;

public enum EAnimatorLayer
{
    Base  = 0, // 이동, 대기
    Upper = 1, // 무기 꺼내기, 조준 상체
    Arm_L = 2, // 왼팔만 — 왼쪽 허리 무기 꺼내기 · 넣기
    Arm_R = 3, // 오른팔만 — 오른쪽 허리 무기 꺼내기 · 넣기
    Full  = 4, // 전신 공격, 공중, 앉기 시작
}

public class PlayerAnimator : MonoBehaviour
{
    #region 설정
    [Tooltip("MoveX/MoveZ 파라미터 보간 시간 (초) — 값이 클수록 방향 전환이 부드러워짐")]
    [SerializeField] private float MoveDampTime = 0.1f;
    [Tooltip("SpeedType 파라미터 보간 시간 (초) — 값이 클수록 걷기↔뛰기 전환이 부드러워짐")]
    [SerializeField] private float SpeedTypeDampTime = 0.2f;
    [Tooltip("StanceType 파라미터 보간 시간 (초) — 값이 클수록 자세 전환이 부드러워짐")]
    [SerializeField] private float StanceTypeDampTime = 0.15f;
    [Tooltip("우클릭 자세로 바뀌는 시간 (초)")]
    [SerializeField] private float UpperAimFade = 0.1f;
    [Tooltip("상체 대기 자세로 돌아가는 시간 (초)")]
    [SerializeField] private float UpperReturnFade = 0.15f;
    [Tooltip("먹기 · 치료 동작으로 바뀌는 시간 (초)")]
    [SerializeField] private float UpperFocusFade = 0.25f;

    [Header("상체 보정")]
    [Tooltip("걷기의 허리 움직임 위에 Upper Body의 무기 자세·조준·공격·장비 전환·아이템 사용을 얹습니다. 빈 상태(Empty)나 전신 동작으로 전환하면 보정이 줄어듭니다.")]
    [SerializeField] private PlayerUpperBodyBlend UpperBodyBlend = new PlayerUpperBodyBlend();

    [Header("시선 (카메라 방향 보기)")]
    [Tooltip("카메라 방향으로 고개 · 몸을 돌리는 전체 비중 (0 = 끔)")]
    [SerializeField, Range(0f, 1f)] private float LookWeight = 1f;
    [Tooltip("위아래로 보는 최대 각도 (도) — 목 · 머리만")]
    [SerializeField] private float LookMaxPitch = 35f;
    [Tooltip("카메라가 이 각도(도)보다 뒤를 보면 시선을 풀어 정면으로")]
    [SerializeField] private float LookOffAngle = 120f;
    [Tooltip("시선이 켜지고 꺼지는 속도 (초당 비중)")]
    [SerializeField] private float LookBlendSpeed = 4f;
    #endregion

    #region 내부 상태
    private Animator     Anim;                // 자식 모델의 Unity Animator
    private float        SmoothedSpeedType;   // 보간 중인 SpeedType 값
    private float        SmoothedStanceType;  // 보간 중인 StanceType 값
    private float        SmoothedMoveX;       // 보간 중인 좌우 이동 입력
    private float        SmoothedMoveZ;       // 보간 중인 앞뒤 이동 입력
    private EStanceType  PrevStanceType;      // 이전 프레임 자세 — 웅크리기 · 일어서기 트리거 판정용
    public  bool         IsAim { get; private set; } // 현재 조준 중 여부
    private string       UpperWeaponName = "Fist"; // 상체 상태 이름의 무기 종류
    private bool         IsUpperPoseDirty = true;  // 상체 대기 · 조준 상태를 다시 찾아야 하는지
    private int          UpperIdleHash;            // 지금 무기의 상체 대기 상태
    private int          UpperAimHash;             // 지금 무기의 상체 조준 상태
    private int          PendingUpperHash;         // 재생을 요청했지만 아직 시작되지 않은 상태
    private int          PendingUpperFrame;        // 재생을 요청한 프레임
    private readonly int[] PendingArmHash  = new int[2]; // 팔 레이어에 요청했지만 아직 시작되지 않은 상태 (0 왼팔 · 1 오른팔)
    private readonly int[] PendingArmFrame = new int[2]; // 팔 레이어에 재생을 요청한 프레임 (0 왼팔 · 1 오른팔)
    private Transform[]  LookBodyBones;            // 시선 — 허리 뼈 (Spine · Chest · UpperChest, 없는 뼈는 빠짐)
    private Transform[]  LookHeadBones;            // 시선 — 목 · 머리 뼈
    private float        CurrentLookWeight;        // 지금 시선 비중 (부드럽게 켜고 끔)
    private float        LookYaw;                  // 부드럽게 따라가는 좌우 각도
    private float        LookPitch;                // 부드럽게 따라가는 위아래 각도
    #endregion

    #region 파라미터 해시
    // 애니메이터 파라미터 이름을 미리 숫자(해시)로 변환 — 매 프레임 문자열 비교를 피함
    private int HashSpeedType;
    private int HashStanceType;
    private int HashMoveX;
    private int HashMoveZ;
    private int HashIsAim;
    private int HashIsGrounded;
    private int HashDoJump;
    private int HashOnCrouch;
    private int HashOnStand;
    private int HashWeaponType;
    private int HashWeaponMeleeType;
    private int  HashOnGrabbed;
    private int  HashIsStruggling; // 힘겨루기 중 — 끄면 물림 반복 → 밀치기
    private int  HashOnDeath;
    private int  HashStateAssassinate;   // Full Body — 지금 재생하는 암살 상태 (Assassinate_{무기 종류}, 0 = 없음)
    private int  AssassinateFrame;       // 암살 재생을 요청한 프레임
    public const float AssassinateFade = 0.25f; // 암살 동작으로 바뀌는 시간 — 좀비와 같은 값 (ZombieAnimator) · 위치 맞춤 시간 (Character_Player)
    private int  HashStateEmpty;        // Upper Body — 빈 상태
    private int  HashStateTakeWeapon;    // Upper Body — 무기 꺼내기 상태
    private int  HashStateHolsterWeapon; // Upper Body — 무기 넣기 상태
    private int  HashStateDraw_L;        // Arm_L — 왼쪽 허리 무기 꺼내기
    private int  HashStateDraw_R;        // Arm_R — 오른쪽 허리 무기 꺼내기
    private int  HashStateHolster_L;     // Arm_L — 왼쪽 허리 무기 넣기 (역재생)
    private int  HashStateHolster_R;     // Arm_R — 오른쪽 허리 무기 넣기 (역재생)
    private int  HashStateWatchStart;    // Upper Body — 손목시계 올리기
    private int  HashStateWatchLoop;     // Upper Body — 손목시계 보기 (반복)
    private int  HashStateWatchEnd;      // Upper Body — 손목시계 내리기
    private int  HashStateThrowAimLoop;  // Upper Body — 던지기 조준 유지 (Throw_Aim 다음)
    private int  HashStateThrowRelease;  // Upper Body — 던지기
    private const float OneHandDrawFade = 0.15f; // 한손 무기 꺼내기 · 넣기 전환 시간
    private bool PrevIsFocusing; // 이전 집중 상태 — 집중 시작 · 종료 판정용
    private PlayerMovement Movement; // 시선 좌우 각도(머리 · 허리)를 가진 이동 컴포넌트
    #endregion

    private void Awake()
    {
        Anim           = GetComponentInChildren<Animator>(); // Animator는 자식 모델에 있음
        Movement       = GetComponent<PlayerMovement>();

        HashSpeedType  = Animator.StringToHash("SpeedType");
        HashStanceType = Animator.StringToHash("StanceType");
        HashMoveX      = Animator.StringToHash("MoveX");
        HashMoveZ      = Animator.StringToHash("MoveZ");
        HashIsAim      = Animator.StringToHash("IsAim");
        HashIsGrounded = Animator.StringToHash("IsGrounded");
        HashDoJump     = Animator.StringToHash("DoJump");
        HashOnCrouch   = Animator.StringToHash("OnCrouch");
        HashOnStand    = Animator.StringToHash("OnStand");
        HashWeaponType      = Animator.StringToHash("WeaponType");
        HashWeaponMeleeType = Animator.StringToHash("WeaponMeleeType");
        HashOnGrabbed       = Animator.StringToHash("OnGrabbed");
        HashIsStruggling    = Animator.StringToHash("IsStruggling");
        HashOnDeath         = Animator.StringToHash("OnDeath");

        HashStateEmpty         = Animator.StringToHash("Empty");
        HashStateTakeWeapon    = Animator.StringToHash("TakeWeapon");
        HashStateHolsterWeapon = Animator.StringToHash("HolsterWeapon");
        HashStateDraw_L        = Animator.StringToHash("Draw_OneHand_L");
        HashStateDraw_R        = Animator.StringToHash("Draw_OneHand_R");
        HashStateHolster_L     = Animator.StringToHash("Holster_OneHand_L");
        HashStateHolster_R     = Animator.StringToHash("Holster_OneHand_R");
        HashStateWatchStart    = Animator.StringToHash("CheckWatch_Start");
        HashStateWatchLoop     = Animator.StringToHash("CheckWatch_Loop");
        HashStateWatchEnd      = Animator.StringToHash("CheckWatch_End");
        HashStateThrowAimLoop  = Animator.StringToHash("Throw_AimLoop");
        HashStateThrowRelease  = Animator.StringToHash("Throw_Release");

        LookBodyBones = GetBones(HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest);
        LookHeadBones = GetBones(HumanBodyBones.Neck, HumanBodyBones.Head);
    }

    private void Update()
    {
        UpperBodyBlend.UpdateMotion(Anim, Time.deltaTime); // Animator 계산 전에 상체 클립 시간 맞춤
    }

    private void LateUpdate()
    {
        ApplyLook(Time.deltaTime); // 모든 애니메이션 · 상체 보정이 끝난 뒤 시선 적용
    }

    private void OnDisable()
    {
        UpperBodyBlend.Dispose();
    }

    // 모델이 바뀌면 새 Animator로 — 무기 값 옮기기 · 상체 보정 다시 연결 · 시선 뼈 다시 찾기 (PlayerModel/ChangeModel)
    public void RebindModel(Animator newAnim)
    {
        float weaponType      = Anim.GetFloat(HashWeaponType);
        float weaponMeleeType = Anim.GetFloat(HashWeaponMeleeType);

        UpperBodyBlend.Dispose(); // 옛 Animator에 묶인 그래프 — 다음 Update에서 새 Animator로 다시 묶음
        Anim = newAnim;
        Anim.SetFloat(HashWeaponType,      weaponType);
        Anim.SetFloat(HashWeaponMeleeType, weaponMeleeType);

        LookBodyBones    = GetBones(HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest);
        LookHeadBones    = GetBones(HumanBodyBones.Neck, HumanBodyBones.Head);
        IsUpperPoseDirty = true; // 상체 대기 · 조준 상태 다시 적용
    }

    // PlayerMovement의 AfterCharacterUpdate에서 호출 — 애니메이터 파라미터 갱신
    public void UpdateAnimator(EStanceType stanceType, ESpeedType speedType, bool isGrounded, bool isAim, bool doJump, Vector2 moveInput, bool isGrabbed)
    {
        // 이동 방향 보간
        float moveStep = Time.deltaTime / MoveDampTime;
        SmoothedMoveX = Mathf.MoveTowards(SmoothedMoveX, moveInput.x, moveStep);
        SmoothedMoveZ = Mathf.MoveTowards(SmoothedMoveZ, moveInput.y, moveStep);
        Anim.SetFloat(HashMoveX, SmoothedMoveX);
        Anim.SetFloat(HashMoveZ, SmoothedMoveZ);

        // 속도 타입 보간
        SmoothedSpeedType = Mathf.MoveTowards(SmoothedSpeedType, (float)speedType, Time.deltaTime / SpeedTypeDampTime);
        Anim.SetFloat(HashSpeedType, SmoothedSpeedType);

        // 웅크리기/일어서기 트리거 — 상태 전환 첫 프레임에만 발동
        // 잡혀 있는 동안에는 트리거 없이 자세 기록만 갱신 (잡힘 애니메이션이 끊기지 않도록)
        if (!isGrabbed)
        {
            if (PrevStanceType != EStanceType.Crouch && stanceType == EStanceType.Crouch)
                Anim.SetTrigger(HashOnCrouch);
            else if (PrevStanceType == EStanceType.Crouch && stanceType != EStanceType.Crouch)
                Anim.SetTrigger(HashOnStand);
        }
        PrevStanceType = stanceType;

        // 상태 플래그
        IsAim = isAim;
        Anim.SetBool(HashIsAim,      isAim);
        SmoothedStanceType = Mathf.MoveTowards(SmoothedStanceType, (float)stanceType, Time.deltaTime / StanceTypeDampTime);
        Anim.SetFloat(HashStanceType, SmoothedStanceType);
        Anim.SetBool(HashIsGrounded, isGrounded);

        // 점프 트리거 — doJump는 PlayerMovement에서 이미 상승 엣지 처리됨
        if (doJump) Anim.SetTrigger(HashDoJump);

        RefreshUpperPose();
        RefreshArmsMotion();
    }


    // upperName — 상체 상태 이름을 직접 정할 때 (던지는 아이템 "Throw"), 비우면 무기 종류로
    public void SetWeaponType(int weaponType, int weaponMeleeType, string upperName = null)
    {
        Anim.SetFloat(HashWeaponType,      weaponType);
        Anim.SetFloat(HashWeaponMeleeType, weaponMeleeType);

        UpperWeaponName  = !string.IsNullOrEmpty(upperName) ? upperName : weaponType <= 1 ? ((EWeaponMeleeType)weaponMeleeType).ToString() : "Ranged";
        IsUpperPoseDirty = true;
    }


    // Character_Player의 집중 상태에 맞춰 상체 재생 — 시작하면 종류별 상태, 끝나면 대기 자세
    public void UpdateFocus()
    {
        Character_Player player = Character_Player.Inst;
        bool isFocusing = player.IsFocusing;
        if (isFocusing == PrevIsFocusing) return;

        PrevIsFocusing = isFocusing;
        if (!isFocusing) { PlayUpperPose(); return; }

        CancelArmsMotion(); // 팔 동작이 먹기 · 치료를 덮지 않도록

        // 분류별 세부 종류 — Medical_{종류} · Food_{종류}
        string stateName = player.FocusType == EFocusType.Food
            ? $"Food_{(EEatType)player.FocusSubType}"
            : $"Medical_{(EMedicalType)player.FocusSubType}";

        string startName = $"{stateName}_Start"; // 시작 동작이 있으면 먼저 재생
        bool hasStart = Anim.HasState((int)EAnimatorLayer.Upper, Animator.StringToHash(startName));
        PlayUpper(hasStart ? startName : stateName, UpperFocusFade);
    }

    public void PlayTakeWeapon()    => CrossFadeUpper(HashStateTakeWeapon, 0.25f);

    // 무기 넣기 재생 — 이전 상태 길이와 상관없이 0.25초 전환
    public void PlayHolsterWeapon()
    {
        PendingUpperHash  = HashStateHolsterWeapon;
        PendingUpperFrame = Time.frameCount;
        Anim.CrossFadeInFixedTime(HashStateHolsterWeapon, 0.25f, (int)EAnimatorLayer.Upper);
    }

    // 허리 무기 꺼내기 재생
    public void PlayDrawOneHand(bool isLeft)
    {
        int hash = isLeft ? HashStateDraw_L : HashStateDraw_R;
        if (!IsOneHandMotionPlaying(hash, isLeft)) CrossFadeArm(isLeft, hash, OneHandDrawFade, 0f);
    }

    // 허리 무기 넣기 재생 — Speed -1 상태라 시작 값 0이 클립의 끝
    public void PlayHolsterOneHand(bool isLeft)
    {
        int hash = isLeft ? HashStateHolster_L : HashStateHolster_R;
        if (!IsOneHandMotionPlaying(hash, isLeft)) CrossFadeArm(isLeft, hash, OneHandDrawFade, 0f);
    }

    // 무기 넣기 재생 중인지 — 끝나고 빠져나가는 전환은 제외
    public bool IsHolsterPlaying()
    {
        int upper = (int)EAnimatorLayer.Upper;
        int upperState = Anim.IsInTransition(upper) ? Anim.GetNextAnimatorStateInfo(upper).shortNameHash : Anim.GetCurrentAnimatorStateInfo(upper).shortNameHash;
        if (upperState == HashStateHolsterWeapon) return true;

        return IsArmHolsterPlaying(true) || IsArmHolsterPlaying(false);
    }

    // 그 팔이 무기를 넣는 중인지
    private bool IsArmHolsterPlaying(bool isLeft)
    {
        int index = isLeft ? 0 : 1;
        if (IsOneHandHolster(PendingArmHash[index]) && Time.frameCount - PendingArmFrame[index] <= 1) return true;

        int layer = GetArmLayer(isLeft);
        if (Anim.IsInTransition(layer)) return IsOneHandHolster(Anim.GetNextAnimatorStateInfo(layer).shortNameHash);

        AnimatorStateInfo info = Anim.GetCurrentAnimatorStateInfo(layer);
        return IsOneHandHolster(info.shortNameHash) && !IsOneHandMotionEnded(info);
    }

    // 왼팔 · 오른팔 레이어 번호
    private int GetArmLayer(bool isLeft) => (int)(isLeft ? EAnimatorLayer.Arm_L : EAnimatorLayer.Arm_R);

    // 허리 무기 넣기 상태인지
    private bool IsOneHandHolster(int hash) => hash == HashStateHolster_L || hash == HashStateHolster_R;

    // 허리 무기 꺼내기 · 넣기 상태인지
    private bool IsOneHandMotion(int hash)
    {
        return hash == HashStateDraw_L || hash == HashStateDraw_R || hash == HashStateHolster_L || hash == HashStateHolster_R;
    }

    // 허리 무기 동작이 끝났는지 — 역재생도 normalizedTime은 0 → 1로 증가
    private bool IsOneHandMotionEnded(AnimatorStateInfo info) => info.normalizedTime >= 1f;

    // 그 허리 무기 동작이 이미 재생 중인지
    private bool IsOneHandMotionPlaying(int hash, bool isLeft)
    {
        int index = isLeft ? 0 : 1;
        if (PendingArmHash[index] == hash && Time.frameCount - PendingArmFrame[index] <= 1) return true;

        int layer = GetArmLayer(isLeft);
        if (Anim.IsInTransition(layer) && Anim.GetNextAnimatorStateInfo(layer).shortNameHash == hash) return true;

        AnimatorStateInfo info = Anim.GetCurrentAnimatorStateInfo(layer);
        return info.shortNameHash == hash && !IsOneHandMotionEnded(info);
    }

    // 양팔 동작 갱신
    private void RefreshArmsMotion()
    {
        Character_Player player = Character_Player.Inst;
        if (player == null) return;

        RefreshArmMotion(player, true);
        RefreshArmMotion(player, false);
    }

    // 팔 동작이 끝나면 무기 위치를 맞추고 그 팔 레이어를 Empty로
    private void RefreshArmMotion(Character_Player player, bool isLeft)
    {
        int index = isLeft ? 0 : 1;
        int layer = GetArmLayer(isLeft);
        AnimatorStateInfo info = Anim.GetCurrentAnimatorStateInfo(layer);
        bool inTransition = Anim.IsInTransition(layer);

        if (PendingArmHash[index] != 0)
        {
            int next = inTransition ? Anim.GetNextAnimatorStateInfo(layer).shortNameHash : 0;
            bool isStarted = info.shortNameHash == PendingArmHash[index] || next == PendingArmHash[index];
            if (!isStarted && Time.frameCount - PendingArmFrame[index] <= 1) return; // 요청한 재생을 덮어쓰지 않음
            PendingArmHash[index] = 0;
        }

        if (inTransition || !IsOneHandMotion(info.shortNameHash) || !IsOneHandMotionEnded(info)) return;

        // 이벤트가 건너뛰어져도 무기 위치를 맞추고, 남은 무기가 있으면 이어서 재생
        player.OnHandWeaponSwap(isLeft ? "L" : "R");
        if (PendingArmHash[index] == 0) CrossFadeArm(isLeft, HashStateEmpty, OneHandDrawFade);
    }

    // 진행 중인 양팔 동작 취소 — 무기는 목표 위치로 바로 옮기고 팔 레이어를 Empty로
    private void CancelArmsMotion()
    {
        bool isLeftActive  = IsArmMotionActive(true);
        bool isRightActive = IsArmMotionActive(false);
        if (!isLeftActive && !isRightActive) return;

        Character_Player.Inst.TakeWeapon("true");
        if (isLeftActive)  CrossFadeArm(true, HashStateEmpty, OneHandDrawFade);
        if (isRightActive) CrossFadeArm(false, HashStateEmpty, OneHandDrawFade);
    }

    // 그 팔이 꺼내기 · 넣기 중인지
    private bool IsArmMotionActive(bool isLeft)
    {
        int layer = GetArmLayer(isLeft);
        int state = Anim.IsInTransition(layer) ? Anim.GetNextAnimatorStateInfo(layer).shortNameHash : Anim.GetCurrentAnimatorStateInfo(layer).shortNameHash;
        return IsOneHandMotion(PendingArmHash[isLeft ? 0 : 1]) || IsOneHandMotion(state);
    }

    // 팔 레이어 전환 요청 기록 후 재생
    private void CrossFadeArm(bool isLeft, int stateHash, float fade, float normalizedOffset = float.NegativeInfinity)
    {
        int index = isLeft ? 0 : 1;
        PendingArmHash[index]  = stateHash;
        PendingArmFrame[index] = Time.frameCount;
        Anim.CrossFade(stateHash, fade, GetArmLayer(isLeft), normalizedOffset);
    }

    // 눕기 → 누워 있기 — Full Body의 Sleep_{자세}_Lie, 누워 있기는 Exit Time으로 연결 (PlayerSleep/C_Sleep)
    public void PlaySleep(ESleepPose pose)
    {
        CancelArmsMotion();
        Anim.CrossFadeInFixedTime($"Sleep_{pose}_Lie", 0.25f, (int)EAnimatorLayer.Full);
    }

    // 일어나기 — Sleep_{자세}_GetUp, 끝나면 Empty로
    // normalizedOffset : 시작 지점 (0~1) — 눕다 취소하면 그 자세부터 거꾸로 이어서
    public void PlayGetUp(ESleepPose pose, float normalizedOffset = 0f)
    {
        float duration = GetFullStateDuration(); // 전환 시간은 지금 동작 길이 기준 비율 — 0.2초로 맞춤
        Anim.CrossFade($"Sleep_{pose}_GetUp", duration > 0f ? 0.2f / duration : 0f, (int)EAnimatorLayer.Full, normalizedOffset);
    }

    // Full Body 지금 동작 길이 (초) — 클립 길이 ÷ |속도| (전환 중이면 다음 상태 기준)
    public float GetFullStateDuration()
    {
        int  layer        = (int)EAnimatorLayer.Full;
        bool inTransition = Anim.IsInTransition(layer);
        AnimatorClipInfo[] clips = inTransition ? Anim.GetNextAnimatorClipInfo(layer) : Anim.GetCurrentAnimatorClipInfo(layer);
        AnimatorStateInfo  info  = inTransition ? Anim.GetNextAnimatorStateInfo(layer) : Anim.GetCurrentAnimatorStateInfo(layer);
        float speed = Mathf.Abs(info.speed * info.speedMultiplier);
        if (clips.Length == 0 || speed <= 0f) return 0f;
        return clips[0].clip.length / speed;
    }

    // Full Body가 지금 그 상태인지 (전환 중이면 다음 상태 기준)
    public bool IsFullState(string stateName)
    {
        int layer = (int)EAnimatorLayer.Full;
        int state = Anim.IsInTransition(layer) ? Anim.GetNextAnimatorStateInfo(layer).shortNameHash : Anim.GetCurrentAnimatorStateInfo(layer).shortNameHash;
        return state == Animator.StringToHash(stateName);
    }

    // 손목시계 올리기 → 보기 반복 — 보기는 애니메이터에서 Exit Time으로 연결
    public void PlayWatch() => PlayUpper("CheckWatch_Start", UpperFocusFade);

    // 던지기 — Throw_Release, 손에서 놓는 순간은 이벤트 OnThrowRelease (PlayerThrow/TryThrow)
    public void PlayThrowRelease() => PlayUpper("Throw_Release", 0.1f);

    // 팔을 다 올려 던질 준비가 됐는지 — Throw_AimLoop 재생 중
    public bool IsThrowReady => !Anim.IsInTransition((int)EAnimatorLayer.Upper)
                             && Anim.GetCurrentAnimatorStateInfo((int)EAnimatorLayer.Upper).shortNameHash == HashStateThrowAimLoop;

    // 손목시계 내리기 — 끝나면 RefreshUpperPose가 무기 대기 자세로, 다른 동작(공격 등)이 이미 상체를 쓰면 건너뜀
    public void PlayWatchEnd()
    {
        int layer = (int)EAnimatorLayer.Upper;
        int state = Anim.IsInTransition(layer) ? Anim.GetNextAnimatorStateInfo(layer).shortNameHash : Anim.GetCurrentAnimatorStateInfo(layer).shortNameHash;
        if (PendingUpperHash != 0) state = PendingUpperHash; // 이번 프레임에 요청한 동작이 우선
        if (state != HashStateWatchStart && state != HashStateWatchLoop) return;

        PlayUpper("CheckWatch_End", UpperFocusFade);
    }

    // 잡힘 → 물림 → 밀치기 재생 — 이후 단계는 애니메이터에서 Exit Time으로 연결 (물림은 IsStruggling이 꺼질 때까지 반복)
    public void PlayGrabbed()
    {
        CancelArmsMotion();
        Anim.SetTrigger(HashOnGrabbed);
    }
    public void SetStruggling(bool isOn) => Anim.SetBool(HashIsStruggling, isOn);

    // 사망 애니메이션 재생 — Full Body 레이어의 Player_Death (Any State → OnDeath 트리거)
    public void PlayDeath()
    {
        CancelArmsMotion();
        Anim.SetTrigger(HashOnDeath);
    }

    // 암살 재생 — Full Body 레이어의 Assassinate_{이름} (Character_Player.AssassinateName), 상태가 없으면 false
    public bool PlayAssassinate(string assassinateName)
    {
        int hash = Animator.StringToHash($"Assassinate_{assassinateName}");
        if (!Anim.HasState((int)EAnimatorLayer.Full, hash))
        {
            Debug.Log($"[Assassinate_{assassinateName}] 애니메이션이 없음");
            return false;
        }

        CancelArmsMotion();
        HashStateAssassinate = hash;
        AssassinateFrame     = Time.frameCount;
        Anim.CrossFadeInFixedTime(hash, AssassinateFade, (int)EAnimatorLayer.Full);
        return true;
    }

    // 그 이름의 암살 동작이 있는지 — 없으면 암살 불가 (Interactable_Zombie)
    public bool HasAssassinate(string assassinateName)
    {
        return Anim.HasState((int)EAnimatorLayer.Full, Animator.StringToHash($"Assassinate_{assassinateName}"));
    }

    // 암살 재생 중인지 — 요청 직후 포함, 끝나고 빠져나가는 전환은 제외
    public bool IsAssassinatePlaying()
    {
        if (HashStateAssassinate == 0) return false;
        if (Time.frameCount - AssassinateFrame <= 1) return true; // 요청한 전환이 아직 시작 전

        int layer = (int)EAnimatorLayer.Full;
        int state = Anim.IsInTransition(layer) ? Anim.GetNextAnimatorStateInfo(layer).shortNameHash : Anim.GetCurrentAnimatorStateInfo(layer).shortNameHash;
        if (state == HashStateAssassinate) return true;

        HashStateAssassinate = 0; // 끝났거나 다른 동작(잡힘 · 사망)으로 바뀜
        return false;
    }

    // 암살 진행도 (0~1) — 카메라 궤적 보간용 (CameraEffect)
    public float GetAssassinateNormalizedTime()
    {
        if (HashStateAssassinate == 0) return 1f;
        if (Time.frameCount - AssassinateFrame <= 1) return 0f; // 전환 시작 전

        int layer = (int)EAnimatorLayer.Full;
        AnimatorStateInfo info = Anim.IsInTransition(layer) ? Anim.GetNextAnimatorStateInfo(layer) : Anim.GetCurrentAnimatorStateInfo(layer);
        if (info.shortNameHash != HashStateAssassinate) return 1f;

        return Mathf.Clamp01(info.normalizedTime);
    }

    // 상체를 지금 무기 · 조준에 맞는 대기 자세로
    public void PlayUpperPose()
    {
        ResolveUpperPose();
        CrossFadeUpper(IsAim ? UpperAimHash : UpperIdleHash, IsAim ? UpperAimFade : UpperReturnFade);
    }

    // 동작 중이 아니면 상체를 대기 · 조준 자세로 유지
    private void RefreshUpperPose()
    {
        Character_Player player = Character_Player.Inst;
        if (player == null || player.IsAttack || player.IsFocusing) return;

        int layer = (int)EAnimatorLayer.Upper;
        int current = Anim.GetCurrentAnimatorStateInfo(layer).shortNameHash;
        bool inTransition = Anim.IsInTransition(layer);
        int next = inTransition ? Anim.GetNextAnimatorStateInfo(layer).shortNameHash : 0;

        if (PendingUpperHash != 0)
        {
            bool isStarted = current == PendingUpperHash || next == PendingUpperHash;
            if (!isStarted && Time.frameCount - PendingUpperFrame <= 1) return; // 요청한 재생을 덮어쓰지 않음
            PendingUpperHash = 0;
        }

        if (inTransition || current == HashStateTakeWeapon || current == HashStateHolsterWeapon) return;
        if (Mgr_PlayerController.Inst != null && Mgr_PlayerController.Inst.IsWatching) return; // 시계 보는 중
        if (current == HashStateWatchEnd && Anim.GetCurrentAnimatorStateInfo(layer).normalizedTime < 1f) return; // 시계 내리는 중

        ResolveUpperPose();
        if (current == HashStateThrowRelease) // 던지는 중 — 놓기 전엔 유지, 놓은 뒤엔 다시 조준할 때만 끊음
        {
            if (player.Throw.IsThrowing) return;
            if (!IsAim && Anim.GetCurrentAnimatorStateInfo(layer).normalizedTime < 1f) return;
        }

        int target = IsAim ? UpperAimHash : UpperIdleHash;
        if (current == HashStateThrowAimLoop && target == UpperAimHash) return; // Throw_Aim 다음 조준 유지 — 조준 상태로 봄
        if (current != target) CrossFadeUpper(target, IsAim ? UpperAimFade : UpperReturnFade);
    }

    // 규칙 이름으로 상태 찾기 — {무기}_Aim → {무기}_Idle → Empty
    private void ResolveUpperPose()
    {
        if (!IsUpperPoseDirty || !Anim.isInitialized) return;

        int layer = (int)EAnimatorLayer.Upper;
        int idle  = Animator.StringToHash($"{UpperWeaponName}_Idle");
        int aim   = Animator.StringToHash($"{UpperWeaponName}_Aim");

        UpperIdleHash    = Anim.HasState(layer, idle) ? idle : HashStateEmpty;
        UpperAimHash     = Anim.HasState(layer, aim) ? aim : UpperIdleHash;
        IsUpperPoseDirty = false;
    }

    // 이름으로 상체 상태 재생 — 없으면 false
    private bool PlayUpper(string stateName, float fade)
    {
        int hash = Animator.StringToHash(stateName);
        if (!Anim.HasState((int)EAnimatorLayer.Upper, hash))
        {
            Debug.Log($"[{stateName}] 애니메이션이 없음");
            return false;
        }

        CrossFadeUpper(hash, fade);
        return true;
    }

    // 상체 전환 요청 기록 후 재생
    private void CrossFadeUpper(int stateHash, float fade, float normalizedOffset = float.NegativeInfinity)
    {
        PendingUpperHash  = stateHash;
        PendingUpperFrame = Time.frameCount;
        Anim.CrossFade(stateHash, fade, (int)EAnimatorLayer.Upper, normalizedOffset);
    }

    // 무기·콤보에 맞는 공격 애니메이션 재생 — 해당 애니메이션이 없으면 false 반환
    // 무기 · 공격 이름으로 재생 — {무기}_Attack_{이름} (예: Knife_Attack_R)
    public bool PlayAttack(Item_Weapon weapon, string attackName)
    {
        string stateName = "";

        switch (weapon.WeaponType)
        {
            case EWeaponType.Melee:
                if (weapon is Item_Weapon_Melee melee)
                    stateName = $"{melee.WeaponMeleeType}";
                break;

            case EWeaponType.Ranged:
                break;
        }

        bool isPlayed = PlayUpper($"{stateName}_Attack_{attackName}", 0.1f);
        if (isPlayed) CancelArmsMotion(); // 꺼내기 뒷부분이 공격 팔 동작을 덮지 않도록
        return isPlayed;
    }


    #region 시선

    // 카메라 방향으로 허리 · 목 · 머리 돌리기 — 좌우는 허리와 목 · 머리가 나눠서, 위아래는 목 · 머리만
    private void ApplyLook(float deltaTime)
    {
        Camera cam = Camera.main;
        if (cam == null || Movement == null || LookHeadBones.Length == 0) return;
        float maxHeadYaw = Movement.GetLookMaxHeadYaw();
        float maxBodyYaw = Movement.GetLookMaxBodyYaw();

        // 몸 기준 카메라 방향 — 좌우 · 위아래 각도
        Vector3 dir   = Quaternion.Inverse(transform.rotation) * cam.transform.forward;
        float   yaw   = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float   pitch = Mathf.Asin(Mathf.Clamp(-dir.y, -1f, 1f)) * Mathf.Rad2Deg; // 아래가 +

        // 켜는 조건 — 조작 중 · 공격 아님 · 뒤를 너무 돌아보지 않음
        bool canLook = CanLook() && Mathf.Abs(yaw) < LookOffAngle;
        CurrentLookWeight = Mathf.MoveTowards(CurrentLookWeight, canLook ? LookWeight : 0f, LookBlendSpeed * deltaTime);
        if (CurrentLookWeight <= 0f) return;

        float smooth = 1f - Mathf.Exp(-10f * deltaTime); // 각도는 부드럽게 따라감
        LookYaw   = Mathf.Lerp(LookYaw, Mathf.Clamp(yaw, -(maxHeadYaw + maxBodyYaw), maxHeadYaw + maxBodyYaw), smooth);
        LookPitch = Mathf.Lerp(LookPitch, Mathf.Clamp(pitch, -LookMaxPitch, LookMaxPitch), smooth);

        // 부모 뼈부터 차례로 — 자식은 부모가 돈 만큼 이어받으므로 몫만 더함
        float yawWeight = LookYaw * CurrentLookWeight;
        float headTotal = Mathf.Clamp(yawWeight, -maxHeadYaw, maxHeadYaw); // 머리 · 목이 먼저, 넘은 만큼 허리
        float bodyYaw   = (yawWeight - headTotal) / Mathf.Max(1, LookBodyBones.Length);
        float headYaw   = headTotal / LookHeadBones.Length;
        float headPitch = LookPitch * CurrentLookWeight / LookHeadBones.Length;

        foreach (Transform bone in LookBodyBones) bone.rotation = Quaternion.AngleAxis(bodyYaw, Vector3.up) * bone.rotation;
        Vector3 right = Quaternion.AngleAxis(yawWeight, Vector3.up) * transform.right; // 돌아본 방향의 오른쪽 — 위아래 회전 축
        foreach (Transform bone in LookHeadBones)
        {
            bone.rotation = Quaternion.AngleAxis(headYaw, Vector3.up) * bone.rotation;
            bone.rotation = Quaternion.AngleAxis(headPitch, right) * bone.rotation;
        }
    }

    // 시선을 켤 수 있는지 — 조작 · 설치 · UI 중, 공격 · 암살 · 잡힘 · 사망이 아닐 때
    private bool CanLook()
    {
        if (Mgr_PlayerController.Inst == null || Character_Player.Inst == null) return false;

        EPlayState state = Mgr_PlayerController.Inst.PlayState;
        if (state != EPlayState.Play && state != EPlayState.Build && state != EPlayState.UI) return false;
        return !Character_Player.Inst.IsAttack && !IsAssassinatePlaying()
            && !Mgr_PlayerController.Inst.IsWatching; // 시계 보는 중 — 고개는 클립대로
    }

    // 휴머노이드 뼈 목록 — 없는 뼈는 빼고
    private Transform[] GetBones(params HumanBodyBones[] bones)
    {
        System.Collections.Generic.List<Transform> list = new System.Collections.Generic.List<Transform>();
        foreach (HumanBodyBones bone in bones)
        {
            Transform t = Anim != null ? Anim.GetBoneTransform(bone) : null;
            if (t != null) list.Add(t);
        }
        return list.ToArray();
    }

    #endregion
}
