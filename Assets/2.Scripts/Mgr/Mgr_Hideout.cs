using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 설치 모드 종류
public enum EBuildType
{
    Install,  // 설치
    Demolish, // 해체
    Move,     // 이동
}

// 은신처 데이터 관리 — Mgr_Scene에 배치
// - 씬 전환과 무관하게 은신처 관련 데이터를 영구 보관
public class Mgr_Hideout : MonoBehaviour
{
    public static Mgr_Hideout Inst { get; private set; }

    public bool CanBuildHere => Mgr_Map.Inst.CurrentMap is MapController_Hideout; // 제작 · 설치 가능한 곳인지 (은신처에서만)

    public EBuildType               BuildType   { get; private set; } // 지금 설치 모드 종류
    public Interactable_Box_Hideout BuildPrefab { get; private set; } // 설치할 상자 프리팹 (해체면 null)
    public MapController_Hideout    BuildMap    { get; private set; } // 설치 중인 은신처 맵 (설치 모드 아니면 null)
    public Interactable_Box_Hideout MoveBox     { get; private set; } // 이동 모드에서 고른 상자 (고르기 전이면 null)

    public int BuildRotation { get; private set; } // 설치물 회전 단계 (0~3, 1단계 = 90도)
    public void RotateBuild() { BuildRotation = (BuildRotation + 1) % 4; }

    private void Awake()
    {
        Inst = this;
    }

    // 준비 — 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기, 은신처 상자 데이터 불러오기 등 추가 예정)
    public IEnumerator C_HideoutMgrSetUp(System.Action<bool> onComplete)
    {
        onComplete?.Invoke(true);
        yield break;
    }

    // 종류로 상자 프리팹 찾기 — Prefab/Hideout/Box/PF_H_Box_{종류}, 실패하면 null + 이유
    public Interactable_Box_Hideout GetBoxPrefab(EHideoutBoxType type, out string error)
    {
        error = "";

        GameObject go = Resources.Load<GameObject>($"Prefab/Hideout/Box/PF_H_Box_{type}");
        if (go == null) { error = $"프리팹 없음 — PF_H_Box_{type}"; return null; }

        Interactable_Box_Hideout prefab = go.GetComponent<Interactable_Box_Hideout>();
        if (prefab == null) { error = $"Interactable_Box_Hideout 없음 — PF_H_Box_{type}"; return null; }

        return prefab;
    }



    // 설치 모드 시작 — 은신처 맵 · 종류 · 설치할 상자 저장, 시작 못 하면 false
    public bool StartBuild(EBuildType buildType, EHideoutBoxType? boxType)
    {
        BuildMap    = Mgr_Map.Inst.CurrentMap as MapController_Hideout;
        if (BuildMap == null) { Debug.LogWarning("[Mgr_Hideout] 은신처 맵 없음 — 설치 모드 시작 안 함"); return false; }

        // 설치 모드 종류
        BuildType     = buildType;
        BuildRotation = 0; // 회전 없이 시작
        MoveBox       = null; // 이동은 고르기부터
        if (buildType != EBuildType.Install) return true; // 해체는 저장할 상자 없음 (이동은 고를 때 정함)

        // 설치할 상자 프리팹
        BuildPrefab = null;

        if (!boxType.HasValue) { Debug.LogWarning("[Mgr_Hideout] 설치할 상자 종류 없음"); return false; }
        BuildPrefab = GetBoxPrefab(boxType.Value, out string error);
        if (BuildPrefab == null) { Debug.LogWarning($"[Mgr_Hideout] 설치 시작 실패 — {error}"); BuildMap = null; return false; }
        return true;
    }

    // 설치 확정 — 설치면 상자 설치 · 해체면 상자 해체 · 이동이면 고르기/옮기기, 성공하면 true (실패 이유는 error로)
    public bool ConfirmBuild(out string error)
    {
        error = "";
        if (BuildMap == null) return false;                                        // 설치 모드 아님
        if (BuildType == EBuildType.Demolish) // 해체 — 빈 상자만, 성공하면 상자 자리에 재료 떨구기
        {
            Interactable_Box_Hideout target = BuildMap.DemolishTarget;
            if (target == null) return false; // 바라보는 상자 없음

            EHideoutBoxType boxType = target.BoxType;            // 삭제 전에 종류 · 위치 저장
            Vector3         center  = target.transform.position;
            if (!BuildMap.RemoveBox(out error)) return false;
            DropMaterials($"Box_{boxType}", center);
            return true;
        }

        if (BuildType == EBuildType.Move) // 이동 — 첫 클릭은 상자 고르기, 두 번째 클릭은 옮기기
        {
            if (MoveBox == null)
            {
                Interactable_Box_Hideout target = BuildMap.DemolishTarget;
                if (target == null) return false; // 바라보는 상자 없음

                Interactable_Box_Hideout prefab = GetBoxPrefab(target.BoxType, out error); // 미리보기용
                if (prefab == null) return false;

                MoveBox       = target;
                BuildPrefab   = prefab;
                BuildRotation = target.GridRotation; // 지금 방향에서 시작
                return false; // 고르기만 — 설치 모드 유지
            }

            return BuildMap.MoveBox(MoveBox, BuildRotation, out error);
        }

        // 설치 — 재료 확인 → 설치 → 재료 빼기 (설치 실패면 재료 그대로)
        string furnitureId = $"Box_{BuildPrefab.BoxType}";
        if (!CanCraft(furnitureId, out error)) return false;
        if (!BuildMap.PlaceBox(BuildPrefab, BuildRotation, out error)) return false;
        ConsumeMaterials(furnitureId);
        return true;
    }

    // 설치 모드 끝 — 은신처 맵 · 설치할 상자 · 회전 비움
    public void EndBuild()
    {
        BuildMap      = null;
        BuildPrefab   = null;
        BuildRotation = 0;
        MoveBox       = null;
    }



    #region 제작

    // 제작 가능한지 — 레시피 · 재료 개수 확인, 안 되면 false + 이유
    public bool CanCraft(string furnitureId, out string error)
    {
        error = "";
        FRecipe recipe = Mgr_Item.Inst.GetRecipe(furnitureId);
        if (recipe == null) { error = $"레시피 없음 — {furnitureId}"; return false; }

        List<InventoryData> sources = GetMaterialSources();
        foreach (FRecipeMaterial material in recipe.Materials)
        {
            int have = 0;
            foreach (InventoryData source in sources) have += source.CountItem(material.ID);

            if (have < material.Count)
            {
                string name = Mgr_Item.Inst.GetItem(material.ID)?.Name ?? material.ID; // 아이템 이름 (없으면 ID)
                error = $"재료 부족 — {name} {have}/{material.Count}";
                return false;
            }
        }
        return true;
    }

    // 재료 보유 개수 — 플레이어 인벤토리 + 은신처 상자 합계
    public int CountMaterial(string id)
    {
        int count = 0;
        foreach (InventoryData source in GetMaterialSources()) count += source.CountItem(id);
        return count;
    }

    // 재료 빼기 — 플레이어 인벤토리 먼저, 모자라면 은신처 상자 (CanCraft 확인 후 호출)
    private void ConsumeMaterials(string furnitureId)
    {
        FRecipe recipe = Mgr_Item.Inst.GetRecipe(furnitureId);
        if (recipe == null) return;

        List<InventoryData> sources = GetMaterialSources();
        foreach (FRecipeMaterial material in recipe.Materials)
        {
            int left = material.Count;
            foreach (InventoryData source in sources)
            {
                if (left <= 0) break;
                left -= source.RemoveItem(material.ID, left);
            }
        }
    }

    private const float DropHeight = 0.5f; // 해체 재료 생성 높이 (상자 바닥 기준, m)
    private const float DropSpread = 0.3f; // 해체 재료 흩어짐 범위 (±, m)

    // 재료 떨구기 — 레시피 재료 전부를 center 주변 바닥에 생성 (MaxStack 넘으면 여러 묶음, 해체 성공 후 호출)
    private void DropMaterials(string furnitureId, Vector3 center)
    {
        FRecipe recipe = Mgr_Item.Inst.GetRecipe(furnitureId);
        if (recipe == null) { Debug.LogWarning($"[Mgr_Hideout] 해체 재료 없음 — 레시피 없음 {furnitureId}"); return; }

        foreach (FRecipeMaterial material in recipe.Materials)
        {
            int left = material.Count;
            while (left > 0)
            {
                Item item = Mgr_Item.Inst.GetItem(material.ID);
                if (item == null) { Debug.LogWarning($"[Mgr_Hideout] 없는 재료 ID: {material.ID}"); break; }

                int amount = item.HasAmount ? Mathf.Min(left, Mathf.Max(1, item.MaxStack)) : 1; // 한 묶음 수량
                if (item.HasAmount) item.SetAmount(amount);

                Vector3 offset = new Vector3(Random.Range(-DropSpread, DropSpread), DropHeight, Random.Range(-DropSpread, DropSpread));
                Mgr_Item.Inst.SpawnItem(item, center + offset); // 현재 맵(은신처)에 생성 · 등록
                left -= amount;
            }
        }
    }

    // 재료를 찾을 곳 — 플레이어 주머니 · 조끼 · 가방, 은신처면 상자들 (빼는 순서와 같음)
    private List<InventoryData> GetMaterialSources()
    {
        List<InventoryData> sources = new List<InventoryData>();

        InventoryComponent_Player inventory = Character_Player.Inst?.InventoryComp;
        if (inventory != null) sources.AddRange(inventory.GetCarryInventories()); // 옷 주머니 · 조끼 · 가방

        if (Mgr_Map.Inst.CurrentMap is MapController_Hideout hideout)
            foreach (Interactable_Box_Hideout box in hideout.Boxes)
                if (box != null && box.BoxInventory != null) sources.Add(box.BoxInventory);

        return sources;
    }

    #endregion
}
