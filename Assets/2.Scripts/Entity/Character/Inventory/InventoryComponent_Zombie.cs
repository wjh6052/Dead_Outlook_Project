using System.Collections.Generic;
using UnityEngine;

// 좀비 인벤토리 — 옷 5칸 · 가방 · 주머니 (주머니는 입은 옷에서, 조끼 · 무기 없음), 죽은 뒤 뒤지기로 열림
public class InventoryComponent_Zombie : InventoryComponent
{
    [Header("시험")]
    [Tooltip("시작할 때 넣을 아이템 (ID · 개수) — 맞는 장착 칸에 먼저, 남으면 옷 주머니 · 가방 (옷 · 가방을 먼저 적어야 그 칸에 들어감)")]
    [SerializeField] private List<FItemEntry> StartItems = new List<FItemEntry>();

    [Header("랜덤 아이템 (임시 — 드랍 표 전까지, 시작 아이템이 비었을 때만)")]
    [Tooltip("옷 칸마다 옷을 입을 확률 (0~1)")]
    [SerializeField, Range(0f, 1f)] private float ArmorChance = 0.5f;
    [Tooltip("가방을 멜 확률 (0~1)")]
    [SerializeField, Range(0f, 1f)] private float BagChance = 0.15f;
    [Tooltip("주머니 · 가방에 넣을 아이템 개수 (x 최소 ~ y 최대) — 음식 · 의료 · 기타 · 던지기 · 근접무기, 안 들어가면 버림")]
    [SerializeField] private Vector2Int ItemCountRange = new Vector2Int(0, 3);

    private bool IsLoaded; // 저장된 시체 아이템을 불러옴 — 시작 아이템 넣지 않음

    protected override bool UseClothCollision => false; // 좀비 옷은 옷-몸 접촉 계산 없음 (여러 마리라 무거움)

    private static readonly EItemType[] RandomItemTypes = { EItemType.Food, EItemType.Medical, EItemType.General, EItemType.Throwable, EItemType.WeaponMelee }; // 주머니에 넣을 종류


    private System.Collections.IEnumerator Start()
    {
        // 씬을 미리 열고 플레이하면 아이템 준비 전에 시작됨 — 준비가 끝날 때까지 대기
        yield return new WaitUntil(() => Mgr_Item.Inst != null && Mgr_Item.Inst.IsReady);
        if (IsLoaded) yield break; // 저장된 시체 — 가져간 아이템이 다시 생기지 않게

        if (StartItems.Count == 0) { AddRandomItems(); yield break; } // 시작 아이템이 없으면 랜덤

        foreach (FItemEntry entry in StartItems)
        {
            Item item = Mgr_Item.Inst.GetItem(entry.ID);
            if (item == null) { Debug.LogWarning($"[InventoryComponent_Zombie] 없는 아이템 ID — {entry.ID}"); continue; }

            item.SetAmount(Mathf.Clamp(entry.Count, 1, Mathf.Max(1, item.MaxStack)));
            item.SetHidden(true); // 스폰 아이템은 탐색 전
            if (!TryAddItem(item)) // 장착 → 하의 주머니 → 겉옷 주머니 → 가방
                Debug.LogWarning($"[InventoryComponent_Zombie] 주머니 공간 부족 — {entry.ID}");
        }
        RevealEquips();
    }

    // 저장된 시체 아이템으로 채우기 — 시작 아이템을 비우고 장착 칸 · 주머니 · 가방 불러오기 (Character_Zombie.LoadCorpse에서 호출)
    public void LoadCorpseItems(List<FEquipSave> equips)
    {
        IsLoaded = true;
        foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType)))
            if (GetEquip(slot) != null) SetEquip(slot, null); // 먼저 들어간 시작 아이템 비우기
        LoadEquips(equips);
    }

    // 랜덤 아이템 넣기 (임시) — 옷 칸마다 확률로 입히고 · 가방 확률 · 주머니 아이템 개수만큼
    private void AddRandomItems()
    {
        List<Item> all = new List<Item>(Mgr_Item.Inst.GetAllItems()); // 원본 데이터 — 넣을 때는 GetItem으로 복사

        // 1. 옷 — 주머니가 생겨야 아이템이 들어가므로 먼저
        foreach (EArmorType type in System.Enum.GetValues(typeof(EArmorType)))
        {
            if (Random.value >= ArmorChance) continue;
            TryAddRandom(all.FindAll(i => i is Item_Armor armor && armor.ArmorType == type));
        }

        // 2. 가방
        if (Random.value < BagChance)
            TryAddRandom(all.FindAll(i => i is Item_Container bag && bag.ContainerType == EContainerType.Bag));

        // 3. 주머니 · 가방 아이템
        List<Item> pool = all.FindAll(i => System.Array.IndexOf(RandomItemTypes, i.ItemType) >= 0);
        int count = Random.Range(ItemCountRange.x, ItemCountRange.y + 1);
        for (int n = 0; n < count; n++) TryAddRandom(pool);

        RevealEquips();
    }

    // 장착 칸 아이템 드러내기 — 입은 옷 · 멘 가방은 몸에 보이므로 탐색 없음 (주머니 · 가방 안은 탐색 전 유지)
    private void RevealEquips()
    {
        foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType)))
        {
            Item equip = GetEquip(slot);
            if (equip != null) equip.SetHidden(false);
        }
    }

    // 목록에서 하나 골라 1개 넣기 — 장착 → 주머니 → 가방, 들어가지 않으면 버림
    private void TryAddRandom(List<Item> candidates)
    {
        if (candidates.Count == 0) return;

        Item item = Mgr_Item.Inst.GetItem(candidates[Random.Range(0, candidates.Count)].ID);
        if (item == null) return;
        item.SetAmount(1);
        item.SetHidden(true); // 스폰 아이템은 탐색 전
        TryAddItem(item);
    }
}
