using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 메뉴 탭 종류
public enum EMenuTab
{
    Inventory, // 인벤토리
    Craft,     // 제작
    Info,      // 정보
    Test,      // 테스트 (어드민 전용)
    Settings,  // 설정
}

// 메뉴 탭 패널 공통 — 생성 직후 UI_Menu가 Init 호출
public interface IUI_MenuPanel
{
    void Init(); // 생성 직후 한 번 — 데이터 읽어 그리기
}

// 메뉴 화면 — 열 때 탭 · 하위 패널 초기화
// - 상단 탭 — 누른 탭의 패널만 켬 (패널은 탭을 열 때 생성 · 바꾸거나 닫을 때 삭제)
public class UI_Menu : MonoBehaviour
{
    [Header("탭")]
    [Tooltip("정보 탭 버튼")]     [SerializeField] private Button Info_Tab;
    [Tooltip("인벤토리 탭 버튼")] [SerializeField] private Button Inventory_Tab;
    [Tooltip("제작 탭 버튼")]     [SerializeField] private Button Craft_Tab;
    [Tooltip("테스트 탭 버튼 (어드민일 때만 보임)")] [SerializeField] private Button Test_Tab;
    [Tooltip("설정 탭 버튼")]     [SerializeField] private Button Settings_Tab;    [Tooltip("게임 종료 탭 버튼 (패널 없음 — 누르면 확인 창)")] [SerializeField] private Button Quit_Tab;

    private Dictionary<EMenuTab, MonoBehaviour> PanelPrefabs = new Dictionary<EMenuTab, MonoBehaviour>(); // 탭별 패널 프리팹
    private MonoBehaviour CurrentPanel; // 지금 열린 패널 (없으면 null)
    public EMenuTab       CurrentTab { get; private set; } // 지금 고른 탭


    private void Awake()
    {
        // 탭별 패널 프리팹 — 탭을 추가하면 여기에 한 줄
        LoadPanel<UI_Inventory>(EMenuTab.Inventory, "Prefab/UI/Menu/Inventory/PF_UI_Menu_Inventory");
        LoadPanel<UI_Craft>    (EMenuTab.Craft,     "Prefab/UI/Menu/Craft/PF_UI_Menu_Craft");
        LoadPanel<UI_Info>     (EMenuTab.Info,      "Prefab/UI/Menu/Info/PF_UI_Menu_Info");
        LoadPanel<UI_Test>     (EMenuTab.Test,      "Prefab/UI/Menu/Test/PF_UI_Menu_Test");
        LoadPanel<UI_Settings> (EMenuTab.Settings,  "Prefab/UI/Menu/Settings/PF_UI_Menu_Settings");
        Inventory_Tab.onClick.AddListener(() => ShowTab(EMenuTab.Inventory));
        Craft_Tab.onClick.AddListener(() => ShowTab(EMenuTab.Craft));
        Info_Tab.onClick.AddListener(() => ShowTab(EMenuTab.Info));
        Test_Tab.onClick.AddListener(() => ShowTab(EMenuTab.Test));
        Settings_Tab.onClick.AddListener(() => ShowTab(EMenuTab.Settings));        Quit_Tab.onClick.AddListener(OnClickQuit);
    }

    // 메뉴 열 때 초기화 — 고른 탭의 패널 생성 · 그리기 (탭 안 주면 인벤토리 탭)
    public void Init(EMenuTab tab = EMenuTab.Inventory)
    {
        ShowTab(tab);
    }

    // 메뉴 닫기 — 생성된 패널 삭제 후 메뉴 끔
    public void Close()
    {
        HidePanel();
        gameObject.SetActive(false);
    }

    // 고른 탭의 패널만 켬
    public void ShowTab(EMenuTab tab)
    {
        Craft_Tab.gameObject.SetActive(Mgr_Hideout.Inst.CanBuildHere); // 은신처에서만 제작 탭
        Test_Tab.gameObject.SetActive(Mgr_Test.IsAdminOn);          // 어드민일 때만 테스트 탭
        Inventory_Tab.interactable = tab != EMenuTab.Inventory; // 고른 탭은 눌린 상태
        Craft_Tab.interactable     = tab != EMenuTab.Craft;
        Info_Tab.interactable      = tab != EMenuTab.Info;
        Test_Tab.interactable      = tab != EMenuTab.Test;
        Settings_Tab.interactable  = tab != EMenuTab.Settings;
        if (CurrentPanel != null && CurrentTab == tab) return; // 이미 열린 탭 — 다시 만들지 않음

        HidePanel();
        CurrentTab = tab;
        if (!PanelPrefabs.TryGetValue(tab, out MonoBehaviour prefab)) return; // 프리팹 없음 (Awake에서 에러 로그)

        CurrentPanel = Instantiate(prefab, transform); // 메뉴 바로 아래에 생성
        ((IUI_MenuPanel)CurrentPanel).Init();          // 생성 뒤 그리기
    }

    // 종료 탭 — 은신처면 한 번, 필드면 두 번 확인 후 종료 (저장 · 사망 처리 판단은 Mgr_Game/SaveAndQuit)
    private void OnClickQuit()
    {
        if (Mgr_Game.Inst.CanSave)
        {
            Mgr_UI.Inst.ShowConfirmWindow("게임 종료", "종료하시겠습니까?\n지금까지의 내용은 저장됩니다.", Quit, "종료", "취소");
        }
        else
        {
            Mgr_UI.Inst.ShowConfirmWindow("게임 종료", "종료하시겠습니까?\n외부에서 종료 시 사망 처리됩니다.",
                () => Mgr_UI.Inst.ShowConfirmWindow("게임 종료", "정말 종료하시겠습니까?\n가지고 있는 아이템을 모두 잃습니다.", Quit, "종료", "취소"), // 한 번 더 확인
                "종료", "취소");
        }
    }

    // 종료 실행 — 저장 실패면 종료 안 하고 이유 표시
    private void Quit()
    {
        if (!Mgr_Game.Inst.SaveAndQuit(out string error)) Mgr_UI.Inst.ShowSystemMessage(error);
    }

    // 지금 열린 패널 삭제
    private void HidePanel()
    {
        if (CurrentPanel == null) return;

        Destroy(CurrentPanel.gameObject);
        CurrentPanel = null;
    }

    // 탭 패널 프리팹 불러오기 — 없으면 에러 로그
    private void LoadPanel<T>(EMenuTab tab, string path) where T : MonoBehaviour, IUI_MenuPanel
    {
        T prefab = Resources.Load<T>(path);
        if (prefab == null) { Debug.LogError($"[UI_Menu] 프리팹 없음 — {path}"); return; }

        PanelPrefabs[tab] = prefab;
    }
}
