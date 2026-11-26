using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 필드 맵 컨트롤러
public class MapController_Field : MapController
{
    [field: Header("상자")]
    [field: Tooltip("이 맵의 필드 상자 (확인용)")]
    [field: SerializeField] public List<Interactable_Box_Field> Boxes { get; private set; } = new List<Interactable_Box_Field>();

    [field: Tooltip("이 맵의 좀비 구역 (+ 버튼으로 추가)")]
    [field: SerializeField] public List<ZombieZone> ZombieZones { get; private set; } = new List<ZombieZone>();

    private readonly FieldNavMeshBaker NavBaker = new FieldNavMeshBaker(); // NavMesh 굽기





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

        yield return NavBaker.C_Bake(gameObject.scene, result => success = result); // NavMesh 굽기 — 드랍 아이템 생성 전
        if (!success) { onComplete?.Invoke(false); yield break; }

        yield return C_LoadMapData(result => success = result); // 맵 데이터 불러오기

        onComplete?.Invoke(success);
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
            save = new FFieldMapSave { DropItems = new List<FDropItemSave>(), Boxes = new List<FBoxSave>() };
        }


        // 2. 드랍 아이템 생성
        FillDropItems(save.DropItems);


        // 3. 필드 상자 — 저장된 내용이 있으면 불러오고, 없으면 첫 스폰
        foreach (Interactable_Box_Field box in Boxes)
        {
            FBoxSave boxSave = save.Boxes.Find(s => s.BoxId == box.BoxId);
            if (boxSave != null) box.LoadBoxItems(boxSave);
            else                 box.SpawnBoxItems();
        }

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
