using System.Text;
using TMPro;
using UnityEngine;

// 스탯 항목 (정보 탭 안) — 최대치 · 소모 수치를 글자 하나로 표시 (UI_Info가 열 때 한 번 호출, 값은 Character_Player에서 읽기만)
public class UI_Stat : MonoBehaviour
{
    [Tooltip("스탯 글자 (이름 · 값 두 칸 — <pos> 태그로 정렬)")] [SerializeField] private TextMeshProUGUI Stat_TMP;
    [Tooltip("값 칸이 시작하는 위치 (글자 칸 너비의 %)")]       [SerializeField] private float           ValueColumn = 60f;


    // 스탯 글자 만들기 (UI_Info/Init에서 호출)
    public void Init()
    {
        Character_Player player = Character_Player.Inst;
        if (player == null) return;

        StringBuilder sb = new StringBuilder();

        sb.AppendLine("<b>[ 최대치 ]</b>");
        AddRow(sb, "최대 체력",      $"{player.HP.Max:0}");
        AddRow(sb, "최대 배고픔",    $"{player.Hunger.Max:0}");
        AddRow(sb, "최대 목마름",    $"{player.Thirst.Max:0}");
        AddRow(sb, "과적 기준 무게", $"{player.OverweightLimit:0.0} kg");

        sb.AppendLine();
        sb.AppendLine("<b>[ 소모 ]</b>");
        AddRow(sb, "뛰기 스태미나",  $"{player.StaminaRunCost:0.##} / 초");
        AddRow(sb, "점프 스태미나",  $"{player.StaminaJumpCost:0.##} / 회");
        AddRow(sb, "공격 스태미나",  $"{player.StaminaAttackCost:0.##} / 회");
        AddRow(sb, "배고픔 감소",    $"{player.HungerDecay:0.##} / 초");
        AddRow(sb, "목마름 감소",    $"{player.ThirstDecay:0.##} / 초");

        Stat_TMP.text = sb.ToString();
    }

    // 한 줄 — 이름 · 값 (값은 ValueColumn 위치부터)
    private void AddRow(StringBuilder sb, string name, string value)
    {
        sb.AppendLine($"{name}<pos={ValueColumn}%>{value}");
    }
}
