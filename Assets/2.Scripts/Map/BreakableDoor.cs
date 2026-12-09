using UnityEngine;

// 좀비가 부술 수 있는 문 — 문짝(Interactable_Door와 같은 오브젝트)에 부착, 체력이 0이 되면 문짝이 사라짐
[RequireComponent(typeof(Interactable_Door)), DisallowMultipleComponent]
public class BreakableDoor : MonoBehaviour
{
    [field: Tooltip("문 저장용 ID — 씬 오브젝트 번호로 자동 입력")]
    [field: SerializeField] public string DoorId { get; private set; }

    [Tooltip("문 체력 — 좀비가 두드리는 동안 초당 DoorBreakPower(기본 1)만큼 깎음 (Max 10 = 한 마리 약 10초)")]
    public FStat HP = new FStat { Max = 10f };

    [Tooltip("유리문 — 켜면 두드림 · 부서짐 소리를 유리 소리로")]
    [SerializeField] private bool IsGlass;

    public bool IsBroken => HP.IsEmpty;  // 부서졌는지
    public bool IsClosed => !Door.IsOpen; // 닫혀 있는지 (닫히는 중 포함)

    private Interactable_Door Door; // 같은 오브젝트의 문


    private void Awake()
    {
        Door = GetComponent<Interactable_Door>();
        HP.Fill();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        SetDoorId();
    }
#endif


    // 좀비가 두드림 — AIZombieController.UpdateBreakDoor에서 매 프레임 호출
    public void TakeDamage(float damage)
    {
        if (IsBroken) return;

        HP.Add(-damage);
        if (!IsBroken) return;

        Mgr_Sound.Inst.PlayAt(IsGlass ? ESoundType.GlassDoorBreak : ESoundType.DoorBreak, GetComponent<Collider>().bounds.center); // 문짝 가운데 — 불러오기(Break만)는 소리 없음
        Break();

        if (Mgr_Map.Inst.CurrentMap is MapController_Field field) field.OnDoorBroken(this); // 문 자리 NavMesh를 일반 바닥으로 — 불러오기는 굽기 전이라 제외
    }

    // 두드리는 소리 — 손이 닿는 위치에서 (AIZombieController.OnDoorHit)
    public void PlayBang(Vector3 position)
    {
        Mgr_Sound.Inst.PlayAt(IsGlass ? ESoundType.GlassDoorBang : ESoundType.DoorBang, position);
    }

    // 부서짐 — 체력 0, 문짝 오브젝트를 꺼서 콜라이더 · 장애물 · 상호작용을 함께 없앰 (TakeDamage · 저장된 부서진 문 불러오기)
    public void Break()
    {
        HP.Current = 0f;
        gameObject.SetActive(false);
    }

#if UNITY_EDITOR
    // DoorId 정하기 — 씬 파일 안의 오브젝트 번호 사용 (복사하면 새 번호, 에디터 전용)
    private void SetDoorId()
    {
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // 프리팹 원본은 제외
        if (!gameObject.scene.IsValid()) return;                         // 씬에 없음

        UnityEditor.GlobalObjectId gid = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if (gid.targetObjectId == 0) return; // 한 번도 저장 안 된 새 씬

        // 프리팹 인스턴스는 인스턴스 번호까지 붙임 (같은 프리팹끼리 · 양개문 두 문짝끼리 겹치지 않게)
        string id = gid.targetPrefabId == 0 ? $"Door_{gid.targetObjectId}" : $"Door_{gid.targetPrefabId}_{gid.targetObjectId}";
        if (DoorId == id) return;

        DoorId = id;
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this); // 프리팹 인스턴스면 덮어쓴 값으로 기록 (안 하면 씬에 안 남음)
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
    }
#endif
}
