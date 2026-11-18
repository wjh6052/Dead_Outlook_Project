using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 레시피 줄의 재료 하나 — 아이콘 · 보유/필요 개수
public class UI_CraftRecipe_Ingredient : MonoBehaviour
{
    [Tooltip("재료 아이콘")]         [SerializeField] private Image           Icon_Image;
    [Tooltip("보유/필요 개수 (3/5)")] [SerializeField] private TextMeshProUGUI Count_TMP;


    // 재료 표시 — 아이템 없으면 아이콘 숨김, 모자라면 개수 빨간색
    public void Init(FRecipeMaterial material)
    {
        Item item = Mgr_Item.Inst.GetItemData(material.ID); // 아이콘만 읽으니 복사 없이 원본
        Icon_Image.enabled = item != null;
        if (item != null) Icon_Image.sprite = item.Icon;
        else Debug.LogWarning($"[UI_CraftRecipe_Ingredient] 아이템 없음 — {material.ID}");

        int have = Mgr_Hideout.Inst.CountMaterial(material.ID);
        Count_TMP.text  = $"{have}/{material.Count}";
        Count_TMP.color = have < material.Count ? Color.red : Color.white;
    }
}
