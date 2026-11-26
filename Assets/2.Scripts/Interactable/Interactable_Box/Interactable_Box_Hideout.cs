using UnityEngine;

// 은신처 상자 종류
public enum EHideoutBoxType
{
    Storage, // 일반 창고
    Fridge,  // 냉장고
}

// 은신처 상자 — 플레이어가 설치, 칸 고정 · 설치할 때 BoxId(GUID) 발급
public class Interactable_Box_Hideout : Interactable_Box, IHideoutObj
{
    [field: Header("은신처 상자")]
    [field: Tooltip("은신처 상자 종류 (일반 창고 · 냉장고)")]
    [field: SerializeField] public EHideoutBoxType BoxType { get; private set; } // 상자 종류

    [field: Tooltip("설치 그리드에서 차지하는 칸 수 (X · Z)")]
    [field: SerializeField] public Vector2Int GridSize { get; private set; } = Vector2Int.one; // 차지하는 칸 수

    public Vector2Int GridCell     { get; private set; } // 설치 그리드 영역 시작 칸
    public int        GridRotation { get; private set; } // 회전 단계 (0~3, 1단계 = 90도)





    #region 로드

    // 저장된 내용으로 은신처 상자 채우기 — 저장된 BoxId 유지 후 칸 · 아이템 불러오기
    public void LoadHideoutBox(FHideoutBoxSave save)
    {
        BoxId        = save.BoxId; // 저장된 ID 그대로 (새로 발급 X)
        GridCell     = save.GridCell;
        GridRotation = save.GridRotation;
        LoadBoxItems(save); // 칸 크기 · 아이템 (부모)
    }

    #endregion




    #region BoxId 발급

    // BoxId 발급 — 설치할 때 한 번 호출 (GUID, 이후 저장 파일의 값 유지)
    protected override void SetBoxId()
    {
        BoxId = System.Guid.NewGuid().ToString();
    }

    // 설치됐을 때 — 칸 · 회전 기억 후 새 BoxId 발급 (MapController_Hideout/PlaceBox에서 호출)
    public void OnInstalled(Vector2Int cell, int rotation)
    {
        GridCell     = cell;
        GridRotation = rotation;
        SetBoxId();
    }

    #endregion




    #region 이동

    // 옮겨졌을 때 — 칸 · 회전만 바꿈, BoxId 유지 (MapController_Hideout/MoveBox에서 호출)
    public void OnMoved(Vector2Int cell, int rotation)
    {
        GridCell     = cell;
        GridRotation = rotation;
    }

    #endregion



#if UNITY_EDITOR
    // 씬 뷰에 차지할 칸 표시 — 기준점 아래 y = 0, 가운데 기준 · Y축 회전 따라감
    private void OnDrawGizmos()
    {
        float cell = MapController_Hideout.CellSize;
        Vector3 center = new Vector3(transform.position.x, 0.02f, transform.position.z); // 바닥과 겹쳐 깜빡이지 않게 살짝 띄움
        Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Vector3.one);
        Gizmos.color  = Color.yellow;

        Vector3 corner = new Vector3(-GridSize.x, 0f, -GridSize.y) * (cell * 0.5f); // 영역 모서리 (가운데 기준)

        // Z 방향 선 (가로 칸 경계)
        for (int x = 0; x <= GridSize.x; x++)
            Gizmos.DrawLine(corner + new Vector3(x * cell, 0f, 0f), corner + new Vector3(x * cell, 0f, GridSize.y * cell));

        // X 방향 선 (세로 칸 경계)
        for (int z = 0; z <= GridSize.y; z++)
            Gizmos.DrawLine(corner + new Vector3(0f, 0f, z * cell), corner + new Vector3(GridSize.x * cell, 0f, z * cell));

        Gizmos.matrix = Matrix4x4.identity;
    }
#endif
}
