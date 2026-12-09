using System;
using System.Collections.Generic;

// 파밍 방 종류 — 방(LootRoom)에 지정, All은 모든 방 공통 (FieldLootDistribution_Sheet A열)
public enum ELootRoom
{
    All,            // 공통 — 그 방에 정한 목록이 없을 때
    Convenience,    // 편의점
    Pharmacy,       // 약국
    Restaurant,     // 식당
    Bakery,         // 빵집 · 카페
    Outdoor,        // 아웃도어
    Household,      // 생활용품
    Bookstore,      // 서점
    Courier,        // 특송
    Office,         // 사무실
    StaffLounge,    // 직원 휴게실
    MilitaryLounge, // 장병 휴게실
    Storage,        // 창고
    Utility,        // 설비실
    Luggage,        // 수하물
    Restroom,       // 화장실
}

// 파밍 상자 종류 — 상자 · 바닥 지점에 지정 (FieldLootDistribution_Sheet B열)
public enum ELootContainer
{
    Shelf,      // 매대 · 선반
    Fridge,     // 냉장고
    Counter,    // 계산대
    Kitchen,    // 주방 조리대
    Desk,       // 책상
    Cabinet,    // 문서함 · 수납장
    Locker,     // 개인 사물함
    CoinLocker, // 코인락커
    Crate,      // 박스
    Bag,        // 가방 · 캐리어
    Medicine,   // 약장
    Floor,      // 바닥 (바닥 아이템 지점)
}

// 방 종류 × 상자 종류에 쓸 목록 하나 — 가중치로 고르고, 한 방 안에서 이 목록을 쓸 상자 수를 최소~최대로 제한 (FieldLootDistribution_Sheet 한 줄)
[Serializable]
public class FLootDistribution
{
    public string Room;      // 방 종류 (ELootRoom 이름)
    public string Container; // 상자 종류 (ELootContainer 이름)
    public string ListName;  // 쓸 목록 이름 (FieldLootList_Sheet A열)
    public int    Weight;    // 고를 가중치
    public int    MinCount;  // 한 방 안에서 이 목록을 쓸 최소 상자 수 (0 = 없음)
    public int    MaxCount;  // 한 방 안에서 이 목록을 쓸 최대 상자 수 (0 = 제한 없음)

    [NonSerialized] public ELootRoom      RoomType;      // 방 종류 (불러올 때 Room에서 변환)
    [NonSerialized] public ELootContainer ContainerType; // 상자 종류 (불러올 때 Container에서 변환)
}

// 목록 안 아이템 하나 — 한 번 뽑을 때마다 확률(%)로 따로 검사, 나오면 최소~최대 개수
[Serializable]
public class FLootItem
{
    public string ID;       // 아이템 ID
    public float  Chance;   // 한 번 뽑을 때 나올 확률 (%)
    public int    MinCount; // 나올 때 최소 개수
    public int    MaxCount; // 나올 때 최대 개수
}

// 이름 붙은 아이템 목록 — 뽑는 횟수 · 아이템 (FieldLootList_Sheet, 목록 이름 · 뽑는 횟수는 목록 첫 줄에만)
[Serializable]
public class FLootList
{
    public string          Name;                          // 목록 이름 (예: 계산대)
    public int             Rolls;                         // 뽑는 횟수
    public List<FLootItem> Items = new List<FLootItem>(); // 나올 수 있는 아이템
}

// 파밍 파일(FieldLootData.json)의 분배 · 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[Serializable]
public class LootDataList
{
    public List<FLootDistribution> Distributions = new List<FLootDistribution>();
    public List<FLootList>         Lists         = new List<FLootList>();
}
