using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_W_ItemSplit : MonoBehaviour, IUI_WindowContent
{
    public UI_Window Window { get; set; }
    [SerializeField] private Vector2 _windowSize = new Vector2(680, 275);
    public Vector2 WindowSize => _windowSize;

    private TextMeshProUGUI ItemName_TMP;
    private Scrollbar       Split_Slider;
    private TMP_InputField  Amount_Input;
    private Button          Btn_Confirm;

    private UI_ItemIcon TargetIcon;
    private int         Amount;
    private int         SplitCount;

    public void Init(UI_ItemIcon icon)
    {
        ItemName_TMP = transform.Find("ItemName_TMP").GetComponent<TextMeshProUGUI>();
        Split_Slider = transform.Find("Slider_Panel/Split_Slider").GetComponent<Scrollbar>();
        Amount_Input = transform.Find("Slider_Panel/Amount_Input").GetComponent<TMP_InputField>();
        Btn_Confirm  = transform.Find("Btn_Confirm").GetComponent<Button>();

        Btn_Confirm.onClick.AddListener(OnConfirm);

        TargetIcon = icon;

        ItemName_TMP.text = icon.ItemData.Name;

        Amount     = icon.ItemData.Amount;
        SplitCount = Amount / 2;

        Amount_Input.text             = SplitCount.ToString();
        Amount_Input.contentType      = TMP_InputField.ContentType.IntegerNumber;
        Split_Slider.numberOfSteps    = Amount - 1;
        Split_Slider.value            = ToSliderValue(SplitCount);
        Split_Slider.interactable     = Amount > 2; // 2개면 1개로만 나눌 수 있어 슬라이더 고정

        Split_Slider.onValueChanged.AddListener(OnSliderChanged);
        Amount_Input.onEndEdit.AddListener(OnInputChanged);
    }

    // 슬라이더 값(0~1)을 1~(Amount-1) 범위로 변환해 입력창에 반영
    private void OnSliderChanged(float value)
    {
        SplitCount        = Mathf.RoundToInt(1 + value * (Amount - 2));
        Amount_Input.text = SplitCount.ToString();
    }

    // 입력창 값 변경 시 최소/최대 범위 조정 후 슬라이더 갱신
    private void OnInputChanged(string input)
    {
        int min = 1;
        int max = Amount - 1;

        if (!int.TryParse(input, out int value)) value = min;

        SplitCount        = Mathf.Clamp(value, min, max);
        Amount_Input.text = SplitCount.ToString();

        Split_Slider.onValueChanged.RemoveListener(OnSliderChanged);
        Split_Slider.value = ToSliderValue(SplitCount);
        Split_Slider.onValueChanged.AddListener(OnSliderChanged);
    }

    // 나눌 개수(1~Amount-1) → 슬라이더 값(0~1) — 2개면 범위가 1개뿐이라 0 (0으로 나누기 방지)
    private float ToSliderValue(int count) => Amount > 2 ? (float)(count - 1) / (Amount - 2) : 0f;

    // 확인 버튼
    private void OnConfirm()
    {
        // 칸 데이터에서 분할 — 그리드는 OnChanged로 다시 그림
        TargetIcon.Inventory.Data.SplitItem(TargetIcon.ItemData, SplitCount);

        Window.WindowClose();
    }
}
