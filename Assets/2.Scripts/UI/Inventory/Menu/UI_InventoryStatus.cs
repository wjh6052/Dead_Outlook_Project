using TMPro;
using UnityEngine;

// 인벤토리 왼쪽 아래 현재 상태 — 체력 · 배고픔 · 목마름 · 무게 숫자 (이름은 옆 아이콘 이미지, 패널이 열려 있는 동안 매 프레임 갱신)
public class UI_InventoryStatus : MonoBehaviour
{
    [Tooltip("체력 값 (80 / 100)")]                  [SerializeField] private TextMeshProUGUI HP_TMP;
    [Tooltip("배고픔 값 (60 / 100)")]                [SerializeField] private TextMeshProUGUI Hunger_TMP;
    [Tooltip("목마름 값 (45 / 100)")]                [SerializeField] private TextMeshProUGUI Thirst_TMP;
    [Tooltip("무게 값 (12.3 / 30.0 kg (보통))")]     [SerializeField] private TextMeshProUGUI Weight_TMP;


    private void Update()
    {
        Character_Player player = Character_Player.Inst;
        if (player == null) return;

        HP_TMP.text     = $"{player.HP.Current:0} / {player.HP.Max:0}";
        Hunger_TMP.text = $"{player.Hunger.Current:0} / {player.Hunger.Max:0}";
        Thirst_TMP.text = $"{player.Thirst.Current:0} / {player.Thirst.Max:0}";
        Weight_TMP.text = $"{player.CarryWeight:0.0} / {player.OverweightLimit:0.0} kg ({UI_PlayerStatus.GetOverweightText(player.OverweightState)})";
    }
}
