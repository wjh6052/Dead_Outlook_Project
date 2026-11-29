using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 필드 맵 컨트롤러
public class MapController_Field : MapController
{
    [field: Header("상자")]
    [field: Tooltip("이 맵의 필드 상자 (확인용)")]
    [field: SerializeField] public List<Interactable_Box_Field> Boxes { get; private set; } = new List<Interactable_Box_Field>();

    [field: Header("좀비")]
    [field: Tooltip("이 맵의 시체 저장 대상 좀비 (확인용, 부활하는 시험 좀비 제외)")]
    [field: SerializeField] public List<Character_Zombie> Zombies { get; private set; } = new List<Character_Zombie>();
    public List<string> RemovedZombieIds { get; private set; } = new List<string>(); // 시체가 사라진 좀비 ID — 저장해서 다음 방문에도 지움

    [field: Tooltip("이 맵의 좀비 구역 (+ 버튼으로 추가)")]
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
        FindZombies();                                          // 좀비 찾기

        yield return NavBaker.C_Bake(gameObject.scene, result => success = result); // NavMesh 굽기 — 드랍 아이템 생성 전
        if (!success) { onComplete?.Invoke(false); yield break; }

        yield return C_LoadMapData(result => success = result); // 맵 데이터 불러오기
        if (success) SpawnZoneZombies();                        // 구역 좀비 생성 — 시체 복원 뒤 (시체 자리 피함)

        onComplete?.Invoke(success);
    }

    // 구역마다 정해진 마리 수만큼 좀비 생성 — 살아 있는 좀비는 저장하지 않고 들어올 때마다 새로 (죽으면 시체로 저장)
    private void SpawnZoneZombies()
    {
        int total = 0;
        foreach (ZombieZone zone in ZombieZones)
        {
            if (zone == null) continue;
            List<Character_Zombie> spawned = Spawner.SpawnZone(zone, zone.ZombieCount, SpawnPosition, MinSpawnDistance, gameObject.scene);
            Zombies.AddRange(spawned);
            total += spawned.Count;
        }
        Debug.Log($"[MapController_Field] {Map} 구역 좀비 {total}마리 생성");
    }

    // 이 씬의 좀비 찾기 — ZombieId가 비었거나 겹치면 제외, 부활하는 시험 좀비 제외
    private void FindZombies()
    {
        Zombies.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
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

    // 시체가 사라진 좀비 지우기 — 사라진 ID로 기록 후 삭제 (안의 아이템도 같이, 맵에 들어올 때 · Character_Zombie가 기간이 지났을 때)
    public void RemoveZombie(Character_Zombie zombie)
    {
        Zombies.Remove(zombie);
        if (!RemovedZombieIds.Contains(zombie.ZombieId)) RemovedZombieIds.Add(zombie.ZombieId);
        Destroy(zombie.gameObject);
    }

    // 사라진 시체 수 알림 — 로그, 어드민이면 시스템 메시지
    public void NotifyCorpseRemoved(int count)
    {
        if (count <= 0) return;
        Debug.Log($"[MapController_Field] {Map} 시체 {count}구 사라짐");
        if (Mgr_Game.Inst.IsAdmin) Mgr_UI.Inst.ShowSystemMessage($"[어드민] 시체 {count}구 사라짐");
    }

    // 이 씬의 필드 상자 찾기 — BoxId가 비었거나 겹치면 제외
    private void FindBoxes()
    {
        Boxes.Clear();
        HashSet<string> ids = new HashSet<string>(); // 중복 검사용

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (Interactable_Box_Field box in root.GetComponentsInChildren<Interactable_Box_Field>(true))
            {
                if (string.IsNullOrEmpty(box.BoxId)) { Debug.LogError($"[MapController_Field] 상자 BoxId 비어 있음 — 씬 저장 확인: {box.name}"); continue; }
                if (!ids.Add(box.BoxId))             { Debug.LogError($"[MapController_Field] 상자 BoxId 중복: {box.BoxId} ({box.name})"); continue; }

                Boxes.Add(box);
            }
        }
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
            if (Mgr_Game.Inst.IsAdmin) Mgr_UI.Inst.ShowSystemMessage($"[어드민] 버린 아이템 {removed}개 사라짐");
        }
        FillDropItems(save.DropItems);


        // 3. 필드 상자 — 저장된 내용이 있으면 불러오고, 없으면 첫 스폰
        foreach (Interactable_Box_Field box in Boxes)
        {
            FBoxSave boxSave = save.Boxes.Find(s => s.BoxId == box.BoxId);
            if (boxSave != null) box.LoadBoxItems(boxSave);
            else                 box.SpawnBoxItems();
        }


        // 4. 죽은 좀비 — 사라진 시체 · 기간 지난 시체는 지우고, 나머지는 시체로 되돌림 (씬에 없는 ID는 스폰 시체로 새로 생성)
        RemovedZombieIds.Clear();
        double keepMinutes = Mgr_Map.Inst.CorpseKeepHours * 60.0;
        int    expired     = 0; // 이번에 기간이 지나 사라진 시체 수
        foreach (FZombieSave zombieSave in save.Zombies)
        {
            Character_Zombie zombie = Zombies.Find(z => z.ZombieId == zombieSave.ZombieId);
            bool isExpired = !zombieSave.IsRemoved && zombieSave.DeathTime > 0.0 && Mgr_Time.Inst.TotalMinutes - zombieSave.DeathTime >= keepMinutes;

            // 씬에 없는 좀비 — 스폰 좀비의 시체, 사라졌으면 기록도 안 남기고 아니면 새로 만들어 눕힘
            if (zombie == null)
            {
                if (zombieSave.IsRemoved) continue;
                if (isExpired) { expired++; continue; }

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
