using UnityEngine;

// 플레이어 캐릭터 종류 — 종류별 모델은 PlayerModel의 Models에서
public enum ECharacterType
{
    Mannequin,        // 마네킹
    StationAttendant, // 역무원
    RailwayPolice,    // 철도경찰
}

// 캐릭터 종류별 모델
[System.Serializable]
public struct FCharacterModel
{
    [Tooltip("캐릭터 종류")]
    public ECharacterType Type;        // 종류
    [Tooltip("모델 프리팹 (Animator · PlayerAnimationEvents · 소켓 포함, 뼈 축은 마네킹과 같아야 함) — 비우면 모델 없음")]
    public GameObject     Prefab;      // 모델
    [Tooltip("옷 밑 몸 숨기기 데이터가 이 몸 메쉬 기준인지 — 아니면 몸 숨기기 안 함")]
    public bool           CanHideBody; // 몸 숨기기 가능
    [Tooltip("PlayerStat_Sheet의 캐릭터 이름 (예: 대학생) — 고르기 창에도 이 이름 표시")]
    public string         SheetName;   // 시트 이름
}

// 플레이어 모델 바꾸기 — 자식 모델을 새 프리팹으로 교체하고 모델을 쓰는 컴포넌트들을 다시 연결 (어드민 테스트 탭)
public class PlayerModel : MonoBehaviour
{
    [Tooltip("캐릭터 종류마다 한 줄")]
    [SerializeField] private FCharacterModel[] Models;
    public FCharacterModel[] AllModels => Models; // 캐릭터 목록 (고르기 창용)
    [field: Tooltip("지금 모델의 캐릭터 종류 — 씬에 놓인 모델과 맞출 것")]
    [field: SerializeField] public ECharacterType CurrentType { get; private set; } = ECharacterType.Mannequin;


    // 캐릭터의 시트 이름 (Sheet Name) — 없으면 null
    public string GetSheetName(ECharacterType type)
    {
        foreach (FCharacterModel model in Models)
            if (model.Type == type) return model.SheetName;
        return null;
    }

    // 모델 바꾸기 — 같은 종류면 그대로, 모델이 없으면 false와 이유
    public bool ChangeModel(ECharacterType type, out string error)
    {
        error = null;
        if (type == CurrentType) return true;

        FCharacterModel entry = default;
        bool found = false;
        foreach (FCharacterModel model in Models)
            if (model.Type == type) { entry = model; found = true; break; }
        if (!found || entry.Prefab == null) { error = $"{type} 모델 없음"; return false; }

        Animator oldAnim = GetComponentInChildren<Animator>();
        Transform oldModel = oldAnim.transform;

        // 새 모델 — 옛 모델 자리에 생성
        GameObject newModel = Instantiate(entry.Prefab, transform);
        newModel.name = entry.Prefab.name;
        newModel.transform.SetLocalPositionAndRotation(oldModel.localPosition, oldModel.localRotation);
        newModel.transform.SetSiblingIndex(oldModel.GetSiblingIndex());
        Animator newAnim = newModel.GetComponent<Animator>();

        // 소켓에 붙은 무기 · 가방 · 조끼를 새 모델의 같은 이름 소켓으로 (로컬 위치 유지)
        MeshComponent mesh = GetComponent<MeshComponent>();
        foreach (Transform oldSocket in new[] { mesh.BackSocket, mesh.HipSocket_R, mesh.HipSocket_L, mesh.ThrowableSocket, mesh.HandSocket_R, mesh.HandSocket_L, mesh.BagSocket, mesh.VestSocket })
        {
            if (oldSocket == null) continue;
            Transform newSocket = MeshComponent.FindChild(newModel.transform, oldSocket.name);
            if (newSocket == null) { Debug.LogWarning($"[PlayerModel] 새 모델에 소켓 없음 — {oldSocket.name}"); continue; }
            while (oldSocket.childCount > 0) oldSocket.GetChild(0).SetParent(newSocket, false);
        }

        // 모델을 쓰는 컴포넌트 다시 연결
        mesh.SetModel(newModel.transform, entry.CanHideBody);
        GetComponent<PlayerAnimator>().RebindModel(newAnim);
        GetComponent<PlayerMovement>().RebindModel(newAnim);
        GetComponent<PlayerSleep>().RebindModel(newModel.transform);

        // 옛 모델 삭제 — 먼저 꺼서 GetComponentInChildren에 안 잡히게
        oldModel.gameObject.SetActive(false);
        Destroy(oldModel.gameObject);

        GetComponent<InventoryComponent_Player>().RebuildArmorObjects(); // 옷을 새 몸에 다시 표시
        CurrentType = type;
        return true;
    }
}
