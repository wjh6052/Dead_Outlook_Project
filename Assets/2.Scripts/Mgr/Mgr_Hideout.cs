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
    public Interactable_Hideout BuildPrefab { get; private set; } // 설치할 상자 프리팹 (해체면 null)
    public MapController_Hideout    BuildMap    { get; private set; } // 설치 중인 은신처 맵 (설치 모드 아니면 null)
    public Interactable_Hideout MoveBox     { get; private set; } // 이동 모드에서 고른 상자 (고르기 전이면 null)

    public int BuildRotation { get; private set; } // 설치물 회전 단계 (0~3, 1단계 = 90도)
    public void RotateBuild() { BuildRotation = (BuildRotation + 1) % 4; }

    public bool IsFreeCraft { get; private set; } // 재료 사용 안 함 — 어드민 테스트용 (저장 안 함, 해체해도 재료 안 돌려줌)
    public void SetFreeCraft(bool isOn) { IsFreeCraft = isOn; }
    private bool UseFreeCraft => IsFreeCraft && Mgr_Test.IsAdminOn; // 어드민일 때만 적용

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

    private const string PrefabRoot = "Prefab/Hideout"; // 가구 프리팹 폴더 (Resources 기준, 종류별 하위 폴더 Box · Fridge · Furniture · Bedding)
    private Dictionary<EHideoutBoxType, Interactable_Hideout> BoxPrefabs; // 제작할 물건별 프리팹 — 처음 찾을 때 PrefabRoot 아래 전부 읽음

    // 종류로 상자 프리팹 찾기 — Prefab/Hideout 아래 어느 폴더든 BoxType으로, 실패하면 null + 이유
    public Interactable_Hideout GetBoxPrefab(EHideoutBoxType type, out string error)
    {
        error = "";
        if (BoxPrefabs == null) LoadBoxPrefabs();

        if (!BoxPrefabs.TryGetValue(type, out Interactable_Hideout prefab)) { error = $"프리팹 없음 — PF_H_{{종류}}_{type} ({PrefabRoot} 아래)"; return null; }
        return prefab;
    }

    // Prefab/Hideout 아래 가구 프리팹을 종류별로 기억 — 같은 종류가 둘이면 경고 후 먼저 찾은 것
    private void LoadBoxPrefabs()
    {
        BoxPrefabs = new Dictionary<EHideoutBoxType, Interactable_Hideout>();
        foreach (GameObject go in Resources.LoadAll<GameObject>(PrefabRoot))
        {
            Interactable_Hideout prefab = go.GetComponent<Interactable_Hideout>();
            if (prefab == null) continue; // 가구가 아닌 프리팹

            if (BoxPrefabs.ContainsKey(prefab.BoxType)) { Debug.LogWarning($"[Mgr_Hideout] 같은 종류 프리팹이 둘 — {prefab.BoxType}: {BoxPrefabs[prefab.BoxType].name} · {go.name}"); continue; }
            BoxPrefabs[prefab.BoxType] = prefab;
        }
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
        if (BuildType == EBuildType.Demolish) // 해체 — 해체 가능한 빈 상자만, 성공하면 해체 결과를 소지품에
        {
            Interactable_Hideout target = BuildMap.DemolishTarget;
            if (target == null) return false; // 바라보는 상자 없음

            FRecipe recipe = Mgr_Item.Inst.GetRecipe(target.BoxType.ToString()); // 삭제 전에 종류로 레시피 찾기
            if (recipe != null && !recipe.CanDemolish) { error = "해체할 수 없는 가구입니다"; return false; } // 시트 D열
            EHideoutBoxType demolishType = target.BoxType;          // 소리용 — 삭제 전에 기억
            Vector3         demolishPos  = target.transform.position;
            if (!BuildMap.RemoveBox(out error)) return false;
            if (!UseFreeCraft) GiveDemolishItems(recipe); // 무료 제작 중엔 안 줌 (공짜 재료 방지)
            PlayBuildSound(demolishType, demolishPos, false);
            return true;
        }

        if (BuildType == EBuildType.Move) // 이동 — 첫 클릭은 상자 고르기, 두 번째 클릭은 옮기기
        {
            if (MoveBox == null)
            {
                Interactable_Hideout target = BuildMap.DemolishTarget;
                if (target == null) return false; // 바라보는 상자 없음

                Interactable_Hideout prefab = GetBoxPrefab(target.BoxType, out error); // 미리보기용
                if (prefab == null) return false;

                MoveBox       = target;
                BuildPrefab   = prefab;
                BuildRotation = target.GridRotation; // 지금 방향에서 시작
                return false; // 고르기만 — 설치 모드 유지
            }

            if (!BuildMap.MoveBox(MoveBox, BuildRotation, out error)) return false;
            PlayBuildSound(MoveBox.BoxType, MoveBox.transform.position, true); // 옮긴 자리에서 설치 소리
            return true;
        }

        // 설치 — 재료 확인 → 설치 → 재료 빼기 (설치 실패면 재료 그대로)
        string furnitureId = BuildPrefab.BoxType.ToString(); // 레시피 시트 A열 이름
        if (!CanCraft(furnitureId, out error)) return false;
        if (!BuildMap.PlaceBox(BuildPrefab, BuildRotation, out Interactable_Hideout placed, out error)) return false;
        if (!UseFreeCraft) ConsumeMaterials(furnitureId); // 무료 제작 — 재료 그대로
        PlayBuildSound(placed.BoxType, placed.transform.position, true);
        return true;
    }

    // 설치 · 해체 소리 — 침낭은 펼치기 · 말기, 나머지 가구는 공통
    private void PlayBuildSound(EHideoutBoxType type, Vector3 position, bool isInstall)
    {
        bool isBag = type == EHideoutBoxType.SleepingBag;
        ESoundType sound = isInstall ? (isBag ? ESoundType.SleepingBagInstall  : ESoundType.FurnitureInstall)
                                     : (isBag ? ESoundType.SleepingBagDemolish : ESoundType.FurnitureDemolish);
        Mgr_Sound.Inst.PlayAt(sound, position);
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
        if (UseFreeCraft) return true; // 무료 제작 — 재료 검사 안 함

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

    // 해체 결과 지급 — 레시피의 해체 아이템(시트 O~X열)을 소지품에, 자리가 없으면 플레이어 앞에 (해체 성공 후 호출)
    private void GiveDemolishItems(FRecipe recipe)
    {
        if (recipe == null) return; // 레시피 없는 가구 — 나오는 것 없음

        foreach (FRecipeMaterial demolishItem in recipe.DemolishItems)
            Character_Player.Inst.InventoryComp.GiveItem(demolishItem.ID, demolishItem.Count); // 최대 스택씩 나눠 넣음 · 남으면 앞에 생성
    }

    // 재료를 찾을 곳 — 플레이어 주머니 · 조끼 · 가방, 은신처면 상자들 (빼는 순서와 같음)
    private List<InventoryData> GetMaterialSources()
    {
        List<InventoryData> sources = new List<InventoryData>();

        InventoryComponent_Player inventory = Character_Player.Inst?.InventoryComp;
        if (inventory != null) sources.AddRange(inventory.GetCarryInventories()); // 옷 주머니 · 조끼 · 가방

        if (Mgr_Map.Inst.CurrentMap is MapController_Hideout hideout)
            foreach (Interactable_Hideout box in hideout.Boxes)
            {
                if (box is Interactable_Hideout_WaterPurifier) continue; // 정수기 물병은 재료로 안 씀 — 직접 옮길 때만
                if (box != null && box is IBoxStorage storage && storage.BoxInventory != null) sources.Add(storage.BoxInventory); // 보관 칸 있는 가구만
            }

        return sources;
    }

    #endregion
}
