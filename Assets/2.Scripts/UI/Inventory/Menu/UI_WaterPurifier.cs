using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 정수기 패널 — 물병 슬롯(1x2 드래그 투입 · 수동 회수) + 물 채움 게이지 + 홀드 버튼
public class UI_WaterPurifier : MonoBehaviour
{
    [Header("정수기 UI")]
    [Tooltip("물병을 드래그해서 넣고 꺼내는 1x2 슬롯")]
    [SerializeField] private UI_ItemGrid Bottle_ItemGrid;

    [Tooltip("물 채움 진행도를 표시할 슬라이더 (0~1)")]
    [SerializeField] private Slider Fill_Slider;

    [Tooltip("물 채움 상태 또는 퍼센트 텍스트")]
    [SerializeField] private TMP_Text Fill_Text;

    [Tooltip("누르고 있으면 물이 채워지는 버튼")]
    [SerializeField] private Button Fill_Button;

    private Interactable_Hideout_WaterPurifier Purifier; // 연결된 정수기
    private bool IsHolding;                              // 채우기 버튼을 누르고 있는지
    private bool DirtyFill;                              // 이번 홀드 중 실제로 물이 채워졌는지

    private void Update()
    {
        if (!IsHolding || Purifier == null) return;

        if (Purifier.FillStep(Time.deltaTime))
        {
            DirtyFill = true;
            RefreshUI();
            if (!Purifier.CanFill()) StopHold();
        }
        else
        {
            StopHold();
        }
    }

    private void OnDestroy()
    {
        if (Purifier != null && Purifier.SlotInventory != null)
            Purifier.SlotInventory.OnChanged -= RefreshUI;

        if (DirtyFill && Purifier != null)
            Purifier.FinishFill();
    }

    // 정수기 패널 초기화 (UI_Inventory/ShowWaterPurifier에서 생성 직후 호출)
    public void Init(Interactable_Hideout_WaterPurifier purifier)
    {
        Purifier = purifier;
        Purifier.InitSlot();

        if (Bottle_ItemGrid != null)
            Bottle_ItemGrid.Init(Purifier.SlotInventory);

        Purifier.SlotInventory.OnChanged += RefreshUI;
        BindHoldEvents();
        RefreshUI();
    }

    // 채우기 버튼에 누름 · 뗌 · 이탈 이벤트 연결
    private void BindHoldEvents()
    {
        if (Fill_Button == null) return;

        EventTrigger trigger = Fill_Button.GetComponent<EventTrigger>();
        if (trigger == null) trigger = Fill_Button.gameObject.AddComponent<EventTrigger>();

        AddTriggerEvent(trigger, EventTriggerType.PointerDown, _ => StartHold());
        AddTriggerEvent(trigger, EventTriggerType.PointerUp,   _ => StopHold());
        AddTriggerEvent(trigger, EventTriggerType.PointerExit, _ => StopHold());
    }

    // 이벤트 트리거에 이벤트 하나 추가
    private void AddTriggerEvent(EventTrigger trigger, EventTriggerType type, System.Action<BaseEventData> callback)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => callback(data));
        trigger.triggers.Add(entry);
    }

    // 홀드 시작 — 채울 수 있는 물병이 있을 때만
    private void StartHold()
    {
        if (Purifier == null || !Purifier.CanFill()) return;
        IsHolding = true;
        DirtyFill = false;
    }

    // 홀드 종료 — 채워진 양이 있으면 무게/UI 갱신 및 저장
    private void StopHold()
    {
        if (!IsHolding) return;
        IsHolding = false;

        if (DirtyFill && Purifier != null)
        {
            DirtyFill = false;
            Purifier.FinishFill();
        }
        RefreshUI();
    }

    // 슬롯 상태에 따라 게이지 · 텍스트 · 버튼 활성 상태 갱신
    private void RefreshUI()
    {
        if (Purifier == null) return;

        Item_Food bottle = Purifier.GetBottle();
        float ratio = Purifier.GetFillRatio();

        if (Fill_Slider != null) Fill_Slider.value = ratio;
        if (Fill_Button != null) Fill_Button.interactable = Purifier.CanFill();

        if (Fill_Text != null)
        {
            if (bottle == null)        Fill_Text.text = "빈 물병을 올려주세요";
            else if (!Purifier.CanFill()) Fill_Text.text = "100% (가득 참)";
            else                       Fill_Text.text = $"{Mathf.RoundToInt(ratio * 100f)}%";
        }
    }
}
