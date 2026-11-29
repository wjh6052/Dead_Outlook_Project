using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 잡힘 힘겨루기 게이지 — 보여주기만 (값은 PlayerStruggle이 매 프레임 넘겨줌)
public class UI_StruggleGauge : MonoBehaviour
{
    [Tooltip("게이지 채움 이미지 (Image Type: Filled · Horizontal)")]
    [SerializeField] private Image           Fill_Image;
    [Tooltip("안내 글자 (좌클릭 연타)")]
    [SerializeField] private TextMeshProUGUI Guide_TMP;
    [Tooltip("버티는 중 게이지 색")]
    [SerializeField] private Color           NormalColor = new Color(0.9f, 0.9f, 0.9f);
    [Tooltip("밀리는 중 게이지 색")]
    [SerializeField] private Color           LosingColor = new Color(0.85f, 0.2f, 0.15f);
    [Tooltip("실패까지 남은 시간 선 — 왼쪽→오른쪽")]
    [SerializeField] private RectTransform   Timer_Line;

    // PlayerStruggle에서 매 프레임 호출 — gauge 0~1, isLosing 밀리는 중, timeProgress 실패까지 시간 진행도 0~1
    public void UpdateGauge(float gauge, bool isLosing, float timeProgress)
    {
        Fill_Image.fillAmount = gauge;
        Fill_Image.color      = isLosing ? LosingColor : NormalColor;

        if (Timer_Line == null) return;
        float x = Mathf.Clamp01(timeProgress);
        Timer_Line.anchorMin = new Vector2(x, Timer_Line.anchorMin.y);
        Timer_Line.anchorMax = new Vector2(x, Timer_Line.anchorMax.y);
    }
}
