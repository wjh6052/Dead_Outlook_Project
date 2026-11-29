using System.Collections.Generic;
using UnityEngine;

public class EquipItem_Weapon_Melee : EquipItem_Weapon
{
    private bool IsHitBoxOn = false; // 히트박스 활성 여부

    public override void InitEquip(Item item, GameObject owner)
    {
        base.InitEquip(item, owner);
        OnCollider(false); // 초기 상태는 히트박스 비활성
    }

    private HashSet<Collider> HitTargets = new(); // 이번 스윙에서 이미 피격된 대상 — 중복 피격 방지

    // isOn true: 히트박스 활성화 + 피격 목록 초기화 / false: 히트박스 비활성화
    public void OnCollider(bool isOn)
    {
        IsHitBoxOn = isOn;
        if (isOn) HitTargets.Clear();
        // 지금 안 씀 — 무기 소리 넣을 때 되살림
        // if (isOn && WeaponData is Item_Weapon_Melee melee) Mgr_Sound.Inst.PlayWeapon(EWeaponSoundType.Swing, melee.WeaponMeleeType, transform.position); // 휘두르기 소리
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsHitBoxOn) return;                              // 히트박스 비활성 상태면 무시
        if (other.transform.IsChildOf(Owner.transform)) return; // 오너 자신은 무시
        if (HitTargets.Contains(other)) return;               // 이번 스윙에서 이미 피격된 대상이면 무시

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable == null) return;

        HitTargets.Add(other);
        Character_Player player = Owner.GetComponent<Character_Player>();
        float power = player != null ? player.AttackPower : 1f; // 플레이어 공격력 배율 (플레이어가 아니면 1)
        damageable.TakeDamage(WeaponData.Damage * power, gameObject, Owner);
        // 지금 안 씀 — 무기 소리 넣을 때 되살림
        // if (WeaponData is Item_Weapon_Melee melee) Mgr_Sound.Inst.PlayWeapon(EWeaponSoundType.Hit, melee.WeaponMeleeType, transform.position); // 살 타격 소리
    }
}
