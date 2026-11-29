using UnityEngine;
using UnityEngine.UI;

// 제작 패널 — 레시피마다 줄 하나씩 표시, 줄을 골라 공통 제작 버튼으로 제작
public class UI_Craft : MonoBehaviour, IUI_MenuPanel
{
    [Tooltip("레시피 줄이 들어갈 부모 (Vertical Layout Group)")] [SerializeField] private Transform RecipeList;
    [Tooltip("공통 제작 버튼 (레시피를 골라야 켜짐)")]            [SerializeField] private Button    Craft_Button;
    [Tooltip("해체 모드 버튼")]                                   [SerializeField] private Button    Demolish_Button;
    [Tooltip("이동 모드 버튼")]                                   [SerializeField] private Button    Move_Button;
    [Tooltip("재료 사용 안 함 체크박스 (어드민만 보임)")]           [SerializeField] private Toggle    FreeCraft_Toggle;

    private UI_CraftRecipe RecipePrefab;   // 레시피 줄 프리팹
    private UI_CraftRecipe SelectedRecipe; // 지금 고른 줄 (없으면 null)


    private void Awake()
    {
        RecipePrefab = Resources.Load<UI_CraftRecipe>("Prefab/UI/Menu/Craft/PF_UI_CraftRecipe");
        if (RecipePrefab == null) Debug.LogError("[UI_Craft] 프리팹 없음 — Prefab/UI/Menu/Craft/PF_UI_CraftRecipe");

        Craft_Button.onClick.AddListener(OnClickCraft);
        Demolish_Button.onClick.AddListener(OnClickDemolish);
        Move_Button.onClick.AddListener(OnClickMove);
        FreeCraft_Toggle.onValueChanged.AddListener(isOn => Mgr_Hideout.Inst.SetFreeCraft(isOn)); // 판단은 Mgr_Hideout
    }

    // 제작 탭 열 때 — 지난 줄 지우고 레시피 줄 다시 만들기
    public void Init()
    {
        foreach (Transform child in RecipeList)
        {
            child.gameObject.SetActive(false); // 삭제 전 레이아웃에서 빼기
            Destroy(child.gameObject);
        }

        SelectRecipe(null); // 선택 비우기 · 제작 버튼 끄기

        FreeCraft_Toggle.gameObject.SetActive(Mgr_Game.Inst.IsAdmin);       // 어드민일 때만
        FreeCraft_Toggle.SetIsOnWithoutNotify(Mgr_Hideout.Inst.IsFreeCraft); // 지금 상태 표시

        if (RecipePrefab == null) return;
        foreach (FRecipe recipe in Mgr_Item.Inst.GetCraftRecipes()) // 제작 가능한 것만
            Instantiate(RecipePrefab, RecipeList).Init(recipe, SelectRecipe);
    }

    // 레시피 줄 선택 — 이전 줄 선택 풀고 새 줄 선택, 고른 줄 있으면 제작 버튼 켬
    private void SelectRecipe(UI_CraftRecipe recipe)
    {
        if (SelectedRecipe != null) SelectedRecipe.SetSelected(false);

        SelectedRecipe = recipe;
        if (SelectedRecipe != null) SelectedRecipe.SetSelected(true);

        Craft_Button.interactable = SelectedRecipe != null;
    }

    // 제작 버튼 — 고른 레시피로 제작 시작 요청 (판단 · 진행은 Mgr_PlayerController/StartCraft)
    private void OnClickCraft()
    {
        if (SelectedRecipe == null) return;
        Mgr_PlayerController.Inst.StartCraft(SelectedRecipe.Recipe);
    }

    // 해체 버튼 — 해체 시작 요청 (Mgr_PlayerController/StartDemolish)
    private void OnClickDemolish()
    {
        Mgr_PlayerController.Inst.StartDemolish();
    }

    // 이동 버튼 — 이동 시작 요청 (Mgr_PlayerController/StartMove)
    private void OnClickMove()
    {
        Mgr_PlayerController.Inst.StartMove();
    }
}
