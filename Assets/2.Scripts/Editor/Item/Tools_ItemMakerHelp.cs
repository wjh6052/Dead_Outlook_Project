using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// 아이템 메이커 설명서 창 — 아이템 메이커의 ? 버튼으로 열기
public class Tools_ItemMakerHelp : EditorWindow
{
    private Vector2 ScrollPos; // 스크롤 위치
    private readonly HashSet<string> OpenSections = new HashSet<string> { "기본 사용 순서" }; // 펼쳐진 항목


    private void OnGUI()
    {
        ScrollPos = EditorGUILayout.BeginScrollView(ScrollPos);

        EditorGUILayout.HelpBox("시트의 아이템에 모델을 연결해 프리팹과 아이콘을 한 번에 만드는 툴입니다.\n제목을 누르면 내용이 펼쳐집니다.", MessageType.Info);

        DrawSection("기본 사용 순서",
            "1. 아이템 타입과 ID 고르기",
            "2. 메쉬 · 프리팹 칸에 모델 넣기 (FBX · GLB · glTF · 메쉬 프리팹)",
            "3. 크기 입력 — 가장 긴 변을 cm로",
            "4. 미리보기를 보며 아이콘 구도 맞추기",
            "5. Bake 누르고 확인 창 넘기기");

        DrawSection("ID 목록에 아이템이 없을 때",
            "1. 구글 시트에 아이템 추가",
            "2. Tools > Dead Outlook > 구글시트 업데이트",
            "3. 아이템 메이커 창을 한 번 클릭하면 목록이 새로고침됩니다.");

        DrawSection("미리보기 조작",
            "• 드래그 → 모델 회전",
            "• 마우스 휠 → 카메라 거리",
            "• 거리 자동 맞춤 → 모델이 화면에 맞는 거리로 이동",
            "• 각도 Z → 화면 속 아이템 기울기");

        DrawSection("해상도",
            "• 자동: 칸 1개당 128 (예: 4 × 2칸 → 512 × 256)",
            "• 수동: 드롭다운에서 128 단위로 고르기",
            "• 다시 자동으로: 해상도 자동을 켜거나 다른 ID 고르기");

        DrawSection("Bake를 누르면 자동으로 되는 일",
            "• 모델과 같은 폴더의 머티리얼 · 텍스처를 1.Assets/Obj/Item/{타입}/{이름}/으로 이동",
            "• 메쉬 프리팹은 그 폴더의 Models · Materials · Textures 구조를 유지해서 이동",
            "• 프리팹 생성 (이미 있으면 메쉬만 교체)",
            "• MeshCollider + Convex, Item Layer 적용",
            "• Mesh LOD 생성 (GLB · glTF는 모델 옆에 {이름}_LOD.asset)",
            "• 입력한 크기 적용",
            "• 아이콘 저장");

        DrawSection("이미 프리팹이 있을 때",
            "모델을 넣으면 메쉬만 교체합니다. 확인 창이 2번 뜹니다.",
            "• 그대로 유지: 스크립트 · Rigidbody · 그립 · 홀스터 포인트 · 메쉬 위치 · 회전 · 스케일 · GUID",
            "• 기존 메쉬가 끊어진 프리팹: 위치 · 회전만 유지되니 크기를 직접 입력하세요.",
            "• PF_ 아이템 프리팹을 넣으면: 크기 변경 또는 아이콘만 Bake합니다.");

        DrawSection("무기 · 방어구 · 가방 · 조끼",
            "Bake 후 뜨는 직접 수정 필요 창에서 Equip Item Setting으로 이동을 누르고 위치만 맞추면 됩니다.",
            "• 양손 무기: GripPoint_R (오른손), HolsterPoint (등)",
            "• 한손 무기: GripPoint_R · L (손), HolsterPoint_R · L (허리)",
            "• 가방 · 조끼: 몸에 붙는 위치",
            "• 옷: Blender 가중치를 그대로 씀 — Equip Item Setting에서는 뚫림 수정 · 몸 숨기기만 조절");

        DrawSection("옷 — 바닥용 · 착용용",
            "옷은 바닥용 PF_{이름}과 착용용 PF_{이름}_Worn 두 프리팹을 만듭니다.",
            "• 모델(FBX · GLB) 하나에 바닥용 메쉬 {이름} + 뼈 있는 T자 메쉬 {이름}_TPose (Mannequin_GPT 뼈에 가중치)",
            "• 바닥용에는 바닥 메쉬만, 착용용에는 T자 메쉬의 Blender 가중치로 WornMesh_{이름} (Mesh LOD 포함) 생성",
            "• T자 메쉬에 가중치가 없으면: 바닥용은 기본 자세, 착용용은 T자 메쉬만 — Equip Item Setting에서 범위로 맞춤 (팔 맞춤 필요 없음)",
            "• 다시 Bake해도 Equip Item Setting에서 저장한 뚫림 수정 · 몸 숨기기 값은 그대로 적용",
            "• 착용용이 없는 기존 옷: 바닥 프리팹을 넣고 Bake하면 착용용 생성",
            "• 착용용에는 줍기 · 물리 · 콜라이더가 없음");

        DrawSection("시트에 없는 모델 (직접 입력)",
            "• 타입을 알 수 없어서 모델을 옮기지 않습니다.",
            "• 같은 이름의 프리팹이 있으면 덮어쓰지 않습니다.");

        DrawSection("Bake가 안 될 때",
            "• 모델이 다른 타입의 Obj/Item 폴더에 있음 → 아이템 타입 · 옷 종류를 다시 확인",
            "• 옮길 위치에 같은 이름의 파일이 있음 → 그 파일을 정리한 뒤 Bake",
            "• Packages 안의 모델 → Assets 폴더로 복사해서 넣기",
            "• 뼈대가 있는 모델 (SkinnedMeshRenderer) → 이 툴로 만들 수 없음 (옷은 예외 — Blender 가중치 옷은 모델 칸에 넣기)",
            "• 프리팹이 Variant이거나 메쉬가 루트에 있음 → 빈 루트 + 메쉬 자식 구조의 일반 프리팹으로 정리",
            "• 프리팹 편집 화면에 열려 있음 → 편집 화면을 닫고 Bake",
            "• 모델 이름과 ID가 다르다는 경고 → 맞는 모델이면 계속, 아니면 취소");

        DrawSection("파일 위치",
            "• 모델: Assets/1.Assets/Obj/Item/{타입}/{이름}/",
            "• 컨테이너 모델: Assets/1.Assets/Obj/Item/Container/{종류}/{이름}/",
            "• 옷 모델: Assets/1.Assets/Obj/Item/Armor/{옷 종류}/{이름}/",
            "• 프리팹: Assets/Resources/Prefab/Item/{타입}/PF_{이름}/PF_{이름}",
            "• 근접 무기 프리팹: Assets/Resources/Prefab/Item/WeaponMelee/{OneHand · TwoHand}/PF_{이름}/PF_{이름}",
            "• 옷 프리팹: Assets/Resources/Prefab/Item/Armor/{옷 종류}/PF_{이름}/PF_{이름}",
            "• 옷 착용용 프리팹: 바닥 프리팹과 같은 폴더의 PF_{이름}_Worn",
            "• 아이콘: 프리팹과 같은 폴더의 Icon_{이름}",
            "• 머티리얼 · 텍스처: 메쉬와 같은 폴더에 있으면 함께 이동, 다른 폴더면 그대로");

        EditorGUILayout.EndScrollView();
    }


    // 설명서 창 열기
    public static void Open()
    {
        Tools_ItemMakerHelp window = GetWindow<Tools_ItemMakerHelp>(true, "아이템 메이커 설명서");
        window.minSize = new Vector2(420f, 400f);
    }

    // 제목 + 내용 줄 묶음
    private void DrawSection(string title, params string[] lines)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        GUIStyle titleStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
        bool isOpen = EditorGUILayout.Foldout(OpenSections.Contains(title), title, true, titleStyle);
        if (isOpen) OpenSections.Add(title);
        else OpenSections.Remove(title);

        if (isOpen)
            foreach (string line in lines)
                GUILayout.Label(line, EditorStyles.wordWrappedLabel);

        EditorGUILayout.EndVertical();
    }
}
