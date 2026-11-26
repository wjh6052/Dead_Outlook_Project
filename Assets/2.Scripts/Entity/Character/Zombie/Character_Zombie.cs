using UnityEngine;

// 좀비 캐릭터 베이스 클래스
// - IDamageable 구현 · HP/공격력 스텟 · 사망 처리
public class Character_Zombie : MonoBehaviour, IDamageable
{
    #region 스텟
    [Header("스텟")]
    [Tooltip("체력 (Max = 최대 체력, Current = 현재 체력)")]
    public FStat HP = new FStat { Max = 100f };
    [field: SerializeField] public float AttackDamage { get; private set; } = 10f;

    [Header("이동")]
    [field: SerializeField] public float WalkSpeed { get; private set; } = 1f; // 걷기 속도 (Alert · Chase)
    #endregion


    #region 컴포넌트
    public MeshComponent       MeshComp   { get; private set; }
    public ZombieAnimator      ZombieAnim { get; private set; }
    public AIZombieController  AICtrl     { get; private set; }
    public InventoryComponent_Zombie InventoryComp { get; private set; } // 좀비 인벤토리 (옷 · 가방 · 주머니)
    private Collider           Col;        // 몸 콜라이더 — 사망 시 비활성화 → 트리거로 → 끄고 시체 콜라이더로
    private ZombieCorpseCollider CorpseCol; // 시체 콜라이더 — 죽으면 누운 몸을 따라감 (뒤지기 레이저용)
    #endregion

    public bool IsAssassinated { get; private set; } // 암살당하는 중 · 암살로 죽음 — 일반 사망 동작 대신 암살 동작 유지

    private const string HPBarPath = "Prefab/WUI/PF_WUI_ZombieHP"; // 어드민 체력 바 프리팹 (Resources)

    private void Awake()
    {
        HP.Fill();
        MeshComp   = GetComponent<MeshComponent>();
        ZombieAnim = GetComponent<ZombieAnimator>();
        AICtrl     = GetComponent<AIZombieController>();
        InventoryComp = GetComponent<InventoryComponent_Zombie>();
        Col        = GetComponent<Collider>();
        CorpseCol  = GetComponent<ZombieCorpseCollider>();
    }

    private void Start()
    {
        // 어드민 — 머리 위 체력 바 (좀비 자식이라 같이 삭제)
        if (Mgr_Game.Inst != null && Mgr_Game.Inst.IsAdmin)
        {
            WUI_ZombieHP prefab = Resources.Load<WUI_ZombieHP>(HPBarPath);
            if (prefab != null) Instantiate(prefab, transform).Init(this);
            else                Debug.LogWarning($"[Character_Zombie] 체력 바 프리팹 없음 — Resources/{HPBarPath}");
        }
    }

    // IDamageable — 데미지를 받아 HP 감소, 0이 되면 사망 처리
    public void TakeDamage(float damage, GameObject attacker, GameObject attackerOwner)
    {
        if (HP.IsEmpty) return; // 이미 사망 — 데미지 · 피격 · 사망 처리 모두 무시

        HP.Add(-damage);
        Debug.Log($"[{name}] {attacker.name}에게 {damage} 데미지 — 남은 HP: {HP.Current}/{HP.Max}");
        if (HP.IsEmpty) OnDeath();
        else          OnHit(attacker);
    }

    // 피격 처리
    private void OnHit(GameObject attacker)
    {
        ZombieAnim.PlayHit();
        AICtrl.OnHit(attacker);
    }

    

    // 사망 처리
    private void OnDeath()
    {
        Debug.Log($"좀비 사망");
        if (!IsAssassinated) ZombieAnim.PlayDeath(); // 암살이면 암살당하는 동작이 쓰러짐까지 재생
        AICtrl.OnDeath();
        Col.isTrigger = true; // 시체가 길을 막지 않도록 콜라이더 비활성화 → 트리거로 (뒤지기 레이저는 맞음)
        if (CorpseCol != null)
        {
            Col.enabled = false;        // 서 있던 자리의 캡슐은 끔 — 빈자리에서 레이저를 가로막지 않도록
            CorpseCol.SetCorpse(true);  // 누운 몸을 따라가는 시체 콜라이더로 뒤지기
        }
    }

    // 부활 — 체력 채우기 · 암살 표시 해제 · 콜라이더 되돌리기 · 애니메이터 초기화 (AIZombieController_Dummy에서 호출)
    public void Revive()
    {
        HP.Fill();
        IsAssassinated = false;
        Col.isTrigger  = false;
        Col.enabled    = true;                   // 서 있는 몸 콜라이더 다시 켬
        if (CorpseCol != null) CorpseCol.SetCorpse(false); // 시체 콜라이더 끔
        ZombieAnim.ResetPose();
    }

    // 암살당함 — AI를 멈추고 암살당하는 동작 재생 (Character_Player.Assassinate에서 호출, 죽음은 베기 이벤트에서)
    public void OnAssassinated(EWeaponMeleeType weaponType)
    {
        IsAssassinated = true;
        Col.isTrigger  = true; // 암살 동작 중 플레이어를 밀지 않도록 (죽으면 그대로 시체 콜라이더)
        AICtrl.OnAssassinated();
        ZombieAnim.PlayAssassinated(weaponType);
    }

    // 암살 취소 — 베기 전에 플레이어가 잡히거나 죽음, 다시 움직이며 플레이어를 알아챔 (Character_Player.C_Assassinate에서 호출)
    public void OnAssassinateCanceled(GameObject attacker)
    {
        IsAssassinated = false;
        Col.isTrigger  = false; // 다시 단단한 몸
        ZombieAnim.PlayMove();
        AICtrl.OnAssassinateCanceled(attacker);
    }

    // 대상 위치를 향해 즉시 회전 — 높이 차이는 무시하고 수평으로만 회전
    public void LookAt(Vector3 targetPosition)
    {
        Vector3 dir = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        if (dir.sqrMagnitude < 0.0001f) return; // 같은 위치면 방향을 정할 수 없음

        transform.rotation = Quaternion.LookRotation(dir);
    }

    // 루트 모션 적용 — Apply Root Motion과 같은 계산으로 좀비(부모)를 이동 · 회전
    // 모델의 ZombieAnimationEvents.OnAnimatorMove에서 호출
    public void ApplyRootMotion(Vector3 deltaPosition, Quaternion deltaRotation)
    {
        transform.position += deltaPosition;
        transform.rotation *= deltaRotation;
    }


    #region 애니메이션 이벤트

    // 공격 종료 — 애니메이션 이벤트로 호출
    public void EndAttack()
    {
        AICtrl.OnEndAttack();
    }

    // 물기 — Zombie_Bite 애니메이션 이벤트로 호출 (이빨이 닿는 프레임)
    public void OnBite()
    {
        if (AICtrl.Target == null) return; // 물 대상 없음

        AICtrl.Target.TakeDamage(AttackDamage, gameObject, gameObject); // 공격력만큼 플레이어에게 데미지
    }

    #endregion
}
