using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 은신처 설치물 — 설치 그리드에서 차지하는 칸 수
public interface IHideoutObj
{
    Vector2Int GridSize { get; } // 차지하는 칸 수 (x = X 방향, y = Z 방향)
}

// 은신처 맵 컨트롤러
public class MapController_Hideout : MapController
{
    [field: Header("상자")]
    [field: Tooltip("이 맵의 은신처 상자 (확인용)")]
    [field: SerializeField] public List<Interactable_Box_Hideout> Boxes { get; private set; } = new List<Interactable_Box_Hideout>();


    private void Update()
    {
        UpdateGridView();     // 설치 그리드 표시 갱신
        UpdateBuildPreview(); // 설치 미리보기 갱신
        UpdateDemolishView(); // 해체 대상 표시 갱신
    }


    #region 준비

    // 준비 작업 (은신처 — 오브젝트 · 아이템 배치 등 추가 예정) — 결과를 onComplete로 전달
    public override IEnumerator C_SceneSetUp(System.Action<bool> onComplete)
    {
        bool success = true;
        InitGrid();                                             // 설치 그리드 칸 배열 만들기
        CreateGridView();                                       // 게임 화면용 그리드 표시 만들기
        yield return C_LoadMapData(result => success = result); // 맵 데이터 불러오기

        onComplete?.Invoke(success);
    }

    // 맵 데이터 불러오기 (은신처) — 드랍 아이템 + 은신처 상자, 결과를 onComplete로 전달
    protected override IEnumerator C_LoadMapData(System.Action<bool> onComplete)
    {
        // 1. 읽기 — 실패하면 알림 후 키 입력 시 이 맵 초기화 (처음 방문처럼)
        FHideoutMapSave save = Mgr_Save.Inst.LoadMapData(this, out string error);
        if (save == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 맵 데이터 불러오기 실패 — {error} (아무 키나 누르면 처음 상태로 시작)");
            // 이 맵의 저장 파일 삭제 — 실패하면 이유를 알림 후 키 입력 시 게임 종료
            if (!Mgr_Save.Inst.DeleteMapData(Map, out string deleteError))
            {
                yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 맵 데이터 초기화 실패 — {deleteError} (아무 키나 눌러 종료)");
                Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
                yield break;
            }
            save = new FHideoutMapSave { DropItems = new List<FDropItemSave>(), Boxes = new List<FHideoutBoxSave>() };
        }


        // 2. 드랍 아이템 생성
        FillDropItems(save.DropItems);


        // 3. 은신처 상자 — 저장된 종류 · 칸 · 회전으로 다시 생성
        Boxes.Clear();
        foreach (FHideoutBoxSave boxSave in save.Boxes)
        {
            Interactable_Box_Hideout prefab = Mgr_Hideout.Inst.GetBoxPrefab(boxSave.BoxType, out string prefabError);
            if (prefab == null)
            {
                yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 상자 불러오기 실패 — {prefabError} (아무 키나 눌러 종료)");
                Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료 (저장 파일은 그대로)
                yield break;
            }

            Interactable_Box_Hideout box = SpawnBox(prefab, boxSave.GridCell, boxSave.GridRotation); // 생성 · Boxes 추가 · 칸 차지
            box.LoadHideoutBox(boxSave); // BoxId · 칸 · 아이템
        }

        if (Boxes.Count != save.Boxes.Count)
            Debug.LogError($"[MapController_Hideout] {Map} 은신처 상자 누락 — 파일 {save.Boxes.Count}개 → 생성 {Boxes.Count}개");

        onComplete?.Invoke(true);
    }

    #endregion



    #region 맵 나감

    // 은신처 나감
    public override IEnumerator C_MapExit(System.Action<bool> onComplete)
    {
        //Debug.Log("[MapController_Hideout] 은신처 나감");
        bool success = true;
        yield return C_SaveMapData(result => success = result); // 맵 데이터 저장

        onComplete?.Invoke(success);
    }

    // 맵 데이터 저장 (은신처) — 드랍 아이템 + 은신처 상자, 결과를 onComplete로 전달
    protected override IEnumerator C_SaveMapData(System.Action<bool> onComplete)
    {
        // 드랍 아이템 + 은신처 상자 저장 — 실패하면 이유를 알림 후 키 입력 시 게임 종료
        if (!Mgr_Save.Inst.SaveMapData(this, out string error))
        {
            Mgr_Save.Inst.CancelSaveSet(); // 인벤토리까지 묶음 저장 취소
            yield return Mgr_Game.Inst.C_WaitAnyButton($"{Map} 맵 저장 실패 — {error} (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        onComplete?.Invoke(true);
    }

    #endregion



    #region 그리드 선

    #region 설치 그리드

    public const float CellSize = 1f; // 한 칸 크기 (m)

    [Header("설치 그리드")]
    [Tooltip("그리드 가운데 위치 — 칸 수가 바뀌어도 이 점 기준으로 양쪽으로 늘어남 (월드 좌표)")]
    [SerializeField] private Vector3 GridOrigin;
    [Tooltip("가로 칸 수 (X 방향)")]
    [SerializeField] private int GridCountX = 10;
    [Tooltip("세로 칸 수 (Z 방향)")]
    [SerializeField] private int GridCountZ = 10;
    [Tooltip("씬 뷰에 칸 선 표시")]
    [SerializeField] private bool ShowGridGizmo = true;

    // (0,0) 칸의 모서리 — 가운데에서 칸 수의 절반만큼 뺀 위치
    private Vector3 GridCorner => GridOrigin - new Vector3(GridCountX, 0f, GridCountZ) * (CellSize * 0.5f);

    private bool[,] GridUsed; // 칸별 점유 여부 (true = 차 있음)

    // 칸 배열 만들기 — 모든 칸 비움
    private void InitGrid()
    {
        GridUsed = new bool[GridCountX, GridCountZ];
    }

    // 월드 위치 → 칸 좌표 (y는 Z 방향)
    public Vector2Int WorldToCell(Vector3 pos)
    {
        int x = Mathf.FloorToInt((pos.x - GridCorner.x) / CellSize);
        int z = Mathf.FloorToInt((pos.z - GridCorner.z) / CellSize);
        return new Vector2Int(x, z);
    }

    // 그리드 안의 칸인지
    public bool IsInside(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < GridCountX && cell.y >= 0 && cell.y < GridCountZ;
    }

    // 영역(시작 칸 + 칸 수)의 칸이 전부 비어 있는지 — ignore 상자가 차지한 칸은 빈 칸으로 봄 (이동 중인 상자)
    public bool IsAreaFree(Vector2Int start, Vector2Int size, Interactable_Box_Hideout ignore = null)
    {
        for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
            {
                Vector2Int cell = new Vector2Int(start.x + x, start.y + z);
                if (GridUsed[cell.x, cell.y] && !IsBoxCell(ignore, cell)) return false;
            }
        return true;
    }

    private const float BlockCheckHeight = 2.5f;  // 설치 막기 검사 높이 (바닥 Y=0부터, m)
    private const float BlockCheckShrink = 0.01f; // 이웃 칸 경계에 닿은 것은 제외하도록 줄이는 양 (m)

    // 영역에 드랍 아이템 · 플레이어가 있는지 — 있으면 true + 이유
    public bool IsAreaBlocked(Vector2Int start, Vector2Int size, out string error)
    {
        error = "";
        Vector3 center = AreaToWorld(start, size) + Vector3.up * (BlockCheckHeight * 0.5f);
        Bounds  area   = new Bounds(center, new Vector3(size.x * CellSize - BlockCheckShrink * 2f, BlockCheckHeight, size.y * CellSize - BlockCheckShrink * 2f));

        // 드랍 아이템 — 콜라이더 범위 (없으면 위치)
        foreach (Interactable_Item item in DropItems)
        {
            if (item == null) continue; // 사라진 아이템
            Collider col = item.GetComponentInChildren<Collider>();
            bool inside = col != null ? area.Intersects(col.bounds) : area.Contains(item.transform.position);
            if (inside) { error = "아이템이 있어 설치할 수 없습니다"; return true; }
        }

        // 플레이어 — KCC 캡슐 범위
        CapsuleCollider capsule = Character_Player.Inst != null && Character_Player.Inst.Movement != null ? Character_Player.Inst.Movement.GetComponent<CapsuleCollider>() : null;
        if (capsule != null && area.Intersects(capsule.bounds)) { error = "플레이어가 있어 설치할 수 없습니다"; return true; }

        return false;
    }

    // 영역(시작 칸 + 칸 수) → 영역 가운데 월드 위치
    public Vector3 AreaToWorld(Vector2Int start, Vector2Int size)
    {
        return GridCorner + new Vector3((start.x + size.x * 0.5f) * CellSize, 0f, (start.y + size.y * 0.5f) * CellSize);
    }

    // 회전 단계에 맞춘 칸 수 — 90 · 270도면 X · Z 바꿈
    private Vector2Int RotatedSize(Vector2Int size, int rotation)
    {
        return rotation % 2 == 1 ? new Vector2Int(size.y, size.x) : size;
    }

    // 회전 단계에 맞춘 방향 — 프리팹 기본 방향에서 Y축으로 90도씩
    private Quaternion RotatedQuaternion(Interactable_Box_Hideout prefab, int rotation)
    {
        return Quaternion.Euler(0f, 90f * rotation, 0f) * prefab.transform.rotation;
    }

    // 설치할 상자의 칸 수 — 프리팹에서 바로 읽음 (해체면 대상 상자 크기, 둘 다 없으면 1×1), 90 · 270도면 X · Z 바꿈
    private Vector2Int BuildSize
    {
        get
        {
            if (Mgr_Hideout.Inst.BuildPrefab != null) return RotatedSize(Mgr_Hideout.Inst.BuildPrefab.GridSize, Mgr_Hideout.Inst.BuildRotation);
            if (DemolishTarget != null)               return RotatedSize(DemolishTarget.GridSize, DemolishTarget.GridRotation);
            return Vector2Int.one;
        }
    }

    // 칸을 차지한 상자 찾기 — 없으면 null
    private Interactable_Box_Hideout FindBoxAt(Vector2Int cell)
    {
        foreach (Interactable_Box_Hideout box in Boxes)
        {
            if (box == null) continue; // 사라진 상자

            if (IsBoxCell(box, cell)) return box;
        }
        return null;
    }

    // 상자가 차지한 칸인지 — 상자 없으면 false
    private bool IsBoxCell(Interactable_Box_Hideout box, Vector2Int cell)
    {
        if (box == null) return false;

        Vector2Int size = RotatedSize(box.GridSize, box.GridRotation);
        return cell.x >= box.GridCell.x && cell.x < box.GridCell.x + size.x
            && cell.y >= box.GridCell.y && cell.y < box.GridCell.y + size.y;
    }

    private Vector2Int? BuildTargetCell; // 설치 모드에서 상자가 차지할 영역 시작 칸 (없으면 null)
    private bool        BuildCanPlace;   // 바라보는 영역에 설치 가능한지 (겹침 없음)

    public Interactable_Box_Hideout DemolishTarget { get; private set; } // 해체 모드 · 이동 고르기에서 바라보는 상자 (없으면 null)

    // 플레이어가 바라보는 지점 받기 → 상자 가운데 기준 영역 시작 칸, 그리드 밖으로 나가면 안쪽으로 밀어 넣음 (null이면 비움)
    public void SetBuildLookPoint(Vector3? point)
    {
        BuildTargetCell = null;
        DemolishTarget  = null;
        if (Mgr_PlayerController.Inst.PlayState != EPlayState.Build) return; // 설치 모드가 아니면 비운 채로 끝
        if (!point.HasValue) return; // 설치 모드 끔 · 바닥 안 봄

        Vector2Int cell = WorldToCell(point.Value);
        if (!IsInside(cell)) return; // 바라보는 칸이 그리드 밖 → 표시 안 함

        // 해체 — 그 칸의 상자 영역 전체를 빨강으로 표시 (상자 없으면 표시 안 함), 이동 고르기는 초록
        bool isMove = Mgr_Hideout.Inst.BuildType == EBuildType.Move;
        if (Mgr_Hideout.Inst.BuildType == EBuildType.Demolish || (isMove && Mgr_Hideout.Inst.MoveBox == null))
        {
            DemolishTarget = FindBoxAt(cell);
            if (DemolishTarget == null) return;

            BuildTargetCell = DemolishTarget.GridCell;
            BuildCanPlace   = isMove; // 해체 대상은 항상 빨강
            return;
        }

        Vector2Int size = BuildSize;
        if (size.x > GridCountX || size.y > GridCountZ) return; // 상자가 그리드보다 큼

        // 가운데 기준 시작 칸 → 그리드 안으로 밀어 넣기
        Vector2Int start = cell - size / 2;
        start.x = Mathf.Clamp(start.x, 0, GridCountX - size.x);
        start.y = Mathf.Clamp(start.y, 0, GridCountZ - size.y);
        BuildTargetCell = start;
        BuildCanPlace   = IsAreaFree(start, size, Mgr_Hideout.Inst.MoveBox) && !IsAreaBlocked(start, size, out _); // 바닥 표시 · 미리보기 색에 사용 (이동 중인 상자 칸은 빈 칸)
    }

    // 상자 설치 — 바라보는 영역 가운데에 생성 · BoxId 발급 · 칸 차지, 영역 없으면 false (아이템 · 플레이어로 막히면 이유는 error로)
    public bool PlaceBox(Interactable_Box_Hideout prefab, int rotation, out string error)
    {
        error = "";
        if (!BuildTargetCell.HasValue || prefab == null) return false; // 바라보는 영역 없음

        Vector2Int start = BuildTargetCell.Value;
        Vector2Int size  = RotatedSize(prefab.GridSize, rotation);
        if (!IsAreaFree(start, size)) return false; // 이미 차 있는 칸과 겹침
        if (IsAreaBlocked(start, size, out error)) return false; // 드랍 아이템 · 플레이어가 있음

        // 미리보기와 같은 위치 · 방향으로 생성
        Interactable_Box_Hideout box = SpawnBox(prefab, start, rotation);
        box.OnInstalled(start, rotation); // 칸 · 회전 기억 + 새 BoxId
        return true;
    }

    // 상자 생성 — 칸 · 회전으로 위치 · 방향 계산, 은신처 씬 이동 · Boxes 추가 · 칸 차지 (설치 · 불러오기 공통)
    private Interactable_Box_Hideout SpawnBox(Interactable_Box_Hideout prefab, Vector2Int cell, int rotation)
    {
        Vector2Int size = RotatedSize(prefab.GridSize, rotation);

        Interactable_Box_Hideout box = Instantiate(prefab, AreaToWorld(cell, size), RotatedQuaternion(prefab, rotation));
        SceneManager.MoveGameObjectToScene(box.gameObject, gameObject.scene); // 은신처 씬으로 이동 (안 하면 활성 씬에 생김)
        Boxes.Add(box);

        // 영역이 그리드 밖 (그리드 칸 수를 줄인 경우 등) → 칸 차지 안 함
        if (!IsInside(cell) || !IsInside(cell + size - Vector2Int.one))
        {
            Debug.LogError($"[MapController_Hideout] {Map} 상자가 설치 그리드 밖 — {prefab.BoxType} 칸 {cell} 크기 {size}");
            return box;
        }

        // 영역 칸 차지
        for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
                GridUsed[cell.x + x, cell.y + z] = true;

        return box;
    }

    // 상자 해체 — 바라보는 빈 상자 삭제 · 칸 비움, 못 하면 false + 이유 (대상 없음은 이유 없음)
    public bool RemoveBox(out string error)
    {
        error = "";
        if (DemolishTarget == null) return false; // 바라보는 상자 없음
        if (DemolishTarget.BoxInventory.Items.Count > 0) { error = "상자 안에 아이템이 있어 해체할 수 없습니다"; return false; }

        Interactable_Box_Hideout box = DemolishTarget;
        RestoreDemolishBox(); // 칠한 색 되돌림 · 저장 목록 비움

        // 영역 칸 비움 — 그리드 밖이면 차지한 적 없으니 건너뜀
        Vector2Int size = RotatedSize(box.GridSize, box.GridRotation);
        if (IsInside(box.GridCell) && IsInside(box.GridCell + size - Vector2Int.one))
            for (int x = 0; x < size.x; x++)
                for (int z = 0; z < size.y; z++)
                    GridUsed[box.GridCell.x + x, box.GridCell.y + z] = false;

        Boxes.Remove(box);
        box.IsDisabled = true; // 삭제 전 상호작용 막기 (같은 프레임에 포커스 · [F] 표시 방지)
        Destroy(box.gameObject);
        DemolishTarget = null;
        return true;
    }

    // 상자 이동 — 바라보는 영역으로 옮김 · 원래 칸 비우고 새 칸 차지 (BoxId · 아이템 유지), 영역 없으면 false (막히면 이유는 error로)
    public bool MoveBox(Interactable_Box_Hideout box, int rotation, out string error)
    {
        error = "";
        if (!BuildTargetCell.HasValue || box == null) return false; // 바라보는 영역 없음

        Vector2Int start = BuildTargetCell.Value;
        Vector2Int size  = RotatedSize(box.GridSize, rotation);
        if (!IsAreaFree(start, size, box)) return false;         // 다른 상자와 겹침 (자기 칸은 빈 칸)
        if (IsAreaBlocked(start, size, out error)) return false; // 드랍 아이템 · 플레이어가 있음

        // 원래 칸 비움 — 그리드 밖이면 차지한 적 없으니 건너뜀
        Vector2Int oldSize = RotatedSize(box.GridSize, box.GridRotation);
        if (IsInside(box.GridCell) && IsInside(box.GridCell + oldSize - Vector2Int.one))
            for (int x = 0; x < oldSize.x; x++)
                for (int z = 0; z < oldSize.y; z++)
                    GridUsed[box.GridCell.x + x, box.GridCell.y + z] = false;

        // 새 칸 차지
        for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
                GridUsed[start.x + x, start.y + z] = true;

        // 위치 · 방향 — 지금 방향에서 회전 단계 차이만큼 더 돌림
        Quaternion rot = Quaternion.Euler(0f, 90f * (rotation - box.GridRotation), 0f) * box.transform.rotation;
        box.transform.SetPositionAndRotation(AreaToWorld(start, size), rot);
        box.OnMoved(start, rotation); // 칸 · 회전 기억 (BoxId 유지)
        return true;
    }

    #endregion



    #region 설치 그리드 표시

    private const float GridViewLift = 0.02f; // 바닥과 겹쳐 깜빡이지 않게 살짝 띄움 (m)

    // 게임 화면용 그리드 선 · 바라보는 칸 만들기 — 처음엔 꺼 둠
    private void CreateGridView()
    {
        if (GridLineMaterial == null || BuildTargetCanMaterial == null || BuildTargetCantMaterial == null)
        {
            Debug.LogWarning("[MapController_Hideout] 설치 그리드 표시 머티리얼 없음 — 게임 화면에 표시 안 함");
            return;
        }

        GridLineObj    = CreateMeshObject("BuildGrid_Lines",  CreateGridLineMesh(), GridLineMaterial);
        BuildTargetObj = CreateMeshObject("BuildGrid_Target", CreateCellQuadMesh(), BuildTargetCanMaterial);
    }

    // 설치 모드일 때만 표시 — 영역이 있으면 그 위치 · 크기로 맞춤
    private void UpdateGridView()
    {
        if (GridLineObj == null) return; // 머티리얼 없음 · 준비 전

        bool isBuild = Mgr_PlayerController.Inst != null && Mgr_PlayerController.Inst.PlayState == EPlayState.Build;
        GridLineObj.SetActive(isBuild);
        BuildTargetObj.SetActive(isBuild && BuildTargetCell.HasValue);

        if (BuildTargetObj.activeSelf)
        {
            Vector2Int size = BuildSize;
            BuildTargetObj.transform.position   = AreaToWorld(BuildTargetCell.Value, size) + Vector3.up * (GridViewLift * 2f); // 선보다 살짝 위
            BuildTargetObj.transform.localScale = new Vector3(size.x, 1f, size.y); // 1칸 사각형을 칸 수만큼 늘림
            BuildTargetObj.GetComponent<MeshRenderer>().sharedMaterial = BuildCanPlace ? BuildTargetCanMaterial : BuildTargetCantMaterial; // 설치 가능 초록 · 불가 빨강
        }
    }

    // 메쉬 오브젝트 만들기 — 은신처 씬에 생성 · 그림자 끔 · 콜라이더 없음 · 꺼 둠
    private GameObject CreateMeshObject(string objName, Mesh mesh, Material material)
    {
        GameObject obj = new GameObject(objName);
        SceneManager.MoveGameObjectToScene(obj, gameObject.scene); // 은신처 씬으로 이동 (나가면 같이 사라짐)

        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial    = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows    = false;

        obj.SetActive(false);
        return obj;
    }

    #endregion



    #region 게임 화면용 그리드

    [Header("게임 화면용 그리드")]
    [Tooltip("그리드 선 머티리얼 (URP Unlit)")]
    [SerializeField] private Material GridLineMaterial;

    private GameObject GridLineObj; // 그리드 선 오브젝트 (선 메쉬)

    // 그리드 선 메쉬 — 칸 경계마다 선 하나(점 2개), 월드 좌표
    private Mesh CreateGridLineMesh()
    {
        List<Vector3> vertices = new List<Vector3>();
        Vector3 start = GridCorner + Vector3.up * GridViewLift;

        // Z 방향 선 (가로 칸 경계)
        for (int x = 0; x <= GridCountX; x++)
        {
            vertices.Add(start + new Vector3(x * CellSize, 0f, 0f));
            vertices.Add(start + new Vector3(x * CellSize, 0f, GridCountZ * CellSize));
        }

        // X 방향 선 (세로 칸 경계)
        for (int z = 0; z <= GridCountZ; z++)
        {
            vertices.Add(start + new Vector3(0f, 0f, z * CellSize));
            vertices.Add(start + new Vector3(GridCountX * CellSize, 0f, z * CellSize));
        }

        int[] indices = new int[vertices.Count];
        for (int i = 0; i < indices.Length; i++) indices[i] = i; // 점 2개씩 선 하나

        Mesh mesh = new Mesh { name = "BuildGrid_Lines" };
        mesh.SetVertices(vertices);
        mesh.SetIndices(indices, MeshTopology.Lines, 0);
        return mesh;
    }

    #endregion



    #region 바라보는 칸

    [Header("바라보는 칸")]
    [Tooltip("설치 가능 — 바닥 칸 · 미리보기 머티리얼 (URP Unlit 반투명 초록)")]
    [SerializeField] private Material BuildTargetCanMaterial;
    [Tooltip("설치 불가 (겹침) — 바닥 칸 · 미리보기 머티리얼 (URP Unlit 반투명 빨강)")]
    [SerializeField] private Material BuildTargetCantMaterial;

    private GameObject BuildTargetObj; // 바라보는 칸 오브젝트 (사각형)

    // 칸 사각형 메쉬 — 가운데 기준 1칸 크기, 위를 향함
    private Mesh CreateCellQuadMesh()
    {
        float h = CellSize * 0.5f;

        Mesh mesh = new Mesh { name = "BuildGrid_Target" };
        mesh.vertices  = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; // 위에서 봤을 때 시계 방향 (앞면이 위)
        mesh.RecalculateNormals();
        return mesh;
    }

    #endregion



    #region 설치 미리보기

    private GameObject BuildPreviewObj; // 설치할 상자 미리보기 (설치 모드 아니면 null)
    private bool?      PreviewCanPlace; // 미리보기에 마지막으로 칠한 상태 (null = 아직 안 칠함)

    // 설치 모드일 때 프리팹 복사본을 영역 위에 표시 — 끝나면 삭제
    private void UpdateBuildPreview()
    {
        bool isBuild = Mgr_PlayerController.Inst != null && Mgr_PlayerController.Inst.PlayState == EPlayState.Build;
        Interactable_Box_Hideout prefab = Mgr_Hideout.Inst != null ? Mgr_Hideout.Inst.BuildPrefab : null;

        // 설치 모드 끝 · 설치할 상자 없음(해체) → 삭제
        if (!isBuild || prefab == null)
        {
            if (BuildPreviewObj != null) { Destroy(BuildPreviewObj); BuildPreviewObj = null; }
            return;
        }

        if (BuildPreviewObj == null)
        {
            BuildPreviewObj = CreateBuildPreview(prefab);
            PreviewCanPlace = null; // 새로 만들었으니 처음 한 번은 칠함
        }

        BuildPreviewObj.SetActive(BuildTargetCell.HasValue);
        if (BuildPreviewObj.activeSelf)
        {
            BuildPreviewObj.transform.position = AreaToWorld(BuildTargetCell.Value, BuildSize); // 영역 가운데 바닥
            BuildPreviewObj.transform.rotation = RotatedQuaternion(prefab, Mgr_Hideout.Inst.BuildRotation); // 프리팹 기본 방향에서 회전

            // 설치 가능 여부가 바뀔 때만 칠함 (매 프레임 배열 생성 방지)
            if (PreviewCanPlace != BuildCanPlace)
            {
                SetAllMaterial(BuildPreviewObj, BuildCanPlace ? BuildTargetCanMaterial : BuildTargetCantMaterial);
                PreviewCanPlace = BuildCanPlace;
            }
        }
    }

    // 오브젝트(미리보기 · 해체 대상)의 모든 렌더러 머티리얼을 하나로 바꿈 — 머티리얼 없으면 원래 모습 유지
    private void SetAllMaterial(GameObject target, Material material)
    {
        if (material == null) return;

        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = material;
            r.sharedMaterials = mats;
        }
    }

    // 프리팹 복사본 만들기 — 은신처 씬에 생성 · 콜라이더 끔
    private GameObject CreateBuildPreview(Interactable_Box_Hideout prefab)
    {
        Interactable_Box_Hideout preview = Instantiate(prefab);
        preview.name = "BuildPreview";
        SceneManager.MoveGameObjectToScene(preview.gameObject, gameObject.scene); // 은신처 씬으로 이동 (나가면 같이 사라짐)

        foreach (Collider col in preview.GetComponentsInChildren<Collider>())
            col.enabled = false; // 플레이어가 밀리거나 막히지 않게

        return preview.gameObject;
    }

    #endregion



    #region 해체 표시

    private Interactable_Box_Hideout         DemolishShownBox;                                                    // 지금 빨갛게 칠해 둔 상자 (없으면 null)
    private Dictionary<Renderer, Material[]> DemolishOriginalMaterials = new Dictionary<Renderer, Material[]>(); // 칠하기 전 원래 머티리얼

    // 해체 대상이 바뀔 때만 — 이전 상자는 되돌리고 새 상자는 원래 머티리얼 저장 후 빨강으로 칠함
    private void UpdateDemolishView()
    {
        if (DemolishTarget == DemolishShownBox) return; // 그대로

        RestoreDemolishBox(); // 이전 상자 되돌리기

        if (DemolishTarget == null) return; // 대상 없음 · 해체 모드 끔

        foreach (Renderer r in DemolishTarget.GetComponentsInChildren<Renderer>())
            DemolishOriginalMaterials[r] = r.sharedMaterials;

        bool isMove = Mgr_Hideout.Inst.BuildType == EBuildType.Move;
        SetAllMaterial(DemolishTarget.gameObject, isMove ? BuildTargetCanMaterial : BuildTargetCantMaterial); // 해체 빨강 · 이동 고르기 초록
        DemolishShownBox = DemolishTarget;
    }

    // 칠해 둔 상자를 원래 머티리얼로 되돌림 · 저장 목록 비움
    private void RestoreDemolishBox()
    {
        foreach (KeyValuePair<Renderer, Material[]> pair in DemolishOriginalMaterials)
            if (pair.Key != null) pair.Key.sharedMaterials = pair.Value; // 이미 사라진 렌더러는 건너뜀

        DemolishOriginalMaterials.Clear();
        DemolishShownBox = null;
    }

    #endregion

    #endregion


#if UNITY_EDITOR
    private const float GridGizmoLift = 0.02f; // 바닥과 겹쳐 깜빡이지 않게 살짝 띄움 (m)

    // 씬 뷰에 스폰 기즈모(부모) + 칸 선 표시
    protected override void OnDrawGizmos()
    {
        base.OnDrawGizmos(); // 부모 스폰 기즈모

        // 설치 모드 — 바라보는 칸 표시 (상자 크기만큼)
        if (BuildTargetCell.HasValue && Mgr_Hideout.Inst != null)
        {
            Gizmos.color = Color.green;
            Vector2Int size = BuildSize;
            Vector3 center = AreaToWorld(BuildTargetCell.Value, size) + Vector3.up * 0.05f; // 바닥 위로 살짝
            Gizmos.DrawWireCube(center, new Vector3(size.x * CellSize, 0.01f, size.y * CellSize));
        }

        if (!ShowGridGizmo) return; // 표시 꺼짐

        Vector3 start = GridCorner + Vector3.up * GridGizmoLift;
        UnityEditor.Handles.color = Color.cyan;

        // Z 방향 선 (가로 칸 경계)
        for (int x = 0; x <= GridCountX; x++)
            UnityEditor.Handles.DrawLine(start + new Vector3(x * CellSize, 0f, 0f), start + new Vector3(x * CellSize, 0f, GridCountZ * CellSize));

        // X 방향 선 (세로 칸 경계)
        for (int z = 0; z <= GridCountZ; z++)
            UnityEditor.Handles.DrawLine(start + new Vector3(0f, 0f, z * CellSize), start + new Vector3(GridCountX * CellSize, 0f, z * CellSize));
    }
#endif
}
