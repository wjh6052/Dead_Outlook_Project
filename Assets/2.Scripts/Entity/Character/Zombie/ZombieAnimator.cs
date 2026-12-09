using UnityEngine;

// 좀비 애니메이터 컨트롤러
// - EZombieState에 따라 Speed 파라미터 갱신
// - 공격·피격·사망 트리거 제공
public class ZombieAnimator : MonoBehaviour
{
    #region 설정
    [Tooltip("Speed 파라미터 보간 시간 (초) — 값이 클수록 이동↔대기 전환이 부드러워짐")]
    [SerializeField] private float MoveDampTime = 0.15f;
    private const float AssassinateFade = 0.25f; // 암살당하는 동작으로 바뀌는 시간 — 플레이어와 같은 값 (PlayerAnimator)
    public const string DeathStateName = "ZombieFemale_Death01"; // 일반 사망 상태 이름 (Death 트리거로 가는 상태)
    private const int IdleTypeCount = 5; // 대기 모양 수 — AC_Zombie Idle Tree 자식 수
    private const int WalkTypeCount = 6; // 걷기 모양 수 — AC_Zombie Walk Tree 자식 수
    private static readonly string[] DeathStateNames = { DeathStateName, "ZombieFemale_Death02", "ZombieFemale_Death03" }; // 사망 상태 이름 — 순서 = DeathType
    #endregion

    #region 내부 상태
    private Animator Anim;
    private float    SmoothedSpeed;
    private float    IdleType; // 이 좀비의 대기 모양 (Idle Tree 번호)
    private float    WalkType; // 이 좀비의 걷기 모양 (Walk Tree 번호)
    public string    DeathState { get; private set; } // 이번 사망 상태 이름 — PlayDeath에서 고름
    #endregion

    #region 파라미터 해시
    private int HashSpeed;
    private int HashAttack;
    private int HashHit;
    private int HashDeath;
    private int HashPushed;
    private int HashIdleType;
    private int HashWalkType;
    private int HashHitType;
    private int HashDeathType;
    private int HashBreakDoor;
    #endregion


    private void Awake()
    {
        Anim = GetComponentInChildren<Animator>(); // Animator는 자식 모델에 있음

        HashSpeed  = Animator.StringToHash("Speed");
        HashAttack = Animator.StringToHash("Attack");
        HashHit    = Animator.StringToHash("Hit");
        HashDeath  = Animator.StringToHash("Death");
        HashPushed = Animator.StringToHash("Pushed");
        HashIdleType  = Animator.StringToHash("IdleType");
        HashWalkType  = Animator.StringToHash("WalkType");
        HashHitType   = Animator.StringToHash("HitType");
        HashDeathType = Animator.StringToHash("DeathType");
        HashBreakDoor = Animator.StringToHash("BreakDoor");

        IdleType = Random.Range(0, IdleTypeCount); // 좀비마다 대기 · 걷기 모양을 무작위로
        WalkType = Random.Range(0, WalkTypeCount);
    }

    private void Start()
    {
        ApplyMoveType();
    }


    // AIZombieController.Update에서 매 프레임 호출
    public void UpdateState(EZombieState state, ESpeedType speedType)
    {
        if (!Anim.enabled) return; // 래그돌 — 애니메이터 꺼짐
        SmoothedSpeed = Mathf.MoveTowards(SmoothedSpeed, (float)speedType, Time.deltaTime / MoveDampTime);
        Anim.SetFloat(HashSpeed, SmoothedSpeed);
    }

    // 공격 트리거 — AIZombieController에서 공격 시 호출
    public void PlayAttack()
    {
        Anim.ResetTrigger(HashPushed); // 이전 공격 때 쓰이지 않고 남은 밀려남 트리거 제거 (물자마자 밀려나는 것 방지)
        Anim.SetTrigger(HashAttack);
    }

    // 피격 트리거 — Character_Zombie.TakeDamage에서 호출
    public void PlayHit(GameObject attacker)
    {
        Anim.SetInteger(HashHitType, GetHitType(attacker));
        Anim.SetTrigger(HashHit);
    }

    // 맞은 방향별 비틀거림 번호 — 앞에서 맞으면 뒤로, 뒤에서 맞으면 앞으로, 옆에서 맞으면 반대쪽으로 (AC_Zombie HitType)
    private int GetHitType(GameObject attacker)
    {
        if (attacker == null) return Random.Range(0, 2); // 방향 모름 — 뒤로

        Vector3 dir = transform.InverseTransformDirection(attacker.transform.position - transform.position);
        if (Mathf.Abs(dir.z) >= Mathf.Abs(dir.x))
            return dir.z >= 0f ? Random.Range(0, 2) : Random.Range(2, 4); // 앞 → 뒤로 01 · 02, 뒤 → 앞으로 01 · 02
        return dir.x >= 0f ? 4 : 5; // 오른쪽 → 왼쪽으로, 왼쪽 → 오른쪽으로
    }

    // 사망 트리거 — Character_Zombie.OnDeath에서 호출
    public void PlayDeath()
    {
        int deathType = Random.Range(0, DeathStateNames.Length); // 사망 동작 무작위
        DeathState = DeathStateNames[deathType];
        Anim.SetInteger(HashDeathType, deathType);
        Anim.SetTrigger(HashDeath);
    }

    // 밀려남 트리거 — Character_Player.OnPush에서 호출
    public void PlayPushed() => Anim.SetTrigger(HashPushed);

    // 문 두드리기 켜고 끄기 — AIZombieController.ChangeState에서 호출
    public void SetBreakDoor(bool isOn) => Anim.SetBool(HashBreakDoor, isOn);

    // 암살당하는 동작 — Assassinated_{무기 종류}, 끝나면 누운 채 유지 (Character_Zombie.OnAssassinated에서 호출)
    public void PlayAssassinated(EWeaponMeleeType weaponType) => Anim.CrossFadeInFixedTime(GetAssassinatedStateName(weaponType), AssassinateFade);

    // 암살당하는 상태 이름 — Assassinated_{무기 종류}
    public static string GetAssassinatedStateName(EWeaponMeleeType weaponType) => $"Assassinated_{weaponType}";

    // 쓰러진 자세 바로 적용 — 그 동작의 마지막 프레임 (Character_Zombie.LoadCorpse에서 호출), 상태가 없으면 일반 사망
    public void PlayDeadPose(string stateName)
    {
        int hash = Animator.StringToHash(string.IsNullOrEmpty(stateName) ? DeathStateName : stateName);
        if (!Anim.HasState(0, hash)) hash = Animator.StringToHash(DeathStateName);

        Anim.Play(hash, 0, 1f);
        Anim.Update(0f); // 누운 자세 즉시 반영
    }

    // 애니메이터 처음 상태로 — 모든 상태 · 파라미터 초기화 (Character_Zombie.Revive에서 호출)
    public void ResetPose()
    {
        Anim.Rebind();
        ApplyMoveType(); // Rebind로 0이 된 대기 · 걷기 모양 되돌림
        Anim.Update(0f); // 기본 자세 즉시 반영
        SmoothedSpeed = 0f;
    }

    // 이 좀비의 대기 · 걷기 모양을 애니메이터에 넣음 (Start · ResetPose에서 호출)
    private void ApplyMoveType()
    {
        if (!Anim.enabled) return; // 래그돌 — 애니메이터 꺼짐 (부활 때 ResetPose에서 다시 넣음)
        Anim.SetFloat(HashIdleType, IdleType);
        Anim.SetFloat(HashWalkType, WalkType);
    }

    // 이동 상태로 복귀 — 암살 취소 시 (Character_Zombie.OnAssassinateCanceled에서 호출)
    public void PlayMove() => Anim.CrossFadeInFixedTime("Move Tree", AssassinateFade);
}
