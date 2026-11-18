using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 테스트 탭의 아이템 한 줄 — 아이콘 · 이름 · ID · 클릭하면 선택
public class UI_TestItem : MonoBehaviour, IPointerClickHandler
{
    [Tooltip("아이템 아이콘")]                      [SerializeField] private Image           Icon_Image;
    [Tooltip("이름 텍스트")]                        [SerializeField] private TextMeshProUGUI Name_TMP;
    [Tooltip("ID 텍스트")]                          [SerializeField] private TextMeshProUGUI ID_TMP;
    [Tooltip("선택 표시 오브젝트 (선택되면 켜짐)")] [SerializeField] private GameObject      Selected_Mark;

    public Item ItemData { get; private set; } // 이 줄의 아이템 원본 데이터 (표시 · ID 읽기만)

    private Action<UI_TestItem> OnSelect; // 클릭하면 패널에 선택 알림


    // 줄 클릭 — 루트의 Raycast Target Image로 받음
    public void OnPointerClick(PointerEventData eventData)
    {
        OnSelect?.Invoke(this);
    }

    // 아이템 표시 — 아이콘 · 이름 · ID
    public void Init(Item item, Action<UI_TestItem> onSelect)
    {
        ItemData = item;
        OnSelect = onSelect;
        SetSelected(false);

        Icon_Image.sprite  = item.Icon;
        Icon_Image.enabled = item.Icon != null; // 아이콘 없으면 숨김
        Name_TMP.text      = item.Name;
        ID_TMP.text        = item.ID;
    }

    // 선택 표시 — 선택된 줄만 표시 오브젝트 켬
    public void SetSelected(bool selected)
    {
        Selected_Mark.SetActive(selected);
    }
}
