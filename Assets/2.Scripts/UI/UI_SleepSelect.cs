using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 잠잘 시간 고르기 창 — 슬라이더로 시간(10분 단위) · 잠자기 · 취소 (PlayerSleep/RequestSleep이 Mgr_UI로 생성), 표시만
public class UI_SleepSelect : MonoBehaviour
{
    [Tooltip("시간 슬라이더 (10분 칸 수)")] [SerializeField] private Slider          Hours_Slider;
    [Tooltip("고른 시간 글자")]             [SerializeField] private TextMeshProUGUI Hours_TMP;
    [Tooltip("예상 체력 · 배고픔 · 목마름")] [SerializeField] private TextMeshProUGUI Preview_TMP;
    [Tooltip("잠자기 버튼")]                [SerializeField] private Button          Sleep_Button;
    [Tooltip("취소 버튼")]                  [SerializeField] private Button          Cancel_Button;
    [Tooltip("−1시간 버튼")]                [SerializeField] private Button          MinusHour_Button;
    [Tooltip("−10분 버튼")]                 [SerializeField] private Button          MinusTen_Button;
    [Tooltip("+10분 버튼")]                 [SerializeField] private Button          PlusTen_Button;
    [Tooltip("+1시간 버튼")]                [SerializeField] private Button          PlusHour_Button;

    private System.Action<int>             OnSleep;   // 잠자기 — 고른 시간 (분) 전달
    private System.Action                  OnCancel;  // 취소
    private System.Func<int, FSleepPreview> OnPreview; // 선택한 시간(분)의 예상 스탯 계산

    private const int StepMinutes = 10; // 슬라이더 한 칸 (분)


    // 창 준비 — 10분 ~ maxHours 시간 (10분 단위), 버튼은 넘겨받은 동작으로
    public void Init(int maxHours, System.Action<int> onSleep, System.Action onCancel, System.Func<int, FSleepPreview> onPreview = null)
    {
        OnSleep   = onSleep;
        OnCancel  = onCancel;
        OnPreview = onPreview;

        int steps = maxHours * 60 / StepMinutes;
        Hours_Slider.wholeNumbers = true;
        Hours_Slider.minValue     = 1;
        Hours_Slider.maxValue     = steps;
        Hours_Slider.value        = Mathf.Min(8 * 60 / StepMinutes, steps); // 기본 8시간
        Hours_Slider.onValueChanged.RemoveAllListeners();
        Hours_Slider.onValueChanged.AddListener(_ => ShowHours());
        Sleep_Button.onClick.RemoveAllListeners();
        Sleep_Button.onClick.AddListener(() => OnSleep?.Invoke((int)Hours_Slider.value * StepMinutes));
        Cancel_Button.onClick.RemoveAllListeners();
        Cancel_Button.onClick.AddListener(() => OnCancel?.Invoke());
        MinusHour_Button.onClick.RemoveAllListeners();
        MinusHour_Button.onClick.AddListener(() => AddSteps(-60 / StepMinutes));
        MinusTen_Button.onClick.RemoveAllListeners();
        MinusTen_Button.onClick.AddListener(() => AddSteps(-1));
        PlusTen_Button.onClick.RemoveAllListeners();
        PlusTen_Button.onClick.AddListener(() => AddSteps(1));
        PlusHour_Button.onClick.RemoveAllListeners();
        PlusHour_Button.onClick.AddListener(() => AddSteps(60 / StepMinutes));
        ShowHours();
    }

    // 버튼으로 시간 더하기 · 빼기 — 슬라이더 범위 안에서 (칸 = 10분)
    private void AddSteps(int steps)
    {
        Hours_Slider.value = Mathf.Clamp(Hours_Slider.value + steps, Hours_Slider.minValue, Hours_Slider.maxValue);
    }

    // 고른 시간 · 예상 스탯 표시 — N시간 M분
    private void ShowHours()
    {
        int minutes = (int)Hours_Slider.value * StepMinutes;
        Hours_TMP.text = $"{UI_Sleep.FormatTime(minutes)} 자기";

        if (Preview_TMP == null || OnPreview == null) return;

        FSleepPreview p = OnPreview(minutes);
        string text = $"체력 {p.CurrentHP:0} → {p.ExpectedHP:0}   배고픔 {p.CurrentHunger:0} → {p.ExpectedHunger:0}   목마름 {p.CurrentThirst:0} → {p.ExpectedThirst:0}";
        if (!string.IsNullOrEmpty(p.WakeReason))
            text += $"\n<color=#FF7777>(약 {UI_Sleep.FormatTime(p.ActualMinutes)} 후 {p.WakeReason})</color>";
        Preview_TMP.text = text;
    }
}
