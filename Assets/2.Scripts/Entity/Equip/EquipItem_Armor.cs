using System.Collections.Generic;
using UnityEngine;

// 옷을 맞출 때 쓴 한쪽 팔 자세 (도)
[System.Serializable]
public struct FArmorArmPose
{
    [Tooltip("어깨를 몸쪽으로 내린 각도")]
    public float ShoulderDown; // 어깨 내림
    [Tooltip("어깨를 앞(+) · 뒤(-)로 돌린 각도")]
    public float ShoulderForward; // 어깨 앞뒤
    [Tooltip("팔꿈치를 굽힌 각도")]
    public float ElbowBend; // 팔꿈치 굽힘
}

// 옷 본이 메쉬를 당기는 범위 모양
public enum EArmorFitShape
{
    Capsule, // 캡슐 — 반지름
    Box,     // 박스 — 가로 · 깊이
}

// 본에 더 붙인 박스 하나 — 본 기준
[System.Serializable]
public struct FArmorFitBox
{
    [Tooltip("본 기준 가운데 위치")]
    public Vector3 Position; // 위치
    [Tooltip("본 기준 회전")]
    public Quaternion Rotation; // 회전
    [Tooltip("가로 · 높이 · 깊이 (m)")]
    public Vector3 Size; // 크기
    [Tooltip("동그란 범위 — 크기 X가 지름")]
    public bool IsSphere; // 구
}

// 옷에 맞춘 본 하나 — 옷 메쉬 기준
[System.Serializable]
public struct FArmorFitBone
{
    [Tooltip("마네킹 뼈 이름")]
    public string BoneName; // 뼈 이름
    [Tooltip("옷 메쉬 기준 위치")]
    public Vector3 Position; // 위치
    [Tooltip("옷 메쉬 기준 회전")]
    public Quaternion Rotation; // 회전
    [Tooltip("이 본이 메쉬를 당기는 캡슐 반지름 (m)")]
    public float Radius; // 당기는 범위
    [Tooltip("팔 · 다리 길이의 1/6, 1/2, 5/6 지점 반지름 배율. 모두 0이면 단일 반지름")]
    public Vector3 RadiusProfile; // 시작 · 중간 · 끝 구간 반지름 배율
    [Tooltip("캡슐을 본 시작 쪽으로 늘린 길이 (m), 음수면 줄임")]
    public float StartExtend; // 본 시작 쪽 길이
    [Tooltip("캡슐을 본 끝 쪽으로 늘린 길이 (m), 음수면 줄임")]
    public float EndExtend; // 본 끝 쪽 길이
    [Tooltip("당기는 범위 모양")]
    public EArmorFitShape Shape; // 모양
    [Tooltip("박스 가로 (m)")]
    public float Width; // 박스 가로
    [Tooltip("박스 깊이 (m)")]
    public float Depth; // 박스 깊이
    [Tooltip("몸통 박스 중심이 본 축에서 오른쪽 · 앞쪽으로 이동한 거리 (m)")]
    public Vector2 BoxCenterOffset; // 본 기준 박스 중심
    [Tooltip("이 본에 더 붙인 박스")]
    public List<FArmorFitBox> Boxes; // 추가 박스
    [Tooltip("이 본을 따르는 옷을 본에서 밀어낼 거리 (m), 음수면 당김")]
    public float Offset; // 간격
}

// 입은 옷 오브젝트 — 입는 메쉬를 플레이어 뼈에 연결
public class EquipItem_Armor : EquipItem
{
    [Header("입는 메쉬")]
    [Tooltip("입었을 때 쓰는 메쉬 — Equip Item Setting에서 저장하면 생성")]
    public Mesh WornMesh; // 입는 메쉬
    [HideInInspector] public Mesh ColliderFitBody; // 콜라이더로 이미 맞춘 기준 몸
    [HideInInspector] public Material[] ColliderFitMaterials; // 착용 원본의 서브메시별 재질
    [HideInInspector] public Vector3 ColliderFitScale = Vector3.one; // 배치 화면의 옷 크기
    [Tooltip("입는 메쉬의 뼈 이름 (순서 = 메쉬의 뼈 번호)")]
    public string[] WornBoneNames; // 뼈 이름
    [Tooltip("마네킹에 맞춘 메쉬 위치")]
    public Vector3 FitPosition; // 맞춘 위치
    [Tooltip("마네킹에 맞춘 메쉬 회전")]
    public Quaternion FitRotation = Quaternion.identity; // 맞춘 회전
    [Tooltip("입는 메쉬를 만들 때 쓴 왼팔 자세")]
    public FArmorArmPose FitArm_L; // 왼팔 자세
    [Tooltip("입는 메쉬를 만들 때 쓴 오른팔 자세")]
    public FArmorArmPose FitArm_R; // 오른팔 자세
    [Tooltip("Equip Item Setting에서 옷에 맞춘 본")]
    public List<FArmorFitBone> FitBones = new List<FArmorFitBone>(); // 맞춘 본
    public void SetFitBones(List<FArmorFitBone> fitBones) { FitBones = fitBones; }
    [Tooltip("본 범위가 겹치는 곳을 섞는 정도 (0 선명 ~ 1 부드럽게)")]
    [Range(0f, 1f)] public float FitSmoothness = 0.5f; // 부드러움
    public void SetFitSmoothness(float smoothness) { FitSmoothness = smoothness; }
    [Tooltip("Blender 옷 뚫림 수정 — 몸과 띄울 간격 (mm, 0이면 안 함), 다시 Bake해도 같은 값으로 적용")]
    public float FitClipGap; // 뚫림 수정 간격
    public void SetFitClipGap(float gap) { FitClipGap = gap; }
    [Tooltip("옷 밑의 몸 숨기기 — 몸 법선 방향 이 거리 안에 옷이 있으면 숨김 (cm, 0이면 안 함), 다시 Bake해도 같은 값으로 계산")]
    public float HideBodyDistance; // 몸 숨기기 거리
    [Tooltip("입었을 때 숨길 몸 삼각형 번호 (몸 메쉬 서브메쉬 순서대로 이어 센 번호)")]
    public int[] HiddenBodyTriangles = new int[0]; // 숨길 몸 삼각형
    public void SetBodyHide(int[] triangles, float distance) { HiddenBodyTriangles = triangles; HideBodyDistance = distance; }
    [Tooltip("입는 메쉬 정점마다 가장 가까운 몸 삼각형 번호 — 바깥 옷이 덮는 곳의 이 옷 숨기기에 사용")]
    public int[] VertexBodyTriangles = new int[0]; // 정점별 몸 삼각형
    [Tooltip("이 옷이 덮는 몸 삼각형 번호 (몸 숨기기 거리와 별개, 고정 거리) — 이 옷이 바깥 옷일 때 안쪽 옷 숨기기에 사용")]
    public int[] CoverBodyTriangles = new int[0]; // 덮는 몸 삼각형
    public void SetLayerData(int[] vertexBodyTriangles, int[] coverBodyTriangles) { VertexBodyTriangles = vertexBodyTriangles; CoverBodyTriangles = coverBodyTriangles; }

    private SkinnedMeshRenderer WornSkin; // 몸에 연결된 입는 메쉬 (BindToBody에서 생성)
    private Mesh FittedMesh; // 겉옷을 벗었을 때 복원할 체형별 메쉬
    private ArmorClothCollision ClothCollision; // 착용한 옷의 자세별 몸 충돌


    // 맞춘 결과 저장 — Equip Item Setting에서 호출
    public void SetFit(Mesh wornMesh, string[] boneNames, Vector3 position, Quaternion rotation, FArmorArmPose armLeft, FArmorArmPose armRight)
    {
        WornMesh      = wornMesh;
        WornBoneNames = boneNames;
        FitPosition   = position;
        FitRotation   = rotation;
        FitArm_L      = armLeft;
        FitArm_R      = armRight;
    }

    // 몸의 뼈에 연결 — 바닥용 메쉬를 끄고 입는 메쉬 표시, 없는 뼈가 있으면 연결하지 않고 false
    public bool BindToBody(SkinnedMeshRenderer body, Mesh originalBody = null, bool useClothCollision = true) // useClothCollision — 실행 중 옷-몸 접촉 계산 (좀비는 끔)
    {
        if (WornMesh == null || WornBoneNames == null) return false;

        Dictionary<string, Transform> bodyBones = new Dictionary<string, Transform>();
        foreach (Transform bone in body.bones)
            if (bone != null) bodyBones[bone.name] = bone;

        Transform[] bones = new Transform[WornBoneNames.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            if (bodyBones.TryGetValue(WornBoneNames[i], out bones[i])) continue;

            Debug.LogWarning($"[EquipItem_Armor] 몸에 없는 뼈 — {name}: {WornBoneNames[i]}");
            return false;
        }

        // 바닥용 메쉬 끄기
        Material[] materials = ColliderFitBody != null && ColliderFitMaterials != null && ColliderFitMaterials.Length > 0 ? ColliderFitMaterials : null;
        foreach (MeshRenderer floorRenderer in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (materials == null) materials = floorRenderer.sharedMaterials;
            floorRenderer.enabled = false;
        }

        GameObject wornObject = new GameObject("WornMesh");
        wornObject.transform.SetParent(transform, false);
        wornObject.layer = gameObject.layer;

        SkinnedMeshRenderer skin = wornObject.AddComponent<SkinnedMeshRenderer>();
        Mesh targetBody = originalBody != null ? originalBody : body.sharedMesh;
        EArmorType armorType = ItemData is Item_Armor armor ? armor.ArmorType : EArmorType.Top;
        FittedMesh = ArmorBodyFit.Fit(WornMesh, bones, body, targetBody, armorType, true, ColliderFitBody); // 기준 몸(마네킹)도 다른 몸과 같은 맞춤을 거침
        skin.sharedMesh        = FittedMesh;
        skin.bones             = bones;
        skin.rootBone          = body.rootBone;
        skin.localBounds       = body.localBounds; // 화면 밖 판정을 몸과 같게
        skin.shadowCastingMode = body.shadowCastingMode;
        if (materials != null) skin.sharedMaterials = materials;
        WornSkin = skin;
        ClothCollision = useClothCollision ? AddClothCollision(armorType, skin, body, targetBody) : null; // 매 프레임 계산이라 무거움
        return true;
    }

    // 게임과 맞춤 화면 모두 같은 종류의 옷에 몸 충돌을 적용
    public static ArmorClothCollision AddClothCollision(EArmorType type, SkinnedMeshRenderer garment, SkinnedMeshRenderer body, Mesh originalBody)
    {
        if (type != EArmorType.Top && type != EArmorType.Outer && type != EArmorType.Bottom) return null;
        ArmorClothCollision collision = garment.gameObject.AddComponent<ArmorClothCollision>();
        collision.Initialize(garment, body, originalBody);
        return collision;
    }

    // 바깥 옷이 덮는 곳의 이 옷 숨기기 — cover가 null이면 원래 입는 메쉬 (InventoryComponent/RefreshBodyHide에서 호출)
    public void SetCoveredBy(EquipItem_Armor cover)
    {
        if (WornSkin == null) return; // 몸에 연결 안 됨

        Mesh source = cover == null ? FittedMesh : BodyHide.GetCoveredMesh(FittedMesh, VertexBodyTriangles, cover);
        if (ClothCollision != null) ClothCollision.SetSourceMesh(source);
        else WornSkin.sharedMesh = source;
    }
}
