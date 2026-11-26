using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 씬 파일 이름 = 열거형 이름 + "_Scene" (예: Hideout → Hideout_Scene)
public enum EScene
{
    Hideout, // 은신처
    Field,   // 필드
    Test
}

// 맵 매니저 — 맵 씬 로드 · 언로드 기능 제공 (실행 시점은 Mgr_Game이 정함)
public class Mgr_Map : MonoBehaviour
{
    public MapController CurrentMap { get; private set; } // 들어가 있는 맵 (null = 없음)

    // (추가 예정) 은신처별 데이터 저장

    public static Mgr_Map Inst { get; private set; }

    private void Awake()
    {
        Inst = this;
    }


    #region 매니저 셋팅

    public IEnumerator C_MapMgrSetUp(Action<bool> onComplete)
    {
        foreach (EScene scene in Enum.GetValues(typeof(EScene)))
        {
            string sceneName = GetSceneName(scene);

            // 씬 확인 — 없으면 알림 후 키 입력 시 게임 종료
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                yield return Mgr_Game.Inst.C_WaitAnyButton($"맵 준비 실패 — {sceneName} 없음 (빌드 목록 확인, 아무 키나 눌러 종료)");
                Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
                yield break;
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







    #region 유틸

    // EScene → 씬 이름
    public static string GetSceneName(EScene scene)
    {
        return scene + "_Scene";
    }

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
