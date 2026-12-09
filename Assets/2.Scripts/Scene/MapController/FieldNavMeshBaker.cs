using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

// 필드 NavMesh 굽기 — 맵 씬의 콜라이더로 로딩 중 생성 · 나갈 때 삭제 (설정값은 Test_Scene의 Nav와 동일)
public class FieldNavMeshBaker
{
    private const NavMeshCollectGeometry BakeGeometry = NavMeshCollectGeometry.PhysicsColliders; // 콜라이더 기준 (MeshCollider의 메시는 Read/Write 필요)

    private const int   AgentTypeId   = 0;  // Humanoid
    private const int   BakeLayerMask = 1;  // Default 레이어만
    private const int   WalkableArea  = 0;  // Walkable 영역
    private const float MinRegionArea = 2f; // 이보다 작은 조각 제외 (㎡)
    private const float BoundsMargin  = 2f; // 굽는 범위 여유 (m)
    public  const string DoorAreaName  = "Door"; // 문 자리 NavMesh 구역 (Navigation 구역 3번) — 좀비는 지나가고 소음은 막힘
    private const float DoorAreaDepth = 0.6f;   // 문 자리 구역 두께 (m) — 문틀 앞뒤 바닥까지 덮음

    private NavMeshData         Data;     // 구운 데이터
    private NavMeshDataInstance Instance; // NavMesh에 올린 데이터

    private NavMeshBuildSettings         Settings;                                        // 굽기 설정 — 부서진 문 다시 굽기에 재사용
    private Bounds                       BakeBounds;                                      // 굽는 범위
    private List<NavMeshBuildSource>     Sources     = new List<NavMeshBuildSource>();     // 처음 모은 소스 — 다시 굽기에 그대로 사용 (나중에 생긴 좀비 · 드랍 아이템 콜라이더 제외)
    private Dictionary<BoxCollider, int> DoorAreas   = new Dictionary<BoxCollider, int>(); // 문짝 콜라이더 → Sources 안 Door 구역 번호
    private AsyncOperation               UpdateOp;                                        // 진행 중인 다시 굽기
    private bool                         NeedsUpdate;                                     // 다시 굽는 중에 또 바뀜 — 끝나면 한 번 더



    #region 굽기

    // NavMesh 굽기 — 끝날 때까지 대기, 결과를 onComplete로 전달
    public IEnumerator C_Bake(List<GameObject> roots, Action<bool> onComplete)
    {
        Clear();
        DisableSurfaces(roots);

        List<NavMeshBuildSource> sources = CollectSources(roots);
        if (sources.Count == 0 || !TryGetBounds(roots, out Bounds bounds))
        {
            Debug.LogError($"[FieldNavMeshBaker] 구울 메쉬 없음: 루트 {roots.Count}개");
            onComplete?.Invoke(false);
            yield break;
        }

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(AgentTypeId);
        settings.minRegionArea = MinRegionArea;

        Data     = new NavMeshData(settings.agentTypeID);
        Instance = NavMesh.AddNavMeshData(Data);

        AsyncOperation op = NavMeshBuilder.UpdateNavMeshDataAsync(Data, settings, sources, bounds);
        if (op == null)
        {
            Debug.LogError($"[FieldNavMeshBaker] NavMesh 굽기 시작 실패: 루트 {roots.Count}개");
            Clear();
            onComplete?.Invoke(false);
            yield break;
        }
        yield return op;

        if (NavMesh.CalculateTriangulation().indices.Length == 0)
        {
            Debug.LogError($"[FieldNavMeshBaker] 걸을 수 있는 면 없음: 루트 {roots.Count}개");
            Clear();
            onComplete?.Invoke(false);
            yield break;
        }

        Settings   = settings;
        BakeBounds = bounds;
        Sources    = sources;
        onComplete?.Invoke(true);
    }

    // 씬에 미리 구운 NavMesh 끄기 — 새로 구운 것과 겹치지 않게
    private void DisableSurfaces(List<GameObject> roots)
    {
        foreach (GameObject root in roots)
            foreach (NavMeshSurface surface in root.GetComponentsInChildren<NavMeshSurface>(true))
                surface.enabled = false;
    }

    // 맵 씬들(층별 씬 포함)의 콜라이더 모으기
    private List<NavMeshBuildSource> CollectSources(List<GameObject> roots)
    {
        List<NavMeshBuildSource> result  = new List<NavMeshBuildSource>();
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
        List<BoxCollider>        doors   = new List<BoxCollider>(); // 문짝 콜라이더 — Door 구역 자리

        // 문짝 — 굽기에서 빼서 문 자리 바닥을 잇고, 자리는 Door 구역으로 (닫힌 문은 문짝의 NavMeshObstacle이 막음)
        foreach (GameObject root in roots)
        {
            foreach (Interactable_Door door in root.GetComponentsInChildren<Interactable_Door>())
            {
                BoxCollider box = door.GetComponent<BoxCollider>();
                if (box == null) continue; // 박스 콜라이더 없는 문 — 그대로 벽으로 굽기

                markups.Add(new NavMeshBuildMarkup { root = door.transform, overrideIgnore = true, ignoreFromBuild = true, applyToChildren = true });
                doors.Add(box);
            }
        }

        foreach (GameObject root in roots)
        {
            NavMeshBuilder.CollectSources(root.transform, BakeLayerMask, BakeGeometry, WalkableArea, markups, sources);
            result.AddRange(sources);
        }

        int doorArea = NavMesh.GetAreaFromName(DoorAreaName);
        if (doorArea < 0) Debug.LogWarning($"[FieldNavMeshBaker] NavMesh 구역 '{DoorAreaName}' 없음 — 문 자리를 일반 바닥으로 굽기");
        else foreach (BoxCollider box in doors)
        {
            DoorAreas[box] = result.Count; // 부서지면 이 번호의 구역을 일반 바닥으로
            result.Add(CreateDoorArea(box, doorArea));
        }

        return result;
    }

    // 문 자리 Door 구역 — 닫힌 문짝 박스 콜라이더 자리, 두께는 DoorAreaDepth, 아래로 1m 늘려 바닥까지 덮음, 양옆 0.1m씩 넓혀 양개문 가운데 틈까지 덮음
    private NavMeshBuildSource CreateDoorArea(BoxCollider box, int area)
    {
        Transform leaf   = box.transform;
        Vector3   scale  = leaf.lossyScale;
        Vector3   center = leaf.TransformPoint(box.center) + Vector3.down * 0.5f;

        return new NavMeshBuildSource
        {
            shape     = NavMeshBuildSourceShape.ModifierBox,
            transform = Matrix4x4.TRS(center, leaf.rotation, Vector3.one),
            size      = new Vector3(box.size.x * scale.x + 0.2f, box.size.y * scale.y + 1f, DoorAreaDepth),
            area      = area,
        };
    }

    // 굽는 범위 — 켜진 콜라이더 전체 + 여유 (트리거 제외)
    private bool TryGetBounds(List<GameObject> roots, out Bounds bounds)
    {
        bool hasBounds = false;
        bounds = new Bounds();

        foreach (GameObject root in roots)
        {
            foreach (Collider col in root.GetComponentsInChildren<Collider>())
            {
                if (!col.enabled || col.isTrigger || (BakeLayerMask & (1 << col.gameObject.layer)) == 0) continue;

                if (!hasBounds) { bounds = col.bounds; hasBounds = true; }
                else            bounds.Encapsulate(col.bounds);
            }
        }

        if (hasBounds) bounds.Expand(BoundsMargin);
        return hasBounds;
    }

    #endregion



    #region 부서진 문

    // 부서진 문 자리를 일반 바닥으로 — 그 문의 Door 구역을 Walkable로 바꿔 다시 굽기 (바뀐 타일만 다시 계산)
    public void OpenDoorArea(BoxCollider box)
    {
        if (Data == null || box == null || !DoorAreas.TryGetValue(box, out int index)) return; // 굽기 전 · Door 구역 없는 문

        NavMeshBuildSource source = Sources[index];
        source.area    = WalkableArea;
        Sources[index] = source;
        DoorAreas.Remove(box);

        StartUpdate();
    }

    // 다시 굽기 시작 — 굽는 중이면 끝난 뒤 한 번 더
    private void StartUpdate()
    {
        if (UpdateOp != null && !UpdateOp.isDone) { NeedsUpdate = true; return; }

        NeedsUpdate = false;
        UpdateOp    = NavMeshBuilder.UpdateNavMeshDataAsync(Data, Settings, Sources, BakeBounds);
        if (UpdateOp == null) { Debug.LogError("[FieldNavMeshBaker] 부서진 문 다시 굽기 시작 실패"); return; }

        UpdateOp.completed += OnUpdateCompleted;
    }

    // 다시 굽기 끝 — 그 사이 또 부서진 문이 있으면 한 번 더
    private void OnUpdateCompleted(AsyncOperation op)
    {
        if (op != UpdateOp) return; // Clear 뒤에 끝난 이전 작업

        UpdateOp = null;
        if (NeedsUpdate && Data != null) StartUpdate();
    }

    #endregion



    #region 삭제

    // 구운 NavMesh 삭제
    public void Clear()
    {
        if (Instance.valid) Instance.Remove();
        if (Data != null) UnityEngine.Object.Destroy(Data);
        Data = null;

        Sources     = new List<NavMeshBuildSource>();
        DoorAreas.Clear();
        UpdateOp    = null;
        NeedsUpdate = false;
    }

    #endregion
}
