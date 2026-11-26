using UnityEngine;

// 좀비 암살 상호작용 — 못 알아챈 좀비 등 뒤에서 F로 암살, 죽으면 뒤지기
public class Interactable_Zombie : Interactable
{
    [Header("암살")]
    [Tooltip("암살할 수 있는 거리 (m) — 플레이어와 좀비 사이")]
    [SerializeField] private float AssassinateRange = 1.5f;
    [Tooltip("암살할 수 있는 등 뒤 각도 (도) — 좀비 뒤쪽 기준 전체 각도")]
    [SerializeField] private float BackAngle = 90f;
    [Header("뒤지기")]
    [Tooltip("죽은 좀비에 표시될 문구")]
    [SerializeField] private string LootText = "뒤지기";
    [Header("표시 위치")]
    [Tooltip("살아 있을 때 표시 위치 — 가슴 뼈 기준, 좀비 방향 기준 오프셋 (뒤쪽 = -Z)")]
    [SerializeField] private Vector3 AliveUIOffset = new Vector3(0f, 0f, -0.2f);
    [Tooltip("죽었을 때 표시 위치 — 가슴 뼈 기준, 월드 기준 오프셋 (위쪽 = +Y)")]
    [SerializeField] private Vector3 DeadUIOffset = new Vector3(0f, 0.3f, 0f);

    private Character_Zombie Zombie;
    private Transform ChestBone; // 표시 위치 기준 뼈 (가슴)
    private bool IsFocused;     // 레이에 감지된 상태인지
    private bool IsFocusedDead; // 마지막 포커스 표시가 죽은 상태 기준인지

    private bool IsDead => Zombie != null && Zombie.HP.IsEmpty;
    public override bool CanInteract => base.CanInteract && (IsDead || CanAssassinate());

    // 표시 위치 — 살아 있으면 등 가운데, 죽었으면 시체 가슴 위 (뼈가 없으면 기본 위치)
    public override Vector3 InteractUIPosition
    {
        get
        {
            if (ChestBone == null) return base.InteractUIPosition;
            return ChestBone.position + (IsDead ? DeadUIOffset : transform.rotation * AliveUIOffset);
        }
    }

    private void Start()
    {
        Zombie = GetComponent<Character_Zombie>();

        Animator anim = GetComponentInChildren<Animator>();
        ChestBone = anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
    }

    private void Update()
    {
        // 포커스 중에 죽으면 외곽선 · 문구 갱신 — 암살 동작이 끝난 뒤
        if (IsFocused && IsFocusedDead != IsDead && Mgr_PlayerController.Inst.PlayState == EPlayState.Play) OnFocus();
    }

    // 암살 조건 — 살아 있음 · 플레이어를 못 알아챔 · 웅크림 · 든 무기의 암살 동작 · 거리 · 등 뒤 각도
    private bool CanAssassinate()
    {
        if (Zombie == null || Zombie.HP.IsEmpty || Zombie.IsAssassinated) return false;
        if (Zombie.AICtrl.Target != null) return false; // 플레이어를 알아챔
        if (Character_Player.Inst.Movement.StanceType != EStanceType.Crouch) return false; // 웅크린 상태에서만

        if (!Character_Player.Inst.CanAssassinate) return false; // 이 무기(손)의 암살 동작 없음

        Vector3 toPlayer = Vector3.ProjectOnPlane(Character_Player.Inst.transform.position - transform.position, Vector3.up);
        if (toPlayer.magnitude > AssassinateRange) return false;

        return Vector3.Angle(-transform.forward, toPlayer) <= BackAngle / 2f;
    }

    // 죽은 좀비만 외곽선 — 살아 있으면 암살 표시만
    public override void OnFocus()
    {
        IsFocused     = true;
        IsFocusedDead = IsDead;
        if (IsDead) base.OnFocus();
        else        Mgr_UI.Inst.ShowInteractUI(true, this, GetInteractText());
    }

    public override void OnLoseFocus()
    {
        IsFocused = false;
        base.OnLoseFocus();
    }

    public override string GetInteractText() => IsDead ? LootText : InteractText;

    public override void Interact()
    {
        if (!CanInteract) return;

        if (IsDead) { if (Zombie.InventoryComp != null) Mgr_PlayerController.Inst.OpenZombie(Zombie.InventoryComp); } // 좀비 인벤토리 열기는 다음 단계 → 메뉴에 좀비 패널로 열기
        else        Character_Player.Inst.Assassinate(Zombie);
    }
}
