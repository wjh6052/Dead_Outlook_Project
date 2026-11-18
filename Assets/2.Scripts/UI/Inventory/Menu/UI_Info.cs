using UnityEngine;

// 정보 탭 패널 — 안의 항목들(스탯 등)을 열 때 한 번 그림 (항목이 늘면 변수 하나 · Init 한 줄 추가)
public class UI_Info : MonoBehaviour, IUI_MenuPanel
{
    [Header("항목")]
    [Tooltip("스탯 항목")] [SerializeField] private UI_Stat Stat;


    // 정보 탭 열 때 — 항목마다 그리기 (UI_Menu에서 생성 직후 호출)
    public void Init()
    {
        Stat.Init();
    }
}
