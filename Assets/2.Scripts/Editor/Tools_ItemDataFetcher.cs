using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;
using System.IO;
using GoogleSheetsToUnity;

public class Tools_ItemDataFetcher : EditorWindow
{
    private static readonly string SheetID    = "1UCd3jIo20DEq1X40wNzIar4UIqBldI7rN66u5g6hwUc";
    private static readonly string SaveDir    = "GameData/ItemData"; // 시트별 파일 저장 폴더 (ItemData_{종류}.json) — 프로젝트 루트 기준
    private static readonly string RecipeDir  = "GameData/RecipeData"; // 레시피 파일 저장 폴더 (HideoutFurniture_RecipeData.json) — 프로젝트 루트 기준

    private static int            TotalSheets;
    private static int            LoadedSheets;
    private static int            TotalItems;   // 저장한 전체 아이템 수 (완료 로그용)

    [MenuItem("Tools/Dead Outlook/구글시트 업데이트")]
    public static void FetchItemData()
    {
        TotalSheets  = Enum.GetValues(typeof(EItemType)).Length + 1; // 아이템 시트들 + 레시피 시트
        LoadedSheets = 0;
        TotalItems   = 0;

        Debug.Log("[Tools_ItemDataFetcher] 구글시트 데이터 가져오는 중...");

        foreach (EItemType type in Enum.GetValues(typeof(EItemType)))
        {
            string    sheetName    = $"Item{type}_Sheet";
            EItemType capturedType = type;

            SpreadsheetManager.Read(new GSTU_Search(SheetID, sheetName),
                sheet => OnSheetLoaded(sheet, capturedType));
        }

        // 은신처 가구 레시피 시트
        SpreadsheetManager.Read(new GSTU_Search(SheetID, "HideoutFurniture_Recipe_Sheet"), OnRecipeSheetLoaded);
    }

    // 시트 하나를 읽으면 바로 그 시트의 파일 저장
    private static void OnSheetLoaded(GstuSpreadSheet sheet, EItemType itemType)
    {
        // 타입별 추가 필드 — 종류에 맞는 DTO로 읽어 저장
        switch (itemType)
        {
            case EItemType.Container:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Container>(sheet, itemType, (container, cells) =>
                {
                    container.ContainerType = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? cells[10].value : "Bag";
                    container.GridWidth     = cells.Count > 11 ? int.Parse(cells[11].value) : 0;
                    container.GridHeight    = cells.Count > 12 ? int.Parse(cells[12].value) : 0;
                }));
                break;
            case EItemType.WeaponMelee:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Weapon>(sheet, itemType, (melee, cells) =>
                {
                    melee.WeaponType      = "Melee";
                    melee.WeaponMeleeType = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? cells[10].value : "Bat";
                    melee.Damage          = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? float.Parse(cells[11].value) : 0f;
                    melee.AttackSpeed     = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? float.Parse(cells[12].value) : 1f;
                }));
                break;
            case EItemType.WeaponRanged:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Weapon>(sheet, itemType, (ranged, cells) =>
                {
                    ranged.WeaponType = "Ranged";
                }));
                break;
            case EItemType.Medical:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Medical>(sheet, itemType, (medical, cells) =>
                {
                    medical.HealAmount  = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? float.Parse(cells[10].value) : 0f;
                    medical.UseTime     = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? float.Parse(cells[11].value) : 0f;
                    medical.MedicalType = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? cells[12].value.Trim() : "Bandage";
                }));
                break;
            case EItemType.Food:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Food>(sheet, itemType, (food, cells) =>
                {
                    food.HungerAmount = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? float.Parse(cells[10].value) : 0f;
                    food.ThirstAmount = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? float.Parse(cells[11].value) : 0f;
                    food.UseTime      = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? float.Parse(cells[12].value) : 0f;
                    food.EatType      = cells.Count > 13 && !string.IsNullOrEmpty(cells[13].value) ? cells[13].value.Trim() : "Eat";
                }));
                break;
            default: // 전용 칸 없는 아이템 (General · Armor · Tool)
                SaveSheet(itemType, ParseRows<ItemDataDTO>(sheet, itemType, null));
                break;
        }

        OnSheetDone();
    }

    // 레시피 시트 읽기 — 제작할 물건 | 재료1 | 개수 | 재료2 | 개수 … (재료는 빈 칸이 나올 때까지)
    private static void OnRecipeSheetLoaded(GstuSpreadSheet sheet)
    {
        RecipeDataList data = new RecipeDataList();

        foreach (var pair in sheet.rows.primaryDictionary)
        {
            if (pair.Key == 1) continue; // 제목 줄

            List<GSTU_Cell> cells = pair.Value;
            if (cells.Count < 1 || string.IsNullOrEmpty(cells[0].value)) continue; // 제작할 물건 없음

            try
            {
                FRecipe recipe = new FRecipe
                {
                    Result = cells[0].value.Trim(),
                    Name   = cells.Count > 1 && !string.IsNullOrEmpty(cells[1].value) ? cells[1].value.Trim() : "", // B열 — 이름
                };
                for (int i = 2; i + 1 < cells.Count; i += 2) // C열부터 재료 · 개수
                {
                    if (string.IsNullOrEmpty(cells[i].value)) break; // 재료 끝
                    recipe.Materials.Add(new FRecipeMaterial { ID = cells[i].value.Trim(), Count = int.Parse(cells[i + 1].value) });
                }
                data.Recipes.Add(recipe);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tools_ItemDataFetcher] 레시피 파싱 실패 Row {pair.Key}: {e.Message}");
            }
        }

        if (!Directory.Exists(RecipeDir)) Directory.CreateDirectory(RecipeDir);
        File.WriteAllText($"{RecipeDir}/HideoutFurniture_RecipeData.json", JsonUtility.ToJson(data, true));
        Debug.Log($"[Tools_ItemDataFetcher] 레시피 저장 — {data.Recipes.Count}개 → {RecipeDir}/HideoutFurniture_RecipeData.json");

        OnSheetDone();
    }

    // 시트 하나 끝 — 모두 끝나면 새로고침 · 완료 로그
    private static void OnSheetDone()
    {
        LoadedSheets++;
        if (LoadedSheets < TotalSheets) return;

        AssetDatabase.Refresh();
        Debug.Log($"[Tools_ItemDataFetcher] 저장 완료 — {TotalItems}개 아이템 → {SaveDir}/ItemData_{{종류}}.json");
    }

    // 시트의 줄들을 DTO 목록으로 변환 — 공통 필드 후 setExtra로 전용 필드 채움
    private static List<T> ParseRows<T>(GstuSpreadSheet sheet, EItemType itemType, Action<T, List<GSTU_Cell>> setExtra) where T : ItemDataDTO, new()
    {
        List<T> items = new List<T>();

        foreach (var pair in sheet.rows.primaryDictionary)
        {
            if (pair.Key == 1) continue;

            List<GSTU_Cell> cells = pair.Value;
            if (cells.Count < 8) continue;

            try
            {
                T dto = new T();
                SetCommon(dto, cells, itemType);
                setExtra?.Invoke(dto, cells);
                items.Add(dto);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tools_ItemDataFetcher] 파싱 실패 {itemType} Row {pair.Key}: {e.Message}");
            }
        }

        return items;
    }

    // 공통 필드 채우기
    private static void SetCommon(ItemDataDTO dto, List<GSTU_Cell> cells, EItemType itemType)
    {
        dto.ItemType    = itemType.ToString();
        dto.Rarity      = cells[0].value;
        dto.ID          = cells[1].value;
        dto.Name        = cells[2].value;
        dto.Description = cells[3].value;
        dto.Weight      = float.Parse(cells[4].value);
        dto.MaxStack    = int.Parse(cells[5].value);
        dto.TileSizeX   = int.Parse(cells[6].value);
        dto.TileSizeY   = int.Parse(cells[7].value);
        dto.IconKey     = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value)
                          ? $"UI/Icon/{itemType}/{cells[8].value}" // 타입별 폴더에서 찾기 (예: UI/Icon/WeaponMelee/Icon_Bat)
                          : "UI/Icon/Icon_Temp";                   // 비어 있으면 루트의 기본 아이콘
        dto.PrefabKey   = cells.Count > 9 && !string.IsNullOrEmpty(cells[9].value)
                          ? $"Prefab/Item/{itemType}/{cells[9].value}"
                          : "Prefab/Item/PF_TestItem";
    }

    // 시트 하나를 ItemData_{종류}.json으로 저장
    private static void SaveSheet<T>(EItemType itemType, List<T> items) where T : ItemDataDTO
    {
        if (!Directory.Exists(SaveDir)) Directory.CreateDirectory(SaveDir);

        string path = $"{SaveDir}/ItemData_{itemType}.json";
        string json = JsonUtility.ToJson(new ItemDataList<T> { Items = items }, true);
        File.WriteAllText(path, json);

        TotalItems += items.Count;
    }
}
