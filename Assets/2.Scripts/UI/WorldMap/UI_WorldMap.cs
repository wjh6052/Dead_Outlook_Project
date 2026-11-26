using UnityEngine;
using UnityEngine.UI;

// 출격 지도 화면 (출격 문에서만) — 직접 그린 지도 이미지 + 출격지 버튼들 (버튼은 UI_WorldMapBtn이 각자 처리)
public class UI_WorldMap : MonoBehaviour
{
    [Tooltip("닫기 버튼")] [SerializeField] private Button Close_Button;


    private void Awake()
    {
        Close_Button.onClick.AddListener(Mgr_PlayerController.Inst.OnInventory); // Tab과 같은 경로로 닫기 (UI → Play)
    }
}
