# Dead Outlook — AI 작업 안내 (공유용)

이 프로젝트에서 일하는 AI 도우미(Claude · GPT)가 같은 규칙으로 작업하기 위한 파일이다. (2026-11-26 기준)
사용자 지시가 이 파일보다 우선한다. 기획은 `기획서.md`, 작업 목록은 `TODO.md`.

---

## 1. 프로젝트
- Unity 6 · URP · 3D TPS 하드코어 탈출(Extraction) 좀비 생존. 싱글 (멀티는 추후 결정)
- 배경: **테러 신고로 봉쇄된 부산역 내부** (1:1 비율, 건물 밖 진입 불가). 영화 〈부산행〉과 비슷한 전개는 피함
- 주인공(선택 캐릭터) · 은신처: 이용객 3층 · 역무원(철도공무원 사무직) 1층 · 철도경찰 2층 철도경찰서 (1 · 3층 정확한 위치 미정)
- 루프: 은신처 준비 → 필드 출격(파밍 · 좀비) → 탈출 구역 → 귀환 → 은신처 강화
- 필드 상자 · 아이템은 고정 자원, 다녀와도 상태 유지 (랜덤 리셋 아님)

### 맵 (Field_Scene)
- 복도를 만들거나 고칠 때 복도 쪽 가장자리 마지막 타일 한 줄(폭 60cm)은 1층 남쪽 화장실 앞과 같은 검은 석재(`RestroomThreshold.mat`)
- 1.5층은 1층 시점에서 내부가 안 보이게 노출된 가장자리를 불투명한 벽으로 마감. 화장실로 가는 1층 복도는 유효 높이 3m 유지
- 중층 바닥과 중층 전용 가림벽은 독립 루트 `BusanStation_1.5F_Floor` 아래에서 관리

## 2. 작업 방식 (중요)
### 기본 원칙
- **정보 없이 · 임의로 코딩하지 않는다** — 관련 코드 · 데이터를 먼저 확인하고, 모르면 추측하지 말고 묻는다
- **무조건 동의하지 않는다** — 구현 전에 요청의 문제점과 대안을 검토해 함께 제시한다
- **같은 실수를 반복하지 않는다** — 배운 점은 `8. 배운 점`에 한 줄씩 남기고, 쌓이면 중복을 합친다

### 승인 · 범위
- **코드(.cs 등) 수정 전에는** 어느 파일 · 어디에 · 무엇을 · 어떤 역할로 바꿀지 설명하고 승인("진행해", "수정해", "해봐", "다 해")을 받는다
  - "만들자", 선택지 답변은 승인이 아니다
  - 범위를 지정하면 그 범위만 (예: "변수만 추가해" → 함수까지 만들지 않음)
- **코드가 아닌 작업**(씬 · 에셋 · 애니메이션 클립 조작, 문서 편집, 확인용 렌더)은 묻지 않고 진행하고 결과만 보고한다
- 되돌리기 어렵거나 밖으로 나가는 작업(파일 삭제, git push, 구글 시트 변경)은 따로 확인받는다
- 상황 설명 · 질문만 들어오면 답만 하고 멈춘다 (작업을 먼저 시작하지 않음)
- **한 단계씩**: 여러 변경을 한 번에 묶지 않고, 묻지 않은 추가 제안을 끼워 넣지 않는다
- 미리 기능 추가 금지 — 요청 범위에서 가장 작은 변경만
- 새 함수를 만들기 전에 기존 함수로 되는지 먼저 확인

### 대화
- 사용자에게는 **한국어**로 답한다. 권한 · 확인 질문도 한국어
- 함수를 언급할 때는 `스크립트/함수` 형식 (예: `UI_ItemIcon/GetUIUnderCursor`)
- Unity 인스펙터 용어는 "한글 (English)" 형식으로 설명
- 테스트는 사용자가 한다 — 확인하지 못한 것은 확인 안 했다고 보고

### 토큰 절약 (GPT)
- 필요한 파일 · 함수만 확인하고, 이미 읽은 파일은 바뀐 부분만 다시 읽는다. 검색 결과 · Unity 로그는 관련 줄만 출력
- 사용자가 지적한 장면의 같은 구간에서 수정 전후를 먼저 비교하고, 문제가 남거나 다른 동작에 영향이 예상될 때만 검증 범위를 넓힌다
- 새 문제 · 사용자 결정이 필요할 때만 진행 상황을 알리고, 최종 답변은 변경 사항과 확인 결과를 3줄 이내로

## 3. 코드 규칙
- 기능별로 스크립트 분리 (한 파일에 다 넣지 않음)
- 이름
  - 매니저 `Mgr_` (예: `Mgr_Game`) — `Mgr_Scene`에 모으고, 다른 씬 오브젝트는 자기 자신을 매니저에 **등록** (씬 간 인스펙터 참조 불가)
  - 열거형 `E` (예: `EGameState`) · 코루틴 `C_` (예: `C_ChangeScene`, 뒤에 Coroutine 안 붙임) · Tools 메뉴 에디터 스크립트 `Tools_`
  - 프리팹 `PF_`, 은신처 전용 `PF_H_` (예: `PF_H_Box_Storage`)
  - 멤버 변수 PascalCase, 지역 변수 camelCase
- 순서: 변수 → Unity 기본 함수(Awake/Start/Update…) → 나머지 함수 (예외: 값만 넣는 한 줄 Set 함수는 그 변수 바로 아래, 주석 없이)
- 인스펙터 변수에는 `[Tooltip("역할")]` (자동 속성은 `[field: Tooltip]`), 안 보이는 변수는 줄 끝 한 줄 주석
- 주석은 **짧게 한 줄 핵심만**. **기존 주석은 절대 삭제하지 않는다** (코드와 함께 지워지는 경우만 예외)
- 상속: 부모가 `#region`으로 묶은 함수는 자식 override도 같은 region · 같은 순서로
- `SceneController` 자식은 `C_SceneSetUp(System.Action<bool> onComplete)`를 항상 override, 마지막에 `onComplete?.Invoke(success)`. region은 `등록 · 준비 · 해제`. 매니저 준비는 `C_{이름}MgrSetUp`
- 로딩: 상위가 하위 코루틴을 `yield return`으로 직접 실행 · 대기하고, 결과(bool)를 역순으로 확인
- **UI는 보여주기만** — 판단 · 상태 · 데이터 변경은 데이터 쪽(예: `InventoryComponent`, `Mgr_PlayerController`)
- UI "프리팹화" = 쓸 때 Instantiate, 안 쓸 때 Destroy (씬 배치 + SetActive 아님)
- UI 크기 맞춤은 그 요소 자체에 Content Size Fitter (구조 변경 강요 X)

## 4. 폴더
| 내용 | 위치 |
|---|---|
| 씬 (`.unity`는 AI가 직접 만들지 않고 사용자에게 안내) | `Assets/0.Scene/` |
| 에셋(모델 · 텍스처 · 사운드) | `Assets/1.Assets/` |
| 다운로드한 에셋을 프로젝트에 맞게 고치는 작업 폴더 (아이템 종류 · 오브젝트별, 모델 · LOD · 머티리얼 · 텍스처 함께) | `Assets/Download/` |
| 스크립트 | `Assets/2.Scripts/` |
| 애니메이터 컨트롤러 | `Assets/3.Animation/` |
| 씬에 배치하는 프리팹 | `Assets/4.Prefab/` |
| 사운드 — 쓰는 소리는 종류별 폴더, 안 쓰는 소리는 `사용안함/`(우선순위별), 출처 `음원 출처.txt`(CC BY 크레딧 필요) | `Assets/5.Audio/` |
| 코드가 Resources.Load로 만드는 프리팹만 | `Assets/Resources/Prefab/` |
| 테스트 — **AI별 폴더 분리, 남의 폴더 · 씬 오브젝트는 건드리지 않음** | Claude `Assets/99.Test/Claude`, GPT 신규 작업 `Assets/99.GPTDemo/` |
| GPT 테스트 애니메이션 클립 | `Assets/99.GPTDemo/Test Animation/` |
| GPT 테스트 오브젝트 | `Assets/99.GPTDemo/TestObjects/` |
| 게임 데이터 | `GameData/ItemData`, `GameData/RecipeData` (git 포함), `GameData/Save` (git 제외) |

- 에셋 임포트 후 안 쓰는 파일(데모 씬 · 샘플 등)은 삭제 제안

## 5. GPT 제작 작업
### 오브젝트
- 독립 테스트 오브젝트는 `99.GPTDemo/TestObjects/`에 만들고, 프리팹 인스턴스는 `99.GPTDemo/Demo_Obj_Scene.unity`의 `오브젝트` 아래에 둔다.
- `TestObjects`의 메시 · 프리팹 · 씬 인스턴스 이름에는 `PF_`를 붙이지 않는다. 아이템은 기본 메시 · 머티리얼 · 텍스처까지 만들고, 메시 LOD 자동 생성은 아이템메이커에서
- 원본을 제시받으면 디자인만 참고해 새로 제작한다 (사용자가 원본 재사용 · 부분 수정을 지정하면 그대로)
- `Download/` 모델의 감소 과정 굴곡은 정리하되, 손잡이 구멍 · 성형 홈 · 봉제선처럼 의도된 특징은 살린다
- 메시는 실루엣 · 주요 비율을 유지하며 폴리곤을 줄인다 (평평한 면의 불필요한 분할 · 윤곽에 영향 적은 곡면 분할부터)
- 기존 모델을 새로 만들 때 원본 기본 메시의 버텍스 수(Unity 기준)를 먼저 확인하고, 늘어날 것 같으면 즉시 멈춰 원본 수치 · 예상 증가량 · 이유를 알리고 승인받는다
- `오브젝트` 아래 배치: 새 종류는 직전 종류 원본 기준 X−로, 간격 = 새 인스턴스 메시들 X축 가로폭 평균 × 1.5. 같은 오브젝트 수정본은 이전 버전을 남기고 같은 X열에서 Z+로, 간격 = 수정본 메시들 Z축 깊이 평균 × 1.5

### 애니메이션
- 제작 · 테스트는 `99.GPTDemo/Demo_Animation_Scene.unity`에서, 마네킹 · 착용 소품 · 테스트 UI는 이 씬의 `애니메이션` 아래에
- 기준 아바타: `Assets/1.Assets/Player/Humanoid_Bot/Models/Mannequin_GPT.prefab`의 휴머노이드(Humanoid). 클립이 휴머노이드 모션인지 확인하고 이 아바타로 재생해 검증
- 작업 폴더: `99.GPTDemo/Test Animation/{클립 이름}/` (예: `KnifeWalk_GPT.anim` → `KnifeWalk_GPT/`), 수정할 때마다 `KnifeWalk_GPT_(1).anim`, `_(2)`…로 저장
- 새 클립은 테스트 UI에 버튼을 추가하고(수정본 · 최종본은 기존 버튼에 연결), 플레이 모드에서 최신 클립이 재생되는지 확인
- 편집 모드 미리보기에도 연결: 단일 클립은 `GPTPoseSwitch`, 두 캐릭터 클립은 `PairedAnimationPreview`의 해당 배우. 프레임을 바꿔 확인한 뒤 첫 프레임에 둔다
- 완료되면 최종 클립을 번호 없이 상위 폴더로 옮기고(예: `Test Animation/KnifeWalk_GPT.anim`), 참조 유지를 확인한 뒤 이전 버전과 작업 폴더 삭제

## 6. 주요 시스템 요약
- **세이브**: `Mgr_Save`는 JSON 변환 · 입출력만, 데이터는 각 매니저가 보관 (상자 · 바닥 아이템 → `Mgr_Map`/MapController, 은신처 보관함 → `Mgr_Hideout`, 인벤토리 → 플레이어). 설정은 PlayerPrefs
- **인벤토리**: 안쪽 칸은 `Item.InnerInventory`(가방 · 조끼 · 하의 · 겉옷 주머니), 고정 주머니 없음. 넣는 순서 `InventoryComponent/GetCarryInventories` (하의 → 겉옷 → 조끼 → 가방). 칸 묶음 · 접기는 `UI_InventorySection`
- **은신처 보관함**: 원본은 `Mgr_Hideout`, 저장 값 = GUID · 칸 · 회전 단계(0~3) · 종류 · 업그레이드 단계. 칸 수는 단계 표에서 계산
- **은신처 설치 그리드**: 1m 칸, GridOrigin 가운데, **바닥 Y=0 가정**(화면 가운데 레이저와 y=0 평면 교차). 설치/해체 모드는 `Mgr_PlayerController`의 `EPlayState.Build`
- **레시피**: 구글 시트 `HideoutFurniture_Recipe_Sheet` → `GameData/RecipeData`, `Mgr_Item` 보관. 제작 버튼은 재료 확인만, 설치 확정 때 소모
- **상호작용**: `Interactable` 베이스 + 카메라 중앙 레이캐스트, 태그 "Interactable"
- **애니메이터**: 플레이어 `Assets/3.Animation/Player/AC_Player.controller`, 레이어 Base / Upper Body(`AM_UpperBody` — 머리 · 팔만, 몸통 제외) / Full Body

## 7. Unity MCP
- MCP For Unity 서버 `http://127.0.0.1:8082/mcp`
- 에디터가 플레이 중이면 씬 · 에셋 · .cs 작업 전에 직접 멈춘다 (플레이 중 변경은 사라지고, .cs 수정은 스크립트 재로드로 에러)
  - 예외 (GPT 메시 제작): 플레이를 유지한 채 에디터 밖에서 메시 · 텍스처를 먼저 완성하고, Unity에 반영할 때는 멈춰도 되는지 묻고 승인 후 멈춘다. 사용자가 직접 멈췄으면 바로 반영
- 애니메이터 창이 열린 상태에서 컨트롤러를 코드로 고치면 `UnityEditor.Graphs.Edge.WakeUp` NullReferenceException이 뜰 수 있음 — 표시 오류, 창을 다시 열면 사라짐

### Claude 작업물 (참고용, 건드리지 말 것)
- `Assets/99.Test/Claude/`: `WeaponIdle.anim`(양손 무기 든 대기 자세), `AC_Test.controller`(확정된 클립만), `PoseToggle.cs`(편집 모드 A포즈 / 테스트 자세 전환)
- `Claude/Claude_Mannequin`의 `hand_r` 아래 `Temp_Weapon`은 사용자가 정한 쥐는 위치 (로컬 값 고정, 손을 무기에 맞춤)
- 휴머노이드 엄지는 벌림 + 굽힘 3개뿐이라 비틀림은 클립에 담기지 않음

## 8. 배운 점 (한 줄씩, 중복은 합칠 것)
- Unity 오브젝트(컴포넌트)에는 `??` · `?.`를 쓰지 않는다 — 지워진 오브젝트도 null로 안 보임, `== null`로 확인
- 한 번도 켜진 적 없이 지워진 오브젝트는 `OnDestroy`가 불리지 않는다 — 구독 해제를 OnDestroy에 둔 UI(`UI_ItemGrid`)는 생성 중 Awake에서 끄지 말 것
- 직렬화 필드 이름을 바꿀 때는 `[FormerlySerializedAs]`로 프리팹 연결을 유지한다
- 막혀 있던 기능(예: 뼈 있는 모델)을 열 때는 그 조건을 검사하는 곳을 먼저 전부 검색한다 — 한 곳만 풀면 다른 검사에서 막힘
- 미리보기 씬(NewPreviewScene)의 SkinnedMeshRenderer는 뼈를 돌려도 그림이 갱신되지 않는다 — 자세 확인 렌더는 BakeMesh로 굳혀서 그린다
- 토큰 절약: 컴파일 · 작업 대기는 한 번만(빈 대기 · 겹친 대기 금지), 큰 파일은 필요한 부분만 읽고, 확인용 렌더 사진은 꼭 필요할 때만
- 값을 말하기 전에 코드 기본값이 아니라 씬 · 프리팹에 저장된 실제 값을 확인한다 (CameraOffset 코드 0.5 ≠ 씬 0.2)
- 콜라이더 크기는 붙는 오브젝트의 로컬 기준 — FBX 모델은 축척 100 · 회전이 있을 수 있으니 축척 1인 별도 자식에 붙이고 월드 크기(bounds)로 확인 (침대 충돌체 189m → 플레이어 날아감)
- 프리팹 루트 Canvas는 코드로 `overrideSorting = true`를 넣어도 저장되지 않는다 (부모 캔버스가 없어서 무시됨) — SerializedObject의 `m_OverrideSorting`으로 넣고 저장된 값을 확인 (캐릭터 선택창이 로딩창 뒤에 가려진 사례)
- 줄을 지울 때 Edit의 old_string을 앞 줄 끝 줄바꿈부터 잡으면 아래 줄이 위 주석에 붙어 코드가 주석이 될 수 있다 — 지운 뒤 앞뒤 줄을 꼭 확인 (break · } 가 주석 안으로 들어간 사례)
- 진행 창(`DisplayProgressBar`)을 띄우는 함수를 부르면 부른 쪽에서 `finally`로 `ClearProgressBar` — 다음 단계가 닫아 주는 데 기대지 않는다 (몸 숨김 거리 0 · 다른 몸 미리보기에서 "옷 뚫림 수정" 창이 계속 남은 사례)
- 확인 렌더에서 같은 프레임에 SkinnedMeshRenderer의 메쉬만 바꿔 다시 찍으면 앞의 스키닝 결과가 재사용된다 — 비교 사진은 `BakeMesh`로 굳힌 정적 메쉬로 찍는다
- 캐릭터 몸 메쉬는 bindposes도 T자여야 한다 — 뼈만 T자로 돌린 메쉬(예전 `Mannequin_GPT_Mesh`, 팔 39도)는 옷 맞춤(`ArmorBodyFit`)에서 소매가 비틀림
- 텍스처를 같이 쓰는 glb 두 개를 차례로 옮기면 뒤에 옮긴 모델은 텍스처가 빠진 채로 남는다 (옮기기는 다시 불러오지 않음) — 옮긴 뒤 `ImportAsset(ForceUpdate)` (입는 용 모델 기본 색이 빠진 사례)
- 기존 Mesh 에셋에 `EditorUtility.CopySerialized`로 덮어쓰면 메쉬 내용이 바뀌지 않는다 — `Clear` 후 데이터를 직접 넣는다 (바닥 프리팹 LOD에 예전 입은 모양이 남은 사례)
