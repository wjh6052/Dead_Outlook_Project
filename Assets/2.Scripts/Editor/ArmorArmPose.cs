using UnityEngine;

// 옷 맞춤용 팔 자세 — 마네킹 팔을 소매 방향으로 돌림
public class ArmorArmPose
{
    public const float MaxShoulderDown    = 60f; // 어깨 내림 최대 각도
    public const float MaxShoulderForward = 45f; // 어깨 앞뒤 최대 각도
    public const float MaxElbowBend       = 90f; // 팔꿈치 굽힘 최대 각도

    // 한쪽 팔의 뼈와 T 포즈 회전
    private struct FArmBones
    {
        public Transform  Upper;     // 위팔
        public Transform  Lower;     // 아래팔
        public Transform  Hand;      // 손
        public Quaternion BaseUpper; // 위팔 T 포즈 회전
        public Quaternion BaseLower; // 아래팔 T 포즈 회전

        public bool IsValid => Upper != null && Lower != null && Hand != null;
    }

    public FArmorArmPose Left  { get; private set; } // 왼팔 자세
    public FArmorArmPose Right { get; private set; } // 오른팔 자세
    public bool IsValid   => LeftBones.IsValid && RightBones.IsValid; // 팔 뼈를 찾았는지
    public bool IsChanged => !Left.Equals(StartLeft) || !Right.Equals(StartRight); // 화면을 연 뒤 바꿨는지

    private readonly FArmBones     LeftBones;  // 왼팔 뼈
    private readonly FArmBones     RightBones; // 오른팔 뼈
    private readonly FArmorArmPose StartLeft;  // 화면을 열 때 왼팔 자세
    private readonly FArmorArmPose StartRight; // 화면을 열 때 오른팔 자세



    // T 포즈 상태에서 생성 — 저장된 자세를 바로 적용
    public ArmorArmPose(Animator animator, FArmorArmPose left, FArmorArmPose right)
    {
        LeftBones  = GetBones(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
        RightBones = GetBones(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        StartLeft  = left;
        StartRight = right;
        Set(left, right);
    }

    // 자세 변경
    public void Set(FArmorArmPose left, FArmorArmPose right)
    {
        Left  = left;
        Right = right;
        Apply();
    }

    // 지금 자세를 뼈에 적용
    public void Apply()
    {
        ApplyArm(LeftBones, Left);
        ApplyArm(RightBones, Right);
    }

    // 한쪽 팔 뼈 찾기
    private FArmBones GetBones(Animator animator, HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone)
    {
        FArmBones bones = new FArmBones
        {
            Upper = animator.GetBoneTransform(upperBone),
            Lower = animator.GetBoneTransform(lowerBone),
            Hand  = animator.GetBoneTransform(handBone),
        };
        if (!bones.IsValid) return bones;

        bones.BaseUpper = bones.Upper.localRotation;
        bones.BaseLower = bones.Lower.localRotation;
        return bones;
    }

    // T 포즈로 되돌린 뒤 어깨 내림 → 어깨 앞뒤 → 팔꿈치 순서로 회전
    private void ApplyArm(FArmBones arm, FArmorArmPose pose)
    {
        if (!arm.IsValid) return;

        arm.Upper.localRotation = arm.BaseUpper;
        arm.Lower.localRotation = arm.BaseLower;

        RotateToward(arm.Upper, arm.Lower.position, Vector3.down, pose.ShoulderDown);
        RotateToward(arm.Upper, arm.Lower.position, Vector3.forward, pose.ShoulderForward);
        RotateToward(arm.Lower, arm.Hand.position, Vector3.forward, pose.ElbowBend);
    }

    // 뼈가 가리키는 방향을 목표 방향 쪽으로 회전
    private void RotateToward(Transform bone, Vector3 childPosition, Vector3 direction, float angle)
    {
        Vector3 axis = Vector3.Cross(childPosition - bone.position, direction);
        if (axis.sqrMagnitude < 0.00000001f) return; // 이미 같은 방향

        bone.Rotate(axis.normalized, angle, Space.World);
    }
}
