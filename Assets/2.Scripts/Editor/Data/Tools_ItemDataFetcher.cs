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
using TinyJSON;

public class Tools_ItemDataFetcher : EditorWindow
{
    private static readonly string SheetID    = "1UCd3jIo20DEq1X40wNzIar4UIqBldI7rN66u5g6hwUc";
    private static readonly string SaveDir    = "GameData/ItemData"; // 시트별 파일 저장 폴더 (ItemData_{종류}.json) — 프로젝트 루트 기준
    private static readonly string RecipeDir  = "GameData/RecipeData"; // 레시피 파일 저장 폴더 (HideoutFurniture_RecipeData.json) — 프로젝트 루트 기준
    private static readonly string StatDir    = "GameData/PlayerStatData"; // 플레이어 스탯 파일 저장 폴더 (PlayerStatData.json) — 프로젝트 루트 기준
    private static readonly string NoiseDir   = "GameData/NoiseData"; // 소음 파일 저장 폴더 (NoiseData.json) — 프로젝트 루트 기준
    private static readonly string LootDir    = "GameData/LootData"; // 파밍 파일 저장 폴더 (FieldLootData.json) — 프로젝트 루트 기준
    private const string LootDistributionSheet = "FieldLootDistribution_Sheet"; // 방 종류 × 상자 종류 → 목록
    private const string LootListSheet         = "FieldLootList_Sheet";         // 목록별 아이템

    private static int            TotalSheets;
    private static int            LoadedSheets;
    private static int            TotalItems;   // 저장한 전체 아이템 수 (완료 로그용)
    private static readonly Dictionary<string, int> SheetCounts = new Dictionary<string, int>(); // 시트별 저장 개수 (완료 로그용)
    private static readonly Dictionary<string, string> NameToID = new Dictionary<string, string>(); // 아이템 이름 → ID (레시피 칸 변환용)
    private static int            TotalItemSheets;  // 읽을 아이템 시트 수
    private static int            LoadedItemSheets; // 끝난 아이템 시트 수
    private static bool           ItemSheetFailed;  // 아이템 시트 하나라도 읽기 실패
    private static bool           HasRecipe;        // 레시피 시트 있음 — 아이템 시트가 끝난 뒤 읽기
    private static bool           HasLoot;          // 파밍 탭 2개 있음 — 아이템 시트가 끝난 뒤 읽기

    [MenuItem("Tools/Dead Outlook/데이터/구글시트 업데이트")]
    public static void FetchItemData()
    {
        LoadedSheets = 0;
        TotalItems   = 0;
        SheetCounts.Clear();
        NameToID.Clear();
        LoadedItemSheets = 0;
        ItemSheetFailed  = false;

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
        HasRecipe       = hasRecipe;
        TotalItemSheets = readTypes.Count;

        const string statSheet = "PlayerStat_Sheet";
        bool hasStat = tabs.Contains(statSheet);
        if (!hasStat) missingSheets.Add("PlayerStat");

        const string startItemSheet = "PlayerStartItem_Sheet";
        bool hasStartItem = tabs.Contains(startItemSheet);
        if (!hasStartItem) missingSheets.Add("PlayerStartItem");

        const string noiseSheet = "Noise_Sheet";
        bool hasNoise = tabs.Contains(noiseSheet);
        if (!hasNoise) missingSheets.Add("Noise");

        bool hasLoot = tabs.Contains(LootDistributionSheet) && tabs.Contains(LootListSheet); // 두 탭을 합쳐 한 파일로 저장
        if (!hasLoot) missingSheets.Add("FieldLoot");
        HasLoot = hasLoot;

        TotalSheets = readTypes.Count + (hasRecipe ? 1 : 0) + (hasStat ? 1 : 0) + (hasStartItem ? 1 : 0) + (hasNoise ? 1 : 0) + (hasLoot ? 1 : 0); // 아이템 시트들 + 레시피 시트 + 스탯 시트 + 시작 복장 시트 + 소음 시트 + 파밍(탭 2개를 하나로)
        if (missingSheets.Count > 0)
            Debug.Log($"[Tools_ItemDataFetcher] 아직 없는 시트: {string.Join(", ", missingSheets)}");

        foreach (EItemType type in readTypes)
        {
            string    sheetName    = $"Item{type}_Sheet";
            EItemType capturedType = type;

            SpreadsheetManager.Read(new GSTU_Search(SheetID, sheetName, "A1", "Z100", "B", 1), // 줄 이름표는 중복 없는 Item_ID
                sheet => OnSheetLoaded(sheet, capturedType));
        }

        // 은신처 가구 레시피 시트 — 이름 → ID 변환 때문에 아이템 시트가 끝난 뒤 OnItemSheetDone에서 읽기 (파밍 탭도 같음)
        if ((hasRecipe || hasLoot) && readTypes.Count == 0)
            OnItemSheetDone();

        // 플레이어 캐릭터별 스탯 시트
        if (hasStat)
            SpreadsheetManager.Read(new GSTU_Search(SheetID, statSheet), OnStatSheetLoaded);

        // 플레이어 캐릭터별 시작 복장 시트
        if (hasStartItem)
            SpreadsheetManager.Read(new GSTU_Search(SheetID, startItemSheet), OnStartItemSheetLoaded);

        // 소음 종류별 값 시트
        if (hasNoise)
            SpreadsheetManager.Read(new GSTU_Search(SheetID, noiseSheet), OnNoiseSheetLoaded);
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
            ItemSheetFailed = true;
            OnSheetDone();
            OnItemSheetDone();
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
                    melee.MaxDurability   = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? float.Parse(cells[12].value) : 0f; // 빈 칸은 닳지 않음
                    melee.RepairAmount    = cells.Count > 13 && !string.IsNullOrEmpty(cells[13].value) ? float.Parse(cells[13].value) : 0f; // 빈 칸은 수리 불가
                    melee.HitSoundType    = cells.Count > 14 && !string.IsNullOrEmpty(cells[14].value) ? cells[14].value.Trim() : "";           // 타격음 종류 — 빈 칸은 한손 쇠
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
                    armor.Defense       = cells.Count > 9 && !string.IsNullOrEmpty(cells[9].value) ? float.Parse(cells[9].value) : 0f;          // 빈 칸은 방어 없음
                    armor.MaxDurability = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? float.Parse(cells[10].value) : 0f;       // 빈 칸은 닳지 않음
                    armor.GridWidth  = cells.Count > 11 && !string.IsNullOrEmpty(cells[11].value) ? int.Parse(cells[11].value) : 0; // 주머니 — 빈 칸은 없음
                    armor.GridHeight = cells.Count > 12 && !string.IsNullOrEmpty(cells[12].value) ? int.Parse(cells[12].value) : 0;
                    armor.RepairAmount = cells.Count > 13 && !string.IsNullOrEmpty(cells[13].value) ? float.Parse(cells[13].value) : 0f; // 빈 칸은 수리 불가
                    armor.TearCloth    = cells.Count > 14 && !string.IsNullOrEmpty(cells[14].value) ? int.Parse(cells[14].value) : 0;    // 빈 칸은 찢을 수 없음
                    armor.FootwearType = cells.Count > 15 && !string.IsNullOrEmpty(cells[15].value) ? cells[15].value.Trim() : "";   // 발 종류 — 빈 칸은 맨발
                }));
                break;
            case EItemType.Throwable:
                SaveSheet(itemType, ParseRows<ItemDataDTO_Throwable>(sheet, itemType, (throwable, cells) =>
                {
                    throwable.ThrowForce = cells.Count > 8 && !string.IsNullOrEmpty(cells[8].value) ? float.Parse(cells[8].value) : 10f;           // 빈 칸은 10
                    throwable.NoiseType  = cells.Count > 9 && !string.IsNullOrEmpty(cells[9].value) ? cells[9].value.Trim() : "GlassBreak";       // 빈 칸은 유리 깨짐
                    throwable.MaxThrowCount = cells.Count > 10 && !string.IsNullOrEmpty(cells[10].value) ? int.Parse(cells[10].value) : 1; // 빈 칸은 1
                }));
                break;
            default: // 전용 칸 없는 아이템 (General · Tool)
                SaveSheet(itemType, ParseRows<ItemDataDTO>(sheet, itemType, null));
                break;
        }

        OnSheetDone();
        OnItemSheetDone();
    }

    // 아이템 시트 하나 끝 — 모두 끝나면 레시피 시트 읽기 (실패한 시트가 있으면 레시피는 기존 파일 유지) · 파밍 탭도 같은 방식
    private static void OnItemSheetDone()
    {
        LoadedItemSheets++;
        if (LoadedItemSheets < TotalItemSheets || (!HasRecipe && !HasLoot)) return;

        if (ItemSheetFailed || NameToID.Count == 0)
        {
            if (HasRecipe)
            {
                Debug.LogError("[Tools_ItemDataFetcher] 아이템 시트를 다 읽지 못해 레시피 이름을 변환할 수 없음 — 레시피는 기존 파일을 유지합니다.");
                OnSheetDone();
            }
            if (HasLoot)
            {
                Debug.LogError("[Tools_ItemDataFetcher] 아이템 시트를 다 읽지 못해 파밍 아이템 이름을 변환할 수 없음 — 파밍은 기존 파일을 유지합니다.");
                OnSheetDone();
            }
            return;
        }

        if (HasRecipe) SpreadsheetManager.Read(new GSTU_Search(SheetID, "HideoutFurniture_Recipe_Sheet"), OnRecipeSheetLoaded);
        if (HasLoot)   EditorCoroutineRunner.StartCoroutine(C_ReadLootSheets());
    }

    private const int RecipeMaterialColumn = 4;  // E열 — 재료1 (A 결과 · B 이름 · C 제작 가능 · D 해체 가능)
    private const int RecipeDemolishColumn = 14; // O열 — 해체1
    private const int RecipePairCount      = 5;  // 재료 · 해체 각각 최대 쌍 수

    // 레시피 시트 읽기 — 제작할 물건 | 이름 | 제작 가능 | 해체 가능 | 재료1 | 개수 … 재료5 | 개수 | 해체1 | 개수 … 해체5 | 개수 (빈 칸이 나오면 그 목록 끝)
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
                    CanCraft    = ReadCheckbox(cells, 2), // C열 — 제작 가능
                    CanDemolish = ReadCheckbox(cells, 3), // D열 — 해체 가능
                };
                ReadItemPairs(cells, RecipeMaterialColumn, recipe.Materials);     // E~N열 — 재료 · 개수
                ReadItemPairs(cells, RecipeDemolishColumn, recipe.DemolishItems); // O~X열 — 해체 아이템 · 개수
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

    // 체크박스 칸 — TRUE면 true (빈 칸 · 다른 값은 false)
    private static bool ReadCheckbox(List<GSTU_Cell> cells, int index)
    {
        return index < cells.Count && string.Equals(cells[index].value?.Trim(), "TRUE", StringComparison.OrdinalIgnoreCase);
    }

    // 아이템 · 개수 쌍 읽기 — start 열부터 최대 RecipePairCount쌍, 빈 칸이 나오면 끝
    private static void ReadItemPairs(List<GSTU_Cell> cells, int start, List<FRecipeMaterial> list)
    {
        for (int i = start; i < start + RecipePairCount * 2 && i + 1 < cells.Count; i += 2)
        {
            if (string.IsNullOrEmpty(cells[i].value)) break; // 목록 끝
            string itemName = cells[i].value.Trim();
            if (!NameToID.TryGetValue(itemName, out string id)) throw new Exception($"알 수 없는 아이템 이름 '{itemName}'"); // 시트 칸은 이름 — ID로 변환
            list.Add(new FRecipeMaterial { ID = id, Count = int.Parse(cells[i + 1].value) });
        }
    }

    // 파밍 탭 2개 읽기 — 목록 다음 분배(목록 이름 확인), 둘 다 읽으면 FieldLootData.json 하나로 저장 (하나라도 실패하면 기존 파일 유지)
    private static IEnumerator C_ReadLootSheets()
    {
        List<List<string>> listRows = null;
        List<List<string>> distRows = null;
        yield return EditorCoroutineRunner.StartCoroutine(C_ReadSheetValues(LootListSheet, rows => listRows = rows));
        yield return EditorCoroutineRunner.StartCoroutine(C_ReadSheetValues(LootDistributionSheet, rows => distRows = rows));

        if (listRows == null || distRows == null)
        {
            Debug.LogError("[Tools_ItemDataFetcher] 파밍 탭 읽기 실패 — 기존 파일을 유지합니다.");
            OnSheetDone();
            yield break;
        }

        LootDataList data = new LootDataList();
        ParseLootLists(listRows, data);
        ParseLootDistributions(distRows, data);

        if (!Directory.Exists(LootDir)) Directory.CreateDirectory(LootDir);
        File.WriteAllText($"{LootDir}/FieldLootData.json", JsonUtility.ToJson(data, true));
        Debug.Log($"[Tools_ItemDataFetcher] 파밍 저장 — 목록 {data.Lists.Count}개 · 분배 {data.Distributions.Count}줄 → {LootDir}/FieldLootData.json");
        SheetCounts["FieldLoot"] = data.Lists.Count;

        OnSheetDone();
    }

    // 탭 값을 표 그대로 읽기 (A~F열) — GSTU 줄 이름표를 쓰지 않아 같은 값이 반복돼도 경고 없음, 실패하면 null
    private static IEnumerator C_ReadSheetValues(string sheetName, Action<List<List<string>>> onComplete)
    {
        string url = $"https://sheets.googleapis.com/v4/spreadsheets/{SheetID}/values/{sheetName}!A:F";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.SetRequestHeader("Authorization", $"Bearer {SpreadsheetManager.Config.gdr.access_token}");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[Tools_ItemDataFetcher] {sheetName} 읽기 실패 ({request.responseCode})");
                onComplete?.Invoke(null);
                yield break;
            }

            List<List<string>> values = null;
            try   { values = JSON.Load(request.downloadHandler.text).Make<ValueRange>().values ?? new List<List<string>>(); }
            catch (Exception e) { Debug.LogError($"[Tools_ItemDataFetcher] {sheetName} 변환 실패: {e.Message}"); }
            onComplete?.Invoke(values);
        }
    }

    // 파밍 목록 탭 — 목록 이름 | 뽑는 횟수 | 아이템 이름 | 확률(%) | 최소 | 최대 (목록 이름 · 뽑는 횟수는 목록 첫 줄에만, 빈 칸은 뽑는 횟수 1 · 최소 1 · 최대 = 최소)
    private static void ParseLootLists(List<List<string>> rows, LootDataList data)
    {
        FLootList current = null; // 지금 채우는 목록 — 목록 줄이 틀리면 null (아래 아이템 줄 건너뜀)
        for (int r = 1; r < rows.Count; r++) // 0 = 제목 줄
        {
            List<string> cells = rows[r];
            try
            {
                string listName = LootCell(cells, 0);
                if (!string.IsNullOrEmpty(listName)) // 새 목록 시작
                {
                    current = null;
                    if (data.Lists.Exists(l => l.Name == listName)) throw new Exception($"목록 이름 중복 '{listName}'");
                    int rolls = ParseLootInt(LootCell(cells, 1), 1);
                    if (rolls < 1) throw new Exception($"뽑는 횟수 1 미만 '{listName}'");

                    current = new FLootList { Name = listName, Rolls = rolls };
                    data.Lists.Add(current);
                }

                string itemName = LootCell(cells, 2);
                if (string.IsNullOrEmpty(itemName)) continue; // 아이템 없는 줄
                if (current == null) throw new Exception("목록 이름 없는 줄");
                if (!NameToID.TryGetValue(itemName, out string id)) throw new Exception($"알 수 없는 아이템 이름 '{itemName}'"); // 시트 칸은 이름 — ID로 변환

                FLootItem item = new FLootItem { ID = id, Chance = ParseLootFloat(LootCell(cells, 3)) };
                item.MinCount = ParseLootInt(LootCell(cells, 4), 1);
                item.MaxCount = ParseLootInt(LootCell(cells, 5), item.MinCount);
                if (item.Chance <= 0f)             throw new Exception($"확률 0 이하 '{itemName}'");
                if (item.MinCount < 1)             throw new Exception($"최소 1 미만 '{itemName}'");
                if (item.MaxCount < item.MinCount) throw new Exception($"최대 < 최소 '{itemName}'");
                current.Items.Add(item);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tools_ItemDataFetcher] 파밍 목록 파싱 실패 Row {r + 1}: {e.Message}");
            }
        }
    }

    // 파밍 분배 탭 — 방 종류 | 상자 종류 | 목록 이름 | 가중치 | 최소 | 최대 (빈 칸은 가중치 1 · 최소 0 · 최대 0 = 제한 없음)
    private static void ParseLootDistributions(List<List<string>> rows, LootDataList data)
    {
        for (int r = 1; r < rows.Count; r++) // 0 = 제목 줄
        {
            List<string> cells = rows[r];
            string room      = LootCell(cells, 0);
            string container = LootCell(cells, 1);
            string listName  = LootCell(cells, 2);
            if (string.IsNullOrEmpty(room) && string.IsNullOrEmpty(container) && string.IsNullOrEmpty(listName)) continue; // 빈 줄

            try
            {
                if (!Enum.TryParse(room, out ELootRoom _))           throw new Exception($"알 수 없는 방 종류 '{room}'");
                if (!Enum.TryParse(container, out ELootContainer _)) throw new Exception($"알 수 없는 상자 종류 '{container}'");
                if (!data.Lists.Exists(l => l.Name == listName))     throw new Exception($"없는 목록 이름 '{listName}'");

                FLootDistribution dist = new FLootDistribution { Room = room, Container = container, ListName = listName };
                dist.Weight   = ParseLootInt(LootCell(cells, 3), 1);
                dist.MinCount = ParseLootInt(LootCell(cells, 4), 0);
                dist.MaxCount = ParseLootInt(LootCell(cells, 5), 0);
                if (dist.Weight <= 0)                                   throw new Exception("가중치 0 이하");
                if (dist.MinCount < 0 || dist.MaxCount < 0)             throw new Exception("최소 · 최대 음수");
                if (dist.MaxCount > 0 && dist.MinCount > dist.MaxCount) throw new Exception("최대 < 최소");
                data.Distributions.Add(dist);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tools_ItemDataFetcher] 파밍 분배 파싱 실패 Row {r + 1}: {e.Message}");
            }
        }
    }

    // 파밍 탭 칸 — 없거나 빈 칸이면 ""
    private static string LootCell(List<string> cells, int index) => cells != null && index < cells.Count && cells[index] != null ? cells[index].Trim() : "";

    // 파밍 탭 정수 칸 — 빈 칸은 empty
    private static int ParseLootInt(string value, int empty) => string.IsNullOrEmpty(value) ? empty : int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    // 파밍 탭 확률 칸 — % 표시는 떼고 읽음, 빈 칸은 0
    private static float ParseLootFloat(string value) => string.IsNullOrEmpty(value) ? 0f : float.Parse(value.Replace("%", ""), System.Globalization.CultureInfo.InvariantCulture);

    // 스탯 시트 읽기 — 캐릭터 | 최대 체력 | 근접 공격력 배율 | 최대 스태미나 | 달리기 소모 | 과적 무게 | 배고픔 감소 | 목마름 감소 | 받는 데미지 배율 | 잡힘 힘 (실제 값, 빈 칸은 -1 = 씬 기본값)
    private static void OnStatSheetLoaded(GstuSpreadSheet sheet)
    {
        // 제목 줄도 없는 응답은 저장 안 함 — 기존 파일 유지
        if (sheet.rows.primaryDictionary.Count == 0)
        {
            Debug.LogError("[Tools_ItemDataFetcher] PlayerStat_Sheet 읽기 실패 — 기존 파일을 유지합니다.");
            OnSheetDone();
            return;
        }

        PlayerStatDataList data = new PlayerStatDataList();

        foreach (var pair in sheet.rows.primaryDictionary)
        {
            if (pair.Key == 1) continue; // 제목 줄

            List<GSTU_Cell> cells = pair.Value;
            if (cells.Count < 1 || string.IsNullOrEmpty(cells[0].value)) continue; // 캐릭터 없음

            try
            {
                data.Characters.Add(new FCharacterStat
                {
                    Character       = cells[0].value.Trim(),
                    MaxHP           = ParseStat(cells, 1),
                    MeleeAttack     = ParseStat(cells, 2),
                    MaxStamina      = ParseStat(cells, 3),
                    StaminaRunCost  = ParseStat(cells, 4),
                    OverweightLimit = ParseStat(cells, 5),
                    HungerDecay     = ParseStat(cells, 6),
                    ThirstDecay     = ParseStat(cells, 7),
                    DamageTaken     = ParseStat(cells, 8),
                    GrabStrength    = ParseStat(cells, 9),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tools_ItemDataFetcher] 스탯 파싱 실패 Row {pair.Key}: {e.Message}");
            }
        }

        if (!Directory.Exists(StatDir)) Directory.CreateDirectory(StatDir);
        File.WriteAllText($"{StatDir}/PlayerStatData.json", JsonUtility.ToJson(data, true));
        Debug.Log($"[Tools_ItemDataFetcher] 플레이어 스탯 저장 — {data.Characters.Count}명 → {StatDir}/PlayerStatData.json");
        SheetCounts["PlayerStat"] = data.Characters.Count;

        OnSheetDone();
    }

    // 시작 복장 시트의 B열부터 칸 순서 — 모자 | 겉옷 | 상의 | 하의 | 신발 | 손목 | 조끼 | 가방 | 허리_R | 허리_L | 등 | 던지는 아이템
    private static readonly EEquipSlotType[] StartItemSlots =
    {
        EEquipSlotType.Hat, EEquipSlotType.Outer, EEquipSlotType.Top, EEquipSlotType.Bottom, EEquipSlotType.Shoes, EEquipSlotType.Wrist,
        EEquipSlotType.Vest, EEquipSlotType.Bag, EEquipSlotType.Hip_R, EEquipSlotType.Hip_L, EEquipSlotType.Back, EEquipSlotType.Throwable,
    };

    // 시작 복장 시트 읽기 — 캐릭터 | 칸마다 아이템 ID (빈칸은 장착 안 함)
    private static void OnStartItemSheetLoaded(GstuSpreadSheet sheet)
    {
        // 제목 줄도 없는 응답은 저장 안 함 — 기존 파일 유지
        if (sheet.rows.primaryDictionary.Count == 0)
        {
            Debug.LogError("[Tools_ItemDataFetcher] PlayerStartItem_Sheet 읽기 실패 — 기존 파일을 유지합니다.");
            OnSheetDone();
            return;
        }

        PlayerStartItemDataList data = new PlayerStartItemDataList();

        foreach (var pair in sheet.rows.primaryDictionary)
        {
            if (pair.Key == 1) continue; // 제목 줄

            List<GSTU_Cell> cells = pair.Value;
            if (cells.Count < 1 || string.IsNullOrEmpty(cells[0].value)) continue; // 캐릭터 없음

            FCharacterStartItem row = new FCharacterStartItem { Character = cells[0].value.Trim() };
            for (int i = 0; i < StartItemSlots.Length; i++)
            {
                int column = i + 1; // A열은 캐릭터
                if (cells.Count <= column || string.IsNullOrWhiteSpace(cells[column].value)) continue; // 빈칸 — 장착 안 함
                row.Equips.Add(new FStartEquip { Slot = StartItemSlots[i], ID = cells[column].value.Trim() });
            }
            data.Characters.Add(row);
        }

        if (!Directory.Exists(StatDir)) Directory.CreateDirectory(StatDir);
        File.WriteAllText($"{StatDir}/PlayerStartItemData.json", JsonUtility.ToJson(data, true));
        Debug.Log($"[Tools_ItemDataFetcher] 시작 복장 저장 — {data.Characters.Count}명 → {StatDir}/PlayerStartItemData.json");
        SheetCounts["PlayerStartItem"] = data.Characters.Count;

        OnSheetDone();
    }

    // 소음 시트 읽기 — 이름(한글, 저장 안 함) | 종류(ENoiseType) | 사거리 | 세기
    private static void OnNoiseSheetLoaded(GstuSpreadSheet sheet)
    {
        // 제목 줄도 없는 응답은 저장 안 함 — 기존 파일 유지
        if (sheet.rows.primaryDictionary.Count == 0)
        {
            Debug.LogError("[Tools_ItemDataFetcher] Noise_Sheet 읽기 실패 — 기존 파일을 유지합니다.");
            OnSheetDone();
            return;
        }

        NoiseDataList data = new NoiseDataList();

        foreach (var pair in sheet.rows.primaryDictionary)
        {
            if (pair.Key == 1) continue; // 제목 줄

            List<GSTU_Cell> cells = pair.Value;
            if (cells.Count < 4 || string.IsNullOrEmpty(cells[1].value)) continue; // 종류 없음

            try
            {
                string type = cells[1].value.Trim();
                if (!Enum.IsDefined(typeof(ENoiseType), type)) throw new Exception($"알 수 없는 소음 종류 '{type}' — ENoiseType에 없음");

                data.Noises.Add(new FNoiseData
                {
                    Type      = type,
                    Radius    = float.Parse(cells[2].value, System.Globalization.CultureInfo.InvariantCulture),
                    Intensity = float.Parse(cells[3].value, System.Globalization.CultureInfo.InvariantCulture),
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tools_ItemDataFetcher] 소음 파싱 실패 Row {pair.Key}: {e.Message}");
            }
        }

        if (!Directory.Exists(NoiseDir)) Directory.CreateDirectory(NoiseDir);
        File.WriteAllText($"{NoiseDir}/NoiseData.json", JsonUtility.ToJson(data, true));
        Debug.Log($"[Tools_ItemDataFetcher] 소음 저장 — {data.Noises.Count}종 → {NoiseDir}/NoiseData.json");
        SheetCounts["Noise"] = data.Noises.Count;

        OnSheetDone();
    }

    // 스탯 칸 읽기 — 실제 값, 빈 칸은 -1 (씬 기본값 사용)
    private static float ParseStat(List<GSTU_Cell> cells, int index) => cells.Count > index && !string.IsNullOrEmpty(cells[index].value) ? float.Parse(cells[index].value, System.Globalization.CultureInfo.InvariantCulture) : -1f;

    // 시트 하나 끝 — 모두 끝나면 새로고침 · 완료 로그
    private static void OnSheetDone()
    {
        LoadedSheets++;
        if (LoadedSheets < TotalSheets) return;

        AssetDatabase.Refresh();

        // 시트별 개수 — 타입 순서, 레시피 · 스탯은 마지막
        List<string> sheetNames = new List<string>(Enum.GetNames(typeof(EItemType))) { "Recipe", "PlayerStat", "PlayerStartItem", "Noise", "FieldLoot" };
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

        // 레시피 칸 변환용 이름 → ID
        foreach (T item in items)
        {
            string itemName = item.Name?.Trim();
            if (string.IsNullOrEmpty(itemName)) continue;
            if (NameToID.ContainsKey(itemName)) Debug.LogWarning($"[Tools_ItemDataFetcher] 아이템 이름 중복 '{itemName}' — {NameToID[itemName]} · {item.ID} (레시피는 앞의 것으로 변환)");
            else NameToID[itemName] = item.ID;
        }
    }
}
