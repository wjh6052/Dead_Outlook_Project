using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

#region 저장용 구조 — 드랍 아이템

// 드랍 아이템 하나 — 저장용
[System.Serializable]
public struct FDropItemSave
{
    public string  ID;       // 아이템 ID
    public int     Amount;   // 수량
    public List<float> Freshness; // 개당 신선도 (음식이 아니면 비어 있음)
    public List<float> Durability; // 개당 내구도 (나눠 먹는 음식이 아니면 비어 있음)
    public Vector3 Position; // 위치
    public List<FBoxItemSave> Contents; // 가방이면 안의 아이템 (일반 아이템은 비어 있음)
    public double  DropTime; // 마지막으로 사라짐 확률을 굴린 게임 시각 (분, 처음은 버린 시각 · 0 = 예전 세이브)
}

// 맵 하나의 드랍 아이템 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[System.Serializable]
public class DropItemSaveList
{
    public List<FDropItemSave> Items = new List<FDropItemSave>();
}

#endregion


#region 저장용 구조 — 상자

// 상자 안 아이템 하나 — 저장용
[System.Serializable]
public struct FBoxItemSave
{
    public string ID;        // 아이템 ID
    public int    Amount;    // 수량
    public List<float> Freshness; // 개당 신선도 (음식이 아니면 비어 있음)
    public List<float> Durability; // 개당 내구도 (나눠 먹는 음식이 아니면 비어 있음)
    public int    SlotX;     // 칸 위치 X
    public int    SlotY;     // 칸 위치 Y
    public bool   IsRotated; // 회전 여부
    public int    Parent;    // 담긴 가방 번호 — 0 = 상자에 바로, n = 같은 목록 n번째 아이템 안 (1부터)
    public bool   IsHidden;  // 탐색 전 (빗금)
}

// 상자 하나 — 저장용
[System.Serializable]
public class FBoxSave
{
    public string             BoxId;      // 상자 ID
    public int                GridWidth;  // 칸 가로
    public int                GridHeight; // 칸 세로
    public List<FBoxItemSave> Items = new List<FBoxItemSave>(); // 상자 안 아이템
}

// 맵 하나의 상자 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[System.Serializable]
public class BoxSaveList
{
    public List<FBoxSave> Boxes = new List<FBoxSave>();
}


// 은신처 상자 하나 — 저장용 (상자 정보 + 종류 · 칸 · 회전)
[System.Serializable]
public class FHideoutBoxSave : FBoxSave
{
    public EHideoutBoxType BoxType;      // 상자 종류
    public Vector2Int      GridCell;     // 설치 그리드 영역 시작 칸
    public int             GridRotation; // 회전 단계 (0~3, 1단계 = 90도)
}

// 맵 하나의 은신처 상자 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[System.Serializable]
public class HideoutBoxSaveList
{
    public List<FHideoutBoxSave> Boxes = new List<FHideoutBoxSave>();
}

#endregion


#region 저장용 구조 — 플레이어

// 장착 칸 하나 — 저장용
[System.Serializable]
public struct FEquipSave
{
    public EEquipSlotType     Slot;     // 장착 칸 종류
    public string             ID;       // 아이템 ID
    public List<FBoxItemSave> Contents; // 조끼 · 가방이면 안의 아이템 (무기는 비어 있음)
    public List<float>        Durability; // 옷 내구도 (닳는 옷만 한 칸, 아니면 비어 있음)
    public bool               IsHidden;   // 탐색 전 (빗금)
}

// 플레이어 인벤토리 — 저장용 (주머니 + 장착)
[System.Serializable]
public class FPlayerInventorySave
{
    public List<FEquipSave>   Equips = new List<FEquipSave>();   // 장착 칸 (빈 칸은 저장 안 함)
    public bool IsFieldQuit; // 필드에서 강제 종료됨 (다음 접속 때 메시지)
}

// 플레이어 스탯 — 저장용
[System.Serializable]
public class FPlayerStatSave
{
    public bool  IsFull; // 전부 최대로 시작 (사망 · 필드 강제 종료 후)
    public float HP;     // 체력
    public float Hunger; // 배고픔
    public float Thirst; // 목마름
    public float HungerEmptyHours; // 배고픔이 0인 채로 지난 게임 시간 (굶주림 대기)
    public float ThirstEmptyHours; // 목마름이 0인 채로 지난 게임 시간 (탈수 대기)
    public ECharacterType Character; // 캐릭터 종류 (모델) — 저장된 적 없으면 마네킹
}

#endregion


#region 저장용 구조 — 좀비 시체

// 죽은 좀비 하나 — 저장용 (씬에 놓인 좀비를 ID로 찾아 시체로 되돌림)
[System.Serializable]
public struct FZombieSave
{
    public string     ZombieId;  // 좀비 ID (씬 안의 오브젝트 번호)
    public Vector3    Position;  // 위치
    public Quaternion Rotation;  // 방향
    public string     DeathPose; // 쓰러진 동작 상태 이름 (마지막 프레임으로 눕힘)
    public double     DeathTime; // 죽은 게임 시각 (분)
    public bool       IsRemoved; // 시체가 사라짐 — 다음 방문에도 씬의 좀비를 지움 (다시 채우기는 스폰 시스템)
    public bool       IsAlive;   // 살아 있음 — ID · 구역 · 아이템만 저장 (위치는 구역 안 무작위)
    public string     ZoneId;    // 소속 구역 ID — 구역 스폰 좀비만 (씬에 놓인 좀비는 비어 있음)
    public List<FEquipSave> Equips; // 장착 칸 (옷 · 가방, 주머니 · 가방 안 아이템 포함)
    public List<FBonePose>  RagdollPose; // 래그돌 뼈 자세 — 비어 있으면 DeathPose 동작으로 눕힘
}

// 래그돌 뼈 하나의 자세 — 좀비 루트 기준
[System.Serializable]
public struct FBonePose
{
    public Vector3    Position; // 위치
    public Quaternion Rotation; // 회전
}

// 맵 하나의 죽은 좀비 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[System.Serializable]
public class ZombieSaveList
{
    public List<FZombieSave> Zombies = new List<FZombieSave>();
}

#endregion


#region 저장용 구조 — 셔터

// 셔터 하나 — 저장용 (씬에 놓인 셔터를 ID로 찾아 닫힘 정도를 되돌림)
[System.Serializable]
public struct FShutterSave
{
    public string ShutterId;     // 셔터 ID (씬 안의 오브젝트 번호)
    public int    ClosedPercent; // 닫힘 정도 (0 = 열림, 100 = 바닥까지)
}

// 맵 하나의 셔터 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[System.Serializable]
public class ShutterSaveList
{
    public List<FShutterSave> Shutters = new List<FShutterSave>();
}

#endregion


#region 저장용 구조 — 문

// 맵 하나의 부서진 문 목록 — 씬에 놓인 문을 ID로 찾아 부서진 상태로 되돌림 (JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈)
[System.Serializable]
public class DoorSaveList
{
    public List<string> BrokenDoors = new List<string>(); // 부서진 문 ID (씬 안의 오브젝트 번호)
}

#endregion


#region 저장용 구조 — 시간

// 게임 시간 — 저장용
[System.Serializable]
public class FTimeSave
{
    public bool   IsNew;        // 저장된 적 없음 — 시작 시각부터 (파일 없을 때)
    public double TotalMinutes; // 흐른 게임 시간 (분)
}

#endregion


#region 저장용 구조 — 묶음 저장

// 확정된 묶음 저장 기록 — 교체할 파일 목록 (세이브 폴더 기준 경로)
[System.Serializable]
public class FSaveSetRecord
{
    public List<string> Files = new List<string>();
}

#endregion


#region 불러오기 결과 — 맵 단위

// 필드 맵 불러오기 결과 — 드랍 아이템 + 필드 상자 + 죽은 좀비
public class FFieldMapSave
{
    public List<FDropItemSave> DropItems; // 드랍 아이템
    public List<FBoxSave>      Boxes;     // 필드 상자
    public List<FZombieSave>   Zombies;   // 죽은 좀비 (시체)
}

// 은신처 맵 불러오기 결과 — 드랍 아이템 + 은신처 상자
public class FHideoutMapSave
{
    public List<FDropItemSave>   DropItems; // 드랍 아이템
    public List<FHideoutBoxSave> Boxes;     // 은신처 상자
}

#endregion



// 세이브 매니저 — 각 매니저의 데이터를 JSON으로 저장 · 불러와 나눠 줌
public class Mgr_Save : MonoBehaviour
{
    [Header("세이브")]
    [Tooltip("현재 세이브 이름 — SaveData/{이름}/ 폴더에 저장")]
    [SerializeField] private string SaveName = "Save_01";

    private List<string> SaveSetPaths; // 묶음 저장 중인 파일 (null = 바로 저장)

    public static Mgr_Save Inst { get; private set; }

    private void Awake()
    {
        Inst = this;
    }


    #region 매니저 셋팅

    // 준비 — SaveData 폴더 확인 (없으면 만듦), 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기)
    public IEnumerator C_SaveMgrSetUp(System.Action<bool> onComplete)
    {
        string saveRoot = GetSaveRoot(); // {게임 폴더}/SaveData

        // 세이브 폴더 확인 — 없으면 만들고, 만들지 못하면 알림 후 키 입력 시 게임 종료
        if (!Directory.Exists(saveRoot))
        {
            try   { Directory.CreateDirectory(saveRoot); }
            catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 세이브 폴더 만들기 실패: {saveRoot}\n{e.Message}"); }
        }
        if (!Directory.Exists(saveRoot))
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("세이브 준비 실패 — SaveData 폴더를 만들 수 없음 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // 지난번에 확정만 되고 교체가 끝나지 않은 묶음 저장 마무리 — 실패하면 알림 후 키 입력 시 게임 종료
        if (!RecoverSaveSet(out string recoverError))
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton($"세이브 복구 실패 — {recoverError} (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        onComplete?.Invoke(true);
    }

    #endregion


    #region 저장

    // 필드 맵 저장 — 드랍 아이템 + 필드 상자 + 죽은 좀비 + 셔터 + 부서진 문, 모두 성공하면 true (실패 이유는 error로, 첫 실패에서 멈춤)
    public bool SaveMapData(MapController_Field map, out string error)
    {
        if (!SaveDropItems(map.Map, map.DropItems, out error)) return false; // 드랍 아이템
        if (!SaveBoxes(map.Map, map.Boxes, out error))         return false; // 필드 상자
        if (!SaveZombies(map.Map, map.Zombies, map.RemovedZombies, out error)) return false; // 죽은 좀비 · 사라진 시체
        if (!SaveShutters(map.Map, map.Shutters, out error))   return false; // 셔터 닫힘 정도
        if (!SaveDoors(map.Map, map.Doors, out error))         return false; // 부서진 문
        return true;
    }

    // 은신처 맵 저장 — 드랍 아이템 + 은신처 상자, 모두 성공하면 true (실패 이유는 error로, 첫 실패에서 멈춤)
    public bool SaveMapData(MapController_Hideout map, out string error)
    {
        if (!SaveDropItems(map.Map, map.DropItems, out error))   return false; // 드랍 아이템
        if (!SaveHideoutBoxes(map.Map, map.Boxes, out error))    return false; // 은신처 상자
        return true;
    }


    // 드랍 아이템 저장 — 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveDropItems(EScene map, List<Interactable_Item> dropItems, out string error)
    {
        error = "";

        // 1. 오브젝트 → 저장용 데이터
        DropItemSaveList data = new DropItemSaveList();
        int skipped = 0; // 건너뛴 아이템 수
        foreach (Interactable_Item dropItem in dropItems)
        {
            if (dropItem == null || dropItem.ItemData == null) { skipped++; continue; } // 사라졌거나 데이터 없음

            List<FBoxItemSave> contents = new List<FBoxItemSave>(); // 가방이면 안의 아이템
            if (dropItem.ItemData.InnerInventory != null) AddItemSaves(contents, dropItem.ItemData.InnerInventory.Items, 0); // 주머니 있는 옷도

            data.Items.Add(new FDropItemSave
            {
                ID       = dropItem.ItemData.ID,
                Amount   = dropItem.ItemData.Amount,
                Freshness = dropItem.ItemData is Item_Food food ? new List<float>(food.Freshness) : new List<float>(),
                Durability = GetSaveDurability(dropItem.ItemData),
                Position = dropItem.transform.position,
                Contents = contents,
                DropTime = dropItem.DropTime,
            });
        }
        if (skipped > 0) Debug.LogWarning($"[Mgr_Save] {map} 버린 아이템 {skipped}개 건너뜀 (사라졌거나 데이터 없음)");


        // 2. 저장 경로
        string path = GetDropItemsPath(map);


        // 3. JSON으로 파일에 쓰기
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 4. 검증 — 다시 읽어서 개수 · 내용 비교
        DropItemSaveList check;
        try   { check = JsonUtility.FromJson<DropItemSaveList>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.Items.Count != data.Items.Count)
        {
            Debug.LogError($"[Mgr_Save] 저장 검증 실패 — 개수 다름 ({data.Items.Count} → {check?.Items.Count}): {path}");
            error = $"저장 확인 실패 (개수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        for (int i = 0; i < data.Items.Count; i++)
        {
            if (check.Items[i].ID != data.Items[i].ID || check.Items[i].Amount != data.Items[i].Amount
                || (check.Items[i].Contents?.Count ?? 0) != data.Items[i].Contents.Count) // 가방 안 아이템 수
            {
                Debug.LogError($"[Mgr_Save] 저장 검증 실패 — {i}번째 아이템 다름 ({data.Items[i].ID}): {path}");
                error = $"저장 확인 실패 (내용 다름) — {Path.GetFileName(path)}";
                return false;
            }
        }
        return true;
    }



    // 상자 저장 — 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveBoxes(EScene map, IEnumerable<Interactable_Box> boxes, out string error)
    {
        error = "";

        // 1. 상자 → 저장용 데이터
        BoxSaveList data = new BoxSaveList();
        foreach (Interactable_Box box in boxes)
        {
            if (box == null || box.BoxInventory == null) continue; // 사라졌거나 데이터 없음

            FBoxSave boxSave = new FBoxSave
            {
                BoxId      = box.BoxId,
                GridWidth  = box.BoxInventory.GridWidth,
                GridHeight = box.BoxInventory.GridHeight,
            };
            AddItemSaves(boxSave.Items, box.BoxInventory.Items, 0); // 가방 안 아이템까지
            data.Boxes.Add(boxSave); // 빈 상자도 저장 (다 꺼낸 상태 기록)
        }


        // 2. 저장 경로
        string path = GetBoxesPath(map);


        // 3. JSON으로 파일에 쓰기
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 상자 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 4. 검증 — 다시 읽어서 상자 · 아이템 비교
        BoxSaveList check;
        try   { check = JsonUtility.FromJson<BoxSaveList>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 상자 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.Boxes.Count != data.Boxes.Count)
        {
            Debug.LogError($"[Mgr_Save] 상자 저장 검증 실패 — 상자 수 다름 ({data.Boxes.Count} → {check?.Boxes.Count}): {path}");
            error = $"저장 확인 실패 (상자 수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        for (int i = 0; i < data.Boxes.Count; i++)
        {
            FBoxSave saved = data.Boxes[i];
            FBoxSave read  = check.Boxes[i];

            // 상자 정보
            if (read.BoxId != saved.BoxId || read.GridWidth != saved.GridWidth || read.GridHeight != saved.GridHeight || read.Items.Count != saved.Items.Count)
            {
                Debug.LogError($"[Mgr_Save] 상자 저장 검증 실패 — 상자 정보 다름 ({saved.BoxId}): {path}");
                error = $"저장 확인 실패 (상자 정보 다름) — {Path.GetFileName(path)}";
                return false;
            }

            // 상자 안 아이템
            for (int j = 0; j < saved.Items.Count; j++)
            {
                FBoxItemSave a = saved.Items[j];
                FBoxItemSave b = read.Items[j];
                if (a.ID != b.ID || a.Amount != b.Amount || a.SlotX != b.SlotX || a.SlotY != b.SlotY || a.IsRotated != b.IsRotated || a.Parent != b.Parent)
                {
                    Debug.LogError($"[Mgr_Save] 상자 저장 검증 실패 — {saved.BoxId}의 {j}번째 아이템 다름 ({a.ID}): {path}");
                    error = $"저장 확인 실패 (아이템 다름) — {Path.GetFileName(path)}";
                    return false;
                }
            }
        }
        return true;
    }



    // 은신처 상자 저장 — 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveHideoutBoxes(EScene map, IEnumerable<Interactable_Hideout> boxes, out string error)
    {
        error = "";

        // 1. 상자 → 저장용 데이터
        HideoutBoxSaveList data = new HideoutBoxSaveList();
        foreach (Interactable_Hideout box in boxes)
        {
            if (box == null) continue; // 사라짐
            InventoryData storage = box is IBoxStorage boxStorage ? boxStorage.BoxInventory : null; // 보관 칸 — 없는 가구는 칸 0 · 아이템 없음

            FHideoutBoxSave boxSave = new FHideoutBoxSave
            {
                BoxId        = box.BoxId,
                GridWidth    = storage != null ? storage.GridWidth : 0,
                GridHeight   = storage != null ? storage.GridHeight : 0,
                BoxType      = box.BoxType,
                GridCell     = box.GridCell,
                GridRotation = box.GridRotation,
            };
            if (storage != null) AddItemSaves(boxSave.Items, storage.Items, 0); // 가방 안 아이템까지
            data.Boxes.Add(boxSave); // 빈 상자도 저장 (설치 기록)
        }


        // 2. 저장 경로
        string path = GetHideoutBoxesPath(map);


        // 3. JSON으로 파일에 쓰기
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 은신처 상자 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 4. 검증 — 다시 읽어서 상자 · 아이템 비교
        HideoutBoxSaveList check;
        try   { check = JsonUtility.FromJson<HideoutBoxSaveList>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 은신처 상자 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.Boxes.Count != data.Boxes.Count)
        {
            Debug.LogError($"[Mgr_Save] 은신처 상자 저장 검증 실패 — 상자 수 다름 ({data.Boxes.Count} → {check?.Boxes.Count}): {path}");
            error = $"저장 확인 실패 (상자 수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        for (int i = 0; i < data.Boxes.Count; i++)
        {
            FHideoutBoxSave saved = data.Boxes[i];
            FHideoutBoxSave read  = check.Boxes[i];

            // 상자 정보 (칸 · 회전)
            if (read.BoxId != saved.BoxId || read.BoxType != saved.BoxType || read.GridCell != saved.GridCell || read.GridRotation != saved.GridRotation
                || read.GridWidth != saved.GridWidth || read.GridHeight != saved.GridHeight || read.Items.Count != saved.Items.Count)
            {
                Debug.LogError($"[Mgr_Save] 은신처 상자 저장 검증 실패 — 상자 정보 다름 ({saved.BoxId}): {path}");
                error = $"저장 확인 실패 (상자 정보 다름) — {Path.GetFileName(path)}";
                return false;
            }

            // 상자 안 아이템
            for (int j = 0; j < saved.Items.Count; j++)
            {
                FBoxItemSave a = saved.Items[j];
                FBoxItemSave b = read.Items[j];
                if (a.ID != b.ID || a.Amount != b.Amount || a.SlotX != b.SlotX || a.SlotY != b.SlotY || a.IsRotated != b.IsRotated || a.Parent != b.Parent)
                {
                    Debug.LogError($"[Mgr_Save] 은신처 상자 저장 검증 실패 — {saved.BoxId}의 {j}번째 아이템 다름 ({a.ID}): {path}");
                    error = $"저장 확인 실패 (아이템 다름) — {Path.GetFileName(path)}";
                    return false;
                }
            }
        }
        return true;
    }

    // 플레이어 인벤토리 저장 — 장착 (옷 주머니 · 조끼 · 가방 안 아이템까지), 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SavePlayerInventory(InventoryComponent_Player inventory, out string error)
    {
        error = "";

        // 1. 인벤토리 → 저장용 데이터
        FPlayerInventorySave data = new FPlayerInventorySave { Equips = GetEquipSaves(inventory) };

        return SavePlayerInventory(data, out error);
    }

    // 장착 칸 → 저장 목록 — 빈 칸은 빼고, 조끼 · 가방 · 주머니 있는 옷이면 안의 아이템까지 (플레이어 · 좀비 시체)
    private List<FEquipSave> GetEquipSaves(InventoryComponent inventory)
    {
        List<FEquipSave> equips = new List<FEquipSave>();
        foreach (EEquipSlotType slot in System.Enum.GetValues(typeof(EEquipSlotType)))
        {
            Item item = inventory.GetEquip(slot);
            if (item == null) continue; // 빈 칸

            List<FBoxItemSave> contents = new List<FBoxItemSave>(); // 조끼 · 가방이면 안의 아이템
            if (item.InnerInventory != null) AddItemSaves(contents, item.InnerInventory.Items, 0); // 주머니 있는 옷도

            equips.Add(new FEquipSave { Slot = slot, ID = item.ID, Contents = contents, Durability = GetSaveDurability(item), IsHidden = item.IsHidden });
        }
        return equips;
    }

    // 저장할 내구도 — 나눠 먹는 음식 · 닳는 옷만 (아니면 비어 있음)
    private static List<float> GetSaveDurability(Item item)
    {
        if (item is Item_Food food)   return food.GetSaveDurability();
        if (item is Item_Armor armor) return armor.GetSaveDurability();
        if (item is Item_Weapon weapon) return weapon.GetSaveDurability();
        if (item is Item_Throwable throwable) return throwable.GetSaveThrowCounts(); // 던진 횟수 (여러 번 던지는 것만)
        return new List<float>();
    }

    // 죽은 좀비 저장 — 죽은 좀비 + 사라진 시체 ID + 살아 있는 좀비(ID · 구역 · 아이템), 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveZombies(EScene map, List<Character_Zombie> zombies, List<FZombieSave> removed, out string error)
    {
        error = "";

        // 1. 오브젝트 → 저장용 데이터
        ZombieSaveList data = new ZombieSaveList();
        foreach (Character_Zombie zombie in zombies)
        {
            if (zombie == null) continue; // 사라짐

            // 살아 있음 — 위치 없이 ID · 구역 · 아이템만
            if (!zombie.HP.IsEmpty)
            {
                data.Zombies.Add(new FZombieSave
                {
                    ZombieId = zombie.ZombieId,
                    IsAlive  = true,
                    ZoneId   = zombie.ZoneId,
                    Equips   = GetEquipSaves(zombie.InventoryComp),
                });
                continue;
            }

            data.Zombies.Add(new FZombieSave
            {
                ZombieId  = zombie.ZombieId,
                Position  = zombie.transform.position,
                Rotation  = zombie.transform.rotation,
                DeathPose = zombie.DeathPose,
                RagdollPose = zombie.Ragdoll != null ? zombie.Ragdoll.GetPose() : null,
                DeathTime = zombie.DeathTime,
                ZoneId    = zombie.ZoneId,
                Equips    = GetEquipSaves(zombie.InventoryComp),
            });
        }
        data.Zombies.AddRange(removed); // 사라진 시체 — ID · 죽은 시각 · 구역


        // 2. JSON으로 파일에 쓰기
        string path = GetZombiesPath(map);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 좀비 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 3. 검증 — 다시 읽어서 개수 · ID 비교
        ZombieSaveList check;
        try   { check = JsonUtility.FromJson<ZombieSaveList>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 좀비 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.Zombies.Count != data.Zombies.Count)
        {
            Debug.LogError($"[Mgr_Save] 좀비 저장 검증 실패 — 개수 다름 ({data.Zombies.Count} → {check?.Zombies.Count}): {path}");
            error = $"저장 확인 실패 (개수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        for (int i = 0; i < data.Zombies.Count; i++)
        {
            if (check.Zombies[i].ZombieId != data.Zombies[i].ZombieId || (check.Zombies[i].Equips?.Count ?? 0) != data.Zombies[i].Equips.Count)
            {
                Debug.LogError($"[Mgr_Save] 좀비 저장 검증 실패 — {i}번째 다름 ({data.Zombies[i].ZombieId}): {path}");
                error = $"저장 확인 실패 (내용 다름) — {Path.GetFileName(path)}";
                return false;
            }
        }
        return true;
    }

    // 셔터 저장 — ID · 닫힘 정도, 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveShutters(EScene map, List<RollingShutter> shutters, out string error)
    {
        error = "";

        // 1. 오브젝트 → 저장용 데이터
        ShutterSaveList data = new ShutterSaveList();
        foreach (RollingShutter shutter in shutters)
        {
            if (shutter == null) continue; // 사라짐
            data.Shutters.Add(new FShutterSave { ShutterId = shutter.ShutterId, ClosedPercent = shutter.ClosedPercent });
        }


        // 2. JSON으로 파일에 쓰기
        string path = GetShuttersPath(map);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 셔터 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 3. 검증 — 다시 읽어서 개수 · ID · 닫힘 정도 비교
        ShutterSaveList check;
        try   { check = JsonUtility.FromJson<ShutterSaveList>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 셔터 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.Shutters.Count != data.Shutters.Count)
        {
            Debug.LogError($"[Mgr_Save] 셔터 저장 검증 실패 — 개수 다름 ({data.Shutters.Count} → {check?.Shutters.Count}): {path}");
            error = $"저장 확인 실패 (개수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        for (int i = 0; i < data.Shutters.Count; i++)
        {
            if (check.Shutters[i].ShutterId != data.Shutters[i].ShutterId || check.Shutters[i].ClosedPercent != data.Shutters[i].ClosedPercent)
            {
                Debug.LogError($"[Mgr_Save] 셔터 저장 검증 실패 — {i}번째 다름 ({data.Shutters[i].ShutterId}): {path}");
                error = $"저장 확인 실패 (내용 다름) — {Path.GetFileName(path)}";
                return false;
            }
        }
        return true;
    }

    // 문 저장 — 부서진 문 ID, 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveDoors(EScene map, List<BreakableDoor> doors, out string error)
    {
        error = "";

        // 1. 오브젝트 → 저장용 데이터 (부서진 문만)
        DoorSaveList data = new DoorSaveList();
        foreach (BreakableDoor door in doors)
        {
            if (door == null || !door.IsBroken) continue; // 사라짐 · 멀쩡한 문
            data.BrokenDoors.Add(door.DoorId);
        }


        // 2. JSON으로 파일에 쓰기
        string path = GetDoorsPath(map);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 문 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 3. 검증 — 다시 읽어서 개수 · ID 비교
        DoorSaveList check;
        try   { check = JsonUtility.FromJson<DoorSaveList>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 문 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.BrokenDoors.Count != data.BrokenDoors.Count)
        {
            Debug.LogError($"[Mgr_Save] 문 저장 검증 실패 — 개수 다름 ({data.BrokenDoors.Count} → {check?.BrokenDoors.Count}): {path}");
            error = $"저장 확인 실패 (개수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        for (int i = 0; i < data.BrokenDoors.Count; i++)
        {
            if (check.BrokenDoors[i] != data.BrokenDoors[i])
            {
                Debug.LogError($"[Mgr_Save] 문 저장 검증 실패 — {i}번째 다름 ({data.BrokenDoors[i]}): {path}");
                error = $"저장 확인 실패 (내용 다름) — {Path.GetFileName(path)}";
                return false;
            }
        }
        return true;
    }

    // 플레이어 인벤토리 데이터를 파일에 저장 — 성공 여부 반환, 실패 이유는 error로
    public bool SavePlayerInventory(FPlayerInventorySave data, out string error)
    {
        error = "";

        // 2. 저장 경로
        string path = GetPlayerInventoryPath();


        // 3. JSON으로 파일에 쓰기
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 플레이어 인벤토리 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }


        // 4. 검증 — 다시 읽어서 개수 비교
        FPlayerInventorySave check;
        try   { check = JsonUtility.FromJson<FPlayerInventorySave>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 플레이어 인벤토리 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.Equips.Count != data.Equips.Count)
        {
            Debug.LogError($"[Mgr_Save] 플레이어 인벤토리 저장 검증 실패 — 개수 다름: {path}");
            error = $"저장 확인 실패 (개수 다름) — {Path.GetFileName(path)}";
            return false;
        }
        return true;
    }

    // 플레이어 스탯 저장 — 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SavePlayerStats(FPlayerStatSave data, out string error)
    {
        error = "";
        string path = GetPlayerStatsPath();

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 플레이어 스탯 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }

        FPlayerStatSave check;
        try   { check = JsonUtility.FromJson<FPlayerStatSave>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 플레이어 스탯 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || check.IsFull != data.IsFull || !Mathf.Approximately(check.HP, data.HP)
            || !Mathf.Approximately(check.Hunger, data.Hunger) || !Mathf.Approximately(check.Thirst, data.Thirst) || check.Character != data.Character
            || !Mathf.Approximately(check.HungerEmptyHours, data.HungerEmptyHours) || !Mathf.Approximately(check.ThirstEmptyHours, data.ThirstEmptyHours))
        {
            Debug.LogError($"[Mgr_Save] 플레이어 스탯 저장 검증 실패 — 내용 다름: {path}");
            error = $"저장 확인 실패 (내용 다름) — {Path.GetFileName(path)}";
            return false;
        }
        return true;
    }

    // 게임 시간 저장 — 성공 여부 반환, 실패 이유는 error로 (파일을 다시 읽어 검증)
    public bool SaveTime(FTimeSave data, out string error)
    {
        error = "";
        string path = GetTimePath();

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));  // 폴더 없으면 만듦
            WriteFileSafe(path, JsonUtility.ToJson(data, true));     // 보기 좋게 줄바꿈
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 시간 저장 실패: {path}\n{e.Message}"); error = $"파일 쓰기 실패 — {Path.GetFileName(path)}"; return false; }

        FTimeSave check;
        try   { check = JsonUtility.FromJson<FTimeSave>(ReadWrittenFile(path)); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 시간 저장 검증 실패 — 읽기 오류: {path}\n{e.Message}"); error = $"저장 확인 실패 (읽기) — {Path.GetFileName(path)}"; return false; }

        if (check == null || System.Math.Abs(check.TotalMinutes - data.TotalMinutes) > 0.001)
        {
            Debug.LogError($"[Mgr_Save] 시간 저장 검증 실패 — 내용 다름: {path}");
            error = $"저장 확인 실패 (내용 다름) — {Path.GetFileName(path)}";
            return false;
        }
        return true;
    }

    // 아이템 목록 → 평평한 저장 목록 — 가방이면 안의 아이템을 바로 뒤에 이어서 (parent = 담긴 가방 번호, 0 = 맨 위)
    private void AddItemSaves(List<FBoxItemSave> list, List<Item> items, int parent)
    {
        foreach (Item item in items)
        {
            list.Add(new FBoxItemSave
            {
                ID        = item.ID,
                Amount    = item.Amount,
                Freshness = item is Item_Food food ? new List<float>(food.Freshness) : new List<float>(),
                Durability = GetSaveDurability(item),
                SlotX     = item.SlotX,
                SlotY     = item.SlotY,
                IsRotated = item.IsRotated,
                Parent    = parent,
                IsHidden  = item.IsHidden,
            });

            int number = list.Count; // 이 아이템 번호 (1부터)
            if (item.InnerInventory != null) AddItemSaves(list, item.InnerInventory.Items, number); // 가방 · 주머니 있는 옷
        }
    }

    // 안전 저장 — 임시 파일을 쓴 뒤 원본과 교체 (묶음 저장 중이면 교체는 확정 때)
    private void WriteFileSafe(string path, string text)
    {
        WriteTempFile(path, text);

        if (SaveSetPaths == null) { ApplyTempFile(path); return; }
        if (!SaveSetPaths.Contains(path)) SaveSetPaths.Add(path);
    }

    // 임시 파일 쓰기 — 디스크까지 기록
    private static void WriteTempFile(string path, string text)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);

        using (FileStream stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true); // 디스크까지 기록
        }
    }

    // 임시 파일을 원본으로 교체
    private static void ApplyTempFile(string path)
    {
        string tempPath = path + ".tmp";
        if (File.Exists(path)) File.Replace(tempPath, path, null);
        else                   File.Move(tempPath, path);
    }

    // 방금 쓴 내용 읽기 — 묶음 저장 중이면 임시 파일 (저장 검증용)
    private string ReadWrittenFile(string path) => File.ReadAllText(SaveSetPaths != null ? path + ".tmp" : path);

    #endregion


    #region 묶음 저장

    // 묶음 저장 시작 — 이후 저장은 확정 전까지 원본을 바꾸지 않음
    public void BeginSaveSet() { SaveSetPaths = new List<string>(); }

    // 묶음 저장 취소 — 원본은 그대로
    public void CancelSaveSet() { SaveSetPaths = null; }

    // 묶음 저장 확정 — 기록을 남긴 뒤 파일 교체 (도중에 꺼지면 다음 시작 때 이어서 교체)
    public bool CommitSaveSet(out string error)
    {
        error = "";
        if (SaveSetPaths == null || SaveSetPaths.Count == 0) { SaveSetPaths = null; return true; } // 확정할 파일 없음

        FSaveSetRecord record = new FSaveSetRecord();
        foreach (string path in SaveSetPaths) record.Files.Add(path.Substring(GetSaveDir().Length + 1));
        SaveSetPaths = null;

        string recordPath = GetSaveSetPath();
        try
        {
            WriteTempFile(recordPath, JsonUtility.ToJson(record, true));
            ApplyTempFile(recordPath); // 이 시점부터 묶음 확정
            ApplySaveSet(record);
            File.Delete(recordPath);
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 묶음 저장 확정 실패: {recordPath}\n{e.Message}"); error = "저장 확정 실패"; return false; }

        return true;
    }

    // 기록된 파일 교체 — 이미 교체된 파일은 건너뜀
    private void ApplySaveSet(FSaveSetRecord record)
    {
        foreach (string file in record.Files)
        {
            string path = Path.Combine(GetSaveDir(), file);
            if (File.Exists(path + ".tmp")) ApplyTempFile(path);
        }
    }

    // 끝나지 않은 묶음 저장 마무리 — 기록이 없으면 할 일 없음 (C_SaveMgrSetUp)
    private bool RecoverSaveSet(out string error)
    {
        error = "";
        string recordPath = GetSaveSetPath();
        if (!File.Exists(recordPath)) return true;

        try
        {
            ApplySaveSet(JsonUtility.FromJson<FSaveSetRecord>(File.ReadAllText(recordPath)));
            File.Delete(recordPath);
        }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 묶음 저장 복구 실패: {recordPath}\n{e.Message}"); error = $"파일 교체 실패 — {Path.GetFileName(recordPath)}"; return false; }

        Debug.LogWarning("[Mgr_Save] 끝나지 않은 저장을 마무리함");
        return true;
    }

    #endregion


    #region 불러오기

    // 필드 맵 불러오기 — 드랍 아이템 + 필드 상자 (파일 없으면 빈 목록, 하나라도 읽기 실패면 null)
    public FFieldMapSave LoadMapData(MapController_Field map, out string error)
    {
        List<FDropItemSave> dropItems = LoadDropItems(map.Map, out string dropError);   // 드랍 아이템
        List<FBoxSave>      boxes     = LoadBoxes(map.Map,     out string boxError);    // 필드 상자
        List<FZombieSave>   zombies   = LoadZombies(map.Map,   out string zombieError); // 죽은 좀비
        error = JoinError(JoinError(dropError, boxError), zombieError);                 // 실패 이유 합치기
        if (dropItems == null || boxes == null || zombies == null) return null; // 읽기 실패 (로그는 각 함수에서)

        return new FFieldMapSave { DropItems = dropItems, Boxes = boxes, Zombies = zombies };
    }

    // 은신처 맵 불러오기 — 드랍 아이템 + 은신처 상자 (파일 없으면 빈 목록, 하나라도 읽기 실패면 null)
    public FHideoutMapSave LoadMapData(MapController_Hideout map, out string error)
    {
        List<FDropItemSave>   dropItems = LoadDropItems(map.Map,    out string dropError); // 드랍 아이템
        List<FHideoutBoxSave> boxes     = LoadHideoutBoxes(map.Map, out string boxError);  // 은신처 상자
        error = JoinError(dropError, boxError);                                            // 실패 이유 합치기
        if (dropItems == null || boxes == null) return null;         // 읽기 실패 (로그는 각 함수에서)

        return new FHideoutMapSave { DropItems = dropItems, Boxes = boxes };
    }

    // 실패 이유 합치기 — 빈 것은 빼고 " · "로 연결
    private string JoinError(string a, string b)
    {
        if (string.IsNullOrEmpty(a)) return b;
        if (string.IsNullOrEmpty(b)) return a;
        return $"{a} · {b}";
    }


    // 드랍 아이템 불러오기 — DropItems_{맵}.json을 읽어 저장용 데이터 반환 (파일 없으면 빈 목록, 실패 null)
    public List<FDropItemSave> LoadDropItems(EScene map, out string error)
    {
        error = "";

        // 1. 파일 확인
        string path = GetDropItemsPath(map);
        if (!File.Exists(path)) return new List<FDropItemSave>(); // 저장된 적 없음 → 빈 목록 (에러 아님)


        // 2. JSON → 저장용 데이터
        DropItemSaveList data;
        try   { data = JsonUtility.FromJson<DropItemSaveList>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 불러오기 실패 — 빈 파일: {path}"); return null; } // 빈 파일 = 저장 중 끊김 (데이터 손실)

        return data.Items;
    }



    // 상자 불러오기 — Boxes_{맵}.json을 읽어 저장용 데이터 반환 (파일 없으면 빈 목록, 실패 null)
    public List<FBoxSave> LoadBoxes(EScene map, out string error)
    {
        error = "";

        // 1. 파일 확인
        string path = GetBoxesPath(map);
        if (!File.Exists(path)) return new List<FBoxSave>(); // 저장된 적 없음 (첫 방문) → 빈 목록 (에러 아님)


        // 2. JSON → 저장용 데이터
        BoxSaveList data;
        try   { data = JsonUtility.FromJson<BoxSaveList>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 상자 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 상자 불러오기 실패 — 빈 파일: {path}"); return null; } // 빈 파일 = 저장 중 끊김 (데이터 손실)

        return data.Boxes;
    }

    // 죽은 좀비 불러오기 — Zombies_{맵}.json을 읽어 저장용 데이터 반환 (파일 없으면 빈 목록, 실패 null)
    public List<FZombieSave> LoadZombies(EScene map, out string error)
    {
        error = "";

        string path = GetZombiesPath(map);
        if (!File.Exists(path)) return new List<FZombieSave>(); // 저장된 적 없음 → 빈 목록 (에러 아님)

        ZombieSaveList data;
        try   { data = JsonUtility.FromJson<ZombieSaveList>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 좀비 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 좀비 불러오기 실패 — 빈 파일: {path}"); return null; }

        return data.Zombies;
    }

    // 셔터 불러오기 — Shutters_{맵}.json을 읽어 저장용 데이터 반환 (파일 없으면 빈 목록, 실패 null)
    public List<FShutterSave> LoadShutters(EScene map, out string error)
    {
        error = "";

        string path = GetShuttersPath(map);
        if (!File.Exists(path)) return new List<FShutterSave>(); // 저장된 적 없음 → 빈 목록 (에러 아님)

        ShutterSaveList data;
        try   { data = JsonUtility.FromJson<ShutterSaveList>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 셔터 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 셔터 불러오기 실패 — 빈 파일: {path}"); return null; }

        return data.Shutters;
    }

    // 문 불러오기 — Doors_{맵}.json을 읽어 부서진 문 ID 목록 반환 (파일 없으면 빈 목록, 실패 null)
    public List<string> LoadDoors(EScene map, out string error)
    {
        error = "";

        string path = GetDoorsPath(map);
        if (!File.Exists(path)) return new List<string>(); // 저장된 적 없음 → 빈 목록 (에러 아님)

        DoorSaveList data;
        try   { data = JsonUtility.FromJson<DoorSaveList>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 문 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 문 불러오기 실패 — 빈 파일: {path}"); return null; }

        return data.BrokenDoors;
    }

    // 은신처 상자 불러오기 — HideoutBoxes_{맵}.json을 읽어 저장용 데이터 반환 (파일 없으면 빈 목록, 실패 null)
    public List<FHideoutBoxSave> LoadHideoutBoxes(EScene map, out string error)
    {
        error = "";

        // 1. 파일 확인
        string path = GetHideoutBoxesPath(map);
        if (!File.Exists(path)) return new List<FHideoutBoxSave>(); // 저장된 적 없음 (설치한 상자 없음) → 빈 목록 (에러 아님)


        // 2. JSON → 저장용 데이터
        HideoutBoxSaveList data;
        try   { data = JsonUtility.FromJson<HideoutBoxSaveList>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 은신처 상자 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 은신처 상자 불러오기 실패 — 빈 파일: {path}"); return null; } // 빈 파일 = 저장 중 끊김 (데이터 손실)

        return data.Boxes;
    }

    // 플레이어 인벤토리 불러오기 — Player/Inventory.json을 읽어 저장용 데이터 반환 (파일 없으면 빈 인벤토리, 실패 null)
    public FPlayerInventorySave LoadPlayerInventory(out string error)
    {
        error = "";

        // 1. 파일 확인
        string path = GetPlayerInventoryPath();
        if (!File.Exists(path)) return new FPlayerInventorySave(); // 저장된 적 없음 (첫 실행) → 빈 인벤토리 (에러 아님)


        // 2. JSON → 저장용 데이터
        FPlayerInventorySave data;
        try   { data = JsonUtility.FromJson<FPlayerInventorySave>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 플레이어 인벤토리 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 플레이어 인벤토리 불러오기 실패 — 빈 파일: {path}"); return null; } // 빈 파일 = 저장 중 끊김 (데이터 손실)

        return data;
    }

    // 플레이어 스탯 불러오기 — Player/Stats.json을 읽어 반환 (파일 없으면 전부 최대, 실패 null)
    public FPlayerStatSave LoadPlayerStats(out string error)
    {
        error = "";
        string path = GetPlayerStatsPath();
        if (!File.Exists(path)) return new FPlayerStatSave { IsFull = true }; // 저장된 적 없음 (에러 아님)

        FPlayerStatSave data;
        try   { data = JsonUtility.FromJson<FPlayerStatSave>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 플레이어 스탯 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 플레이어 스탯 불러오기 실패 — 빈 파일: {path}"); return null; }

        return data;
    }

    // 게임 시간 불러오기 — World/Time.json을 읽어 반환 (파일 없으면 IsNew, 실패 null)
    public FTimeSave LoadTime(out string error)
    {
        error = "";
        string path = GetTimePath();
        if (!File.Exists(path)) return new FTimeSave { IsNew = true }; // 저장된 적 없음 (에러 아님)

        FTimeSave data;
        try   { data = JsonUtility.FromJson<FTimeSave>(File.ReadAllText(path)); }
        catch (System.Exception e) { error = $"파일 읽기 실패 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 시간 불러오기 실패: {path}\n{e.Message}"); return null; }
        if (data == null) { error = $"빈 파일 — {Path.GetFileName(path)}"; Debug.LogError($"[Mgr_Save] 시간 불러오기 실패 — 빈 파일: {path}"); return null; }

        return data;
    }

    // 은신처 상자 저장 파일이 있는지 (첫 방문 확인용 — 기본 창고)
    public bool HasHideoutBoxes(EScene map) => File.Exists(GetHideoutBoxesPath(map));

    // 플레이어 인벤토리 저장 파일이 있는지 (첫 실행 확인용)
    public bool HasPlayerInventory() => File.Exists(GetPlayerInventoryPath());

    // 플레이어 스탯 저장 파일이 있는지 (처음 시작 확인용 — 캐릭터 고르기)
    public bool HasPlayerStats() => File.Exists(GetPlayerStatsPath());


    #endregion


    #region 삭제

    // 맵 저장 데이터 삭제 — MapData/{맵}/ 폴더 통째로, 성공 여부 반환
    public bool DeleteMapData(EScene map, out string error)
    {
        error = "";

        string dir = GetMapDataDir(map);
        if (!Directory.Exists(dir)) return true; // 지울 것 없음

        try   { Directory.Delete(dir, true); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 맵 데이터 삭제 실패: {dir}\n{e.Message}"); error = $"폴더 삭제 실패 — MapData/{map}"; return false; }

        Debug.LogWarning($"[Mgr_Save] {map} 맵 데이터 삭제: {dir}");
        return true;
    }

    // 세이브 전체 삭제 — {SaveName}/ 폴더 통째로 (초기화), 성공 여부 반환
    public bool DeleteAllSave(out string error)
    {
        error = "";

        string dir = GetSaveDir();
        if (!Directory.Exists(dir)) return true; // 지울 것 없음

        try   { Directory.Delete(dir, true); }
        catch (System.Exception e) { Debug.LogError($"[Mgr_Save] 세이브 삭제 실패: {dir}\n{e.Message}"); error = $"폴더 삭제 실패 — {SaveName}"; return false; }

        Debug.LogWarning($"[Mgr_Save] 세이브 전체 삭제: {dir}");
        return true;
    }

    #endregion


    #region 경로

    // 세이브 폴더 — {게임 폴더}/SaveData/{SaveName}
    private string GetSaveDir() => Path.Combine(GetSaveRoot(), SaveName);

    // 세이브 루트 — {게임 폴더}/SaveData
    private string GetSaveRoot()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        return Path.Combine(root, "SaveData");
    }

    // 맵 데이터 폴더 — {세이브 폴더}/MapData/{맵}
    private string GetMapDataDir(EScene map) => Path.Combine(GetSaveDir(), "MapData", map.ToString());

    // 드랍 아이템 파일 경로 — {맵 데이터 폴더}/DropItems_{맵}.json
    private string GetDropItemsPath(EScene map) => Path.Combine(GetMapDataDir(map), $"DropItems_{map}.json");

    // 상자 파일 경로 — {맵 데이터 폴더}/Boxes_{맵}.json
    private string GetBoxesPath(EScene map) => Path.Combine(GetMapDataDir(map), $"Boxes_{map}.json");

    // 죽은 좀비 파일 경로 — {맵 데이터 폴더}/Zombies_{맵}.json
    private string GetZombiesPath(EScene map) => Path.Combine(GetMapDataDir(map), $"Zombies_{map}.json");

    // 셔터 파일 경로 — {맵 데이터 폴더}/Shutters_{맵}.json
    private string GetShuttersPath(EScene map) => Path.Combine(GetMapDataDir(map), $"Shutters_{map}.json");

    // 문 파일 경로 — {맵 데이터 폴더}/Doors_{맵}.json
    private string GetDoorsPath(EScene map) => Path.Combine(GetMapDataDir(map), $"Doors_{map}.json");

    // 은신처 상자 파일 경로 — {맵 데이터 폴더}/HideoutBoxes_{맵}.json
    private string GetHideoutBoxesPath(EScene map) => Path.Combine(GetMapDataDir(map), $"HideoutBoxes_{map}.json");

    // 플레이어 인벤토리 파일 경로 — {세이브 폴더}/Player/Inventory.json
    private string GetPlayerInventoryPath() => Path.Combine(GetSaveDir(), "Player", "Inventory.json");

    // 플레이어 스탯 파일 경로 — {세이브 폴더}/Player/Stats.json
    private string GetPlayerStatsPath() => Path.Combine(GetSaveDir(), "Player", "Stats.json");

    // 게임 시간 파일 경로 — {세이브 폴더}/World/Time.json
    private string GetTimePath() => Path.Combine(GetSaveDir(), "World", "Time.json");

    // 묶음 저장 기록 파일 경로 — {세이브 폴더}/SaveSet.json
    private string GetSaveSetPath() => Path.Combine(GetSaveDir(), "SaveSet.json");

    #endregion
}
