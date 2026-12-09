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
        if (isOn && WeaponData is Item_Weapon_Melee melee) Mgr_Sound.Inst.PlayWeapon(EWeaponSoundType.Swing, melee.WeaponMeleeType, transform.position); // 휘두르기 소리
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
        bool isCorpse = damageable is Character_Zombie zombie && zombie.HP.IsEmpty; // 시체를 맞힘 — 닳지 않음
        damageable.TakeDamage(WeaponData.CurrentDamage * power, gameObject, Owner); // 다 닳은 무기는 10%
        if (player != null && !isCorpse) WeaponData.WearOnHit(); // 공격 성공 — 내구도 감소
        if (WeaponData is Item_Weapon_Melee melee) Mgr_Sound.Inst.PlayWeaponHit(melee.HitSoundType, transform.position); // 살 타격 소리
        if (damageable is Character_Zombie target) PlayBloodImpact(target); // 피 임팩트
    }

    // 피 임팩트 — 무기가 닿은 몸 표면에서 공격자 쪽으로 (OnTriggerEnter · Character_Player.OnAssassinateHit에서 호출)
    public void PlayBloodImpact(Character_Zombie target)
    {
        if (!(WeaponData is Item_Weapon_Melee melee)) return;

        Vector3 hitPoint  = GetContactPoint(target);
        Vector3 direction = hitPoint - Owner.transform.position;
        direction.y = 0f; // 수평 — 공격자 쪽으로 튐
        if (direction.sqrMagnitude < 0.0001f) direction = Owner.transform.forward;
        Mgr_VFX.Inst.PlayImpact(melee.BloodImpactType, hitPoint, direction, EImpactStrength.Normal);
    }

    // 무기와 몸 표면이 가장 가까운 지점 — 무기 콜라이더 · 몸 표면 최근접점을 번갈아 찾음
    private Vector3 GetContactPoint(Character_Zombie target)
    {
        Vector3 best         = target.GetHitPoint(transform.position); // 콜라이더가 없으면 무기 위치 기준
        float   bestDistance = float.MaxValue;
        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            Vector3 surface = target.GetHitPoint(col.bounds.center);
            for (int i = 0; i < 2; i++) surface = target.GetHitPoint(col.ClosestPoint(surface));

            float distance = (col.ClosestPoint(surface) - surface).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best         = surface;
        }
        return best;
    }
}
