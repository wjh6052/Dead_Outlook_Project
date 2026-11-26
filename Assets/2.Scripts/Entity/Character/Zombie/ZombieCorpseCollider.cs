using UnityEngine;

// 시체 콜라이더 — 죽은 좀비 몸(발 → 머리)을 따라 눕힌 캡슐 (뒤지기 레이저용 트리거), 살아 있으면 꺼짐
public class ZombieCorpseCollider : MonoBehaviour
{
    [Tooltip("시체 캡슐 반지름 (m)")]
    [SerializeField] private float Radius = 0.25f;

    private CapsuleCollider Capsule; // 자식 오브젝트의 눕힌 캡슐
    private Transform       Head;    // 머리 뼈
    private Transform       FootL;   // 왼발 뼈
    private Transform       FootR;   // 오른발 뼈


    private void Awake()
    {
        Animator anim = GetComponentInChildren<Animator>();
        Head  = anim.GetBoneTransform(HumanBodyBones.Head);
        FootL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        FootR = anim.GetBoneTransform(HumanBodyBones.RightFoot);

        GameObject corpse = new GameObject("CorpseCollider");
        corpse.layer = gameObject.layer;
        corpse.transform.SetParent(transform, false);
        Capsule = corpse.AddComponent<CapsuleCollider>();
        Capsule.isTrigger = true; // 길을 막지 않음 — 레이저만 맞음
        Capsule.direction = 2;    // Z축 — 발 → 머리 방향으로 눕힘
        Capsule.radius    = Radius;
        corpse.SetActive(false);
    }

    // 죽어 있는 동안 몸을 따라감 — 쓰러지는 동작 도중에도
    private void LateUpdate()
    {
        if (!Capsule.gameObject.activeSelf) return;

        Vector3 feet = (FootL.position + FootR.position) * 0.5f;
        Vector3 body = Head.position - feet;
        if (body.sqrMagnitude < 0.0001f) return;

        Capsule.transform.SetPositionAndRotation((feet + Head.position) * 0.5f, Quaternion.LookRotation(body));
        Capsule.height = body.magnitude + Radius * 2f;
    }


    // 시체 콜라이더 켜기 · 끄기 — Character_Zombie.OnDeath · Revive에서 호출
    public void SetCorpse(bool isCorpse)
    {
        Capsule.gameObject.SetActive(isCorpse);
    }
}
