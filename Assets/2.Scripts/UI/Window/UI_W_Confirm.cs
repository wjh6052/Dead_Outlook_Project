using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 확인 창 내용 — 메시지 · 예 / 아니오, 예를 누르면 받은 동작 실행 (Mgr_UI/ShowConfirmWindow)
public class UI_W_Confirm : MonoBehaviour, IUI_WindowContent
{
    public UI_Window Window { get; set; }
    [Tooltip("창 내용 크기 (제목 줄 제외)")] [SerializeField] private Vector2 _windowSize = new Vector2(600, 250);
    public Vector2 WindowSize => _windowSize;

    [Tooltip("메시지 텍스트")] [SerializeField] private TextMeshProUGUI Message_TMP;
    [Tooltip("예 버튼")]       [SerializeField] private Button          Yes_Button;
    [Tooltip("아니오 버튼")]   [SerializeField] private Button          No_Button;

    private Action OnYes;    // 예를 누르면 실행할 동작
    private Action OnCancel; // 아니오 · X · 닫기로 취소됐을 때 실행할 동작
    private bool   Confirmed;


    private void Awake()
    {
        Yes_Button.onClick.AddListener(OnClickYes);
        No_Button.onClick.AddListener(OnClickNo);
    }

    // 메시지 · 예 동작 · 버튼 글자 설정 (글자는 버튼 자식 TMP를 바꿈, 안 주면 예 / 아니오)
    public void Init(string message, Action onYes, string yesText = "예", string noText = "아니오", Action onCancel = null)
    {
        Message_TMP.text = message;
        OnYes            = onYes;
        OnCancel         = onCancel;
        Confirmed        = false;

        TMP_Text yesLabel = Yes_Button.GetComponentInChildren<TMP_Text>();
        TMP_Text noLabel  = No_Button.GetComponentInChildren<TMP_Text>();
        if (yesLabel != null) yesLabel.text = yesText;
        if (noLabel  != null) noLabel.text  = noText;
    }

    // 예 — 창 닫고 동작 실행
    private void OnClickYes()
    {
        Confirmed = true;
        Window.WindowClose();
        OnYes?.Invoke();
    }

    // 아니오 — 창만 닫기
    private void OnClickNo()
    {
        Window.WindowClose();
    }

    // 예 없이 창이 닫히면(아니오 · X · Tab 등) 취소 동작 실행
    private void OnDestroy()
    {
        if (!Confirmed) OnCancel?.Invoke();
    }
}
