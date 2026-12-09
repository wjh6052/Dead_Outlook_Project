using UnityEditor;
using UnityEngine;

// 필드 상자 콜라이더 표시 — 씬 뷰에서 선택하지 않아도 모든 Interactable_Box_Field의 BoxCollider를 그림 (에디터 전용)
public static class FieldBoxGizmoDrawer
{
    private static readonly Color FillColor = new Color(1f, 0.6f, 0.1f, 0.15f); // 안쪽 채움 (반투명 주황)
    private static readonly Color WireColor = new Color(1f, 0.6f, 0.1f, 0.9f);  // 테두리 선




    // 상자 콜라이더 그리기 — 상자 회전 · 콜라이더 중심 · 크기 그대로
    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected)]
    private static void DrawBoxCollider(Interactable_Box_Field box, GizmoType type)
    {
        BoxCollider col = null;
        foreach (BoxCollider c in box.GetComponentsInChildren<BoxCollider>(true))
            if (c.isTrigger) { col = c; break; } // 상호작용 범위 트리거 (가구 자체 충돌체 제외)
        if (col == null) return;

        Gizmos.matrix = col.transform.localToWorldMatrix;
        Gizmos.color  = FillColor;
        Gizmos.DrawCube(col.center, col.size);
        Gizmos.color  = WireColor;
        Gizmos.DrawWireCube(col.center, col.size);
        Gizmos.matrix = Matrix4x4.identity;
    }
}
