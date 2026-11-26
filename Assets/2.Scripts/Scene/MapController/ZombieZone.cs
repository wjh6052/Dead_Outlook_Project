using UnityEngine;

// 좀비 구역 — 트리거 박스 범위 · 마리 수 · 저장용 ID
[RequireComponent(typeof(BoxCollider))]
public class ZombieZone : MonoBehaviour
{
    [field: Tooltip("구역 저장용 ID — 추가할 때 자동 발급")]
    [field: SerializeField] public string ZoneId { get; private set; } // 구역 ID

    [field: Tooltip("이 구역의 좀비 마리 수")]
    [field: SerializeField, Min(0)] public int ZombieCount { get; private set; } // 마리 수



    private void Awake()
    {
        GetComponent<BoxCollider>().enabled = false; // 범위 지정 전용 — 플레이 중 물리 판정 제외
    }
}
