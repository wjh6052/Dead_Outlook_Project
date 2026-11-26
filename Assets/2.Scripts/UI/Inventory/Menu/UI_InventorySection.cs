using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 인벤토리 칸 묶음 — 제목 줄 + 칸, 제목 줄을 누르면 칸을 접고 펼침 (접힘 상태는 게임을 끌 때까지 유지)
public class UI_InventorySection : MonoBehaviour
{
    [Tooltip("접힘 상태를 기억할 이름 — 묶음마다 다르게 (예: Player_Bottom)")]
    [SerializeField] private string     SectionKey;
    [Tooltip("누르면 접고 펼치는 제목 줄")]
    [SerializeField] private Button     Btn_Fold;
    [Tooltip("접힘 표시 (▼ 펼침 · ▶ 접힘)")]
    [SerializeField] private TMP_Text   Arrow_TMP;
    [Tooltip("접으면 숨길 칸")]
    [SerializeField] private GameObject FoldTarget;

    private static readonly Dictionary<string, bool> Folded = new Dictionary<string, bool>(); // 묶음별 접힘 상태 — 메뉴를 다시 열어도 유지
    private bool IsFolded => Folded.TryGetValue(SectionKey, out bool folded) && folded;       // 지금 접혀 있는지


    private void Awake()
    {
        Btn_Fold.onClick.AddListener(Toggle);
    }


    // 묶음 표시 · 숨김 — 보일 때 접힘 상태 반영 (UI_Inventory/ShowEquip에서 호출)
    public void Show(bool visible)
    {
        gameObject.SetActive(visible);
        if (visible) ApplyFold();
    }

    // 접기 · 펼치기 전환
    private void Toggle()
    {
        Folded[SectionKey] = !IsFolded;
        ApplyFold();
    }

    // 접힘 상태 반영 — 칸 숨기기 · 화살표 바꾸기
    private void ApplyFold()
    {
        FoldTarget.SetActive(!IsFolded);
        Arrow_TMP.text = IsFolded ? "▶" : "▼";
    }
}
