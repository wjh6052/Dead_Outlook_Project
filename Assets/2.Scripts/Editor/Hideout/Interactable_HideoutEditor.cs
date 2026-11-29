using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 은신처 상자 인스펙터 — 처음 아이템 ID 드롭다운
// · 씬에 놓은 상자: 끌어 놓으면 칸에 맞춤, 회전 · 칸 맞춤 버튼 (함수는 HideoutGridObjectEditor)
// · 프리팹 모드: 메쉬로 칸 계산 · 모델 가운데 · 바닥 맞추기 · 충돌체 다시 맞추기는 가구 메이커 창 (Tools_HideoutFurnitureMaker)
[CustomEditor(typeof(Interactable_Hideout), true)]
[CanEditMultipleObjects]
public class Interactable_HideoutEditor : Editor
{
    private const string SpawnItemsField = "SpawnItems"; // 처음 아이템 변수 (Interactable_Box)


    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, SpawnItemsField);
        DrawSpawnItems(serializedObject);
        serializedObject.ApplyModifiedProperties();

        if (IsPrefabStageRoot()) return; // 프리팹 모드 도구는 가구 메이커 창에

        // 씬에 놓인 상자만 — 프리팹 에셋에서는 숨김
        if (EditorUtility.IsPersistent(target)) return;

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("씬에 놓은 상자는 처음 시작할 때 기본 보관함이 됩니다 (Spawn Items로 채움). 끌어 놓으면 가장 가까운 칸에 맞춰집니다.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("90도 회전"))   foreach (Object t in targets) HideoutGridObjectEditor.RotateBox((Interactable_Hideout)t);
            if (GUILayout.Button("칸에 맞추기")) foreach (Object t in targets) HideoutGridObjectEditor.SnapBox((Interactable_Hideout)t);
        }
    }

    // 끌어 놓은 순간(마우스 뗌) 칸에 맞춤
    private void OnSceneGUI()
    {
        if (Application.isPlaying || Event.current.rawType != EventType.MouseUp) return;

        Interactable_Hideout box = (Interactable_Hideout)target;
        if (!box.transform.hasChanged || HideoutGridObjectEditor.FindGrid(box) == null) return;
        HideoutGridObjectEditor.SnapBox(box);
    }


    // 처음 아이템 — ID 드롭다운 · 개수 · 삭제 + 보관 칸 초과 방지 (가구 메이커도 공용)
    public static void DrawSpawnItems(SerializedObject so)
    {
        SerializedProperty items = so.FindProperty(SpawnItemsField);
        if (items == null) return;

        SerializedProperty inv = so.FindProperty("<BoxInventory>k__BackingField");
        int  gridW   = inv != null ? inv.FindPropertyRelative("GridWidth").intValue  : 0;
        int  gridH   = inv != null ? inv.FindPropertyRelative("GridHeight").intValue : 0;
        bool hasGrid = gridW > 0 && gridH > 0;

        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(new GUIContent("처음 아이템", "씬에 놓으면 처음 방문 때 채움 (ID · 개수)"), EditorStyles.boldLabel);
        if (GUILayout.Button("ID 목록 새로고침", GUILayout.Width(110f))) Tools_HideoutFurnitureMaker.GetItemIds(true);
        EditorGUILayout.EndHorizontal();

        string[] ids = Tools_HideoutFurnitureMaker.GetItemIds();
        List<(string id, int count)> entries = ReadEntries(items);

        int    usedCells  = 0;
        string overflowId = null;
        bool   fitsNow    = !hasGrid || SimulateSpawn(entries, gridW, gridH, out usedCells, out overflowId);

        if (hasGrid)
        {
            int totalCells = gridW * gridH;
            EditorGUILayout.LabelField("사용 칸", $"{usedCells} / {totalCells}칸 ({gridW}×{gridH})", EditorStyles.miniLabel);
            if (!fitsNow)
                EditorGUILayout.HelpBox($"보관 칸이 부족합니다 ({overflowId}부터 들어가지 않음). 항목을 줄이거나 보관 칸을 늘려 주세요.", MessageType.Warning);
        }

        for (int i = 0; i < items.arraySize; i++)
        {
            SerializedProperty entry = items.GetArrayElementAtIndex(i);
            SerializedProperty id    = entry.FindPropertyRelative("ID");
            SerializedProperty count = entry.FindPropertyRelative("Count");

            string prevId    = id.stringValue;
            int    prevCount = Mathf.Max(1, count.intValue);
            string nextId    = prevId;

            EditorGUILayout.BeginHorizontal();
            int index = System.Array.IndexOf(ids, prevId);
            if (index >= 0 || string.IsNullOrEmpty(prevId))
            {
                int picked = EditorGUILayout.Popup(Mathf.Max(0, index), ids);
                if (ids.Length > 0) nextId = ids[picked];
            }
            else nextId = EditorGUILayout.TextField(prevId); // 목록에 없는 ID — 직접 고침

            int nextCount = Mathf.Max(1, EditorGUILayout.IntField(prevCount, GUILayout.Width(50f)));
            bool deleted  = GUILayout.Button("X", GUILayout.Width(22f));
            EditorGUILayout.EndHorizontal();

            if (deleted)
            {
                items.DeleteArrayElementAtIndex(i);
                entries.RemoveAt(i);
                i--;
                continue;
            }

            // ID 변경 시 칸 초과 검사 — 안 들어가면 원래 ID 유지
            if (nextId != prevId)
            {
                entries[i] = (nextId, prevCount);
                if (!hasGrid || SimulateSpawn(entries, gridW, gridH, out _, out _)) id.stringValue = nextId;
                else
                {
                    entries[i] = (prevId, prevCount);
                    Debug.LogWarning($"[Interactable_HideoutEditor] 보관 칸 부족 — '{nextId}'로 변경할 수 없습니다.");
                }
            }

            // 개수 증가 시 칸 초과 검사 — 들어갈 수 있는 최대 개수로 제한 (줄이는 것은 항상 허용)
            if (nextCount != prevCount)
            {
                if (!hasGrid || nextCount < prevCount)
                {
                    count.intValue = nextCount;
                    entries[i] = (id.stringValue, nextCount);
                }
                else
                {
                    int allowed = FindMaxFittingCount(entries, i, prevCount, nextCount, gridW, gridH);
                    if (allowed < nextCount)
                        Debug.LogWarning($"[Interactable_HideoutEditor] 보관 칸 부족 — '{id.stringValue}' 최대 {allowed}개까지 넣을 수 있습니다.");
                    count.intValue = allowed;
                    entries[i] = (id.stringValue, allowed);
                }
            }
        }

        // 추가 버튼 — 현재 초과 상태이거나 빈 칸이 전혀 없으면 비활성화
        bool canAdd = !hasGrid || (fitsNow && usedCells < gridW * gridH);
        using (new EditorGUI.DisabledScope(!canAdd))
        {
            string addLabel = canAdd ? "아이템 추가" : "아이템 추가 (보관 칸 부족)";
            if (GUILayout.Button(addLabel))
            {
                string pickId = hasGrid ? FindFirstFittingId(entries, ids, gridW, gridH) : (ids.Length > 0 ? ids[0] : "");
                if (pickId == null)
                    Debug.LogWarning("[Interactable_HideoutEditor] 보관 칸에 더 이상 들어갈 아이템이 없습니다.");
                else
                {
                    items.arraySize++;
                    SerializedProperty added = items.GetArrayElementAtIndex(items.arraySize - 1);
                    added.FindPropertyRelative("ID").stringValue = pickId;
                    added.FindPropertyRelative("Count").intValue = 1;
                }
            }
        }
    }

    // SpawnItems 프로퍼티를 리스트로 복사
    private static List<(string id, int count)> ReadEntries(SerializedProperty items)
    {
        List<(string, int)> list = new List<(string, int)>(items.arraySize);
        for (int i = 0; i < items.arraySize; i++)
        {
            SerializedProperty e = items.GetArrayElementAtIndex(i);
            list.Add((e.FindPropertyRelative("ID").stringValue, Mathf.Max(1, e.FindPropertyRelative("Count").intValue)));
        }
        return list;
    }

    // 실제 BoxStorage.Spawn · InventoryData.TryAddItem 규칙 그대로 2D 칸 배치 시뮬레이션 (스택 합치기 · 회전 포함)
    private static bool SimulateSpawn(List<(string id, int count)> entries, int gridW, int gridH, out int usedCells, out string overflowId)
    {
        usedCells  = 0;
        overflowId = null;
        if (gridW <= 0 || gridH <= 0) return false;

        bool[,] occupied = new bool[gridW, gridH];
        List<(string id, int amount, int maxStack)> stacks = new List<(string, int, int)>();

        for (int idx = 0; idx < entries.Count; idx++)
        {
            string id = entries[idx].id;
            int remain = entries[idx].count;
            Tools_HideoutFurnitureMaker.TryGetItemSlotInfo(id, out int sx, out int sy, out int maxStack);

            while (remain > 0)
            {
                int chunk = Mathf.Min(remain, maxStack);

                // 기존 스택에 먼저 겹치기
                for (int s = 0; s < stacks.Count && chunk > 0; s++)
                {
                    if (stacks[s].id != id || stacks[s].amount >= stacks[s].maxStack) continue;
                    int add = Mathf.Min(stacks[s].maxStack - stacks[s].amount, chunk);
                    stacks[s] = (stacks[s].id, stacks[s].amount + add, stacks[s].maxStack);
                    chunk  -= add;
                    remain -= add;
                }
                if (chunk <= 0) continue;

                // 남은 수량을 빈 자리에 배치 (원래 방향 → 안 되면 90도 회전)
                if (!TryPlaceInGrid(occupied, gridW, gridH, sx, sy) && (sx == sy || !TryPlaceInGrid(occupied, gridW, gridH, sy, sx)))
                {
                    overflowId = id;
                    return false;
                }

                usedCells += sx * sy;
                stacks.Add((id, chunk, maxStack));
                remain -= chunk;
            }
        }
        return true;
    }

    private static bool TryPlaceInGrid(bool[,] occupied, int gridW, int gridH, int sx, int sy)
    {
        if (sx > gridW || sy > gridH) return false;
        for (int y = 0; y <= gridH - sy; y++)
        {
            for (int x = 0; x <= gridW - sx; x++)
            {
                bool free = true;
                for (int dy = 0; dy < sy && free; dy++)
                    for (int dx = 0; dx < sx && free; dx++)
                        if (occupied[x + dx, y + dy]) free = false;

                if (!free) continue;
                for (int dy = 0; dy < sy; dy++)
                    for (int dx = 0; dx < sx; dx++)
                        occupied[x + dx, y + dy] = true;
                return true;
            }
        }
        return false;
    }

    // 이진 탐색으로 index 항목이 들어갈 수 있는 최대 개수(prevCount ~ targetCount) 계산
    private static int FindMaxFittingCount(List<(string id, int count)> entries, int index, int prevCount, int targetCount, int gridW, int gridH)
    {
        string id = entries[index].id;
        entries[index] = (id, targetCount);
        if (SimulateSpawn(entries, gridW, gridH, out _, out _)) return targetCount;

        int lo = prevCount, hi = targetCount - 1, best = prevCount;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            entries[index] = (id, mid);
            if (SimulateSpawn(entries, gridW, gridH, out _, out _)) { best = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        entries[index] = (id, best);
        return best;
    }

    // 남은 공간에 들어갈 수 있는 첫 번째 아이템 ID 찾기 (없으면 null)
    private static string FindFirstFittingId(List<(string id, int count)> entries, string[] ids, int gridW, int gridH)
    {
        if (ids.Length == 0) return "";
        for (int i = 0; i < ids.Length; i++)
        {
            entries.Add((ids[i], 1));
            bool ok = SimulateSpawn(entries, gridW, gridH, out _, out _);
            entries.RemoveAt(entries.Count - 1);
            if (ok) return ids[i];
        }
        return null;
    }


    #region 프리팹 모드

    // 지금 프리팹 모드에서 연 프리팹의 루트인지
    private bool IsPrefabStageRoot()
    {
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        return stage != null && targets.Length == 1 && ((Component)target).gameObject == stage.prefabContentsRoot;
    }

    #endregion
}
