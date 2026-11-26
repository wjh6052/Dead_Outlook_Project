using UnityEngine;

// 무기 — EquipItem을 상속, 무기 데이터 · 왼손 그립 · 손에 쥐기 · 히트박스 콜라이더
public class EquipItem_Weapon : EquipItem
{
    public Item_Weapon WeaponData => ItemData as Item_Weapon; // 이 무기의 아이템 데이터 — 부모의 ItemData를 무기 데이터로 캐스팅

    [Header("그립 포인트")]
    [Tooltip("오른손에 쥘 때 소켓에 맞출 위치 — 이름이 GripPoint_R인 자식을 자동으로 찾음")]
    public Transform GripPoint_R; // 오른손 그립 위치
    [Tooltip("왼손 그립 위치 — 이름이 GripPoint_L인 자식을 자동으로 찾음")]
    public Transform GripPoint_L; // 왼손 그립 위치

    [Header("허리 홀스터 포인트")]
    [Tooltip("오른쪽 허리에 찰 때 소켓에 맞출 위치 — 이름이 HolsterPoint_R인 자식을 자동으로 찾음")]
    public Transform HolsterPoint_R; // 오른쪽 허리 위치
    [Tooltip("왼쪽 허리에 찰 때 소켓에 맞출 위치 — 이름이 HolsterPoint_L인 자식을 자동으로 찾음")]
    public Transform HolsterPoint_L; // 왼쪽 허리 위치

    // Instantiate 직후 바로 호출됨 — 생성 직후 장착 처리에서 쓰므로 Start가 아닌 Awake에서 연결
    protected override void Awake()
    {
        base.Awake(); // HolsterPoint 연결 (EquipItem)
        LinkPoints();
    }

    // 그립 · 허리 기준점 연결
    public void LinkPoints()
    {
        // 자식 오브젝트 중 변수와 같은 이름을 찾아 연결 — 인스펙터에서 직접 넣은 값이 있으면 그대로 사용
        if (GripPoint_R == null) GripPoint_R = FindChild(nameof(GripPoint_R));
        if (GripPoint_L  == null) GripPoint_L  = FindChild(nameof(GripPoint_L));
        if (HolsterPoint_R == null) HolsterPoint_R = FindChild(nameof(HolsterPoint_R));
        if (HolsterPoint_L == null) HolsterPoint_L = FindChild(nameof(HolsterPoint_L));
    }

    // 무기 콜라이더는 끄지 않고 트리거로 — 히트박스 감지용
    protected override void SetupColliders()
    {
        // 오브젝트의 모든 콜라이더를 트리거로 설정 — 히트박스 감지용
        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.isTrigger = true;
    }

    // 손 소켓에 부착 — 그 손의 그립 포인트를 소켓에 맞춤
    public void AttachToHand(Transform handSocket, bool isLeft)
    {
        AttachToSocket(handSocket, isLeft ? GripPoint_L : GripPoint_R); // 등에서 보정된 위치가 남지 않도록 초기화됨
    }

    // 허리 소켓에 부착 — 그쪽 허리의 홀스터 포인트를 소켓에 맞춤
    public void AttachToHip(Transform hipSocket, bool isRight)
    {
        AttachToSocket(hipSocket, isRight ? HolsterPoint_R : HolsterPoint_L);
    }
}
