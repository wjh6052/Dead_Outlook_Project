using System.Collections;
using UnityEngine;

// 테스트용 가만히 있는 좀비
// - 감지 · 이동 · 추격 · 공격 없음 (피격 · 사망은 Character_Zombie 흐름 그대로)
public class AIZombieController_Dummy : AIZombieController
{
    [Header("테스트")]
    [Tooltip("켜면 시작하자마자 쓰러진 시체 (뒤지기 시험용)")]
    [SerializeField] private bool StartDead = false;
    [Tooltip("죽고 나서 부활까지 시간 (초) — 0이면 부활 안 함, 처음 놓인 위치 · 방향으로 돌아감")]
    [SerializeField] private float ReviveDelay = 0f;

    private Vector3    SpawnPosition; // 처음 놓인 위치 — 부활 위치
    private Quaternion SpawnRotation; // 처음 놓인 방향


    private void Start()
    {
        SpawnPosition = transform.position;
        SpawnRotation = transform.rotation;

        Character_Zombie zombie = GetComponent<Character_Zombie>();
        if (StartDead) zombie.TakeDamage(zombie.HP.Current, gameObject, gameObject); // 기존 사망 흐름으로 쓰러짐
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
