using UnityEngine;

// 바닥 재질 종류 — 발소리가 달라짐
public enum ESurfaceType
{
    Tile,   // 타일
    Stone,  // 돌
    Metal,  // 철판
    Carpet, // 카펫
}

// 바닥 재질 — 바닥 오브젝트(또는 부모)에 붙임, 자식 충돌체까지 적용 (없으면 Mgr_Sound 기본 재질)
public class FloorSurface : MonoBehaviour
{
    [field: Tooltip("이 바닥의 재질")]
    [field: SerializeField] public ESurfaceType Surface { get; private set; } = ESurfaceType.Tile;
}
