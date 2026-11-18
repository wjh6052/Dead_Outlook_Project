using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// 제작 패널의 레시피 한 줄 — 이름 · 재료 보유/필요 · 클릭하면 선택
public class UI_CraftRecipe : MonoBehaviour, IPointerClickHandler
{
    [Tooltip("이름 텍스트")]                          [SerializeField] private TextMeshProUGUI Name_TMP;
    [Tooltip("재료가 들어갈 부모 (Layout Group)")]    [SerializeField] private Transform       IngredientList;
    [Tooltip("선택 표시 오브젝트 (선택되면 켜짐)")]   [SerializeField] private GameObject      Selected_Mark;

    public FRecipe Recipe { get; private set; } // 이 줄의 레시피

    private UI_CraftRecipe_Ingredient IngredientPrefab; // 재료 프리팹
    private Action<UI_CraftRecipe>    OnSelect;         // 클릭하면 패널에 선택 알림


    private void Awake()
    {
        IngredientPrefab = Resources.Load<UI_CraftRecipe_Ingredient>("Prefab/UI/Menu/Craft/PF_UI_CraftRecipe_Ingredient");
        if (IngredientPrefab == null) Debug.LogError("[UI_CraftRecipe] 프리팹 없음 — Prefab/UI/Menu/Craft/PF_UI_CraftRecipe_Ingredient");
    }

    // 줄 클릭 — 루트의 Raycast Target Image로 받음
    public void OnPointerClick(PointerEventData eventData)
    {
        OnSelect?.Invoke(this);
    }

    // 레시피 표시 — 이름 없으면 ID, 재료마다 재료 프리팹 하나
    public void Init(FRecipe recipe, Action<UI_CraftRecipe> onSelect)
    {
        Recipe   = recipe;
        OnSelect = onSelect;
        SetSelected(false);

        Name_TMP.text = string.IsNullOrEmpty(recipe.Name) ? recipe.Result : recipe.Name;

        if (IngredientPrefab == null) return;
        foreach (FRecipeMaterial material in recipe.Materials)
            Instantiate(IngredientPrefab, IngredientList).Init(material);
    }

    // 선택 표시 — 선택된 줄만 표시 오브젝트 켬
    public void SetSelected(bool selected)
    {
        Selected_Mark.SetActive(selected);
    }
}
