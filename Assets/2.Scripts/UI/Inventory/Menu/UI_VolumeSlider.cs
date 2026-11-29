using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 음량 한 줄 (설정 탭 안) — 저장된 음량 표시, 움직이면 Mgr_Sound에 전달 (저장 · 적용은 Mgr_Sound)
public class UI_VolumeSlider : MonoBehaviour
{
    [Tooltip("조절할 음량 종류")]       [SerializeField] private EVolumeType     VolumeType;
    [Tooltip("음량 슬라이더 (0~1)")]    [SerializeField] private Slider          Volume_Slider;
    [Tooltip("음량 % 글자")]            [SerializeField] private TextMeshProUGUI Value_TMP;


    // 저장된 음량으로 그리기 · 슬라이더 연결 (UI_Settings/Init에서 호출)
    public void Init()
    {
        Volume_Slider.minValue = 0f;
        Volume_Slider.maxValue = 1f;
        Volume_Slider.SetValueWithoutNotify(Mgr_Sound.Inst.GetVolume(VolumeType)); // 처음 값은 저장 안 함
        Value_TMP.text = $"{Volume_Slider.value * 100f:0}%";

        Volume_Slider.onValueChanged.AddListener(OnValueChanged);
    }

    // 슬라이더 움직임 — Mgr_Sound에 전달 후 % 갱신
    private void OnValueChanged(float value)
    {
        Mgr_Sound.Inst.SetVolume(VolumeType, value);
        Value_TMP.text = $"{value * 100f:0}%";
    }
}
