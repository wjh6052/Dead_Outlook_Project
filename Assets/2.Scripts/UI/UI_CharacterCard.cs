using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 캐릭터 고르기 한 칸 — 모델 그림 · 이름, 칸 전체가 버튼, 마우스를 올리면 스탯 (UI_CharacterSelect가 생성), 표시만
public class UI_CharacterCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("모델 그림 (미리보기 텍스처)")]          [SerializeField] private RawImage        Preview_Image;
    [Tooltip("이름 글자")]                         [SerializeField] private TextMeshProUGUI Name_TMP;
    [Tooltip("칸 전체 버튼 — 누르면 고르기")]        [SerializeField] private Button          Card_Button;
    [Tooltip("스탯 칸 — 마우스를 올렸을 때만 보임")] [SerializeField] private GameObject      Stat_Panel;
    [Tooltip("스탯 글자")]                         [SerializeField] private TextMeshProUGUI Stat_TMP;


    // 칸 준비 — 이름 · 그림 · 스탯 (시트 실제 값, 빈칸은 "기본", 없으면 안내), 누르면 넘겨받은 동작
    public void Init(string characterName, Texture preview, FCharacterStat stat, System.Action onSelect)
    {
        Name_TMP.text         = characterName;
        Preview_Image.texture = preview;
        Stat_TMP.text = stat == null ? "스탯 정보 없음"
            : $"최대 체력 {Show(stat.MaxHP, "0")}\n근접 공격력 ×{Show(stat.MeleeAttack, "0.##")}\n최대 스태미나 {Show(stat.MaxStamina, "0")}\n달리기 소모 {Show(stat.StaminaRunCost, "0.##")} / 초\n과적 시작 무게 {Show(stat.OverweightLimit, "0.#")} kg\n배고픔 감소 {Show(stat.HungerDecay, "0.#")} / 게임 1시간\n목마름 감소 {Show(stat.ThirstDecay, "0.#")} / 게임 1시간\n받는 데미지 ×{Show(stat.DamageTaken, "0.##")}";
        Card_Button.onClick.AddListener(() => onSelect?.Invoke());
        Stat_Panel.SetActive(false);
    }

    // 스탯 값 글자 — 빈칸(-1)은 "기본"
    private static string Show(float value, string format) => value < 0f ? "기본" : value.ToString(format);

    public void OnPointerEnter(PointerEventData eventData) => Stat_Panel.SetActive(true);  // 마우스 올림 — 스탯 보이기
    public void OnPointerExit(PointerEventData eventData)  => Stat_Panel.SetActive(false); // 마우스 내림 — 스탯 숨기기
}
