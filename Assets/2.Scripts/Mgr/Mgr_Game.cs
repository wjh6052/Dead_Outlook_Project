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

    [Header("사망")]
    [Tooltip("사망 후 눈이 감기기 시작할 때까지 대기 시간 (초)")]
    [SerializeField] private float DeathDelay = 5f; // 사망 후 귀환 대기 시간
    [Tooltip("에디터에서 필드 플레이를 멈출 때도 사망 처리 (빌드는 항상 사망 처리)")]
    [SerializeField] private bool DeathOnEditorStop = false;

    private bool IsDeathSaved; // 필드 종료 사망 처리를 이미 했는지
    private bool ShowFieldQuitMessage; // 이번 접속에 강제 종료 메시지를 띄울지

    private const string FieldQuitMessage     = "갑자기 의식을 잃어 눈을 떴습니다"; // 강제 종료 후 접속 메시지
    private const float  FieldQuitMessageTime = 5f;                                // 메시지 표시 시간 (초)

    [Header("캐릭터")]
    [Tooltip("새 게임에서 캐릭터 고르기 창 띄우기 — 끄면 역무원으로 바로 시작")]
    [SerializeField] private bool UseCharacterSelect = false;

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

    // 게임 종료 — 플레이 중 필드에서 나가면 사망 처리, 은신처면 저장 (Alt+F4 · 창 닫기)
    private void OnApplicationQuit()
    {
        if (GameState != EGameState.Play) return;

        bool isDead      = Mgr_PlayerController.Inst.PlayState == EPlayState.Dead;
        bool isDeathQuit = isDead || Mgr_Map.Inst.CurrentMap is MapController_Field;

#if UNITY_EDITOR
        if (!isDeathQuit || !DeathOnEditorStop) return; // 에디터 Stop은 체크했을 때만
#endif

        if (isDeathQuit)
        {
            if (!SaveAsDeath(!isDead, out string error)) Debug.LogError($"[Mgr_Game] 필드 종료 사망 처리 저장 실패 — {error}");
        }
        else if (CanSave && !SaveGame(out string saveError)) Debug.LogError($"[Mgr_Game] 은신처 종료 저장 실패 — {saveError}");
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

        // 3-7. 사운드
        {
            yield return C_LoadingMessage("사운드 준비 중");
            yield return new WaitUntil(() => Mgr_Sound.Inst != null);

            bool soundReady = false;
            yield return StartCoroutine(Mgr_Sound.Inst.C_SoundMgrSetUp(result => soundReady = result)); // 사운드 준비 실행 · 대기
            if (!soundReady) yield break; // 실패 — 알림 · 종료는 Mgr_Sound에서
        }

        // 3-8. 맵
        {
            yield return C_LoadingMessage("맵 준비 중");
            yield return new WaitUntil(() => Mgr_Map.Inst != null);

            bool mapReady = false;
            yield return StartCoroutine(Mgr_Map.Inst.C_MapMgrSetUp(result => mapReady = result)); // 맵 준비 실행 · 대기
            if (!mapReady) yield break; // 실패 — 알림 · 종료는 Mgr_Map에서
        }

        // 3-9. 은신처
        {
            yield return C_LoadingMessage("은신처 준비 중");
            yield return new WaitUntil(() => Mgr_Hideout.Inst != null);

            bool hideoutReady = false;
            yield return StartCoroutine(Mgr_Hideout.Inst.C_HideoutMgrSetUp(result => hideoutReady = result)); // 은신처 준비 실행 · 대기
            if (!hideoutReady) yield break; // 실패 — 알림 · 종료는 Mgr_Hideout에서
        }

        // 3-10. 세이브
        {
            yield return C_LoadingMessage("세이브 준비 중");
            yield return new WaitUntil(() => Mgr_Save.Inst != null);

            bool saveReady = false;
            yield return StartCoroutine(Mgr_Save.Inst.C_SaveMgrSetUp(result => saveReady = result)); // 세이브 준비 실행 · 대기
            if (!saveReady) yield break; // 실패 — 알림 · 종료는 Mgr_Save에서
        }

        // 3-11. 플레이어 데이터 — 저장된 인벤토리 불러오기 (파일 없으면 빈 인벤토리)
        yield return StartCoroutine(C_LoadPlayerData());

        // 3-12. 시간 — 저장된 게임 시간 불러오기 (파일 없으면 시작 시각)
        {
            yield return C_LoadingMessage("시간 준비 중");
            yield return new WaitUntil(() => Mgr_Time.Inst != null);

            bool timeReady = false;
            yield return StartCoroutine(Mgr_Time.Inst.C_TimeMgrSetUp(result => timeReady = result)); // 시간 준비 실행 · 대기
            if (!timeReady) yield break; // 실패 — 알림 · 종료는 Mgr_Time에서
        }

        #endregion


        #region 4. 첫 맵으로 이동

        EScene firstMap = Mgr_Test.IsTestStartOn ? EScene.Test : EScene.Hideout; // 테스트 시작이면 Test_Scene으로 바로
        yield return StartCoroutine(C_LoadMap(firstMap)); // 첫 맵 로드 · 진입까지 대기

        #endregion


        #region 5. 시작 대기

        // 아무 키나 눌러 시작 → 처음 시작은 키 입력 없이 바로 시작 (맵 이동 C_ChangeScene은 그대로 대기)

        #endregion


        #region 6. 로딩창 끄기

        if (Mgr_Test.IsTestStartOn)
        {
            yield return C_SetLoadingScene(false); // 테스트 시작 — 일차 · 시각 연출 건너뜀
        }
        else
        {
            UI_DayFade dayFade = Mgr_UI.Inst.ShowDayFade(); // 일차 · 시각 연출 — 로딩창보다 먼저 띄워 맵이 비치지 않게
            yield return C_SetLoadingScene(false); // 로딩창 씬 끄기 · 해제 대기
            Mgr_Time.Inst.SetForceRun(true); // 연출 동안 시간 흐름 (로딩 중이어도)
            if (dayFade != null) yield return StartCoroutine(dayFade.C_Play(Character_Player.Inst.InventoryComp.HasTimeDevice())); // 검은 화면이 서서히 풀림 (시계 · 휴대폰 없으면 글자 없음)
            Mgr_Time.Inst.SetForceRun(false);
            Mgr_UI.Inst.HideDayFade();
        }
        Mgr_PlayerController.Inst.SetFreeze(false); // 플레이어 고정 해제
        SetGameState(EGameState.Play); // 조작 잠금 해제
        NotifyFieldQuit();             // 강제 종료했으면 메시지 표시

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

        // 출격 · 탈출 — 은신처 철문 소리 (사망 귀환 · 은신처 밖끼리 이동은 없음)
        if (Mgr_PlayerController.Inst.PlayState != EPlayState.Dead && Mgr_Map.Inst.CurrentMap != null)
        {
            bool fromHideout = Mgr_Map.Inst.CurrentMap.Map == EScene.Hideout;
            if (fromHideout && scene != EScene.Hideout)       Mgr_Sound.Inst.Play2D(ESoundType.HideoutDoorOpen);
            else if (!fromHideout && scene == EScene.Hideout) Mgr_Sound.Inst.Play2D(ESoundType.HideoutDoorClose);
        }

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

        // 필드 진입 저장 — 실패하면 알림 후 키 입력 시 게임 종료 (로딩창이 켜져 있을 때)
        if (!SaveFieldEntry(out string entryError))
        {
            yield return C_WaitAnyButton($"출격 저장 실패 — {entryError} (아무 키나 눌러 종료)");
            QuitGame();                              // 키 입력 후 게임 종료
            yield return new WaitUntil(() => false); // 진행 멈춤
        }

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

        // 같은 맵으로 다시 가면 마지막 위치에서 시작 — 맵을 닫기 전에 위치 기억
        bool       sameMap = Mgr_Map.Inst.CurrentMap != null && Mgr_Map.Inst.CurrentMap.Map == scene;
        Transform  player  = Character_Player.Inst.Movement.transform;
        Vector3    lastPos = player.position;
        Quaternion lastRot = player.rotation;

        // 플레이어 인벤토리 저장 — 켜진 맵이 있을 때만 (게임 시작 첫 로드는 건너뜀, 실패는 Mgr_Save에서 기록)
        if (Mgr_Map.Inst.CurrentMap != null)
        {
            Mgr_Save.Inst.BeginSaveSet(); // 인벤토리 · 맵을 한 묶음으로 저장
            if (!Mgr_Save.Inst.SavePlayerInventory(Character_Player.Inst.InventoryComp, out string saveError)
                || !Mgr_Save.Inst.SavePlayerStats(Character_Player.Inst.GetStatSave(), out saveError) // 스탯도 같은 묶음
                || !Mgr_Save.Inst.SaveTime(Mgr_Time.Inst.GetTimeSave(), out saveError))              // 시간도 같은 묶음
            {
                Mgr_Save.Inst.CancelSaveSet();
                yield return C_WaitAnyButton($"플레이어 저장 실패 — {saveError} (아무 키나 눌러 종료)");
                QuitGame();                              // 키 입력 후 게임 종료
                yield return new WaitUntil(() => false); // 진행 멈춤
            }
        }

        yield return StartCoroutine(Mgr_Map.Inst.C_UnloadMapScene(null)); // 저장 · 언로드 대기 (결과는 안 씀 — 실패는 MapController · Mgr_Map에서 기록)

        // 인벤토리 · 맵 저장 확정
        if (!Mgr_Save.Inst.CommitSaveSet(out string commitError))
        {
            yield return C_WaitAnyButton($"저장 실패 — {commitError} (아무 키나 눌러 종료)");
            QuitGame();                              // 키 입력 후 게임 종료
            yield return new WaitUntil(() => false); // 진행 멈춤
        }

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

        if (sameMap) Character_Player.Inst.Movement.Teleport(lastPos, lastRot); // 같은 맵 — 마지막 위치
        else         Mgr_Map.Inst.CurrentMap.OnMapStart();                    // 스폰

        #endregion
    }

    #endregion



    #region 저장 · 불러오기

    // 지금 저장할 수 있는지 — 은신처에서만 (필드에서 끄면 사망 처리), 사망 중 제외
    public bool CanSave => GameState == EGameState.Play && Mgr_PlayerController.Inst.PlayState != EPlayState.Dead && Mgr_Map.Inst.CurrentMap is MapController_Hideout;

    // 종료 · 사망을 파일에 바로 반영할지 — 에디터는 체크했을 때만
    private bool UseDeathSave
    {
        get
        {
#if UNITY_EDITOR
            return DeathOnEditorStop;
#else
            return true;
#endif
        }
    }

    // 바로 저장 — 은신처 맵 데이터 + 플레이어 인벤토리, 실패하면 false + 이유 (SaveAndQuit)
    public bool SaveGame(out string error)
    {
        error = "";
        if (!CanSave) { error = "은신처에서만 저장할 수 있습니다"; return false; }

        MapController_Hideout hideout = (MapController_Hideout)Mgr_Map.Inst.CurrentMap;
        Mgr_Save.Inst.BeginSaveSet(); // 맵 · 인벤토리를 한 묶음으로 저장
        if (!Mgr_Save.Inst.SaveMapData(hideout, out error))                                 { Mgr_Save.Inst.CancelSaveSet(); return false; } // 상자 · 바닥 아이템
        if (!Mgr_Save.Inst.SavePlayerInventory(Character_Player.Inst.InventoryComp, out error)) { Mgr_Save.Inst.CancelSaveSet(); return false; } // 주머니 · 장착
        if (!Mgr_Save.Inst.SavePlayerStats(Character_Player.Inst.GetStatSave(), out error))     { Mgr_Save.Inst.CancelSaveSet(); return false; } // 체력 · 배고픔 · 목마름
        if (!Mgr_Save.Inst.SaveTime(Mgr_Time.Inst.GetTimeSave(), out error))                    { Mgr_Save.Inst.CancelSaveSet(); return false; } // 게임 시간
        return Mgr_Save.Inst.CommitSaveSet(out error);
    }

    // 자동 저장 — 은신처에서 변경이 확정될 때, 실패하면 시스템 메시지
    public void AutoSave()
    {
        if (!CanSave) return;
        if (!SaveGame(out string error)) Mgr_UI.Inst.ShowSystemMessage($"자동 저장 실패 — {error}");
    }

    // 저장 후 종료 — 은신처면 저장 후 종료, 필드면 사망 처리(아이템 손실) 후 저장 · 종료, 저장 실패면 종료 안 함 + 이유 (UI_Menu의 종료 탭)
    public bool SaveAndQuit(out string error)
    {
        error = "";
        if (CanSave) { if (!SaveGame(out error))    return false; } // 은신처
        else         { if (!SaveAsDeath(false, out error)) return false; } // 필드 — 외부 종료는 사망

        QuitGame();
        return true;
    }

    // 필드에서 종료 — 사망처럼 인벤토리를 잃고 필드 · 인벤토리 저장, 다음 시작은 은신처 (SaveAndQuit), isFieldQuit이면 다음 접속 때 메시지
    private bool SaveAsDeath(bool isFieldQuit, out string error)
    {
        error = "";
        if (IsDeathSaved) return true; // 종료 탭에서 이미 처리함

        if (!SaveDeathFiles(isFieldQuit, out error)) return false; // 맵 · 인벤토리 · 스탯 저장 확정

        Character_Player.Inst.InventoryComp.ClearInventory(); // 아이템 손실 (C_PlayerDeath와 같음) — 저장 성공 후 비움
        IsDeathSaved = true;
        return true;
    }

    // 사망 상태를 파일에 저장 — 현재 맵 · 빈 인벤토리 · 최대 스탯 (게임 안의 인벤토리는 그대로)
    private bool SaveDeathFiles(bool isFieldQuit, out string error)
    {
        error = "";
        Mgr_Save.Inst.BeginSaveSet(); // 맵 · 인벤토리를 한 묶음으로 저장
        if (Mgr_Map.Inst.CurrentMap is MapController_Field field
            && !Mgr_Save.Inst.SaveMapData(field, out error))                               { Mgr_Save.Inst.CancelSaveSet(); return false; } // 주운 아이템은 필드에서 사라진 상태 (맵 나갈 때 저장과 같음)
        if (Mgr_Map.Inst.CurrentMap is MapController_Hideout hideout
            && !Mgr_Save.Inst.SaveMapData(hideout, out error))                             { Mgr_Save.Inst.CancelSaveSet(); return false; } // 은신처에서 사망
        if (!Mgr_Save.Inst.SavePlayerInventory(new FPlayerInventorySave { IsFieldQuit = isFieldQuit }, out error)) { Mgr_Save.Inst.CancelSaveSet(); return false; } // 빈 인벤토리
        if (!Mgr_Save.Inst.SavePlayerStats(new FPlayerStatSave { IsFull = true, Character = Character_Player.Inst.Model.CurrentType }, out error)) { Mgr_Save.Inst.CancelSaveSet(); return false; } // 다음 시작은 최대 스탯 (캐릭터는 유지)
        if (!Mgr_Save.Inst.SaveTime(Mgr_Time.Inst.GetTimeSave(), out error))                  { Mgr_Save.Inst.CancelSaveSet(); return false; } // 흐른 시간은 유지
        return Mgr_Save.Inst.CommitSaveSet(out error);
    }

    // 필드 진입 저장 — 파일의 인벤토리를 미리 비움 (탈출해야 다시 저장, 강제 종료 시 장비 손실)
    private bool SaveFieldEntry(out string error)
    {
        error = "";
        if (!(Mgr_Map.Inst.CurrentMap is MapController_Field)) return true; // 필드만

        if (!UseDeathSave) return true; // 에디터는 체크했을 때만

        Mgr_Save.Inst.BeginSaveSet(); // 인벤토리 · 스탯을 한 묶음으로 저장
        if (!Mgr_Save.Inst.SavePlayerInventory(new FPlayerInventorySave { IsFieldQuit = true }, out error)) { Mgr_Save.Inst.CancelSaveSet(); return false; }
        if (!Mgr_Save.Inst.SavePlayerStats(new FPlayerStatSave { IsFull = true, Character = Character_Player.Inst.Model.CurrentType }, out error)) { Mgr_Save.Inst.CancelSaveSet(); return false; } // 강제 종료는 사망과 같음 (캐릭터는 유지)
        if (!Mgr_Save.Inst.SaveTime(Mgr_Time.Inst.GetTimeSave(), out error))                                { Mgr_Save.Inst.CancelSaveSet(); return false; } // 들어간 시각
        return Mgr_Save.Inst.CommitSaveSet(out error);
    }

    // 초기화 — 저장 데이터를 모두 지우고 Mgr_Scene부터 다시 시작 (실패면 false와 이유, UI_Settings)
    public bool ResetGame(out string error)
    {
        if (!Mgr_Save.Inst.DeleteAllSave(out error)) return false;

        Time.timeScale = 1f;                                       // 히트 스톱 중이었어도 정상 속도로
        SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single); // 모든 씬 · 매니저를 처음 상태로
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
        ShowFieldQuitMessage = inventorySave.IsFieldQuit; // 강제 종료 표시 기억

        FPlayerStatSave statSave = Mgr_Save.Inst.LoadPlayerStats(out loadError);
        if (statSave == null)
        {
            yield return C_LoadingMessage($"플레이어 데이터 불러오기 실패 — {loadError}", true); // 실패 표시
            yield return new WaitUntil(() => false);                                            // 진행 멈춤 (로딩창 유지)
        }

        // 처음 시작 (스탯 저장 없음) — 캐릭터 고르기 창, 고를 때까지 대기
        bool isNewGame = !Mgr_Save.Inst.HasPlayerStats();
        if (isNewGame && !UseCharacterSelect) statSave.Character = ECharacterType.StationAttendant; // 고르기 창 끔 — 역무원으로 시작
        else if (isNewGame)
        {
            yield return C_LoadingMessage("캐릭터 선택");
            bool isSelected = false;
            Mgr_UI.Inst.ShowCharacterSelect(Character_Player.Inst.Model.AllModels, type => { statSave.Character = type; isSelected = true; });
            yield return new WaitUntil(() => isSelected);
            Mgr_UI.Inst.HideCharacterSelect();
        }

        if (!Character_Player.Inst.Model.ChangeModel(statSave.Character, out string modelError)) Debug.LogWarning($"[Mgr_Game] 저장된 캐릭터 적용 실패 — {modelError}"); // 저장된 캐릭터 모델
        Character_Player.Inst.ApplyCharacterStat(Character_Player.Inst.Model.CurrentType); // 캐릭터 스탯 배율 — 최대값이 바뀐 뒤 불러와야 안 잘림
        Character_Player.Inst.LoadStats(statSave); // 체력 · 배고픔 · 목마름
        if (isNewGame) Character_Player.Inst.InventoryComp.GiveStartItems(Character_Player.Inst.Model.CurrentType); // 시작 복장 · 휴대폰 (모델을 바꾼 뒤라 새 몸에 입혀짐)
    }

    #endregion



    #region 사망

    // 플레이어 사망 — Character_Player.OnDeath에서 호출
    public void PlayerDeath()
    {
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Dead); // 조작 잠금
        if (UseDeathSave && !SaveDeathFiles(false, out string error)) Debug.LogError($"[Mgr_Game] 사망 저장 실패 — {error}"); // 귀환 전에 꺼져도 사망 유지
        StartCoroutine(C_PlayerDeath()); // 귀환 처리
    }

    // 사망 후 대기 → 아이템 손실 · 은신처 귀환
    private IEnumerator C_PlayerDeath()
    {
        yield return new WaitForSeconds(DeathDelay);

        UI_DeathFade deathFade = Mgr_UI.Inst.ShowDeathFade(); // 눈이 감기며 어두워짐 — 삭제는 귀환 로딩 중 Mgr_UI/Reset
        if (deathFade != null) yield return StartCoroutine(deathFade.C_Play());

        Character_Player.Inst.InventoryComp.ClearInventory(); // 아이템 손실
        ChangeScene(EScene.Hideout);                          // 은신처 귀환
        Character_Player.Inst.Revive();                       // 부활
    }

    // 강제 종료 안내 — 메시지 표시 후 파일의 표시를 지움 (한 번만, C_GameStart)
    private void NotifyFieldQuit()
    {
        if (!ShowFieldQuitMessage) return;

        ShowFieldQuitMessage = false;
        Mgr_UI.Inst.ShowSystemMessage(FieldQuitMessage, FieldQuitMessageTime);
        Mgr_Save.Inst.SavePlayerInventory(Character_Player.Inst.InventoryComp, out _); // 실패는 Mgr_Save에서 기록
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



    #region 히트 스톱

    private Coroutine HitStopCoroutine; // 진행 중인 히트 스톱

    // 히트 스톱 — 게임 시간을 duration초(실제 시간) 동안 멈춤 (Character_Player 암살 찌르는 순간 등)
    public void HitStop(float duration)
    {
        if (HitStopCoroutine != null) StopCoroutine(HitStopCoroutine); // 겹치면 새로 시작
        HitStopCoroutine = StartCoroutine(C_HitStop(duration));
    }

    private IEnumerator C_HitStop(float duration)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale   = 1f;
        HitStopCoroutine = null;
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
