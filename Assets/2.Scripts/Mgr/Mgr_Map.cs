using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 씬 파일 이름 = 열거형 이름 + "_Scene" (예: Hideout → Hideout_Scene)
// 예외: Field → BusanStation_1F_Scene (+ 함께 띄울 씬은 GetSubSceneNames)
// → 이제 Mgr_Map 인스펙터의 맵 씬(MapScenes)에서 지정 — 맵 종류마다 칸 자동 생성
public enum EScene
{
    Hideout, // 은신처
    Field,   // 필드
    Test
}

// 희귀도별 확률 — 필드 버린 아이템이 하루마다 사라질 확률
[Serializable]
public struct FRarityChance
{
    [Tooltip("희귀도")]
    public ERarity Rarity; // 희귀도
    [Tooltip("하루마다 사라질 확률 (0~1)")]
    [Range(0f, 1f)] public float Chance; // 하루 확률
}

// 맵 종류별 씬 — 씬 파일을 끌어다 놓으면 이름이 자동 입력 (빌드에서는 이름으로 로드)
[Serializable]
public struct FMapScene
{
    [Tooltip("맵 종류 — 자동 입력")]
    public EScene Map;
#if UNITY_EDITOR
    [Tooltip("메인 맵 씬 (끌어다 놓기)")]
    public UnityEditor.SceneAsset MainSceneAsset;
    [Tooltip("함께 띄울 씬 (끌어다 놓기)")]
    public UnityEditor.SceneAsset[] SubSceneAssets;
#endif
    [Tooltip("메인 씬 이름 — 자동 입력")]
    public string MainSceneName;
    [Tooltip("함께 띄울 씬 이름 — 자동 입력")]
    public string[] SubSceneNames;

#if UNITY_EDITOR
    // 씬 파일 → 이름 자동 입력 (Mgr_Map.OnValidate)
    public void SyncNames()
    {
        MainSceneName = MainSceneAsset != null ? MainSceneAsset.name : "";
        int subCount = SubSceneAssets != null ? SubSceneAssets.Length : 0;
        SubSceneNames = new string[subCount];
        for (int s = 0; s < subCount; s++)
            SubSceneNames[s] = SubSceneAssets[s] != null ? SubSceneAssets[s].name : "";
    }
#endif
}

// 맵 종류별 씬 묶음 — 맵 종류마다 칸 하나 (인스펙터는 MapSceneTableDrawer)
[Serializable]
public struct FMapSceneTable
{
    [Tooltip("맵 종류별 씬 — 자동 정렬")]
    public FMapScene[] Entries;

    // EScene → 칸 (없으면 false)
    public bool TryGet(EScene scene, out FMapScene result)
    {
        if (Entries != null)
            foreach (FMapScene entry in Entries)
                if (entry.Map == scene) { result = entry; return true; }
        result = default;
        return false;
    }

#if UNITY_EDITOR
    // 맵 종류마다 칸 하나 — 없는 종류 추가 · 지워진 종류 제거 · 열거형 순서 정렬 · 이름 자동 입력 (Mgr_Map.OnValidate)
    public void Sync()
    {
        Array values = Enum.GetValues(typeof(EScene));
        FMapScene[] synced = new FMapScene[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            EScene scene = (EScene)values.GetValue(i);
            if (!TryGet(scene, out FMapScene entry)) entry = new FMapScene { Map = scene }; // 새 맵 종류
            entry.SyncNames();
            synced[i] = entry;
        }
        Entries = synced;
    }
#endif
}

// 맵 매니저 — 맵 씬 로드 · 언로드 기능 제공 (실행 시점은 Mgr_Game이 정함)
public class Mgr_Map : MonoBehaviour
{
    public MapController CurrentMap { get; private set; } // 들어가 있는 맵 (null = 없음)

    [Header("맵 씬")]
    [Tooltip("맵 종류별 메인 씬 · 함께 띄울 씬 — 맵 종류를 추가하면 칸이 자동으로 생김")]
    [SerializeField] private FMapSceneTable MapScenes;

    [field: Header("시체 제거 (필드)")]
    [field: Tooltip("죽은 뒤 시체가 남는 게임 시간 (시) — 지나면 시체와 안의 아이템을 함께 지움 (맵에 들어올 때 · 있는 동안)")]
    [field: SerializeField, Min(1f)] public float CorpseKeepHours { get; private set; } = 72f;
    [field: Tooltip("구역 좀비가 죽은 뒤 그 자리를 새 좀비로 채우는 게임 시간 (시) — 맵에 들어올 때 확인")]
    [field: SerializeField, Min(1f)] public float ZombieRefillHours { get; private set; } = 120f;

    [Header("버린 아이템 제거 (필드)")]
    [Tooltip("희귀도별 하루마다 사라질 확률 — 맵을 불러올 때 지난 일수만큼 굴림, 목록에 없는 희귀도는 안 사라짐")]
    [SerializeField] private System.Collections.Generic.List<FRarityChance> DropRemoveChances = new System.Collections.Generic.List<FRarityChance>
    {
        new FRarityChance { Rarity = ERarity.Normal,    Chance = 0.05f },
        new FRarityChance { Rarity = ERarity.Rare,      Chance = 0.10f },
        new FRarityChance { Rarity = ERarity.Epic,      Chance = 0.20f },
        new FRarityChance { Rarity = ERarity.Unique,    Chance = 0.35f },
        new FRarityChance { Rarity = ERarity.Legendary, Chance = 0.50f },
    };

    // (추가 예정) 은신처별 데이터 저장

    public static Mgr_Map Inst { get; private set; }

    private void Awake()
    {
        Inst = this;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 씬 파일 → 이름 자동 입력
        MapScenes.Sync();
    }
#endif


    #region 매니저 셋팅

    public IEnumerator C_MapMgrSetUp(Action<bool> onComplete)
    {
        foreach (EScene scene in Enum.GetValues(typeof(EScene)))
        {
            // 목록에 없는 맵 종류 — 알림 후 키 입력 시 게임 종료
            if (!TryGetMapScene(scene, out _)) { yield return Mgr_Game.Inst.C_WaitAnyButton($"맵 준비 실패 — {scene} 씬 지정 없음 (Mgr_Map 맵 씬 목록 확인, 아무 키나 눌러 종료)"); Mgr_Game.Inst.QuitGame(); yield break; }

            System.Collections.Generic.List<string> sceneNames = new System.Collections.Generic.List<string> { GetSceneName(scene) }; // 메인 + 함께 띄울 씬
            sceneNames.AddRange(GetSubSceneNames(scene));

            foreach (string sceneName in sceneNames)
            {
                // 씬 확인 — 없으면 알림 후 키 입력 시 게임 종료
                if (!Application.CanStreamedLevelBeLoaded(sceneName))
                {
                    yield return Mgr_Game.Inst.C_WaitAnyButton($"맵 준비 실패 — {sceneName} 없음 (빌드 목록 확인, 아무 키나 눌러 종료)");
                    Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
                    yield break;
                }
            }
        }

        onComplete?.Invoke(true);
    }

    #endregion



    #region 로드

    // 맵 등록 — MapController에서 호출
    public void RegisterMap(MapController controller)
    {
        CurrentMap = controller;
    }

    // 맵 로드 — 씬 로드 → 등록 대기 → C_SceneSetUp 실행 · 대기 (성공 여부를 onComplete로 전달)
    public IEnumerator C_LoadMapScene(EScene scene, Action<bool> onComplete)
    {
        string sceneName = GetSceneName(scene);

        // 1. 씬 로드
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        if (op == null) { Debug.LogError($"[Mgr_Map] 씬 로드 실패 — 빌드 목록 확인: {sceneName}"); onComplete?.Invoke(false); yield break; }
        yield return op;
        Scene loadedScene = SceneManager.GetSceneByName(sceneName); // 방금 연 씬

        // 함께 띄울 씬 로드 (예: 필드 1.5층 · 천장)
        foreach (string subName in GetSubSceneNames(scene))
        {
            AsyncOperation subOp = SceneManager.LoadSceneAsync(subName, LoadSceneMode.Additive);
            if (subOp == null) { Debug.LogError($"[Mgr_Map] 씬 로드 실패 — 빌드 목록 확인: {subName}"); onComplete?.Invoke(false); yield break; }
            yield return subOp;
        }


        // 2. 씬에 켜진 MapController가 있는지 확인 — 없으면 등록될 일이 없어 바로 실패
        bool hasController = false;
        foreach (GameObject root in loadedScene.GetRootGameObjects())
        {
            foreach (MapController controller in root.GetComponentsInChildren<MapController>())
                if (controller.isActiveAndEnabled) { hasController = true; break; }
            if (hasController) break;
        }
        if (!hasController) { Debug.LogError($"[Mgr_Map] 켜진 MapController 없음: {sceneName}"); onComplete?.Invoke(false); yield break; }


        // 3. 방금 연 씬의 MapController 등록 대기 (이전 맵이 남아 있어도 통과하지 않음)
        yield return new WaitUntil(() => CurrentMap != null && CurrentMap.gameObject.scene == loadedScene);
        if (CurrentMap.Map != scene) { Debug.LogError($"[Mgr_Map] 맵 종류 다름 — {scene} 로드했는데 {CurrentMap.Map} 등록됨"); onComplete?.Invoke(false); yield break; }


        // 4. 맵 준비 — C_SceneSetUp 실행 · 대기
        bool ready = false;
        yield return StartCoroutine(CurrentMap.C_SceneSetUp(result => ready = result));

        onComplete?.Invoke(ready);
    }

    #endregion



    #region 언로드

    // 맵 해제 — MapController.UnregisterFromMgr에서 호출
    public void UnregisterMap(MapController controller)
    {
        if (CurrentMap == controller) CurrentMap = null;
    }

    // 맵 언로드 — C_MapExit(맵 데이터 저장) → 씬 언로드 (저장 성공 여부를 onComplete로 전달)
    public IEnumerator C_UnloadMapScene(Action<bool> onComplete)
    {
        if (CurrentMap == null) { onComplete?.Invoke(true); yield break; } // 켜진 맵 없음


        #region 1. 맵 나감 — MapController가 맵 데이터 저장

        bool saved = true;
        yield return CurrentMap.C_MapExit(result => saved = result); // 실행 · 대기

        #endregion


        #region 2. 씬 언로드

        Scene mapScene = CurrentMap.gameObject.scene; // 닫을 맵 씬

        // 함께 띄운 씬 먼저 언로드
        foreach (string subName in GetSubSceneNames(CurrentMap.Map))
        {
            Scene subScene = SceneManager.GetSceneByName(subName);
            if (!subScene.isLoaded) continue;
            AsyncOperation subOp = SceneManager.UnloadSceneAsync(subScene);
            if (subOp == null) { Debug.LogError($"[Mgr_Map] 씬 언로드 실패: {subName}"); onComplete?.Invoke(false); yield break; }
            yield return subOp;
        }

        AsyncOperation op = SceneManager.UnloadSceneAsync(mapScene);
        if (op == null) { Debug.LogError($"[Mgr_Map] 씬 언로드 실패: {mapScene.name}"); onComplete?.Invoke(false); yield break; }
        yield return op;

        #endregion


        #region 3. 해제 확인

        yield return new WaitUntil(() => CurrentMap == null); // MapController.UnregisterFromMgr로 비워짐
        if (mapScene.isLoaded) { Debug.LogError($"[Mgr_Map] 씬이 닫히지 않음: {mapScene.name}"); onComplete?.Invoke(false); yield break; } // 씬이 실제로 닫혔는지 확인

        #endregion


        onComplete?.Invoke(saved);
    }

    #endregion







    #region 버린 아이템 제거

    // 버린 아이템 사라짐 굴리기 — 지난 일수만큼 희귀도 확률로 굴려 사라진 것은 목록에서 빼고, 남은 것은 굴린 시각을 옮김, 사라진 개수 반환 (MapController_Field)
    public int RollDropRemove(System.Collections.Generic.List<FDropItemSave> saves)
    {
        double now     = Mgr_Time.Inst.TotalMinutes;
        int    removed = 0;
        for (int i = saves.Count - 1; i >= 0; i--)
        {
            FDropItemSave save = saves[i];
            if (save.DropTime <= 0.0) continue; // 예전 세이브 — 지금 버린 것으로 (FillDropItems)

            int days = (int)((now - save.DropTime) / 1440.0); // 지난 날 수 (24시간 단위)
            if (days <= 0) continue;

            Item data = Mgr_Item.Inst.GetItemData(save.ID);
            float chance = data != null ? GetDropRemoveChance(data.Rarity) : 0f;

            bool isRemoved = false;
            for (int d = 0; d < days && !isRemoved; d++) isRemoved = UnityEngine.Random.value < chance;
            if (isRemoved) { saves.RemoveAt(i); removed++; continue; }

            save.DropTime += days * 1440.0; // 굴린 만큼 옮김 — 다시 불러와도 두 번 굴리지 않음
            saves[i] = save;
        }
        return removed;
    }

    // 희귀도의 하루 사라질 확률 — 목록에 없으면 0
    private float GetDropRemoveChance(ERarity rarity)
    {
        foreach (FRarityChance entry in DropRemoveChances)
            if (entry.Rarity == rarity) return entry.Chance;
        return 0f;
    }

    #endregion




    #region 유틸

    // EScene → 씬 이름
    public string GetSceneName(EScene scene) => TryGetMapScene(scene, out FMapScene entry) ? entry.MainSceneName : "";

    // EScene → 메인 씬과 함께 띄울 씬 목록
    public string[] GetSubSceneNames(EScene scene) => TryGetMapScene(scene, out FMapScene entry) && entry.SubSceneNames != null ? entry.SubSceneNames : Array.Empty<string>();

    // EScene → 맵 씬 칸 (칸 없으면 false)
    private bool TryGetMapScene(EScene scene, out FMapScene result) => MapScenes.TryGet(scene, out result);

    // EScene → 화면에 보일 맵 이름 (지도 버튼 · 출격 확인 창)
    public static string GetMapName(EScene scene) => scene switch
    {
        EScene.Hideout => "은신처",
        EScene.Field   => "필드",
        _              => scene.ToString(),
    };

    // 씬이 켜져 있지 않을 때만 Additive 로드
    public static void LoadSceneIfNotLoaded(string sceneName)
    {
        if (SceneManager.GetSceneByName(sceneName).isLoaded) return; // 완전히 켜진 씬만 건너뜀
        SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
    }

    #endregion
}
