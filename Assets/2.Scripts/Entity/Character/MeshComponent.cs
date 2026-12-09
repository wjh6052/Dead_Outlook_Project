using UnityEngine;
using UnityEngine.Serialization;

public class MeshComponent : MonoBehaviour
{
    [HideInInspector] public Transform HeadBone; // 머리 본 (Awake에서 자동 할당)
    [HideInInspector] public SkinnedMeshRenderer BodyMesh; // 몸 메쉬 (Awake에서 자동 할당)
    public bool CanHideBody { get; private set; } = true; // 옷 밑 몸 숨기기 데이터가 이 몸 기준인지 (PlayerModel이 모델을 바꿀 때 정함)

    [Header("무기 소켓")]
    [Tooltip("양손 무기를 멜 등 위치")]
    [FormerlySerializedAs("WeaponSocket_1")]
    public Transform BackSocket; // 양손 무기 홀스터 위치
    [Tooltip("오른손 칸의 한손 무기를 찰 오른쪽 허리 위치")]
    public Transform HipSocket_R; // 오른쪽 허리 홀스터 위치
    [Tooltip("왼손 칸의 한손 무기를 찰 왼쪽 허리 위치")]
    public Transform HipSocket_L; // 왼쪽 허리 홀스터 위치
    [Tooltip("던지는 아이템 칸의 아이템을 찰 오른쪽 허리 위치")]
    public Transform ThrowableSocket; // 던지는 아이템 홀스터 위치

    [Header("손 소켓")]
    [Tooltip("손에 든 무기가 붙는 오른손 위치")]
    public Transform HandSocket_R; // 오른손 무기 장착 위치
    [Tooltip("손에 든 무기가 붙는 왼손 위치")]
    public Transform HandSocket_L; // 왼손 무기 장착 위치

    [Header("가방 소켓")]
    [Tooltip("가방을 멜 등 위치 — 가방 프리팹 원점이 여기에 맞춰짐")]
    public Transform BagSocket; // 가방 장착 위치 (척추 뼈 아래)

    [Header("조끼 소켓")]
    [Tooltip("조끼를 입을 몸통 위치 — 조끼 프리팹의 HolsterPoint가 여기에 맞춰짐")]
    public Transform VestSocket; // 조끼 장착 위치 (가슴 · 척추 뼈 아래)

    private void Awake()
    {
        HeadBone = GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head); // Animator가 자신 또는 자식 모델에 있음
        BodyMesh = GetComponentInChildren<SkinnedMeshRenderer>();
    }

    // 모델이 바뀌면 소켓(이름으로) · 머리 뼈 · 몸 메쉬를 새 모델에서 다시 찾음 (PlayerModel/ChangeModel)
    public void SetModel(Transform model, bool canHideBody)
    {
        BackSocket   = FindChild(model, nameof(BackSocket));
        HipSocket_R  = FindChild(model, nameof(HipSocket_R));
        HipSocket_L  = FindChild(model, nameof(HipSocket_L));
        ThrowableSocket = FindChild(model, nameof(ThrowableSocket));
        HandSocket_R = FindChild(model, nameof(HandSocket_R));
        HandSocket_L = FindChild(model, nameof(HandSocket_L));
        BagSocket    = FindChild(model, nameof(BagSocket));
        VestSocket   = FindChild(model, nameof(VestSocket));
        HeadBone     = model.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        BodyMesh     = model.GetComponentInChildren<SkinnedMeshRenderer>();
        CanHideBody  = canHideBody;
    }

    // 이름으로 자식 찾기 (모든 깊이, 없으면 null)
    public static Transform FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
