using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 양조 UI 매니저. 솥과 상호작용하면 레시피 선택 → 재료 투입 → 끓이는 중 상태 화면을,
/// 이송 기계와 상호작용하면 "솥 선택 → 발효통 선택 → 이송" 화면을 팝업한다.
/// UI는 코드로 만들기 때문에 프리팹이나 씬 배선이 필요 없다. 솥/기계의 상태가 바뀌면 자동으로 다시 그린다.
/// </summary>
public class BrewingUIManager : MonoBehaviour
{
    public static BrewingUIManager Instance { get; private set; }

    /// <summary>양조 UI가 열려 있는 동안 플레이어 이동/상호작용을 막는 데 쓴다.</summary>
    public static bool IsOpen { get; private set; }

    [SerializeField] private TMP_FontAsset font;

    private enum Mode { None, Kettle, Transfer }

    private Mode mode = Mode.None;
    private BoilKettle activeKettle;
    private TransferMachine activeMachine;

    // 이송 화면의 선택 상태
    private BoilKettle selectedKettle;
    private FermentationTank selectedTank;
    private string feedback = string.Empty;

    // UI 오브젝트
    private GameObject canvasObj;
    private TextMeshProUGUI titleText;
    private RectTransform content;
    private TextMeshProUGUI feedbackText;

    // 끓이는 중 화면에서 매 프레임 갱신하는 요소
    private TextMeshProUGUI liveText;
    private Image liveFill;

    private string lastSignature;
    private float nextCheckTime;

    private static readonly Color PanelColor = new Color(0.12f, 0.1f, 0.09f, 0.97f);
    private static readonly Color ButtonColor = new Color(0.3f, 0.23f, 0.17f, 1f);
    private static readonly Color SelectedColor = new Color(0.55f, 0.4f, 0.15f, 1f);
    private static readonly Color HeaderColor = new Color(1f, 0.82f, 0.45f, 1f);

    public void SetFont(TMP_FontAsset newFont)
    {
        font = newFont;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsOpen = false;
        }
        if (canvasObj != null) Destroy(canvasObj);
    }

    // ═══════════════════════════════════════════════════════════
    //  열기 / 닫기
    // ═══════════════════════════════════════════════════════════

    public void OpenKettle(BoilKettle kettle)
    {
        if (kettle == null) return;

        mode = Mode.Kettle;
        activeKettle = kettle;
        Show();
    }

    public void OpenTransfer(TransferMachine machine)
    {
        if (machine == null) return;

        mode = Mode.Transfer;
        activeMachine = machine;
        selectedKettle = null;
        selectedTank = null;
        feedback = string.Empty;
        Show();
    }

    public void Close()
    {
        mode = Mode.None;
        activeKettle = null;
        activeMachine = null;
        IsOpen = false;
        if (canvasObj != null) canvasObj.SetActive(false);
    }

    private void Show()
    {
        EnsureBuilt();
        canvasObj.SetActive(true);
        IsOpen = true;
        lastSignature = null;
        Rebuild();
    }

    private void Update()
    {
        if (!IsOpen) return;

        // 일시정지 메뉴가 없는 환경에서만 여기서 ESC를 처리한다 (평소에는 PauseManager가 먼저 닫아 준다)
        if (Input.GetKeyDown(KeyCode.Escape) && PauseManager.Instance == null)
        {
            Close();
            return;
        }

        // 끓이는 중 화면은 시간/진행바를 매 프레임 갱신
        UpdateLive();

        // 상태가 바뀌었을 때만 화면을 다시 그린다 (스크롤 위치 등이 불필요하게 초기화되지 않게)
        if (Time.unscaledTime >= nextCheckTime)
        {
            nextCheckTime = Time.unscaledTime + 0.2f;
            string signature = BuildSignature();
            if (signature != lastSignature) Rebuild();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  화면 구성
    // ═══════════════════════════════════════════════════════════

    private void Rebuild()
    {
        if (!IsOpen) return;

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Transform child = content.GetChild(i);
            child.SetParent(null);
            Destroy(child.gameObject);
        }
        liveText = null;
        liveFill = null;

        if (mode == Mode.Kettle && activeKettle != null) BuildKettleScreen(activeKettle);
        else if (mode == Mode.Transfer && activeMachine != null) BuildTransferScreen(activeMachine);

        if (feedbackText != null) feedbackText.text = feedback;
        lastSignature = BuildSignature();
    }

    // ── 솥 화면 ────────────────────────────────────────────────

    private void BuildKettleScreen(BoilKettle kettle)
    {
        titleText.text = kettle.kettleName;

        switch (kettle.State)
        {
            case KettleState.Empty:
                BuildRecipeList(kettle);
                break;
            case KettleState.Loading:
                BuildIngredientScreen(kettle);
                break;
            case KettleState.Boiling:
                BuildBoilingScreen(kettle);
                break;
            default:
                BuildDoneScreen(kettle);
                break;
        }
    }

    // 레시피 선택: 카테고리(맥주/와인/위스키)별로 묶어서 보여준다
    private void BuildRecipeList(BoilKettle kettle)
    {
        AddText("레시피를 선택하세요", 26, HeaderColor, 40);

        BrewRecipe[] recipes = BrewRecipe.LoadAll();
        if (recipes.Length == 0)
        {
            AddText("사용할 수 있는 레시피가 없습니다.\n(Assets/Resources/Recipes 폴더에 레시피 에셋이 필요합니다)", 22, Color.white, 80);
            return;
        }

        foreach (BrewCategory category in System.Enum.GetValues(typeof(BrewCategory)))
        {
            bool headerAdded = false;
            foreach (BrewRecipe recipe in recipes)
            {
                if (recipe.category != category) continue;

                if (!headerAdded)
                {
                    AddText(BrewRecipe.GetCategoryLabel(category), 24, HeaderColor, 36);
                    headerAdded = true;
                }

                BrewRecipe captured = recipe;
                AddButton(BuildRecipeLabel(recipe), 56, () =>
                {
                    kettle.SelectRecipe(captured);
                    Rebuild();
                });
            }
        }
    }

    private static string BuildRecipeLabel(BrewRecipe recipe)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(recipe.GetDisplayName()).Append("   ");
        for (int i = 0; i < recipe.ingredients.Count; i++)
        {
            IngredientRequirement req = recipe.ingredients[i];
            if (req.item == null) continue;
            if (i > 0) sb.Append(", ");
            sb.Append(req.item.itemName).Append(" x").Append(req.amount);
        }
        sb.Append("   (끓임 ").Append(Mathf.CeilToInt(recipe.boilSeconds)).Append("초 / 발효 ")
          .Append(Mathf.CeilToInt(recipe.fermentSeconds)).Append("초)");
        return sb.ToString();
    }

    // 재료 투입: 재료마다 "투입량/필요량 (보유 수)"과 [+1] [전부] 버튼. 다 채우면 자동으로 끓이기 시작
    private void BuildIngredientScreen(BoilKettle kettle)
    {
        BrewRecipe recipe = kettle.Recipe;
        AddText($"{recipe.GetDisplayName()} — 재료를 넣으세요", 26, HeaderColor, 40);
        if (!string.IsNullOrEmpty(recipe.description)) AddText(recipe.description, 20, Color.white, 40);

        foreach (IngredientRequirement req in recipe.ingredients)
        {
            if (req.item == null) continue;

            ItemData item = req.item;
            int loadedAmount = kettle.GetLoadedAmount(item);
            int owned = InventoryManager.Instance != null ? InventoryManager.Instance.GetItemCount(item) : 0;
            bool canAdd = loadedAmount < req.amount && owned > 0;

            RectTransform row = AddRow(52);
            AddRowText(row, $"{item.itemName}   {loadedAmount} / {req.amount}   (보유 {owned})", 24);
            AddRowButton(row, "+1", 90, canAdd, () => { kettle.TryLoadIngredient(item, 1); Rebuild(); });
            AddRowButton(row, "전부", 90, canAdd, () => { kettle.TryLoadIngredient(item, req.amount); Rebuild(); });
        }

        AddText(string.Empty, 12, Color.white, 14);
        AddButton("취소 (넣은 재료 돌려받기)", 50, () =>
        {
            if (!kettle.CancelLoading()) SetFeedback("인벤토리가 가득 차서 재료를 돌려줄 수 없습니다.");
            Rebuild();
        });
    }

    // 끓이는 중: 레시피 대신 현재 상태(남은 시간, 진행바)를 보여준다
    private void BuildBoilingScreen(BoilKettle kettle)
    {
        AddText($"{kettle.Recipe.GetDisplayName()} 끓이는 중", 28, HeaderColor, 44);
        liveText = AddText(string.Empty, 26, Color.white, 44);
        liveFill = AddProgressBar(30);
        AddText("끓이는 동안 다른 솥도 사용할 수 있습니다.", 20, new Color(0.8f, 0.8f, 0.8f), 40);
        UpdateLive();
    }

    private void BuildDoneScreen(BoilKettle kettle)
    {
        AddText($"{kettle.Recipe.GetDisplayName()} 원액 완료", 28, HeaderColor, 44);
        AddText("원액이 솥에 보관되어 있습니다.\n이송 기계에서 발효통으로 보내면 솥이 비워집니다.", 24, Color.white, 90);
    }

    private void UpdateLive()
    {
        if (mode != Mode.Kettle || activeKettle == null || activeKettle.State != KettleState.Boiling) return;

        if (liveText != null)
            liveText.text = $"남은 시간 {BrewingUtil.FormatSeconds(activeKettle.RemainingSeconds)}";
        if (liveFill != null)
            liveFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(activeKettle.BoilProgress), 1f);
    }

    // ── 이송 기계 화면 ──────────────────────────────────────────

    private void BuildTransferScreen(TransferMachine machine)
    {
        titleText.text = "이송 기계";

        // 선택이 더 이상 유효하지 않으면 해제
        if (selectedKettle != null && !selectedKettle.HasWort) selectedKettle = null;
        if (selectedTank != null && !selectedTank.IsEmpty) selectedTank = null;

        AddText("1) 보낼 솥 선택 (끓이기 완료된 솥)", 24, HeaderColor, 36);
        foreach (BoilKettle kettle in machine.Kettles)
        {
            BoilKettle k = kettle;
            bool ready = k.HasWort;
            string label = $"{k.kettleName}: {SimpleKettleStatus(k)}";
            AddButton(label, 48, ready, k == selectedKettle, () => { selectedKettle = k; feedback = string.Empty; Rebuild(); });
        }

        AddText("2) 받을 발효통 선택 (빈 통)", 24, HeaderColor, 36);
        AddTankGrid(machine);

        bool canTransfer = machine.CanTransfer(selectedKettle, selectedTank);
        AddText(string.Empty, 12, Color.white, 14);
        AddButton("이송 시작", 56, canTransfer, false, () =>
        {
            string recipeName = selectedKettle.Recipe.GetDisplayName();
            string tankName = selectedTank.tankName;
            if (machine.TryTransfer(selectedKettle, selectedTank))
            {
                feedback = $"{recipeName} 원액을 {tankName}(으)로 보냈습니다. 발효가 시작됩니다.";
                selectedKettle = null;
                selectedTank = null;
            }
            else
            {
                feedback = "이송에 실패했습니다.";
            }
            Rebuild();
        });
    }

    private static string SimpleKettleStatus(BoilKettle kettle)
    {
        switch (kettle.State)
        {
            case KettleState.Loading: return "재료 투입 중";
            case KettleState.Boiling: return $"{kettle.Recipe.GetDisplayName()} 끓이는 중 ({BrewingUtil.FormatSeconds(kettle.RemainingSeconds)})";
            case KettleState.Done: return $"{kettle.Recipe.GetDisplayName()} 원액 완료";
            default: return "비어 있음";
        }
    }

    private void AddTankGrid(TransferMachine machine)
    {
        const int Columns = 4;
        const float CellH = 52f;
        const float Spacing = 6f;

        IReadOnlyList<FermentationTank> tanks = machine.Tanks;
        int rows = Mathf.Max(1, Mathf.CeilToInt(tanks.Count / (float)Columns));

        GameObject gridObj = new GameObject("TankGrid", typeof(RectTransform));
        gridObj.transform.SetParent(content, false);
        LayoutElement le = gridObj.AddComponent<LayoutElement>();
        le.preferredHeight = rows * (CellH + Spacing);

        GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        grid.cellSize = new Vector2(158f, CellH);
        grid.spacing = new Vector2(Spacing, Spacing);

        foreach (FermentationTank tank in tanks)
        {
            FermentationTank t = tank;
            string label = $"{t.tankName}\n{t.GetListStatus()}";
            CreateButton(gridObj.transform, label, 20, t.IsEmpty, t == selectedTank, () =>
            {
                selectedTank = t;
                feedback = string.Empty;
                Rebuild();
            });
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  갱신 감지
    // ═══════════════════════════════════════════════════════════

    // 화면을 다시 그려야 하는지 판단하는 "상태 지문". 끓이는 중의 남은 시간처럼 매 프레임 바뀌는 값은 넣지 않는다.
    private string BuildSignature()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(mode);

        if (mode == Mode.Kettle && activeKettle != null)
        {
            sb.Append('|').Append(activeKettle.State);
            if (activeKettle.Recipe != null)
            {
                sb.Append('|').Append(activeKettle.Recipe.name);
                foreach (IngredientRequirement req in activeKettle.Recipe.ingredients)
                {
                    if (req.item == null) continue;
                    int owned = InventoryManager.Instance != null ? InventoryManager.Instance.GetItemCount(req.item) : 0;
                    sb.Append('|').Append(activeKettle.GetLoadedAmount(req.item)).Append('/').Append(owned);
                }
            }
        }
        else if (mode == Mode.Transfer && activeMachine != null)
        {
            foreach (BoilKettle k in activeMachine.Kettles)
                sb.Append('|').Append(k.State).Append(k == selectedKettle ? "*" : string.Empty);
            foreach (FermentationTank t in activeMachine.Tanks)
                sb.Append('|').Append(t.State).Append(t == selectedTank ? "*" : string.Empty);
        }

        sb.Append('|').Append(feedback);
        return sb.ToString();
    }

    private void SetFeedback(string message)
    {
        feedback = message;
        if (feedbackText != null) feedbackText.text = message;
    }

    // ═══════════════════════════════════════════════════════════
    //  UI 생성 도우미
    // ═══════════════════════════════════════════════════════════

    private void EnsureBuilt()
    {
        if (canvasObj != null) return;

        canvasObj = new GameObject("BrewingUI_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110; // HUD(100)보다 위

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // 화면 전체를 덮는 어두운 배경 (뒤쪽 클릭 차단)
        Image dim = CreateImage("Dim", canvasObj.transform, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        Image panel = CreateImage("Panel", canvasObj.transform, PanelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(780f, 760f);

        // 제목
        titleText = CreateText("Title", panel.transform, string.Empty, 34, HeaderColor, TextAlignmentOptions.Center);
        RectTransform titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(0f, 64f);
        titleRect.anchoredPosition = new Vector2(0f, -8f);

        // 스크롤 영역 (목록이 길어져도 스크롤)
        Image viewport = CreateImage("Viewport", panel.transform, new Color(0f, 0f, 0f, 0.25f));
        RectTransform viewportRect = viewport.rectTransform;
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(20f, 120f);
        viewportRect.offsetMax = new Vector2(-20f, -76f);
        viewport.gameObject.AddComponent<RectMask2D>();

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        content = contentObj.GetComponent<RectTransform>();
        content.SetParent(viewport.transform, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        VerticalLayoutGroup layout = contentObj.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = contentObj.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewportRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        // 하단: 알림 글자 + 닫기 버튼
        feedbackText = CreateText("Feedback", panel.transform, string.Empty, 22, new Color(1f, 0.9f, 0.6f), TextAlignmentOptions.Center);
        RectTransform fbRect = feedbackText.rectTransform;
        fbRect.anchorMin = new Vector2(0f, 0f);
        fbRect.anchorMax = new Vector2(1f, 0f);
        fbRect.pivot = new Vector2(0.5f, 0f);
        fbRect.sizeDelta = new Vector2(-40f, 50f);
        fbRect.anchoredPosition = new Vector2(0f, 62f);

        Button close = CreateButton(panel.transform, "닫기 (ESC)", 26, true, false, Close);
        RectTransform closeRect = close.GetComponent<RectTransform>();
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0f);
        closeRect.pivot = new Vector2(0.5f, 0f);
        closeRect.sizeDelta = new Vector2(240f, 48f);
        closeRect.anchoredPosition = new Vector2(0f, 10f);
    }

    private Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private Button CreateButton(Transform parent, string label, float fontSize, bool interactable, bool selected, UnityAction onClick)
    {
        GameObject obj = new GameObject("Button", typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        Image image = obj.AddComponent<Image>();
        image.color = Color.white;

        Button button = obj.AddComponent<Button>();
        button.targetGraphic = image;

        Color normal = selected ? SelectedColor : ButtonColor;
        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = Color.Lerp(normal, Color.white, 0.2f);
        colors.pressedColor = Color.Lerp(normal, Color.black, 0.2f);
        colors.selectedColor = normal;
        colors.disabledColor = new Color(0.17f, 0.15f, 0.14f, 0.85f);
        button.colors = colors;
        button.interactable = interactable;
        if (onClick != null) button.onClick.AddListener(onClick);

        TextMeshProUGUI text = CreateText("Label", obj.transform, label, fontSize, interactable ? Color.white : new Color(0.55f, 0.55f, 0.55f), TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return button;
    }

    private TextMeshProUGUI AddText(string text, float size, Color color, float height)
    {
        TextMeshProUGUI tmp = CreateText("Text", content, text, size, color, TextAlignmentOptions.Left);
        LayoutElement le = tmp.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        return tmp;
    }

    private Button AddButton(string label, float height, UnityAction onClick)
    {
        return AddButton(label, height, true, false, onClick);
    }

    private Button AddButton(string label, float height, bool interactable, bool selected, UnityAction onClick)
    {
        Button button = CreateButton(content, label, 22, interactable, selected, onClick);
        LayoutElement le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        return button;
    }

    private RectTransform AddRow(float height)
    {
        GameObject obj = new GameObject("Row", typeof(RectTransform));
        obj.transform.SetParent(content, false);
        HorizontalLayoutGroup h = obj.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        return obj.GetComponent<RectTransform>();
    }

    private void AddRowText(RectTransform row, string text, float size)
    {
        TextMeshProUGUI tmp = CreateText("RowText", row, text, size, Color.white, TextAlignmentOptions.Left);
        LayoutElement le = tmp.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
    }

    private void AddRowButton(RectTransform row, string label, float width, bool interactable, UnityAction onClick)
    {
        Button button = CreateButton(row, label, 22, interactable, false, onClick);
        LayoutElement le = button.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
    }

    private Image AddProgressBar(float height)
    {
        Image back = CreateImage("ProgressBack", content, new Color(0.2f, 0.18f, 0.16f, 1f));
        LayoutElement le = back.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;

        Image fill = CreateImage("ProgressFill", back.transform, new Color(1f, 0.55f, 0.15f, 1f));
        RectTransform r = fill.rectTransform;
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(0f, 1f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return fill;
    }
}
