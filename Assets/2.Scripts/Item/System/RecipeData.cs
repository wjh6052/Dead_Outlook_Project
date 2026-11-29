using System;
using System.Collections.Generic;

// 레시피 재료 하나 — 아이템 ID · 개수
[Serializable]
public class FRecipeMaterial
{
    public string ID;    // 재료 아이템 ID
    public int    Count; // 필요 개수
}

// 레시피 하나 — 제작할 물건 · 이름 · 재료 목록 (HideoutFurniture_Recipe_Sheet 한 줄)
[Serializable]
public class FRecipe
{
    public string                Result;                                         // 제작할 물건 (예: Fridge — EHideoutBoxType 이름, 프리팹 PF_H_{종류}_{이름})
    public string                Name;                                           // 화면에 보일 이름 (예: 냉장고)
    public bool                  CanCraft;                                       // 제작 가능 — 제작 탭에 표시 (C열)
    public bool                  CanDemolish;                                    // 해체 가능 (D열)
    public List<FRecipeMaterial> Materials = new List<FRecipeMaterial>(); // 재료 목록
    public List<FRecipeMaterial> DemolishItems = new List<FRecipeMaterial>(); // 해체하면 나오는 아이템 · 개수

    [NonSerialized] public EHideoutBoxType BoxType; // 제작할 상자 종류 (불러올 때 Result에서 변환)
}

// 레시피 파일(HideoutFurniture_RecipeData.json)의 레시피 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[Serializable]
public class RecipeDataList
{
    public List<FRecipe> Recipes = new List<FRecipe>();
}
