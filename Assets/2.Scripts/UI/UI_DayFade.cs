using System.Collections;
using TMPro;
using UnityEngine;

// 일차 · 시각 연출 — 검은 화면에 날짜 · 일차 · 시각 (초가 흐름) → 서서히 밝아짐 (게임 시작 · 일어날 때, Mgr_UI로 생성), 표시만
public class UI_DayFade : MonoBehaviour
{
    [Tooltip("날짜 글자 (~월 ~일 ~요일)")]         [SerializeField] private TextMeshProUGUI Date_TMP;
    [Tooltip("일차 글자 (N일차)")]               [SerializeField] private TextMeshProUGUI Day_TMP;
    [Tooltip("시각 글자 (~시 ~분 ~초)")]          [SerializeField] private TextMeshProUGUI Time_TMP;
    [Tooltip("전체 투명도 (검은 화면 · 글자)")]   [SerializeField] private CanvasGroup     Group;
    [Tooltip("검은 화면에 글자를 보여 주는 시간 (초)")] [SerializeField] private float HoldTime = 1.5f;
    [Tooltip("서서히 밝아지는 시간 (초)")]        [SerializeField] private float FadeTime = 2f;

    private static readonly string[] DayOfWeekNames = { "일요일", "월요일", "화요일", "수요일", "목요일", "금요일", "토요일" }; // DayOfWeek 순서


    // 연출 — 지금 날짜 · 일차 · 시각 표시 (showTime이 false면 글자 없음), HoldTime 유지 후 FadeTime 동안 밝아짐 (끝나면 부른 쪽이 Mgr_UI/HideDayFade)
    public IEnumerator C_Play(bool showTime)
    {
        Date_TMP.gameObject.SetActive(showTime);
        Day_TMP.gameObject.SetActive(showTime);
        Time_TMP.gameObject.SetActive(showTime);
        Group.alpha = 1f;

        for (float t = 0f; t < HoldTime; t += Time.deltaTime) { if (showTime) ShowTime(); yield return null; }

        for (float t = 0f; t < FadeTime; t += Time.deltaTime) { if (showTime) ShowTime(); Group.alpha = 1f - t / FadeTime; yield return null; }
        Group.alpha = 0f;
    }

    // 날짜 · 일차 · 시각 갱신 — 연출 동안 매 프레임 (초가 흐름)
    private void ShowTime()
    {
        Mgr_Time time = Mgr_Time.Inst;
        if (time == null) return;

        System.DateTime date = time.Date;
        Date_TMP.text = $"{date.Month}월 {date.Day}일 {DayOfWeekNames[(int)date.DayOfWeek]}";
        Day_TMP.text  = $"{time.Day}일차";
        Time_TMP.text = $"{time.Hour}시 {time.Minute}분 {time.Second}초";
    }
}
