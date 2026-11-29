using UnityEngine;

// 출격 문 상호작용 — 어드민이면 출격 지도 열기, 일반이면 확인 창 후 바로 필드로 출격
public class Interactable_Deploy : Interactable
{
    public override void Interact()
    {
        if (Mgr_Game.Inst.IsAdmin) Mgr_PlayerController.Inst.OpenDeployMap();
        else                       Mgr_PlayerController.Inst.RequestDeployDirect(EScene.Field);
    }
}
