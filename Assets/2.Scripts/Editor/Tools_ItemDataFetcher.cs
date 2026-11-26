using UnityEngine;
using UnityEditor;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine.Networking;
using GoogleSheetsToUnity;
using GoogleSheetsToUnity.ThirdPary;

public class Tools_ItemDataFetcher : EditorWindow
{
    private static readonly string SheetID    = "1UCd3jIo20DEq1X40wNzIar4UIqBldI7rN66u5g6hwUc";
    private static readonly string SaveDir    = "GameData/ItemData"; // 시트별 파일 저장 폴더 (ItemData_{종류}.json) — 프로젝트 루트 기준
    private static readonly string RecipeDir  = "GameData/RecipeData"; // 레시피 파일 저장 폴더 (HideoutFurniture_RecipeData.json) — 프로젝트 루트 기준

    private static int            TotalSheets;
    private static int            LoadedSheets;
    private static int            TotalItems;   // 저장한 전체 아이템 수 (완료 로그용)
    private static readonly Dictionary<string, int> SheetCounts = new Dictionary<string, int>(); // 시트별 저장 개수 (완료 로그용)

    [MenuItem("Tools/Dead Outlook/구글시트 업데이트")]
    public static void FetchItemData()
    {
        LoadedSheets = 0;
        TotalItems   = 0;
        SheetCounts.Clear();

        Debug.Log("[Tools_ItemDataFetcher] 구글시트 데이터 가져오는 중...");

        EditorCoroutineRunner.StartCoroutine(C_FetchItemData());
    }

    // 토큰 갱신이 끝난 뒤 시트 읽기
    private static IEnumerator C_FetchItemData()
    {
        yield return EditorCoroutineRunner.StartCoroutine(GoogleAuthrisationHelper.CheckForRefreshOfToken());

        GoogleDataResponse token = SpreadsheetManager.Config.gdr;
        if (string.IsNullOrEmpty(token.access_token) || DateTime.Now >= token.nextRefreshTime)
        {
            Debug.LogError("[Tools_ItemDataFetcher] 토큰 갱신 실패 — 시트를 읽지 않고 기존 파일을 유지합니다.");
            EditorApplication.ExecuteMenuItem("Window/GSTU/Open Config"); // 다시 연결할 GSTU 창 열기
            yield break;
        }

        // 실제 있는 탭만 읽기
        HashSet<string> tabs = null;
        yield return EditorCoroutineRunner.StartCoroutine(C_LoadSheetTabs(result => tabs = result));
        if (tabs == null) yield break;

        const string recipeSheet = "HideoutFurniture_Recipe_Sheet";
        List<EItemType> readTypes     = new List<EItemType>();
        List<string>    missingSheets = new List<string>();
        foreach (EItemType type in Enum.GetValues(typeof(EItemType)))
        {
            if (tabs.Contains($"Item{type}_Sheet")) readTypes.Add(type);
            else missingSheets.Add(type.ToString());
        }

        bool hasRecipe = tabs.Contains(recipeSheet);
        if (!hasRecipe) missingSheets.Add("Recipe");

        TotalSheets = readTypes.Count + (hasRecipe ? 1 : 0); // 아이템 시트들 + 레시피 시트
        if (missingSheets.Count > 0)
            Debug.Log($"[Tools_ItemDataFetcher] 아직 없는 시트: {string.Join(", ", missingSheets)}");

        foreach (EItemType type in readTypes)
        {
            string    sheetName    = $"Item{type}_Sheet";
            EItemType capturedType = type;

            SpreadsheetManager.Read(new GSTU_Search(SheetID, sheetName, "A1", "Z100", "B", 1), // 줄 이름표는 중복 없는 Item_ID
                sheet => OnSheetLoaded(sheet, capturedType));
        }

        // 은신처 가구 레시피 시트
        if (hasRecipe)
            SpreadsheetManager.Read(new GSTU_Search(SheetID, recipeSheet), OnRecipeSheetLoaded);
    }

    // 구글 시트의 탭 이름 목록 받기 — 실패하면 null
    private static IEnumerator C_LoadSheetTabs(Action<HashSet<string>> onComplete)
    {
        string url = $"https://sheets.googleapis.com/v4/spreadsheets/{SheetID}?fields=sheets.properties.title";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.SetRequestHeader("Authorization", $"Bearer {SpreadsheetManager.Config.gdr.access_token}");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[Tools_ItemDataFetcher] 시트 목록 읽기 실패 ({request.responseCode}) — 기존 파일을 유지합니다.");
                onComplete?.Invoke(null);
                yield break;
            }

            HashSet<string> tabs = new HashSet<string>();
            foreach (Match match in Regex.Matches(request.downloadHandler.text, "\"title\"\\s*:\\s*\"([^\"]+)\""))
                tabs.Add(match.Groups[1].Value);

            onComplete?.Invoke(tabs);
        }
    }

    // 시트 하나를 읽으면 바로 그 시트의 파일 저장
    private static void OnSheetLoaded(GstuSpreadSheet sheet, EItemType itemType)
    {
        // 제목 줄도 없는 응답은 저장 안 함 — 기존 파일 유지
        if (sheet.rows.primaryDictionary.Count == 0)
        {
            Debug.LogError($"[Tools_ItemDataFetcher] Item{itemType}_Sheet 읽기 실패 — 기존 파일을 유지합니다.");
            OnSheetDone();
            return;
        }

        // 타입별 추가 필드 — 종류에 맞는 DTO로 읽어 저장
        switch (itemType)
        {
            case EItemType.Container:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Container>(sheet, itemType, (container, cells) =>
                {
                    container.ContainerType = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value) ? cells[8].value.Trim() : "Bag";
                    container.GridWidth     = cells.Count > 9 ? int.Parse(cells[9].value) : 0;
                    container.GridHeight    = cells.Count > 10 ? int.Parse(cells[10].value) : 0;
                }, container => container.ContainerType)); // 이름 중간에 컨테이너 종류
                break;
            case EItemType.WeaponMelee:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Weapon>(sheet, itemType, (melee, cells) =>
                {
                    melee.WeaponType      = "Melee";
                    melee.Damage          = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value) ? float.Parse(cells[8].value) : 0f;
                    melee.AttackSpeed     = cells.Count > 9 && !string.IsNullOrEmpty(cells[9].value) ? float.Parse(cells[9].value) : 1f;
                    melee.WeaponMeleeType = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? cells[10].value.Trim() : "TwoHand_Blunt";
                    melee.HandType        = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? cells[11].value.Trim() : "TwoHand";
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
                    medical.HealAmount  = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value) ? float.Parse(cells[8].value) : 0f;
                    medical.UseTime     = cells.Count > 9 && !string.IsNullOrEmpty(cells[9].value) ? float.Parse(cells[9].value) : 0f;
                    medical.MedicalType = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? cells[10].value.Trim() : "Bandage";
                }));
                break;
            case EItemType.Food:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Food>(sheet, itemType, (food, cells) =>
                {
                    food.HungerAmount = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value) ? float.Parse(cells[8].value) : 0f;
                    food.ThirstAmount = cells.Count > 9 && !string.IsNullOrEmpty(cells[9].value) ? float.Parse(cells[9].value) : 0f;
                    food.UseTime      = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? float.Parse(cells[10].value) : 0f;
                    food.EatType      = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? cells[11].value.Trim() : "Eat";
                    food.ExpireHours  = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? float.Parse(cells[12].value) : 0f;
                    food.MaxDurability = cells.Count > 13 && !string.IsNullOrEmpty(cells[13].value) ? float.Parse(cells[13].value) : 100f; // 빈 칸은 100
                    food.CanEatPartial = cells.Count > 14 && !string.IsNullOrEmpty(cells[14].value) && bool.Parse(cells[14].value.Trim()); // 빈 칸은 false
                }));
                break;
            case EItemType.Armor:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Armor>(sheet, itemType, (armor, cells) =>
                {
                    armor.ArmorType = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value) ? cells[8].value.Trim() : "Top"; // 빈 칸은 상의
                    armor.GridWidth  = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? int.Parse(cells[11].value) : 0; // 주머니 — 빈 칸은 없음
                    armor.GridHeight = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? int.Parse(cells[12].value) : 0;
                }));
                break;
            default: // 전용 칸 없는 아이템 (General · Tool)
                SaveSheet(itemType, ParseRows<ItemDataDTO>(sheet, itemType, null));
                break;
        }

        OnSheetDone();
    }

    // 레시피 시트 읽기 — 제작할 물건 | 재료1 | 개수 | 재료2 | 개수 … (재료는 빈 칸이 나올 때까지)
    private static void OnRecipeSheetLoaded(GstuSpreadSheet sheet)
    {
        // 제목 줄도 없는 응답은 저장 안 함 — 기존 파일 유지
        if (sheet.rows.primaryDictionary.Count == 0)
        {
            Debug.LogError("[Tools_ItemDataFetcher] HideoutFurniture_Recipe_Sheet 읽기 실패 — 기존 파일을 유지합니다.");
            OnSheetDone();
            return;
        }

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
        SheetCounts["Recipe"] = data.Recipes.Count;

        OnSheetDone();
    }

    // 시트 하나 끝 — 모두 끝나면 새로고침 · 완료 로그
    private static void OnSheetDone()
    {
        LoadedSheets++;
        if (LoadedSheets < TotalSheets) return;

        AssetDatabase.Refresh();

        // 시트별 개수 — 타입 순서, 레시피는 마지막
        List<string> sheetNames = new List<string>(Enum.GetNames(typeof(EItemType))) { "Recipe" };
        List<string> countTexts = new List<string>();
        foreach (string sheetName in sheetNames)
            if (SheetCounts.TryGetValue(sheetName, out int count)) countTexts.Add($"{sheetName} {count}");

        Debug.Log($"[Tools_ItemDataFetcher] 저장 완료 — 총 {TotalItems}개 아이템 → {SaveDir}/ItemData_{{종류}}.json\n{string.Join(" · ", countTexts)}");
    }

    // 시트의 줄들을 DTO 목록으로 변환 — 공통 필드 후 setExtra로 전용 필드 채움, getMiddle은 이름 중간에 넣을 값 (없으면 생략)
    private static List<T> ParseRows<T>(GstuSpreadSheet sheet, EItemType itemType, Action<T, List<GSTU_Cell>> setExtra, Func<T, string> getMiddle = null) where T : ItemDataDTO, new()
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
                SetNames(dto, itemType, getMiddle?.Invoke(dto));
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
        dto.ID          = cells[1].value.Trim(); // 시트에는 마지막 이름만 — SetNames에서 완성
        dto.Name        = cells[2].value;
        dto.Description = cells[3].value;
        dto.Weight      = float.Parse(cells[4].value);
        dto.MaxStack    = int.Parse(cells[5].value);
        dto.TileSizeX   = int.Parse(cells[6].value);
        dto.TileSizeY   = int.Parse(cells[7].value);
    }

    // ID · 아이콘 · 프리팹 이름 완성 — {시트}_{중간}_{ID} · Icon_{중간}_{ID} · PF_{중간}_{ID} (중간이 없으면 생략)
    private static void SetNames(ItemDataDTO dto, EItemType itemType, string middle)
    {
        string name = string.IsNullOrEmpty(middle) ? dto.ID : $"{middle}_{dto.ID}";

        dto.ID        = $"{itemType}_{name}";

        // 근접 무기는 손 타입 폴더에서 찾기 (예: Prefab/Item/WeaponMelee/TwoHand/PF_Bat_Wood), 옷은 옷 종류 폴더 (예: Prefab/Item/Armor/Hat/PF_Baseball_Cap)
        string prefabFolder = itemType == EItemType.WeaponMelee && dto is ItemDataDTO_Weapon weapon ? $"{itemType}/{weapon.HandType}"
                            : itemType == EItemType.Armor && dto is ItemDataDTO_Armor armor ? $"{itemType}/{armor.ArmorType}"
                            : itemType.ToString();
        string itemFolder   = $"Prefab/Item/{prefabFolder}/PF_{name}"; // 아이템별 폴더 — 프리팹 · 착용용 · 아이콘
        dto.PrefabKey = $"{itemFolder}/PF_{name}";
        dto.IconKey   = $"{itemFolder}/Icon_{name}"; // 프리팹과 같은 폴더에서 찾기 (예: Prefab/Item/WeaponMelee/TwoHand/PF_Bat_Wood/Icon_Bat_Wood)
    }

    // 시트 하나를 ItemData_{종류}.json으로 저장
    private static void SaveSheet<T>(EItemType itemType, List<T> items) where T : ItemDataDTO
    {
        if (!Directory.Exists(SaveDir)) Directory.CreateDirectory(SaveDir);

        string path = $"{SaveDir}/ItemData_{itemType}.json";
        string json = JsonUtility.ToJson(new ItemDataList<T> { Items = items }, true);
        File.WriteAllText(path, json);

        TotalItems += items.Count;
        SheetCounts[itemType.ToString()] = items.Count;
    }
}
