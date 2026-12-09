using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Mgr_UI : MonoBehaviour
{
    #region 슬롯 설정값

    [Header("슬롯 하이라이트 색상")]
    [SerializeField]
    public Color[] SlotColors = new Color[]
    {
        new Color(1.00f, 1.00f, 1.00f, 0.10f), // Default — 기본
        new Color(0.00f, 1.00f, 0.00f, 0.50f), // Valid   — 배치 가능 (초록)
        new Color(1.00f, 0.00f, 0.00f, 0.50f), // Invalid — 배치 불가 (빨강)
        new Color(1.00f, 1.00f, 0.00f, 0.50f), // Partial — 예비 (노랑)
    };
    public Color GetHighlightColor(ESlotHighlight highlight) => SlotColors[(int)highlight];


    [Header("희귀도 색상")] // Normal / Rare / Epic / Unique / Legendary 순서
    [SerializeField]
    public Color[] RarityColors = new Color[]
    {
        new Color(1.00f, 1.00f, 1.00f), // Normal    — 흰색
        new Color(0.53f, 0.81f, 0.98f), // Rare      — 하늘색
        new Color(0.80f, 0.60f, 1.00f), // Epic      — 연보라
        new Color(1.00f, 1.00f, 0.60f), // Unique    — 연노랑
        new Color(0.56f, 0.93f, 0.56f), // Legendary — 연초록
    };
    public Color GetRarityColor(ERarity rarity) => RarityColors[(int)rarity];


    [Header("슬롯 설정")]
    [SerializeField] public float SlotCellSize = 63f;
    [SerializeField] public float SlotSpacing = 2f;

    #endregion


    [Header("시스템 메시지")]
    [Tooltip("시간을 따로 주지 않았을 때 메시지가 사라지는 시간 (초)")]
    [SerializeField] private float SystemMessageTime = 2f;


    #region UI_Scene

    // UI_Scene의 UI 참조 — SceneController_UI가 보관, Mgr_UI는 전달만 (RegisterUI에서 등록)
    public SceneController_UI SceneUI { get; private set; } // UI_Scene 컨트롤러

    public Canvas MainCanvas => SceneUI.MainCanvas; // 메인 UI 캔버스
    public UI_Menu UI_Menu => SceneUI.UI_Menu; // 메뉴 화면
    public Transform UI_SystemMessageBox => SceneUI.UI_SystemMessageBox; // 시스템 메시지 부모

    #endregion

    private UI_ContextMenu  CurrentContextMenu; // 현재 열린 컨텍스트 메뉴
    private UI_BuildGuide   BuildGuide;         // 지금 떠 있는 설치 모드 키 안내 (없으면 null)
    private UI_FocusTimer   FocusTimer;         // 지금 떠 있는 집중 타이머 (없으면 null)
    private UI_EscapeTimer  EscapeTimer;        // 지금 떠 있는 탈출 타이머 (없으면 null)
    private UI_StruggleGauge StruggleGauge;     // 지금 떠 있는 힘겨루기 게이지 (없으면 null)
    private UI_WorldMap     WorldMap;           // 지금 떠 있는 출격 지도 (없으면 null)
    private UI_Watch        Watch;              // 지금 떠 있는 손목시계 시간 (없으면 null)
    private UI_SleepSelect  SleepSelect;        // 지금 떠 있는 잠잘 시간 고르기 창 (없으면 null)
    private UI_Sleep        Sleep;              // 지금 떠 있는 자는 중 화면 (없으면 null)
    private UI_CharacterSelect CharacterSelect; // 지금 떠 있는 캐릭터 고르기 창 (없으면 null)
    private UI_DayFade      DayFade;            // 지금 떠 있는 일차 · 시각 연출 (없으면 null)
    private UI_DeathFade    DeathFade;          // 지금 떠 있는 사망 연출 (없으면 null)
    private List<UI_Window> OpenWindows = new List<UI_Window>(); // 열려있는 창 목록

    #region UI 프리팹
    public UI_ItemSlot  SlotPrefab      { get; private set; } // 슬롯 프리팹
    public UI_ItemIcon  IconPrefab      { get; private set; } // 아이콘 프리팹
    private UI_Window   WindowPrefab;                         // 창 프리팹
    private UI_SystemMessage SystemMessagePrefab;             // 시스템 메시지 프리팹
    private UI_BuildGuide    BuildGuidePrefab;                // 설치 모드 키 안내 프리팹
    private UI_FocusTimer    FocusTimerPrefab;                // 집중 타이머 프리팹
    private UI_EscapeTimer   EscapeTimerPrefab;               // 탈출 타이머 프리팹
    private UI_StruggleGauge StruggleGaugePrefab;             // 힘겨루기 게이지 프리팹
    private UI_WorldMap      WorldMapPrefab;                  // 출격 지도 프리팹
    private UI_Watch         WatchPrefab;                     // 손목시계 시간 프리팹
    private UI_SleepSelect   SleepSelectPrefab;               // 잠잘 시간 고르기 창 프리팹
    private UI_Sleep         SleepPrefab;                     // 자는 중 화면 프리팹
    private UI_CharacterSelect CharacterSelectPrefab;         // 캐릭터 고르기 창 프리팹
    private UI_DayFade       DayFadePrefab;                   // 일차 · 시각 연출 프리팹
    private UI_DeathFade     DeathFadePrefab;                 // 사망 연출 프리팹
    private UI_W_ItemInfo           ItemInfoPrefab;           // 아이템 정보 창 내용 프리팹
    private UI_W_ContainerInventory ContainerWindowPrefab;    // 가방 창 내용 프리팹
    private UI_W_ItemSplit          ItemSplitPrefab;          // 아이템 분할 창 내용 프리팹
    private UI_W_EatAmount          EatAmountPrefab;          // 먹을 · 마실 양 고르기 창 내용 프리팹
    private UI_ContextMenu          ContextMenuPrefab;        // 우클릭 메뉴 프리팹
    private UI_W_Confirm            ConfirmPrefab;            // 확인 창 내용 프리팹

    public WUI_Interact InteractWUI { get; private set; }

    #endregion


    public static Mgr_UI Inst { get; private set; }


    private void Awake()
    {
        Inst = this;

        // 프리팹
        {
            InteractWUI = Instantiate(Resources.Load<WUI_Interact>("Prefab/WUI/PF_WUI_Interact"));
            SlotPrefab   = Resources.Load<UI_ItemSlot>("Prefab/UI/Menu/Inventory/PF_UI_Item_Slot");
            IconPrefab   = Resources.Load<UI_ItemIcon>("Prefab/UI/Menu/Inventory/PF_UI_Item_Icon");
            WindowPrefab = Resources.Load<UI_Window>("Prefab/UI/Window/PF_UI_Window");
            SystemMessagePrefab = Resources.Load<UI_SystemMessage>("Prefab/UI/PF_UI_SystemMessage");
            BuildGuidePrefab    = Resources.Load<UI_BuildGuide>("Prefab/UI/PF_UI_BuildGuide");
            FocusTimerPrefab    = Resources.Load<UI_FocusTimer>("Prefab/UI/PF_UI_FocusTimer");
            EscapeTimerPrefab   = Resources.Load<UI_EscapeTimer>("Prefab/UI/PF_UI_EscapeTimer");
            StruggleGaugePrefab = Resources.Load<UI_StruggleGauge>("Prefab/UI/PF_UI_StruggleGauge");
            WorldMapPrefab      = Resources.Load<UI_WorldMap>("Prefab/UI/PF_UI_WorldMap");
            WatchPrefab         = Resources.Load<UI_Watch>("Prefab/UI/PF_UI_Watch");
            SleepSelectPrefab   = Resources.Load<UI_SleepSelect>("Prefab/UI/PF_UI_SleepSelect");
            SleepPrefab         = Resources.Load<UI_Sleep>("Prefab/UI/PF_UI_Sleep");
            CharacterSelectPrefab = Resources.Load<UI_CharacterSelect>("Prefab/UI/PF_UI_CharacterSelect");
            DayFadePrefab       = Resources.Load<UI_DayFade>("Prefab/UI/PF_UI_DayFade");
            DeathFadePrefab     = Resources.Load<UI_DeathFade>("Prefab/UI/PF_UI_DeathFade");
            ItemInfoPrefab        = Resources.Load<UI_W_ItemInfo>("Prefab/UI/Window/PF_UI_W_ItemInfo");
            ContainerWindowPrefab = Resources.Load<UI_W_ContainerInventory>("Prefab/UI/Window/PF_UI_W_ContainerInventory");
            ItemSplitPrefab       = Resources.Load<UI_W_ItemSplit>("Prefab/UI/Window/PF_UI_W_ItemSplit");
            EatAmountPrefab       = Resources.Load<UI_W_EatAmount>("Prefab/UI/Window/PF_UI_W_EatAmount");
            ContextMenuPrefab     = Resources.Load<UI_ContextMenu>("Prefab/UI/Menu/Inventory/PF_UI_ContextMenu");
            ConfirmPrefab         = Resources.Load<UI_W_Confirm>("Prefab/UI/Window/PF_UI_W_Confirm");
        }
    }



    // UI 등록 — SceneController_UI.RegisterToMgr에서 호출
    public void RegisterUI(SceneController_UI ui)
    {
        SceneUI = ui;
    }

    // UI 초기화 — SceneController_UI.C_SceneSetUp에서 연결 확인 후 호출
    public void InitUI()
    {

        if (UI_Menu.gameObject.activeSelf)
            UI_Menu.gameObject.SetActive(false);

        ClearSystemMessages(); // 씬에 미리 넣어 둔 메시지 삭제
    }


    // 씬 전환 시 모든 UI 초기화 — Mgr_Game.ChangeScene에서 호출
    public void Reset()
    {
        CloseMenu(); // 메뉴 · 창 · 우클릭 메뉴 · 상호작용 표시

        HideBuildGuide();
        HideFocusTimer();
        HideEscapeTimer();
        HideStruggleGauge();
        HideWatch();
        HideSleepSelect();
        HideSleep();
        HideDeathFade(); // 사망 귀환 — 로딩창이 덮은 뒤 삭제

        // 남은 시스템 메시지 삭제
        if (SceneUI != null) ClearSystemMessages();
    }

    // 메뉴 닫기 — 메뉴 · 창 · 우클릭 메뉴 · 상호작용 표시만 (타이머 · 키 안내 · 시스템 메시지는 그대로, 잡힘 등 조작이 끊길 때)
    public void CloseMenu()
    {
        OnInventory(false);

        if (CurrentContextMenu != null)
        {
            Destroy(CurrentContextMenu.gameObject);
            CurrentContextMenu = null;
        }

        ShowInteractUI(false);
    }

    // 인벤토리 열기 닫기
    public void OnInventory(bool isOn, EMenuTab tab = EMenuTab.Inventory)
    {
        if (isOn) // 조작 상태(UI)는 Mgr_PlayerController.PlayState가 가짐
        {
            UI_Menu.gameObject.SetActive(true);
            UI_Menu.Init(tab);
        }
        else
        {
            UI_Menu.Close(); // 생성된 패널 삭제 후 메뉴 끔
            HideWorldMap();  // 출격 지도도 같이 닫기 (Tab · 닫기 버튼 · 씬 전환)
            HideSleepSelect(); // 잠잘 시간 고르기 창도 같이 닫기

            foreach (UI_Window window in OpenWindows)
                if (window != null) Destroy(window.gameObject);
            OpenWindows.Clear();
        }
    }

    // 드래그중인 아이템 회전
    public void OnRotateItem()
    {
        if (UI_ItemIcon.BeingDragged == null) return;
        UI_ItemIcon.BeingDragged.Rotate();
    }


    // 상호작용 UI 표시 / 숨김
    public void ShowInteractUI(bool show, Interactable target = null, string interactText = "")
    {
        InteractWUI?.Show(show, target, interactText);
    }

    // 상호작용 진행 표시 — 누르고 있기 (0이면 숨김)
    public void SetInteractProgress(float progress)
    {
        if (InteractWUI != null) InteractWUI.SetProgress(progress);
    }

    // 컨텍스트 메뉴 표시 — 기존 메뉴 닫고 새로 스폰
    public void ShowContextMenu(UI_ItemIcon icon, Vector2 position)
    {
        if (CurrentContextMenu != null) Destroy(CurrentContextMenu.gameObject);
        CurrentContextMenu = Instantiate(ContextMenuPrefab, MainCanvas.transform);
        CurrentContextMenu.Init(icon, position);
    }

    // 창 스폰
    public void SpawnWindow(string title, IUI_WindowContent content, bool addToOpenWindows = true)
    {
        UI_Window window = Instantiate(WindowPrefab, MainCanvas.transform);
        window.Init(title, content);
        if (addToOpenWindows) OpenWindows.Add(window);
    }

    // 아이템 정보 창 열기 (UI_ContextMenu의 정보 버튼, from은 아이템이 있는 칸 — 창에서 사용할 때)
    public void ShowItemInfoWindow(Item item, InventoryData from)
    {
        UI_W_ItemInfo content = Instantiate(ItemInfoPrefab);
        content.Init(item, from);
        SpawnWindow(item.Name, content);
    }

    // 가방 창 열기 — 가방 안 칸 표시 (UI_ContextMenu의 열기 버튼 · 공간 없을 때 바닥 가방 줍기), 주머니 있는 옷도
    public void ShowContainerWindow(Item bag)
    {
        UI_W_ContainerInventory content = Instantiate(ContainerWindowPrefab);
        content.Init(bag);
        SpawnWindow(bag.Name, content);
    }

    // 아이템 분할 창 열기 (UI_ContextMenu의 분할 버튼)
    public void ShowSplitWindow(UI_ItemIcon icon)
    {
        UI_W_ItemSplit content = Instantiate(ItemSplitPrefab);
        content.Init(icon);
        SpawnWindow("아이템 분할", content);
    }

    // 먹을 · 마실 양 고르기 창 열기 — 나눠 먹는 음식 (Mgr_PlayerController/UseItem)
    public void ShowEatAmountWindow(Item_Food food, InventoryData from, float? freshness, float defaultRatio, float maxRatio)
    {
        if (EatAmountPrefab == null) { Debug.LogWarning("[Mgr_UI] 양 고르기 창 프리팹 없음 — Prefab/UI/Window/PF_UI_W_EatAmount"); return; }

        UI_W_EatAmount content = Instantiate(EatAmountPrefab);
        content.Init(food, from, freshness, defaultRatio, maxRatio);
        SpawnWindow(food.EatType == EEatType.Drink ? "마실 양" : "먹을 양", content);
    }

    // 확인 창 열기 — 예를 누르면 onYes 실행, 아니오 · X로 닫히면 onCancel 실행, 버튼 글자 바꿀 수 있음 (UI_Menu의 종료 탭)
    public void ShowConfirmWindow(string title, string message, System.Action onYes, string yesText = "예", string noText = "아니오", System.Action onCancel = null)
    {
        if (ConfirmPrefab == null) { Debug.LogWarning("[Mgr_UI] 확인 창 프리팹 없음 — Prefab/UI/Window/PF_UI_W_Confirm"); return; }

        UI_W_Confirm content = Instantiate(ConfirmPrefab);
        content.Init(message, onYes, yesText, noText, onCancel);
        SpawnWindow(title, content);
    }

    // 시스템 메시지 표시 — 화면 가운데 위에 쌓임, time초 뒤 삭제 (안 주면 기본 시간 SystemMessageTime)
    public void ShowSystemMessage(string message, float? time = null)
    {
        if (SystemMessagePrefab == null) { Debug.LogWarning($"[Mgr_UI] 시스템 메시지 프리팹 없음 — {message}"); return; }

        UI_SystemMessage ui = Instantiate(SystemMessagePrefab, UI_SystemMessageBox);
        ui.Init(message, time ?? SystemMessageTime); // 값이 없으면 기본 시간
    }

    // 시스템 메시지 모두 삭제
    private void ClearSystemMessages()
    {
        foreach (Transform message in UI_SystemMessageBox)
            Destroy(message.gameObject);
    }

    // 설치 모드 키 안내 표시 — 없으면 메인 캔버스 아래에 생성
    public void ShowBuildGuide(EBuildType type)
    {
        if (BuildGuidePrefab == null) { Debug.LogWarning("[Mgr_UI] 설치 모드 키 안내 프리팹 없음 — Prefab/UI/PF_UI_BuildGuide"); return; }

        if (BuildGuide == null) BuildGuide = Instantiate(BuildGuidePrefab, MainCanvas.transform);
        BuildGuide.Init(type);
    }

    // 설치 모드 키 안내 삭제
    public void HideBuildGuide()
    {
        if (BuildGuide == null) return;
        Destroy(BuildGuide.gameObject);
        BuildGuide = null;
    }

    // 집중 타이머 표시 — 없으면 메인 캔버스 아래에 생성, 매 프레임 갱신용으로 반환 (프리팹 없으면 null)
    public UI_FocusTimer ShowFocusTimer(float useTime)
    {
        if (FocusTimerPrefab == null) { Debug.LogWarning("[Mgr_UI] 집중 타이머 프리팹 없음 — Prefab/UI/PF_UI_FocusTimer"); return null; }

        if (FocusTimer == null) FocusTimer = Instantiate(FocusTimerPrefab, MainCanvas.transform);
        FocusTimer.Init(useTime);
        return FocusTimer;
    }

    // 집중 타이머 삭제
    public void HideFocusTimer()
    {
        if (FocusTimer == null) return;
        Destroy(FocusTimer.gameObject);
        FocusTimer = null;
    }

    // 탈출 타이머 표시 — 없으면 메인 캔버스 아래에 생성, 매 프레임 갱신용으로 반환 (프리팹 없으면 null)
    public UI_EscapeTimer ShowEscapeTimer()
    {
        if (EscapeTimerPrefab == null) { Debug.LogWarning("[Mgr_UI] 탈출 타이머 프리팹 없음 — Prefab/UI/PF_UI_EscapeTimer"); return null; }

        if (EscapeTimer == null) EscapeTimer = Instantiate(EscapeTimerPrefab, MainCanvas.transform);
        return EscapeTimer;
    }

    // 탈출 타이머 삭제
    public void HideEscapeTimer()
    {
        if (EscapeTimer == null) return;
        Destroy(EscapeTimer.gameObject);
        EscapeTimer = null;
    }

    // 힘겨루기 게이지 표시 — 없으면 메인 캔버스 아래에 생성 (PlayerStruggle/Begin)
    public UI_StruggleGauge ShowStruggleGauge()
    {
        if (StruggleGaugePrefab == null) { Debug.LogWarning("[Mgr_UI] 힘겨루기 게이지 프리팹 없음 — Prefab/UI/PF_UI_StruggleGauge"); return null; }

        if (StruggleGauge == null) StruggleGauge = Instantiate(StruggleGaugePrefab, MainCanvas.transform);
        return StruggleGauge;
    }

    // 힘겨루기 게이지 삭제
    public void HideStruggleGauge()
    {
        if (StruggleGauge == null) return;
        Destroy(StruggleGauge.gameObject);
        StruggleGauge = null;
    }

    // 손목시계 시간 표시 — 없으면 메인 캔버스 아래에 생성, target(손목) 옆을 따라감 (Mgr_PlayerController/OnWatch)
    public void ShowWatch(Transform target)
    {
        if (WatchPrefab == null) { Debug.LogWarning("[Mgr_UI] 손목시계 프리팹 없음 — Prefab/UI/PF_UI_Watch"); return; }
        if (Watch == null) Watch = Instantiate(WatchPrefab, MainCanvas.transform);
        Watch.Init(target);
    }

    // 손목시계 시간 삭제
    public void HideWatch()
    {
        if (Watch == null) return;
        Destroy(Watch.gameObject);
        Watch = null;
    }

    // 잠잘 시간 고르기 창 표시 — 없으면 메인 캔버스 아래에 생성 (PlayerSleep/RequestSleep)
    public void ShowSleepSelect(int maxHours, System.Action<int> onSleep, System.Action onCancel, System.Func<int, FSleepPreview> onPreview = null)
    {
        if (SleepSelectPrefab == null) { Debug.LogWarning("[Mgr_UI] 잠잘 시간 고르기 프리팹 없음 — Prefab/UI/PF_UI_SleepSelect"); onCancel?.Invoke(); return; }
        if (SleepSelect == null) SleepSelect = Instantiate(SleepSelectPrefab, MainCanvas.transform);
        SleepSelect.Init(maxHours, onSleep, onCancel, onPreview);
    }

    // 잠잘 시간 고르기 창 삭제
    public void HideSleepSelect()
    {
        if (SleepSelect == null) return;
        Destroy(SleepSelect.gameObject);
        SleepSelect = null;
    }

    // 자는 중 화면 표시 — 없으면 메인 캔버스 아래에 생성, 갱신용으로 반환 (프리팹 없으면 null, PlayerSleep/C_Sleep)
    public UI_Sleep ShowSleep()
    {
        if (SleepPrefab == null) { Debug.LogWarning("[Mgr_UI] 자는 중 화면 프리팹 없음 — Prefab/UI/PF_UI_Sleep"); return null; }
        if (Sleep == null) Sleep = Instantiate(SleepPrefab, MainCanvas.transform);
        return Sleep;
    }

    // 자는 중 화면 삭제
    public void HideSleep()
    {
        if (Sleep == null) return;
        Destroy(Sleep.gameObject);
        Sleep = null;
    }

    // 캐릭터 고르기 창 표시 — 메인 캔버스 아래에 생성, 로딩창 위에 보임 (Mgr_Game/C_LoadPlayerData), 프리팹 없으면 마네킹으로 바로 진행
    public void ShowCharacterSelect(FCharacterModel[] models, System.Action<ECharacterType> onSelect)
    {
        if (CharacterSelectPrefab == null) { Debug.LogWarning("[Mgr_UI] 캐릭터 고르기 창 프리팹 없음 — Prefab/UI/PF_UI_CharacterSelect"); onSelect?.Invoke(ECharacterType.Mannequin); return; }
        if (CharacterSelect == null) CharacterSelect = Instantiate(CharacterSelectPrefab, MainCanvas.transform);
        CharacterSelect.Init(models, onSelect);
    }

    // 캐릭터 고르기 창 삭제
    public void HideCharacterSelect()
    {
        if (CharacterSelect == null) return;
        Destroy(CharacterSelect.gameObject);
        CharacterSelect = null;
    }

    // 일차 · 시각 연출 표시 — 없으면 메인 캔버스 아래에 생성, 로딩창 위에 보임 (Mgr_Game/C_GameStart · PlayerSleep/C_Sleep), 프리팹 없으면 null
    public UI_DayFade ShowDayFade()
    {
        if (DayFadePrefab == null) { Debug.LogWarning("[Mgr_UI] 일차 연출 프리팹 없음 — Prefab/UI/PF_UI_DayFade"); return null; }
        if (DayFade == null) DayFade = Instantiate(DayFadePrefab, MainCanvas.transform);
        return DayFade;
    }

    // 일차 · 시각 연출 삭제
    public void HideDayFade()
    {
        if (DayFade == null) return;
        Destroy(DayFade.gameObject);
        DayFade = null;
    }

    // 사망 연출 표시 — 없으면 메인 캔버스 아래에 생성, 로딩창 아래 · 다른 UI 위 (Mgr_Game/C_PlayerDeath), 프리팹 없으면 null
    public UI_DeathFade ShowDeathFade()
    {
        if (DeathFadePrefab == null) { Debug.LogWarning("[Mgr_UI] 사망 연출 프리팹 없음 — Prefab/UI/PF_UI_DeathFade"); return null; }
        if (DeathFade == null) DeathFade = Instantiate(DeathFadePrefab, MainCanvas.transform);
        return DeathFade;
    }

    // 사망 연출 삭제
    public void HideDeathFade()
    {
        if (DeathFade == null) return;
        Destroy(DeathFade.gameObject);
        DeathFade = null;
    }

    // 출격 지도 표시 — 없으면 메인 캔버스 아래에 생성 (Mgr_PlayerController/OpenDeployMap)
    public void ShowWorldMap()
    {
        if (WorldMapPrefab == null) { Debug.LogWarning("[Mgr_UI] 출격 지도 프리팹 없음 — Prefab/UI/PF_UI_WorldMap"); return; }

        if (WorldMap == null) WorldMap = Instantiate(WorldMapPrefab, MainCanvas.transform);
    }

    // 출격 지도 삭제
    public void HideWorldMap()
    {
        if (WorldMap == null) return;
        Destroy(WorldMap.gameObject);
        WorldMap = null;
    }

    
}
