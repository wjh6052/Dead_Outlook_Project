using System.Collections;
using UnityEngine;

// 테스트용 가만히 있는 좀비
// - 감지 · 이동 · 추격 · 공격 없음 (피격 · 사망은 Character_Zombie 흐름 그대로)
public class AIZombieController_Dummy : AIZombieController
{
    [Header("테스트")]
    [Tooltip("죽고 나서 부활까지 시간 (초) — 0이면 부활 안 함, 처음 놓인 위치 · 방향으로 돌아감")]
    [SerializeField] private float ReviveDelay = 0f;

    public bool CanRevive => ReviveDelay > 0f; // 부활하는 시험 좀비 — 시체 저장 제외

    private Vector3    SpawnPosition; // 처음 놓인 위치 — 부활 위치
    private Quaternion SpawnRotation; // 처음 놓인 방향


    private void Start()
    {
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;
    }

    // 상태 갱신 없이 놓인 방향 그대로 서 있음
    protected override void Update()
    {
    }


    #region 사망
    // 사망 — 부활 시간이 있으면 부활 대기
    public override void OnDeath()
    {
        base.OnDeath();
        if (ReviveDelay > 0f) StartCoroutine(C_Revive());
    }

    // ReviveDelay초 뒤 처음 위치 · 방향으로 돌아가 부활
    private IEnumerator C_Revive()
    {
        yield return new WaitForSeconds(ReviveDelay);

        transform.SetPositionAndRotation(SpawnPosition, SpawnRotation);
        GetComponent<Character_Zombie>().Revive();
        OnRevive();
    }
    #endregion
}
