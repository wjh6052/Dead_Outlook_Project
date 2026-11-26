using UnityEngine;

// 출격 문 상호작용 — 출격 지도 열기 (갈 곳은 지도의 출격지 버튼 UI_WorldMapBtn이 정함)
public class Interactable_Deploy : Interactable
{
    public override void Interact()
    {
        Mgr_PlayerController.Inst.OpenDeployMap();
    }
}
