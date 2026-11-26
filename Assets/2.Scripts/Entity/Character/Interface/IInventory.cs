public interface IInventory
{
    EquipItem_Weapon CurrentWeapon  { get; } // 현재 손에 들고 있는 무기

    MeshComponent MeshComp          { get; } // 메쉬 소켓 참조

    void OnWeaponSlot(int slot);     // 무기 슬롯 선택 시 호출
    void WeaponSlotUpdate();         // 무기 슬롯 변경 시 호출
    void OnWeaponRemoved(EquipItem_Weapon weapon); // 무기 오브젝트 삭제 직전 호출
}
