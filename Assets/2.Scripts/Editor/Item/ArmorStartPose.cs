using UnityEngine;

// 옷 시작 위치 — 종류별 몸 위치에 메쉬 범위를 맞춤
public static class ArmorStartPose
{
    private const float HatOffset   = 0.07f; // 머리 뼈 위 모자 아래쪽 (m)
    private const float TopOffset   = 0.04f; // 목 뼈 위 상의 · 겉옷 위쪽 (m)
    private const float WaistOffset = 0.05f; // 골반 뼈 위 하의 위쪽 (m)
    private const float WristRatio  = 0.85f; // 왼쪽 아래팔 → 왼손 사이 시계 위치 (0 = 팔꿈치, 1 = 손목 뼈)



    // 종류별 시작 위치로 메쉬 이동 — 뼈를 못 찾으면 그대로 둠
    public static void Apply(Transform meshChild, GameObject character, EArmorType armorType)
    {
        MeshRenderer meshRenderer = meshChild.GetComponentInChildren<MeshRenderer>(true);
        Animator     animator     = character.GetComponent<Animator>();
        if (meshRenderer == null || animator == null) return;

        if (!TryGetAnchor(animator, armorType, out Vector3 anchor, out bool alignTop))
        {
            Debug.LogWarning($"[ArmorStartPose] {armorType} 기준 뼈를 찾지 못했습니다.");
            return;
        }

        Bounds bounds = meshRenderer.bounds;
        float  meshY  = armorType == EArmorType.Wrist ? bounds.center.y : alignTop ? bounds.max.y : bounds.min.y; // 시계는 가운데를 맞춤
        meshChild.position += new Vector3(anchor.x - bounds.center.x, anchor.y - meshY, anchor.z - bounds.center.z);
    }

    // 종류별 기준 위치 — alignTop이면 메쉬 위쪽, 아니면 아래쪽을 맞춤 (시계는 가운데)
    private static bool TryGetAnchor(Animator animator, EArmorType armorType, out Vector3 anchor, out bool alignTop)
    {
        anchor   = Vector3.zero;
        alignTop = armorType != EArmorType.Hat && armorType != EArmorType.Shoes;

        switch (armorType)
        {
            case EArmorType.Hat:
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head == null) return false;

                anchor = head.position + Vector3.up * HatOffset;
                return true;

            case EArmorType.Outer:
            case EArmorType.Top:
                Transform neck  = animator.GetBoneTransform(HumanBodyBones.Neck);
                Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (neck == null || chest == null) return false;

                anchor = new Vector3(chest.position.x, neck.position.y + TopOffset, chest.position.z);
                return true;

            case EArmorType.Bottom:
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null) return false;

                anchor = hips.position + Vector3.up * WaistOffset;
                return true;

            case EArmorType.Wrist:
                Transform lowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                Transform hand     = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (lowerArm == null || hand == null) return false;

                anchor = Vector3.Lerp(lowerArm.position, hand.position, WristRatio);
                return true;

            case EArmorType.Shoes:
                if (!TryGetFootCenter(animator, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, out Vector3 left)) return false;
                if (!TryGetFootCenter(animator, HumanBodyBones.RightFoot, HumanBodyBones.RightToes, out Vector3 right)) return false;

                Vector3 center = (left + right) * 0.5f;
                anchor = new Vector3(center.x, animator.transform.position.y, center.z);
                return true;
        }
        return false;
    }

    // 발 중심 — 발목 뼈와 발가락 뼈의 가운데 (발가락 뼈가 없으면 발목)
    private static bool TryGetFootCenter(Animator animator, HumanBodyBones footBone, HumanBodyBones toesBone, out Vector3 center)
    {
        center = Vector3.zero;
        Transform foot = animator.GetBoneTransform(footBone);
        if (foot == null) return false;

        Transform toes = animator.GetBoneTransform(toesBone);
        center = toes != null ? (foot.position + toes.position) * 0.5f : foot.position;
        return true;
    }
}
