using System.Collections;
using System.Collections.Generic;
using KINEMATION.MotionWarping.Runtime.Core;
using UnityEngine;

// 암살 동작별 위치 맞춤 — 동작 이름(AssassinateName)과 Motion Warping 설정
[System.Serializable]
public struct FAssassinateWarp
{
    [Tooltip("암살 동작 이름 — Assassinate_ 뒤 부분 (예: Knife_R, TwoHand_Blunt)")]
    public string Name;
    [Tooltip("이 동작의 Motion Warping 설정 — 클립 앞부분에서 좀비 등 뒤로 맞춤")]
    public MotionWarpingAsset Asset;
}

public enum EFocusType
{
    Medical, // 치료 중
    Food,    // 먹는 중
    Tear,    // 옷 찢는 중 (동작은 치료 재사용 — PlayerAnimator/UpdateFocus)
}

// 과적 상태
public enum EOverweightState
{
    Normal,           // 보통 (과적 아님)
    Overweight,       // 과적
    SevereOverweight, // 초과적
}

// 조절할 수 있는 플레이어 스탯
public enum EPlayerStatType
{
    HP,     // 체력
    Hunger, // 배고픔
    Thirst, // 목마름
}

public class Character_Player : MonoBehaviour, IDamageable, IInventory
{
    #region 스텟 변수 ---------------------------------------

    #region 체력
    [Header("체력")]
    [Tooltip("체력 (Max = 최대 체력, Current = 현재 체력)")]
    public FStat HP = new FStat { Max = 100f };
    #endregion


    #region 공격력
    [field: Header("공격력")]
    [field: Tooltip("공격력 배율 — 무기 공격력에 곱함 (2면 2배)")]
    [field: SerializeField] public float AttackPower { get; private set; } = 1f;
    #endregion


    #region 잡힘 힘
    [field: Header("잡힘 힘")]
    [field: Tooltip("힘겨루기 힘 — 좌클릭 한 번에 오르는 게이지에 곱함 (PlayerStruggle)")]
    [field: SerializeField] public float GrabStrength { get; private set; } = 1f;
    #endregion


    #region 받는 데미지
    [field: Header("받는 데미지")]
    [field: Tooltip("받는 데미지 배율 — 맞은 데미지에 곱함 (0.85면 15% 덜 받음, 굶주림 · 탈수는 제외)")]
    [field: SerializeField] public float DamageTakenMultiplier { get; private set; } = 1f;
    [Tooltip("옷 방어 상한 (%) — 입은 옷의 Defense 합이 이보다 커도 이만큼만 줄임")]
    public float MaxArmorDefense = 75f;
    [Tooltip("맞을 때마다 입은 옷마다 닳는 내구도 = 원래 데미지 × 이 값")]
    public float ArmorWearRate = 0.5f;
    #endregion


    #region 스태미나
    [Header("스태미나")]
    [Tooltip("스태미나 (Max = 최대 스태미나, Current = 현재 스태미나)")]
    public FStat Stamina = new FStat { Max = 100f };
    [Tooltip("뛸 때 초당 스태미나 소모량")]
    public float StaminaRunCost = 15f;
    [Tooltip("점프 1회당 스태미나 소모량 — 남은 스태미나가 이보다 적으면 점프 불가")]
    public float StaminaJumpCost = 10f;
    [Tooltip("공격 1회당 스태미나 소모량 — 남은 스태미나가 이보다 적으면 공격 불가")]
    public float StaminaAttackCost = 10f;
    [Tooltip("초당 스태미나 회복량")]
    public float StaminaRegen = 20f;

    [Tooltip("스태미나 회복 대기 타이머 (Max = 소모를 멈춘 뒤 회복이 시작되기까지 시간)")]
    public FTimer StaminaRegen_Timer = new FTimer { Max = 1f };
    [Tooltip("탈진 후 다시 뛸 수 있는 스태미나 비율 (0~1)")]
    public float StaminaExhaustRecover = 0.3f;
    [field: Tooltip("탈진 여부 — 스태미나가 0이 되면 StaminaExhaustRecover 비율까지 회복될 때까지 뛸 수 없음")]
    [field: SerializeField] public bool IsExhausted { get; private set; }
    public bool IsInfiniteStamina { get; private set; } // 스태미나 무한 (테스트용)
    public void SetInfiniteStamina(bool isOn) { IsInfiniteStamina = isOn; }
    #endregion


    #region 배고픔
    [Header("배고픔")]
    [Tooltip("배고픔 (Max = 최대 포만감, Current = 현재 포만감) — 0에 가까울수록 배고픔")]
    public FStat Hunger = new FStat { Max = 100f };
    [Tooltip("초당 배고픔 감소량")]
    public float HungerDecay = 0.05f;
    [Tooltip("배고픔이 0인 채로 이 게임 시간이 지나면 체력 감소 시작")]
    public float HungerGraceHours = 72f;
    [Tooltip("굶주림 — 대기 후 게임 1시간당 체력 감소량, 체력이 0이 되면 사망")]
    public float HungerDamagePerHour = 1f;
    public float HungerEmptyHours { get; private set; } // 배고픔이 0인 채로 지난 게임 시간 (저장)
    #endregion


    #region 목마름
    [Header("목마름")]
    [Tooltip("목마름 (Max = 최대 수분, Current = 현재 수분) — 0에 가까울수록 목마름")]
    public FStat Thirst = new FStat { Max = 100f };
    [Tooltip("초당 목마름 감소량")]
    public float ThirstDecay = 0.08f;
    [Tooltip("목마름이 0인 채로 이 게임 시간이 지나면 체력 감소 시작")]
    public float ThirstGraceHours = 12f;
    [Tooltip("탈수 — 대기 후 게임 1시간당 체력 감소량, 체력이 0이 되면 사망")]
    public float ThirstDamagePerHour = 3f;
    public float ThirstEmptyHours { get; private set; } // 목마름이 0인 채로 지난 게임 시간 (저장)
    #endregion


    #region 디버프
    [Header("디버프")]
    [Tooltip("디버프 하나당 스태미나 회복량 배율 (배고픔 · 목마름 · 과적) — 겹치면 곱함")]
    public float DebuffStaminaRegen = 0.5f;
    [Tooltip("디버프 하나당 이동 속도 배율 (배고픔 · 초과적) — 겹치면 곱함")]
    public float DebuffMoveSpeed = 0.7f;
    #endregion


    #region 무게
    [Header("무게")]
    [Tooltip("과적 기준 무게 (kg) — 소지 무게가 이 값을 넘으면 과적")]
    public float OverweightLimit = 30f;
    [field: Tooltip("현재 과적 상태 (보통 / 과적 / 초과적)")]
    [field: SerializeField] public EOverweightState OverweightState { get; private set; }
    [Tooltip("현재 소지 무게 (kg)")]
    [SerializeField] private float CarryWeightValue; // CarryWeight의 실제 값 — 인스펙터 표시용

    // 현재 소지 무게 (kg) — InventoryComponent.OnItemChanged에서 설정, 설정 시 과적 상태 갱신
    public float CarryWeight
    {
        get => CarryWeightValue;
        set
        {
            CarryWeightValue = value;

            if      (value >= OverweightLimit * 1.5f) OverweightState = EOverweightState.SevereOverweight; // 기준의 1.5배 이상 — 초과적
            else if (value >  OverweightLimit)        OverweightState = EOverweightState.Overweight;       // 기준 초과 — 과적
            else                                      OverweightState = EOverweightState.Normal;           // 기준 이하 — 보통
        }
    }
    #endregion


    #region 아이템 사용 집중
    [Tooltip("아이템 사용 집중 중 여부")]
    public bool IsFocusing; // 아이템 사용 집중 중
    private bool CancelRestoreWeapons; // 좌클릭 취소 — 넣었던 무기를 다시 듦
    public EFocusType FocusType { get; private set; } // 아이템 사용 집중 중 — 집중 중인 행동 종류 (치료 등)
    public int FocusSubType { get; private set; } // 집중 세부 종류 (음식: EEatType, 치료: 0)
    [Tooltip("옷 찢기 시간 (초) — 맨손")]
    public float TearTime = 8f;
    [Tooltip("옷 찢기 시간 (초) — 소지품에 가위가 있을 때")]
    public float TearTimeScissors = 3f;
    #endregion


    #region 캐릭터 스탯 기준값
    private float BaseMaxHP;           // 최대 체력 — 씬 값 (시트가 없거나 빈칸일 때 사용)
    private float BaseAttackPower;     // 공격력 배율 — 씬 값
    private float BaseDamageTaken;     // 받는 데미지 배율 — 씬 값
    private float BaseGrabStrength;    // 잡힘 힘 — 씬 값
    private float BaseMaxStamina;      // 최대 스태미나 — 씬 값
    private float BaseStaminaRunCost;  // 달리기 스태미나 소모 — 씬 값
    private float BaseOverweightLimit; // 과적 기준 무게 — 씬 값
    private float BaseHungerDecay;     // 배고픔 감소량 — 씬 값
    private float BaseThirstDecay;     // 목마름 감소량 — 씬 값
    private PlayerStatDataList StatData; // PlayerStatData.json — 처음 적용할 때 불러옴
    #endregion

    #endregion


    #region 카메라 ---------------------------------------
    [Header("카메라")]
    [Tooltip("웅크렸을 때 카메라 높이")]
    public  float CameraCrouchHeight = 0.9f;
    [Tooltip("서기 ↔ 웅크리기 카메라 높이 전환 속도")]
    public  float CameraHeightSpeed  = 10f;
    private float CameraStandHeight;                    // 서 있을 때 카메라 높이 — 시작 시 CameraTarget 높이로 저장
    public Transform CameraTarget { get; private set; } // 카메라가 따라가는 지점 (자식 오브젝트 CameraTarget)
    #endregion


    #region 잡힘 변수 ---------------------------------------
    private List<Character_Zombie> GrabbingZombies = new List<Character_Zombie>(); // 잡고 있는 좀비 (처음 잡은 좀비 + 합류한 좀비) — 밀칠 때 모두 밀려남
    private List<Character_Zombie> GrabPassZombies = new List<Character_Zombie>(); // 잡힘 동안 몸이 통과하는 좀비 — 밀치기 동작이 끝날 때(OnGrabEnd)까지 유지
    #endregion


    #region 컴포넌트 ---------------------------------------

    public PlayerMovement     Movement      { get; private set; } // 이동 · 자세 · 회전 · 루트 모션
    public PlayerAnimator     Animator      { get; private set; } // 애니메이터 파라미터 · 트리거
    public InventoryComponent_Player InventoryComp { get; private set; } // 인벤토리 · 무기 장착
    public MeshComponent      MeshComp      { get; private set; } // 뼈 · 무기 소켓 · IK 참조
    public PlayerThrow        Throw         { get; private set; } // 던지는 아이템 조준 · 던지기
    public PlayerStruggle     Struggle      { get; private set; } // 잡힘 힘겨루기 게이지
    public PlayerSleep        Sleep         { get; private set; } // 잠자기 (침대 · 침낭)
    public PlayerSearch       Search        { get; private set; } // 탐색 (상자 · 시체 숨은 아이템)
    public PlayerModel        Model         { get; private set; } // 캐릭터 모델 바꾸기 · 지금 캐릭터 종류

    public static Character_Player Inst { get; private set; } // 플레이어 싱글톤
    #endregion 


    private void Awake()
    {
        Inst          = this;
        Movement      = GetComponent<PlayerMovement>();
        Animator      = GetComponent<PlayerAnimator>();
        InventoryComp = GetComponent<InventoryComponent_Player>();
        InventoryComp.Init(this); // 인벤토리에 소유 플레이어 전달 — 무게 계산 결과를 CarryWeight에 적용하기 위해
        MeshComp      = GetComponent<MeshComponent>();
        Model         = GetComponent<PlayerModel>();
        Throw         = GetComponent<PlayerThrow>();
        Struggle      = GetComponent<PlayerStruggle>();
        Struggle.OnWin    += () => OnStruggleEnd(false); // 게이지 1 — 밀쳐냄
        Struggle.OnBottom += () => OnStruggleEnd(true);  // 게이지 0 — 데미지 후 밀쳐냄
        Sleep         = GetComponent<PlayerSleep>();
        Search        = GetComponent<PlayerSearch>();
        CameraTarget  = transform.Find("CameraTarget");

        // 시트 스탯의 기준값 (씬 값) — 시트가 없거나 빈칸일 때 사용
        BaseMaxHP           = HP.Max;
        BaseAttackPower     = AttackPower;
        BaseDamageTaken     = DamageTakenMultiplier;
        BaseGrabStrength    = GrabStrength;
        BaseMaxStamina      = Stamina.Max;
        BaseStaminaRunCost  = StaminaRunCost;
        BaseOverweightLimit = OverweightLimit;
        BaseHungerDecay     = HungerDecay;
        BaseThirstDecay     = ThirstDecay;


        HP.Fill();
        Stamina.Fill();
        Hunger.Fill();
        Thirst.Fill();
        Stamina.OnDecreased += () => StaminaRegen_Timer.Reset(); // 스태미나가 줄 때마다 회복 대기 타이머를 처음부터
        CameraStandHeight = CameraTarget.localPosition.y;
    }

    private void Update()
    {
        // 스태미나 회복 — 착지 상태에서 소모를 멈추고 대기 시간이 지나면 회복
        if (Movement.bIsGrounded)
        {
            StaminaRegen_Timer.Tick();
            if (StaminaRegen_Timer.IsReached)
                Stamina.Add(StaminaRegen * GetStaminaRegenMultiplier() * Time.deltaTime); // 디버프 배율 적용
        }

        if (IsInfiniteStamina) Stamina.Fill(); // 스태미나 무한 — 항상 가득

        // 탈진 — 0이 되면 탈진, 일정 비율까지 회복되면 해제
        if      (Stamina.IsEmpty)                        IsExhausted = true;
        else if (Stamina.Ratio >= StaminaExhaustRecover) IsExhausted = false;

        // 플레이 중에만 — 로딩 중에는 배고픔 · 목마름 · 굶주림 멈춤 (자는 중에는 PlayerSleep이 따로 줄임)
        if (Mgr_Game.Inst.GameState == EGameState.Play && !Sleep.IsSleeping)
        {
            // 배고픔 · 목마름 — 시간이 지나면 감소
            Hunger.Add(-HungerDecay * Time.deltaTime);
            Thirst.Add(-ThirstDecay * Time.deltaTime);

            // 굶주림 · 탈수 — 0인 채로 대기 시간이 지나면 체력 감소, 0이 되면 사망
            // TakeDamage를 쓰지 않음 — 매 프레임 데미지 로그 · 스태미나 회복 대기 타이머 리셋 방지
            float hours = Time.deltaTime / (float)Mgr_Time.Inst.RealSecondsPerHour; // 이번 프레임 게임 시간
            HungerEmptyHours = UpdateEmptyDamage(Hunger, HungerEmptyHours, hours, HungerGraceHours, HungerDamagePerHour);
            ThirstEmptyHours = UpdateEmptyDamage(Thirst, ThirstEmptyHours, hours, ThirstGraceHours, ThirstDamagePerHour);
        }
    }


    // 굶주림 · 탈수 한 프레임 — 0이면 지난 게임 시간을 쌓고 대기 시간이 지나면 체력 감소 (0보다 크면 0으로), 새 누적 시간 반환
    private float UpdateEmptyDamage(FStat stat, float emptyHours, float hours, float graceHours, float damagePerHour)
    {
        if (!stat.IsEmpty) return 0f; // 먹거나 마셨음 — 처음부터

        emptyHours += hours;
        if (emptyHours > graceHours && !HP.IsEmpty)
        {
            HP.Add(-damagePerHour * hours);
            if (HP.IsEmpty) OnDeath();
        }
        return emptyHours;
    }

    // 스태미나 회복량 배율 — 디버프가 겹치면 곱함
    public float GetStaminaRegenMultiplier()
    {
        float multiplier = 1f;
        if (Hunger.IsEmpty)                             multiplier *= DebuffStaminaRegen; // 배고픔
        if (Thirst.IsEmpty)                             multiplier *= DebuffStaminaRegen; // 목마름
        if (OverweightState != EOverweightState.Normal) multiplier *= DebuffStaminaRegen; // 과적 · 초과적 (한 번만 적용)
        return multiplier;
    }

    // 이동 속도 배율 — 디버프가 겹치면 곱함
    public float GetMoveSpeedMultiplier()
    {
        float multiplier = 1f;
        if (Hunger.IsEmpty)                                       multiplier *= DebuffMoveSpeed; // 배고픔
        if (OverweightState == EOverweightState.SevereOverweight) multiplier *= DebuffMoveSpeed; // 초과적
        return multiplier;
    }


    #region IDamageable ---------------------------------------

    public System.Action OnDamaged; // 공격받았을 때 (귀환 대기 취소 등)

    public void TakeDamage(float damage, GameObject attacker, GameObject attackerOwner)
    {
        if (HP.IsEmpty) return; // 이미 사망 — 쓰러져 있는 동안 데미지 · 사망 처리 반복 방지

        float armorDefense = Mathf.Min(InventoryComp.GetArmorDefense(), MaxArmorDefense) / 100f; // 입은 옷 방어 (상한까지)
        InventoryComp.WearArmors(damage * ArmorWearRate);   // 맞을 때마다 입은 옷 닳기 — 원래 데미지 기준
        damage *= DamageTakenMultiplier;                    // 캐릭터별 받는 데미지 배율
        damage *= 1f - armorDefense;                        // 옷 방어
        HP.Add(-damage);
        StaminaRegen_Timer.Reset(); // 공격을 받으면 스태미나 회복 대기 타이머를 처음부터
        if (HP.IsEmpty) Mgr_Sound.Inst.PlayPlayerDeath(Model.CurrentType, transform.position); // 죽는 타격 — 사망 비명 (없는 캐릭터는 피격 신음)
        else Mgr_Sound.Inst.PlayPlayerHurt(Model.CurrentType, transform.position); // 피격 신음
        Debug.Log($"[{name}] {attacker.name}에게 {damage} 데미지 — 남은 HP: {HP.Current}/{HP.Max}");
        OnDamaged?.Invoke();
        if (HP.IsEmpty) OnDeath();
    }


    public void Heal(float amount)
    {
        HP.Add(amount);
    }


    // 스탯 증감 — 체력이 0이 되면 메뉴를 닫고 사망 (UI_Test)
    public void AdjustStat(EPlayerStatType type, float amount)
    {
        if (HP.IsEmpty) return; // 이미 사망

        switch (type)
        {
            case EPlayerStatType.HP:
                HP.Add(amount);
                if (HP.IsEmpty)
                {
                    Mgr_UI.Inst.CloseMenu();
                    OnDeath();
                }
                break;
            case EPlayerStatType.Hunger: Hunger.Add(amount); break;
            case EPlayerStatType.Thirst: Thirst.Add(amount); break;
        }
    }


    private void OnDeath()
    {
        Debug.Log($"플레이어 죽음 / 현재 체력:{HP}");

        // 하던 행동 취소
        if (IsAttack) OnAttackEnd(); // 공격 — 콤보 초기화 + 상체 대기 자세로
        IsFocusing = false;          // 아이템 사용 — C_Focus이 감지해 취소

        Animator.PlayDeath();        // 사망 애니메이션
        Mgr_Game.Inst.PlayerDeath(); // 게임에 사망 신호
    }

    // 쓰러짐 — 사망 동작 애니메이션 이벤트로 호출 (몸이 바닥에 닿는 프레임)
    public void OnBodyFall()
    {
        Mgr_Sound.Inst.PlayAt(ESoundType.BodyFall, transform.position);
    }

    // 부활 — 사망 상태를 되돌림 (Mgr_Game.C_PlayerDeath에서 은신처 귀환 후 호출)
    // 플레이어 프리팹화 후 사망 시 재생성 방식으로 바꾸면 삭제 예정
    public void Revive()
    {
        HP.Fill(); // 체력 최대로
        Hunger.Fill(); // 배고픔 최대로
        Thirst.Fill(); // 목마름 최대로

        // 애니메이션 전체 초기화 — 모든 레이어 상태 · 파라미터를 기본값으로 (사망 자세에서 기본 상태로)
        UnityEngine.Animator anim = GetComponentInChildren<UnityEngine.Animator>(); // Animator는 자식 모델에 있음
        anim.Rebind();
        anim.Update(0f); // 기본 자세를 즉시 반영

        Movement.OnGrabEnd(); // 잡힌 채 죽었을 경우 잡힘 상태 해제
        GrabbingZombies.Clear(); // 잡힌 채 죽었을 경우 잡고 있는 좀비 목록 비우기 (필드 씬이 내려가 좀비가 사라지므로)
        GrabPassZombies.Clear();
        Struggle.End();          // 잡힌 채 죽었을 경우 힘겨루기 종료
        Animator.SetStruggling(false);
    }

    #endregion


    #region 캐릭터 스탯 ---------------------------------------

    // 캐릭터 스탯 적용 — PlayerStat_Sheet 실제 값, 체력 · 스태미나는 비율 유지 (시트에 없거나 빈칸이면 씬 기준값)
    public void ApplyCharacterStat(ECharacterType type)
    {
        FCharacterStat stat = FindCharacterStat(type);
        float hpRatio       = HP.Ratio;
        float staminaRatio  = Stamina.Ratio;

        HP.Max          = GetStat(stat?.MaxHP,           BaseMaxHP);
        AttackPower     = GetStat(stat?.MeleeAttack,     BaseAttackPower);
        DamageTakenMultiplier = GetStat(stat?.DamageTaken, BaseDamageTaken);
        GrabStrength    = GetStat(stat?.GrabStrength,    BaseGrabStrength);
        Stamina.Max     = GetStat(stat?.MaxStamina,      BaseMaxStamina);
        StaminaRunCost  = GetStat(stat?.StaminaRunCost,  BaseStaminaRunCost);
        OverweightLimit = GetStat(stat?.OverweightLimit, BaseOverweightLimit);
        HungerDecay     = GetPerHourStat(stat?.HungerDecay, BaseHungerDecay); // 시트는 게임 1시간당 → 초당
        ThirstDecay     = GetPerHourStat(stat?.ThirstDecay, BaseThirstDecay);

        HP.Current      = HP.Max * hpRatio;
        Stamina.Current = Stamina.Max * staminaRatio;
        CarryWeight     = CarryWeight; // 과적 상태 다시 계산
    }

    // 시트 값 → 실제 값 (없거나 빈칸(-1)이면 씬 기준값)
    private static float GetStat(float? sheetValue, float baseValue) => sheetValue.HasValue && sheetValue.Value >= 0f ? sheetValue.Value : baseValue;

    // 시트의 게임 1시간당 값 → 초당 (없거나 빈칸이면 씬 기준값 — 이미 초당)
    private static float GetPerHourStat(float? perHour, float basePerSecond) => perHour.HasValue && perHour.Value >= 0f ? perHour.Value / (float)Mgr_Time.Inst.RealSecondsPerHour : basePerSecond;

    // 캐릭터의 시트 줄 찾기 — 시트 이름은 PlayerModel의 Sheet Name, 없으면 null과 경고 (고르기 창 스탯 표시에도 사용)
    public FCharacterStat FindCharacterStat(ECharacterType type)
    {
        if (StatData == null)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "GameData", "PlayerStatData", "PlayerStatData.json"); // {게임 폴더}/GameData/PlayerStatData/PlayerStatData.json
            if (!System.IO.File.Exists(path)) { Debug.LogWarning($"[Character_Player] PlayerStatData.json 없음 — Tools/Dead Outlook/데이터/구글시트 업데이트 실행 필요: {path}"); return null; }
            try   { StatData = JsonUtility.FromJson<PlayerStatDataList>(System.IO.File.ReadAllText(path)); }
            catch (System.Exception e) { Debug.LogWarning($"[Character_Player] PlayerStatData.json 읽기 실패: {path}\n{e.Message}"); return null; }
        }

        string sheetName = Model.GetSheetName(type);

        foreach (FCharacterStat stat in StatData.Characters)
            if (stat.Character == sheetName) return stat;

        Debug.LogWarning($"[Character_Player] 시트에 캐릭터 없음 — {type} ({sheetName}), 기준값 사용");
        return null;
    }

    #endregion


    #region 스탯 저장 ---------------------------------------

    // 저장할 스탯 — 체력 · 배고픔 · 목마름 · 0인 채로 지난 시간
    public FPlayerStatSave GetStatSave() => new FPlayerStatSave { HP = HP.Current, Hunger = Hunger.Current, Thirst = Thirst.Current, HungerEmptyHours = HungerEmptyHours, ThirstEmptyHours = ThirstEmptyHours, Character = Model.CurrentType };

    // 저장된 스탯 적용 — 전부 최대 · 체력 0 이하면 시작값 유지
    public void LoadStats(FPlayerStatSave save)
    {
        if (save.IsFull || save.HP <= 0f) return;

        HP.Current     = Mathf.Clamp(save.HP, 0f, HP.Max);
        Hunger.Current = Mathf.Clamp(save.Hunger, 0f, Hunger.Max);
        Thirst.Current = Mathf.Clamp(save.Thirst, 0f, Thirst.Max);
        HungerEmptyHours = Mathf.Max(0f, save.HungerEmptyHours);
        ThirstEmptyHours = Mathf.Max(0f, save.ThirstEmptyHours);
    }

    #endregion


    #region 잡힘 ---------------------------------------

    // 좀비에게 잡힘 — AIZombieController.UpdateAttack에서 호출
    // zombie : 잡은 좀비 (플레이어 회전 방향 계산에 사용)
    public void OnGrabbed(Character_Zombie zombie)
    {
        Mgr_UI.Inst.CloseMenu();                     // 열려 있던 인벤토리 · 컨텍스트 메뉴 · 상호작용 표시 닫기 (탈출 타이머 등은 유지)
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Grabbed); // 조작 · 카메라 잠금

        // 하던 행동 취소
        if (IsAttack) OnAttackEnd(); // 공격 — 콤보 초기화 + 상체 대기 자세로
        IsFocusing = false;          // 아이템 사용 — C_Focus이 감지해 취소 (아이템 소모 없음)

        Movement.OnGrabbed(zombie.transform.position); // 잡힘 상태 · 자세 초기화 · 좀비 방향 회전 — 애니메이션보다 먼저
        Animator.SetStruggling(true); // 힘겨루기가 끝날 때까지 물림 반복
        Animator.PlayGrabbed();

        GrabbingZombies.Add(zombie); // 밀칠 때 밀려나도록 등록
        GrabPassZombies.Add(zombie); // 잡힘 동안 이 좀비 몸과 안 부딪힘
        Struggle.Begin(zombie);      // 힘겨루기 시작 — 좌클릭 연타 (Mgr_PlayerController/OnStruggle)
    }

    // 잡힘 종료 — Player_Push 애니메이션 마지막 프레임 이벤트로 호출
    public void OnGrabEnd()
    {
        OnPush();                                    // 밀치는 프레임 이후 늦게 합류한 좀비도 밀어냄
        Movement.OnGrabEnd();                        // 잡힘 상태 해제
        if (Mgr_PlayerController.Inst.PlayState == EPlayState.Grabbed)  // 잡힌 채 죽었으면 Dead 유지
            Mgr_PlayerController.Inst.SetPlayState(EPlayState.Play);   // 조작 · 카메라 잠금 해제
        GrabPassZombies.Clear();                     // 다시 좀비 몸과 부딪힘
        Struggle.End();                              // 힘겨루기 종료
    }

    // 힘겨루기 끝 — PlayerStruggle의 OnWin · OnBottom, 바닥이면 잡은 좀비마다 공격력 데미지 후 밀치기로
    private void OnStruggleEnd(bool isBottom)
    {
        if (isBottom)
            foreach (Character_Zombie zombie in GrabbingZombies.ToArray()) // 복사본 — 데미지로 죽으면 사망 처리가 목록을 비움
            {
                if (zombie != null) TakeDamage(zombie.AttackDamage, zombie.gameObject, zombie.gameObject);
                if (HP.IsEmpty) break;
            }

        if (HP.IsEmpty) return;           // 데미지로 죽음 — 사망 처리에서 정리
        Animator.SetStruggling(false);    // 물림 반복 끝 → Player_Push (OnPush · OnGrabEnd 이벤트)
    }

    // 잡혀 있는 동안 다른 좀비가 합류 — AIZombieController.UpdateAttack에서 호출
    public void JoinGrab(Character_Zombie zombie)
    {
        GrabbingZombies.Add(zombie);
        GrabPassZombies.Add(zombie);
        Struggle.AddZombie(zombie); // 힘겨루기 — 밀어내는 힘이 더해짐
    }

    // 잡힘 동안 통과하는 좀비의 충돌체인지 — PlayerMovement/IsColliderValidForCollisions에서 호출
    public bool IsGrabPassCollider(Collider coll)
    {
        foreach (Character_Zombie zombie in GrabPassZombies)
            if (zombie != null && coll.transform.IsChildOf(zombie.transform)) return true;
        return false;
    }

    // 밀치기 — Player_Push 애니메이션의 밀치는 프레임 이벤트로 호출
    // 잡고 있는 좀비를 모두 밀려나게 함 (처음 잡은 좀비 + 합류한 좀비)
    public void OnPush()
    {
        if (GrabbingZombies.Count > 0) // 잡힘 끝에서 다시 불릴 때는 소리 없음
        {
            Mgr_Sound.Inst.PlayAt(ESoundType.Push, transform.position);               // 밀치기
            Mgr_Sound.Inst.PlayPlayerEffort(Model.CurrentType, transform.position); // 기합
        }

        foreach (Character_Zombie zombie in GrabbingZombies)
            zombie.ZombieAnim.PlayPushed();

        GrabbingZombies.Clear();
    }

    // 버둥거림 — Player_Bitten 애니메이션 이벤트로 호출 (몸을 젖히고 밀어붙이는 프레임)
    public void OnStruggleSound()
    {
        if (!Struggle.IsActive) return; // 밀치기로 넘어가며 섞이는 중 — 소리 없음

        Mgr_Sound.Inst.PlayAt(ESoundType.Struggle, transform.position);               // 몸싸움
        Mgr_Sound.Inst.PlayPlayerStruggle(Model.CurrentType, transform.position); // 버둥 기합
    }

    // 먹기 · 마시기 · 치료 소리 — Food_* · Medical_* 애니메이션 이벤트 (sound = ESoundType 이름)
    public void OnFocusSound(string sound)
    {
        if (!IsFocusing) return; // 사용이 끝나 동작이 풀리는 중 — 소리 없음
        if (!System.Enum.TryParse(sound, out ESoundType type)) { Debug.LogWarning($"[Character_Player] 소리 이름 틀림: {sound}"); return; }

        Mgr_Sound.Inst.PlayAt(type, transform.position);
    }

    // 눕기 소리 — Sleep_{자세}_Lie 애니메이션 이벤트 (sound = ESoundType 이름)
    public void OnLieSound(string sound)
    {
        // 일어나기는 같은 클립을 앞으로 재생해 이벤트가 또 불림 — 소리 없음
        if (!Animator.IsFullState($"Sleep_{ESleepPose.Bed}_Lie") && !Animator.IsFullState($"Sleep_{ESleepPose.Ground}_Lie")) return;
        if (!System.Enum.TryParse(sound, out ESoundType type)) { Debug.LogWarning($"[Character_Player] 소리 이름 틀림: {sound}"); return; }

        Mgr_Sound.Inst.PlayAt(type, transform.position);
    }

    #endregion


    #region 암살 ---------------------------------------
    [Header("암살 연출")]
    [Tooltip("찌르는 순간 게임이 멈추는 시간 (초)")]
    public float HitStopTime = 0.08f;
    [Tooltip("찌르는 순간 카메라 흔들림 세기 (m)")]
    public float HitShakeStrength = 0.1f;
    [Tooltip("찌르는 순간 카메라 흔들림 시간 (초)")]
    public float HitShakeTime = 0.2f;
    [Tooltip("암살 동작별 위치 맞춤 (Motion Warping) — 없는 동작은 예전처럼 미끄러지듯 맞춤")]
    [SerializeField] private FAssassinateWarp[] AssassinateWarps;

    private Character_Zombie AssassinateTarget; // 암살 중인 좀비 (암살 중이 아니면 null)
    private bool             IsAssassinateKilled; // 이번 암살에서 Kill 이벤트가 들어왔는지 — 부활한 좀비를 다시 죽이지 않도록

    // 암살 동작을 고를 무기 종류 — 손에 든 근접 무기, 없으면 맨손
    public EWeaponMeleeType AssassinateWeaponType => CurrentWeapon != null && CurrentWeapon.WeaponData is Item_Weapon_Melee melee ? melee.WeaponMeleeType : EWeaponMeleeType.Fist;

    // 플레이어 암살 동작 이름 — 무기 종류, 한손 무기면 든 손 _R · _L (양손에 들면 오른손 무기, 좀비는 무기 종류만 씀)
    public string AssassinateName
    {
        get
        {
            if (!IsOneHandMelee(CurrentWeapon)) return AssassinateWeaponType.ToString();
            return $"{AssassinateWeaponType}_{(CurrentWeapon == CurrentWeapon_R ? "R" : "L")}";
        }
    }

    // 든 무기로 암살할 수 있는지 — 거리와 암살 동작(손 포함)이 모두 있어야 함 (Interactable_Zombie.CanAssassinate)
    public bool CanAssassinate => Mgr_PlayerController.Inst.TryGetAssassinateDistance(AssassinateWeaponType, out _) && Animator.HasAssassinate(AssassinateName);

    // 암살 — 좀비 등 뒤로 이동 후 암살 동작, 끝나면 조작 복귀 (Interactable_Zombie.Interact에서 호출)
    // distance : 좀비 등 뒤에 설 거리 (좀비가 정함 → 플레이어의 AssassinateDistances에서 찾음 → Mgr_PlayerController에서 찾음)
    public void Assassinate(Character_Zombie zombie)
    {
        EWeaponMeleeType weaponType = AssassinateWeaponType;
        if (!Mgr_PlayerController.Inst.TryGetAssassinateDistance(weaponType, out float distance)) return; // 이 무기의 암살 거리 없음
        if (!Animator.PlayAssassinate(AssassinateName)) return; // 암살 애니메이션 없음

        Mgr_UI.Inst.ShowInteractUI(false);                              // 암살 표시 닫기
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Assassinate); // 조작 · 카메라 잠금

        // 하던 행동 취소
        if (IsAttack) OnAttackEnd(); // 공격 — 콤보 초기화 + 상체 대기 자세로
        IsFocusing = false;          // 아이템 사용 — C_Focus이 감지해 취소

        // 좀비 등 뒤에서 좀비와 같은 방향 보기 — 워핑 설정이 있으면 동작 발걸음 안에서, 없으면 동작이 바뀌는 동안 미끄러지듯 이동
        Vector3 behind = zombie.transform.position - zombie.transform.forward * distance;
        if (!Movement.StartWarp(GetAssassinateWarp(AssassinateName), behind, zombie.transform.rotation))
            Movement.StartAlign(behind, zombie.transform.rotation, PlayerAnimator.AssassinateFade);

        // 클로즈업 — 두 캐릭터 가운데를 좀비 오른쪽 옆에서 바라봄 → 무기별 위치는 카메라(CameraEffect)가 가짐
        bool isMirrored = IsOneHandMelee(CurrentWeapon) && CurrentWeapon != CurrentWeapon_R;
        Mgr_Camera.Inst.Effect.PlayAssassinateCloseUp(weaponType, zombie.transform, Animator.GetAssassinateNormalizedTime, isMirrored);

        AssassinateTarget   = zombie;
        IsAssassinateKilled = false;
        zombie.OnAssassinated(weaponType); // 좀비 암살당하는 동작 — 플레이어와 같은 프레임에 시작
        StartCoroutine(C_Assassinate());
    }

    // 암살 동작 이름의 Motion Warping 설정 — 없으면 null
    private MotionWarpingAsset GetAssassinateWarp(string assassinateName)
    {
        if (AssassinateWarps == null) return null;
        foreach (FAssassinateWarp warp in AssassinateWarps)
            if (warp.Name == assassinateName) return warp.Asset;
        return null;
    }

    // 암살 동작이 끝날 때까지 대기 후 조작 복귀 — 그 사이 잡히거나 죽었으면 그 상태 유지
    private IEnumerator C_Assassinate()
    {
        while (Animator.IsAssassinatePlaying()) yield return null;

        Character_Zombie zombie = AssassinateTarget;
        AssassinateTarget = null; // 이후 들어오는 베기 이벤트는 무시

        bool isFinished = Mgr_PlayerController.Inst.PlayState == EPlayState.Assassinate; // 잡히거나 죽지 않고 끝까지 진행
        if (zombie != null && !IsAssassinateKilled && !zombie.HP.IsEmpty) // 이미 Kill로 죽였으면 (그 사이 부활했어도) 건드리지 않음
        {
            if (isFinished) { zombie.TakeDamage(zombie.HP.Current, gameObject, gameObject); WearAssassinateWeapon(); } // 마지막 베기 이벤트가 건너뛰어진 경우
            else            zombie.OnAssassinateCanceled(gameObject);                     // 베기 전에 잡힘 · 사망 — 좀비는 살아서 플레이어를 알아챔
        }

        Mgr_Camera.Inst.Effect.StopCloseUp();
        if (isFinished)
            Mgr_PlayerController.Inst.SetPlayState(EPlayState.Play);
    }

    // 암살 소리 — 애니메이션 이벤트, sound = ESoundType 이름 (예: KnifeStab · KnifePull), 좀비 위치에서
    public void OnAssassinateSound(string sound)
    {
        if (AssassinateTarget == null) return; // 암살 중이 아님 (잡혀서 취소 등)
        if (!System.Enum.TryParse(sound, out ESoundType type)) { Debug.LogWarning($"[Character_Player] 암살 소리 이름 틀림: {sound}"); return; }

        Mgr_Sound.Inst.PlayAt(type, AssassinateTarget.transform.position);
    }

    // 베는 순간 — 애니메이션 이벤트, "Kill"이면 좀비 쓰러뜨림 + 히트 스톱 · 카메라 흔들림
    public void OnAssassinateHit(string value)
    {
        if (AssassinateTarget == null) return; // 암살 중이 아님 (잡혀서 취소 등)
        // 지금 안 씀 — 무기 소리 넣을 때 되살림
        // Mgr_Sound.Inst.PlayWeapon(EWeaponSoundType.Assassinate, AssassinateWeaponType, AssassinateTarget.transform.position); // 암살 소리 — 타격 이벤트마다
        if (CurrentWeapon != null && CurrentWeapon.WeaponData is Item_Weapon_Melee melee && melee.WeaponMeleeType != EWeaponMeleeType.Knife)
            Mgr_Sound.Inst.PlayWeaponHit(melee.HitSoundType, AssassinateTarget.transform.position); // 살 타격 소리 — 나이프는 찌름 · 뽑음 이벤트로
        if (CurrentWeapon != null && CurrentWeapon is EquipItem_Weapon_Melee meleeWeapon) meleeWeapon.PlayBloodImpact(AssassinateTarget); // 피 임팩트 — 맨손이면 없음

        if (value == "Kill")
        {
            IsAssassinateKilled = true;
            AssassinateTarget.TakeDamage(AssassinateTarget.HP.Current, gameObject, gameObject); // 임시 — 바로 쓰러뜨림 (전용 클립이 생기면 찌르는 프레임 이벤트로) → 애니메이션 이벤트(Kill)에서
            WearAssassinateWeapon();
        }
        Mgr_Game.Inst.HitStop(HitStopTime);
        Mgr_Camera.Inst.Effect.Shake(HitShakeStrength, HitShakeTime);
    }

    // 암살 성공 — 든 무기 내구도 감소 (맨손이면 없음)
    private void WearAssassinateWeapon()
    {
        if (CurrentWeapon != null && CurrentWeapon.WeaponData != null) CurrentWeapon.WeaponData.WearOnHit();
    }

    #endregion


    #region 웅크림 ---------------------------------------
    private Coroutine LerpCameraCoroutine; // C_LerpCameraHeight 코루틴 참조

    // PlayerMovement에서 웅크림 상태 전달 — 카메라 높이 코루틴 시작
    public void SetCrouching(bool isCrouching)
    {
        float target = isCrouching ? CameraCrouchHeight : CameraStandHeight;
        if (LerpCameraCoroutine != null) StopCoroutine(LerpCameraCoroutine);
        LerpCameraCoroutine = StartCoroutine(C_LerpCameraHeight(target));
    }

    private IEnumerator C_LerpCameraHeight(float targetHeight)
    {
        while (Mathf.Abs(CameraTarget.localPosition.y - targetHeight) > 0.001f)
        {
            Vector3 pos = CameraTarget.localPosition;
            pos.y = Mathf.Lerp(pos.y, targetHeight, CameraHeightSpeed * Time.deltaTime);
            CameraTarget.localPosition = pos;
            yield return null;
        }

        Vector3 final = CameraTarget.localPosition;
        final.y = targetHeight;
        CameraTarget.localPosition = final;
    }
    #endregion


    #region IInventory ---------------------------------------

    [field: Header("무기")]
    [field: Tooltip("오른쪽 허리 무기를 꺼낸 상태인지")]
    [field: SerializeField] public bool IsDrawn_R { get; private set; } // 오른쪽 허리 무기 꺼냄
    [field: Tooltip("왼쪽 허리 무기를 꺼낸 상태인지")]
    [field: SerializeField] public bool IsDrawn_L { get; private set; } // 왼쪽 허리 무기 꺼냄
    [field: Tooltip("등의 양손 무기를 꺼낸 상태인지")]
    [field: SerializeField] public bool IsDrawn_Back { get; private set; } // 등 무기 꺼냄
    [field: Tooltip("던지는 아이템을 꺼낸 상태인지")]
    [field: SerializeField] public bool IsDrawn_Throwable { get; private set; } // 던지는 아이템 꺼냄

    public EquipItem_Weapon CurrentWeapon_R { get; private set; } // 오른손에 든 무기
    public EquipItem_Weapon CurrentWeapon_L { get; private set; } // 왼손에 든 무기
    public EquipItem_Weapon CurrentWeapon => CurrentWeapon_R != null ? CurrentWeapon_R : CurrentWeapon_L; // 현재 손에 들고 있는 무기 (오른손 우선)

    private EquipItem_Weapon WantedWeapon_R => IsDrawn_Back ? InventoryComp.Weapon_Back : IsDrawn_Throwable ? InventoryComp.Weapon_Throwable : IsDrawn_R ? InventoryComp.Weapon_Hip_R : null; // 오른손에 들어야 할 무기
    private EquipItem_Weapon WantedWeapon_L => IsDrawn_L ? InventoryComp.Weapon_Hip_L : null; // 왼손에 들어야 할 무기


    // 무기 키 — 1번 등(양손) · 2번 왼쪽 허리 · 3번 오른쪽 허리 · 4번 던지는 아이템 꺼내기/넣기
    public void OnWeaponSlot(int slot)
    {
        if (IsFocusing || IsAttack) return; // 아이템 사용 · 공격 중 입력 막기

        if (slot == 4) // 던지는 아이템 — 꺼내면 오른손을 쓰는 등 · 오른쪽 허리 무기는 넣음
        {
            if (InventoryComp.Weapon_Throwable == null) return;
            IsDrawn_Throwable = CurrentWeapon_R != InventoryComp.Weapon_Throwable;
            if (IsDrawn_Throwable)
            {
                IsDrawn_R    = false;
                IsDrawn_Back = false;
            }
        }
        else if (slot == 1) // 등 — 꺼내면 허리 무기는 넣음
        {
            if (InventoryComp.Weapon_Back == null) return;
            IsDrawn_Back = CurrentWeapon_R != InventoryComp.Weapon_Back;
            if (IsDrawn_Back)
            {
                IsDrawn_R = false;
                IsDrawn_L = false;
                IsDrawn_Throwable = false;
            }
        }
        else if (slot == 3) // 오른쪽 허리 — 꺼내면 등 무기는 넣음
        {
            if (InventoryComp.Weapon_Hip_R == null) return;
            IsDrawn_R = CurrentWeapon_R != InventoryComp.Weapon_Hip_R;
            if (IsDrawn_R)
            {
                IsDrawn_Back = false;
                IsDrawn_Throwable = false; // 오른손을 같이 씀
            }
        }
        else // 2번 왼쪽 허리 — 꺼내면 등 무기는 넣음
        {
            if (InventoryComp.Weapon_Hip_L == null) return;
            IsDrawn_L = CurrentWeapon_L != InventoryComp.Weapon_Hip_L;
            if (IsDrawn_L) IsDrawn_Back = false;
        }

        WeaponSlotUpdate();
    }

    // 모두 넣기 — 손에 든 무기 · 던지는 아이템 전부 (키는 아직 없음)
    public void HolsterAll()
    {
        if (IsFocusing || IsAttack) return; // 아이템 사용 · 공격 중 입력 막기

        IsDrawn_R         = false;
        IsDrawn_L         = false;
        IsDrawn_Back      = false;
        IsDrawn_Throwable = false;
        WeaponSlotUpdate();
    }

    public void WeaponSlotUpdate()
    {
        // 넣을 무기가 있으면 홀스터 애니메이션 먼저 재생
        // → 애니메이션 이벤트(OnHolsterEnd)에서 무기를 소켓으로 복귀 후 꺼낼 무기 확인
        bool holsterR = CurrentWeapon_R != null && CurrentWeapon_R != WantedWeapon_R;
        bool holsterL = CurrentWeapon_L != null && CurrentWeapon_L != WantedWeapon_L;

        if (holsterR && !IsOneHandWeapon(CurrentWeapon_R)) // 양손 무기는 기존 넣기
        {
            Animator.PlayHolsterWeapon();
            return;
        }

        // 한손 무기는 손마다 따로 Draw 역재생
        if (holsterR) Animator.PlayHolsterOneHand(false);
        if (holsterL) Animator.PlayHolsterOneHand(true);

        // 등 무기는 양손이 모두 빈 뒤에 꺼내기
        if (WantedWeapon_R != null && CurrentWeapon_R != WantedWeapon_R && !IsOneHandWeapon(WantedWeapon_R))
        {
            if (!holsterR && !holsterL) Animator.PlayTakeWeapon();
            return;
        }

        // 넣을 무기가 없는 손 → 바로 꺼내기
        if (!holsterR && WantedWeapon_R != null && CurrentWeapon_R != WantedWeapon_R) Animator.PlayDrawOneHand(false);
        if (!holsterL && WantedWeapon_L != null && CurrentWeapon_L != WantedWeapon_L) Animator.PlayDrawOneHand(true);
    }

    public bool HasPendingWeapon => HasWeaponToHolster() || HasWeaponToTake(); // 꺼내거나 넣어야 할 무기가 남았는지

    // 한손 무기인지
    private bool IsOneHandWeapon(EquipItem_Weapon weapon) => weapon.ItemData is Item_Throwable || weapon.WeaponData.HandType == EWeaponHandType.OneHand; // 던지는 아이템도 한손

    // 손에 있지만 넣어야 할 무기가 있는지
    private bool HasWeaponToHolster()
    {
        return (CurrentWeapon_R != null && CurrentWeapon_R != WantedWeapon_R)
            || (CurrentWeapon_L != null && CurrentWeapon_L != WantedWeapon_L);
    }

    // 꺼내야 하는데 아직 손에 없는 무기가 있는지
    private bool HasWeaponToTake()
    {
        return (WantedWeapon_R != null && CurrentWeapon_R != WantedWeapon_R)
            || (WantedWeapon_L != null && CurrentWeapon_L != WantedWeapon_L);
    }

    // 무기 오브젝트 삭제 직전 — 손에 들고 있었으면 공격 · 기록 정리 (InventoryComponent/SetWeapon에서 호출)
    public void OnWeaponRemoved(EquipItem_Weapon weapon)
    {
        if (weapon == InventoryComp.Weapon_Hip_R) IsDrawn_R = false;
        if (weapon == InventoryComp.Weapon_Hip_L) IsDrawn_L = false;
        if (weapon == InventoryComp.Weapon_Back)  IsDrawn_Back = false;
        if (weapon == InventoryComp.Weapon_Throwable) IsDrawn_Throwable = false;
        if (weapon != CurrentWeapon_R && weapon != CurrentWeapon_L) return;

        if (IsAttack && (weapon == CurrentWeapon || weapon == AttackWeapon)) OnAttackEnd();
        if (weapon == CurrentWeapon_R) CurrentWeapon_R = null;
        if (weapon == CurrentWeapon_L) CurrentWeapon_L = null;
        ApplyHeldWeapon(); // 남은 무기 기준으로 애니메이터 값 갱신
    }

    // 넣기로 한 손의 무기만 등 · 허리 위치로 복귀 — 다른 손 무기는 그대로
    private void ReturnUnwantedWeapons()
    {
        EquipItem_Weapon before = CurrentWeapon;

        if (CurrentWeapon_R != null && CurrentWeapon_R != WantedWeapon_R) { ReturnToHolster(CurrentWeapon_R); CurrentWeapon_R = null; }
        if (CurrentWeapon_L != null && CurrentWeapon_L != WantedWeapon_L) { ReturnToHolster(CurrentWeapon_L); CurrentWeapon_L = null; }

        if (IsAttack && AttackWeapon != CurrentWeapon_R && AttackWeapon != CurrentWeapon_L) OnAttackEnd(); // 휘두르던 손의 무기를 넣음
        if (CurrentWeapon == before) return;
        if (IsAttack) OnAttackEnd(); // 공격하던 무기를 넣음
        ApplyHeldWeapon();
    }

    // 무기 하나를 등 · 허리 위치로 — 휘두르던 중이면 히트박스 끔
    private void ReturnToHolster(EquipItem_Weapon weapon)
    {
        (weapon as EquipItem_Weapon_Melee)?.OnCollider(false);
        InventoryComp.AttachWeaponToHolster(weapon, InventoryComp.GetWeaponSlot(weapon));
    }

    // 지금 든 무기에 맞게 애니메이터 값 적용
    private void ApplyHeldWeapon()
    {
        EquipItem_Weapon weapon = CurrentWeapon;
        if (weapon == null)
        {
            Animator.SetWeaponType(0, 0); // 맨손
            return;
        }
        if (weapon.WeaponData == null) // 던지는 아이템 — 맨손 자세 + 상체는 Throw_Aim (조준 · 던지기)
        {
            Animator.SetWeaponType(0, 0, "Throw");
            return;
        }

        int weaponType = (int)weapon.WeaponData.WeaponType + 1;
        int weaponMeleeType = weapon.WeaponData is Item_Weapon_Melee melee ? (int)melee.WeaponMeleeType : 0;
        Animator.SetWeaponType(weaponType, weaponMeleeType);
    }



    #endregion IInventory ---------------------------------------


    #region 아이템 사용 ---------------------------------------

    private const float FocusHolsterTimeout = 3f; // 무기 넣기를 기다리는 최대 시간 (한손 무기 2개 기준)
    private EquipItem_Weapon FocusWeapon_R; // 사용 전 오른손 무기
    private EquipItem_Weapon FocusWeapon_L; // 사용 전 왼손 무기

    // 아이템 사용 — 타입별로 처리, 사용 성공 시 true 반환 (from은 아이템이 있는 칸 — 다 쓰면 거기서 삭제, freshness는 먹을 음식의 신선도 — 없으면 낮은 것부터)
    public bool UseItem(Item item, InventoryData from = null, float? freshness = null, float? eatRatio = null) // eatRatio — 나눠 먹는 음식의 고른 양 (없으면 필요한 만큼)
    {
        switch (item.ItemType)
        {
            case EItemType.Food:
                Item_Food food = item as Item_Food;
                if (IsEatPartial(food) && food.GetFrontDurability() <= 0.01f) { Mgr_UI.Inst.ShowSystemMessage("물이 비어 있습니다"); return false; } // 빈 물병 마시기 차단
                if (IsEatPartial(food) && GetEatNeedRatio(food) <= 0.01f) { Mgr_UI.Inst.ShowSystemMessage("더 먹을 필요가 없습니다"); return false; } // 나눠 먹는 음식은 필요한 만큼만
                StartCoroutine(C_Eat(food, from, freshness, eatRatio)); // 먹기 시작 (나눠 먹지 않는 음식은 배고픔 · 목마름이 가득이어도 먹을 수 있음)
                return true;
            case EItemType.Medical:
                if (HP.Current >= HP.Max) return false;
                StartCoroutine(C_Heal(item as Item_Medical, from));
                return true;
        }

        return false;
    }

    // UseTime초 동안 집중 후 아이템 소모 + HealAmount만큼 회복
    private IEnumerator C_Heal(Item_Medical medical, InventoryData from)
    {
        yield return StartCoroutine(C_Focus(EFocusType.Medical, (int)medical.MedicalType, medical.UseTime, () =>
        {
            InventoryComp.ConsumeItem(medical, 1, from);
            Heal(medical.HealAmount);
            Mgr_Game.Inst.AutoSave(); // 은신처면 저장
        }));
    }

    // 옷 찢기 시작 — 찢을 수 없으면 이유 표시 후 false (Mgr_PlayerController/TearItem)
    public bool TearItem(Item item, InventoryData from)
    {
        if (!InventoryComp.CanTear(item, from, out string error)) { Mgr_UI.Inst.ShowSystemMessage(error); return false; }
        StartCoroutine(C_Tear((Item_Armor)item, from));
        return true;
    }

    // 찢기 시간 동안 집중 후 옷을 천으로 (가위가 있으면 빠름)
    private IEnumerator C_Tear(Item_Armor armor, InventoryData from)
    {
        float time = InventoryComp.HasScissors() ? TearTimeScissors : TearTime;
        yield return StartCoroutine(C_Focus(EFocusType.Tear, 0, time, () =>
        {
            InventoryComp.FinishTear(armor, from);
            Mgr_Game.Inst.AutoSave(); // 은신처면 저장
        }));
    }

    // UseTime초 동안 집중 후 아이템 소모 + 배고픔 · 목마름 회복
    private IEnumerator C_Eat(Item_Food food, InventoryData from, float? freshness = null, float? eatRatio = null)
    {
        if (IsEatPartial(food)) // 나눠 먹기 — 필요한 만큼만 (맨 앞 한 개에서), 시간도 비례, 도중에 멈추면 먹은 만큼
        {
            if (freshness.HasValue) food.MoveFreshnessToFront(freshness.Value);
            float ratio = Mathf.Min(eatRatio ?? GetEatNeedRatio(food), food.GetFrontDurability() / food.MaxDurability); // 고른 양이 있으면 그만큼
            yield return StartCoroutine(C_Focus(EFocusType.Food, (int)food.EatType, food.UseTime * ratio,
                () => EatPartial(food, from, freshness, ratio),
                progress => EatPartial(food, from, freshness, ratio * progress)));
            yield break;
        }

        yield return StartCoroutine(C_Focus(EFocusType.Food, (int)food.EatType, food.UseTime, () =>
        {
            if (freshness.HasValue) food.MoveFreshnessToFront(freshness.Value); // 고른 음식 — 그 사이 없어졌으면 낮은 것부터
            InventoryComp.ConsumeItem(food, 1, from);
            Hunger.Add(food.HungerAmount);
            Thirst.Add(food.ThirstAmount);
            Mgr_Game.Inst.AutoSave(); // 은신처면 저장
        }));
    }

    // 나눠 먹는 음식인지
    public bool IsEatPartial(Item_Food food) => food.CanEatPartial && food.MaxDurability > 0f;

    // 배고픔 · 목마름을 꽉 채우는 데 필요한 비율 (0~1, 한 개 기준) — 둘 다 채우는 음식은 더 많이 필요한 쪽
    public float GetEatNeedRatio(Item_Food food)
    {
        float need = 0f;
        if (food.HungerAmount > 0f) need = Mathf.Max(need, (Hunger.Max - Hunger.Current) / food.HungerAmount);
        if (food.ThirstAmount > 0f) need = Mathf.Max(need, (Thirst.Max - Thirst.Current) / food.ThirstAmount);
        return Mathf.Clamp01(need);
    }

    // 나눠 먹기 적용 — 회복량 × 비율, 맨 앞 개의 내구도 감소, 다 비면 1개 소모
    private void EatPartial(Item_Food food, InventoryData from, float? freshness, float ratio)
    {
        if (ratio <= 0f) return;
        if (freshness.HasValue) food.MoveFreshnessToFront(freshness.Value); // 그 사이 없어졌으면 낮은 것부터
        ratio = Mathf.Min(ratio, food.GetFrontDurability() / food.MaxDurability); // 남은 양보다 많이 먹지 않음

        Hunger.Add(food.HungerAmount * ratio);
        Thirst.Add(food.ThirstAmount * ratio);
        if (food.UseFrontDurability(food.MaxDurability * ratio) && !food.IsRefillableBottle) InventoryComp.ConsumeItem(food, 1, from);
        else InventoryComp.OnItemChanged(); // 남은 양만큼 무게 갱신 (물병은 빈 병으로 유지)
        Mgr_Game.Inst.AutoSave(); // 은신처면 저장
    }

    // useTime초 동안 집중 타이머 UI를 표시하고, 완료 시 onComplete 호출
    // 도중에 IsFocusing이 false가 되면 취소 — 타이머 중 취소면 onCancel에 진행 비율(0~1)
    private IEnumerator C_Focus(EFocusType focusType, int subType, float useTime, System.Action onComplete = null, System.Action<float> onCancel = null)
    {
        if (IsFocusing) yield break; // 이미 집중 중이면 취소

        IsFocusing = true;
        FocusType = focusType;
        FocusSubType = subType;

        if (IsAttack) OnAttackEnd(); // 공격 중이면 먼저 종료
        yield return StartCoroutine(C_HolsterForFocus());
        if (!IsFocusing) // 넣는 도중 취소
        {
            if (CancelRestoreWeapons) RestoreFocusWeapons(); // 좌클릭 취소면 무기 다시 듦
            else                      ClearFocusWeapons();
            CancelRestoreWeapons = false;
            yield break;
        }

        Animator.UpdateFocus();

        // 집중 타이머 UI 생성
        UI_FocusTimer focusTimer = Mgr_UI.Inst.ShowFocusTimer(useTime);

        float elapsed = 0f;
        while (elapsed < useTime)
        {
            if (!IsFocusing)                           // 외부에서 집중 취소 → UI 삭제 후 중단
            {
                Mgr_UI.Inst.HideFocusTimer();
                Animator.UpdateFocus();
                if (CancelRestoreWeapons) RestoreFocusWeapons(); // 좌클릭 취소면 무기 다시 듦
                else                      ClearFocusWeapons();
                CancelRestoreWeapons = false;
                onCancel?.Invoke(useTime > 0f ? elapsed / useTime : 0f); // 진행한 만큼
                yield break;
            }
            elapsed += Time.deltaTime;
            if (focusTimer != null) focusTimer.UpdateTimer(useTime - elapsed, useTime); // ?.는 삭제된 UI를 못 거름
            yield return null;
        }
        Mgr_UI.Inst.HideFocusTimer();
        IsFocusing = false;
        Animator.UpdateFocus();
        onComplete?.Invoke();
        RestoreFocusWeapons();
    }

    // 사용 전 무기를 기억하고 양손 무기 넣기 — 넣기 애니메이션이 끝날 때까지 대기
    private IEnumerator C_HolsterForFocus()
    {
        FocusWeapon_R = WantedWeapon_R;
        FocusWeapon_L = WantedWeapon_L;
        IsDrawn_R = false;
        IsDrawn_L = false;
        IsDrawn_Back = false;
        IsDrawn_Throwable = false;

        if (CurrentWeapon_R != null || CurrentWeapon_L != null)
        {
            WeaponSlotUpdate();

            float elapsed = 0f;
            bool isStarted = false; // 넣기 애니메이션이 시작됐는지
            while (IsFocusing && elapsed < FocusHolsterTimeout)
            {
                bool isPlaying = Animator.IsHolsterPlaying();
                if (isStarted && !isPlaying) break; // 넣기 애니메이션 끝
                isStarted |= isPlaying;

                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        ReturnUnwantedWeapons();
    }

    // 사용 전 무기가 같은 칸에 있으면 다시 꺼내기
    private void RestoreFocusWeapons()
    {
        IsDrawn_R    = FocusWeapon_R != null && FocusWeapon_R == InventoryComp.Weapon_Hip_R;
        IsDrawn_Back = FocusWeapon_R != null && FocusWeapon_R == InventoryComp.Weapon_Back;
        IsDrawn_Throwable = FocusWeapon_R != null && FocusWeapon_R == InventoryComp.Weapon_Throwable;
        IsDrawn_L    = FocusWeapon_L != null && FocusWeapon_L == InventoryComp.Weapon_Hip_L;
        ClearFocusWeapons();
        WeaponSlotUpdate();
    }

    private void ClearFocusWeapons()
    {
        FocusWeapon_R = null;
        FocusWeapon_L = null;
    }

    #endregion



    #region 공격 ---------------------------------------

    [Header("콤보")]
    [Tooltip("현재 콤보 단계 (0 = 미공격, 1 = 첫 번째, 2 = 두 번째 ...)")]
    public int  ComboCount = 0; // 현재 콤보 단계 (0 = 미공격, 1 = 첫 번째, 2 = 두 번째 ...)
    [Tooltip("공격 중 여부")]
    public bool IsAttack = false; // 콤보 입력 윈도우가 열려있는지
    [Tooltip("다음 콤보 예약 여부")]
    public bool NextCombo = false; // 다음 콤보가 예약됐는지

    private EquipItem_Weapon AttackWeapon; // 지금 휘두르는 손의 무기

    // 공격 입력 — Mgr_PlayerController에서 호출
    public void Attack()
    {
        if (IsFocusing && FocusType == EFocusType.Food) { CancelRestoreWeapons = true; IsFocusing = false; return; } // 먹기 · 마시기 중이면 취소 (무기 다시 듦)
        if (IsFocusing) return; // 아이템 사용 중 입력 막기
        if (CurrentWeapon_R != null && CurrentWeapon_R.ItemData is Item_Throwable) { Throw.TryThrow(); return; } // 오른손 던지는 아이템 — 던지기 (앉아서도 가능)
        if (CurrentWeapon == null) return;

        if (IsAttack == false)
        {
            // 공격 중이 아님 → 첫 번째 공격 시작
            if (HasPendingWeapon) return; // 꺼내기 · 넣기 중에는 공격 불가
            if (Stamina.Current < StaminaAttackCost) return; // 스태미나 부족 — 공격 불가

            bool isOneHand = IsOneHandMelee(CurrentWeapon);

            int startCombo = isOneHand && CurrentWeapon_R == null ? 2 : 1; // 왼손 무기만 있으면 L 공격부터
            if (!PlayComboAttack(startCombo)) return; // 공격 애니메이션 없음 — 공격 상태 · 스태미나 유지

            IsAttack = true;
            ComboCount = startCombo;
            AttackWeapon = CurrentWeapon;
            Stamina.Add(-StaminaAttackCost); // 공격 스태미나 소모
        }
        else
        {
            // 콤보 윈도우 안에서 입력 → 다음 콤보 예약
            NextCombo = true;
        }
        // CanCombo == false 인 동안의 입력은 무시
    }

    // 콤보 단계의 공격 재생 — 1 = 오른손 무기 종류의 R, 2 = 왼손 무기 종류의 L
    private bool PlayComboAttack(int combo)
    {
        if (combo > 2) return false;

        EquipItem_Weapon weapon = combo == 1 ? CurrentWeapon : CurrentWeapon_L;
        if (weapon == null) return false;
        return Animator.PlayAttack(weapon.WeaponData, combo == 1 ? "R" : "L");
    }

    // 나이프 · 한손 둔기인지
    private bool IsOneHandMelee(EquipItem_Weapon weapon)
    {
        return weapon != null && weapon.WeaponData is Item_Weapon_Melee melee
            && (melee.WeaponMeleeType == EWeaponMeleeType.Knife || melee.WeaponMeleeType == EWeaponMeleeType.Blunt_Weapon);
    }
    #endregion



    #region 애니메이션 이벤트 ---------------------------------------

    // 공격 애니메이션 중간 프레임 이벤트로 호출
    // → 콤보 입력 윈도우를 열고, 이미 예약된 콤보가 있으면 즉시 다음 공격 실행
    // → 예약된 콤보가 없으면 공격 종료
    public void OnAttackCombo()
    {
        // 다음 콤보 예약이 없으면 공격 종료
        if (NextCombo == false)
        {
            OnAttackEnd();
            return;
        }

        // Attack()에서 미리 예약한 콤보 → 즉시 다음 공격
        NextCombo = false;

        if (Stamina.Current < StaminaAttackCost) { OnAttackEnd(); return; } // 스태미나 부족 — 콤보 종료

        bool isOneHand = IsOneHandMelee(CurrentWeapon);
        if (isOneHand && (ComboCount != 1 || !IsOneHandMelee(CurrentWeapon_L))) { OnAttackEnd(); return; } // 한손 콤보는 왼손 무기가 있을 때 R → L만

        ComboCount++;
        if (!PlayComboAttack(ComboCount))
            OnAttackEnd(); // 다음 콤보 애니메이션이 없으면 (마지막 콤보) 공격 종료
        else
        {
            (AttackWeapon as EquipItem_Weapon_Melee)?.OnCollider(false); // 이전 공격 히트박스 끄기
            AttackWeapon = isOneHand ? CurrentWeapon_L : CurrentWeapon;
            Stamina.Add(-StaminaAttackCost); // 다음 콤보가 실제로 나갔을 때만 소모
        }
    }

    // 공격 종료 — OnAttackCombo(콤보가 이어지지 않음) · OnGrabbed(잡혀서 공격 취소)에서 호출
    // → 콤보 초기화 + 상체 대기 자세로
    public void OnAttackEnd()
    {
        ComboCount = 0;
        IsAttack = false;
        NextCombo  = false;
        (AttackWeapon as EquipItem_Weapon_Melee)?.OnCollider(false); // 취소돼도 히트박스 끄기
        AttackWeapon = null;
        Animator.PlayUpperPose();
    }

    // 애니메이션 이벤트 — "true": 히트박스 활성화 / "false": 히트박스 비활성화
    public void OnCollider(string value) => (AttackWeapon as EquipItem_Weapon_Melee)?.OnCollider(value == "true");


    // HolsterWeapon 애니메이션 끝 프레임 이벤트로 호출
    // → 넣기로 한 무기를 소켓으로 복귀 후 꺼낼 무기 확인
    public void OnHolsterEnd()
    {
        // 손에 있던 무기를 원래 소켓으로 복귀
        ReturnUnwantedWeapons();

        // 꺼낼 무기가 남아 있으면 꺼내기
        if (HasWeaponToTake()) WeaponSlotUpdate();
    }

    // Draw_OneHand 이벤트 — 손이 허리에 닿는 순간 무기를 손 ↔ 허리로 이동 (정재생 · 역재생 모두 호출)
    public void OnHandWeaponSwap(string hand)
    {
        bool isLeft = hand == "L";
        EquipItem_Weapon current = isLeft ? CurrentWeapon_L : CurrentWeapon_R;
        EquipItem_Weapon wanted  = isLeft ? WantedWeapon_L : WantedWeapon_R;

        if (current != null && current != wanted) // 넣기
        {
            ReturnToHolster(current);
            if (isLeft) CurrentWeapon_L = null;
            else        CurrentWeapon_R = null;
            if (IsAttack && current == AttackWeapon) OnAttackEnd();
            ApplyHeldWeapon();
        }
        else if (current == null && wanted != null && IsOneHandWeapon(wanted)) // 꺼내기
        {
            if (isLeft) CurrentWeapon_L = wanted;
            else        CurrentWeapon_R = wanted;
            wanted.AttachToHand(isLeft ? MeshComp.HandSocket_L : MeshComp.HandSocket_R, isLeft);
            ApplyHeldWeapon();
        }

        if (HasPendingWeapon) WeaponSlotUpdate(); // 다른 손의 무기가 남아 있으면 이어서
    }

    // 애니메이션 이벤트로 호출 — "true" 무기를 손으로 이동 + 애니메이터 파라미터 갱신 / "false" 홀스터로 복귀
    public void TakeWeapon(string attach)
    {
        ReturnUnwantedWeapons(); // 넣기 이벤트가 건너뛰어져도 상태에 맞춤
        if (attach != "true" || !HasWeaponToTake()) return;

        if (CurrentWeapon_R == null && WantedWeapon_R != null)
        {
            CurrentWeapon_R = WantedWeapon_R; // 오른쪽 허리 · 등 무기는 오른손
            CurrentWeapon_R.AttachToHand(MeshComp.HandSocket_R, false);
        }
        if (CurrentWeapon_L == null && WantedWeapon_L != null)
        {
            CurrentWeapon_L = WantedWeapon_L; // 왼쪽 허리 무기는 왼손
            CurrentWeapon_L.AttachToHand(MeshComp.HandSocket_L, true);
        }

        ApplyHeldWeapon();
    }


    #endregion 애니메이션 이벤트 ------------------------------------
}
