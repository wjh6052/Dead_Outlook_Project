using UnityEngine;

// 좀비 성별 — 목소리가 달라짐
public enum EZombieGender
{
    Male,   // 남성
    Female, // 여성
}

// 좀비 나이대
public enum EZombieAge
{
    Young,  // 청년
    Middle, // 중년
    Old,    // 노년
}

// 좀비 캐릭터 베이스 클래스
// - IDamageable 구현 · HP/공격력 스텟 · 사망 처리
public class Character_Zombie : MonoBehaviour, IDamageable
{
    #region 스텟
    [Header("스텟")]
    [Tooltip("체력 (Max = 최대 체력, Current = 현재 체력)")]
    public FStat HP = new FStat { Max = 100f };
    [field: SerializeField] public float AttackDamage { get; private set; } = 10f;
    [field: Tooltip("힘겨루기 힘 — 초당 게이지를 밀어내는 양에 곱함 (PlayerStruggle)")]
    [field: SerializeField] public float Strength { get; private set; } = 1f;
    [field: Tooltip("문 부수는 힘 — 문을 두드리는 동안 초당 깎는 문 체력 (BreakableDoor)")]
    [field: SerializeField] public float DoorBreakPower { get; private set; } = 1f;

    [Header("이동")]
    [field: SerializeField] public float WalkSpeed { get; private set; } = 1f; // 걷기 속도 (Alert · Chase)

    [field: Header("종류")]
    [field: Tooltip("성별 — 목소리가 달라짐")]
    [field: SerializeField] public EZombieGender Gender { get; private set; } = EZombieGender.Male;
    [field: Tooltip("나이대 (나이대별 소리 파일이 생기면 목소리에 씀)")]
    [field: SerializeField] public EZombieAge    Age    { get; private set; } = EZombieAge.Young;

    [field: Header("시작")]
    [field: Tooltip("시작부터 시체 — 쓰러지는 동작 · 소리 없이 쓰러진 자세로 바로 눕힘 (맵에 미리 놓는 시체)")]
    [field: SerializeField] public bool StartDead { get; private set; }
    #endregion


    #region 컴포넌트
    public MeshComponent       MeshComp   { get; private set; }
    public ZombieAnimator      ZombieAnim { get; private set; }
    public AIZombieController  AICtrl     { get; private set; }
    public InventoryComponent_Zombie InventoryComp { get; private set; } // 좀비 인벤토리 (옷 · 가방 · 주머니)
    public ZombieVoice         Voice      { get; private set; } // 목소리
    private Collider          Col;        // 몸 콜라이더 — 사망 시 비활성화 → 트리거로 → 끄고 시체 콜라이더로
    private ZombieCorpseCollider CorpseCol; // 시체 콜라이더 — 죽으면 누운 몸을 따라감 (뒤지기 레이저용)
    public ZombieRagdoll       Ragdoll    { get; private set; } // 래그돌 — 사망 동작이 끝나면 물리로 쓰러짐 (없는 좀비도 있음)
    #endregion

    public bool IsAssassinated { get; private set; } // 암살당하는 중 · 암살로 죽음 — 일반 사망 동작 대신 암살 동작 유지

    [field: Header("저장")]
    [field: Tooltip("시체 저장용 ID — 씬에 놓으면 자동 발급")]
    [field: SerializeField] public string ZombieId { get; private set; } // 좀비 ID
    public void SetSpawnId(string id) { ZombieId = id; }
    public string ZoneId { get; private set; } // 소속 구역 ID — 구역 스폰 좀비만 (씬에 놓인 좀비는 비어 있음)
    public void SetZoneId(string id) { ZoneId = id; }
    public string DeathPose { get; private set; } // 쓰러진 동작 상태 이름 — 다시 불러올 때 마지막 프레임으로 눕힘
    public double DeathTime { get; private set; } // 죽은 게임 시각 (분)

    private const string HPBarPath = "Prefab/WUI/PF_WUI_ZombieHP"; // 어드민 체력 바 프리팹 (Resources)

    private void Awake()
    {
        HP.Fill();
        MeshComp   = GetComponent<MeshComponent>();
        ZombieAnim = GetComponent<ZombieAnimator>();
        AICtrl     = GetComponent<AIZombieController>();
        InventoryComp = GetComponent<InventoryComponent_Zombie>();
        Voice      = GetComponent<ZombieVoice>();
        Col       = GetComponent<Collider>();
        CorpseCol  = GetComponent<ZombieCorpseCollider>();
        Ragdoll    = GetComponent<ZombieRagdoll>();
    }

    private void Start()
    {
        // 어드민 — 머리 위 체력 바 (좀비 자식이라 같이 삭제)
        if (Mgr_Test.IsAdminOn)
        {
            WUI_ZombieHP prefab = Resources.Load<WUI_ZombieHP>(HPBarPath);
            if (prefab != null) Instantiate(prefab, transform).Init(this);
            else                Debug.LogWarning($"[Character_Zombie] 체력 바 프리팹 없음 — Resources/{HPBarPath}");
        }

        // 시작부터 시체 — 이미 저장된 시체로 불러왔으면 건너뜀
        if (StartDead && !HP.IsEmpty) LieDead(ZombieAnimator.DeathStateName, Mgr_Time.Inst != null ? Mgr_Time.Inst.TotalMinutes : 0.0);
    }

    // 시체 보관 기간이 지나면 지움 — 뒤지는 중이면 창을 닫은 뒤
    private void Update()
    {
        if (!HP.IsEmpty || DeathTime <= 0.0 || Mgr_Time.Inst == null) return; // 살아 있음 · 시각 없음

        if (Mgr_Time.Inst.TotalMinutes - DeathTime < Mgr_Map.Inst.CorpseKeepHours * 60.0) return;
        if (Mgr_PlayerController.Inst.OpenedZombie == InventoryComp) return; // 뒤지는 중

        MapController_Field field = Mgr_Map.Inst.CurrentMap as MapController_Field;
        if (field == null || !field.Zombies.Contains(this)) return; // 저장 대상이 아님 (부활 시험 좀비 등)

        field.RemoveZombie(this);
        field.NotifyCorpseRemoved(1);
    }

    // IDamageable — 데미지를 받아 HP 감소, 0이 되면 사망 처리
    public void TakeDamage(float damage, GameObject attacker, GameObject attackerOwner)
    {
        if (HP.IsEmpty) return; // 이미 사망 — 데미지 · 피격 · 사망 처리 모두 무시

        HP.Add(-damage);
        if (HP.IsEmpty) OnDeath();
        else          OnHit(attacker);
    }

    // 피격 처리
    private void OnHit(GameObject attacker)
    {
        ZombieAnim.PlayHit(attacker);
        AICtrl.OnHit(attacker);
        Voice.Play(EZombieVoiceType.Hit); // 피격 소리
    }

    // 맞은 지점 — point에서 가장 가까운 몸 표면 (래그돌 뼈 기준, 없으면 몸 콜라이더)
    public Vector3 GetHitPoint(Vector3 point)
    {
        if (Ragdoll != null) return Ragdoll.GetClosestSurfacePoint(point);
        return ColliderSurface.GetSurfacePoint(Col, point, out _);
    }

    

    // 사망 처리
    private void OnDeath()
    {
        //Debug.Log($"좀비 사망");
        if (!IsAssassinated) ZombieAnim.PlayDeath(); // 암살이면 암살당하는 동작이 쓰러짐까지 재생
        if (!IsAssassinated) DeathPose = ZombieAnim.DeathState; // 암살이면 OnAssassinated에서 정함
        DeathTime = Mgr_Time.Inst != null ? Mgr_Time.Inst.TotalMinutes : 0.0;
        AICtrl.OnDeath();
        Voice.Play(EZombieVoiceType.Death); // 사망 소리
        Col.isTrigger = true; // 시체가 길을 막지 않도록 콜라이더 비활성화 → 트리거로 (뒤지기 레이저는 맞음)
        if (CorpseCol != null)
        {
            Col.enabled = false;        // 서 있던 자리의 캡슐은 끔 — 빈자리에서 레이저를 가로막지 않도록
            CorpseCol.SetCorpse(true);  // 누운 몸을 따라가는 시체 콜라이더로 뒤지기
        }
        if (Ragdoll != null) Ragdoll.PlayAfterState(DeathPose); // 사망 · 암살 동작이 끝나면 래그돌
    }

    // 부활 — 체력 채우기 · 암살 표시 해제 · 콜라이더 되돌리기 · 애니메이터 초기화 (AIZombieController_Dummy에서 호출)
    public void Revive()
    {
        HP.Fill();
        IsAssassinated = false;
        DeathTime      = 0.0; // 다시 살아남 — 시체 기간 검사 안 함
        Col.isTrigger  = false;
        Col.enabled    = true;                   // 서 있는 몸 콜라이더 다시 켬
        if (CorpseCol != null) CorpseCol.SetCorpse(false); // 시체 콜라이더 끔
        if (Ragdoll != null) Ragdoll.SetRagdoll(false);    // 래그돌 끄고 애니메이터로
        ZombieAnim.ResetPose();
    }

    // 암살당함 — AI를 멈추고 암살당하는 동작 재생 (Character_Player.Assassinate에서 호출, 죽음은 베기 이벤트에서)
    public void OnAssassinated(EWeaponMeleeType weaponType)
    {
        IsAssassinated = true;
        DeathPose      = ZombieAnimator.GetAssassinatedStateName(weaponType); // 암살로 죽으면 이 동작으로 누움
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

    // 저장된 시체로 되돌리기 — 위치 · 방향 · 누운 자세 · 아이템, 사망 처리와 같은 콜라이더 (MapController_Field에서 맵 불러올 때)
    public void LoadCorpse(FZombieSave save)
    {
        transform.SetPositionAndRotation(save.Position, save.Rotation);
        LieDead(save.DeathPose, save.DeathTime > 0.0 ? save.DeathTime : Mgr_Time.Inst.TotalMinutes); // 시각 없는 예전 저장 — 지금 죽은 것으로
        if (Ragdoll != null) Ragdoll.ApplyPose(save.RagdollPose); // 저장된 래그돌 자세 — 없으면 동작 마지막 프레임 그대로
        InventoryComp.LoadCorpseItems(save.Equips);
    }

    // 쓰러진 시체로 바로 눕힘 — 쓰러지는 동작 · 사망 소리 없이 그 자세의 마지막 프레임 (LoadCorpse · 시작부터 시체)
    private void LieDead(string deathPose, double deathTime)
    {
        HP.Add(-HP.Current); // 체력 0 — AI는 사망 상태 유지, 데미지 무시
        DeathPose = deathPose;
        DeathTime = deathTime;

        AICtrl.OnDeath();
        Col.isTrigger = true;
        if (CorpseCol != null)
        {
            Col.enabled = false;
            CorpseCol.SetCorpse(true);
        }
        ZombieAnim.PlayDeadPose(DeathPose);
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
        transform.position  = AICtrl.MoveByRootMotion(transform.position + deltaPosition); // NavMesh 안으로 제한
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
        // if (!AICtrl.Target.Struggle.IsLosing) return; // 힘겨루기에서 버티는 중 — 데미지 없음

        // AICtrl.Target.TakeDamage(AttackDamage, gameObject, gameObject); // 공격력만큼 플레이어에게 데미지
        Voice.Play(EZombieVoiceType.Bite); // 물기 소리
        AICtrl.Target.Struggle.OnBite(this); // 물림 횟수 · 합계 데미지는 PlayerStruggle에서
    }

    // 쓰러짐 — 사망 · 암살당하는 동작 애니메이션 이벤트로 호출 (몸이 바닥에 닿는 프레임)
    public void OnBodyFall()
    {
        if (Mgr_Game.Inst == null || Mgr_Game.Inst.GameState != EGameState.Play) return; // 로딩 중 (시체로 불러오기 등) — 소리 없음

        Mgr_Sound.Inst.PlayAt(ESoundType.BodyFall, transform.position);
    }

    // 문 두드림 — 문 두드리는 동작 애니메이션 이벤트로 호출 (손이 문에 닿는 프레임)
    public void OnDoorHit()
    {
        AICtrl.OnDoorHit();
    }

    #endregion



#if UNITY_EDITOR
    // ZombieId 자동 입력 — 에디터에서 바뀔 때마다 확인
    private void OnValidate()
    {
        SetZombieId();
    }

    // ZombieId 정하기 — 씬 파일 안의 오브젝트 번호 사용 (복사하면 새 번호, 프리팹 원본 제외)
    private void SetZombieId()
    {
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // 프리팹 원본은 제외
        if (!gameObject.scene.IsValid()) return;                         // 씬에 없음

        UnityEditor.GlobalObjectId gid = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if (gid.targetObjectId == 0) return; // 한 번도 저장 안 된 새 씬

        // 프리팹 인스턴스는 인스턴스 번호까지 붙임 (같은 프리팹끼리 겹치지 않게)
        string id = gid.targetPrefabId == 0 ? $"Zombie_{gid.targetObjectId}" : $"Zombie_{gid.targetPrefabId}_{gid.targetObjectId}";
        if (ZombieId == id) return;

        ZombieId = id;
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this); // 프리팹 인스턴스면 덮어쓴 값으로 기록
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
    }
#endif
}
