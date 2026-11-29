using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct FItemEntry
{
    public string ID;  // 아이템 ID
    public int Count;  // 개수 (스택 수량)
}

// 필드 상자 — 씬에 배치, 첫 방문 때 SpawnItems로 채움 · 칸 자동 확장 · BoxId 자동 입력
public class Interactable_Box_Field : Interactable_Box
{
    protected override bool CanExpandGrid => true; // 칸이 모자라면 늘림




    #region BoxId 발급

#if UNITY_EDITOR
    // BoxId 자동 입력 — 에디터에서 바뀔 때마다 확인
    private void OnValidate()
    {
        SetBoxId();
    }
#endif

    // BoxId 정하기 — 씬 파일 안의 오브젝트 번호 사용 (복사하면 새 번호, 에디터 전용)
    protected override void SetBoxId()
    {
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // 프리팹 원본은 제외
        if (!gameObject.scene.IsValid()) return;                         // 씬에 없음

        UnityEditor.GlobalObjectId gid = UnityEditor.GlobalObjectId.GetGlobalObjectIdSlow(this);
        if (gid.targetObjectId == 0) return; // 한 번도 저장 안 된 새 씬

        // 프리팹 인스턴스는 인스턴스 번호까지 붙임 (같은 프리팹끼리 겹치지 않게)
        string id = gid.targetPrefabId == 0 ? $"Box_{gid.targetObjectId}" : $"Box_{gid.targetPrefabId}_{gid.targetObjectId}";
        if (BoxId == id) return;

        BoxId = id;
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this); // 프리팹 인스턴스면 덮어쓴 값으로 기록 (안 하면 씬에 안 남음)
        UnityEditor.EditorUtility.SetDirty(this); // 씬 변경 표시 — 저장해야 반영
#endif
    }

    #endregion
}
