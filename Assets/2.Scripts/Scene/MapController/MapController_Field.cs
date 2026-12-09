using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 필드 맵 컨트롤러
public class MapController_Field : MapController
{
    [field: Header("상자")]
    [field: Tooltip("이 맵의 필드 상자 (확인용)")]
    [field: SerializeField] public List<Interactable_Box_Field> Boxes { get; private set; } = new List<Interactable_Box_Field>();

    [field: Header("셔터")]
    [field: Tooltip("이 맵의 롤링 셔터 (확인용)")]
    [field: SerializeField] public List<RollingShutter> Shutters { get; private set; } = new List<RollingShutter>();

    [field: Header("문")]
    [field: Tooltip("이 맵의 부술 수 있는 문 (확인용)")]
    [field: SerializeField] public List<BreakableDoor> Doors { get; private set; } = new List<BreakableDoor>();

    [field: Header("좀비")]
    [field: Tooltip("이 맵의 시체 저장 대상 좀비 (확인용, 부활하는 시험 좀비 제외)")]
    [field: SerializeField] public List<Character_Zombie> Zombies { get; private set; } = new List<Character_Zombie>();
    public List<FZombieSave> RemovedZombies { get; private set; } = new List<FZombieSave>(); // 시체가 사라진 좀비 (ID · 죽은 시각 · 구역) — 저장해서 다음 방문에도 지움, 구역 좀비는 채울 때까지
    private readonly List<FZombieSave> AliveSaves = new List<FZombieSave>(); // 저장된 살아 있는 구역 좀비 — 구역 스폰 때 같은 ID · 아이템으로 생성

    [field: Tooltip("이 맵의 좀비 구역 (확인용)")]
    [field: SerializeField] public List<ZombieZone> ZombieZones { get; private set; } = new List<ZombieZone>();

    [Header("좀비 스폰")]
    [Tooltip("플레이어 시작 지점에서 이 거리 안에는 좀비를 만들지 않음 (m)")]
    [SerializeField] private float MinSpawnDistance = 15f;

    private readonly FieldNavMeshBaker  NavBaker = new FieldNavMeshBaker();  // NavMesh 굽기
    private readonly FieldZombieSpawner Spawner  = new FieldZombieSpawner(); // 좀비 생성





    #region 등록

    // 등록 (필드)
    protected override void RegisterToMgr()
    {
        base.RegisterToMgr(); // 부모 등록
    }

    #endregion



    #region 준비

    // 준비 작업 (필드) — 결과를 onComplete로 전달
    public override IEnumerator C_SceneSetUp(System.Action<bool> onComplete)
    {
        bool success = true;
        FindBoxes();                                            // 필드 상자 찾기
        FindShutters();                                         // 셔터 찾기 — NavMesh 굽기 전
        FindDoors();                                            // 문 찾기 — NavMesh 굽기 전
        FindZombies();                                          // 좀비 찾기
        FindZombieZones();                                      // 좀비 구역 찾기

        yield return C_LoadShutters();                          // 셔터 닫힘 정도 — NavMesh 굽기 전 (충돌체가 굽기에 들어감)
        yield return C_LoadDoors();                             // 부서진 문 — NavMesh 굽기 전 (부서진 문 자리는 일반 바닥으로)
        yield return NavBaker.C_Bake(GetMapRoots(), result => success = result); // NavMesh 굽기 — 층별 씬을 함께, 드랍 아이템 생성 전
        if (!success) { onComplete?.Invoke(false); yield break; }

        yield return C_LoadMapData(result => success = result); // 맵 데이터 불러오기
        if (success) SpawnZoneZombies();                        // 구역 좀비 생성 — 시체 복원 뒤 (시체 자리 피함)

        onComplete?.Invoke(success);
    }

    // 구역마다 정해진 마리 수만큼 좀비 생성 — 저장된 살아 있는 좀비는 같은 아이템으로 다시, 모자란 수만 새로 (죽으면 시체로 저장)
    private void SpawnZoneZombies()
    {
        int total = 0;
        foreach (ZombieZone zone in ZombieZones)
        {
            if (zone == null) continue;
            List<FZombieSave> aliveSaves = AliveSaves.FindAll(s => s.ZoneId == zone.ZoneId);
            int dead     = Zombies.FindAll(z => z.ZoneId == zone.ZoneId).Count + RemovedZombies.FindAll(r => r.ZoneId == zone.ZoneId).Count; // 아직 채울 때가 안 된 죽은 좀비 (시체 + 사라진 시체)
            int newCount = Mathf.Max(0, zone.ZombieCount - aliveSaves.Count - dead);
            List<Character_Zombie> spawned = Spawner.SpawnZone(zone, aliveSaves, newCount, SpawnPosition, MinSpawnDistance, gameObject.scene);
            Zombies.AddRange(spawned);
            total += spawned.Count;
        }
        Debug.Log($"[MapController_Field] {Map} 구역 좀비 {total}마리 생성");
    }

    // 이 맵(층별 씬 포함)의 좀비 찾기 — ZombieId가 비었거나 겹치면 제외, 부활하는 시험 좀비 제외
    private void FindZombies()
    {
        Zombies.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in GetMapRoots())
        {
            foreach (Character_Zombie zombie in root.GetComponentsInChildren<Character_Zombie>(true))
            {
                AIZombieController_Dummy dummy = zombie.GetComponent<AIZombieController_Dummy>();
                if (dummy != null && dummy.CanRevive) continue; // 부활 시험용

                if (string.IsNullOrEmpty(zombie.ZombieId)) { Debug.LogError($"[MapController_Field] ZombieId 비어 있음 — 씬 저장 확인: {zombie.name}"); continue; }
                if (!ids.Add(zombie.ZombieId))             { Debug.LogError($"[MapController_Field] ZombieId 중복: {zombie.ZombieId} ({zombie.name})"); continue; }

                Zombies.Add(zombie);
            }
        }
    }

    // 이 맵(층별 씬 포함)의 좀비 구역 찾기 — ZoneId가 비었거나 겹치면 제외, 꺼 둔 구역 제외
    private void FindZombieZones()
    {
        ZombieZones.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in GetMapRoots())
        {
            foreach (ZombieZone zone in root.GetComponentsInChildren<ZombieZone>())
            {
                if (string.IsNullOrEmpty(zone.ZoneId)) { Debug.LogError($"[MapController_Field] 구역 ZoneId 비어 있음 — 씬 저장 확인: {zone.name}"); continue; }
                if (!ids.Add(zone.ZoneId))             { Debug.LogError($"[MapController_Field] 구역 ZoneId 중복: {zone.ZoneId} ({zone.name})"); continue; }

                ZombieZones.Add(zone);
            }
        }
    }

    // 이 맵(층별 씬 포함)의 롤링 셔터 찾기 — ShutterId가 비었거나 겹치면 제외
    private void FindShutters()
    {
        Shutters.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in GetMapRoots())
        {
            foreach (RollingShutter shutter in root.GetComponentsInChildren<RollingShutter>(true))
            {
                if (string.IsNullOrEmpty(shutter.ShutterId)) { Debug.LogError($"[MapController_Field] ShutterId 비어 있음 — 씬 저장 확인: {shutter.name}"); continue; }
                if (!ids.Add(shutter.ShutterId))             { Debug.LogError($"[MapController_Field] ShutterId 중복: {shutter.ShutterId} ({shutter.name})"); continue; }

                Shutters.Add(shutter);
            }
        }
    }

    // 이 맵(층별 씬 포함)의 부술 수 있는 문 찾기 — DoorId가 비었거나 겹치면 제외
    private void FindDoors()
    {
        Doors.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in GetMapRoots())
        {
            foreach (BreakableDoor door in root.GetComponentsInChildren<BreakableDoor>(true))
            {
                if (string.IsNullOrEmpty(door.DoorId)) { Debug.LogError($"[MapController_Field] DoorId 비어 있음 — 씬 저장 확인: {door.name}"); continue; }
                if (!ids.Add(door.DoorId))             { Debug.LogError($"[MapController_Field] DoorId 중복: {door.DoorId} ({door.name})"); continue; }

                Doors.Add(door);
            }
        }
    }

    // 문이 부서짐 — 그 자리 NavMesh를 일반 바닥으로 (소음이 지나가게, BreakableDoor.TakeDamage)
    public void OnDoorBroken(BreakableDoor door)
    {
        NavBaker.OpenDoorArea(door.GetComponent<BoxCollider>());
    }

    // 시체가 사라진 좀비 지우기 — 사라진 ID로 기록 후 삭제 (안의 아이템도 같이, 맵에 들어올 때 · Character_Zombie가 기간이 지났을 때)
    public void RemoveZombie(Character_Zombie zombie)
    {
        Zombies.Remove(zombie);
        AddRemovedRecord(zombie.ZombieId, zombie.DeathTime, zombie.ZoneId);
        Destroy(zombie.gameObject);
    }

    // 사라진 시체 기록 남기기 — 구역 좀비는 죽은 지 채우기 시간이 지났으면 기록을 지움 (그 자리를 새 좀비로)
    private void AddRemovedRecord(string id, double deathTime, string zoneId)
    {
        bool isZone = !string.IsNullOrEmpty(zoneId);
        if (isZone && (deathTime <= 0.0 || Mgr_Time.Inst.TotalMinutes - deathTime >= Mgr_Map.Inst.ZombieRefillHours * 60.0)) return; // 채울 때가 됨
        if (RemovedZombies.Exists(r => r.ZombieId == id)) return;

        RemovedZombies.Add(new FZombieSave { ZombieId = id, IsRemoved = true, DeathTime = deathTime, ZoneId = zoneId, Equips = new List<FEquipSave>() });
    }

    // 사라진 시체 수 알림 — 로그, 어드민이면 시스템 메시지
    public void NotifyCorpseRemoved(int count)
    {
        if (count <= 0) return;
        Debug.Log($"[MapController_Field] {Map} 시체 {count}구 사라짐");
        if (Mgr_Test.IsAdminOn) Mgr_UI.Inst.ShowSystemMessage($"[어드민] 시체 {count}구 사라짐");
    }

    // 이 맵(층별 씬 포함)의 필드 상자 찾기 — BoxId가 비었거나 겹치면 제외
    private void FindBoxes()
    {
        Boxes.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in GetMapRoots())
        {
            foreach (Interactable_Box_Field box in root.GetComponentsInChildren<Interactable_Box_Field>(true))
            {
                if (string.IsNullOrEmpty(box.BoxId)) { Debug.LogError($"[MapController_Field] 상자 BoxId 비어 있음 — 씬 저장 확인: {box.name}"); continue; }
                if (!ids.Add(box.BoxId))             { Debug.LogError($"[MapController_Field] 상자 BoxId 중복: {box.BoxId} ({box.name})"); continue; }

                Boxes.Add(box);
            }
        }
    }

    // 셔터 닫힘 정도 불러오기 — ShutterId가 같은 셔터에 적용 (읽기 실패면 알림 후 씬에 놓인 상태로, 파일은 다음 저장 때 덮어씀)
    private IEnumerator C_LoadShutters()
    {
        List<FShutterSave> saves = Mgr_Save.Inst.LoadShutters(Map, out string error);
        if (saves == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 셔터 불러오기 실패 — {error} (아무 키나 누르면 셔터는 처음 상태로 시작)");
            yield break;
        }

        foreach (RollingShutter shutter in Shutters)
        {
            int index = saves.FindIndex(s => s.ShutterId == shutter.ShutterId);
            if (index >= 0) shutter.SetClosedPercent(saves[index].ClosedPercent);
        }
    }

    // 부서진 문 불러오기 — DoorId가 같은 문을 부서진 상태로 (읽기 실패면 알림 후 씬에 놓인 상태로, 파일은 다음 저장 때 덮어씀)
    private IEnumerator C_LoadDoors()
    {
        List<string> brokenIds = Mgr_Save.Inst.LoadDoors(Map, out string error);
        if (brokenIds == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 문 불러오기 실패 — {error} (아무 키나 누르면 문은 처음 상태로 시작)");
            yield break;
        }

        foreach (BreakableDoor door in Doors)
            if (brokenIds.Contains(door.DoorId)) door.Break();
    }

    // 맵 데이터 불러오기 (필드) — 드랍 아이템 + 필드 상자, 결과를 onComplete로 전달
    protected override IEnumerator C_LoadMapData(System.Action<bool> onComplete)
    {
        // 1. 읽기 — 실패하면 알림 후 키 입력 시 이 맵 초기화 (처음 방문처럼)
        FFieldMapSave save = Mgr_Save.Inst.LoadMapData(this, out string error);
        if (save == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 맵 데이터 불러오기 실패 — {error} (아무 키나 누르면 처음 상태로 시작)");
            // 이 맵의 저장 파일 삭제 — 실패하면 이유를 알림 후 키 입력 시 게임 종료
            if (!Mgr_Save.Inst.DeleteMapData(Map, out string deleteError))
            {
                yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 맵 데이터 초기화 실패 — {deleteError} (아무 키나 눌러 종료)");
                Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
                yield break;
            }
            save = new FFieldMapSave { DropItems = new List<FDropItemSave>(), Boxes = new List<FBoxSave>(), Zombies = new List<FZombieSave>() };
        }


        // 2. 드랍 아이템 — 지난 일수만큼 사라짐 굴린 뒤 생성
        int removed = Mgr_Map.Inst.RollDropRemove(save.DropItems);
        if (removed > 0)
        {
            Debug.Log($"[MapController_Field] {Map} 버린 아이템 {removed}개 사라짐");
            if (Mgr_Test.IsAdminOn) Mgr_UI.Inst.ShowSystemMessage($"[어드민] 버린 아이템 {removed}개 사라짐");
        }
        FillDropItems(save.DropItems);


        // 3. 필드 상자 — 저장된 내용이 있으면 불러오고, 없으면 첫 스폰 (고정 목록이 없으면 파밍 목록에서 뽑음)
        List<Interactable_Box_Field> lootBoxes = new List<Interactable_Box_Field>(); // 이번에 파밍 목록으로 채울 상자
        foreach (Interactable_Box_Field box in Boxes)
        {
            FBoxSave boxSave = save.Boxes.Find(s => s.BoxId == box.BoxId);
            if (boxSave != null)        box.LoadBoxItems(boxSave);
            else if (box.HasSpawnItems) box.SpawnBoxItems();
            else                        lootBoxes.Add(box);
        }
        SpawnLootBoxes(lootBoxes);


        // 4. 죽은 좀비 — 사라진 시체 · 기간 지난 시체는 지우고, 나머지는 시체로 되돌림 (씬에 없는 ID는 스폰 시체로 새로 생성)
        RemovedZombies.Clear();
        AliveSaves.Clear();
        double keepMinutes = Mgr_Map.Inst.CorpseKeepHours * 60.0;
        int    expired     = 0; // 이번에 기간이 지나 사라진 시체 수
        foreach (FZombieSave zombieSave in save.Zombies)
        {
            Character_Zombie zombie = Zombies.Find(z => z.ZombieId == zombieSave.ZombieId);

            // 살아 있는 좀비 — 씬에 놓인 좀비는 아이템만, 구역 좀비는 구역 스폰 때 생성
            if (zombieSave.IsAlive)
            {
                if (zombie != null) zombie.InventoryComp.LoadCorpseItems(zombieSave.Equips);
                else                AliveSaves.Add(zombieSave);
                continue;
            }
            bool isExpired = !zombieSave.IsRemoved && zombieSave.DeathTime > 0.0 && Mgr_Time.Inst.TotalMinutes - zombieSave.DeathTime >= keepMinutes;

            // 씬에 없는 좀비 — 스폰 좀비의 시체, 사라졌으면 채울 때까지 기록만 남기고 아니면 새로 만들어 눕힘
            if (zombie == null)
            {
                if (zombieSave.IsRemoved) { AddRemovedRecord(zombieSave.ZombieId, zombieSave.DeathTime, zombieSave.ZoneId); continue; }
                if (isExpired) { expired++; AddRemovedRecord(zombieSave.ZombieId, zombieSave.DeathTime, zombieSave.ZoneId); continue; }

                zombie = Spawner.SpawnCorpse(zombieSave, gameObject.scene);
                if (zombie == null) continue;
                Zombies.Add(zombie);
            }
            else if (zombieSave.IsRemoved || isExpired)
            {
                if (isExpired) expired++;
                RemoveZombie(zombie);
                continue;
            }
            zombie.LoadCorpse(zombieSave);
        }
        NotifyCorpseRemoved(expired);

        onComplete?.Invoke(true);
    }

    // 파밍 상자 채우기 — 같은 방 · 같은 상자 종류끼리 묶어 목록을 나눈 뒤 뽑음 (방이 없는 상자는 공통 All)
    private void SpawnLootBoxes(List<Interactable_Box_Field> boxes)
    {
        Dictionary<(LootRoom, ELootContainer), List<Interactable_Box_Field>> groups = new Dictionary<(LootRoom, ELootContainer), List<Interactable_Box_Field>>();
        foreach (Interactable_Box_Field box in boxes)
        {
            (LootRoom, ELootContainer) key = (box.Room, box.LootContainer);
            if (!groups.TryGetValue(key, out List<Interactable_Box_Field> group)) groups[key] = group = new List<Interactable_Box_Field>();
            group.Add(box);
        }

        foreach (KeyValuePair<(LootRoom, ELootContainer), List<Interactable_Box_Field>> pair in groups)
        {
            LootRoom     room     = pair.Key.Item1;
            ELootRoom    roomType = room != null ? room.RoomType : ELootRoom.All;
            List<string> lists    = Mgr_Item.Inst.PickLootLists(roomType, pair.Key.Item2, pair.Value.Count);
            for (int i = 0; i < pair.Value.Count; i++)
                pair.Value[i].SpawnBoxItems(Mgr_Item.Inst.RollLootList(lists[i]));
        }
    }

    #endregion



    #region 맵 나감

    // 필드 나감
    public override IEnumerator C_MapExit(System.Action<bool> onComplete)
    {
        //Debug.Log("[MapController_Field] 필드 나감");
        bool success = true;
        yield return C_SaveMapData(result => success = result); // 맵 데이터 저장

        onComplete?.Invoke(success);
    }

    // 맵 데이터 저장 (필드) — 드랍 아이템 + 필드 상자, 결과를 onComplete로 전달
    protected override IEnumerator C_SaveMapData(System.Action<bool> onComplete)
    {
        // 드랍 아이템 + 필드 상자 저장 — 실패하면 이유를 알림 후 키 입력 시 게임 종료
        if (!Mgr_Save.Inst.SaveMapData(this, out string error))
        {
            Mgr_Save.Inst.CancelSaveSet(); // 인벤토리까지 묶음 저장 취소
            yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 맵 저장 실패 — {error} (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        onComplete?.Invoke(true);
    }

    #endregion



    #region 해제

    // 해제 (필드)
    protected override void UnregisterFromMgr()
    {
        NavBaker.Clear();         // 구운 NavMesh 삭제
        base.UnregisterFromMgr(); // 부모 해제
    }

    #endregion
}
