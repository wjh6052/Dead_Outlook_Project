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
    #endregion

    #region 내부 상태
    private Animator Anim;
    private float    SmoothedSpeed;
    #endregion

    #region 파라미터 해시
    private int HashSpeed;
    private int HashAttack;
    private int HashHit;
    private int HashDeath;
    private int HashPushed;
    #endregion


    private void Awake()
    {
        Anim = GetComponentInChildren<Animator>(); // Animator는 자식 모델에 있음

        HashSpeed  = Animator.StringToHash("Speed");
        HashAttack = Animator.StringToHash("Attack");
        HashHit    = Animator.StringToHash("Hit");
        HashDeath  = Animator.StringToHash("Death");
        HashPushed = Animator.StringToHash("Pushed");
    }


    // AIZombieController.Update에서 매 프레임 호출
    public void UpdateState(EZombieState state, ESpeedType speedType)
    {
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
    public void PlayHit() => Anim.SetTrigger(HashHit);

    // 사망 트리거 — Character_Zombie.OnDeath에서 호출
    public void PlayDeath() => Anim.SetTrigger(HashDeath);

    // 밀려남 트리거 — Character_Player.OnPush에서 호출
    public void PlayPushed() => Anim.SetTrigger(HashPushed);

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
        Anim.Update(0f); // 기본 자세 즉시 반영
        SmoothedSpeed = 0f;
    }

    // 이동 상태로 복귀 — 암살 취소 시 (Character_Zombie.OnAssassinateCanceled에서 호출)
    public void PlayMove() => Anim.CrossFadeInFixedTime("Move Tree", AssassinateFade);
}
