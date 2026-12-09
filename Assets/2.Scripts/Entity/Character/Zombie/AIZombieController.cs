using UnityEngine;
using UnityEngine.AI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum EZombieState
{
    Idle,   // 대기 (플레이어 미감지)
    Alert,  // 경계 (소리 감지 시 해당 방향으로 이동)
    Chase,  // 추격
    Attack, // 공격
    Hit,    // 피격 (행동 중단)
    Death,  // 사망
    Assassinated, // 암살당하는 중 (행동 중단 · 루트 모션으로 이동)
    BreakDoor,    // 문 부수기 (추격 · 놓친 플레이어를 찾는 중 닫힌 문에 막힘)
}

// 좀비 AI 컨트롤러
// - NavMeshAgent 기반 이동 · 상태 머신 · 시각/소음 감지 · 추격 · 공격
public class AIZombieController : MonoBehaviour, INoiseListener
{
    [Header("상태")]
    [SerializeField] private EZombieState State = EZombieState.Idle;

    [Header("시각 감지")]
    [SerializeField] private bool   UseVisualDetection = true; // true면 시각 감지 활성화
    [SerializeField] private float  ContactRange       = 10f;  // 감지 거리
    [SerializeField] private float  ContactAngle       = 120f; // 감지 각도
    [SerializeField] private FTimer Contact_Timer;             // 컨택 타이머 (Max = 컨택까지 필요한 시야 유지 시간)
    [SerializeField] private FTimer Forget_Timer;              // 망각 타이머 (Max = 시야를 잃었을 때 잊기까지 시간)

    [Header("경계")]
    [SerializeField] private FTimer Alert_Timer; // 경계 타이머 (Max = 경계 상태 유지 시간)

    [Header("피격")]
    [SerializeField] private FTimer Hit_Timer; // 피격 경직 타이머 (Max = 맞은 뒤 행동하지 못하는 시간)

    [Header("공격")]
    [SerializeField] private float  AttackRange  = 1.5f; // 공격 거리
    [SerializeField] private FTimer Attack_Timer;         // 공격 쿨다운 타이머

    [Header("문 부수기")]
    [Tooltip("앞을 막은 닫힌 문을 찾는 거리 (m) — 다음 경로 지점 방향")]
    [SerializeField] private float DoorCheckRange = 0.6f;
    [Tooltip("문을 두드릴 때 문짝 앞에 서는 거리 (m) — 손이 닿는 거리")]
    [SerializeField] private float DoorAttackDistance = 0.35f;

    // 런타임 상태
    [Header("탐지된 타겟")]
    [field: SerializeField] public Character_Player Target { get; private set; } // 시각으로 감지한 플레이어 (null = 미감지)


    private Vector3          AlertPoint;       // 경계 상태에서 확인하러 갈 위치 (소음 발생 위치 · 마지막으로 본 플레이어 위치)
    private Vector3          LastSeenPosition; // 마지막으로 본 플레이어 위치
    private ESpeedType       SpeedType;    // 현재 이동 속도 타입 (ChangeState에서 갱신)
    private bool             IsHit;        // 피격 이벤트 발생 여부
    private bool             IsAttacking;  // 공격 애니메이션 진행 중 여부
    private bool             WasAgentEnabled; // 암살 전 NavMeshAgent가 켜져 있었는지 — 취소 시 되돌림
    private BreakableDoor    TargetDoor;   // 부수는 중인 문 (null = 없음)
    private bool             IsSearching;  // 놓친 플레이어를 찾으러 마지막 위치로 가는 중 — 이때는 문을 부숨 (소리 확인은 안 부숨)


    // 컴포넌트
    private Character_Zombie Zombie;
    private NavMeshAgent     Agent;



    private void Awake()
    {
        Zombie = GetComponent<Character_Zombie>();
        Agent  = GetComponent<NavMeshAgent>();
        Agent.stoppingDistance = AttackRange;
        Agent.updatePosition   = false; // 위치는 루트 모션이 정함 — 에이전트는 길 찾기 · 방향만 (MoveByRootMotion)

        Alert_Timer.Current = Alert_Timer.Max; // 시작 시 경계 타이머를 만료 상태로 초기화
    }

    protected virtual void Update()
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play) return; // 로딩 중 — 대기

        // 시각 감지
        UpdateVisualDetection();
        
        // 상태 설정
        UpdateState();
        
        // 상태별 행동 함수 호출
        switch (State)
        {
            case EZombieState.Idle:   UpdateIdle();   break;
            case EZombieState.Alert:  UpdateAlert();  break;
            case EZombieState.Chase:  UpdateChase();  break;
            case EZombieState.Attack: UpdateAttack(); break;
            case EZombieState.Hit:    UpdateHit();    break;
            case EZombieState.BreakDoor: UpdateBreakDoor(); break;
        }
        
        // 매 프레임 현재 상태를 애니메이터에 반영 (SpeedType은 ChangeState에서 갱신)
        bool isMoving = Agent.isActiveAndEnabled && Agent.isOnNavMesh && Agent.desiredVelocity.sqrMagnitude > 0.01f; // 도착 · 경로 없음이면 제자리 — 루트 모션이 지나쳐 걷지 않게
        Zombie.ZombieAnim.UpdateState(State, isMoving ? SpeedType : ESpeedType.Idle);
    }


    // 감지 결과에 따라 상태 전환
    private void UpdateState()
    {
        if (State == EZombieState.Assassinated) return; // 암살당하는 중 — 취소 · 사망까지 유지

        // 체력이 0 이하면 사망 상태로 전환
        if (Zombie.HP.IsEmpty)
            ChangeState(EZombieState.Death);
        // 피격 이벤트 발생 시 Hit 상태로 전환
        else if (IsHit)
        {
            ChangeState(EZombieState.Hit);
        }
        // 공격 중이거나 플레이어가 공격 범위 안에 있으면 Attack 상태 유지
        else if (IsAttacking || (Target != null && Vector3.Distance(transform.position, Target.transform.position) <= AttackRange))
            ChangeState(EZombieState.Attack);

        // 부술 문이 있으면 문 부수기
        else if (TargetDoor != null)
            ChangeState(EZombieState.BreakDoor);

        // Target이 있으면 추격
        else if (Target != null)
            ChangeState(EZombieState.Chase);

        // Target이 없고 Alert 타이머가 남아있으면 경계
        else if (Target == null && !Alert_Timer.IsReached)
            ChangeState(EZombieState.Alert);

        // 그 외에는 대기
        else
            ChangeState(EZombieState.Idle);
    }


    private void ChangeState(EZombieState newState)
    {
        if (State == newState) return;
        if (State == EZombieState.BreakDoor) Zombie.ZombieAnim.SetBreakDoor(false); // 문 두드리기 끝
        State = newState;
        switch (newState)
        {
            case EZombieState.Idle:
                SetSpeedType(ESpeedType.Idle); // 정지
                break;

            case EZombieState.Alert:
                SetSpeedType(ESpeedType.Walk); // 걷기
                Alert_Timer.Reset();           // 경계 타이머 초기화
                break;

            case EZombieState.Chase:
                SetSpeedType(ESpeedType.Walk); // 걷기
                Alert_Timer.Reset();           // 경계 타이머 초기화
                break;

            case EZombieState.Attack:
                SetSpeedType(ESpeedType.Idle);           // 공격 중 정지
                Attack_Timer.Current = Attack_Timer.Max; // 진입 즉시 첫 공격
                break;

            case EZombieState.Hit:
                SetSpeedType(ESpeedType.Idle); // 피격 중 정지
                break;

            case EZombieState.Death:
                SetSpeedType(ESpeedType.Idle); // 사망 시 정지
                Agent.enabled = false;         // NavMeshAgent 비활성화
                break;

            case EZombieState.Assassinated:
                SetSpeedType(ESpeedType.Idle); // 정지
                Agent.enabled = false;         // 루트 모션으로 움직이도록 NavMeshAgent 비활성화
                IsAttacking   = false;
                break;

            case EZombieState.BreakDoor:
                SetSpeedType(ESpeedType.Idle); // 문 앞에 정지
                Vector3 doorNormal = TargetDoor.transform.forward;
                float   doorSide   = Vector3.Dot(transform.position - TargetDoor.transform.position, doorNormal); // 문짝 평면에서 떨어진 거리 (+ = 앞쪽)
                Vector3 standPos   = transform.position - doorNormal * (doorSide - Mathf.Sign(doorSide) * DoorAttackDistance);
                if (Agent.enabled && Agent.Warp(standPos)) transform.position = Agent.nextPosition; // 손이 닿는 거리에 맞춰 섬 (에이전트는 위치를 옮기지 않음)
                Zombie.LookAt(standPos - doorNormal * doorSide); // 문을 봄
                Zombie.ZombieAnim.SetBreakDoor(true);           // 문 두드리기
                break;
        }
    }


    // SpeedType 변경 + Agent 속도 동기화
    private void SetSpeedType(ESpeedType speedType)
    {
        SpeedType = speedType;
        Agent.speed = speedType switch
        {
            ESpeedType.Walk => Zombie.WalkSpeed,
            _ => 0f,
        };

        // Idle이면 이동 중단 (꺼진 Agent는 경로 초기화 불가 — 더미 · 암살 후 사망)
        if (speedType == ESpeedType.Idle && Agent.isActiveAndEnabled && Agent.isOnNavMesh) // NavMesh가 없는 맵(은신처 시체 등) — 경로 초기화 생략
        {
            Agent.ResetPath();
            Agent.velocity = Vector3.zero;
        }
    }

    // 루트 모션 위치를 NavMesh 안으로 제한하고 에이전트 위치도 맞춤 (Character_Zombie.ApplyRootMotion에서 호출)
    public Vector3 MoveByRootMotion(Vector3 position)
    {
        if (!Agent.isActiveAndEnabled || !Agent.isOnNavMesh) return position; // 에이전트 꺼짐(암살 · 사망) · NavMesh 없음 — 루트 모션 그대로

        Agent.nextPosition = position;
        return Agent.nextPosition;
    }


    #region 시각 감지
    // 플레이어가 시야에 들어오면 Target에 저장, 잊으면 null
    private void UpdateVisualDetection()
    {
        if (!UseVisualDetection)        return;
        if (State == EZombieState.Death) return;

        Character_Player player = GetPlayerInSight();
        if (player != null)
        {
            // 시야 안 — 컨택 타이머 누적, 망각 타이머 리셋
            Contact_Timer.Tick();
            Forget_Timer.Reset();

            // 컨택 타이머 완료 시 플레이어 저장
            if (Contact_Timer.IsReached)
            {
                if (Target == null) Zombie.Voice.Play(EZombieVoiceType.Chase); // 처음 발견한 순간에만 추격 소리
                Target           = player;
                LastSeenPosition = player.transform.position; // 보이는 동안 위치 기록
            }
        }
        else if (Contact_Timer.IsReached)
        {
            // 컨택 상태에서 시야를 잃음 — 망각 타이머 누적
            if (State != EZombieState.BreakDoor) Forget_Timer.Tick(); // 문을 부수는 동안은 잊지 않음
            if (Forget_Timer.IsReached)
            {
                // 망각 시간 초과 → 플레이어를 잊음
                Target = null;
                AlertPoint = LastSeenPosition; // 마지막으로 본 위치를 확인하러 감 (경계 상태)
                IsSearching = true;            // 놓친 플레이어 찾기 — 막은 문은 부숨
                Contact_Timer.Reset();
                Forget_Timer.Reset();
            }
        }
        else
        {
            // 컨택 전 시야를 잃으면 즉시 리셋
            Contact_Timer.Reset();
        }
    }

    // 시야 내 플레이어를 반환, 없으면 null
    private Character_Player GetPlayerInSight()
    {
        Vector3 toPlayer = Character_Player.Inst.transform.position - transform.position;

        // 거리 체크
        if (toPlayer.magnitude > ContactRange) return null;

        // 각도 체크 — 정면과 플레이어 방향 사이의 각도
        float angle = Vector3.Angle(transform.forward, toPlayer);
        if (angle > ContactAngle / 2f) return null;

        // 레이캐스트 — 좀비 머리에서 플레이어 머리로
        Vector3 rayOrigin = Zombie.MeshComp.HeadBone.position;
        Vector3 rayTarget = Character_Player.Inst.MeshComp.HeadBone.position;
        Vector3 rayDir    = (rayTarget - rayOrigin).normalized;
        if (Physics.Raycast(rayOrigin, rayDir, out RaycastHit hit, ContactRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) // 트리거(시체 · 탈출 구역 등)는 시야를 가리지 않음
        {
            Character_Player player = hit.collider.GetComponentInParent<Character_Player>();
            if (player == null)
            {
                Debug.DrawRay(rayOrigin, rayDir * hit.distance, Color.red);
                return null; // 장애물에 막힘
            }

            Debug.DrawRay(rayOrigin, rayTarget - rayOrigin, Color.green);
            return player; // 레이캐스트로 감지된 플레이어 반환
        }

        return null;
    }

    #endregion


    #region 소음 감지
    // Mgr_Noise에서 호출 (INoiseListener — 거리는 쓰지 않음)
    public void OnNoiseDetected(Vector3 position, float intensity, float distance)
    {
        // Idle / Alert 상태가 아니면 소음 무시
        if (State != EZombieState.Idle && State != EZombieState.Alert) return;

        // 듣는 기준 미만의 소음은 무시 (기준은 Mgr_Noise에서 모든 좀비 공통)
        if (intensity < Mgr_Noise.Inst.HearThreshold) return;

        AlertPoint = position;
        IsSearching = false; // 소리 확인 — 막은 문은 부수지 않음
        Alert_Timer.Reset(); // 경계 타이머 시작
        Zombie.Voice.Play(EZombieVoiceType.Alert); // 소리를 들었을 때만 목소리 (최소 간격은 ZombieVoice)
    }
    #endregion


    #region 대기
    // 대기 상태
    private void UpdateIdle()
    {

    }
    #endregion


    #region 경계
    // 경계 상태 — AlertPoint로 이동, 도착 후 타이머 누적
    private void UpdateAlert()
    {
        Agent.SetDestination(AlertPoint);

        // 앞이 닫힌 문 — 놓친 플레이어를 찾는 중이면 부수고, 소리 확인이면 도착한 것으로
        BreakableDoor door = FindBlockingDoor();
        if (door != null && IsSearching) { TargetDoor = door; return; }

        // 목적지에 도착했을 때만 타이머 누적
        if (door != null || (!Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance))
            Alert_Timer.Tick();
    }
    #endregion


    #region 추격
    // 추격 상태 — Target 방향으로 이동
    private void UpdateChase()
    {
        if (Target == null) return;
        Agent.SetDestination(Target.transform.position);
        TargetDoor = FindBlockingDoor(); // 앞을 막은 닫힌 문 — 있으면 문 부수기
    }
    #endregion


    #region 문 부수기
    // 문 부수기 상태 — 문이 열리거나 부서지면 그만둠, 아니면 초당 DoorBreakPower만큼 문 체력 감소
    private void UpdateBreakDoor()
    {
        if (TargetDoor == null || TargetDoor.IsBroken || !TargetDoor.IsClosed) { TargetDoor = null; return; } // 다음 UpdateState에서 추격 · 경계로

        TargetDoor.TakeDamage(Zombie.DoorBreakPower * Time.deltaTime);
    }

    // 다음 경로 지점 방향으로 앞을 막은 닫힌 문 — 없으면 null
    private BreakableDoor FindBlockingDoor()
    {
        if (!Agent.isActiveAndEnabled || !Agent.hasPath) return null;

        Vector3 dir = Vector3.ProjectOnPlane(Agent.steeringTarget - transform.position, Vector3.up);
        if (dir.sqrMagnitude < 0.0001f) return null; // 경로 지점 위에 서 있음

        Vector3 origin = transform.position + Vector3.up; // 허리 높이
        if (!Physics.Raycast(origin, dir.normalized, out RaycastHit hit, DoorCheckRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return null;

        BreakableDoor door = hit.collider.GetComponent<BreakableDoor>();
        return door != null && !door.IsBroken && door.IsClosed ? door : null;
    }

    // 손이 문에 닿음 — 두드리는 소리 (Character_Zombie.OnDoorHit 애니메이션 이벤트)
    public void OnDoorHit()
    {
        if (State != EZombieState.BreakDoor || TargetDoor == null) return; // 두드리는 중이 아님

        TargetDoor.PlayBang(transform.position + transform.forward * DoorAttackDistance + Vector3.up * 1.2f); // 손이 닿는 문 표면
    }
    #endregion


    #region 피격
    // 피격 상태 — 경직 시간이 지나면 해제 (OnHit에서 Hit_Timer 초기화)
    private void UpdateHit()
    {
        Hit_Timer.Tick();
        if (Hit_Timer.IsReached)
        {
            IsHit = false;
            if (Agent.enabled) Agent.Warp(transform.position); // 비틀거림 루트 모션으로 움직인 위치로 동기화
        }
    }

    // Character_Zombie.OnHit에서 호출
    public void OnHit(GameObject attacker)
    {
        // Target이 없을 때만 attacker를 Target으로 설정
        if (Target == null)
            Target = attacker.GetComponentInParent<Character_Player>();

        IsHit = true;
        Hit_Timer.Reset(); // 맞을 때마다 경직 시간을 처음부터

        if (IsAttacking) IsAttacking = false;

    }

    #endregion


    #region 공격
    // 공격 상태 — 쿨다운마다 공격
    private void UpdateAttack()
    {
        if (IsAttacking) return; // 공격 애니메이션 진행 중이면 대기

        Attack_Timer.Tick(); // 쿨다운 시간 누적

        if (Attack_Timer.IsReached) // 쿨다운이 끝나면 공격 시작
        {
            Debug.Log("좀비가 공격");

            // 공격 조건 — 하나라도 맞지 않으면 공격하지 않음 (쿨다운은 찬 상태로 유지)
            if (Target == null)    return; // 공격 대상 없음
            if (Target.HP.IsEmpty) return; // 플레이어 사망
            if (Vector3.Distance(transform.position, Target.transform.position) > AttackRange) return; // 사거리 밖

            Zombie.LookAt(Target.transform.position); // 플레이어 방향으로 즉시 회전
            if (Target.Movement.IsGrabbed) // 이미 다른 좀비에게 잡혀 있으면 합류 — 플레이어 애니메이션은 다시 시작하지 않음
                Target.JoinGrab(Zombie);   // 플레이어가 밀칠 때 같이 밀려나도록 등록
            else
                Target.OnGrabbed(Zombie);  // 플레이어에게 잡힘 신호 — 좀비와 같은 프레임에 애니메이션 시작

            Zombie.ZombieAnim.PlayAttack(); // 잡기 → 물기 → (밀침 신호 대기) → 밀려남 애니메이션 재생
            Zombie.Voice.Play(EZombieVoiceType.Grab); // 잡기 소리

            IsAttacking = true;             // 공격 중 — EndAttack 이벤트 또는 피격 시 해제
            Attack_Timer.Reset();           // 쿨다운 초기화 — 공격이 끝난 뒤부터 다시 누적
        }
    }

    // 공격 종료 — Character_Zombie.EndAttack에서 호출 (애니메이션 이벤트)
    public void OnEndAttack()
    {
        IsAttacking = false;
        Agent.Warp(transform.position); // NavMeshAgent 위치를 Root Motion이 이동한 위치로 동기화
    }    
    #endregion


    #region 사망
    // Character_Zombie.OnDeath에서 호출
    public virtual void OnDeath()
    {
        ChangeState(EZombieState.Death);
    }

    // 부활 — 감지 · 피격 · 공격 상태를 비우고 대기로 (NavMeshAgent는 그대로, AIZombieController_Dummy에서 호출)
    public void OnRevive()
    {
        Target      = null;
        IsHit       = false;
        IsAttacking = false;
        TargetDoor  = null;
        IsSearching = false;
        Contact_Timer.Reset();
        Forget_Timer.Reset();
        ChangeState(EZombieState.Idle);
    }
    #endregion


    #region 암살
    // 암살당함 — 행동 중단 (Character_Zombie.OnAssassinated에서 호출)
    public void OnAssassinated()
    {
        WasAgentEnabled = Agent.enabled;
        ChangeState(EZombieState.Assassinated);
    }

    // 암살 취소 — NavMeshAgent를 되돌리고 공격자에게 맞은 것처럼 반응 (Character_Zombie.OnAssassinateCanceled에서 호출)
    public void OnAssassinateCanceled(GameObject attacker)
    {
        Agent.enabled = WasAgentEnabled;
        if (Agent.enabled) Agent.Warp(transform.position); // 루트 모션으로 움직인 위치로 동기화

        State = EZombieState.Idle; // 다음 UpdateState에서 피격 상태로 전환
        OnHit(attacker);
    }
    #endregion






#if UNITY_EDITOR
    [Header("디버그")]
    [Tooltip("true면 선택하지 않아도 씬 뷰에 시야 영역 항상 표시")]
    [SerializeField] private bool AlwaysShowGizmo = false;


    // 항상 표시 — AlwaysShowGizmo가 true일 때
    private void OnDrawGizmos()
    {
        if (AlwaysShowGizmo) DrawDetectionGizmo();
    }

    // 선택 시 표시 — AlwaysShowGizmo가 false일 때 (true면 OnDrawGizmos에서 이미 그림)
    private void OnDrawGizmosSelected()
    {
        if (!AlwaysShowGizmo) DrawDetectionGizmo();
    }

    // 씬 뷰에서 정면 기준 부채꼴 감지 영역 시각화
    private void DrawDetectionGizmo()
    {
        Gizmos.color = Color.red;

        float   halfAngle = ContactAngle / 2f;
        Vector3 forward   = transform.forward;
        Vector3 leftDir   = Quaternion.Euler(0, -halfAngle, 0) * forward;
        Vector3 rightDir  = Quaternion.Euler(0,  halfAngle, 0) * forward;

        // 반투명 색으로 부채꼴 채우기
        Handles.color = new Color(1f, 0f, 0f, 0.15f);
        Handles.DrawSolidArc(transform.position, Vector3.up, leftDir, ContactAngle, ContactRange);

        // 공격 사거리 원 (채우기 + 외곽선)
        Handles.color = new Color(1f, 0.3f, 0f, 0.15f);
        Handles.DrawSolidDisc(transform.position, Vector3.up, AttackRange);
        Handles.color = new Color(1f, 0.3f, 0f, 1f);
        Handles.DrawWireDisc(transform.position, Vector3.up, AttackRange);

        // 외곽선 (불투명)
        Gizmos.DrawLine(transform.position, transform.position + leftDir  * ContactRange);
        Gizmos.DrawLine(transform.position, transform.position + rightDir * ContactRange);

        // 호(arc) — 세그먼트로 분할해서 그림
        int     segments  = 30;
        float   angleStep = ContactAngle / segments;
        Vector3 prevPoint = transform.position + leftDir * ContactRange;
        for (int i = 1; i <= segments; i++)
        {
            Vector3 dir       = Quaternion.Euler(0, -halfAngle + angleStep * i, 0) * forward;
            Vector3 nextPoint = transform.position + dir * ContactRange;
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }
    }
#endif
}
