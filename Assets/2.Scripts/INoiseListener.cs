using UnityEngine;

// 소음을 듣는 대상 — Mgr_Noise가 사거리 안 · 경로가 닿는 대상에게 전달 (좀비 · 소음 테스트 원기둥)
public interface INoiseListener
{
    // position : 소리 난 곳 · intensity : 거리에 따라 줄어든 세기 · distance : NavMesh 경로 거리 (m)
    void OnNoiseDetected(Vector3 position, float intensity, float distance);
}
