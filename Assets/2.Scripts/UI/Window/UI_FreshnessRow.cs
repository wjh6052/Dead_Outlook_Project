using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 아이템 상세 정보 창 — 음식 한 개의 신선도 줄 (신선도 글자 + 사용 버튼)
public class UI_FreshnessRow : MonoBehaviour
{
    [Tooltip("신선도 글자")]
    [SerializeField] private TextMeshProUGUI Text_TMP;
    [Tooltip("이 음식 사용 버튼")]
    [SerializeField] private Button          Btn_Use;

    // 글자 표시 · 사용 버튼 연결
    public void Init(string text, System.Action onUse)
    {
        Text_TMP.text = text;
        Btn_Use.onClick.AddListener(() => onUse?.Invoke());
    }
}
