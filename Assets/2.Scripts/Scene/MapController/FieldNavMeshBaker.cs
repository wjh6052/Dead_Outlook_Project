using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// 필드 NavMesh 굽기 — 맵 씬의 렌더 메쉬로 로딩 중 생성 · 나갈 때 삭제 (설정값은 Test_Scene의 Nav와 동일)
public class FieldNavMeshBaker
{
    private const NavMeshCollectGeometry BakeGeometry = NavMeshCollectGeometry.RenderMeshes; // 렌더 메쉬 기준

    private const int   AgentTypeId   = 0;  // Humanoid
    private const int   BakeLayerMask = 1;  // Default 레이어만
    private const int   WalkableArea  = 0;  // Walkable 영역
    private const float MinRegionArea = 2f; // 이보다 작은 조각 제외 (㎡)
    private const float BoundsMargin  = 2f; // 굽는 범위 여유 (m)

    private NavMeshData         Data;     // 구운 데이터
    private NavMeshDataInstance Instance; // NavMesh에 올린 데이터



    #region 굽기

    // NavMesh 굽기 — 끝날 때까지 대기, 결과를 onComplete로 전달
    public IEnumerator C_Bake(Scene scene, Action<bool> onComplete)
    {
        Clear();
        DisableSurfaces(scene);

        List<NavMeshBuildSource> sources = CollectSources(scene);
        if (sources.Count == 0 || !TryGetBounds(scene, out Bounds bounds))
        {
            Debug.LogError($"[FieldNavMeshBaker] 구울 메쉬 없음: {scene.name}");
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
            Debug.LogError($"[FieldNavMeshBaker] NavMesh 굽기 시작 실패: {scene.name}");
            Clear();
            onComplete?.Invoke(false);
            yield break;
        }
        yield return op;

        if (NavMesh.CalculateTriangulation().indices.Length == 0)
        {
            Debug.LogError($"[FieldNavMeshBaker] 걸을 수 있는 면 없음: {scene.name}");
            Clear();
            onComplete?.Invoke(false);
            yield break;
        }

        onComplete?.Invoke(true);
    }

    // 씬에 미리 구운 NavMesh 끄기 — 새로 구운 것과 겹치지 않게
    private void DisableSurfaces(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (NavMeshSurface surface in root.GetComponentsInChildren<NavMeshSurface>(true))
                surface.enabled = false;
    }

    // 이 씬의 렌더 메쉬 모으기
    private List<NavMeshBuildSource> CollectSources(Scene scene)
    {
        List<NavMeshBuildSource> result  = new List<NavMeshBuildSource>();
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            NavMeshBuilder.CollectSources(root.transform, BakeLayerMask, BakeGeometry, WalkableArea, markups, sources);
            result.AddRange(sources);
        }
        return result;
    }

    // 굽는 범위 — 켜진 렌더 메쉬 전체 + 여유
    private bool TryGetBounds(Scene scene, out Bounds bounds)
    {
        bool hasBounds = false;
        bounds = new Bounds();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!meshRenderer.enabled || (BakeLayerMask & (1 << meshRenderer.gameObject.layer)) == 0) continue;

                if (!hasBounds) { bounds = meshRenderer.bounds; hasBounds = true; }
                else            bounds.Encapsulate(meshRenderer.bounds);
            }
        }

        if (hasBounds) bounds.Expand(BoundsMargin);
        return hasBounds;
    }

    #endregion



    #region 삭제

    // 구운 NavMesh 삭제
    public void Clear()
    {
        if (Instance.valid) Instance.Remove();
        if (Data != null) UnityEngine.Object.Destroy(Data);
        Data = null;
    }

    #endregion
}
