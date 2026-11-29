using UnityEngine;

// 캐릭터 미리보기 무대 — 모델을 idle로 세우고 전용 카메라로 텍스처에 그림 (UI_CharacterSelect가 생성 · 삭제)
public class CharacterPreview : MonoBehaviour
{
    [Tooltip("미리보기 카메라 — 텍스처에만 그림")] [SerializeField] private Camera    PreviewCamera;
    [Tooltip("모델을 세울 자리 (앞 = 카메라 쪽)")]  [SerializeField] private Transform ModelPoint;


    // 무대 준비 — 모델 생성 (이동 속도 0 = idle) · 시작 복장 입히기, 카메라는 texture에 그림
    public void Init(GameObject modelPrefab, RenderTexture texture, string sheetName, bool canHideBody)
    {
        GameObject model = Instantiate(modelPrefab, ModelPoint);
        model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

        PlayerAnimationEvents events = model.GetComponent<PlayerAnimationEvents>();
        if (events != null) Destroy(events); // 플레이어가 없어 발소리 등 이벤트가 오류 — 미리보기는 자세만

        Animator anim = model.GetComponent<Animator>();
        if (anim != null)
        {
            anim.applyRootMotion = false;        // 제자리
            anim.SetBool("IsGrounded", true);    // 땅에 선 자세 (기본값 false면 떨어지는 자세)
        }

        DressStartItems(model, sheetName, canHideBody);
        PreviewCamera.targetTexture = texture;
    }

    // 시작 복장 입히기 — 옷은 몸 뼈에 연결 · 몸 숨기기 · 겉옷 아래 상의 숨기기, 조끼는 VestSocket (InventoryComponent와 같은 방식)
    private void DressStartItems(GameObject model, string sheetName, bool canHideBody)
    {
        FCharacterStartItem row = InventoryComponent_Player.FindStartEquips(sheetName);
        SkinnedMeshRenderer body = model.GetComponentInChildren<SkinnedMeshRenderer>(); // 옷을 입히기 전에 몸 메쉬부터 (MeshComponent와 같은 방식)
        if (row == null || body == null) return;

        Mesh originalBody = body.sharedMesh;
        System.Collections.Generic.Dictionary<EEquipSlotType, EquipItem_Armor> armors = new System.Collections.Generic.Dictionary<EEquipSlotType, EquipItem_Armor>();
        foreach (FStartEquip equip in row.Equips)
        {
            Item item = Mgr_Item.Inst.GetItem(equip.ID);
            if (item is Item_Armor armorItem)
            {
                EquipItem_Armor armor = InventoryComponent.SpawnArmorOnBody(armorItem, body, originalBody, model);
                if (armor != null) armors[equip.Slot] = armor;
            }
            else if (equip.Slot == EEquipSlotType.Vest && item != null) DressVest(model, item);
        }

        if (canHideBody) body.sharedMesh = BodyHide.GetMesh(originalBody, armors.Values); // 옷 밑의 몸 숨기기
        if (armors.TryGetValue(EEquipSlotType.Top, out EquipItem_Armor top))
        {
            armors.TryGetValue(EEquipSlotType.Outer, out EquipItem_Armor outer);
            top.SetCoveredBy(outer);
        }
    }

    // 조끼를 VestSocket에 표시 — 소켓 · 조끼 컴포넌트가 없으면 생략
    private void DressVest(GameObject model, Item item)
    {
        Transform socket = MeshComponent.FindChild(model.transform, "VestSocket");
        if (socket == null || item.Prefab == null) return;

        GameObject vestObject = Instantiate(item.Prefab, socket);
        EquipItem_Container_Vest vest = vestObject.GetComponent<EquipItem_Container_Vest>();
        if (vest == null) { Destroy(vestObject); return; }

        vest.InitEquip(item, model); // 줍기 · 물리 · 충돌 비활성화
        vest.AttachToHolster(socket);
    }
}
