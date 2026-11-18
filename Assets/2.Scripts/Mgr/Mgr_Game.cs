using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;

public enum EGameState
{
    Play,   // 플레이 중
    Loading // 로딩 중
}

public class Mgr_Game : MonoBehaviour
{

    [Header("GameState")]
    [field: SerializeField] public EGameState GameState { get; private set; } = EGameState.Play;

    [field: Header("어드민")]
    [field: Tooltip("켜면 메뉴에 테스트 탭 표시 (아이템 지급 등)")]
    [field: SerializeField] public bool IsAdmin { get; private set; }

    [Header("사망")]
    [Tooltip("사망 후 은신처 귀환까지 대기 시간 (초)")]
    [SerializeField] private float DeathDelay = 5f; // 사망 후 귀환 대기 시간

    [Header("로딩")]
    [Tooltip("로딩 단계별 대기 시간 (초)")]
    [SerializeField] private float LoadingDelay = 0.2f; // 단계별 대기 시간 (초) — 테스트용

    public SceneController_Loading SceneLoading { get; private set; } // 로딩창
    public void SetSceneLoading(SceneController_Loading loading) { SceneLoading = loading; }

    public static Mgr_Game Inst { get; private set; }

    private void Awake()
    {
        Inst = this;
    }

    private void Start()
    {
        StartCoroutine(C_GameStart());
    }



    #region 게임 시작

    // 게임 시작 — 준비 후 첫 맵으로 이동
    private IEnumerator C_GameStart()
    {
        GameState = EGameState.Loading; // 조작 잠금 (커서 처리는 3-1 이후 SetGameState에서)


        #region 1. Mgr_Scene 외의 씬 정리

        // 미리 열린 씬을 모두 끄고 3번에서 순서대로 다시 로드
        List<AsyncOperation> unloads = new List<AsyncOperation>();
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene == gameObject.scene) continue; // Mgr_Scene 유지
            if (!scene.isLoaded) continue;           // 꺼진 씬 건너뜀
            unloads.Add(SceneManager.UnloadSceneAsync(scene));
        }
        foreach (AsyncOperation unload in unloads)
            yield return unload;                     // 언로드 대기

        #endregion


        #region 2. 로딩창 켜기

        yield return C_SetLoadingScene(true); // 로딩창 씬 켜기 · 등록 대기

        #endregion


        #region 3. 매니저 준비 확인

        // 3-1. 카메라 — 확인 후 Camera_Scene 로드
        {
            yield return C_LoadingMessage("카메라 준비 중");
            yield return new WaitUntil(() => Mgr_Camera.Inst != null);
            Mgr_Map.LoadSceneIfNotLoaded("Camera_Scene"); // 카메라 씬 켜기
            yield return new WaitUntil(() => Mgr_Camera.Inst.SceneCamera != null); // 카메라 씬 등록 대기

            bool cameraReady = false;
            yield return StartCoroutine(Mgr_Camera.Inst.SceneCamera.C_SceneSetUp(result => cameraReady = result)); // 카메라 준비 실행 · 대기
            if (!cameraReady) yield break; // 실패 — 알림 · 종료는 SceneController_Camera에서

            SetGameState(EGameState.Loading); // 카메라 준비 후 상태 처리 (커서 잠금)
        }

        // 3-2. 아이템
        {           
            yield return C_LoadingMessage("아이템 준비 중");
            yield return new WaitUntil(() => Mgr_Item.Inst != null);

            bool itemReady = false;
            yield return StartCoroutine(Mgr_Item.Inst.C_ItemMgrSetUp(result => itemReady = result)); // 아이템 준비 실행 · 대기
            if (!itemReady) yield break; // 실패 — 알림 · 종료는 Mgr_Item에서
        }

        // 3-3. 입력
        {
            yield return C_LoadingMessage("입력 준비 중");
            yield return new WaitUntil(() => Mgr_Input.Inst != null);

            bool inputReady = false;
            yield return StartCoroutine(Mgr_Input.Inst.C_InputMgrSetUp(result => inputReady = result)); // 입력 준비 실행 · 대기
            if (!inputReady) yield break; // 실패 — 알림 · 종료는 Mgr_Input에서
        }

        // 3-4. 플레이어 컨트롤러 — 확인 후 Player_Scene 로드
        {
            yield return C_LoadingMessage("플레이어 준비 중");
            yield return new WaitUntil(() => Mgr_PlayerController.Inst != null);
            Mgr_Map.LoadSceneIfNotLoaded("Player_Scene");
            yield return new WaitUntil(() => Character_Player.Inst != null); // 플레이어 생성 대기
            Mgr_PlayerController.Inst.SetFreeze(true);                       // 플레이어 고정
            Mgr_Camera.Inst.SetTarget(Character_Player.Inst.CameraTarget);  // 카메라를 플레이어에게 설정
        }

        // 3-5. UI — 확인 후 UI_Scene 로드
        {
            yield return C_LoadingMessage("UI 준비 중");
            yield return new WaitUntil(() => Mgr_UI.Inst != null);
            Mgr_Map.LoadSceneIfNotLoaded("UI_Scene");
            yield return new WaitUntil(() => Mgr_UI.Inst.SceneUI != null); // UI 등록 대기

            bool uiReady = false;
            yield return StartCoroutine(Mgr_UI.Inst.SceneUI.C_SceneSetUp(result => uiReady = result)); // UI 준비 실행 · 대기
            if (!uiReady) yield break; // 실패 — 알림 · 종료는 SceneController_UI에서
        }

        // 3-6. 소음
        {
            yield return C_LoadingMessage("소음 준비 중");
            yield return new WaitUntil(() => Mgr_Noise.Inst != null);

            bool noiseReady = false;
            yield return StartCoroutine(Mgr_Noise.Inst.C_NoiseMgrSetUp(result => noiseReady = result)); // 소음 준비 실행 · 대기
            if (!noiseReady) yield break; // 실패 — 알림 · 종료는 Mgr_Noise에서
        }

        // 3-7. 맵
        {
            yield return C_LoadingMessage("맵 준비 중");
            yield return new WaitUntil(() => Mgr_Map.Inst != null);

            bool mapReady = false;
            yield return StartCoroutine(Mgr_Map.Inst.C_MapMgrSetUp(result => mapReady = result)); // 맵 준비 실행 · 대기
            if (!mapReady) yield break; // 실패 — 알림 · 종료는 Mgr_Map에서
        }

        // 3-8. 은신처
        {
            yield return C_LoadingMessage("은신처 준비 중");
            yield return new WaitUntil(() => Mgr_Hideout.Inst != null);

            bool hideoutReady = false;
            yield return StartCoroutine(Mgr_Hideout.Inst.C_HideoutMgrSetUp(result => hideoutReady = result)); // 은신처 준비 실행 · 대기
            if (!hideoutReady) yield break; // 실패 — 알림 · 종료는 Mgr_Hideout에서
        }

        // 3-9. 세이브
        {
            yield return C_LoadingMessage("세이브 준비 중");
            yield return new WaitUntil(() => Mgr_Save.Inst != null);

            bool saveReady = false;
            yield return StartCoroutine(Mgr_Save.Inst.C_SaveMgrSetUp(result => saveReady = result)); // 세이브 준비 실행 · 대기
            if (!saveReady) yield break; // 실패 — 알림 · 종료는 Mgr_Save에서
        }

        // 3-10. 플레이어 데이터 — 저장된 인벤토리 불러오기 (파일 없으면 빈 인벤토리)
        yield return StartCoroutine(C_LoadPlayerData());

        #endregion


        #region 4. 첫 맵으로 이동

        yield return StartCoroutine(C_LoadMap(EScene.Hideout)); // 첫 맵 로드 · 진입까지 대기

        #endregion


        #region 5. 시작 대기

        yield return C_WaitAnyButton(); // 아무 키나 눌러 시작

        #endregion


        #region 6. 로딩창 끄기

        yield return C_SetLoadingScene(false); // 로딩창 씬 끄기 · 해제 대기
        Mgr_PlayerController.Inst.SetFreeze(false); // 플레이어 고정 해제
        SetGameState(EGameState.Play); // 조작 잠금 해제

        #endregion


        #region 7. 테스트 시작

        Mgr_Test.Inst?.OnSceneStart(); // 테스트 매니저가 있으면 시작 작업 실행

        #endregion

    }

    #endregion



    #region 씬 전환

    // 씬 전환 — 전환 중이면 무시
    public void ChangeScene(EScene scene)
    {
        if (GameState == EGameState.Loading) return; // 0. 중복 전환 방지
        StartCoroutine(C_ChangeScene(scene));
    }

    // 씬 전환 — 로딩 시작 → 조작 설정 → 맵 바꾸기 → 시작 대기 → 로딩 끝
    private IEnumerator C_ChangeScene(EScene scene)
    {
        #region 1. 로딩 시작

        SetGameState(EGameState.Loading);                        // 조작 잠금
        yield return C_SetLoadingScene(true);                    // 로딩창 켜기 · 등록 대기

        #endregion


        #region 2. 조작 설정

        yield return C_LoadingMessage("조작 설정 중");            // 로딩 글자
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Play); // 조작 상태 초기화 (UI 닫힘 · 사망 후 귀환)
        Mgr_PlayerController.Inst.SetFreeze(true);               // 플레이어 고정
        Mgr_UI.Inst.Reset();                                     // UI 초기화

        #endregion


        #region 3. 맵 바꾸기

        yield return StartCoroutine(C_LoadMap(scene));

        #endregion


        #region 4. 시작 대기

        yield return C_WaitAnyButton();                          // 아무 키나 눌러 시작

        #endregion


        #region 5. 로딩 끝

        yield return C_SetLoadingScene(false);                   // 로딩창 끄기 · 해제 대기
        Mgr_PlayerController.Inst.SetFreeze(false);              // 플레이어 고정 해제
        SetGameState(EGameState.Play);                           // 조작 잠금 해제

        #endregion
    }

    // 맵 바꾸기 — 이전 맵 언로드 → 목적지 맵 로드 → 진입 (C_ChangeScene · C_GameStart에서 호출)
    private IEnumerator C_LoadMap(EScene scene)
    {
        #region 1. 이전 맵 정리 — 데이터 저장 / 씬 언로드

        yield return C_LoadingMessage("맵 정리 중");                                          // 로딩 글자

        // 플레이어 인벤토리 저장 — 켜진 맵이 있을 때만 (게임 시작 첫 로드는 건너뜀, 실패는 Mgr_Save에서 기록)
        if (Mgr_Map.Inst.CurrentMap != null)
            Mgr_Save.Inst.SavePlayerInventory(Character_Player.Inst.InventoryComp, out _);

        yield return StartCoroutine(Mgr_Map.Inst.C_UnloadMapScene(null)); // 저장 · 언로드 대기 (결과는 안 씀 — 실패는 MapController · Mgr_Map에서 기록)

        #endregion


        #region 2. 목적지 맵 준비 — 씬 로드 / 데이터 불러오기

        bool loaded = false;
        yield return C_LoadingMessage("맵 불러오는 중");                                             // 로딩 글자
        yield return StartCoroutine(Mgr_Map.Inst.C_LoadMapScene(scene, result => loaded = result)); // 로드 · 등록 대기
        if (!loaded)
        {
            yield return C_LoadingMessage("맵 불러오기 실패", true); // 실패 표시
            yield return new WaitUntil(() => false);                // 진행 멈춤 (로딩창 유지)
        }

        #endregion


        #region 3. 맵 진입

        Mgr_Map.Inst.CurrentMap.OnMapStart();                              // 스폰

        #endregion
    }

    #endregion



    #region 저장 · 불러오기

    // 지금 저장할 수 있는지 — 은신처에서만 (필드에서 끄면 사망 처리)
    public bool CanSave => GameState == EGameState.Play && Mgr_Map.Inst.CurrentMap is MapController_Hideout;

    // 바로 저장 — 은신처 맵 데이터 + 플레이어 인벤토리, 실패하면 false + 이유 (SaveAndQuit)
    public bool SaveGame(out string error)
    {
        error = "";
        if (!CanSave) { error = "은신처에서만 저장할 수 있습니다"; return false; }

        MapController_Hideout hideout = (MapController_Hideout)Mgr_Map.Inst.CurrentMap;
        if (!Mgr_Save.Inst.SaveMapData(hideout, out error))                                 return false; // 상자 · 바닥 아이템
        if (!Mgr_Save.Inst.SavePlayerInventory(Character_Player.Inst.InventoryComp, out error)) return false; // 주머니 · 장착
        return true;
    }

    // 저장 후 종료 — 은신처면 저장 후 종료, 필드면 사망 처리(아이템 손실) 후 저장 · 종료, 저장 실패면 종료 안 함 + 이유 (UI_Menu의 종료 탭)
    public bool SaveAndQuit(out string error)
    {
        error = "";
        if (CanSave) { if (!SaveGame(out error))    return false; } // 은신처
        else         { if (!SaveAsDeath(out error)) return false; } // 필드 — 외부 종료는 사망

        QuitGame();
        return true;
    }

    // 필드에서 종료 — 사망처럼 인벤토리를 잃고 필드 · 인벤토리 저장, 다음 시작은 은신처 (SaveAndQuit)
    private bool SaveAsDeath(out string error)
    {
        error = "";
        Character_Player.Inst.InventoryComp.ClearInventory(); // 아이템 손실 (C_PlayerDeath와 같음)

        if (Mgr_Map.Inst.CurrentMap is MapController_Field field
            && !Mgr_Save.Inst.SaveMapData(field, out error))                                    return false; // 주운 아이템은 필드에서 사라진 상태 (맵 나갈 때 저장과 같음)
        if (!Mgr_Save.Inst.SavePlayerInventory(Character_Player.Inst.InventoryComp, out error)) return false; // 빈 인벤토리
        return true;
    }

    // 플레이어 데이터 불러오기 — 저장된 인벤토리로 채움 (파일 없으면 빈 인벤토리, 읽기 실패면 로딩창에 표시 후 멈춤) (C_GameStart)
    private IEnumerator C_LoadPlayerData()
    {
        yield return C_LoadingMessage("플레이어 데이터 불러오는 중");

        FPlayerInventorySave inventorySave = Mgr_Save.Inst.LoadPlayerInventory(out string loadError);
        if (inventorySave == null)
        {
            yield return C_LoadingMessage($"플레이어 데이터 불러오기 실패 — {loadError}", true); // 실패 표시
            yield return new WaitUntil(() => false);                                            // 진행 멈춤 (로딩창 유지)
        }
        Character_Player.Inst.InventoryComp.LoadInventory(inventorySave);
    }

    #endregion



    #region 사망

    // 플레이어 사망 — Character_Player.OnDeath에서 호출
    public void PlayerDeath()
    {
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Dead); // 조작 잠금
        StartCoroutine(C_PlayerDeath()); // 귀환 처리
    }

    // 사망 후 대기 → 아이템 손실 · 은신처 귀환
    private IEnumerator C_PlayerDeath()
    {
        yield return new WaitForSeconds(DeathDelay);

        Character_Player.Inst.InventoryComp.ClearInventory(); // 아이템 손실
        ChangeScene(EScene.Hideout);                          // 은신처 귀환
        Character_Player.Inst.Revive();                       // 부활
    }

    #endregion



    #region 게임 상태

    // 게임 상태 변경 — 상태별 커서 · 로딩창 처리
    public void SetGameState(EGameState newGameState)
    {
        GameState = newGameState;

        switch (GameState)
        {
            case EGameState.Play:
                {
                    Mgr_Camera.Inst.SetCursorLock(true); // 커서 숨김
                }
                break;
            case EGameState.Loading:
                {
                    Mgr_Camera.Inst.SetCursorLock(false); // 커서 보임
                }
                break;
        }
    }

    // 게임 종료 — 에디터에서는 플레이 중지
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    #endregion



    #region 로딩창

    // 로딩창 씬 켜기 · 끄기 — 켤 때는 등록 후 C_SceneSetUp까지 실행 · 대기 (true: 켜기 / false: 끄기)
    public IEnumerator C_SetLoadingScene(bool isOn)
    {
        if (isOn)
        {
            if (SceneLoading != null) yield break; // 이미 켜짐

            // 1. 씬 로드
            AsyncOperation op = SceneManager.LoadSceneAsync("Loading_Scene", LoadSceneMode.Additive);
            if (op == null) { Debug.LogError("[Mgr_Game] 로딩창 씬 로드 실패 — 빌드 목록 확인: Loading_Scene"); yield break; }
            yield return op;

            // 2. 등록 대기 — SceneController_Loading이 Start에서 등록
            yield return new WaitUntil(() => SceneLoading != null);

            // 3. 로딩창 준비 — C_SceneSetUp 실행 · 대기, 결과 확인
            bool ready = false;
            yield return StartCoroutine(SceneLoading.C_SceneSetUp(result => ready = result));
            if (!ready) Debug.LogError("[Mgr_Game] 로딩창 준비 실패");
        }
        else
        {
            Scene loadingScene = SceneManager.GetSceneByName("Loading_Scene");
            if (loadingScene.isLoaded) yield return SceneManager.UnloadSceneAsync(loadingScene);
            yield return new WaitUntil(() => SceneLoading == null); // 해제 확인
        }
    }

    // 로딩 글자 변경 후 LoadingDelay만큼 대기 (skipDelay가 true면 대기 없음)
    private IEnumerator C_LoadingMessage(string text, bool skipDelay = false)
    {
        SceneLoading.SetMessage(text);
        if (skipDelay) yield break;
        yield return new WaitForSeconds(LoadingDelay);
    }

    // 아무 버튼이나 눌러 시작 — 안내 표시 후 새로 눌린 버튼이 있을 때까지 대기 (message가 있으면 그 글자로 표시, 로딩창이 켜져 있어야 함)
    public IEnumerator C_WaitAnyButton(string message = "")
    {
        string text = message != "" ? message : "아무 키나 눌러 시작";
        yield return C_LoadingMessage(text, true); // 대기 없이 바로 감지 시작

        bool isPressed = false;
        InputSystem.onAnyButtonPress.CallOnce(_ => isPressed = true); // 이 시점 이후 눌린 버튼 하나만 받음
        yield return new WaitUntil(() => isPressed);
    }

    #endregion
}
