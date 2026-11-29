using TMPro;
using UnityEngine;

// 자는 중 화면 — 검은 화면에 시각 · 잔 시간 · 체력 · 배고픔 · 목마름, 깬 이유 (PlayerSleep이 Mgr_UI로 생성), 표시만
public class UI_Sleep : MonoBehaviour
{
    [Tooltip("시각 · 잔 시간 글자")]        [SerializeField] private TextMeshProUGUI Time_TMP;
    [Tooltip("체력 · 배고픔 · 목마름 글자")] [SerializeField] private TextMeshProUGUI Stat_TMP;
    [Tooltip("깬 이유 글자 (자는 동안 비움)")] [SerializeField] private TextMeshProUGUI Message_TMP;


    // 자는 중 표시 — 잔 시간 · 고른 시간 (분), PlayerSleep/C_Sleep에서 매 프레임
    public void Show(float sleptMinutes, int totalMinutes, float hp, float hunger, float thirst)
    {
        if (Mgr_Time.Inst != null)
            Time_TMP.text = $"{Mgr_Time.Inst.Day}일째 {Mgr_Time.Inst.Hour:00}:{Mgr_Time.Inst.Minute:00}\n{FormatTime((int)sleptMinutes)} / {FormatTime(totalMinutes)}";
        Stat_TMP.text    = $"체력 {hp:0}   배고픔 {hunger:0}   목마름 {thirst:0}";
        Message_TMP.text = "";
    }

    // 깬 이유 표시
    public void ShowWake(string message)
    {
        Message_TMP.text = message;
    }

    // 분 → "N시간 M분" (0인 쪽은 생략)
    public static string FormatTime(int minutes)
    {
        int h = minutes / 60, m = minutes % 60;
        if (h == 0) return $"{m}분";
        return m == 0 ? $"{h}시간" : $"{h}시간 {m}분";
    }

    // 화면 전체 투명도 (0 = 안 보임 · 1 = 검은 화면) — 잠들 때 · 깰 때 서서히
    public void SetAlpha(float alpha)
    {
        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = alpha;
    }
}
