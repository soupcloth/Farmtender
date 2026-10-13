using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 양조 UI 매니저. 발효가 끝난 발효통과 상호작용하면 바 선반 자리 선택 화면을,
/// 솥과 상호작용하면 솥의 상태에 맞는 화면을 팝업한다:
/// 빈 솥 → 레시피 카드 선택, 재료 투입 중 → 재료 슬롯, 끓이는 중 → 진행 상태, 원액 완료 → 보낼 발효통 선택(이송).
/// UI는 코드로 만들기 때문에 프리팹이나 씬 배선이 필요 없다. 모든 글자는 LocalizationManager에서 가져오며,
/// 솥/발효통 상태나 언어가 바뀌면 자동으로 다시 그린다.
/// </summary>
public class BrewingUIManager : MonoBehaviour
{
    public static BrewingUIManager Instance { get; private set; }

    /// <summary>양조 UI가 열려 있는 동안 플레이어 이동/상호작용을 막는 데 쓴다.</summary>
    public static bool IsOpen { get; private set; }

    [SerializeField] private TMP_FontAsset font;

    private BoilKettle activeKettle;

    // 바 선반 화면 (shelfMode가 None이 아니면 솥 화면 대신 이 화면을 그린다)
    //  SendUp: 지하의 발효통(activeTank)을 올려 보낼 자리를 고른다. 선반이 가득 차 있으면 먼저 내릴 통을 고른다.
    //  Lower : 선반의 발효통 가운데 지하로 내릴 통을 고른다 (펍에서 선반과 상호작용했을 때. 태블릿도 이 화면을 쓸 수 있다).
    private enum ShelfMode { None, SendUp, Lower }
    private ShelfMode shelfMode = ShelfMode.None;
    private FermentationTank activeTank;
    private int selectedSlot = -1;

    // 이송(원액 완료) 화면의 선택 상태
    private FermentationTank selectedTank;
    private string feedback = string.Empty;

    // UI 오브젝트
    private GameObject canvasObj;
    private RectTransform panelRect;
    private TextMeshProUGUI titleText;
    private RectTransform content;
    private TextMeshProUGUI feedbackText;
    private TextMeshProUGUI closeHint;

    // 매 프레임 갱신하는 요소
    private TextMeshProUGUI liveText;
    private Image liveFill;
    private RectTransform liveIcon;
    private readonly List<KeyValuePair<FermentationTank, TextMeshProUGUI>> liveTankTexts = new List<KeyValuePair<FermentationTank, TextMeshProUGUI>>();

    // 점화 미니게임 (솥이 Igniting일 때만 존재)
    private IgnitionMinigame ignition;
    private Image ignitionFill;
    private Image ignitionZone;
    private RectTransform ignitionNeedle; // 지금 어디까지 찼는지 보여 주는 바늘 (노란 구간 위에 그려진다)
    private TextMeshProUGUI ignitionRound;
    private readonly List<Image> ignitionDots = new List<Image>();
    private float ignitionZoneStart = -1f;

    private string lastSignature;
    private float nextCheckTime;
    private float openTime;

    // ── 색상 팔레트 (나무 + 구리 톤) ──
    private static readonly Color Outline = new Color(0.10f, 0.06f, 0.04f, 1f);
    private static readonly Color WoodFrame = new Color(0.50f, 0.33f, 0.18f, 1f);
    private static readonly Color PanelFill = new Color(0.21f, 0.15f, 0.11f, 0.98f);
    private static readonly Color CardFill = new Color(0.30f, 0.22f, 0.15f, 1f);
    private static readonly Color SlotFill = new Color(0.14f, 0.10f, 0.08f, 1f);
    private static readonly Color Gold = new Color(1f, 0.80f, 0.36f, 1f);
    private static readonly Color Cream = new Color(0.97f, 0.92f, 0.80f, 1f);
    private static readonly Color Muted = new Color(0.72f, 0.64f, 0.52f, 1f);
    private static readonly Color Good = new Color(0.45f, 0.80f, 0.40f, 1f);
    private static readonly Color Bad = new Color(0.92f, 0.38f, 0.32f, 1f);
    private static readonly Color Amber = new Color(0.95f, 0.60f, 0.18f, 1f);
    private static readonly Color Blue = new Color(0.40f, 0.70f, 0.95f, 1f);
    private static readonly Color ButtonGreen = new Color(0.30f, 0.52f, 0.26f, 1f);
    private static readonly Color ButtonBrown = new Color(0.42f, 0.29f, 0.18f, 1f);
    private static readonly Color ButtonRed = new Color(0.62f, 0.22f, 0.18f, 1f);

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

        activeKettle = kettle;
        shelfMode = ShelfMode.None;
        activeTank = null;
        selectedSlot = -1;
        selectedTank = null;
        feedback = string.Empty;
        ignition = null; // 다시 열면 점화 미니게임은 처음부터

        EnsureBuilt();
        canvasObj.SetActive(true);
        IsOpen = true;
        openTime = Time.unscaledTime;
        panelRect.localScale = Vector3.one * 0.9f;
        lastSignature = null;
        Rebuild();
    }

    /// <summary>
    /// 지하의 발효통을 바 선반의 어느 자리로 올려 보낼지 고르는 화면을 연다.
    /// 선반이 가득 차 있으면 같은 화면이 "먼저 내릴 통 고르기"로 바뀐다.
    /// 실제 이동은 KegDeliverySystem이 한다 (이 화면은 고르는 역할만 한다).
    /// </summary>
    public void OpenDelivery(FermentationTank tank)
    {
        if (tank == null || !tank.IsReadyToShip) return;
        OpenShelfScreen(ShelfMode.SendUp, tank, -1);
    }

    /// <summary>
    /// 바 선반의 발효통 가운데 지하로 내릴 통을 고르는 화면을 연다. preselectSlot(0 = 맨 오른쪽)이 미리 선택된다.
    /// 통이 비어 있든 술이 남아 있든 내릴 수 있다.
    /// </summary>
    public void OpenLowering(int preselectSlot)
    {
        OpenShelfScreen(ShelfMode.Lower, null, preselectSlot);
    }

    private void OpenShelfScreen(ShelfMode mode, FermentationTank tank, int preselectSlot)
    {
        activeKettle = null;
        shelfMode = mode;
        activeTank = tank;
        selectedSlot = preselectSlot;
        selectedTank = null;
        feedback = string.Empty;
        ignition = null;

        EnsureBuilt();
        canvasObj.SetActive(true);
        IsOpen = true;
        openTime = Time.unscaledTime;
        panelRect.localScale = Vector3.one * 0.9f;
        lastSignature = null;
        Rebuild();
    }

    public void Close()
    {
        activeKettle = null;
        shelfMode = ShelfMode.None;
        activeTank = null;
        selectedSlot = -1;
        ignition = null;
        IsOpen = false;
        if (canvasObj != null) canvasObj.SetActive(false);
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

        // 열릴 때 살짝 커지며 나타나는 연출
        float pop = Mathf.Clamp01((Time.unscaledTime - openTime) / 0.12f);
        panelRect.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - (1f - pop) * (1f - pop));

        UpdateLive();
        UpdateIgnition();
        if (!IsOpen || (activeKettle == null && shelfMode == ShelfMode.None)) return;

        // 상태(또는 언어)가 바뀌었을 때만 화면을 다시 그린다
        if (Time.unscaledTime >= nextCheckTime)
        {
            nextCheckTime = Time.unscaledTime + 0.2f;
            if (BuildSignature() != lastSignature) Rebuild();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  화면 구성
    // ═══════════════════════════════════════════════════════════

    private void Rebuild()
    {
        if (!IsOpen || (activeKettle == null && shelfMode == ShelfMode.None)) return;

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Transform child = content.GetChild(i);
            child.SetParent(null);
            Destroy(child.gameObject);
        }
        liveText = null;
        liveFill = null;
        liveIcon = null;
        liveTankTexts.Clear();
        ignitionFill = null;
        ignitionZone = null;
        ignitionNeedle = null;
        ignitionRound = null;
        ignitionDots.Clear();
        ignitionZoneStart = -1f;
        if (activeKettle == null || activeKettle.State != KettleState.Igniting) ignition = null;

        if (shelfMode != ShelfMode.None)
        {
            // 올려 보내려던 통의 상태가 바뀌었으면(이미 보냄 등) 화면을 닫는다
            if (shelfMode == ShelfMode.SendUp && (activeTank == null || !activeTank.IsReadyToShip))
            {
                Close();
                return;
            }

            titleText.text = shelfMode == ShelfMode.SendUp ? activeTank.DisplayName : BrewingUtil.T("brew_ui_shelf_title");
            closeHint.text = BrewingUtil.T("brew_ui_close");
            BuildShelfScreen();
            feedbackText.text = feedback;
            lastSignature = BuildSignature();
            return;
        }

        BoilKettle kettle = activeKettle;
        titleText.text = kettle.DisplayName;
        closeHint.text = BrewingUtil.T("brew_ui_close");

        switch (kettle.State)
        {
            case KettleState.Empty:
                BuildRecipeScreen(kettle);
                break;
            case KettleState.Loading:
                BuildIngredientScreen(kettle);
                break;
            case KettleState.Igniting:
                BuildIgnitionScreen(kettle);
                break;
            case KettleState.Boiling:
                BuildBoilingScreen(kettle);
                break;
            case KettleState.Transferring:
                Close(); // 이송 연출 중에는 UI를 띄우지 않는다
                return;
            default:
                BuildTransferScreen(kettle);
                break;
        }

        feedbackText.text = feedback;
        lastSignature = BuildSignature();
    }

    // ── 0) 바 선반: 올려 보낼 자리 고르기 / 내릴 통 고르기 ─────────

    private void BuildShelfScreen()
    {
        KegDeliverySystem system = KegDeliverySystem.Instance;
        BarKegShelf shelf = system != null ? system.Shelf : BarKegShelf.Instance;

        // 지금 고르는 것이 "빈 자리"인지 "내릴 통"인지:
        //  - 내리기 화면이면 항상 내릴 통
        //  - 올려 보내기 화면이면 빈 자리. 단, 선반이 가득 차 있으면 먼저 내릴 통을 고른다 (그 자리로 올라간다)
        bool sendUp = shelfMode == ShelfMode.SendUp;
        bool pickTankToLower = !sendUp || (shelf != null && !shelf.HasFreeSlot());

        string subtitle;
        if (!sendUp) subtitle = BrewingUtil.T("brew_ui_choose_lower");
        else if (pickTankToLower) subtitle = BrewingUtil.T("brew_ui_shelf_full");
        else subtitle = BrewingUtil.T("brew_ui_choose_slot");

        if (sendUp)
        {
            BrewRecipe recipe = activeTank.Recipe;
            RecipeBanner(recipe, BrewingUtil.F("brew_tank_ready", recipe.GetDisplayName()), subtitle);
        }
        else
        {
            Header(subtitle);
        }

        if (system == null || shelf == null)
        {
            Place(Text("NoShelf", content, BrewingUtil.T("brew_ui_no_shelf"), 24, Cream, TextAlignmentOptions.Center).rectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 60f));
            return;
        }

        // 고를 수 없게 된 자리는 선택을 푼다
        if (selectedSlot >= 0)
        {
            bool stillValid = pickTankToLower ? shelf.IsFilled(selectedSlot) : shelf.IsFree(selectedSlot);
            if (!stillValid) selectedSlot = -1;
        }

        // 선반과 같은 배치: 화면 오른쪽이 1번 자리, 왼쪽이 4번 자리
        GameObject rowObj = new GameObject("Slots", typeof(RectTransform));
        RectTransform row = rowObj.GetComponent<RectTransform>();
        row.SetParent(content, false);
        Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(800f, 200f));
        HorizontalLayoutGroup h = rowObj.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 20f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        for (int slot = BarKegShelf.SlotCount - 1; slot >= 0; slot--)
            BuildShelfSlotTile(row, shelf, slot, pickTankToLower);

        // 실행 버튼: 올리기 / 내리기 / 내리고 올리기
        string buttonLabel;
        bool canRun;
        if (!sendUp)
        {
            buttonLabel = BrewingUtil.T("brew_ui_lower");
            canRun = selectedSlot >= 0 && system.CanLower(selectedSlot);
        }
        else if (pickTankToLower)
        {
            buttonLabel = BrewingUtil.T("brew_ui_swap");
            canRun = selectedSlot >= 0 && system.CanSwap(activeTank, selectedSlot);
        }
        else
        {
            buttonLabel = BrewingUtil.T("brew_ui_send");
            canRun = selectedSlot >= 0 && system.CanSendUp(activeTank, selectedSlot);
        }

        RectTransform run = TextButton(content, buttonLabel, 26, ButtonGreen, canRun, () =>
        {
            bool started;
            if (!sendUp) started = system.TryLower(selectedSlot);
            else if (pickTankToLower) started = system.TrySwap(activeTank, selectedSlot);
            else started = system.TrySendUp(activeTank, selectedSlot);

            // 시작되면 화면을 닫고 컨베이어 벨트 연출(KegDeliverySystem)을 보여준다
            if (started)
            {
                Close();
                return;
            }

            feedback = BrewingUtil.T("brew_ui_send_failed");
            selectedSlot = -1;
            Rebuild();
        });
        Place(run, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 56f));

        // 벨트가 다른 통을 옮기는 중이면 이유를 알려 준다
        if (system.IsBusy)
        {
            Place(Text("Busy", content, BrewingUtil.T("brew_ui_belt_busy"), 20, Amber, TextAlignmentOptions.Center).rectTransform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 72f), new Vector2(760f, 30f));
        }
    }

    // pickFilled: true면 통이 놓인 자리를 고르는 화면(내리기), false면 빈 자리를 고르는 화면(올리기)
    private void BuildShelfSlotTile(Transform parent, BarKegShelf shelf, int slot, bool pickFilled)
    {
        KegSlotState state = shelf.GetState(slot);
        bool selectable = pickFilled ? shelf.IsFilled(slot) : state == KegSlotState.Empty;
        bool selected = slot == selectedSlot;

        Color border = selected ? Gold : (selectable ? Good : (state == KegSlotState.Reserved ? Amber : WoodFrame));
        Color fill = selectable ? CardFill : SlotFill;

        Image tile = Frame("ShelfSlot", parent, border, fill, selected ? 5f : 3f);
        Outer(tile).sizeDelta = new Vector2(170f, 200f);
        int captured = slot;
        MakeButton(tile, fill, selectable, () =>
        {
            selectedSlot = captured;
            feedback = string.Empty;
            Rebuild();
        });
        Transform t = tile.transform;

        Place(Text("Number", t, (slot + 1).ToString(), 40, selectable ? Cream : Muted, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(160f, 48f));

        FermentationTank tank = shelf.GetTank(slot);
        BrewRecipe recipe = tank != null ? tank.Recipe : null;
        if (state == KegSlotState.Filled && recipe != null)
        {
            Image iconSlot = Frame("IconSlot", t, Outline, SlotFill, 2f);
            Place(Outer(iconSlot), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(64f, 64f));
            Icon(iconSlot.transform, recipe.resultItem, 6f);
        }

        string status;
        if (state == KegSlotState.Filled)
        {
            string id = tank != null ? tank.tankId : string.Empty;
            // 예: "T03 맥주 12/15" (남은 횟수/가득 찼을 때 횟수). 빈 통은 "T03 비어 있음"
            string drink = recipe != null
                ? recipe.GetDisplayName() + " " + tank.PoursLeft + "/" + tank.PoursMax
                : BrewingUtil.T("brew_status_empty");
            status = id + " " + drink;
        }
        else if (state == KegSlotState.Reserved) status = BrewingUtil.T("brew_ui_slot_reserved");
        else status = BrewingUtil.T("brew_ui_slot_empty");

        Place(Text("Status", t, status, 20, selectable ? Good : Muted, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(160f, 28f));
    }

    // ── 1) 레시피 선택: 카드 그리드 ─────────────────────────────

    private void BuildRecipeScreen(BoilKettle kettle)
    {
        Header(BrewingUtil.T("brew_ui_select_recipe"));

        BrewRecipe[] recipes = BrewRecipe.LoadAll();
        if (recipes.Length == 0)
        {
            Place(Text("Empty", content, BrewingUtil.T("brew_ui_no_recipes"), 24, Cream, TextAlignmentOptions.Center).rectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 60f));
            return;
        }

        GameObject gridObj = new GameObject("RecipeGrid", typeof(RectTransform));
        RectTransform gridRect = gridObj.GetComponent<RectTransform>();
        gridRect.SetParent(content, false);
        gridRect.anchorMin = new Vector2(0f, 0f);
        gridRect.anchorMax = new Vector2(1f, 1f);
        gridRect.offsetMin = new Vector2(0f, 0f);
        gridRect.offsetMax = new Vector2(0f, -56f);

        GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(270f, 196f);
        grid.spacing = new Vector2(16f, 16f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperCenter;

        foreach (BrewCategory category in System.Enum.GetValues(typeof(BrewCategory)))
        {
            foreach (BrewRecipe recipe in recipes)
            {
                if (recipe.category == category) BuildRecipeCard(gridRect, kettle, recipe);
            }
        }
    }

    private void BuildRecipeCard(Transform parent, BoilKettle kettle, BrewRecipe recipe)
    {
        Color accent = CategoryColor(recipe.category);
        Image card = Frame("RecipeCard", parent, accent, CardFill, 3f);
        BrewRecipe captured = recipe;
        MakeButton(card, CardFill, true, () =>
        {
            kettle.SelectRecipe(captured);
            Rebuild();
        });
        Transform c = card.transform;

        // 결과물 아이콘
        Image slot = Frame("IconSlot", c, Outline, SlotFill, 2f);
        Place(Outer(slot), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(72f, 72f));
        Icon(slot.transform, recipe.resultItem, 8f);

        // 이름 + 카테고리 + 결과 수량
        Place(Text("Name", c, recipe.GetDisplayName(), 28, Cream, TextAlignmentOptions.Left).rectTransform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -12f), new Vector2(160f, 36f));
        Place(Text("Category", c, BrewRecipe.GetCategoryLabel(recipe.category) + "  " + BrewingUtil.F("brew_ui_pours", recipe.PourCount), 18, accent, TextAlignmentOptions.Left).rectTransform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -50f), new Vector2(160f, 26f));

        // 재료 칩 (보유량이 모자라면 빨간색)
        GameObject rowObj = new GameObject("Ingredients", typeof(RectTransform));
        RectTransform row = rowObj.GetComponent<RectTransform>();
        row.SetParent(c, false);
        Place(row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -98f), new Vector2(246f, 40f));
        HorizontalLayoutGroup h = rowObj.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 6f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        foreach (IngredientRequirement req in recipe.ingredients)
        {
            if (req.item == null) continue;
            int owned = InventoryManager.Instance != null ? InventoryManager.Instance.GetItemCount(req.item) : 0;

            Image chip = Frame("Chip", row, Outline, SlotFill, 2f);
            Outer(chip).sizeDelta = new Vector2(78f, 38f);
            RectTransform iconRect = Icon(chip.transform, req.item, 0f);
            if (iconRect != null) Place(iconRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(28f, 28f));
            Place(Text("Count", chip.transform, "x" + req.amount, 20, owned >= req.amount ? Cream : Bad, TextAlignmentOptions.Left).rectTransform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(40f, 30f));
        }

        // 시간
        Place(Text("Time", c, BrewingUtil.F("brew_ui_recipe_time", BrewRecipe.BoilHours.ToString("0.#"), recipe.fermentHours.ToString("0.#")),
                17, Muted, TextAlignmentOptions.Left).rectTransform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 10f), new Vector2(246f, 26f));
    }

    // ── 2) 재료 투입: 재료 슬롯을 눌러 하나씩, 또는 한 번에 ─────

    private void BuildIngredientScreen(BoilKettle kettle)
    {
        BrewRecipe recipe = kettle.Recipe;
        RecipeBanner(recipe, BrewingUtil.F("brew_ui_add_ingredients", recipe.GetDisplayName()), recipe.GetDescription());

        GameObject rowObj = new GameObject("Slots", typeof(RectTransform));
        RectTransform row = rowObj.GetComponent<RectTransform>();
        row.SetParent(content, false);
        Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(820f, 190f));
        HorizontalLayoutGroup h = rowObj.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 22f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        bool anyAddable = false;
        foreach (IngredientRequirement req in recipe.ingredients)
        {
            if (req.item == null) continue;

            ItemData item = req.item;
            int loadedAmount = kettle.GetLoadedAmount(item);
            int owned = InventoryManager.Instance != null ? InventoryManager.Instance.GetItemCount(item) : 0;
            bool complete = loadedAmount >= req.amount;
            bool canAdd = !complete && owned > 0;
            anyAddable |= canAdd;

            Color border = complete ? Good : (owned > 0 ? WoodFrame : Bad);
            Image slot = Frame("IngredientSlot", row, border, CardFill, 3f);
            Outer(slot).sizeDelta = new Vector2(150f, 190f);
            MakeButton(slot, CardFill, canAdd, () => { kettle.TryLoadIngredient(item, 1); Rebuild(); });
            Transform s = slot.transform;

            Image iconSlot = Frame("IconSlot", s, Outline, SlotFill, 2f);
            Place(Outer(iconSlot), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(76f, 76f));
            Icon(iconSlot.transform, item, 8f);

            Place(Text("Name", s, BrewingUtil.ItemName(item), 22, Cream, TextAlignmentOptions.Center).rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(140f, 28f));
            Place(Text("Count", s, loadedAmount + " / " + req.amount, 28, complete ? Good : Gold, TextAlignmentOptions.Center).rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(140f, 34f));
            Place(Text("Owned", s, BrewingUtil.F("brew_ui_owned", owned), 17, owned > 0 ? Muted : Bad, TextAlignmentOptions.Center).rectTransform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(140f, 24f));
        }

        Place(Text("Hint", content, BrewingUtil.T("brew_ui_tap_hint"), 18, Muted, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(800f, 26f));

        RectTransform addAll = TextButton(content, BrewingUtil.T("brew_ui_add_all"), 24, ButtonGreen, anyAddable, () =>
        {
            foreach (IngredientRequirement req in recipe.ingredients)
            {
                if (req.item != null) kettle.TryLoadIngredient(req.item, req.amount);
            }
            Rebuild();
        });
        Place(addAll, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 6f), new Vector2(260f, 52f));

        RectTransform cancel = TextButton(content, BrewingUtil.T("brew_ui_cancel"), 20, ButtonRed, true, () =>
        {
            if (!kettle.CancelLoading()) feedback = BrewingUtil.T("brew_ui_cancel_full");
            Rebuild();
        });
        Place(cancel, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 6f), new Vector2(340f, 52f));
    }

    // ── 2.5) 점화 미니게임: 노란 구간에서 스페이스, 3번 연속 ─────

    private void BuildIgnitionScreen(BoilKettle kettle)
    {
        if (ignition == null) ignition = new IgnitionMinigame();

        BrewRecipe recipe = kettle.Recipe;
        RecipeBanner(recipe, BrewingUtil.F("brew_ui_ignite_title", recipe.GetDisplayName()), BrewingUtil.T("brew_ui_ignite_desc"));

        // 성공 횟수 표시: 칸 3개 (성공하면 초록색)
        GameObject dotsObj = new GameObject("Dots", typeof(RectTransform));
        RectTransform dotsRect = dotsObj.GetComponent<RectTransform>();
        dotsRect.SetParent(content, false);
        Place(dotsRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(220f, 44f));
        HorizontalLayoutGroup h = dotsObj.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 16f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        for (int i = 0; i < IgnitionMinigame.RequiredHits; i++)
        {
            Image dot = Frame("Dot", dotsRect, Outline, SlotFill, 3f);
            Outer(dot).sizeDelta = new Vector2(44f, 44f);
            ignitionDots.Add(dot);
        }

        ignitionRound = Text("Round", content, string.Empty, 30, Cream, TextAlignmentOptions.Center);
        Place(ignitionRound.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(400f, 40f));

        // 바: 바탕 → 채워지는 부분 → 노란 구간 → 바늘.
        // 노란 구간이 채워지는 부분을 가리므로, 맨 위에 흰 바늘을 그려 현재 위치가 구간 안에서도 보이게 한다.
        Image bar = Frame("IgniteBar", content, Outline, SlotFill, 4f);
        Place(Outer(bar), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(700f, 64f));

        ignitionFill = Img("Fill", bar.transform, Blue);
        ignitionFill.rectTransform.anchorMin = Vector2.zero;
        ignitionFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        ignitionFill.rectTransform.offsetMin = Vector2.zero;
        ignitionFill.rectTransform.offsetMax = Vector2.zero;

        ignitionZone = Img("Zone", bar.transform, Gold);
        ignitionZone.rectTransform.offsetMin = Vector2.zero;
        ignitionZone.rectTransform.offsetMax = Vector2.zero;
        ignitionZoneStart = -1f; // 다음 프레임의 UpdateIgnition에서 위치를 잡는다

        // 바늘: 바보다 위아래로 조금 튀어나온 흰 막대 (어두운 테두리로 노란 구간 위에서도 또렷하게)
        Image needle = Frame("Needle", bar.transform, Outline, Color.white, 2f);
        ignitionNeedle = Outer(needle);
        ignitionNeedle.anchorMin = new Vector2(0f, 0f);
        ignitionNeedle.anchorMax = new Vector2(0f, 1f);
        ignitionNeedle.pivot = new Vector2(0.5f, 0.5f);
        ignitionNeedle.anchoredPosition = Vector2.zero;
        ignitionNeedle.sizeDelta = new Vector2(10f, 22f); // 폭 10, 위아래로 11씩 더 길게

        Place(Text("Hint", content, BrewingUtil.T("brew_ui_ignite_hint"), 26, Gold, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(700f, 36f));
    }

    // 점화 미니게임 진행: 입력, 시간 흐름, 화면 갱신, 결과 처리
    private void UpdateIgnition()
    {
        if (activeKettle == null || activeKettle.State != KettleState.Igniting || ignition == null) return;

        if (Input.GetKeyDown(KeyCode.Space)) ignition.Press();
        ignition.Tick(Time.unscaledDeltaTime);

        // 결과 처리: 성공하면 끓이기 화면, 실패하면 레시피 선택 화면으로 돌아간다
        if (ignition.Current == IgnitionMinigame.Result.Success)
        {
            ignition = null;
            feedback = string.Empty;
            activeKettle.CompleteIgnition();
            Rebuild();
            return;
        }
        if (ignition.Current == IgnitionMinigame.Result.Failed)
        {
            ignition = null;
            // 재료를 전부 돌려줄 자리가 없으면 솥은 점화 단계에 남고, 미니게임을 처음부터 다시 한다
            bool returned = activeKettle.FailIgnition();
            feedback = BrewingUtil.T(returned ? "brew_ui_ignite_failed" : "brew_ui_ignite_retry");
            Rebuild();
            return;
        }

        if (ignitionFill != null)
            ignitionFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ignition.Progress), 1f);

        if (ignitionNeedle != null)
        {
            float needleX = Mathf.Clamp01(ignition.Progress);
            ignitionNeedle.anchorMin = new Vector2(needleX, 0f);
            ignitionNeedle.anchorMax = new Vector2(needleX, 1f);
        }

        if (ignitionZone != null)
        {
            if (!Mathf.Approximately(ignitionZoneStart, ignition.ZoneStart))
            {
                ignitionZoneStart = ignition.ZoneStart;
                ignitionZone.rectTransform.anchorMin = new Vector2(ignition.ZoneStart, 0f);
                ignitionZone.rectTransform.anchorMax = new Vector2(ignition.ZoneEnd, 1f);
            }
            // 성공한 순간에는 구간이 초록색으로 반짝인다
            ignitionZone.color = ignition.IsPausedOnHit ? Good : Gold;
        }

        for (int i = 0; i < ignitionDots.Count; i++)
        {
            if (ignitionDots[i] != null) ignitionDots[i].color = i < ignition.Hits ? Good : SlotFill;
        }

        if (ignitionRound != null)
        {
            int round = Mathf.Min(ignition.Hits + 1, IgnitionMinigame.RequiredHits);
            ignitionRound.text = BrewingUtil.F("brew_ui_ignite_round", round, IgnitionMinigame.RequiredHits);
        }
    }

    // ── 3) 끓이는 중: 레시피 대신 현재 상태 ─────────────────────

    private void BuildBoilingScreen(BoilKettle kettle)
    {
        Header(BrewingUtil.F("brew_status_boiling", kettle.Recipe.GetDisplayName()));

        Image iconSlot = Frame("IconSlot", content, Amber, SlotFill, 3f);
        liveIcon = Outer(iconSlot);
        Place(liveIcon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(120f, 120f));
        Icon(iconSlot.transform, kettle.Recipe.resultItem, 14f);

        liveText = Text("Timer", content, string.Empty, 44, Gold, TextAlignmentOptions.Center);
        Place(liveText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(700f, 56f));

        Image bar = Frame("ProgressBar", content, Outline, SlotFill, 3f);
        Place(Outer(bar), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(600f, 36f));
        liveFill = Img("Fill", bar.transform, Amber);
        liveFill.rectTransform.anchorMin = Vector2.zero;
        liveFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        liveFill.rectTransform.offsetMin = Vector2.zero;
        liveFill.rectTransform.offsetMax = Vector2.zero;

        Place(Text("Hint", content, BrewingUtil.T("brew_ui_boil_hint"), 18, Muted, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(800f, 26f));

        UpdateLive();
    }

    // ── 4) 원액 완료: 보낼 발효통 선택 (방 배치와 같은 위/아래 두 줄) ──

    private void BuildTransferScreen(BoilKettle kettle)
    {
        TransferMachine machine = TransferMachine.Instance;
        RecipeBanner(kettle.Recipe, BrewingUtil.F("brew_status_done", kettle.Recipe.GetDisplayName()), BrewingUtil.T("brew_ui_choose_tank"));
        if (machine == null) return;

        if (selectedTank != null && !selectedTank.IsEmpty) selectedTank = null;

        // 통 번호의 첫 글자(T = 위쪽 벽, B = 아래쪽 벽)로 줄을 나눈다
        List<List<FermentationTank>> rows = new List<List<FermentationTank>>();
        string currentPrefix = null;
        foreach (FermentationTank tank in machine.Tanks)
        {
            string prefix = string.IsNullOrEmpty(tank.tankId) ? string.Empty : tank.tankId.Substring(0, 1);
            if (prefix != currentPrefix)
            {
                rows.Add(new List<FermentationTank>());
                currentPrefix = prefix;
            }
            rows[rows.Count - 1].Add(tank);
        }

        float y = 60f;
        foreach (List<FermentationTank> rowTanks in rows)
        {
            GameObject rowObj = new GameObject("TankRow", typeof(RectTransform));
            RectTransform row = rowObj.GetComponent<RectTransform>();
            row.SetParent(content, false);
            Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(830f, 84f));
            HorizontalLayoutGroup h = rowObj.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 5f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            foreach (FermentationTank tank in rowTanks) BuildTankTile(row, tank);
            y -= 94f;
        }

        RectTransform transfer = TextButton(content, BrewingUtil.T("brew_ui_transfer"), 26, ButtonGreen, machine.CanTransfer(kettle, selectedTank), () =>
        {
            // 성공하면 UI를 닫고 호스 연출(TransferMachine)을 보여준다
            if (machine.TryTransfer(kettle, selectedTank))
            {
                Close();
                return;
            }

            feedback = BrewingUtil.T("brew_ui_transfer_failed");
            selectedTank = null;
            Rebuild();
        });
        Place(transfer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(320f, 56f));
    }

    private void BuildTankTile(Transform parent, FermentationTank tank)
    {
        bool selected = tank == selectedTank;
        Color stateColor = tank.State == TankState.Empty ? Good : (tank.State == TankState.Ready ? Blue : Amber);
        Color fill = tank.IsEmpty ? CardFill : SlotFill;

        Image tile = Frame("TankTile", parent, selected ? Gold : stateColor, fill, selected ? 4f : 2f);
        Outer(tile).sizeDelta = new Vector2(64f, 84f);
        FermentationTank t = tank;
        MakeButton(tile, fill, tank.IsEmpty, () =>
        {
            selectedTank = t;
            feedback = string.Empty;
            Rebuild();
        });

        Place(Text("Id", tile.transform, tank.tankId, 18, Cream, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(60f, 24f));

        // 통 모양(색 = 상태)
        Image barrel = Img("Barrel", tile.transform, selected ? Gold : stateColor);
        Place(barrel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(26f, 22f));

        TextMeshProUGUI status = Text("Status", tile.transform, TankTileStatus(tank), 14, Muted, TextAlignmentOptions.Center);
        Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(60f, 20f));
        liveTankTexts.Add(new KeyValuePair<FermentationTank, TextMeshProUGUI>(tank, status));
    }

    private static string TankTileStatus(FermentationTank tank)
    {
        switch (tank.State)
        {
            case TankState.Fermenting: return BrewingUtil.FormatGameMinutes(tank.RemainingMinutes);
            case TankState.Ready: return "!";
            default: return string.Empty;
        }
    }

    // ── 공통 조각 ───────────────────────────────────────────────

    private void Header(string text)
    {
        Place(Text("Header", content, text, 28, Gold, TextAlignmentOptions.Center).rectTransform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(820f, 44f));
    }

    // 화면 위쪽의 "아이콘 + 제목 + 설명" 묶음
    private void RecipeBanner(BrewRecipe recipe, string title, string subtitle)
    {
        Image slot = Frame("IconSlot", content, CategoryColor(recipe.category), SlotFill, 3f);
        Place(Outer(slot), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, 0f), new Vector2(84f, 84f));
        Icon(slot.transform, recipe.resultItem, 10f);

        Place(Text("Title", content, title, 28, Gold, TextAlignmentOptions.Left).rectTransform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(108f, -4f), new Vector2(720f, 40f));
        if (!string.IsNullOrEmpty(subtitle))
        {
            Place(Text("Subtitle", content, subtitle, 20, Cream, TextAlignmentOptions.Left).rectTransform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(108f, -46f), new Vector2(720f, 34f));
        }
    }

    private static Color CategoryColor(BrewCategory category)
    {
        switch (category)
        {
            case BrewCategory.Beer: return new Color(0.95f, 0.72f, 0.25f, 1f);
            case BrewCategory.Wine: return new Color(0.78f, 0.30f, 0.45f, 1f);
            default: return new Color(0.80f, 0.50f, 0.25f, 1f);
        }
    }

    private void UpdateLive()
    {
        if (activeKettle == null) return;

        if (activeKettle.State == KettleState.Boiling)
        {
            if (liveText != null)
                liveText.text = BrewingUtil.F("brew_ui_remaining", BrewingUtil.FormatGameMinutes(activeKettle.RemainingMinutes));
            if (liveFill != null)
                liveFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(activeKettle.BoilProgress), 1f);
            if (liveIcon != null)
                liveIcon.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 5f)); // 보글보글
        }

        foreach (KeyValuePair<FermentationTank, TextMeshProUGUI> pair in liveTankTexts)
        {
            if (pair.Key != null && pair.Value != null) pair.Value.text = TankTileStatus(pair.Key);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  갱신 감지
    // ═══════════════════════════════════════════════════════════

    // 화면을 다시 그려야 하는지 판단하는 "상태 지문". 남은 시간처럼 매 프레임 바뀌는 값은 넣지 않는다.
    private string BuildSignature()
    {
        StringBuilder sb = new StringBuilder();
        if (LocalizationManager.Instance != null) sb.Append(LocalizationManager.Instance.currentLanguage);

        if (shelfMode != ShelfMode.None)
        {
            // 선반 화면: 화면 종류, 올릴 통의 상태, 고른 자리, 선반 자리들의 상태, 벨트 사용 여부가 바뀌면 다시 그린다
            sb.Append("|shelf|").Append(shelfMode).Append('|').Append(selectedSlot);
            if (activeTank != null) sb.Append('|').Append(activeTank.State).Append(activeTank.Place);

            KegDeliverySystem system = KegDeliverySystem.Instance;
            BarKegShelf shelf = system != null ? system.Shelf : BarKegShelf.Instance;
            if (shelf != null)
            {
                for (int i = 0; i < BarKegShelf.SlotCount; i++)
                {
                    FermentationTank slotTank = shelf.GetTank(i);
                    sb.Append('|').Append(shelf.GetState(i)).Append(slotTank != null ? slotTank.tankId : string.Empty);
                    if (slotTank != null) sb.Append(':').Append(slotTank.PoursLeft);
                }
            }
            sb.Append('|').Append(system != null && system.IsBusy);
            sb.Append('|').Append(feedback);
            return sb.ToString();
        }

        if (activeKettle == null) return sb.ToString();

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

        if (activeKettle.State == KettleState.Done && TransferMachine.Instance != null)
        {
            foreach (FermentationTank t in TransferMachine.Instance.Tanks)
                sb.Append('|').Append(t.State).Append(t == selectedTank ? "*" : string.Empty);
        }

        sb.Append('|').Append(feedback);
        return sb.ToString();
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
        scaler.referenceResolution = new Vector2(1920f, 1080f) / PauseManager.CurrentUIScale; // 설정의 UI 크기를 따른다
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // 화면 전체를 덮는 어두운 배경 (뒤쪽 클릭 차단)
        Image dim = Img("Dim", canvasObj.transform, new Color(0f, 0f, 0f, 0.6f));
        dim.raycastTarget = true;
        Stretch(dim.rectTransform, 0f);

        // 패널: 어두운 외곽선 → 나무 테두리 → 안쪽 바탕
        Image outline = Img("Panel", canvasObj.transform, Outline);
        panelRect = outline.rectTransform;
        Place(panelRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 640f));
        Image wood = Img("Wood", outline.transform, WoodFrame);
        Stretch(wood.rectTransform, 4f);
        Image body = Img("Body", wood.transform, PanelFill);
        Stretch(body.rectTransform, 10f);

        // 제목 리본 (패널 위쪽에 걸쳐 있음)
        Image ribbon = Frame("TitleRibbon", outline.transform, Outline, WoodFrame, 4f);
        Place(Outer(ribbon), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(420f, 64f));
        Image ribbonInner = Img("Inner", ribbon.transform, new Color(0.36f, 0.23f, 0.12f, 1f));
        Stretch(ribbonInner.rectTransform, 5f);
        titleText = Text("Title", ribbon.transform, string.Empty, 32, Gold, TextAlignmentOptions.Center);
        Stretch(titleText.rectTransform, 0f);

        // 닫기 버튼 (오른쪽 위 모서리)
        RectTransform close = TextButton(outline.transform, "X", 28, ButtonRed, true, Close);
        Place(close, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-10f, -10f), new Vector2(52f, 52f));

        // 내용 영역
        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        content = contentObj.GetComponent<RectTransform>();
        content.SetParent(body.transform, false);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = new Vector2(24f, 56f);
        content.offsetMax = new Vector2(-24f, -44f);

        // 하단: 알림 글자 + ESC 안내
        feedbackText = Text("Feedback", body.transform, string.Empty, 20, Gold, TextAlignmentOptions.Center);
        Place(feedbackText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(640f, 32f));
        closeHint = Text("CloseHint", body.transform, string.Empty, 16, Muted, TextAlignmentOptions.Right);
        Place(closeHint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 10f), new Vector2(200f, 24f));
    }

    private static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    /// <summary>장식용 사각형. 기본은 클릭을 받지 않는다(버튼만 받게).</summary>
    private static Image Img(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>테두리가 있는 상자. 반환값은 안쪽 채움 Image이고, 바깥(테두리) RectTransform은 Outer()로 얻는다.</summary>
    private static Image Frame(string name, Transform parent, Color border, Color fill, float thickness)
    {
        Image outer = Img(name, parent, border);
        Image inner = Img("Fill", outer.transform, fill);
        Stretch(inner.rectTransform, thickness);
        return inner;
    }

    private static RectTransform Outer(Image frameFill)
    {
        return (RectTransform)frameFill.transform.parent;
    }

    private TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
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
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    /// <summary>아이템 아이콘을 부모 안에 꽉 채워(inset만큼 여백) 넣는다. 아이콘이 없으면 null.</summary>
    private static RectTransform Icon(Transform parent, ItemData item, float inset)
    {
        if (item == null || item.icon == null) return null;

        Image icon = Img("Icon", parent, Color.white);
        icon.sprite = item.icon;
        icon.preserveAspect = true;
        Stretch(icon.rectTransform, inset);
        return icon.rectTransform;
    }

    /// <summary>프레임의 채움 Image를 버튼으로 만든다 (호버/누름/비활성 색 포함).</summary>
    private static Button MakeButton(Image fill, Color normal, bool interactable, UnityAction onClick)
    {
        fill.color = Color.white;
        fill.raycastTarget = true;

        Button button = fill.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;

        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = Color.Lerp(normal, Color.white, 0.22f);
        colors.pressedColor = Color.Lerp(normal, Color.black, 0.25f);
        colors.selectedColor = normal;
        colors.disabledColor = Color.Lerp(normal, Color.black, 0.45f);
        colors.fadeDuration = 0.06f;
        button.colors = colors;
        button.interactable = interactable;
        if (onClick != null) button.onClick.AddListener(onClick);
        return button;
    }

    /// <summary>글자가 있는 버튼. 반환값은 위치를 잡을 바깥 RectTransform.</summary>
    private RectTransform TextButton(Transform parent, string label, float fontSize, Color color, bool interactable, UnityAction onClick)
    {
        Image fill = Frame("Button", parent, Outline, color, 3f);
        MakeButton(fill, color, interactable, onClick);
        TextMeshProUGUI text = Text("Label", fill.transform, label, fontSize, interactable ? Cream : Muted, TextAlignmentOptions.Center);
        Stretch(text.rectTransform, 0f);
        return Outer(fill);
    }
}
