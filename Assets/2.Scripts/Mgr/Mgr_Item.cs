using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Mgr_Item : MonoBehaviour
{
    private Dictionary<string, Item>       Items          = new Dictionary<string, Item>();
    [SerializeField] private List<Item>     DebugItems     = new List<Item>();     // 디버그용 인스펙터 확인
    [SerializeField] private List<Item_Container> DebugBagItems  = new List<Item_Container>(); // 가방 아이템 디버그용

    private Dictionary<string, FRecipe>          Recipes      = new Dictionary<string, FRecipe>();          // 제작할 물건별 레시피 (예: Fridge)
    [SerializeField] private List<FRecipe>       DebugRecipes = new List<FRecipe>();                       // 디버그용 인스펙터 확인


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
            item.SetSlot(save.SlotX, save.SlotY);
            if (save.IsRotated) item.ToggleRotation();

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

        // 원거리 무기 — 전용 클래스가 없어 일반 아이템으로 (클래스 추가 예정)
        foreach (ItemDataDTO_Weapon dto in LoadList<ItemDataDTO_Weapon>(EItemType.WeaponRanged))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            Add(new Item(EItemType.WeaponRanged, rarity, dto.ID, dto.Name, dto.Description,
                         dto.Weight, dto.MaxStack, dto.TileSizeX, dto.TileSizeY, icon, prefab));
        }

        // 근접 무기
        foreach (ItemDataDTO_Weapon dto in LoadList<ItemDataDTO_Weapon>(EItemType.WeaponMelee))
        {
            LoadResources(dto, out ERarity rarity, out Sprite icon, out GameObject prefab);
            EWeaponType      weaponType      = Enum.Parse<EWeaponType>(dto.WeaponType);
            EWeaponMeleeType weaponMeleeType = Enum.Parse<EWeaponMeleeType>(dto.WeaponMeleeType);
            EWeaponHandType  handType        = string.IsNullOrEmpty(dto.HandType) ? EWeaponHandType.TwoHand : Enum.Parse<EWeaponHandType>(dto.HandType); // 칸 없으면 양손
            Add(new Item_Weapon_Melee(rarity, dto.ID, dto.Name, dto.Description,
                                      dto.Weight, dto.TileSizeX, dto.TileSizeY, icon, prefab,
                                      weaponType, weaponMeleeType, handType, dto.Damage, dto.AttackSpeed));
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
                                   dto.ThrowForce, Enum.Parse<ENoiseType>(dto.NoiseType)));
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
}
