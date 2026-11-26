using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 아이템 프리팹 저장 시 메쉬가 있는 오브젝트의 Layer를 Item으로 자동 변경
public class PrefabPostprocess_ItemLayer : AssetPostprocessor
{
    private const string ItemPrefabPath = "Assets/Resources/Prefab/Item/"; // 검사할 프리팹 폴더
    private const string ItemLayerName  = "Item";                          // 맞출 Layer 이름

    private static readonly HashSet<string> PendingPaths = new HashSet<string>(); // 임포트가 끝나면 검사할 프리팹 경로


    // 프리팹 편집 화면 저장 감지 등록
    [InitializeOnLoadMethod]
    private static void RegisterPrefabStage()
    {
        PrefabStage.prefabSaving -= OnPrefabSaving;
        PrefabStage.prefabSaving += OnPrefabSaving;
    }

    // 프리팹 생성 · 저장 · 이동 감지 — 임포트 중에는 수정하지 않고 끝난 뒤 검사
    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        AddPending(importedAssets);
        AddPending(movedAssets);
        if (PendingPaths.Count == 0) return;

        EditorApplication.delayCall -= FixPendingPrefabs;
        EditorApplication.delayCall += FixPendingPrefabs;
    }


    // 프리팹 편집 화면에서 저장하기 직전 — 열린 프리팹에 바로 적용
    private static void OnPrefabSaving(GameObject root)
    {
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage == null || stage.prefabContentsRoot != root || !IsItemPrefab(stage.assetPath)) return;

        LogChanged(stage.assetPath, ApplyItemLayer(root));
    }

    // 아이템 프리팹 경로만 검사 목록에 추가
    private static void AddPending(string[] paths)
    {
        foreach (string path in paths)
            if (IsItemPrefab(path)) PendingPaths.Add(path);
    }

    // 아이템 폴더의 프리팹인지
    private static bool IsItemPrefab(string path)
    {
        return path.StartsWith(ItemPrefabPath) && path.EndsWith(".prefab");
    }

    // 검사 목록의 프리팹 Layer 수정 · 저장 (편집 화면에 열린 프리팹은 OnPrefabSaving이 처리)
    private static void FixPendingPrefabs()
    {
        List<string> paths = new List<string>(PendingPaths);
        PendingPaths.Clear();

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        foreach (string path in paths)
        {
            if (stage != null && stage.assetPath == path) continue;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue; // 그 사이 삭제됨

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int changed = ApplyItemLayer(root);
                if (changed > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                LogChanged(path, changed);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    // 메쉬가 있는 오브젝트의 Layer를 Item으로 — 바꾼 개수 반환
    private static int ApplyItemLayer(GameObject root)
    {
        int layer = LayerMask.NameToLayer(ItemLayerName);
        if (layer < 0)
        {
            Debug.LogWarning($"[PrefabPostprocess_ItemLayer] {ItemLayerName} Layer 없음");
            return 0;
        }

        int changed = 0;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponent<MeshRenderer>() == null && t.GetComponent<SkinnedMeshRenderer>() == null) continue;
            if (t.gameObject.layer == layer) continue;

            t.gameObject.layer = layer;
            changed++;
        }
        return changed;
    }

    // 바꾼 오브젝트가 있으면 로그
    private static void LogChanged(string path, int changed)
    {
        if (changed > 0) Debug.Log($"[PrefabPostprocess_ItemLayer] {path} — 메쉬 오브젝트 {changed}개 Layer를 {ItemLayerName}으로 변경");
    }
}
