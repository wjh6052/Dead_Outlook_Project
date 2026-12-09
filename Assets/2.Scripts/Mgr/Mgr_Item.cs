using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Mgr_Item : MonoBehaviour
{
    [Header("아이템 탐색")]
    [Tooltip("노멀 아이템 탐색 시간 (초) — 상자 · 시체의 스폰 아이템이 드러나는 시간")]
    [SerializeField, Min(0f)] private float SearchTimeNormal    = 1.5f;
    [Tooltip("레어 아이템 탐색 시간 (초)")]
    [SerializeField, Min(0f)] private float SearchTimeRare      = 3f;
    [Tooltip("에픽 아이템 탐색 시간 (초)")]
    [SerializeField, Min(0f)] private float SearchTimeEpic      = 4.5f;
    [Tooltip("유니크 아이템 탐색 시간 (초)")]
    [SerializeField, Min(0f)] private float SearchTimeUnique    = 6f;
    [Tooltip("레전더리 아이템 탐색 시간 (초)")]
    [SerializeField, Min(0f)] private float SearchTimeLegendary = 7.5f;

    private Dictionary<string, Item>       Items          = new Dictionary<string, Item>();
    [Header("디버그")]
    [SerializeField] private List<Item>     DebugItems     = new List<Item>();     // 디버그용 인스펙터 확인
    [SerializeField] private List<Item_Container> DebugBagItems  = new List<Item_Container>(); // 가방 아이템 디버그용

    private Dictionary<string, FRecipe>          Recipes      = new Dictionary<string, FRecipe>();          // 제작할 물건별 레시피 (예: Fridge)
    [SerializeField] private List<FRecipe>       DebugRecipes = new List<FRecipe>();                       // 디버그용 인스펙터 확인

    private Dictionary<string, FLootList> LootLists         = new Dictionary<string, FLootList>(); // 이름별 파밍 목록
    private List<FLootDistribution>       LootDistributions = new List<FLootDistribution>();       // 방 종류 × 상자 종류에 쓸 목록


    public static Mgr_Item Inst { get; private set; }
    public bool IsReady { get; private set; } // 아이템 데이터를 다 불러왔는지 (C_ItemMgrSetUp 끝)

    // 싱글톤 등록 — 아이템 불러오기는 Mgr_Game이 C_ItemMgrSetUp으로 실행
    private void Awake()
    {
        Inst = this;
    }

    // 준비 — 아이템 데이터 불러오기, 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기)
    public IEnumerator C_ItemMgrSetUp(Action<bool> onComplete)
    {
        LoadFromJson();

        // 불러온 아이템이 없으면 알림 후 키 입력 시 게임 종료
        if (Items.Count == 0)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("아이템 준비 실패 — 불러온 아이템 없음 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        LoadRecipes(); // 레시피 — 재료 ID 확인을 위해 아이템 다음에
        LoadLoot();    // 파밍 — 아이템 ID 확인을 위해 아이템 다음에

        IsReady = true;
        onComplete?.Invoke(true);
    }


    // 월드에 아이템 스폰 — map을 넘기면 그 맵에, 없으면 현재 맵에 등록, 만든 아이템 반환 (실패 null)
    public Interactable_Item SpawnItem(Item item, Vector3 pos)
    {
        if (item?.Prefab == null)
        {
            Debug.LogWarning($"[Mgr_Item] SpawnItem 실패 — {item?.Name} 프리팹 없음");
            return null;
        }

        GameObject go = Instantiate(item.Prefab, pos, Quaternion.identity);
        Interactable_Item worldItem = go.GetComponent<Interactable_Item>() ?? go.AddComponent<Interactable_Item>();
        worldItem.Init(item, pos);

        // 현재 맵에 등록
        MapController map = Mgr_Map.Inst.CurrentMap;
        if (map != null)
        {
            SceneManager.MoveGameObjectToScene(go, map.gameObject.scene); // 현재 맵 씬으로 이동
            map.AddDropItem(worldItem);
        }
        return worldItem;
    }


    public IEnumerable<Item> GetAllItems() => Items.Values;

    // 희귀도별 아이템 탐색 시간 (초)
    public float GetSearchTime(ERarity rarity)
    {
        switch (rarity)
        {
            case ERarity.Normal:    return SearchTimeNormal;
            case ERarity.Rare:      return SearchTimeRare;
            case ERarity.Epic:      return SearchTimeEpic;
            case ERarity.Unique:    return SearchTimeUnique;
            case ERarity.Legendary: return SearchTimeLegendary;
            default:                return 0f;
        }
    }

    // ID로 아이템 반환
    public Item GetItem(string id)
    {
        return GetItemData(id)?.Copy();
    }

    // ID로 원본 데이터 반환 — 복사 없음, 표시용 읽기 전용 (수정 금지 · 인벤토리에 넣지 말 것)
    public Item GetItemData(string id)
    {
        Items.TryGetValue(id, out Item item);
        return item;
    }

    // 저장 목록으로 아이템 생성 · 배치 — Parent 0은 target 칸에, 그 외는 그 번호 가방 안에 (저장된 위치 그대로)
    public void LoadItems(InventoryData target, List<FBoxItemSave> saves)
    {
        if (saves == null) return;

        List<Item> created = new List<Item>(); // 번호(1부터)로 가방 찾기 — 없는 ID도 null로 자리 유지
        foreach (FBoxItemSave save in saves)
        {
            Item item = GetItem(save.ID);
            created.Add(item);
            if (item == null) { Debug.LogWarning($"[Mgr_Item] 없는 아이템 ID: {save.ID}"); continue; }

            item.SetAmount(save.Amount);
            if (item is Item_Food food) food.SetFreshness(save.Freshness, save.Durability); // 음식이면 신선도 · 내구도
            if (item is Item_Armor armor) armor.LoadDurability(save.Durability);           // 옷이면 내구도
            if (item is Item_Weapon weapon) weapon.LoadDurability(save.Durability);        // 무기면 내구도
            if (item is Item_Throwable throwable) throwable.LoadThrowCounts(save.Durability); // 던지는 아이템이면 던진 횟수
            item.SetSlot(save.SlotX, save.SlotY);
            if (save.IsRotated) item.ToggleRotation();
            item.SetHidden(save.IsHidden); // 탐색 전 여부

            InventoryData into = save.Parent == 0 ? target : created[save.Parent - 1]?.InnerInventory; // 가방 · 주머니 있는 옷
            if (into == null) { Debug.LogWarning($"[Mgr_Item] 담긴 가방 없음 — {save.ID} 건너뜀 (Parent {save.Parent})"); continue; }

            into.Items.Add(item); // 저장된 위치 그대로 (자동 배치 X)
        }
    }

    



    #region 플레이시 아이템 정보 변환
    // JSON에서 아이템 데이터 로드 — 시트별 파일 ItemData_{종류}.json
    private void LoadFromJson()
    {
        // 전용 칸 없는 아이템 (General · Tool)
        foreach (EItemType itemType in new[] { EItemType.General, EItemType.Tool })
        {
            foreach (ItemDataDTO dto in LoadList<ItemDataDTO>(itemType))
            {
                LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
                Add(new Item(itemType, rarity, dto.ID, dto.Name, dto.Description,
                             dto.Weight, dto.MaxStack, dto.TileSizeX, dto.TileSizeY, icon, prefab));
            }
        }

        // 옷
        foreach (ItemDataDTO_Armor dto in LoadList<ItemDataDTO_Armor>(EItemType.Armor))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            Item_Armor armor = new Item_Armor(rarity, dto.ID, dto.Name, dto.Description,
                                              dto.Weight, dto.MaxStack, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                                              Enum.Parse<EArmorType>(dto.ArmorType),
                                              Enum.TryParse(dto.FootwearType, out EFootwearType footwear) ? footwear : EFootwearType.Barefoot, // 빈 값은 맨발
                                              dto.Defense, dto.MaxDurability, dto.RepairAmount, dto.TearCloth, dto.GridWidth, dto.GridHeight);
            armor.SetWornPrefab(LoadWornPrefab(dto, prefab));
            Add(armor);
        }

        // 근접 무기
        foreach (ItemDataDTO_Weapon dto in LoadList<ItemDataDTO_Weapon>(EItemType.WeaponMelee))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            EWeaponType      weaponType      = Enum.Parse<EWeaponType>(dto.WeaponType);
            EWeaponMeleeType weaponMeleeType = Enum.Parse<EWeaponMeleeType>(dto.WeaponMeleeType);
            EWeaponHandType  handType        = string.IsNullOrEmpty(dto.HandType) ? EWeaponHandType.TwoHand : Enum.Parse<EWeaponHandType>(dto.HandType); // 칸 없으면 양손
            EWeaponHitSoundType hitSoundType = Enum.TryParse(dto.HitSoundType, out EWeaponHitSoundType hitSound) ? hitSound : EWeaponHitSoundType.Metal_Tool; // 빈 값은 한손 쇠
            Add(new Item_Weapon_Melee(rarity, dto.ID, dto.Name, dto.Description,
                                      dto.Weight, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                                      weaponType, weaponMeleeType, hitSoundType, handType, dto.Damage, dto.AttackSpeed, dto.MaxDurability, dto.RepairAmount));
        }

        // 치료
        foreach (ItemDataDTO_Medical dto in LoadList<ItemDataDTO_Medical>(EItemType.Medical))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            Add(new Item_Medical(rarity, dto.ID, dto.Name, dto.Description,
                                 dto.Weight, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                                 dto.HealAmount, dto.UseTime, Enum.Parse<EMedicalType>(dto.MedicalType)));
        }

        // 음식
        foreach (ItemDataDTO_Food dto in LoadList<ItemDataDTO_Food>(EItemType.Food))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            Add(new Item_Food(rarity, dto.ID, dto.Name, dto.Description,
                              dto.Weight, dto.MaxStack, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                              dto.HungerAmount, dto.ThirstAmount, dto.UseTime, Enum.Parse<EEatType>(dto.EatType), dto.ExpireHours,
                              dto.MaxDurability, dto.CanEatPartial));
        }

        // 던지는 아이템
        foreach (ItemDataDTO_Throwable dto in LoadList<ItemDataDTO_Throwable>(EItemType.Throwable))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            Add(new Item_Throwable(rarity, dto.ID, dto.Name, dto.Description,
                                   dto.Weight, dto.MaxStack, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                                   dto.ThrowForce, Enum.Parse<ENoiseType>(dto.NoiseType), dto.MaxThrowCount));
        }

        // 컨테이너
        foreach (ItemDataDTO_Container dto in LoadList<ItemDataDTO_Container>(EItemType.Container))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            EContainerType containerType = Enum.Parse<EContainerType>(dto.ContainerType);
            Add(new Item_Container(EItemType.Container, rarity, dto.ID, dto.Name, dto.Description,
                                   dto.Weight, dto.MaxStack, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                                   containerType, dto.GridWidth, dto.GridHeight));
        }

        RefreshDebugList();
    }

    // ItemData_{종류}.json 불러오기 — 파일이 없거나 읽기 실패면 경고 후 빈 목록
    private List<T> LoadList<T>(EItemType itemType) where T : ItemDataDTO
    {
        string path = GetItemDataPath(itemType);
        if (!File.Exists(path))
        {
            Debug.LogWarning($"[Mgr_Item] ItemData_{itemType}.json 없음 — Tools/Dead Outlook/데이터/구글시트 업데이트 실행 필요: {path}");
            return new List<T>();
        }

        try   { return JsonUtility.FromJson<ItemDataList<T>>(File.ReadAllText(path)).Items; }
        catch (Exception e) { Debug.LogWarning($"[Mgr_Item] ItemData_{itemType}.json 읽기 실패: {path}\n{e.Message}"); return new List<T>(); }
    }

    // 아이템 데이터 파일 경로 — {게임 폴더}/GameData/ItemData/ItemData_{종류}.json
    private string GetItemDataPath(EItemType itemType)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        return Path.Combine(root, "GameData", "ItemData", $"ItemData_{itemType}.json");
    }

    // 공통 리소스 불러오기 — 희귀도 · 아이콘 · 프리팹 (경로가 틀리면 기본값으로 대체)
    private void LoadResources(ItemDataDTO dto, out ERarity rarity, out Sprite icon, out GameObject prefab)
    {
        rarity = Enum.Parse<ERarity>(dto.Rarity);

        icon = Resources.Load<Sprite>(dto.IconKey);
        if (icon == null)
        {
            Debug.LogWarning($"아이콘을 찾지 못했습니다 ({dto.ID}) — {dto.IconKey}");
            icon = Resources.Load<Sprite>("UI/Icon/Icon_Temp"); // 경로가 틀리면 기본 아이콘으로 대체
        }

        string prefabKey = string.IsNullOrEmpty(dto.PrefabKey) ? "Prefab/Item/PF_TestItem" : dto.PrefabKey;
        prefab = Resources.Load<GameObject>(prefabKey);
        if (prefab == null)
        {
            Debug.LogWarning($"프리팹을 찾지 못했습니다 ({dto.ID}) — {prefabKey}");
            prefab = Resources.Load<GameObject>("Prefab/Item/PF_TestItem"); // 경로가 틀리면 테스트 프리팹으로 대체
        }
    }

    // 옷 착용용 프리팹 — {PrefabKey}_Worn, 없으면 EquipItem_Armor가 있는 바닥 프리팹으로 대체 (나누기 전 옷)
    private GameObject LoadWornPrefab(ItemDataDTO dto, GameObject prefab)
    {
        GameObject worn = string.IsNullOrEmpty(dto.PrefabKey) ? null : Resources.Load<GameObject>(dto.PrefabKey + "_Worn");
        if (worn != null) return worn;

        return prefab != null && prefab.GetComponent<EquipItem_Armor>() != null ? prefab : null;
    }

    // 아이템 추가
    public void Add(Item item)
    {
        Items[item.ID] = item;
    }

    // 로드 완료 후 Dictionary → 디버그 리스트 변환
    public void RefreshDebugList()
    {
        DebugItems.Clear();
        DebugBagItems.Clear();
        foreach (var pair in Items)
        {
            switch (pair.Value)
            {
                case Item_Container bag:
                    DebugBagItems.Add(bag);
                    break;
                default:
                    DebugItems.Add(pair.Value);
                    break;
            }
        }

        //Debug.Log("아이템 로드 완료");
    }

    #endregion



    #region 레시피

    // 제작할 물건의 레시피 (예: Fridge) — 없으면 null
    public FRecipe GetRecipe(string furnitureId)
    {
        Recipes.TryGetValue(furnitureId, out FRecipe recipe);
        return recipe;
    }

    // 모든 레시피 — 제작 패널 목록용
    public IEnumerable<FRecipe> GetAllRecipes()
    {
        return Recipes.Values;
    }

    // 제작 가능한 레시피만 (시트 C열) — 제작 탭 목록용
    public IEnumerable<FRecipe> GetCraftRecipes()
    {
        foreach (FRecipe recipe in Recipes.Values)
            if (recipe.CanCraft) yield return recipe;
    }

    // HideoutFurniture_RecipeData.json 불러오기 — 제작할 물건 · 재료 ID 확인 (틀리면 경고)
    private void LoadRecipes()
    {
        Recipes.Clear();
        DebugRecipes.Clear();

        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "RecipeData", "HideoutFurniture_RecipeData.json"); // {게임 폴더}/GameData/RecipeData/HideoutFurniture_RecipeData.json
        if (!File.Exists(path))
        {
            Debug.LogWarning($"[Mgr_Item] HideoutFurniture_RecipeData.json 없음 — Tools/Dead Outlook/데이터/구글시트 업데이트 실행 필요: {path}");
            return;
        }

        RecipeDataList data;
        try   { data = JsonUtility.FromJson<RecipeDataList>(File.ReadAllText(path)); }
        catch (Exception e) { Debug.LogWarning($"[Mgr_Item] HideoutFurniture_RecipeData.json 읽기 실패: {path}\n{e.Message}"); return; }

        foreach (FRecipe recipe in data.Recipes)
        {
            // 제작할 물건 — 은신처 가구 이름(EHideoutBoxType)만, 아니면 건너뜀
            if (!Enum.TryParse(recipe.Result, out EHideoutBoxType boxType))
            {
                Debug.LogWarning($"[Mgr_Item] 레시피 제작할 물건 없음 — {recipe.Result}");
                continue;
            }
            recipe.BoxType = boxType; // 설치 모드에 넘길 상자 종류

            // 재료 ID — 아이템 데이터에 없으면 경고
            foreach (FRecipeMaterial material in recipe.Materials)
                if (!Items.ContainsKey(material.ID))
                    Debug.LogWarning($"[Mgr_Item] 레시피 재료 없음 — {recipe.Result} : {material.ID}");

            Recipes[recipe.Result] = recipe;
            DebugRecipes.Add(recipe);
        }
    }

    #endregion



    #region 필드 파밍

    // 방 종류 × 상자 종류에 쓸 목록들 — 그 방에 정한 게 없으면 공통(All), 그것도 없으면 빈 목록
    public List<FLootDistribution> GetLootDistributions(ELootRoom room, ELootContainer container)
    {
        List<FLootDistribution> result = LootDistributions.FindAll(d => d.RoomType == room && d.ContainerType == container);
        if (result.Count == 0 && room != ELootRoom.All)
            result = LootDistributions.FindAll(d => d.RoomType == ELootRoom.All && d.ContainerType == container);
        return result;
    }

    // 한 방의 같은 종류 상자들에 목록 나눠 주기 — 최소를 못 채운 목록부터 가중치로, 최대에 닿은 목록은 제외 (고를 게 없으면 null = 빈 상자)
    public List<string> PickLootLists(ELootRoom room, ELootContainer container, int boxCount)
    {
        List<FLootDistribution> dists  = GetLootDistributions(room, container);
        Dictionary<FLootDistribution, int> used = new Dictionary<FLootDistribution, int>(); // 목록별 쓴 상자 수
        foreach (FLootDistribution dist in dists) used[dist] = 0;

        List<string> result = new List<string>();
        for (int i = 0; i < boxCount; i++)
        {
            List<FLootDistribution> candidates = dists.FindAll(d => used[d] < d.MinCount);                     // 최소를 못 채운 목록 먼저
            if (candidates.Count == 0) candidates = dists.FindAll(d => d.MaxCount == 0 || used[d] < d.MaxCount); // 최대에 닿지 않은 목록

            FLootDistribution pick = PickWeighted(candidates);
            if (pick != null) used[pick]++;
            result.Add(pick != null ? pick.ListName : null);
        }

        // 순서 섞기 — 최소로 먼저 고른 목록이 앞 상자에만 몰리지 않게
        for (int i = result.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }
        return result;
    }

    // 가중치로 하나 고르기 — 후보가 없으면 null
    private FLootDistribution PickWeighted(List<FLootDistribution> candidates)
    {
        int total = 0;
        foreach (FLootDistribution dist in candidates) total += dist.Weight;
        if (total <= 0) return null;

        int roll = UnityEngine.Random.Range(0, total);
        foreach (FLootDistribution dist in candidates)
        {
            roll -= dist.Weight;
            if (roll < 0) return dist;
        }
        return null;
    }

    // 목록에서 아이템 뽑기 — 뽑는 횟수만큼 아이템마다 확률 검사, 나오면 최소~최대 개수 (없는 목록 · null은 빈 결과)
    public List<FItemEntry> RollLootList(string listName)
    {
        List<FItemEntry> result = new List<FItemEntry>();
        if (string.IsNullOrEmpty(listName) || !LootLists.TryGetValue(listName, out FLootList list)) return result;

        for (int i = 0; i < list.Rolls; i++)
            foreach (FLootItem item in list.Items)
                if (UnityEngine.Random.value * 100f < item.Chance)
                    result.Add(new FItemEntry { ID = item.ID, Count = UnityEngine.Random.Range(item.MinCount, item.MaxCount + 1) });
        return result;
    }

    // FieldLootData.json 불러오기 — 아이템 ID · 방 · 상자 종류 · 목록 이름 확인 (틀리면 경고 후 그 항목 제외)
    private void LoadLoot()
    {
        LootLists.Clear();
        LootDistributions.Clear();

        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GameData", "LootData", "FieldLootData.json"); // {게임 폴더}/GameData/LootData/FieldLootData.json
        if (!File.Exists(path))
        {
            Debug.LogWarning($"[Mgr_Item] FieldLootData.json 없음 — Tools/Dead Outlook/데이터/구글시트 업데이트 실행 필요: {path}");
            return;
        }

        LootDataList data;
        try   { data = JsonUtility.FromJson<LootDataList>(File.ReadAllText(path)); }
        catch (Exception e) { Debug.LogWarning($"[Mgr_Item] FieldLootData.json 읽기 실패: {path}\n{e.Message}"); return; }

        // 목록 — 아이템 데이터에 없는 ID는 빼고 경고
        foreach (FLootList list in data.Lists)
        {
            list.Items.RemoveAll(item =>
            {
                if (Items.ContainsKey(item.ID)) return false;
                Debug.LogWarning($"[Mgr_Item] 파밍 목록 아이템 없음 — {list.Name} : {item.ID}");
                return true;
            });
            LootLists[list.Name] = list;
        }

        // 분배 — 방 · 상자 종류 이름 변환, 틀리거나 없는 목록이면 건너뜀
        foreach (FLootDistribution dist in data.Distributions)
        {
            if (!Enum.TryParse(dist.Room, out ELootRoom room) || !Enum.TryParse(dist.Container, out ELootContainer container))
            {
                Debug.LogWarning($"[Mgr_Item] 파밍 분배 종류 없음 — {dist.Room} · {dist.Container}");
                continue;
            }
            if (!LootLists.ContainsKey(dist.ListName))
            {
                Debug.LogWarning($"[Mgr_Item] 파밍 분배 목록 없음 — {dist.Room} · {dist.Container} : {dist.ListName}");
                continue;
            }

            dist.RoomType      = room;
            dist.ContainerType = container;
            LootDistributions.Add(dist);
        }
    }

    #endregion
}
