using UnityEngine;

// 던지는 아이템 — 오른쪽 허리 칸에만 장착 · 오른손으로 던짐, 깨질 때 소음 (값은 Mgr_Noise)
[System.Serializable]
public class Item_Throwable : Item
{
    [field: SerializeField] public float      ThrowForce { get; private set; } // 던지는 힘
    [field: SerializeField] public ENoiseType NoiseType  { get; private set; } // 부딪혀 깨질 때 소음 종류

    public Item_Throwable(ERarity rarity, string id, string name, string description,
                          float weight, int maxStack, int tileSizeX, int tileSizeY, Sprite icon, GameObject prefab,
                          float throwForce, ENoiseType noiseType)
        : base(EItemType.Throwable, rarity, id, name, description, weight, maxStack, tileSizeX, tileSizeY, icon, prefab)
    {
        ThrowForce = throwForce;
        NoiseType  = noiseType;
    }
}
