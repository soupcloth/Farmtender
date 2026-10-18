using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 태블릿의 술 관리 앱. 할 수 있는 일은 두 가지뿐이다 (사용자가 정함):
///  - 지하에서 숙성이 끝난 발효통을 바 선반의 빈 자리로 올리기
///  - 바 선반의 발효통을 지하로 내리기
/// 실제 운반(벨트, 승강기, 기계 팔)은 KegDeliverySystem이 한다. 패드가 열려 있는 동안은 게임이 멈추므로 운반은 패드를 닫으면 진행된다.
/// 목록은 상태가 바뀔 때만 다시 그린다.
/// </summary>
public class TabletKegApp : MonoBehaviour
{
    [Tooltip("홈 화면으로 돌아가는 버튼")]
    [SerializeField] private Button backButton;
    [Tooltip("숙성 완료 통 목록이 놓일 자리 (왼쪽)")]
    [SerializeField] private RectTransform readyList;
    [Tooltip("바 선반 자리 목록이 놓일 자리 (오른쪽)")]
    [SerializeField] private RectTransform shelfList;
    [Tooltip("아래쪽 안내 문구 (운반 중 등)")]
    [SerializeField] private TMP_Text statusText;

    [Header("Look")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Sprite rounded;
    [SerializeField] private Color cardColor = new Color(1f, 1f, 1f, 0.08f);
    [SerializeField] private Color textColor = new Color(0.96f, 0.97f, 1f, 1f);
    [SerializeField] private Color dimColor = new Color(0.62f, 0.66f, 0.76f, 1f);
    [SerializeField] private Color buttonColor = new Color(0.30f, 0.62f, 0.95f, 1f);
    [SerializeField] private Color disabledColor = new Color(1f, 1f, 1f, 0.10f);

    private const float RowHeight = 64f;
    private const float RowGap = 10f;
    private const float ButtonWidth = 150f;

    private readonly List<FermentationTank> tanks = new List<FermentationTank>();
    private string signature;

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(() => { if (TabletUI.Instance != null) TabletUI.Instance.GoHome(); });
    }

    private void OnEnable()
    {
        signature = null; // 열 때마다 새로 그린다
        Refresh();
    }

    private void Update()
    {
        Refresh();
    }

    // 상태가 바뀌었을 때만 다시 그린다 (태블릿이 열려 있으면 시간이 멈추므로 Update는 화면 갱신용)
    private void Refresh()
    {
        tanks.Clear();
        tanks.AddRange(FindObjectsByType<FermentationTank>(FindObjectsInactive.Exclude));
        tanks.Sort((a, b) => string.CompareOrdinal(a.tankId, b.tankId));

        string now = BuildSignature();
        if (now == signature) return;
        signature = now;
        Rebuild();
    }

    private string BuildSignature()
    {
        StringBuilder sb = new StringBuilder();
        if (LocalizationManager.Instance != null) sb.Append(LocalizationManager.Instance.currentLanguage);
        foreach (FermentationTank tank in tanks)
            if (tank.IsReadyToShip) sb.Append('|').Append(tank.tankId);
        KegDeliverySystem system = KegDeliverySystem.Instance;
        BarKegShelf shelf = system != null ? system.Shelf : BarKegShelf.Instance;
        if (shelf != null)
            for (int i = 0; i < BarKegShelf.SlotCount; i++)
            {
                FermentationTank t = shelf.GetTank(i);
                sb.Append("|s").Append(shelf.GetState(i)).Append(t != null ? t.tankId + ":" + t.PoursLeft : "");
            }
        sb.Append('|').Append(system != null && system.IsBusy);
        return sb.ToString();
    }

    private void Rebuild()
    {
        Clear(readyList);
        Clear(shelfList);
        KegDeliverySystem system = KegDeliverySystem.Instance;
        BarKegShelf shelf = system != null ? system.Shelf : BarKegShelf.Instance;
        bool busy = system != null && system.IsBusy;

        // ── 왼쪽: 숙성이 끝난 지하의 통 ──
        int freeSlot = FreeSlot(shelf);
        int row = 0;
        foreach (FermentationTank tank in tanks)
        {
            if (!tank.IsReadyToShip) continue;
            string line = BrewingUtil.F("kegs_ready_line", tank.DisplayName, tank.Recipe.GetDisplayName(), tank.PoursLeft);
            bool can = system != null && freeSlot >= 0 && system.CanSendUp(tank, freeSlot);
            string label = freeSlot < 0 ? BrewingUtil.T("kegs_shelf_full") : BrewingUtil.T("kegs_raise");
            FermentationTank target = tank;
            int slot = freeSlot;
            AddRow(readyList, row++, line, label, can, () => { if (KegDeliverySystem.Instance != null) KegDeliverySystem.Instance.TrySendUp(target, slot); });
        }
        if (row == 0) AddNote(readyList, BrewingUtil.T("kegs_none_ready"));

        // ── 오른쪽: 바 선반 자리 (화면 왼쪽부터 = 선반 왼쪽부터: 3, 2, 1, 0번) ──
        if (shelf != null)
        {
            int shelfRow = 0;
            for (int i = BarKegShelf.SlotCount - 1; i >= 0; i--)
            {
                int number = BarKegShelf.SlotCount - i; // 화면에 보이는 번호 (선반 왼쪽부터 1번)
                FermentationTank t = shelf.GetTank(i);
                string line;
                switch (shelf.GetState(i))
                {
                    case KegSlotState.Filled:
                        line = t != null && t.Recipe != null && t.PoursLeft > 0
                            ? BrewingUtil.F("kegs_shelf_line", number, t.Recipe.GetDisplayName(), t.PoursLeft, t.PoursMax)
                            : BrewingUtil.F("kegs_shelf_line_empty_tank", number);
                        break;
                    case KegSlotState.Reserved:
                        line = BrewingUtil.F("kegs_shelf_line_moving", number);
                        break;
                    default:
                        line = BrewingUtil.F("kegs_shelf_line_free", number);
                        break;
                }
                bool filled = shelf.IsFilled(i);
                int slot = i;
                AddRow(shelfList, shelfRow++, line, filled ? BrewingUtil.T("kegs_lower") : null,
                    filled && system != null && system.CanLower(i), () => { if (KegDeliverySystem.Instance != null) KegDeliverySystem.Instance.TryLower(slot); });
            }
        }

        if (statusText != null) statusText.text = busy ? BrewingUtil.T("kegs_busy") : BrewingUtil.T("kegs_hint");
    }

    // 선반에서 올릴 자리: 오른쪽부터 채운다 (0번이 맨 오른쪽, 기존 양조 화면과 같은 순서)
    private static int FreeSlot(BarKegShelf shelf)
    {
        if (shelf == null) return -1;
        for (int i = 0; i < BarKegShelf.SlotCount; i++) if (shelf.IsFree(i)) return i;
        return -1;
    }

    private static void Clear(RectTransform list)
    {
        if (list == null) return;
        for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
    }

    // 한 줄: 둥근 카드 위에 설명 글과 (있으면) 오른쪽 버튼
    private void AddRow(RectTransform list, int index, string text, string buttonText, bool enabled, UnityEngine.Events.UnityAction onClick)
    {
        if (list == null) return;
        Image card = NewImage("Row_" + index, list, cardColor, 16f);
        RectTransform rt = card.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, -(index * (RowHeight + RowGap)) - RowHeight);
        rt.offsetMax = new Vector2(0f, -(index * (RowHeight + RowGap)));

        TMP_Text label = NewText("Text", card.transform, text, 24f, textColor, TextAlignmentOptions.Left);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(20f, 0f);
        label.rectTransform.offsetMax = new Vector2(buttonText != null ? -(ButtonWidth + 24f) : -16f, 0f);

        if (buttonText == null) return;
        Image buttonImage = NewImage("Button", card.transform, enabled ? buttonColor : disabledColor, 12f);
        RectTransform brt = buttonImage.rectTransform;
        brt.anchorMin = new Vector2(1f, 0.5f);
        brt.anchorMax = new Vector2(1f, 0.5f);
        brt.pivot = new Vector2(1f, 0.5f);
        brt.anchoredPosition = new Vector2(-10f, 0f);
        brt.sizeDelta = new Vector2(ButtonWidth, RowHeight - 16f);
        TMP_Text buttonLabel = NewText("Text", buttonImage.transform, buttonText, 24f, enabled ? textColor : dimColor, TextAlignmentOptions.Center);
        buttonLabel.rectTransform.anchorMin = Vector2.zero;
        buttonLabel.rectTransform.anchorMax = Vector2.one;
        buttonLabel.rectTransform.offsetMin = buttonLabel.rectTransform.offsetMax = Vector2.zero;

        Button button = buttonImage.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.interactable = enabled;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None; // 키보드로는 눌리지 않는다 (태블릿의 다른 버튼과 같다)
        button.navigation = nav;
        button.onClick.AddListener(onClick);
        button.onClick.AddListener(() => signature = null); // 누르면 바로 다시 그린다
    }

    private void AddNote(RectTransform list, string text)
    {
        TMP_Text note = NewText("Note", list, text, 24f, dimColor, TextAlignmentOptions.TopLeft);
        RectTransform rt = note.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(8f, -RowHeight);
        rt.offsetMax = new Vector2(0f, 0f);
    }

    // radius = 모서리 반지름 (픽셀). 둥근 그림의 모서리는 64픽셀이다 (TestSceneSetupTool의 RoundedRectRadiusPx)
    private Image NewImage(string name, Transform parent, Color color, float radius)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.color = color;
        if (rounded != null)
        {
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 64f / Mathf.Max(1f, radius);
        }
        return image;
    }

    private TMP_Text NewText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        return tmp;
    }
}
