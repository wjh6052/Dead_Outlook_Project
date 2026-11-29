using UnityEngine;

// 은신처 일반 가구 — 보관 칸 · 상호작용 없는 가구 (책상 · 의자 · 프린터 · 파티션 등), 설치 · 이동 · 해체만
public class Interactable_Hideout_Furniture : Interactable_Hideout
{
    public override bool CanInteract => false; // F 안내 · 상호작용 없음
}
