using System.Collections;
using TMPro;
using UnityEngine;

// 로딩 씬 컨트롤러 — 로딩창 화면, Mgr_Game에 등록
public class SceneController_Loading : SceneController
{
    [Tooltip("진행 중인 작업 표시 텍스트 (연결 필수)")]
    [SerializeField] private TextMeshProUGUI Message_TMP;


    #region 등록

    // Mgr_Game에 등록 — Start에서 호출
    protected override void RegisterToMgr()
    {
        Mgr_Game.Inst.SetSceneLoading(this);
    }

    #endregion


    #region 준비

    // 준비 작업 — 결과를 onComplete로 전달
    public override IEnumerator C_SceneSetUp(System.Action<bool> onComplete)
    {
        bool success = true;

        // 로딩 글자 텍스트 확인 (인스펙터 연결 필수) — 없으면 알림(SetMessage가 에러 로그) 후 키 입력 시 게임 종료
        if (Message_TMP == null)
        {
            success = false;
            yield return Mgr_Game.Inst.C_WaitAnyButton("로딩창 준비 실패 — Message_TMP 연결 안 됨 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        onComplete?.Invoke(success);
    }

    #endregion


    #region 해제

    // Mgr_Game에서 해제
    protected override void UnregisterFromMgr()
    {
        if (Mgr_Game.Inst != null) Mgr_Game.Inst.SetSceneLoading(null); // 종료 시 매니저가 먼저 사라질 수 있음
    }

    #endregion


    // 로딩 글자 변경 — Message_TMP는 인스펙터에서 연결 (C_SceneSetUp에서 확인)
    public void SetMessage(string text)
    {
        if (Message_TMP == null)
        {
            Debug.LogError("[SceneController_Loading] Message_TMP를 찾지 못함");
            return;
        }

        Message_TMP.text = text;
    }
}
