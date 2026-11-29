using UnityEngine;

// 위치(Vector3) 변수 위에 "지금 씬 카메라 위치로" 버튼 표시 — 바닥에 붙인 위치 · 카메라 수평 방향 넣기 (그리기는 SceneCameraButtonDrawer)
public class SceneCameraButtonAttribute : PropertyAttribute
{
    public readonly string RotationField; // 방향(오일러 각도)을 같이 넣을 변수 이름 (없으면 null)

    public SceneCameraButtonAttribute(string rotationField = null)
    {
        RotationField = rotationField;
    }
}
