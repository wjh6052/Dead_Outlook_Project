using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

// 필드 맵 인스펙터 — 좀비 구역 리스트 추가 · 삭제
[CustomEditor(typeof(MapController_Field))]
public class MapController_FieldEditor : Editor
{
    private const string ZoneListField = "<ZombieZones>k__BackingField"; // 구역 리스트 변수
    private const string ZoneIdField   = "<ZoneId>k__BackingField";      // 구역 ID 변수
    private const string ZoneLayer     = "Ignore Raycast";               // 상호작용 레이캐스트 제외

    private static readonly Vector3 DefaultZoneSize = new Vector3(10f, 4f, 10f); // 새 구역 크기 (m)

    private SerializedProperty ZonesProp; // 구역 리스트
    private ReorderableList    ZoneList;  // 인스펙터 리스트



    private void OnEnable()
    {
        ZonesProp = serializedObject.FindProperty(ZoneListField);

        ZoneList = new ReorderableList(serializedObject, ZonesProp, true, true, true, true);
        ZoneList.drawHeaderCallback  = rect => EditorGUI.LabelField(rect, new GUIContent("좀비 구역", ZonesProp.tooltip));
        ZoneList.drawElementCallback = DrawZone;
        ZoneList.onAddCallback       = AddZone;
        ZoneList.onRemoveCallback    = RemoveZone;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, ZoneListField);

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            ZoneList.DoLayoutList();
        }
        serializedObject.ApplyModifiedProperties();
    }



    #region 구역 리스트

    // 리스트 한 줄 — 클릭하면 위치 표시, 더블클릭하면 선택 (값 변경은 무시)
    private void DrawZone(Rect rect, int index, bool isActive, bool isFocused)
    {
        rect.y     += 2f;
        rect.height = EditorGUIUtility.singleLineHeight;

        Object zone = ZonesProp.GetArrayElementAtIndex(index).objectReferenceValue;
        EditorGUI.ObjectField(rect, zone, typeof(ZombieZone), true);
    }

    // 구역 추가 — 자식 오브젝트 + 트리거 콜라이더 생성 후 선택
    private void AddZone(ReorderableList list)
    {
        MapController_Field map = (MapController_Field)target;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("좀비 구역 추가");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject zoneObj = new GameObject(GetNewZoneName(map), typeof(BoxCollider), typeof(ZombieZone));
        Undo.RegisterCreatedObjectUndo(zoneObj, "좀비 구역 추가");
        zoneObj.transform.SetParent(map.transform, false);
        zoneObj.transform.position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : map.transform.position; // 보고 있는 위치
        zoneObj.layer = LayerMask.NameToLayer(ZoneLayer);

        BoxCollider box = zoneObj.GetComponent<BoxCollider>();
        box.isTrigger = true;
        box.size      = DefaultZoneSize;

        SerializedObject zoneData = new SerializedObject(zoneObj.GetComponent<ZombieZone>());
        zoneData.FindProperty(ZoneIdField).stringValue = System.Guid.NewGuid().ToString();
        zoneData.ApplyModifiedPropertiesWithoutUndo();

        int index = ZonesProp.arraySize++;
        ZonesProp.GetArrayElementAtIndex(index).objectReferenceValue = zoneObj.GetComponent<ZombieZone>();
        serializedObject.ApplyModifiedProperties();
        list.index = index;

        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = zoneObj;
    }

    // 구역 삭제 — 리스트에서 빼고 자식 오브젝트도 삭제
    private void RemoveZone(ReorderableList list)
    {
        int index = list.index >= 0 && list.index < ZonesProp.arraySize ? list.index : ZonesProp.arraySize - 1;
        if (index < 0) return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("좀비 구역 삭제");
        int undoGroup = Undo.GetCurrentGroup();

        SerializedProperty element = ZonesProp.GetArrayElementAtIndex(index);
        ZombieZone zone = element.objectReferenceValue as ZombieZone;
        element.objectReferenceValue = null;
        ZonesProp.DeleteArrayElementAtIndex(index);
        serializedObject.ApplyModifiedProperties();
        if (zone != null) Undo.DestroyObjectImmediate(zone.gameObject);

        Undo.CollapseUndoOperations(undoGroup);
        list.index = Mathf.Min(index, ZonesProp.arraySize - 1);
    }

    // 새 구역 이름 — 비어 있는 가장 작은 번호
    private string GetNewZoneName(MapController_Field map)
    {
        for (int i = 1; ; i++)
        {
            string zoneName = $"ZombieZone_{i:00}";
            if (map.transform.Find(zoneName) == null) return zoneName;
        }
    }

    #endregion
}
