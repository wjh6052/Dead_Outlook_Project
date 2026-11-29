using UnityEngine;
using UnityEngine.UI;

// 설정 탭 패널 — 안의 항목들(음량 줄 등)을 열 때 한 번 그림 (항목이 늘면 변수 하나 · Init 한 줄 추가)
public class UI_Settings : MonoBehaviour, IUI_MenuPanel
{
    [Header("항목")]
    [Tooltip("음량 줄 (마스터 · 효과음 · 배경음 · UI)")] [SerializeField] private UI_VolumeSlider[] VolumeSliders;
    [Tooltip("초기화 버튼 — 두 번 확인 후 저장 데이터 전체 삭제 · 다시 시작")] [SerializeField] private Button Reset_Button;


    // 설정 탭 열 때 — 항목마다 그리기 (UI_Menu에서 생성 직후 호출)
    public void Init()
    {
        foreach (UI_VolumeSlider slider in VolumeSliders) slider.Init();
        Reset_Button.onClick.AddListener(OnClickReset);
    }

    // 초기화 버튼 — 두 번 확인 (삭제 · 다시 시작은 Mgr_Game/ResetGame)
    private void OnClickReset()
    {
        Mgr_UI.Inst.ShowConfirmWindow("초기화", "모든 저장 데이터가 삭제되고\n처음부터 다시 시작합니다.",
            () => Mgr_UI.Inst.ShowConfirmWindow("초기화", "정말 초기화하시겠습니까?\n되돌릴 수 없습니다.", ResetGame, "초기화", "취소"), // 한 번 더 확인
            "초기화", "취소");
    }

    // 초기화 실행 — 실패면 이유 표시
    private void ResetGame()
    {
        if (!Mgr_Game.Inst.ResetGame(out string error)) Mgr_UI.Inst.ShowSystemMessage(error);
    }
}
