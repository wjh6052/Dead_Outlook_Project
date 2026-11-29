using UnityEngine;

// 은신처 고정 물건 — 설치 그리드 칸을 차지 (해체 · 이동 불가), 칸 맞춤은 에디터에서 (HideoutGridObjectEditor · Tools_HideoutGrid)
public class HideoutGridObject : MonoBehaviour, IHideoutObj
{
    [field: Tooltip("차지하는 칸 수 — 회전 0 기준 (x = X 방향, y = Z 방향)")]
    [field: SerializeField] public Vector2Int GridSize { get; private set; } = Vector2Int.one;
    [field: Tooltip("영역 시작 칸 (그리드 칸 번호) — 칸에 맞출 때 자동 기록")]
    [field: SerializeField] public Vector2Int GridCell { get; private set; }
    [field: Tooltip("회전 단계 (0~3, Y축 90도씩) — 칸에 맞출 때 자동 기록")]
    [field: SerializeField] public int GridRotation { get; private set; }

    public Vector2Int RotatedSize => GridRotation % 2 == 1 ? new Vector2Int(GridSize.y, GridSize.x) : GridSize; // 회전에 맞춘 칸 수 (90 · 270도면 X · Z 바꿈)
}
