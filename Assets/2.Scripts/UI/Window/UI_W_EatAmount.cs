using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 먹을 · 마실 양 고르기 창 — 나눠 먹는 음식, 1% ~ 남은 양 중 고르고 확인하면 그만큼 사용 (Mgr_UI/ShowEatAmountWindow로 열림)
public class UI_W_EatAmount : MonoBehaviour, IUI_WindowContent
{
    public UI_Window Window { get; set; }
    [Tooltip("창 크기")]
    [SerializeField] private Vector2 _windowSize = new Vector2(680, 275);
    public Vector2 WindowSize => _windowSize;

    private TextMeshProUGUI ItemName_TMP; // 음식 이름
    private Scrollbar       Amount_Slider; // 양 슬라이더
    private TMP_InputField  Amount_Input;  // 양 입력칸 (%)
    private Button          Btn_Confirm;   // 확인 버튼

    private Item_Food     Food;       // 먹을 음식
    private InventoryData From;       // 음식이 있는 칸
    private float?        Freshness;  // 고른 개의 신선도 (상세보기 줄, 없으면 낮은 것부터)
    private int           MaxPercent; // 고를 수 있는 최대 % (남은 양)
    private int           Percent;    // 고른 %


    // 창 준비 — 기본값은 필요한 만큼, 최대는 남은 양 (분할 창과 같은 자식 구조)
    public void Init(Item_Food food, InventoryData from, float? freshness, float defaultRatio, float maxRatio)
    {
        ItemName_TMP  = transform.Find("ItemName_TMP").GetComponent<TextMeshProUGUI>();
        Amount_Slider = transform.Find("Slider_Panel/Split_Slider").GetComponent<Scrollbar>();
        Amount_Input  = transform.Find("Slider_Panel/Amount_Input").GetComponent<TMP_InputField>();
        Btn_Confirm   = transform.Find("Btn_Confirm").GetComponent<Button>();

        Food      = food;
        From      = from;
        Freshness = freshness;

        MaxPercent = Mathf.Max(1, Mathf.FloorToInt(maxRatio * 100f));
        Percent    = Mathf.Clamp(Mathf.RoundToInt(defaultRatio * 100f), 1, MaxPercent);

        ItemName_TMP.text          = food.Name;
        Amount_Input.contentType   = TMP_InputField.ContentType.IntegerNumber;
        Amount_Input.text          = Percent.ToString();
        Amount_Slider.numberOfSteps = MaxPercent;
        Amount_Slider.value         = ToSliderValue(Percent);
        Amount_Slider.interactable  = MaxPercent > 1; // 1%만 남으면 고정

        Amount_Slider.onValueChanged.AddListener(OnSliderChanged);
        Amount_Input.onEndEdit.AddListener(OnInputChanged);
        Btn_Confirm.onClick.AddListener(OnConfirm);
    }

    // 슬라이더 값(0~1) → 1~MaxPercent
    private void OnSliderChanged(float value)
    {
        Percent           = Mathf.RoundToInt(1 + value * (MaxPercent - 1));
        Amount_Input.text = Percent.ToString();
    }

    // 입력칸 값 → 범위 맞춘 뒤 슬라이더 갱신
    private void OnInputChanged(string input)
    {
        if (!int.TryParse(input, out int value)) value = 1;

        Percent           = Mathf.Clamp(value, 1, MaxPercent);
        Amount_Input.text = Percent.ToString();

        Amount_Slider.onValueChanged.RemoveListener(OnSliderChanged);
        Amount_Slider.value = ToSliderValue(Percent);
        Amount_Slider.onValueChanged.AddListener(OnSliderChanged);
    }

    // % → 슬라이더 값(0~1) — 최대가 1%면 0 (0으로 나누기 방지)
    private float ToSliderValue(int percent) => MaxPercent > 1 ? (float)(percent - 1) / (MaxPercent - 1) : 0f;

    // 확인 — 창을 닫고 고른 양으로 사용 (판단은 Mgr_PlayerController · Character_Player)
    private void OnConfirm()
    {
        Window.WindowClose();
        Mgr_PlayerController.Inst.UseItem(Food, From, Freshness, Percent / 100f);
    }
}
