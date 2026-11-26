using UnityEngine;

// 옷 종류
public enum EArmorType
{
    Hat,    // 모자
    Outer,  // 겉옷
    Top,    // 상의
    Bottom, // 하의
    Shoes,  // 신발
}

[System.Serializable]
public class Item_Armor : Item
{
    [field: SerializeField] public EArmorType ArmorType { get; private set; } // 옷 종류
    [field: SerializeField] public GameObject WornPrefab { get; private set; } // 착용용 프리팹 (PF_{이름}_Worn)
    public void SetWornPrefab(GameObject wornPrefab) { WornPrefab = wornPrefab; }
    [field: SerializeField] public InventoryData PocketInventory { get; private set; } // 주머니 칸 (하의 · 겉옷, 0×0 = 주머니 없음)
    public override InventoryData InnerInventory => PocketInventory.GridWidth > 0 && PocketInventory.GridHeight > 0 ? PocketInventory : null; // 주머니가 있을 때만

    public Item_Armor(ERarity rarity, string id, string name, string description,
                      float weight, int maxStack, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                      EArmorType armorType, int gridWidth, int gridHeight)
        : base(EItemType.Armor, rarity, id, name, description, weight, maxStack, tileSizeX, tileSizeY, icon, prefab)
    {
        ArmorType       = armorType;
        PocketInventory = new InventoryData
        {
            GridWidth  = gridWidth,
            GridHeight = gridHeight
        };
    }

    // PocketInventory를 독립적으로 복사
    public override Item Copy()
    {
        Item_Armor copy = (Item_Armor)base.Copy(); // 이벤트 비우기 포함
        copy.PocketInventory = new InventoryData
        {
            GridWidth  = PocketInventory.GridWidth,
            GridHeight = PocketInventory.GridHeight
        };
        return copy;
    }
}
