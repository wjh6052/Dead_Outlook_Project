using System.Collections;
using UnityEngine;

// UI 씬 컨트롤러 — UI 참조를 모아 Mgr_UI에 전달
public class SceneController_UI : SceneController
{
    [Header("캔버스")]
    [Tooltip("메인 UI 캔버스")]
    public Canvas         MainCanvas;

    [Header("메뉴")]
    [Tooltip("메뉴 화면 (탭 · 인벤토리 · 제작)")]
    public UI_Menu        UI_Menu;

    [Header("시스템 메시지")]
    [Tooltip("시스템 메시지 부모 (화면 가운데 위, Vertical Layout Group)")]
    public Transform      UI_SystemMessageBox;


    #region 등록

    // Mgr_UI에 등록 — Start에서 호출
    protected override void RegisterToMgr()
    {
        Mgr_UI.Inst.RegisterUI(this);
    }

    #endregion


    #region 준비

    // 준비 작업 — UI 참조 확인, 결과를 onComplete로 전달
    public override IEnumerator C_SceneSetUp(System.Action<bool> onComplete)
    {
        bool success = true;

        // UI 참조 확인 — 빠졌으면 알림 후 키 입력 시 게임 종료
        if (MainCanvas == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("UI 준비 실패 — MainCanvas 연결 안 됨 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }
        if (UI_Menu == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("UI 준비 실패 — UI_Menu 연결 안 됨 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }
        if (UI_SystemMessageBox == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("UI 준비 실패 — UI_SystemMessageBox 연결 안 됨 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        Mgr_UI.Inst.InitUI(); // 연결 확인이 끝난 뒤 UI 초기화

        onComplete?.Invoke(success);
    }

    #endregion
}
