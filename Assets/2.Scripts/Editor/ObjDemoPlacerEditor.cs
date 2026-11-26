using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 오브젝트 데모 인스펙터 — 없는 메쉬 오브젝트 배치 · 이름표 갱신
[CustomEditor(typeof(ObjDemoPlacer))]
public class ObjDemoPlacerEditor : Editor
{
    // 배치할 에셋 하나
    private struct FDemoCandidate
    {
        public GameObject Asset;    // 프리팹 또는 모델
        public string     Category; // 넣을 그룹 이름
    }

    // 이름표 하나 — 겹침 계산용
    private class FDemoLabel
    {
        public TextMeshProUGUI Text;     // 글자
        public string          Value;    // 표시할 이름
        public int             Owner;    // 대상 오브젝트 번호
        public float           CenterX;  // 가운데 X
        public float           TopZ;     // 오브젝트 쪽 끝 Z
        public float           Y;        // 높이
        public Vector2         BaseSize; // 원래 크기 (m)
        public float           Scale;    // 줄인 비율

        public float Left   => CenterX - BaseSize.x * Scale * 0.5f;
        public float Right  => CenterX + BaseSize.x * Scale * 0.5f;
        public float Bottom => TopZ - BaseSize.y * Scale;
    }

    private const string LabelRootName    = "WUI_MeshNames";    // 이름표 캔버스 이름
    private const string UnnamedMesh      = "output_unwrapped"; // 구분이 안 되는 메쉬 이름
    private const float  LabelCanvasScale = 0.001f;             // 캔버스 1단위 크기 (m)
    private const float  LabelFloorLift   = 0.005f;             // 바닥과 겹쳐 깜빡이지 않게 띄움 (m)
    private const float  LabelShrinkStep  = 0.9f;               // 겹칠 때 한 번에 줄이는 비율
    private const int    MaxSearchCount   = 2000;               // 빈자리 찾기 최대 횟수

    private string ResultMessage = ""; // 마지막 실행 결과



    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("메쉬 오브젝트 배치 · 이름표 갱신", GUILayout.Height(30))) RunPlacement();
        }

        if (ResultMessage != "") EditorGUILayout.HelpBox(ResultMessage, MessageType.Info);
    }



    #region 실행

    // 없는 오브젝트 배치 → 이름표 갱신 (Ctrl+Z 한 번으로 되돌림)
    private void RunPlacement()
    {
        ObjDemoPlacer placer = (ObjDemoPlacer)target;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("메쉬 오브젝트 배치");
        int undoGroup = Undo.GetCurrentGroup();

        List<FDemoCandidate> missing = FindMissingObjects(placer);
        PlaceObjects(placer, missing);
        int labelCount = RefreshLabels(placer);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(placer.gameObject.scene);
        ResultMessage = $"새로 배치 {missing.Count}개 · 이름표 {labelCount}개";
    }

    #endregion



    #region 찾기

    // 씬에 없는 메쉬의 에셋 찾기 — 프리팹 우선, 같은 메쉬는 하나만
    private List<FDemoCandidate> FindMissingObjects(ObjDemoPlacer placer)
    {
        List<FDemoCandidate> result = new List<FDemoCandidate>();
        HashSet<Mesh> known = new HashSet<Mesh>(GetMeshes(placer.gameObject));

        foreach (string path in GetSourcePaths(placer.SourceFolder))
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) continue;

            List<Mesh> meshes = GetMeshes(asset);
            if (meshes.Count == 0 || meshes.Exists(known.Contains)) continue; // 메쉬 없음 · 이미 있음

            known.UnionWith(meshes);
            result.Add(new FDemoCandidate { Asset = asset, Category = GetCategory(path, placer.SourceFolder) });
        }
        return result;
    }

    // 폴더의 에셋 경로 — 프리팹 먼저, 그다음 모델
    private List<string> GetSourcePaths(string folder)
    {
        SortedSet<string> prefabs = new SortedSet<string>();
        SortedSet<string> models  = new SortedSet<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            prefabs.Add(AssetDatabase.GUIDToAssetPath(guid));

        foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!prefabs.Contains(path)) models.Add(path);
        }

        List<string> result = new List<string>(prefabs);
        result.AddRange(models);
        return result;
    }

    // 경로 → 그룹 이름 (Obj/Item/Food/... → Food, Obj/MapObj/... → MapObj, Player/... → Player)
    private string GetCategory(string path, string folder)
    {
        string[] parts = path.Substring(folder.Length + 1).Split('/');
        if (parts.Length > 3 && parts[0] == "Obj" && parts[1] == "Item") return parts[2];
        if (parts.Length > 2 && parts[0] == "Obj") return parts[1];
        return parts.Length > 1 ? parts[0] : "Etc";
    }

    // 렌더러가 쓰는 메쉬 목록
    private List<Mesh> GetMeshes(GameObject obj)
    {
        List<Mesh> result = new List<Mesh>();

        foreach (MeshFilter filter in obj.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh != null && filter.GetComponent<Renderer>() != null && !result.Contains(filter.sharedMesh))
                result.Add(filter.sharedMesh);

        foreach (SkinnedMeshRenderer skinned in obj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skinned.sharedMesh != null && !result.Contains(skinned.sharedMesh))
                result.Add(skinned.sharedMesh);

        return result;
    }

    // 배치된 오브젝트 — 그룹의 자식 (그룹 없이 바로 놓인 프리팹 포함, 이름표 제외)
    private List<Transform> GetPlacedObjects(ObjDemoPlacer placer)
    {
        List<Transform> result = new List<Transform>();

        foreach (Transform group in placer.transform)
        {
            if (group.name == LabelRootName) continue;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(group.gameObject) || group.GetComponent<Renderer>() != null)
            {
                result.Add(group);
                continue;
            }
            foreach (Transform obj in group) result.Add(obj);
        }
        return result;
    }

    // 오브젝트 전체 범위 (월드) — 켜진 렌더러 기준
    private Bounds GetBounds(GameObject obj)
    {
        bool   hasBounds = false;
        Bounds bounds    = new Bounds(obj.transform.position, Vector3.zero);

        foreach (Renderer renderer in obj.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else            bounds.Encapsulate(renderer.bounds);
        }
        return bounds;
    }

    #endregion



    #region 배치

    // 없는 오브젝트를 그룹의 첫 줄 오른쪽 빈자리에 배치
    private void PlaceObjects(ObjDemoPlacer placer, List<FDemoCandidate> candidates)
    {
        if (candidates.Count == 0) return;

        List<Bounds> obstacles = new List<Bounds>();
        foreach (Transform obj in GetPlacedObjects(placer)) obstacles.Add(GetBounds(obj.gameObject));

        foreach (FDemoCandidate candidate in candidates)
        {
            Transform group       = GetOrCreateGroup(placer, candidate.Category);
            bool      hasGroupObj = group.childCount > 0;
            Bounds    groupBounds = GetBounds(group.gameObject);

            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(candidate.Asset, group);
            Undo.RegisterCreatedObjectUndo(obj, "메쉬 오브젝트 배치");

            Bounds bounds = GetBounds(obj);
            Vector2 spot  = FindFreeSpot(placer, bounds, groupBounds, hasGroupObj, obstacles);
            obj.transform.position += new Vector3(spot.x - bounds.min.x, placer.transform.position.y - bounds.min.y, spot.y - bounds.min.z);

            obstacles.Add(GetBounds(obj));
        }
    }

    // 그룹 찾기 — 없으면 생성
    private Transform GetOrCreateGroup(ObjDemoPlacer placer, string category)
    {
        Transform group = placer.transform.Find(category);
        if (group != null) return group;

        GameObject groupObj = new GameObject(category);
        Undo.RegisterCreatedObjectUndo(groupObj, "메쉬 오브젝트 배치");
        groupObj.transform.SetParent(placer.transform, false);
        return groupObj.transform;
    }

    // 겹치지 않는 왼쪽 앞 모서리(x, z) 찾기 — 막히면 막은 오브젝트 오른쪽으로 이동
    private Vector2 FindFreeSpot(ObjDemoPlacer placer, Bounds bounds, Bounds groupBounds, bool hasGroupObj, List<Bounds> obstacles)
    {
        float gap     = placer.ObjectGap;
        float reserve = placer.LabelGap + placer.LabelSize; // 앞쪽 이름표 자리
        float width   = bounds.size.x;
        float depth   = bounds.size.z;

        float x = hasGroupObj ? groupBounds.max.x + gap : placer.transform.position.x;
        float z = hasGroupObj ? groupBounds.min.z       : GetMaxZ(placer, obstacles) + gap + reserve;

        for (int i = 0; i < MaxSearchCount; i++)
        {
            bool blocked = false;
            foreach (Bounds other in obstacles)
            {
                bool overlapX = x < other.max.x + gap && x + width > other.min.x - gap;
                bool overlapZ = z - reserve < other.max.z + gap && z + depth > other.min.z - reserve - gap;
                if (!overlapX || !overlapZ) continue;

                x       = other.max.x + gap;
                blocked = true;
                break;
            }
            if (!blocked) break;
        }
        return new Vector2(x, z);
    }

    // 배치된 오브젝트의 가장 먼 Z
    private float GetMaxZ(ObjDemoPlacer placer, List<Bounds> obstacles)
    {
        float maxZ = placer.transform.position.z;
        foreach (Bounds other in obstacles) maxZ = Mathf.Max(maxZ, other.max.z);
        return maxZ;
    }

    #endregion



    #region 이름표

    // 모든 오브젝트의 이름표 갱신 — 없으면 생성, 대상이 사라진 이름표는 삭제
    private int RefreshLabels(ObjDemoPlacer placer)
    {
        Transform root = GetOrCreateLabelRoot(placer);

        Dictionary<string, TextMeshProUGUI> existing = new Dictionary<string, TextMeshProUGUI>();
        foreach (Transform child in root)
        {
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            if (text != null) existing[child.name] = text;
        }

        List<Transform>  objects = GetPlacedObjects(placer);
        List<Bounds>     targets = new List<Bounds>();
        List<FDemoLabel> labels  = new List<FDemoLabel>();
        HashSet<string>  used    = new HashSet<string>();

        for (int i = 0; i < objects.Count; i++)
        {
            Bounds bounds = GetBounds(objects[i].gameObject);
            targets.Add(bounds);

            string key = GetLabelKey(objects[i], used);
            used.Add(key);
            if (!existing.TryGetValue(key, out TextMeshProUGUI text)) text = CreateLabel(root, key);

            Undo.RecordObject(text, "메쉬 오브젝트 배치");
            Undo.RecordObject(text.rectTransform, "메쉬 오브젝트 배치");
            ApplyLabelStyle(placer, text);

            string value = GetLabelText(objects[i]);
            Vector2 size = text.GetPreferredValues(value) * LabelCanvasScale;
            labels.Add(new FDemoLabel
            {
                Text     = text,
                Value    = value,
                Owner    = i,
                CenterX  = bounds.center.x,
                TopZ     = bounds.min.z - placer.LabelGap,
                Y        = bounds.min.y + LabelFloorLift,
                BaseSize = size,
                Scale    = 1f,
            });
        }

        // 대상이 사라진 이름표 삭제
        foreach (KeyValuePair<string, TextMeshProUGUI> pair in existing)
            if (!used.Contains(pair.Key)) Undo.DestroyObjectImmediate(pair.Value.gameObject);

        FitLabels(placer, labels, targets);
        foreach (FDemoLabel label in labels) ApplyLabel(placer, label);

        Canvas.ForceUpdateCanvases();
        return labels.Count;
    }

    // 이름표 캔버스 찾기 — 없으면 월드 공간 캔버스 생성
    private Transform GetOrCreateLabelRoot(ObjDemoPlacer placer)
    {
        Transform root = placer.transform.Find(LabelRootName);
        if (root != null) return root;

        GameObject rootObj = new GameObject(LabelRootName, typeof(RectTransform), typeof(Canvas));
        Undo.RegisterCreatedObjectUndo(rootObj, "메쉬 오브젝트 배치");

        Canvas canvas = rootObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent; // TMP에 필요

        RectTransform rect = (RectTransform)rootObj.transform;
        rect.SetParent(placer.transform, false);
        rect.localPosition = Vector3.zero;
        rect.localRotation = Quaternion.identity;
        rect.localScale    = Vector3.one * LabelCanvasScale;
        rect.sizeDelta     = new Vector2(100f, 100f);
        return rect;
    }

    // 이름표 오브젝트 이름 — 같은 이름이면 번호를 붙임
    private string GetLabelKey(Transform obj, HashSet<string> used)
    {
        string parent = obj.parent != null ? obj.parent.name : "";
        string key    = $"WUI_{parent}_{obj.name}";
        string unique = key;
        for (int i = 2; used.Contains(unique); i++) unique = $"{key}_{i}";
        return unique;
    }

    // 표시할 이름 — 메쉬 이름 (여러 개면 줄바꿈), 구분 안 되는 메쉬는 오브젝트 이름
    private string GetLabelText(Transform obj)
    {
        List<string> names = new List<string>();
        foreach (Mesh mesh in GetMeshes(obj.gameObject))
        {
            if (mesh.name == UnnamedMesh) return obj.name;
            names.Add(mesh.name);
        }
        return string.Join("\n", names);
    }

    // 이름표 생성
    private TextMeshProUGUI CreateLabel(Transform root, string key)
    {
        GameObject labelObj = new GameObject(key, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(labelObj, "메쉬 오브젝트 배치");
        labelObj.transform.SetParent(root, false);
        return labelObj.GetComponent<TextMeshProUGUI>();
    }

    // 글자 설정 — 크기 계산 전에 적용
    private void ApplyLabelStyle(ObjDemoPlacer placer, TextMeshProUGUI text)
    {
        if (placer.LabelFont != null) text.font = placer.LabelFont;
        text.fontSize         = placer.LabelSize / LabelCanvasScale;
        text.color            = placer.LabelColor;
        text.alignment        = TextAlignmentOptions.Top;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode     = TextOverflowModes.Overflow;
        text.raycastTarget    = false;
    }

    // 겹치면 글자를 줄임 — 다른 오브젝트 · 이름표와 겹치지 않을 때까지 (최소 비율까지)
    private void FitLabels(ObjDemoPlacer placer, List<FDemoLabel> labels, List<Bounds> targets)
    {
        foreach (FDemoLabel label in labels)
            while (label.Scale > placer.LabelMinScale && HitsOtherObject(label, targets))
                label.Scale = Mathf.Max(placer.LabelMinScale, label.Scale * LabelShrinkStep);

        bool changed = true;
        for (int count = 0; changed && count < MaxSearchCount; count++)
        {
            changed = false;
            for (int i = 0; i < labels.Count; i++)
            {
                for (int j = i + 1; j < labels.Count; j++)
                {
                    if (!IsOverlap(labels[i], labels[j])) continue;

                    FDemoLabel bigger = labels[i].Scale * labels[i].BaseSize.x >= labels[j].Scale * labels[j].BaseSize.x ? labels[i] : labels[j];
                    FDemoLabel other  = bigger == labels[i] ? labels[j] : labels[i];
                    FDemoLabel shrink = bigger.Scale > placer.LabelMinScale ? bigger : other;
                    if (shrink.Scale <= placer.LabelMinScale) continue; // 둘 다 최소 크기

                    shrink.Scale = Mathf.Max(placer.LabelMinScale, shrink.Scale * LabelShrinkStep);
                    changed = true;
                }
            }
        }
    }

    // 자기 오브젝트가 아닌 오브젝트와 바닥에서 겹치는지
    private bool HitsOtherObject(FDemoLabel label, List<Bounds> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            if (i == label.Owner) continue;
            if (label.Left < targets[i].max.x && label.Right > targets[i].min.x
                && label.Bottom < targets[i].max.z && label.TopZ > targets[i].min.z) return true;
        }
        return false;
    }

    // 두 이름표가 겹치는지
    private bool IsOverlap(FDemoLabel a, FDemoLabel b)
    {
        return a.Left < b.Right && a.Right > b.Left && a.Bottom < b.TopZ && a.TopZ > b.Bottom;
    }

    // 계산한 위치 · 크기를 이름표에 적용 — 바닥에 눕혀 앞쪽에서 읽음
    private void ApplyLabel(ObjDemoPlacer placer, FDemoLabel label)
    {
        RectTransform rect = label.Text.rectTransform;

        label.Text.fontSize = placer.LabelSize / LabelCanvasScale * label.Scale;
        label.Text.text     = label.Value;

        rect.anchorMin  = new Vector2(0.5f, 0.5f);
        rect.anchorMax  = new Vector2(0.5f, 0.5f);
        rect.pivot      = new Vector2(0.5f, 1f);
        rect.sizeDelta  = label.BaseSize * label.Scale / LabelCanvasScale;
        rect.localScale = Vector3.one;
        rect.position   = new Vector3(label.CenterX, label.Y, label.TopZ);
        rect.rotation   = Quaternion.Euler(90f, 0f, 0f);
    }

    #endregion
}
