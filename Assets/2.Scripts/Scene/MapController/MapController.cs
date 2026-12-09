using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 맵 컨트롤러 공통 부모 — Mgr_Map에 등록, 맵 진입 · 나감 처리
public abstract class MapController : SceneController
{
    [field: Tooltip("이 컨트롤러가 속한 맵")]
    [field: SerializeField] public EScene Map { get; private set; } // 속한 맵



    #region 스폰 위치
    [Header("스폰 위치")]
    [Tooltip("플레이어 스폰 위치 (월드 좌표)")]
    [SceneCameraButton(nameof(SpawnRotation))] // 위에 "지금 씬 카메라 위치로" 버튼
    public Vector3 SpawnPosition; // 스폰 위치
    [Tooltip("스폰 방향 (오일러 각도)")]
    public Vector3 SpawnRotation; // 스폰 방향
    [Tooltip("씬 뷰에 스폰 위치 · 방향 기즈모 표시")]
    [SerializeField] private bool ShowSpawnGizmo = true;
    #endregion


    #region 아이템 데이터

    [field: Header("바닥의 아이템")]
    [field: SerializeField] public List<Interactable_Item> DropItems { get; private set; } = new List<Interactable_Item>();
    public void AddDropItem(Interactable_Item item) { DropItems.Add(item); }
    public void RemoveDropItem(Interactable_Item item) { DropItems.Remove(item); }

    // 드랍 아이템 생성 — 읽은 데이터로 이 맵에 생성 (누락은 기록만, 자식의 C_LoadMapData에서 호출)
    protected void FillDropItems(List<FDropItemSave> saves)
    {
        foreach (FDropItemSave save in saves)
        {
            Item item = Mgr_Item.Inst.GetItem(save.ID);
            if (item == null) { Debug.LogWarning($"[MapController] 없는 아이템 ID: {save.ID}"); continue; }

            item.SetAmount(save.Amount);
            if (item is Item_Food food) food.SetFreshness(save.Freshness, save.Durability); // 음식이면 신선도 · 내구도
            if (item is Item_Armor armor) armor.LoadDurability(save.Durability);           // 옷이면 내구도
            if (item is Item_Weapon weapon) weapon.LoadDurability(save.Durability);        // 무기면 내구도
            if (item is Item_Throwable throwable) throwable.LoadThrowCounts(save.Durability); // 던지는 아이템이면 던진 횟수
            if (item.InnerInventory != null) Mgr_Item.Inst.LoadItems(item.InnerInventory, save.Contents); // 가방이면 안의 아이템 (주머니 있는 옷도)
            Interactable_Item spawned = Mgr_Item.Inst.SpawnItem(item, save.Position); // 이 맵에 생성 · 등록
            if (spawned != null && save.DropTime > 0.0) spawned.DropTime = save.DropTime; // 저장된 시각 (0 = 예전 세이브 → 지금 버린 것으로)
        }

        if (DropItems.Count != saves.Count)
            Debug.LogError($"[MapController] {Map} 드랍 아이템 누락 — 파일 {saves.Count}개 → 생성 {DropItems.Count}개");
    }

    #endregion



    #region 등록

    // Mgr_Map에 등록
    protected override void RegisterToMgr()
    {
        Mgr_Map.Inst.RegisterMap(this);
    }

    #endregion



    #region 준비

    // 준비 — 자식이 반드시 구현 (선언만)
    public abstract override IEnumerator C_SceneSetUp(System.Action<bool> onComplete);

    // 맵 데이터 불러오기 — 상자 · 드랍 아이템 데이터를 읽어서 넣기, 결과를 onComplete로 전달 (자식이 반드시 구현)
    protected abstract IEnumerator C_LoadMapData(System.Action<bool> onComplete);

    // 이 맵 씬들의 루트 오브젝트 — 자기 씬 + Mgr_Map이 함께 띄운 씬 (필드 층별 씬)
    protected List<GameObject> GetMapRoots()
    {
        List<GameObject> roots = new List<GameObject>(gameObject.scene.GetRootGameObjects());
        foreach (string subName in Mgr_Map.Inst.GetSubSceneNames(Map))
        {
            Scene sub = SceneManager.GetSceneByName(subName);
            if (sub.isLoaded) roots.AddRange(sub.GetRootGameObjects());
        }
        return roots;
    }

    #endregion


    #region 맵 시작

    // 맵 시작 — 스폰 위치로 이동
    public void OnMapStart()
    {
        Character_Player.Inst.Movement.Teleport(SpawnPosition, Quaternion.Euler(SpawnRotation));
    }

    #endregion


    #region 맵 나감

    // 맵 나감 — 맵 데이터 저장, 자식이 반드시 구현 (언로드 직전)
    public abstract IEnumerator C_MapExit(System.Action<bool> onComplete);

    // 맵 데이터 저장 — 상자 · 드랍 아이템 데이터 저장, 결과를 onComplete로 전달 (자식이 반드시 구현)
    protected abstract IEnumerator C_SaveMapData(System.Action<bool> onComplete);

    #endregion


    #region 해제

    // Mgr_Map에서 해제
    protected override void UnregisterFromMgr()
    {
        if (Mgr_Map.Inst != null) Mgr_Map.Inst.UnregisterMap(this); // 종료 시 매니저가 먼저 사라질 수 있음
    }

    #endregion



#if UNITY_EDITOR
    private const float SpawnGizmoHeight = 1.8f; // 스폰 캡슐 높이 (m)
    private const float SpawnGizmoRadius = 0.3f; // 스폰 캡슐 반지름 (m)

    // 씬 뷰에 스폰 위치(캡슐) · 방향(화살표) 표시
    protected virtual void OnDrawGizmos()
    {
        if (!ShowSpawnGizmo) return; // 표시 꺼짐

        float   r      = SpawnGizmoRadius;
        Vector3 bottom = SpawnPosition + Vector3.up * r;                      // 아래 반구 중심
        Vector3 top    = SpawnPosition + Vector3.up * (SpawnGizmoHeight - r); // 위 반구 중심

        UnityEditor.Handles.color = Color.green;

        // 위 · 아래 원
        UnityEditor.Handles.DrawWireDisc(bottom, Vector3.up, r);
        UnityEditor.Handles.DrawWireDisc(top,    Vector3.up, r);

        // 옆선
        foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            UnityEditor.Handles.DrawLine(bottom + dir * r, top + dir * r);

        // 위 · 아래 반구
        UnityEditor.Handles.DrawWireArc(top,    Vector3.right,   Vector3.forward, -180f, r);
        UnityEditor.Handles.DrawWireArc(top,    Vector3.forward, Vector3.right,    180f, r);
        UnityEditor.Handles.DrawWireArc(bottom, Vector3.right,   Vector3.forward,  180f, r);
        UnityEditor.Handles.DrawWireArc(bottom, Vector3.forward, Vector3.right,   -180f, r);

        // 스폰 방향 화살표 — 캡슐 가운데 높이
        Vector3 center = SpawnPosition + Vector3.up * (SpawnGizmoHeight * 0.5f);
        UnityEditor.Handles.ArrowHandleCap(0, center, Quaternion.Euler(SpawnRotation), 0.8f, EventType.Repaint);
    }
#endif
}
