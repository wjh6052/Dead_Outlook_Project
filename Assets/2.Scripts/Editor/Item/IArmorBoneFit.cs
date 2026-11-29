using System.Collections.Generic;
using UnityEngine;

// 옷 본 맞춤 연결 — ArmorFit 폴더에서 구현, 없어도 Equip Item Setting은 동작
public interface IArmorBoneFit
{
    bool CanSave { get; }    // 본 저장이 끝났고 그 뒤로 바뀐 본이 없는지
    bool HasChanges { get; } // 화면을 연 뒤 본을 바꿨는지
    float Smoothness { get; } // 범위가 겹치는 곳을 섞는 정도 (0 ~ 1)

    void DrawGUI();                    // 패널 UI
    bool Bake(out string error);       // 현재 콜라이더로 크기와 가중치를 계산
    void SetPreview(bool isPreview);   // 동작 미리보기 중 본 숨김 · 잠금
    void SetPreviewEditable(bool editable, bool gizmoEditable); // 착용 결과 보기 중 수정 허용 — 패널 값 (정지 상태), Scene 뷰 끌기 · 몸을 재는 버튼 (T 포즈)
    void KeepBonesInPlace(System.Action resize); // 옷 크기를 바꿔도 본은 제자리 유지
    Mesh CreateWornMesh();             // 본 저장 결과의 복사본
    List<FArmorFitBone> GetFitBones(); // 프리팹에 저장할 본
    bool IsFitTransform(Transform target); // 맞춤 본 · 추가 박스인지
    void Dispose();                    // 화면을 닫을 때 정리
}
