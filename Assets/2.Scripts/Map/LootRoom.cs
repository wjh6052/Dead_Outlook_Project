using UnityEngine;

// 파밍 방 — 방 오브젝트(방 N)에 붙여 방 종류 지정, 자식 상자 · 바닥 지점은 이 종류로 파밍 목록을 고름
public class LootRoom : MonoBehaviour
{
    [field: Tooltip("방 종류 — 파밍 분배 시트의 방 종류 (자식 상자의 상자 종류와 함께 목록을 고름)")]
    [field: SerializeField] public ELootRoom RoomType { get; private set; } = ELootRoom.All;
}
