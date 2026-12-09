using UnityEngine;

// 은신처 가구 — 제작할 물건 (레시피 시트 A열 {이름} · 프리팹 PF_H_{종류}_{이름} · 저장값, 숫자로 저장되니 순서 유지 · 새 것은 맨 끝에)
public enum EHideoutBoxType
{
    Shelf,   // 선반 (일반 창고)
    Fridge,  // 냉장고
    Bed,         // 침대 (잠자리, 칸 없음)
    SleepingBag, // 침낭 (잠자리, 칸 없음)
    OfficeDesk,    // 사무실 책상
    OfficeChair,   // 사무실 의자
    Printer,       // 프린터기
    Bookshelf,     // 문 달린 책장
    OfficeCabinet, // 사무실 보조장
    Locker,        // 개인 수납함
    Partition,     // 사무실 파티션 (칸 사이)
    Whiteboard,    // 이동식 화이트보드
    WaterPurifier, // 정수기 (빈 물병 채우기)
}

// 은신처 가구 카테고리 — 가구 메이커 분류 · 루트 컴포넌트 결정 (박스 = _Box/_Box_Fridge, 가구 · 가벽 = _Furniture, 침구류 = _Bed — 보관 칸은 박스만)
public enum EHideoutCategory
{
    Box,       // 박스 (일반 박스 · 냉장고)
    Furniture, // 가구
    Bedding,   // 침구류
    Wall,      // 가벽 (칸 사이 배치)
}

// 박스 세부 종류 — 가구 메이커에서 박스를 고를 때 루트 컴포넌트 결정
public enum EHideoutBoxKind
{
    Normal, // 일반 박스
    Fridge, // 냉장고
}

// 은신처 가구 공통 부모 — 종류 · 카테고리 · 설치 그리드 칸 · 은신처 ID(GUID), 설치 · 이동 · 불러오기 (보관 칸은 Interactable_Hideout_Box)
public abstract class Interactable_Hideout : Interactable, IHideoutObj
{
    [field: Header("은신처 가구")]
    [field: Tooltip("제작할 물건 — 레시피 시트 A열 이름 · 프리팹 PF_H_{종류}_{이름}")]
    [field: SerializeField] public EHideoutBoxType BoxType { get; private set; } // 상자 종류

    [field: Tooltip("카테고리 — 박스 · 냉장고 (보관 칸) · 가구 · 침구류 (가구 메이커 분류)")]
    [field: SerializeField] public EHideoutCategory Category { get; private set; } // 카테고리

    [field: Tooltip("설치 그리드에서 차지하는 칸 수 (X · Z)")]
    [field: SerializeField] public Vector2Int GridSize { get; private set; } = Vector2Int.one; // 차지하는 칸 수

    [field: Tooltip("칸 사이(경계선)에 놓기 — 칸을 차지하지 않고 1m 선 하나 (파티션), 칸 수는 무시")]
    [field: SerializeField] public bool IsEdge { get; private set; } // 칸 사이 배치

    [field: Tooltip("은신처 저장용 ID — 설치할 때 GUID 발급 (확인용)")]
    [field: SerializeField] public string BoxId { get; private set; } // 은신처 ID (저장 파일의 BoxId)

    public Vector2Int GridCell     { get; private set; } // 설치 그리드 영역 시작 칸
    public int        GridRotation { get; private set; } // 회전 단계 (0~3, 1단계 = 90도)

    public virtual bool HasItems => false; // 안에 아이템이 있는지 — 해체 막기 (보관 칸 있는 가구만)





    #region 로드

    // 저장된 내용으로 은신처 가구 채우기 — 저장된 BoxId 유지 후 칸 · 내용 불러오기
    public void LoadHideoutBox(FHideoutBoxSave save)
    {
        BoxId        = save.BoxId; // 저장된 ID 그대로 (새로 발급 X)
        GridCell     = save.GridCell;
        GridRotation = save.GridRotation;
        LoadContents(save); // 보관 칸 (자식)
    }

    // 저장된 내용 불러오기 — 보관 칸 있는 가구가 구현
    protected virtual void LoadContents(FHideoutBoxSave save) { }

    // 처음 아이템 채우기 — 씬에 놓인 가구의 첫 방문 (보관 칸 있는 가구가 구현)
    public virtual void SpawnBoxItems() { }

    #endregion




    #region BoxId 발급

    // BoxId 발급 — 설치할 때 한 번 호출 (GUID, 이후 저장 파일의 값 유지)
    private void SetBoxId()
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

        if (IsEdge) // 칸 사이 — GridSize.x칸 길이 선 (X 방향)
        {
            float halfLen = Mathf.Max(1, GridSize.x) * cell * 0.5f;
            Gizmos.DrawLine(new Vector3(-halfLen, 0f, 0f), new Vector3(halfLen, 0f, 0f));
            DrawFrontArrow(cell * 0.8f);
            Gizmos.matrix = Matrix4x4.identity;
            return;
        }

        Vector3 corner = new Vector3(-GridSize.x, 0f, -GridSize.y) * (cell * 0.5f); // 영역 모서리 (가운데 기준)
        Color halfColor = new Color(0.4f, 1f, 0.5f, 0.45f); // 0.5m 단위 보조선 (연초록)

        // Z 방향 선 (가로 칸 경계 — 외곽 · 1m 단위 노랑, 0.5m 보조선 연초록)
        for (int x = 0; x <= GridSize.x; x++)
        {
            Gizmos.color = (x == 0 || x == GridSize.x || x % 2 == 0) ? Color.yellow : halfColor;
            Gizmos.DrawLine(corner + new Vector3(x * cell, 0f, 0f), corner + new Vector3(x * cell, 0f, GridSize.y * cell));
        }

        // X 방향 선 (세로 칸 경계 — 외곽 · 1m 단위 노랑, 0.5m 보조선 연초록)
        for (int z = 0; z <= GridSize.y; z++)
        {
            Gizmos.color = (z == 0 || z == GridSize.y || z % 2 == 0) ? Color.yellow : halfColor;
            Gizmos.DrawLine(corner + new Vector3(0f, 0f, z * cell), corner + new Vector3(GridSize.x * cell, 0f, z * cell));
        }

        DrawFrontArrow(GridSize.y * cell * 0.5f + cell * 0.3f); // 칸 앞 가장자리보다 조금 더
        Gizmos.matrix = Matrix4x4.identity;
    }

    // 정면(+Z, 회전 0일 때 앞) 화살표 — 가운데에서 length만큼, 하늘색 (Gizmos.matrix 기준)
    private static void DrawFrontArrow(float length)
    {
        const float head = 0.15f; // 화살촉 크기 (m)
        Vector3 tip = new Vector3(0f, 0f, length);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(Vector3.zero, tip);
        Gizmos.DrawLine(tip, tip + new Vector3(-head, 0f, -head));
        Gizmos.DrawLine(tip, tip + new Vector3( head, 0f, -head));
    }
#endif
}
