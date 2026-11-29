using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 캐릭터 고르기 창 — 캐릭터마다 칸 (idle 모델 그림 · 이름 · 마우스 올리면 스탯), 칸을 누르면 확인 후 고른 종류 전달 (Mgr_Game/C_LoadPlayerData가 Mgr_UI로 생성), 표시만
public class UI_CharacterSelect : MonoBehaviour
{
    [Tooltip("캐릭터 칸을 놓을 곳")]           [SerializeField] private Transform        CardParent;
    [Tooltip("캐릭터 칸 프리팹")]             [SerializeField] private UI_CharacterCard CardPrefab;
    [Tooltip("미리보기 무대 프리팹")]          [SerializeField] private CharacterPreview PreviewPrefab;
    [Tooltip("미리보기 텍스처 크기 (픽셀) — 칸의 그림 비율과 맞출 것")] [SerializeField] private Vector2Int PreviewSize = new Vector2Int(384, 512);

    [Header("확인 칸")]
    [Tooltip("확인 칸 — 칸을 눌렀을 때만 보임, 뒤의 칸 클릭을 막음")] [SerializeField] private GameObject      Confirm_Panel;
    [Tooltip("확인 문구")]                                       [SerializeField] private TextMeshProUGUI Confirm_TMP;
    [Tooltip("시작 버튼")]                                       [SerializeField] private Button          Confirm_Yes_Button;
    [Tooltip("취소 버튼")]                                       [SerializeField] private Button          Confirm_No_Button;

    private static readonly Vector3 PreviewOrigin = new Vector3(0f, -500f, 0f); // 첫 무대 위치 — 맵 · 플레이어와 겹치지 않는 아래쪽
    private const float PreviewSpacing = 20f; // 무대 사이 간격 (m) — 옆 무대가 카메라에 안 잡히게

    private List<CharacterPreview> Previews = new List<CharacterPreview>(); // 만든 무대 (창이 지워질 때 같이 삭제)
    private List<RenderTexture>    Textures = new List<RenderTexture>();    // 만든 텍스처 (창이 지워질 때 해제)
    private System.Action<ECharacterType> OnSelect; // 확인 후 고른 종류 전달
    private ECharacterType PendingType;             // 확인 칸에 띄운 캐릭터


    // 창이 지워지면 무대 · 텍스처도 삭제
    private void OnDestroy()
    {
        foreach (CharacterPreview preview in Previews) if (preview != null) Destroy(preview.gameObject);
        foreach (RenderTexture texture in Textures) if (texture != null) { texture.Release(); Destroy(texture); }
    }

    // 창 준비 — 모델이 있는 캐릭터마다 칸 · 무대 (이름은 시트 이름, 비면 종류 이름)
    public void Init(FCharacterModel[] models, System.Action<ECharacterType> onSelect)
    {
        OnSelect = onSelect;
        Confirm_Panel.SetActive(false);
        Confirm_Yes_Button.onClick.AddListener(() => OnSelect?.Invoke(PendingType));
        Confirm_No_Button.onClick.AddListener(() => Confirm_Panel.SetActive(false));

        foreach (FCharacterModel model in models)
        {
            if (model.Prefab == null) continue;

            // 미리보기 — 무대마다 텍스처 하나
            RenderTexture texture = new RenderTexture(PreviewSize.x, PreviewSize.y, 24);
            texture.Create();
            Textures.Add(texture);

            CharacterPreview preview = Instantiate(PreviewPrefab, PreviewOrigin + Vector3.right * PreviewSpacing * Previews.Count, Quaternion.identity);
            preview.Init(model.Prefab, texture, model.SheetName, model.CanHideBody);
            Previews.Add(preview);

            // 칸
            ECharacterType   type = model.Type;
            string           name = string.IsNullOrEmpty(model.SheetName) ? model.Type.ToString() : model.SheetName;
            UI_CharacterCard card = Instantiate(CardPrefab, CardParent);
            card.Init(name, texture, Character_Player.Inst.FindCharacterStat(type), () => ShowConfirm(type, name));
        }
    }

    // 확인 칸 표시 — 고른 캐릭터 기억
    private void ShowConfirm(ECharacterType type, string characterName)
    {
        PendingType      = type;
        Confirm_TMP.text = $"{characterName}(으)로 시작하시겠습니까?";
        Confirm_Panel.SetActive(true);
    }
}
