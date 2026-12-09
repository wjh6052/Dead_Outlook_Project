using UnityEngine;

// 좀비 목소리 — 경계 · 추격 · 잡기 · 물기 · 피격 · 사망 (클립은 Mgr_Sound, 지금은 모든 좀비 공통)
public class ZombieVoice : MonoBehaviour
{
    [Tooltip("경계 · 추격 소리의 최소 간격 (초) — 마지막 소리 뒤 이 시간 안이면 건너뜀")]
    [SerializeField] private float   MinInterval  = 2f;

    private Character_Zombie Zombie;               // 성별
    private float            LastVoiceTime = -99f; // 마지막으로 소리 낸 시각


    private void Awake()
    {
        Zombie = GetComponent<Character_Zombie>();
    }

    // 목소리 — 경계 · 추격은 최근에 소리 냈으면 건너뜀, 잡기 · 물기 · 피격 · 사망은 항상
    public void Play(EZombieVoiceType type)
    {
        if (Mgr_Game.Inst == null || Mgr_Game.Inst.GameState != EGameState.Play) return; // 로딩 중 (시작부터 시체인 더미 등) — 소리 없음

        bool isOptional = type == EZombieVoiceType.Idle || type == EZombieVoiceType.Alert || type == EZombieVoiceType.Chase;
        if (isOptional && Time.time - LastVoiceTime < MinInterval) return;

        LastVoiceTime = Time.time;
        Mgr_Sound.Inst.PlayZombie(type, transform.position); // 모든 좀비 공통 클립
        // 지금 안 씀 — 좀비 목소리 넣을 때 되살림
        // Mgr_Sound.Inst.PlayZombie(type, Zombie.Gender, Zombie.Age, transform.position);
    }
}
