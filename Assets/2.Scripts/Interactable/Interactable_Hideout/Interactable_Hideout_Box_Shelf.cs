using System.Collections.Generic;
using UnityEngine;

// 은신처 선반 — 상자 칸을 채운 비율만큼 선반 위 박스가 늘어남 (보이기만, 저장 없음)
public class Interactable_Hideout_Box_Shelf : Interactable_Hideout_Box
{
    [Header("선반 박스")]
    [Tooltip("박스들의 부모 — 자식을 계층 순서대로 켬 (비우면 이름이 FillBoxes인 자식을 찾음)")]
    [SerializeField] private Transform FillBoxRoot;

    private readonly List<GameObject> FillBoxes = new List<GameObject>(); // 시작할 때 읽은 박스 (계층 순서)


    // 박스 읽기 · 칸 변경 구독 · 첫 표시 — 불러온 아이템은 생성 직후 채워지므로 여기서 반영됨 (Awake · OnDestroy는 부모 Interactable 것을 가리지 않게 만들지 않음)
    private void Start()
    {
        if (FillBoxRoot == null) FillBoxRoot = transform.Find("FillBoxes");
        if (FillBoxRoot != null)
            foreach (Transform box in FillBoxRoot) FillBoxes.Add(box.gameObject);
        else Debug.LogWarning($"[Interactable_Hideout_Box_Shelf] 박스 부모 없음 — {name}");

        BoxInventory.OnChanged += RefreshFillBoxes; // 같은 상자의 칸 — 함께 사라지므로 해제 불필요
        RefreshFillBoxes();
    }





    #region 선반 박스

    // 차지한 칸 비율만큼 박스 켜기 — 조금이라도 차면 최소 1개, 비면 0개
    private void RefreshFillBoxes()
    {
        int total = BoxInventory.GridWidth * BoxInventory.GridHeight;
        int used  = 0;
        foreach (Item item in BoxInventory.Items) used += item.TileSizeX * item.TileSizeY;

        float ratio = total > 0 ? Mathf.Clamp01((float)used / total) : 0f;
        int   count = used > 0 ? Mathf.Max(1, Mathf.RoundToInt(ratio * FillBoxes.Count)) : 0;

        for (int i = 0; i < FillBoxes.Count; i++)
            if (FillBoxes[i] != null && FillBoxes[i].activeSelf != i < count) FillBoxes[i].SetActive(i < count);
    }

    #endregion
}
