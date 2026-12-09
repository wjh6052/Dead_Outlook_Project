using System.Collections;
using KINEMATION.CharacterAnimationSystem.Scripts.Runtime.Core;
using KINEMATION.Shared.KAnimationCore.Runtime.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAnimator))]
public class AnimationTransitionPreview : MonoBehaviour
{
    [SerializeField, Tooltip("플레이 모드에서 이동 동작과 자세 전환을 확인할 컨트롤러")]
    private AnimatorOverrideController PlayController;
    [SerializeField, Tooltip("왼쪽 허리에 찰 한손 무기")] private EquipItem_Weapon LeftWeapon;
    [SerializeField, Tooltip("오른쪽 허리에 찰 한손 무기")] private EquipItem_Weapon RightWeapon;
    [SerializeField, Tooltip("등에 멜 양손 무기")] private EquipItem_Weapon TwoHandWeapon;
    [SerializeField, Tooltip("투척 소켓에 넣을 아이템")] private EquipItem_Weapon Throwable;

    private MeshComponent Sockets; // 본 게임과 같은 손 · 홀스터 위치
    private Transform UpperArm, Forearm, Hand; // 왼팔 IK 체인
    private Animator Mannequin; // 전신 동작 중에는 왼손 보정을 쉼
    private Rigidbody ThrowableBody; // 놓은 캔의 미리보기 물리
    private bool GripActive; // 양손 자세나 공격에서 보조 손잡이를 잡음
    private float GripWeight; // 왼손 IK 전환 강도
    private PlayerAnimator PlayerAnimation; // 플레이어와 같은 이동 파라미터와 자세 전환을 적용
    private EStanceType Stance; // 버튼으로 선택한 자세
    private ESpeedType Speed; // 버튼으로 선택한 이동 속도
    private LayeredBlendingComponent Layering; // 마네킹의 상체와 팔 레이어
    private Coroutine WeaponMotion; // 마지막으로 누른 무기 동작
    private const string HoldState = "TwoHand_Blunt_Idle"; // 양손 무기 대기 자세

    private void Awake()
    {
        PlayerAnimation = GetComponent<PlayerAnimator>();
        Animator mannequin = GetComponentInChildren<Animator>();
        Layering = mannequin.GetComponent<LayeredBlendingComponent>();
        mannequin.runtimeAnimatorController = PlayController;
        mannequin.fireEvents = false; // 테스트 마네킹에는 발소리 등 게임 이벤트 수신기가 없음
        Mannequin = mannequin;
        UpperArm = mannequin.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Forearm = mannequin.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Hand = mannequin.GetBoneTransform(HumanBodyBones.LeftHand);
        Sockets = GetComponent<MeshComponent>();
        ThrowableBody = Throwable.GetComponent<Rigidbody>();
    }

    private void Start()
    {
        foreach (var item in new[] { LeftWeapon, RightWeapon, TwoHandWeapon, Throwable })
            item.InitEquip(null, gameObject);
    }

    private void Update()
    {
        Vector2 direction = Speed == ESpeedType.Idle ? Vector2.zero : Vector2.up;
        PlayerAnimation.UpdateAnimator(Stance, Speed, true, false, false, direction, false);
    }

    private void LateUpdate()
    {
        bool holding = TwoHandWeapon.transform.parent == Sockets.HandSocket_R;
        int full = (int)EAnimatorLayer.Full;
        bool canGrip = holding && GripActive && !Mannequin.IsInTransition(full)
            && Mannequin.GetCurrentAnimatorStateInfo(full).IsName("Empty");
        GripWeight = Mathf.MoveTowards(GripWeight, canGrip ? 1f : 0f, Time.deltaTime / 0.15f);
        if (!holding || GripWeight <= 0f) return;

        Transform grip = TwoHandWeapon.GripPoint_L;
        Transform socket = Sockets.HandSocket_L;
        Quaternion rotation = grip.rotation * Quaternion.Inverse(socket.localRotation);
        Vector3 offset = Hand.InverseTransformPoint(socket.position);
        var ik = new KTwoBoneIkData
        {
            root = new KTransform(UpperArm), mid = new KTransform(Forearm), tip = new KTransform(Hand),
            target = new KTransform(grip.position - rotation * Vector3.Scale(Hand.lossyScale, offset), rotation),
            posWeight = GripWeight, rotWeight = GripWeight
        };
        KTwoBoneIK.Solve(ref ik);
        UpperArm.rotation = ik.root.rotation;
        Forearm.rotation = ik.mid.rotation;
        Hand.rotation = ik.tip.rotation;
    }

    public void SetStandingSpeed(int speed)
    {
        Stance = EStanceType.Stand;
        Speed = (ESpeedType)speed;
    }

    public void SetCrouchingSpeed(int speed)
    {
        Stance = EStanceType.Crouch;
        Speed = (ESpeedType)speed;
    }

    public void PlayWeaponMotion(string stateName)
    {
        if (WeaponMotion != null)
            StopCoroutine(WeaponMotion);
        WeaponMotion = StartCoroutine(C_WeaponMotion(stateName));
    }

    private IEnumerator C_WeaponMotion(string stateName)
    {
        while (!Layering.OverlayAnimator.IsValid())
            yield return null;

        AnimatorControllerPlayable overlay = Layering.OverlayAnimator;
        int layer = (int)EOverlayLayer.Upper;
        if (stateName == "Draw_OneHand_L") layer = (int)EOverlayLayer.Arm_L;
        if (stateName == "Draw_OneHand_R") layer = (int)EOverlayLayer.Arm_R;

        int state = Animator.StringToHash(stateName);
        if (!overlay.HasState(layer, state))
            yield break;

        // 이전 버튼의 팔 동작이 새 동작을 덮지 않게 한다.
        for (int arm = (int)EOverlayLayer.Arm_L; arm <= (int)EOverlayLayer.Arm_R; arm++)
        {
            if (arm != layer) overlay.CrossFadeInFixedTime("Empty", 0.15f, arm);
        }
        if (layer != (int)EOverlayLayer.Upper)
            overlay.CrossFadeInFixedTime("Empty", 0.15f, (int)EOverlayLayer.Upper);

        HolsterItems();
        if (stateName == "Throw_Aim")
        {
            yield return C_Throw(overlay);
            yield break;
        }

        bool isLeft = stateName == "Draw_OneHand_L" || stateName == "Knife_Attack_L";
        bool twoHand = stateName == HoldState || stateName == "TakeWeapon" || stateName == "TwoHand_Blunt_Attack_R";
        EquipItem_Weapon weapon = twoHand ? TwoHandWeapon : (isLeft ? LeftWeapon : RightWeapon);
        overlay.CrossFadeInFixedTime(state, 0.15f, layer, 0f);
        if (layer != (int)EOverlayLayer.Upper || stateName == "TakeWeapon")
        {
            string marker = twoHand ? "TakeWeapon" : "OnHandWeaponSwap";
            yield return C_WaitForMotion(overlay, layer, state, marker);
        }
        weapon.AttachToHand(isLeft ? Sockets.HandSocket_L : Sockets.HandSocket_R, isLeft);
        GripActive = twoHand && stateName != "TakeWeapon";
        if (stateName == HoldState)
            yield break;

        yield return C_WaitForMotion(overlay, layer, state);
        if (layer != (int)EOverlayLayer.Upper)
            overlay.CrossFadeInFixedTime("Empty", 0.15f, layer);
        GripActive = twoHand;
        overlay.CrossFadeInFixedTime(twoHand ? HoldState : "Knife_Aim", 0.15f, (int)EOverlayLayer.Upper);
    }

    private void HolsterItems()
    {
        GripActive = false;
        ThrowableBody.isKinematic = true;
        ThrowableBody.useGravity = false;
        LeftWeapon.AttachToHip(Sockets.HipSocket_L, false);
        RightWeapon.AttachToHip(Sockets.HipSocket_R, true);
        TwoHandWeapon.AttachToHolster(Sockets.BackSocket);
        Throwable.AttachToHip(Sockets.ThrowableSocket, true);
    }

    private IEnumerator C_Throw(AnimatorControllerPlayable overlay)
    {
        int upper = (int)EOverlayLayer.Upper;
        Throwable.AttachToHand(Sockets.HandSocket_R, false);
        overlay.CrossFadeInFixedTime("Throw_Aim", 0.15f, upper, 0f);
        while (!PlayerAnimation.IsThrowReady) yield return null;
        yield return C_WaitForMotion(overlay, upper, Animator.StringToHash("Throw_AimLoop"));
        PlayerAnimation.PlayThrowRelease();
        int release = Animator.StringToHash("Throw_Release");
        yield return C_WaitForMotion(overlay, upper, release, "OnThrowRelease");
        Throwable.transform.SetParent(transform, true);
        ThrowableBody.isKinematic = false;
        ThrowableBody.useGravity = true;
        ThrowableBody.linearVelocity = (Mannequin.transform.forward + Vector3.up * 0.3f).normalized * 5f;
        yield return C_WaitForMotion(overlay, upper, release);
        HolsterItems();
        overlay.CrossFadeInFixedTime("Empty", 0.15f, upper);
    }

    // 진입 전환 중에도 실제 클립 이벤트 시각을 읽고, 역재생은 끝에서부터 계산한다.
    private IEnumerator C_WaitForMotion(AnimatorControllerPlayable overlay, int layer, int state, string marker = null)
    {
        yield return null;
        float point = 1f;
        while (true)
        {
            bool next = overlay.IsInTransition(layer);
            var info = next ? overlay.GetNextAnimatorStateInfo(layer) : overlay.GetCurrentAnimatorStateInfo(layer);
            if (info.shortNameHash != state) yield break;
            if (marker != null)
            {
                var clips = next ? overlay.GetNextAnimatorClipInfo(layer) : overlay.GetCurrentAnimatorClipInfo(layer);
                if (clips.Length > 0)
                {
                    var clip = clips[0].clip;
                    foreach (var evt in clip.events)
                    {
                        if (evt.functionName != marker) continue;
                        point = evt.time / clip.length;
                        if (info.speed * info.speedMultiplier < 0f) point = 1f - point;
                        break;
                    }
                    marker = null;
                }
            }
            if (Mathf.Abs(info.normalizedTime) >= point) yield break;
            yield return null;
        }
    }
}
