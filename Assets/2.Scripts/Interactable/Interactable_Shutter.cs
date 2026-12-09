using UnityEngine;

// 셔터 들어 올리기 상호작용 — 쇠지렛대를 손에 들고 F를 누르고 있으면 셔터를 정해진 높이까지 들어 올림
[RequireComponent(typeof(RollingShutter))]
public class Interactable_Shutter : Interactable
{
    [Header("들어 올리기")]
    [Tooltip("들어 올린 뒤 닫힘 정도 (%) — 웅크려야 지나갈 수 있는 높이")]
    [SerializeField, Range(0, 100)] private int LiftedPercent = 74;
    [Tooltip("F를 누르고 있어야 하는 시간 (초)")]
    [SerializeField] private float LiftTime = 4f;
    [Tooltip("손에 들어야 하는 아이템 ID")]
    [SerializeField] private string RequiredItemId = "WeaponMelee_Crowbar";
    [Tooltip("필요한 아이템을 들지 않았을 때 표시될 문구")]
    [SerializeField] private string NeedItemText = "쇠지렛대가 필요함";

    private RollingShutter Shutter; // 같은 오브젝트의 셔터

    public override bool  CanInteract => base.CanInteract && Shutter != null && Shutter.ClosedPercent > LiftedPercent; // 이미 들어 올렸으면 불가
    public override float HoldTime    => HasRequiredItem() ? LiftTime : 0f; // 쇠지렛대가 없으면 바로 안내 메시지

    private void Start()
    {
        Shutter = GetComponent<RollingShutter>();
    }

    public override string GetInteractText() => HasRequiredItem() ? InteractText : NeedItemText;

    public override void Interact()
    {
        if (!CanInteract) return;

        if (!HasRequiredItem()) { Mgr_UI.Inst.ShowSystemMessage("쇠지렛대를 손에 들어야 합니다"); return; }

        Shutter.SetClosedPercent(LiftedPercent);
        Mgr_Noise.Inst.MakeNoise(Character_Player.Inst.gameObject, ENoiseType.ShutterForce); // 소음은 NavMesh 경로로 퍼짐 — 플레이어 위치 기준
    }

    // 필요한 아이템을 손에 들고 있는지
    private bool HasRequiredItem()
    {
        if (Character_Player.Inst == null) return false;
        EquipItem_Weapon weapon = Character_Player.Inst.CurrentWeapon;
        return weapon != null && weapon.ItemData != null && weapon.ItemData.ID == RequiredItemId;
    }
}
